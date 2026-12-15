using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round SP1 (2026-12-15): a survivor's own area kept loaded. A survivor body whose chunk sat on the edge of a player's
    /// loaded area was unloaded and built again every time the player crossed a chunk line that way (one 11 times in 13
    /// minutes, another 5 times in 3), and each build is 40 to 110 ms of one frame: the hitch after "[EntityAsync] force
    /// spawning pending entity" in the log.
    ///
    /// How vanilla lets an area go (3.5): ChunkManager.DetermineChunksToLoad (ChunkManager.cs:1175-1291) holds the union of
    /// every chunk observer's rings 0..viewDim+1 (1193-1199, 1224-1242); the moment any observer changes chunk it marks every
    /// loaded chunk outside that union and removes it in the same call (1256-1278), with no delay and no margin. The chunk's
    /// OnUnload (Chunk.cs:3296-3331) finishes any body still being built there (WaitForComplete, 3314-3324) and unloads every
    /// entity on it (World.UnloadEntities, 3325-3331). When the chunk loads again its entity stubs are built again from the
    /// save (Chunk.OnLoad 3265-3294, SpawnEntityAsync 3357-3371). A player's own observer has viewDim = the view distance
    /// (GameManager.cs:2123 the host's, at most 12; 3438 a remote player's, never visual; 3522 a client's own).
    ///
    /// This holds a small observer of its own around each such body (GameManager.AddChunkObserver, the same mechanism as the home
    /// hold and vanilla's air drops). A hold starts only while the body is inside some player's own loaded area (no more than
    /// Lead chunks inside its edge), or for a body that already had one or joined one; a body that never stood inside a
    /// player's area or a hold's core gets none, and no hold is ever centered more than NpcKeepLoadedMargin chunks past a
    /// player's edge (review SP1-d N-a). It is kept while any player's loaded area reaches to within NpcKeepLoadedMargin chunks of the body,
    /// and let go when none does, when the body dies, despawns, unloads or gets into a vehicle, at the cap (NpcKeepLoadedMax:
    /// holds that exist first) and at world shutdown. Host only, main thread, once a second and on the frame a framework body
    /// enters the world.
    ///
    /// The hold's size: viewDim 2, rings 0..3 around its chunk (7 x 7 chunks). A chunk is lit only when its 8 neighbors are
    /// loaded and decorated (ChunkManager.cs:789-797) and meshed only when its 8 neighbors are lit (1046), so a hold of viewDim d
    /// meshes rings 0..d-1. Entity.CanUpdateEntity (Entity.cs:3672-3694) stops a body whose chunk, or the chunk one block to any
    /// side, has no collision mesh yet (Chunk.GetAvailable = IsCollisionMeshGenerated, Chunk.cs:687): viewDim 1 would mesh the
    /// body's chunk alone, and a body in its outer block row would freeze; 2 is the smallest that meshes the body's chunk and the
    /// eight around it. A body keeps the hold it has while it stands in that hold's meshed 3 x 3 core at least CoreInset blocks
    /// from the core's outer edge (so the block to each side of it is meshed too); only past that does the hold move (a new one
    /// centered on the body's chunk, the old one dropped in the same pass), so a survivor pacing across a chunk line does not
    /// move it: each move loads and unloads a 7-chunk strip three rings out, and Chunk.OnUnload force-finishes any build still
    /// pending there (Chunk.cs:3314-3324). A body standing in another hold's core joins that hold instead of making its own.
    /// Visual meshes when the host's own player is one of the players near it (vanilla builds them for the local player's own
    /// observer only), collision meshes only otherwise (a dedicated server, or a hold kept for a remote player: vanilla makes
    /// those for chunks with an entity on or next to them, ChunkManager.cs:1051).
    ///
    /// Remote players: the server's hold does not reach their games. A client builds a body when the server starts sending it
    /// (NetEntityDistributionEntry.updatePlayerEntity, NetEntityDistributionEntry.cs:111-148: within trackingDistanceThreshold,
    /// 80 m for EntityNPC, NetEntityDistribution.cs:54-71) and drops it the moment the player is past that, with no margin
    /// (and a remote world never unloads entities with a chunk: Chunk.cs:3311). Patches_NpcHold.Patch_TrackKeep keeps a
    /// framework body sent to a player who already has it until the player is NpcKeepLoadedMargin x 16 m past the 80 m.
    /// </summary>
    public static class ScNpcHold
    {
        /// <summary>The hold's viewDim: rings 0..3 loaded (7 x 7 chunks), 0..2 lit, 0..1 (3 x 3) meshed.</summary>
        internal const int HoldViewDim = 2;
        /// <summary>A hold starts when the body is this many chunks inside a player's loaded edge, or nearer the edge (never past it).</summary>
        private const int Lead = 2;
        /// <summary>
        /// A body keeps its hold while it stands at least this many blocks inside the hold's meshed 3 x 3 core. Half a chunk
        /// (delta review SF1): the check runs once a second, and with 2 a walking survivor reached the core's last block row
        /// between passes, where CanUpdateEntity (the block to each side) stopped it until the hold moved; 8 leaves at least 7
        /// meshed blocks, more than anyone covers in a second, and still moves the hold only once per 16 blocks of straight walking.
        /// </summary>
        private const int CoreInset = 8;
        private const float CheckSeconds = 1f;
        private const float WakeSeconds = 0.25f;

        private sealed class Hold
        {
            public long Key;
            public int Cx, Cz;
            public ChunkManager.ChunkObserver Observer;
            public bool Visual;
            public float Since;
            /// <summary>Chunks past the nearest player's loaded edge at the last pass (negative: inside it).</summary>
            public int Excess;
            public bool Seen;
            public bool LocalWants;
            public readonly List<int> Ids = new List<int>(2);
        }

        private struct Want
        {
            public long Key;
            public int Cx, Cz;
            public int Excess;
            public bool Local;
            public EntityAlive Body;
            /// <summary>The cap's order: 0 on a hold that exists, 1 past every player's loaded edge, 2 inside a player's area.</summary>
            public int Rank;
        }

        private struct Keeper
        {
            public int Cx, Cz, R;
            public bool Local;
        }

        /// <summary>
        /// Who keeps a hold at the cap: holds that exist first (nearest first), then bodies past every player's loaded edge, which
        /// unload the moment they have none (nearest first), then bodies inside a player's area, the one nearest its edge first
        /// (vanilla keeps the deeper ones loaded anyway).
        /// </summary>
        private sealed class WantOrder : IComparer<Want>
        {
            public int Compare(Want a, Want b)
            {
                int c = a.Rank.CompareTo(b.Rank);
                if (c != 0) return c;
                c = a.Rank == 2 ? b.Excess.CompareTo(a.Excess) : a.Excess.CompareTo(b.Excess);
                return c != 0 ? c : a.Key.CompareTo(b.Key);
            }
        }

        private static readonly Dictionary<long, Hold> holds = new Dictionary<long, Hold>();
        private static readonly List<Want> wants = new List<Want>();
        private static readonly List<Keeper> keepers = new List<Keeper>();
        private static readonly List<ChunkManager.ChunkObserver> homeObservers = new List<ChunkManager.ChunkObserver>();
        private static readonly List<long> dropKeys = new List<long>();
        private static readonly WantOrder order = new WantOrder();
        /// <summary>Each held body's hold (body id to the hold's key): this pass's, and the last pass's.</summary>
        private static Dictionary<int, long> heldNow = new Dictionary<int, long>();
        private static Dictionary<int, long> heldBefore = new Dictionary<int, long>();
        /// <summary>0-XNPCCore's own job-area holds (SdcsJobAreaObserver.observers, body id to observer), read once; null without it.</summary>
        private static Dictionary<int, ChunkManager.ChunkObserver> xnpcJobAreas;
        private static bool xnpcJobAreasLooked;
        private static World hooked;
        private static bool wake;
        private static float nextCheck, nextWake;
        /// <summary>For sc holds: holds made, moved with their body, and let go, since the world started.</summary>
        private static int made, movedCount, released;
        /// <summary>For sc holds: survivors the last pass left without a hold at the cap.</summary>
        private static int capped;

        /// <summary>Per world (GameStarting) and at its shutdown, with the world still there to take the observers back.</summary>
        public static void Reset()
        {
            ReleaseAll(null);
            Unhook();
            heldNow.Clear();
            heldBefore.Clear();
            Patches_NpcHold.Patch_TrackKeep.Reset();
            wake = false;
            nextCheck = 0f;
            nextWake = 0f;
            made = movedCount = released = capped = 0;
        }

        /// <summary>ModEvents.GameUpdate, every frame: a pass once a second, or on the frame after a framework body entered the world.</summary>
        public static void Update()
        {
            if (holds.Count == 0 && !ScConfig.NpcKeepLoaded) return;
            try
            {
                float now = Time.unscaledTime;
                if (now < nextCheck && !(wake && now >= nextWake)) return;
                wake = false;
                nextCheck = now + CheckSeconds;
                nextWake = now + WakeSeconds;
                World w = GameManager.Instance != null ? GameManager.Instance.World : null;
                if (w == null || !ScCommunity.IsHost) { ReleaseAll(null); return; }
                Hook(w);
                Pass(w);
            }
            catch (Exception e)
            {
                ScLog.Once("npchold-tick", e);
            }
        }

        private static void Pass(World w)
        {
            if (!ScConfig.NpcKeepLoaded) { ReleaseAll("NpcKeepLoaded is off"); return; }
            keepers.Clear();
            List<EntityPlayer> players = w.Players != null ? w.Players.list : null;
            if (players != null)
                for (int i = 0; i < players.Count; i++)
                {
                    EntityPlayer p = players[i];
                    ChunkManager.ChunkObserver o = p != null ? p.ChunkObserver : null;
                    if (o == null) continue;
                    keepers.Add(new Keeper
                    {
                        Cx = World.toChunkXZ(Utils.Fastfloor(o.position.x)),
                        Cz = World.toChunkXZ(Utils.Fastfloor(o.position.z)),
                        R = o.viewDim + 1,
                        Local = p is EntityPlayerLocal
                    });
                }
            if (keepers.Count == 0) { ReleaseAll("no player in the world"); return; }

            ScHomeHold.Observers(homeObservers);
            int margin = ScConfig.NpcKeepLoadedMargin;
            wants.Clear();
            List<EntityAlive> alives = w.EntityAlives;
            for (int i = 0; i < alives.Count; i++)
            {
                EntityAlive e = alives[i];
                if (!Relevant(e)) continue;
                float px = e.position.x, pz = e.position.z;
                int cx = World.toChunkXZ(Utils.Fastfloor(px));
                int cz = World.toChunkXZ(Utils.Fastfloor(pz));
                int best = int.MaxValue;
                bool local = false;
                for (int k = 0; k < keepers.Count; k++)
                {
                    Keeper kp = keepers[k];
                    int d = Math.Max(Math.Abs(cx - kp.Cx), Math.Abs(cz - kp.Cz)) - kp.R;
                    if (d < best) best = d;
                    if (kp.Local && d <= margin) local = true;
                }
                // the hold it had while it stands well inside that hold's meshed core, else one whose core it stands in (no new area)
                long prevKey;
                bool wasHeld = heldNow.TryGetValue(e.entityId, out prevKey);   // still the last pass's map (swapped below)
                Hold on = null;
                if (wasHeld && holds.TryGetValue(prevKey, out on) && !InCore(on, px, pz)) on = null;
                if (on == null) on = CoreHolding(px, pz);
                // a hold starts only for a body inside some player's own loaded area (excess 0 or less); one that has a hold keeps
                // it out to the margin, and stays a ring deeper inside before it is let go, so a player at either line does not make
                // and drop it. A body that never stood inside a player's area or a hold's core gets none, and no hold is ever
                // centered more than the margin past a player's edge (a body that joined a hold and walks out of its core gets
                // its own there, within that same margin).
                bool continuing = wasHeld || on != null;
                int inner = continuing ? -Lead - 1 : -Lead;
                int outer = continuing ? margin : 0;
                if (best < inner || best > outer) continue;
                if (InHomeHold(cx, cz)) continue;                 // the home hold keeps it loaded and meshed already
                if (on != null)
                    wants.Add(new Want { Key = on.Key, Cx = on.Cx, Cz = on.Cz, Excess = best, Local = local, Body = e, Rank = 0 });
                else
                    wants.Add(new Want { Key = WorldChunkCache.MakeChunkKey(cx, cz), Cx = cx, Cz = cz, Excess = best, Local = local, Body = e,
                                         Rank = best > 0 ? 1 : 2 });
            }
            wants.Sort(order);

            // a hold keeps last pass's ids until this pass takes it again, so one dropped below can tell its bodies moved on
            foreach (KeyValuePair<long, Hold> kv in holds) { kv.Value.Seen = false; kv.Value.LocalWants = false; }
            Dictionary<int, long> swap = heldBefore; heldBefore = heldNow; heldNow = swap;
            heldNow.Clear();
            int cap = Math.Max(1, ScConfig.NpcKeepLoadedMax);
            int kept = 0;
            capped = 0;
            float now = Time.unscaledTime;
            for (int i = 0; i < wants.Count; i++)
            {
                Want x = wants[i];
                Hold h;
                bool fresh = !holds.TryGetValue(x.Key, out h);
                if (fresh || !h.Seen)
                {
                    if (kept >= cap) { capped++; continue; }
                    kept++;
                    if (fresh)
                    {
                        h = new Hold { Key = x.Key, Cx = x.Cx, Cz = x.Cz, Since = now };
                        holds[x.Key] = h;
                    }
                    h.Seen = true;
                    h.Excess = x.Excess;
                    h.Ids.Clear();
                }
                h.Ids.Add(x.Body.entityId);
                heldNow[x.Body.entityId] = h.Key;
                if (x.Local) h.LocalWants = true;
            }

            // new and re-flagged observers first, the dropped ones after, so a chunk two holds share is never let go between them
            bool dedicated = GameManager.IsDedicatedServer;
            foreach (KeyValuePair<long, Hold> kv in holds)
            {
                Hold h = kv.Value;
                if (!h.Seen) continue;
                bool visual = !dedicated && h.LocalWants;
                if (h.Observer != null && h.Visual == visual) continue;
                ChunkManager.ChunkObserver old = h.Observer;
                Vector3 center = new Vector3(h.Cx * 16 + 8, 0f, h.Cz * 16 + 8);
                h.Observer = GameManager.Instance.AddChunkObserver(center, visual, HoldViewDim, -1);
                h.Visual = visual;
                if (old != null)
                {
                    RemoveObserver(old);
                    ScLog.Verbose("npc hold: chunk " + h.Cx + "," + h.Cz + " now " + (visual ? "with visual meshes" : "with collision meshes only"));
                    continue;
                }
                made++;
                if (AllHeldBefore(h)) { movedCount++; ScLog.Verbose("npc hold: moved to chunk " + h.Cx + "," + h.Cz + " with " + Names(w, h)); }
                else ScLog.Out("npc hold: keeping the area around " + Names(w, h) + " loaded (chunk " + h.Cx + "," + h.Cz + ", "
                               + Edge(h.Excess) + (visual ? ", visual meshes" : ", collision meshes") + ")");
            }
            dropKeys.Clear();
            foreach (KeyValuePair<long, Hold> kv in holds) if (!kv.Value.Seen) dropKeys.Add(kv.Key);
            for (int i = 0; i < dropKeys.Count; i++)
            {
                Hold h = holds[dropKeys[i]];
                holds.Remove(dropKeys[i]);
                if (h.Observer == null) continue;
                RemoveObserver(h.Observer);
                h.Observer = null;
                released++;
                if (!LastIdsHeldNow(h))
                    ScLog.Out("npc hold: let go of chunk " + h.Cx + "," + h.Cz + " (held " + (int)(now - h.Since) + " s; its survivor is "
                              + "farther than " + margin + " chunk(s) past every player's loaded area, deep inside one, gone, dead, in a vehicle, "
                              + "or over the cap of " + cap + ")");
            }
        }

        /// <summary>
        /// The bodies this keeps loaded: SCore's framework NPCs (EntityAliveSDX, EntityAliveSDXV4) on an SDCS body - SC's survivors of
        /// every kind (strangers, prospects, members, guests, enclave people, raiders) and 0-XNPCCore's own on the same body. A
        /// vanilla trader is not one: its body is a plain prefab, cheap to build, and it stands in a trader area vanilla manages.
        /// Nor is a body in a vehicle (driving or riding): 0-XNPCCore holds a lone driver's area itself (SdcsDriveChunkHold), a
        /// driver would move a hold of SC's every second, and a rider goes where its driver goes. Nor one 0-XNPCCore keeps a job
        /// area loaded for (SdcsJobAreaObserver: a hired NPC in loot mode).
        /// </summary>
        private static bool Relevant(EntityAlive e)
        {
            return e != null && ScNpc.IsFramework(e) && !e.IsDead() && !e.IsMarkedForUnload() && e.emodel is EModelSDCS
                   && e.AttachedToEntity == null && !XnpcJobArea(e.entityId);
        }

        /// <summary>
        /// 0-XNPCCore keeps this body's job area loaded (its SdcsJobAreaObserver.observers, a private static readonly dictionary read
        /// once by reflection: the same instance for the whole game). False without that 0-XNPCCore.
        /// </summary>
        private static bool XnpcJobArea(int id)
        {
            if (!xnpcJobAreasLooked)
            {
                xnpcJobAreasLooked = true;
                try
                {
                    Type t = ScTypes.Find("SdcsJobAreaObserver");
                    FieldInfo f = t != null ? t.GetField("observers", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static) : null;
                    xnpcJobAreas = f != null ? f.GetValue(null) as Dictionary<int, ChunkManager.ChunkObserver> : null;
                    if (xnpcJobAreas == null)
                        ScLog.Verbose("npc hold: 0-XNPCCore's job-area holds not found - a hired NPC in loot mode may get a hold of SC's too");
                }
                catch (Exception e)
                {
                    ScLog.Once("npchold-jobarea", e);
                }
            }
            return xnpcJobAreas != null && xnpcJobAreas.Count > 0 && xnpcJobAreas.ContainsKey(id);
        }

        /// <summary>Does a body here stand in this hold's meshed 3 x 3 core, at least CoreInset blocks from its outer edge?</summary>
        private static bool InCore(Hold h, float px, float pz)
        {
            return px >= (h.Cx - 1) * 16 + CoreInset && px <= (h.Cx + 2) * 16 - CoreInset
                && pz >= (h.Cz - 1) * 16 + CoreInset && pz <= (h.Cz + 2) * 16 - CoreInset;
        }

        /// <summary>A hold (from the last pass) whose core a body here stands in, or null.</summary>
        private static Hold CoreHolding(float px, float pz)
        {
            foreach (KeyValuePair<long, Hold> kv in holds)
                if (kv.Value.Observer != null && InCore(kv.Value, px, pz)) return kv.Value;
            return null;
        }

        /// <summary>Is this chunk in the meshed core of a home hold (rings 0..viewDim-1 around its center)?</summary>
        private static bool InHomeHold(int cx, int cz)
        {
            for (int i = 0; i < homeObservers.Count; i++)
            {
                ChunkManager.ChunkObserver o = homeObservers[i];
                int ox = World.toChunkXZ(Utils.Fastfloor(o.position.x));
                int oz = World.toChunkXZ(Utils.Fastfloor(o.position.z));
                if (Math.Max(Math.Abs(cx - ox), Math.Abs(cz - oz)) <= o.viewDim - 1) return true;
            }
            return false;
        }

        private static bool AllHeldBefore(Hold h)
        {
            if (h.Ids.Count == 0) return false;
            for (int i = 0; i < h.Ids.Count; i++) if (!heldBefore.ContainsKey(h.Ids[i])) return false;
            return true;
        }

        /// <summary>A dropped hold whose bodies are all held elsewhere now moved with them (its Ids are still the last pass's).</summary>
        private static bool LastIdsHeldNow(Hold h)
        {
            if (h.Ids.Count == 0) return false;
            for (int i = 0; i < h.Ids.Count; i++) if (!heldNow.ContainsKey(h.Ids[i])) return false;
            return true;
        }

        private static string Edge(int excess)
        {
            if (excess > 0) return excess + " chunk(s) past the nearest player's loaded area";
            if (excess == 0) return "on the edge of the nearest player's loaded area";
            return (-excess) + " chunk(s) inside the edge of the nearest player's loaded area";
        }

        private static string Names(World w, Hold h)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < h.Ids.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                EntityAlive e = ScNpc.Loaded(w, h.Ids[i]) as EntityAlive;
                sb.Append(e != null ? ScCommunity.DisplayName(e) : "?").Append(" (").Append(h.Ids[i]).Append(')');
            }
            return sb.ToString();
        }

        private static void RemoveObserver(ChunkManager.ChunkObserver o)
        {
            try
            {
                if (o != null && GameManager.Instance != null && GameManager.Instance.World != null) GameManager.Instance.RemoveChunkObserver(o);
            }
            catch (Exception e)
            {
                ScLog.Once("npchold-release", e);
            }
        }

        private static void ReleaseAll(string why)
        {
            // delta review N-b: no hold survives this, so neither may the bodies' record of one (a stale id would count as
            // already held on the next real pass and could start a hold past the edge)
            heldNow.Clear();
            heldBefore.Clear();
            if (holds.Count == 0) return;
            int n = 0;
            foreach (KeyValuePair<long, Hold> kv in holds)
            {
                if (kv.Value.Observer == null) continue;
                RemoveObserver(kv.Value.Observer);
                kv.Value.Observer = null;
                n++;
            }
            holds.Clear();
            released += n;
            if (why != null && n > 0) ScLog.Out("npc hold: let go of all " + n + " held area(s) (" + why + ")");
        }

        private static void Hook(World w)
        {
            if (hooked == w) return;
            Unhook();
            w.EntityLoadedDelegates += OnEntityLoaded;      // World.SpawnEntityInWorld, before the body's first update
            hooked = w;
        }

        private static void Unhook()
        {
            if (hooked != null) { try { hooked.EntityLoadedDelegates -= OnEntityLoaded; } catch (Exception) { } }
            hooked = null;
        }

        /// <summary>A framework body entered the world: a pass on the next frame that may, so one on the edge is held at once.</summary>
        private static void OnEntityLoaded(Entity e)
        {
            if (ScNpc.IsFramework(e)) wake = true;
        }

        // ------------------------------------------------------------------ sc holds ----

        /// <summary>sc holds: the settings, every hold, the home holds, and the bodies kept sent to remote players past vanilla's range.</summary>
        internal static void Report(Action<string> output)
        {
            World w = GameManager.Instance != null ? GameManager.Instance.World : null;
            float now = Time.unscaledTime;
            output("npc holds (round SP1): NpcKeepLoaded " + ScConfig.NpcKeepLoaded + ", margin " + ScConfig.NpcKeepLoadedMargin
                   + " chunk(s), at most " + ScConfig.NpcKeepLoadedMax + " held, each " + (2 * HoldViewDim + 3) + " x " + (2 * HoldViewDim + 3)
                   + " chunks (viewDim " + HoldViewDim + ")" + (ScCommunity.IsHost ? "" : " - this machine is a client: the server holds them"));
            output("  " + holds.Count + " held now; since the world started " + made + " made (" + movedCount + " moved with their survivor), "
                   + released + " let go, " + capped + " left out at the cap");
            if (w != null)
            {
                foreach (KeyValuePair<long, Hold> kv in holds)
                {
                    Hold h = kv.Value;
                    output("  chunk " + h.Cx + "," + h.Cz + " (blocks " + (h.Cx * 16) + "," + (h.Cz * 16) + "): " + Names(w, h) + " - " + Edge(h.Excess)
                           + ", " + (h.Visual ? "visual" : "collision") + " meshes, held " + (int)(now - h.Since) + " s");
                }
                homeObservers.Clear();
                ScHomeHold.Observers(homeObservers);
                for (int i = 0; i < homeObservers.Count; i++)
                {
                    ChunkManager.ChunkObserver o = homeObservers[i];
                    output("  home hold at " + (int)o.position.x + "," + (int)o.position.z + " (viewDim " + o.viewDim + "): survivors in its "
                           + (2 * o.viewDim - 1) + " x " + (2 * o.viewDim - 1) + " core need no hold of their own");
                }
                ReportTracking(w, output);
            }
        }

        /// <summary>The framework bodies sent to a remote player now past vanilla's range, kept by Patch_TrackKeep.</summary>
        private static void ReportTracking(World w, Action<string> output)
        {
            if (!ScCommunity.IsHost || w.entityDistributer == null) return;
            int n = 0;
            List<EntityAlive> alives = w.EntityAlives;
            for (int i = 0; i < alives.Count; i++)
            {
                EntityAlive e = alives[i];
                if (!ScNpc.IsFramework(e)) continue;
                NetEntityDistributionEntry entry = w.entityDistributer.FindEntry(e);
                if (entry == null) continue;
                foreach (EntityPlayer p in entry.trackedPlayers)
                {
                    if (p == null || p is EntityPlayerLocal) continue;
                    float dx = p.position.x - e.position.x, dz = p.position.z - e.position.z;
                    float d = Mathf.Sqrt(dx * dx + dz * dz);
                    if (d <= entry.trackingDistanceThreshold) continue;
                    n++;
                    output("  kept for a remote player: " + ScCommunity.DisplayName(e) + " (" + e.entityId + ") -> " + p.EntityName + " ("
                           + p.entityId + ") " + d.ToString("0", CultureInfo.InvariantCulture) + " m (vanilla lets go past "
                           + entry.trackingDistanceThreshold + " m)");
                }
            }
            output("  remote players: " + n + " survivor/player pair(s) kept past vanilla's range now (up to "
                   + (ScConfig.NpcKeepLoaded ? ScConfig.NpcKeepLoadedMargin * 16 : 0) + " m more); " + Patches_NpcHold.Patch_TrackKeep.Kept
                   + " time(s) a survivor stayed in a player's game past it since the game started");
        }
    }

    /// <summary>Round SP1: a remote player keeps a survivor body a little past vanilla's range (ScNpcHold).</summary>
    public static class Patches_NpcHold
    {
        /// <summary>
        /// NetEntityDistributionEntry.updatePlayerEntity(player) (NetEntityDistributionEntry.cs:111-148) starts sending an entity to a
        /// player within trackingDistanceThreshold (80 m for an NPC) and takes it off that player's game the moment the player is
        /// farther, so a client walking along that line builds the same survivor over and over. For a framework NPC already sent to a
        /// remote player and now no more than NpcKeepLoadedMargin x 16 m past that range, this skips vanilla's body for that call -
        /// the only thing it would do there is the removal. Anything else (within range, not sent yet, farther out, another kind of
        /// entity, the host's own player) runs vanilla as before. Every prefix still runs (HarmonyX ANDs their results), so SC's
        /// Patch_TrackStart and 0-XNPCCore's seat resend see no change and do nothing. Runs for every tracked entity and player on
        /// each pass: the first tests are two static reads and a type test.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_TrackKeep
        {
            /// <summary>For sc holds: keeps started (a survivor/player pair that went past the range and stayed), since the game started.</summary>
            internal static int Kept;
            /// <summary>The survivor/player pairs being kept now (entity id in the high half, player id in the low); per world.</summary>
            private static readonly HashSet<long> keeping = new HashSet<long>();

            /// <summary>ScNpcHold.Reset: a new world reuses entity ids.</summary>
            internal static void Reset() { keeping.Clear(); }

            public static MethodBase Target()
            {
                return AccessTools.DeclaredMethod(typeof(NetEntityDistributionEntry), "updatePlayerEntity", new[] { typeof(EntityPlayer) });
            }

            [HarmonyPrepare]
            public static bool Prepare()
            {
                if (Target() != null) return true;
                ScLog.Warn("NetEntityDistributionEntry.updatePlayerEntity not found - a remote player's game drops survivors at vanilla's range "
                           + "(game update?)");
                return false;
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return Target(); }

            [HarmonyPrefix]
            public static bool Prefix(NetEntityDistributionEntry __instance, EntityPlayer _ep)
            {
                if (!ScConfig.NpcKeepLoaded || ScConfig.NpcKeepLoadedMargin <= 0) return true;
                Entity t = __instance.trackedEntity;
                if (!(t is EntityAliveSDXV4 || t is EntityAliveSDX) || (object)_ep == null || _ep is EntityPlayerLocal) return true;
                try
                {
                    // vanilla's range test, as it makes it
                    float dx = _ep.position.x - (float)(__instance.encodedPos.x / 32);
                    float dz = _ep.position.z - (float)(__instance.encodedPos.z / 32);
                    float d2 = dx * dx + dz * dz;
                    float range = __instance.trackingDistanceThreshold;
                    float keep = range + ScConfig.NpcKeepLoadedMargin * 16f;
                    long pair = ((long)t.entityId << 32) | (uint)_ep.entityId;
                    // within range (vanilla sends it, or nothing to do), farther out (vanilla takes it off), or not sent yet
                    if (d2 <= range * range || d2 > keep * keep || !__instance.trackedPlayers.Contains(_ep))
                    {
                        if (keeping.Count > 0) keeping.Remove(pair);
                        return true;
                    }
                    if (keeping.Add(pair)) Kept++;                              // counted once per stretch past the range
                    return false;                                               // sent already, and stays sent
                }
                catch (Exception e)
                {
                    ScLog.Once("npchold-track", e);
                    return true;
                }
            }
        }
    }
}
