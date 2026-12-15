using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Counts what the base contains: beds, facilities and living crops inside the whole home zone, the
    /// water its wells and dew collectors give a day (ScFacilities, round wl), and notes radios. Every one of
    /// those is a model block, and every loaded chunk already keeps a list of its
    /// model blocks (Chunk.blockEntityStubs, filled on the main thread by BlockShapeModelEntity
    /// OnBlockLoaded / OnBlockAdded, parents only, keyed by world position). Walking those lists instead of
    /// the block volume makes a scan cheap enough to run whenever the community window refreshes and every
    /// few seconds from the ticker, at any claim size and with no height window.
    ///
    /// Counts are kept PER CHUNK (Community.ScanChunks, persisted in the registry): a loaded chunk is
    /// recounted, a chunk that is not loaded keeps its last count, so leaving the base never zeroes the
    /// beds. A zone chunk that has never been counted is "missing"; while any are missing a total can rise
    /// but not fall (the first scans after an update, or after the claim grew, only see part of it).
    ///
    /// Classification is by block TYPE, built once per world from Block.list: beds = any BlockSleepingBag
    /// (bedrolls, king beds, bunk beds, modded beds of that class) plus the BedBlocks name prefixes, minus
    /// BedBlocksExclude; facilities = FacilityBlocks names; crops = planted* minus dead/helper/deco/tree (CropKind).
    ///
    /// Round FP1 (the user 2026-12-01): only crops grown from a seed count - a seed's stages (plantedX1, plantedX2) and the ripe
    /// plantedX3HarvestPlayer, never the wild plantedX3Harvest that biomes and buildings place (a name ending in Harvest; for
    /// the one exception, an older-style modded crop's ripe stage, see CropKind). A save's crop counts from before FP1 are
    /// dropped once, at its first scan (ApplyCropRule, Community.CropRuleFp1), and recounted chunk by chunk as they load. They
    /// come in three kinds by family (the name after "planted"): food (Community.Crops, the garden), medicinal (MedicinalCrops:
    /// MedCrops, medical while a medic is at home) and other (OtherCrops: OtherCrops, nothing yet). Model-block crops come from
    /// the model lists above; a crop type that is not a model block (vanilla's goldenrod, chrysanthemum and snowberry are
    /// billboard plants at every stage) from a pass over the chunk's block layers (VoxelCrops), only when a paying kind has
    /// such a type, at most every VoxelSeconds per chunk.
    ///
    /// Round MP6 (part H): one scan per community - the counts were always its record's; the session state (the last run, the
    /// chunks seen settling, the shelter seeds, the last figures) is its own too, so each community's home is counted apart.
    /// </summary>
    public static class ScScan
    {
        private const byte KNone = 0, KBed = 1, KFacility = 2, KCrop = 3, KRadio = 4, KDefense = 5, KMedCrop = 6, KOtherCrop = 7;

        private static Block[] tableFor;
        private static byte[] kinds;
        /// <summary>
        /// Round FP1: the voxel pass's table - KCrop, KMedCrop or KOtherCrop for each crop type that is NOT a model block (it never
        /// is in a chunk's model list), 0 for every other type. Built with kinds.
        /// </summary>
        private static byte[] voxelKinds;
        /// <summary>Round FA1: each block type's facility piece kind (ScFacilityKinds.KindOf; 0 none), beside kinds and checked on its own,
        /// so a type can be a bed and a facility piece at once (a later round's hospital bed). Built with kinds.</summary>
        private static byte[] facKinds;
        /// <summary>Round FP1: a voxel crop type pays (food or medicinal: the pass runs at all); one has an id under 256 (a layer
        /// with no 24-bit array can hold it, so such layers are not skipped); the pass threw once (off for the world).</summary>
        private static bool voxelPays, voxelLowIds, voxelBroken;
        /// <summary>Round FP1: a chunk's voxel count is kept this many real seconds (spread 0.75x-1.25x by chunk), unless it reloads or sc scan forces it.</summary>
        private const float VoxelSeconds = 10f;
        /// <summary>BlockValue.ChildMask's bit in the 24-bit array's third byte (bits 24-31 of the raw value).</summary>
        private const int ChildByteMask = (int)(BlockValue.ChildMask >> 24);

        /// <summary>Round FP1: one chunk's last voxel count (the Chunk it came from, when it is due again).</summary>
        private sealed class VoxelCount
        {
            public Chunk Chunk;
            public float Due;
            public int Food, Med, Other;
            /// <summary>Round TG1: one crop's cell in the chunk, the first the pass met (HasCrop) - the base tour's crops stop (ScTour).</summary>
            public Vector3i Crop;
            public bool HasCrop;
        }

        /// <summary>
        /// Round MP6 (part H): one home's scan state - its last run, the chunks it saw settle, the bed and station cells it found
        /// and its last run's figures. One per community (ScHomeState): each community's home is scanned on its own (one shared
        /// set of first-seen chunks would make every community's chunks look new at every other community's scan).
        /// </summary>
        private sealed class ScanState
        {
            public float LastRun = -1000f;
            public Dictionary<long, KeyValuePair<Chunk, float>> Seen = new Dictionary<long, KeyValuePair<Chunk, float>>();
            public Dictionary<long, KeyValuePair<Chunk, float>> SeenNext = new Dictionary<long, KeyValuePair<Chunk, float>>();
            public readonly Dictionary<long, List<Vector3i>> BedCells = new Dictionary<long, List<Vector3i>>();
            public readonly Dictionary<long, List<Vector3i>> StationCells = new Dictionary<long, List<Vector3i>>();
            /// <summary>Round TG1: one model-block crop's cell per counted chunk that has one (the base tour's crops stop).</summary>
            public readonly Dictionary<long, Vector3i> CropCells = new Dictionary<long, Vector3i>();
            public int LastChunks, LastLoaded, LastMissing;
            public double LastMs;
            /// <summary>Round FP1: each zone chunk's last voxel count; the last run's voxel passes (chunks, layers read, milliseconds).</summary>
            public readonly Dictionary<long, VoxelCount> Voxel = new Dictionary<long, VoxelCount>();
            public int LastVoxelChunks, LastVoxelLayers;
            public double LastVoxelMs;
        }
        private static readonly ScHomeState<ScanState> homes = new ScHomeState<ScanState>();

        // round MP6 (part H): the old statics below, now the row of the community in scope
        private static float lastRun { get { return homes.Current.LastRun; } set { homes.Current.LastRun = value; } }
        private static readonly HashSet<long> pending = new HashSet<long>();
        private static readonly HashSet<long> visited = new HashSet<long>();
        private static readonly List<int[]> rects = new List<int[]>();
        /// <summary>
        /// When each loaded zone chunk (this exact Chunk instance) was first seen. A chunk is only counted once it
        /// has been in the cache for a second: the generator thread adds a chunk to the cache (GetChunkSync finds
        /// it) before World.OnChunkAdded queues it for OnLoad, and until OnLoad runs its model list is empty.
        /// </summary>
        private static Dictionary<long, KeyValuePair<Chunk, float>> seen { get { return homes.Current.Seen; } set { homes.Current.Seen = value; } }
        private static Dictionary<long, KeyValuePair<Chunk, float>> seenNext { get { return homes.Current.SeenNext; } set { homes.Current.SeenNext = value; } }
        private const float SettleSeconds = 1f;
        /// <summary>
        /// Round rt1 (I6): the cells of the beds and the facility blocks (work stations) each counted chunk held at its last
        /// count, zone positions only - the shelter cache's best seeds (ScShelter: beds are nearly always indoors). Written
        /// beside the counts, which do not change; a chunk that is not loaded keeps its last list, as its counts do. Per
        /// session (not saved): the first scan after a load fills it.
        /// </summary>
        private static Dictionary<long, List<Vector3i>> bedCells { get { return homes.Current.BedCells; } }
        private static Dictionary<long, List<Vector3i>> stationCells { get { return homes.Current.StationCells; } }

        /// <summary>Round rt1: every bed cell (beds) and facility block cell (stations) the scans have seen in the zone.</summary>
        internal static void SeedCells(List<Vector3i> beds, List<Vector3i> stations)
        {
            foreach (List<Vector3i> l in bedCells.Values) beds.AddRange(l);
            foreach (List<Vector3i> l in stationCells.Values) stations.AddRange(l);
        }

        /// <summary>
        /// Round TG1 (ScTour): a crop's cell in each zone chunk the scans saw crops in - one per chunk, the model-block crops' and
        /// the billboard crops' (the voxel pass) - the community in scope's, as last counted (per session, as SeedCells).
        /// </summary>
        internal static void CropCells(List<Vector3i> into)
        {
            ScanState st = homes.Current;
            foreach (Vector3i v in st.CropCells.Values) into.Add(v);
            foreach (VoxelCount vc in st.Voxel.Values) if (vc.HasCrop) into.Add(vc.Crop);
        }

        /// <summary>Last run: zone chunks in range, loaded now, never counted, milliseconds. Round MP6 (part H): the community in scope's.</summary>
        public static int LastChunks { get { return homes.Current.LastChunks; } set { homes.Current.LastChunks = value; } }
        public static int LastLoaded { get { return homes.Current.LastLoaded; } set { homes.Current.LastLoaded = value; } }
        public static int LastMissing { get { return homes.Current.LastMissing; } set { homes.Current.LastMissing = value; } }
        public static double LastMs { get { return homes.Current.LastMs; } set { homes.Current.LastMs = value; } }
        /// <summary>Round FP1: the last run's voxel passes - chunks recounted, layers read, milliseconds (sc scan).</summary>
        public static int LastVoxelChunks { get { return homes.Current.LastVoxelChunks; } }
        public static int LastVoxelLayers { get { return homes.Current.LastVoxelLayers; } }
        public static double LastVoxelMs { get { return homes.Current.LastVoxelMs; } }
        /// <summary>Block types: CropTypes every counted crop (food, medicinal, other); round FP1: the medicinal, other, wild ones and
        /// the ones the voxel pass counts (not model blocks). VoxelActive: the pass runs (a paying kind has such a type).</summary>
        public static int BedTypes, FacilityTypes, CropTypes, MedCropTypes, OtherCropTypes, WildCropTypes, VoxelCropTypes;
        /// <summary>Round FA1: block types that are facility pieces (seats, powered TVs, porta potties).</summary>
        public static int FacPieceTypes;
        public static bool VoxelActive { get { return voxelPays && !voxelBroken; } }

        /// <summary>Per-world reset (ModEvents.GameStarting): the block table belongs to the old Block.list.</summary>
        public static void Reset()
        {
            tableFor = null;
            kinds = null;
            voxelKinds = null;                     // round FP1
            facKinds = null;                       // round FA1
            FacPieceTypes = 0;
            voxelPays = voxelLowIds = voxelBroken = false;
            homes.Reset();                         // round MP6 (part H): every community's last run, chunks, cells (round rt1) and figures
            BedTypes = FacilityTypes = CropTypes = MedCropTypes = OtherCropTypes = WildCropTypes = VoxelCropTypes = 0;
        }

        /// <summary>Runs unless the last run (by anyone) was under 'seconds' ago: the ticker asks every 15 s, the open window every second.</summary>
        public static bool RunIfDue(float seconds)
        {
            if (Time.unscaledTime - lastRun < seconds) return false;
            return Run(false);
        }

        /// <summary>Counts now ('force' also logs an unchanged result). Safe away from the base: only loaded chunks are recounted.</summary>
        public static bool Run(bool force)
        {
            lastRun = Time.unscaledTime;
            try
            {
                World w = ScCommunity.World;
                Community c = ScRegistry.Community;
                if (w == null || !ScRegistry.Loaded) return false;
                if (ApplyCropRule(c)) ScRegistry.SaveAtomic();     // round FP1 (review): a save's old crop counts go, once
                if (!c.HasHome) return false;
                if (!EnsureTable()) return false;
                var sw = Stopwatch.StartNew();

                // the counts belong to one home; a new home starts over
                if (!c.HasScanHome || c.ScanHome != c.Home)
                {
                    c.ScanChunks.Clear();
                    c.ScanDefences.Clear();
                    c.HomeDefences = 0;
                    c.ScanWater.Clear();
                    c.HomeWater = 0;
                    c.ScanSites.Clear();               // round m1f: the Facilities tab's sites too
                    c.ScanCrops.Clear();               // round FP1: the medicinal and other crops per chunk, and the voxel counts
                    homes.Current.Voxel.Clear();
                    bedCells.Clear();                  // round rt1: the shelter seeds belong to the old home too
                    stationCells.Clear();
                    ScFacilityKinds.ForgetHome(c);     // round FA1: the facility pieces too
                    c.ScanHome = c.Home;
                    c.HasScanHome = true;
                }

                // the zone as rectangles (an upgraded claim can be an L or a plus: only the chunks it reaches count,
                // or a bounding-box corner that never loads would read as "never counted" for good)
                ScZone.Rects(rects);
                if (rects.Count == 0) return false;
                int r = ScConfig.ScanRadius;
                Vector3i home = c.Home;
                if (r > 0)
                {
                    for (int i = rects.Count - 1; i >= 0; i--)
                    {
                        int[] q = rects[i];
                        q[0] = Math.Max(q[0], home.x - r); q[1] = Math.Min(q[1], home.x + r);
                        q[2] = Math.Max(q[2], home.z - r); q[3] = Math.Min(q[3], home.z + r);
                        if (q[0] > q[1] || q[2] > q[3]) rects.RemoveAt(i);
                    }
                    if (rects.Count == 0) return false;
                }
                int xMin = int.MaxValue, xMax = int.MinValue, zMin = int.MaxValue, zMax = int.MinValue;
                for (int i = 0; i < rects.Count; i++)
                {
                    int[] q = rects[i];
                    xMin = Math.Min(xMin, q[0]); xMax = Math.Max(xMax, q[1]);
                    zMin = Math.Min(zMin, q[2]); zMax = Math.Max(zMax, q[3]);
                }
                int cxMin = World.toChunkXZ(xMin), cxMax = World.toChunkXZ(xMax);
                int czMin = World.toChunkXZ(zMin), czMax = World.toChunkXZ(zMax);
                float now0 = Time.unscaledTime;
                seenNext.Clear();
                visited.Clear();

                sitesChanged = false;                  // round m1f
                facChanged = false;                    // round FA1
                pending.Clear();
                List<long> fresh = w.newlyLoadedChunksThisUpdate;
                if (fresh != null) lock (fresh) { for (int i = 0; i < fresh.Count; i++) pending.Add(fresh[i]); }

                int beds = 0, facilities = 0, crops = 0, defences = 0, water = 0, chunks = 0, loaded = 0, missing = 0;
                int medCrops = 0, otherCrops = 0;      // round FP1
                ScanState st = homes.Current;
                ScFacilityKinds.BeginPass(c, now0, ScFacilityKinds.PowerTicked());   // round FA1 part 3: may this pass release a Lights out hold
                st.LastVoxelChunks = st.LastVoxelLayers = 0;
                st.LastVoxelMs = 0;
                for (int cx = cxMin; cx <= cxMax; cx++)
                {
                    for (int cz = czMin; cz <= czMax; cz++)
                    {
                        if (!Touches(cx, cz)) continue;
                        chunks++;
                        long key = WorldChunkCache.MakeChunkKey(cx, cz);
                        visited.Add(key);
                        int[] known;
                        int defs = 0, wet = 0, med = 0, other = 0;
                        c.ScanChunks.TryGetValue(key, out known);
                        Chunk ch = w.GetChunkSync(cx, cz) as Chunk;
                        int[] now = null;
                        // a chunk that joined the cache but has not run OnLoad yet (World.updateChunkAddedRemovedCallbacks)
                        // has no model list: it keeps what it had until it is ready - pending OnLoad, still decorating,
                        // unloading, or first seen under a second ago
                        if (ch != null && !ch.NeedsDecoration && !ch.InProgressUnloading && !pending.Contains(key))
                        {
                            KeyValuePair<Chunk, float> was;
                            float first = (seen.TryGetValue(key, out was) && ReferenceEquals(was.Key, ch)) ? was.Value : now0;
                            seenNext[key] = new KeyValuePair<Chunk, float>(ch, first);
                            if (now0 - first >= SettleSeconds) now = Count(ch, cx, cz, home, r, force, out defs, out wet, out med, out other);
                        }
                        if (now != null)
                        {
                            loaded++;
                            c.ScanChunks[key] = now;
                            known = now;
                            if (defs > 0) c.ScanDefences[key] = defs; else c.ScanDefences.Remove(key);
                            if (wet > 0) c.ScanWater[key] = wet; else c.ScanWater.Remove(key);
                            if (med > 0 || other > 0) c.ScanCrops[key] = new[] { med, other }; else c.ScanCrops.Remove(key);   // round FP1
                        }
                        if (known == null) { missing++; continue; }
                        beds += known[2];
                        facilities += known[3];
                        crops += known[4];
                        int[] kc;
                        if (c.ScanCrops.TryGetValue(key, out kc) && kc != null && kc.Length >= 2) { medCrops += kc[0]; otherCrops += kc[1]; }
                        int kd;
                        if (c.ScanDefences.TryGetValue(key, out kd)) defences += kd;
                        int kw;
                        if (c.ScanWater.TryGetValue(key, out kw)) water += kw;
                    }
                }
                var swap = seen; seen = seenNext; seenNext = swap;
                // chunks that left the zone (it shrank or changed shape, or ScanRadius changed). Round FA1 (Fable review fix 10): always
                // looked for - a zone that changed shape can keep its chunk count, and a chunk left behind kept counting its pieces
                {
                    var drop = new List<long>();
                    foreach (long k in c.ScanChunks.Keys) if (!visited.Contains(k)) drop.Add(k);
                    for (int i = 0; i < drop.Count; i++) c.ScanChunks.Remove(drop[i]);
                }
                if (c.ScanDefences.Count > 0)
                {
                    var dropD = new List<long>();
                    foreach (long k in c.ScanDefences.Keys) if (!c.ScanChunks.ContainsKey(k)) dropD.Add(k);
                    for (int i = 0; i < dropD.Count; i++) c.ScanDefences.Remove(dropD[i]);
                }
                if (c.ScanWater.Count > 0)
                {
                    var dropW = new List<long>();
                    foreach (long k in c.ScanWater.Keys) if (!c.ScanChunks.ContainsKey(k)) dropW.Add(k);
                    for (int i = 0; i < dropW.Count; i++) c.ScanWater.Remove(dropW[i]);
                }
                if (c.ScanCrops.Count > 0)
                {
                    // round FP1: the medicinal and other crops of chunks that left the zone
                    var dropC = new List<long>();
                    foreach (long k in c.ScanCrops.Keys) if (!c.ScanChunks.ContainsKey(k)) dropC.Add(k);
                    for (int i = 0; i < dropC.Count; i++) c.ScanCrops.Remove(dropC[i]);
                }
                {
                    // round FP1: the voxel counts of chunks that left the zone (session only; FA1 review fix 10: always looked for)
                    var dropV = new List<long>();
                    foreach (long k in st.Voxel.Keys) if (!visited.Contains(k)) dropV.Add(k);
                    for (int i = 0; i < dropV.Count; i++) st.Voxel.Remove(dropV[i]);
                }
                if (c.ScanSites.Count > 0)
                {
                    // round m1f: the Facilities tab's sites of chunks that left the zone
                    var dropS = new List<long>();
                    foreach (long k in c.ScanSites.Keys) if (!c.ScanChunks.ContainsKey(k)) dropS.Add(k);
                    for (int i = 0; i < dropS.Count; i++) c.ScanSites.Remove(dropS[i]);
                    if (dropS.Count > 0) sitesChanged = true;
                }
                // round FA1: the facility pieces of chunks that left the zone go, and the zone chunks never counted for pieces are noted
                if (ScFacilityKinds.AfterScan(c, visited, w.worldTime)) facChanged = true;
                // round FB1 fix F1 (review L3), fix F2 (user decision D4): a water source's stop is forgotten where the scan now
                // lists one at a level that pays no upkeep (it starts over); it adds its water to this pass's total (its chunk's
                // count left it out). A room's stop is never forgotten here (only Repair)
                {
                    int back;
                    if (ScUpkeep.Prune(c, out back) > 0) { sitesChanged = true; water += back; }
                }
                // round KS1 (decision 63): each working SC stove counts in Facilities like a campfire; and every SC stove the scan holds
                // gets the Kitchen's level in meta2 (its cooking speed, read from the block on every machine)
                facilities += ScKitchen.WorkingStoveCount(c);
                ScKitchen.Stamp(c, w);

                // part of the zone has never been seen: a total may rise, not fall
                if (missing > 0)
                {
                    beds = Math.Max(beds, c.Beds);
                    facilities = Math.Max(facilities, c.Facilities);
                    crops = Math.Max(crops, c.Crops);
                    medCrops = Math.Max(medCrops, c.MedCrops);         // round FP1
                    otherCrops = Math.Max(otherCrops, c.OtherCrops);
                    defences = Math.Max(defences, c.HomeDefences);
                    water = Math.Max(water, c.HomeWater);
                }
                bool changed = beds != c.Beds || facilities != c.Facilities || crops != c.Crops || defences != c.HomeDefences || water != c.HomeWater
                               || medCrops != c.MedCrops || otherCrops != c.OtherCrops      // round FP1
                               || sitesChanged       // round m1f: a station swapped for another, a well upgraded
                               || facChanged;        // round FA1: a facility piece placed, removed, turned or switched on/off
                c.Beds = beds;
                c.Facilities = facilities;
                c.Crops = crops;
                c.MedCrops = medCrops;
                c.OtherCrops = otherCrops;
                c.HomeDefences = defences;
                c.HomeWater = water;
                sw.Stop();
                LastChunks = chunks; LastLoaded = loaded; LastMissing = missing; LastMs = sw.Elapsed.TotalMilliseconds;
                if (changed || force)
                    ScLog.Verbose("scan: beds " + beds + ", facilities " + facilities + ", crops " + crops + " food + " + medCrops + " medicinal + " + otherCrops + " other, traps "
                                  + defences + ", water " + water + "/day (" + chunks + " zone chunks, " + loaded + " loaded, " + missing + " never counted, "
                                  + LastMs.ToString("0.00") + " ms; voxel pass " + st.LastVoxelChunks + " chunk(s), " + st.LastVoxelLayers + " layer(s), "
                                  + st.LastVoxelMs.ToString("0.00") + " ms)");
                if (changed) ScRegistry.SaveAtomic();
                return true;
            }
            catch (Exception e)
            {
                ScLog.Once("scan", e);
                return false;
            }
        }

        /// <summary>
        /// Round FP1 (review): once per community record, at its first scan on the server (Run - which the day rollover runs before
        /// the garden pays, so no Food is paid for an old count). A save from before FP1, or one an older build wrote since (it
        /// drops croprule=), counted crops with the old rule: wild crops, and aloe, cotton and hops as food. Every chunk's crops
        /// (scanmap's fifth field) and crops= go to 0, the medicinal and other counts too; beds and facilities are kept. Each
        /// chunk's crops are counted anew whenever it is loaded (a scan recounts a loaded chunk whole), so a base left unloaded
        /// gives less garden food until it is visited - accepted (better than paying for wild crops). Then the marker
        /// (CropRuleFp1, croprule=1). True when it ran (the caller saves the marker).
        /// </summary>
        internal static bool ApplyCropRule(Community c)
        {
            if (c == null || c.CropRuleFp1) return false;
            int chunks = 0, old = c.Crops;
            foreach (int[] e in c.ScanChunks.Values)
                if (e != null && e.Length > 4 && e[4] != 0) { e[4] = 0; chunks++; }
            c.Crops = 0;
            c.MedCrops = 0;
            c.OtherCrops = 0;
            c.ScanCrops.Clear();
            homes.Current.Voxel.Clear();
            c.CropRuleFp1 = true;
            if (old != 0 || chunks > 0)
                ScLog.Out("scan: the crop counts came from before round FP1 (" + old + " crops in " + chunks + " chunk(s), wild ones and every kind as food)"
                          + " - dropped; each chunk's crops are counted anew as it loads");
            return true;
        }

        /// <summary>Does any zone rectangle reach into this 16x16 chunk column?</summary>
        private static bool Touches(int cx, int cz)
        {
            int x0 = cx << 4, x1 = x0 + 15, z0 = cz << 4, z1 = z0 + 15;
            for (int i = 0; i < rects.Count; i++)
            {
                int[] q = rects[i];
                if (q[0] <= x1 && q[1] >= x0 && q[2] <= z1 && q[3] >= z0) return true;
            }
            return false;
        }

        /// <summary>
        /// One loaded chunk: {cx, cz, beds, facilities, crops} from its model-block list, zone positions only; 'defences' the
        /// traps and turrets (OutpostDefenseBlocks) among them - the defence rating's count (D4) - and 'water' what its
        /// wells and dew collectors give a day (round wl), both kept apart from the five-field scanmap entry that older
        /// builds read. A dew collector's level that no longer has its collector here is forgotten. Round FP1: crops are the
        /// food crops (model blocks, plus the voxel pass's); 'med' and 'other' the medicinal and other crops, kept apart too.
        /// </summary>
        private static int[] Count(Chunk ch, int cx, int cz, Vector3i home, int r, bool force, out int defences, out int water, out int med, out int other)
        {
            defences = 0;
            water = 0;
            med = 0;
            other = 0;
            var n = new int[] { cx, cz, 0, 0, 0 };
            // round FP1: the crops that are not model blocks, from the block layers (a chunk with no model list still has them)
            int vFood, vMed, vOther;
            VoxelCrops(ch, WorldChunkCache.MakeChunkKey(cx, cz), cx, cz, home, r, force, out vFood, out vMed, out vOther);
            n[4] += vFood;
            med += vMed;
            other += vOther;
            var stubs = ch.blockEntityStubs;
            if (stubs == null)
            {
                // round FA1: no model blocks at all - counted, with no facility pieces
                if (ScFacilityKinds.NoteChunk(ScRegistry.Community, WorldChunkCache.MakeChunkKey(cx, cz), null)) facChanged = true;
                homes.Current.CropCells.Remove(WorldChunkCache.MakeChunkKey(cx, cz));      // round TG1: no model-block crop either
                return n;
            }
            List<BlockEntityData> list = stubs.list;
            byte[] k = kinds;
            List<Vector3i> dews = null;
            List<Vector3i> beds = null, stations = null;   // round rt1 (I6): positions only, the counts are unchanged
            List<KeyValuePair<Vector3i, string>> sites = null;   // round m1f: the Facilities tab's stations, water and radios
            List<FacPiece> pieces = null;                          // round FA1: the facility pieces (seats, powered TVs, porta potties)
            Vector3i cropAt = Vector3i.zero;                       // round TG1: one model-block crop's cell (the base tour)
            bool hasCrop = false;
            byte[] fk = facKinds;
            long key = WorldChunkCache.MakeChunkKey(cx, cz);
            List<FacPiece> prevPieces;                             // round FA1 (review fix 7): a TV whose power is not attached yet keeps its last lit bit
            ScRegistry.Community.FacPieces.TryGetValue(key, out prevPieces);
            for (int i = 0; i < list.Count; i++)
            {
                BlockEntityData d = list[i];
                if (d == null) continue;
                BlockValue bv = d.blockValue;
                if (bv.ischild) continue;
                int t = bv.type;
                if (t <= 0 || t >= k.Length) continue;
                byte kind = k[t];
                bool fac = ScFacilities.IsFacility(t);
                byte piece = fk != null && t < fk.Length ? fk[t] : (byte)0;     // round FA1
                if (kind == KNone && !fac && piece == 0) continue;
                Vector3i p = d.pos;
                if (fac && ScFacilities.IsDew(t)) { if (dews == null) dews = new List<Vector3i>(); dews.Add(p); }
                if (r > 0 && (Math.Abs(p.x - home.x) > r || Math.Abs(p.z - home.z) > r)) continue;
                if (!ScZone.Contains(p)) continue;
                // round FB1: a stopped source makes no water. Fix F2 (user decision D4): its stop stays whatever block stands
                // there now; ScUpkeep.Prune, after the pass, forgets it only for a source at a level that pays no upkeep (it
                // starts over)
                if (fac && !ScRegistry.Community.WaterStopped.Contains(p)) water += ScFacilities.WaterAt(p, bv);
                if (fac || kind == KFacility || kind == KRadio) (sites ?? (sites = new List<KeyValuePair<Vector3i, string>>())).Add(new KeyValuePair<Vector3i, string>(p, SiteName(t)));
                if (piece != 0) (pieces ?? (pieces = new List<FacPiece>())).Add(ScFacilityKinds.MakePiece(ch, piece, p, bv, prevPieces));   // round FA1
                switch (kind)
                {
                    case KBed: n[2]++; (beds ?? (beds = new List<Vector3i>())).Add(p); break;
                    case KFacility: n[3]++; (stations ?? (stations = new List<Vector3i>())).Add(p); break;
                    case KCrop: n[4]++; if (!hasCrop) { cropAt = p; hasCrop = true; } break;    // round TG1: cropAt
                    case KMedCrop: med++; if (!hasCrop) { cropAt = p; hasCrop = true; } break;              // round FP1
                    case KOtherCrop: other++; if (!hasCrop) { cropAt = p; hasCrop = true; } break;
                    case KRadio: ScRadio.NoteRadio(p); break;
                    case KDefense: defences++; break;
                }
            }
            // round rt1 (I6): this chunk's bed and station cells for the shelter cache (a chunk with none drops its list)
            if (beds != null) bedCells[key] = beds; else bedCells.Remove(key);
            if (stations != null) stationCells[key] = stations; else stationCells.Remove(key);
            if (hasCrop) homes.Current.CropCells[key] = cropAt; else homes.Current.CropCells.Remove(key);    // round TG1
            NoteSites(key, sites);                       // round m1f
            if (ScFacilityKinds.NoteChunk(ScRegistry.Community, key, pieces)) facChanged = true;   // round FA1: an empty list marks it counted
            // a dew collector picked up or broken: its level goes with it (this chunk's entries only - it is loaded and settled)
            Dictionary<Vector3i, int> levels = ScRegistry.Community.DewLevels;
            if (levels.Count > 0)
            {
                List<Vector3i> gone = null;
                foreach (Vector3i at in levels.Keys)
                {
                    if (World.toChunkXZ(at.x) != cx || World.toChunkXZ(at.z) != cz) continue;
                    if (dews != null && dews.Contains(at)) continue;
                    if (gone == null) gone = new List<Vector3i>();
                    gone.Add(at);
                }
                if (gone != null)
                {
                    for (int i = 0; i < gone.Count; i++) levels.Remove(gone[i]);
                    ScLog.Out("facilities: " + gone.Count + " upgraded dew collector(s) no longer there - level forgotten (" + string.Join(", ", gone.ConvertAll(v => v.ToString()).ToArray()) + ")");
                }
            }
            return n;
        }

        // ---- round m1f: the Facilities tab's sites (Community.ScanSites, saved as scansites=) ----

        /// <summary>Set by a scan whose site lists differ from the saved ones (the registry is saved then, as for a count change).</summary>
        private static bool sitesChanged;
        /// <summary>Round FA1: set by a scan whose facility pieces differ from the saved ones (or whose clean clock moved).</summary>
        private static bool facChanged;

        private static string SiteName(int type)
        {
            try { Block b = Block.list[type]; return b != null ? b.GetBlockName() ?? "" : ""; }
            catch (Exception) { return ""; }
        }

        /// <summary>One counted chunk's sites replace its last list (none: the chunk drops out).</summary>
        private static void NoteSites(long key, List<KeyValuePair<Vector3i, string>> sites)
        {
            Dictionary<long, List<KeyValuePair<Vector3i, string>>> all = ScRegistry.Community.ScanSites;
            List<KeyValuePair<Vector3i, string>> was;
            all.TryGetValue(key, out was);
            if (sites == null)
            {
                if (was != null) { all.Remove(key); sitesChanged = true; }
                return;
            }
            bool same = was != null && was.Count == sites.Count;
            for (int i = 0; same && i < sites.Count; i++) same = was[i].Key == sites[i].Key && was[i].Value == sites[i].Value;
            if (same) return;
            all[key] = sites;
            sitesChanged = true;
        }

        /// <summary>Classifies every block type once per world (Block.list is a new array on every load).</summary>
        private static bool EnsureTable()
        {
            Block[] list = Block.list;
            if (list == null) return false;
            if (kinds != null && ReferenceEquals(list, tableFor)) return true;
            ScConfig.EnsureParsed();
            var k = new byte[list.Length];
            var vk = new byte[list.Length];          // round FP1: the crop types that are not model blocks
            int bedT = 0, facT = 0, cropT = 0, medT = 0, otherT = 0, wildT = 0, voxT = 0;
            bool pays = false, low = false;
            // round FP1 (review): what a plain ...Harvest block needs to count - a growing plant grows into it, and its family has
            // no ...HarvestPlayer block (an older-style modded crop's ripe stage; vanilla's snowberry has one, so stays wild)
            var grownInto = new bool[list.Length];
            var playerFamilies = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int t = 1; t < list.Length; t++)
            {
                Block b = list[t];
                if (b == null) continue;
                try
                {
                    BlockPlantGrowing g = b as BlockPlantGrowing;
                    if (g != null)
                    {
                        int next = g.nextPlant.type;
                        if (next > 0 && next < grownInto.Length) grownInto[next] = true;
                    }
                    string n = b.GetBlockName();
                    if (CropKind(n) >= CropFood && n.EndsWith(PlayerSuffix, StringComparison.OrdinalIgnoreCase)) playerFamilies.Add(CropFamily(n));
                }
                catch (Exception) { }
            }
            for (int t = 1; t < list.Length; t++)
            {
                Block b = list[t];
                if (b == null) continue;
                string name;
                try { name = b.GetBlockName(); } catch (Exception) { continue; }
                if (string.IsNullOrEmpty(name)) continue;
                int crop;
                if (string.Equals(name, ScRadio.BlockName, StringComparison.OrdinalIgnoreCase)) k[t] = KRadio;
                else if ((crop = CropKind(name, grownInto[t], playerFamilies.Contains(CropFamily(name)))) != CropNone)
                {
                    // round FP1: a wild crop counts as nothing; the others by kind - a model block from the model lists, any
                    // other shape (a billboard plant) from the voxel pass
                    if (crop == CropWild) { wildT++; continue; }
                    byte kind = crop == CropMedicinal ? KMedCrop : crop == CropOther ? KOtherCrop : KCrop;
                    cropT++;
                    if (kind == KMedCrop) medT++;
                    else if (kind == KOtherCrop) otherT++;
                    if (b.shape is BlockShapeModelEntity) k[t] = kind;
                    else
                    {
                        vk[t] = kind;
                        voxT++;
                        if (kind != KOtherCrop) pays = true;
                        if (t < 256) low = true;
                    }
                }
                else if (IsBed(b, name)) { k[t] = KBed; bedT++; }
                else if (IsFacility(name)) { k[t] = KFacility; facT++; }
                else if (IsDefense(name)) k[t] = KDefense;       // outposts' investment and the home's defence rating (D4)
            }
            kinds = k;
            voxelKinds = vk;
            int pieceT;
            facKinds = ScFacilityKinds.BuildTable(list, out pieceT);      // round FA1
            FacPieceTypes = pieceT;
            voxelPays = pays;
            voxelLowIds = low;
            tableFor = list;
            BedTypes = bedT; FacilityTypes = facT; CropTypes = cropT;
            MedCropTypes = medT; OtherCropTypes = otherT; WildCropTypes = wildT; VoxelCropTypes = voxT;
            ScLog.Out("scan: " + bedT + " bed, " + facT + " facility and " + cropT + " crop block types recognized (crops: " + (cropT - medT - otherT) + " food, "
                      + medT + " medicinal, " + otherT + " other; " + wildT + " wild ones never count; " + voxT + " not model blocks, counted from the block layers"
                      + (pays ? "" : " - none pays, so that pass is off") + "); " + pieceT + " facility piece block types (round FA1: seats, powered TVs, porta potties; round KS1: working stoves, fridges; round FA2a: pill cases (round IC1), infirmary beds, IV stands, sinks, X-ray viewers, curtains)");
            return true;
        }

        // ---- round FP1: the crops that are not model blocks ----

        /// <summary>
        /// Round FP1: a chunk's crops that are not model blocks - vanilla's goldenrod and chrysanthemum (medicinal) and snowberry
        /// (other) are billboard plants at every stage, so they are never in the model list. Counted from the chunk's block
        /// layers (VoxelPass) only when a paying kind has such a type, and kept per chunk for VoxelSeconds (spread by chunk, so
        /// the window's one-second scans recount a few chunks at a time): a chunk is passed again when that runs out, when it was
        /// reloaded (another Chunk), or on sc scan. A pass that throws turns the voxel pass off for the world (logged once):
        /// the model-block counts go on.
        /// </summary>
        private static void VoxelCrops(Chunk ch, long key, int cx, int cz, Vector3i home, int r, bool force, out int food, out int med, out int other)
        {
            food = med = other = 0;
            if (!voxelPays || voxelBroken || voxelKinds == null) return;
            ScanState st = homes.Current;
            float now = Time.unscaledTime;
            VoxelCount vc;
            if (st.Voxel.TryGetValue(key, out vc) && !force && ReferenceEquals(vc.Chunk, ch) && now < vc.Due)
            {
                food = vc.Food; med = vc.Med; other = vc.Other;
                return;
            }
            long t0 = Stopwatch.GetTimestamp();
            int layers;
            Vector3i crop;
            bool hasCrop;
            try { VoxelPass(ch, cx, cz, home, r, out food, out med, out other, out layers, out crop, out hasCrop); }
            catch (Exception e)
            {
                voxelBroken = true;
                food = med = other = 0;
                ScLog.Once("scan-voxel", "scan: the pass over the block layers for the billboard crops failed and is off for this world (the model-block crops still count): " + e);
                return;
            }
            st.LastVoxelChunks++;
            st.LastVoxelLayers += layers;
            st.LastVoxelMs += (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
            if (vc == null) { vc = new VoxelCount(); st.Voxel[key] = vc; }
            vc.Chunk = ch;
            vc.Food = food; vc.Med = med; vc.Other = other;
            vc.Crop = crop; vc.HasCrop = hasCrop;          // round TG1
            uint h = unchecked((uint)(key ^ (key >> 32)) * 2654435761u);
            vc.Due = now + VoxelSeconds * (0.75f + 0.5f * ((h >> 22) / 1024f));
        }

        /// <summary>
        /// Round FP1: one pass over a chunk's block layers (Chunk.m_BlockLayers, 4 blocks high each) for the voxel crop types,
        /// parents only (the child cells of a 1,2,1 plant are skipped), inside the zone (and ScanRadius). Cheap by design: no
        /// BlockValue is built; a layer that is empty, or holds only block ids under 256 (no 24-bit array: plain terrain, as
        /// nearly every underground layer is), is skipped whole; nothing above the chunk's highest block (its height map) is
        /// read; per cell, two array reads and a table lookup. layers = the layers read.
        /// </summary>
        private static void VoxelPass(Chunk ch, int cx, int cz, Vector3i home, int r, out int food, out int med, out int other, out int layers,
                                      out Vector3i crop, out bool hasCrop)
        {
            food = med = other = layers = 0;
            crop = Vector3i.zero;                  // round TG1: the first crop's cell (the base tour)
            hasCrop = false;
            ChunkBlockLayer[] all = ch.m_BlockLayers;
            byte[] vk = voxelKinds;
            if (all == null || vk == null) return;
            int top = Math.Min(all.Length - 1, ch.GetMaxHeight() >> 2);
            int x0 = cx << 4, z0 = cz << 4;
            for (int li = 0; li <= top; li++)
            {
                ChunkBlockLayer layer = all[li];
                if (layer == null) continue;
                byte[] up = layer.m_Upper24Bits;
                if (up == null && !voxelLowIds) continue;            // every id in it is under 256: no crop type there
                byte[] lo = layer.m_Lower8Bits;
                if ((lo != null && lo.Length < 1024) || (up != null && up.Length < 3072)) continue;   // not the layout this reads
                int same = layer.lower8BitSameValue;
                layers++;
                for (int o = 0; o < 1024; o++)
                {
                    int id = lo != null ? lo[o] : same;
                    int b = o * 3;
                    if (up != null) id |= up[b] << 8;
                    if (id <= 0 || id >= vk.Length) continue;
                    byte kind = vk[id];
                    if (kind == KNone) continue;
                    if (up != null && (up[b + 2] & ChildByteMask) != 0) continue;     // a child cell: its parent is the one counted
                    int x = x0 + (o & 15), z = z0 + ((o >> 4) & 15), y = (li << 2) + (o >> 8);
                    if (r > 0 && (Math.Abs(x - home.x) > r || Math.Abs(z - home.z) > r)) continue;
                    if (!ScZone.Contains(new Vector3i(x, y, z))) continue;
                    if (!hasCrop) { crop = new Vector3i(x, y, z); hasCrop = true; }      // round TG1
                    if (kind == KMedCrop) med++;
                    else if (kind == KOtherCrop) other++;
                    else food++;
                }
            }
        }

        /// <summary>
        /// A bed: any sleeping-bag class block (what vanilla uses for bedrolls, king beds and bunk beds, and
        /// what bed mods copy) when BedsBySleepingBag is on, or a BedBlocks name prefix; never a placement
        /// helper (it never exists in the world) nor a BedBlocksExclude prefix (a bare bunk frame, a rolled-up
        /// mattress).
        /// </summary>
        public static bool IsBed(Block b, string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            if (name.IndexOf("Helper", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            for (int i = 0; i < ScConfig.BedBlocksExclude.Count; i++)
                if (name.StartsWith(ScConfig.BedBlocksExclude[i], StringComparison.OrdinalIgnoreCase)) return false;
            if (ScConfig.BedsBySleepingBag && b is BlockSleepingBag) return true;
            for (int i = 0; i < ScConfig.BedBlocks.Count; i++)
                if (name.StartsWith(ScConfig.BedBlocks[i], StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public static bool IsFacility(string name)
        {
            for (int i = 0; i < ScConfig.FacilityBlocks.Count; i++)
            {
                if (string.Equals(name, ScConfig.FacilityBlocks[i], StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        public static bool IsDefense(string name)
        {
            for (int i = 0; i < ScConfig.OutpostDefenseBlocks.Count; i++)
                if (name.StartsWith(ScConfig.OutpostDefenseBlocks[i], StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static readonly HashSet<long> areaPending = new HashSet<long>();

        /// <summary>
        /// An outpost's investment: beds, facilities, crops and defenses whose model block stands inside the XZ box
        /// (inclusive) - into[0..3]. False (into untouched) while any chunk of the box is not loaded and settled.
        /// </summary>
        public static bool CountArea(int xMin, int xMax, int zMin, int zMax, int[] into)
        {
            bool complete;
            return Sweep(xMin, xMax, int.MinValue, int.MaxValue, zMin, zMax, into, false, out complete);
        }

        /// <summary>
        /// The same counts within a Y band too (all bounds inclusive), over the chunks that ARE loaded and settled; the
        /// rest are skipped and complete says whether any were. False only when it cannot count at all. ScSleep's beds:
        /// 0-XNPCCore can only claim a bed in a loaded chunk, so a partial count is the true answer for tonight.
        /// </summary>
        public static bool CountAreaLoaded(int xMin, int xMax, int yMin, int yMax, int zMin, int zMax, int[] into, out bool complete)
        {
            return Sweep(xMin, xMax, yMin, yMax, zMin, zMax, into, true, out complete);
        }

        private static bool Sweep(int xMin, int xMax, int yMin, int yMax, int zMin, int zMax, int[] into, bool skipUnready, out bool complete)
        {
            complete = true;
            World w = ScCommunity.World;
            if (w == null || !EnsureTable()) return false;
            areaPending.Clear();
            List<long> fresh = w.newlyLoadedChunksThisUpdate;
            if (fresh != null) lock (fresh) { for (int i = 0; i < fresh.Count; i++) areaPending.Add(fresh[i]); }
            int beds = 0, facilities = 0, crops = 0, defenses = 0;
            byte[] k = kinds;
            for (int cx = World.toChunkXZ(xMin); cx <= World.toChunkXZ(xMax); cx++)
            {
                for (int cz = World.toChunkXZ(zMin); cz <= World.toChunkXZ(zMax); cz++)
                {
                    Chunk ch = w.GetChunkSync(cx, cz) as Chunk;
                    if (ch == null || ch.NeedsDecoration || ch.InProgressUnloading || areaPending.Contains(WorldChunkCache.MakeChunkKey(cx, cz)))
                    {
                        if (!skipUnready) return false;
                        complete = false;
                        continue;
                    }
                    var stubs = ch.blockEntityStubs;
                    if (stubs == null) continue;
                    List<BlockEntityData> list = stubs.list;
                    for (int i = 0; i < list.Count; i++)
                    {
                        BlockEntityData d = list[i];
                        if (d == null) continue;
                        BlockValue bv = d.blockValue;
                        if (bv.ischild) continue;
                        int t = bv.type;
                        if (t <= 0 || t >= k.Length || k[t] == KNone) continue;
                        Vector3i p = d.pos;
                        if (p.x < xMin || p.x > xMax || p.z < zMin || p.z > zMax || p.y < yMin || p.y > yMax) continue;
                        switch (k[t])
                        {
                            case KBed: beds++; break;
                            case KFacility: facilities++; break;
                            case KCrop: case KMedCrop: case KOtherCrop: crops++; break;   // round FP1: every kind, never a wild one
                            case KDefense: defenses++; break;
                        }
                    }
                }
            }
            into[0] = beds; into[1] = facilities; into[2] = crops; into[3] = defenses;
            return true;
        }

        /// <summary>A crop that counts (food, medicinal or other): grown from a seed, never a wild one (CropKind).</summary>
        public static bool IsCrop(string name) { return CropKind(name) >= CropFood; }

        /// <summary>Round FP1: CropKind's answers.</summary>
        public const int CropNone = 0, CropWild = 1, CropFood = 2, CropMedicinal = 3, CropOther = 4;

        /// <summary>The ripe stage a seed grows into in vanilla: plantedX3HarvestPlayer.</summary>
        private const string PlayerSuffix = "HarvestPlayer";

        /// <summary>
        /// Round FP1 (the user 2026-12-01): what a block name is as a crop, with nothing known of the other blocks (a plain
        /// ...Harvest block is wild): CropKind(name, false, true).
        /// </summary>
        public static int CropKind(string name) { return CropKind(name, false, true); }

        /// <summary>
        /// Round FP1 (the user 2026-12-01): what a block name is as a crop. CropNone: not a crop - no "planted" prefix, a helper
        /// anywhere in the name (plantedYucca3HarvestRandomHelper), a name ending in Dead, DeadSmall, DeadMedium or Deco
        /// (plantedCornDeadSmall, plantedCorn2Deco), or a plantedtree... block (plantedtreeGrassSeed1) - the review: only those
        /// ends, so a modded plantedDeadNettle1 or plantedTeaTree1 is a crop. CropWild: a name ending in Harvest but not
        /// HarvestPlayer - the ripe crop biomes and buildings place (plantedCorn3Harvest), which never counts; a seed grows
        /// plantedX1 -> plantedX2 -> plantedX3HarvestPlayer. The review's exception: such a block counts when a growing plant grows
        /// into it (grownInto) and its family has no ...HarvestPlayer block (familyHasPlayer false) - an older-style modded
        /// crop whose ripe stage is the plain block, which would otherwise count while growing and stop when ripe. Vanilla's
        /// snowberry stays wild: its stage 2 grows into the plain block, but plantedSnowberry3HarvestPlayer exists. Else the
        /// crop's family (CropFamily) sorts it: MedicinalCrops, OtherCrops, and every other one is food.
        /// </summary>
        public static int CropKind(string name, bool grownInto, bool familyHasPlayer)
        {
            if (string.IsNullOrEmpty(name) || !name.StartsWith("planted", StringComparison.OrdinalIgnoreCase)) return CropNone;
            if (name.IndexOf("Helper", StringComparison.OrdinalIgnoreCase) >= 0) return CropNone;
            if (name.EndsWith("Dead", StringComparison.OrdinalIgnoreCase) || name.EndsWith("DeadSmall", StringComparison.OrdinalIgnoreCase)
                || name.EndsWith("DeadMedium", StringComparison.OrdinalIgnoreCase)) return CropNone;
            if (name.EndsWith("Deco", StringComparison.OrdinalIgnoreCase)) return CropNone;
            if (name.StartsWith("plantedtree", StringComparison.OrdinalIgnoreCase)) return CropNone;   // plantedtreeGrassSeed etc.
            // ...HarvestPlayer ends in Player, so this is the plain ripe block
            if (name.EndsWith("Harvest", StringComparison.OrdinalIgnoreCase) && !(grownInto && !familyHasPlayer)) return CropWild;
            string family = CropFamily(name);
            if (InList(ScConfig.MedicinalCrops, family)) return CropMedicinal;
            if (InList(ScConfig.OtherCrops, family)) return CropOther;
            return CropFood;
        }

        /// <summary>
        /// Round FP1: a crop's family - its name after "planted", without a trailing HarvestPlayer or Harvest and then the stage
        /// digits: plantedAloe3HarvestPlayer, plantedAloe1 and plantedAloe3Harvest are all Aloe; plantedGraceCorn2 is GraceCorn.
        /// </summary>
        public static string CropFamily(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            string f = name.StartsWith("planted", StringComparison.OrdinalIgnoreCase) ? name.Substring(7) : name;
            if (f.EndsWith("HarvestPlayer", StringComparison.OrdinalIgnoreCase)) f = f.Substring(0, f.Length - 13);
            else if (f.EndsWith("Harvest", StringComparison.OrdinalIgnoreCase)) f = f.Substring(0, f.Length - 7);
            int end = f.Length;
            while (end > 0 && char.IsDigit(f[end - 1])) end--;
            return f.Substring(0, end);
        }

        private static bool InList(List<string> list, string family)
        {
            for (int i = 0; i < list.Count; i++)
                if (string.Equals(list[i], family, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        // ---- the community window's bed line ----

        /// <summary>"Beds 12 for 2 survivors - 10 spare (+10 morale)", never null. E6: an ally's Overflow Barracks counts (and is named).</summary>
        public static string BedLine()
        {
            if (!ScRegistry.Ready) return "";          // round MP1: a read - a client shows the server's copy (ScMirror)
            int m = ScRegistry.Members.Count, b = ScEncAllies.TotalBeds();
            int term = ScMorale.Compute().Beds;
            string s;
            if (m == 0) s = string.Format(Localization.Get("scBedsNoMembers"), b);
            else if (b < m) s = string.Format(Localization.Get("scBedsShort"), b, m, m - b, term);
            else if (b > m) s = string.Format(Localization.Get("scBedsSpare"), b, m, b - m, term);
            else s = string.Format(Localization.Get("scBedsExact"), b, m, term);
            int allies = ScEncAllies.ExtraBeds();
            if (allies > 0) s += " " + string.Format(Localization.Get("scMoraleBedsAllies"), allies);
            if (Missing() > 0) s += " - " + Localization.Get("scBedsPartial");
            return s;
        }

        /// <summary>Round MP1: LastMissing, the server's on a client (its scan never runs there).</summary>
        public static int Missing() { return ScMirror.Active ? ScMirror.Int("scanmissing") : LastMissing; }

        public static string BedColor()
        {
            if (!ScRegistry.Ready) return "200,200,200,255";   // round MP1: a read (as BedLine)
            int m = ScRegistry.Members.Count;
            if (m == 0) return "200,200,200,255";
            return ScEncAllies.TotalBeds() < m ? "255,140,120,255" : "170,220,170,255";
        }
    }
}
