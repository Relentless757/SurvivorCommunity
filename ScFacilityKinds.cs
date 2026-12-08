using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FA1: one facility piece the home scan saw - its kind (ScFacilityKinds' table index), its world position (the parent
    /// cell), its rotation and its kind's extra (Aux: bit 0 lit, for a powered piece; round FA3a: a range target's lane, ScRange.PackAux).
    /// </summary>
    public struct FacPiece : IEquatable<FacPiece>
    {
        public byte Kind;
        public int X, Y, Z;
        public byte Rot;
        public int Aux;

        public FacPiece(byte kind, int x, int y, int z, byte rot, int aux)
        {
            Kind = kind; X = x; Y = y; Z = z; Rot = rot; Aux = aux;
        }

        public Vector3i Pos { get { return new Vector3i(X, Y, Z); } }

        public bool Equals(FacPiece o) { return Kind == o.Kind && X == o.X && Y == o.Y && Z == o.Z && Rot == o.Rot && Aux == o.Aux; }
        public override bool Equals(object o) { return o is FacPiece && Equals((FacPiece)o); }
        public override int GetHashCode() { return ((X * 397) ^ (Z * 31) ^ Y) * 7 + Kind; }
    }

    /// <summary>
    /// Round FA1: a kind of facility piece - which blocks are one (name prefixes, minus excludes; a placement helper never is),
    /// the facility it belongs to, whether it may anchor that facility's site, and whether it counts only while lit.
    /// </summary>
    public sealed class FacKind
    {
        /// <summary>Its value in the scan's table (1..255); 0 is "no piece".</summary>
        public byte Index;
        /// <summary>Its word in the save (facpieces=) and in faclv=: short, no ':', ';', ',', '|' or '/'.</summary>
        public string Id = "";
        /// <summary>The facility it belongs to (FacDef.Id).</summary>
        public string Facility = "";
        /// <summary>A piece of this kind can be the anchor of its facility's site.</summary>
        public bool Anchor;
        /// <summary>Counts only while lit: powered and switched on at the scan (its tile entity, as vanilla's PoweredLight reads it), kept as Aux bit 0.</summary>
        public bool Powered;
        /// <summary>Round KS1 (review nit): Lights out never holds it lit - it counts only while it really has power (the electric stoves).</summary>
        public bool NoHold;
        /// <summary>The block name prefixes, and the prefixes left out (the settings' lists).</summary>
        public Func<List<string>> Names, Excludes;
        /// <summary>Localization keys: "1 seat" and "{0} seats".</summary>
        public string OneKey = "", ManyKey = "";
        /// <summary>
        /// A later round's own Aux, read at the scan from the chunk, the piece's cell and its block (the range's lane length, a
        /// stove's plug): null = the default (Powered: the lit bit). Runs on the server's main thread, in the scan. Round KS1: a
        /// value below 0 means "not known now" and keeps the Aux the piece had at the last scan.
        /// </summary>
        public Func<Chunk, Vector3i, BlockValue, int> AuxOf;
        /// <summary>
        /// Round FA3a: does a piece count now (its Aux and rotation read by the kind's own rule: a range target only with a clear lane)?
        /// Null: always. One that does not counts nowhere (Off; OffIn in the chosen site), like an unlit powered piece. Pure.
        /// </summary>
        public Func<FacPiece, bool> Counts;
        /// <summary>
        /// Round FB1 fix F3: the part of Counts that no free undo changes - a range target's facing (a square rotation), not its
        /// lane. Asked instead of Counts in allOn's pass (the level the pieces give, user decision D5). Null: always. Pure.
        /// </summary>
        public Func<FacPiece, bool> Placed;
    }

    /// <summary>
    /// Round FA1: a facility made of pieces. Bounded: one site - an anchor piece and the pieces of the facility within Radius
    /// sideways (a square) and Span up or down of it; only the best site counts. Not bounded (the Latrine): every piece in the zone
    /// counts (capacity). Allowed: the level a site allows from its counted pieces by kind (in KindIdx's order), or for capacity
    /// the number that counts. Levels: bought levels 2..MaxLevel on top of a free level 1 (the Latrine has none).
    /// </summary>
    public sealed class FacDef
    {
        public string Id = "", NameKey = "";
        /// <summary>Its vanilla UI sprite (the checklist HUD's strip).</summary>
        public string Icon = "ui_game_symbol_workbench";
        public bool Bounded, Levels;
        public Func<int> Radius = () => 0, Span = () => 0, MaxLevel = () => 0;
        public Func<int[], int> Allowed = c => 0;
        /// <summary>Its kinds' table values, in the order every per-kind array of its FacState uses.</summary>
        public byte[] KindIdx = new byte[0];
        /// <summary>Server: what clients get besides the counts (faclv='s last field) - the Latrine's need and clean state.</summary>
        public Func<FacState, int[]> Extras;
        /// <summary>
        /// Round FA1 (user decision 2026-12-01): what buying a level gives the player who pressed Upgrade - the blocks that level adds,
        /// as item:count,item:count (the facility's own setting per level, LoungeKit2 / LoungeKit3). Null or "": nothing.
        /// </summary>
        public Func<int, string> Kit;
        /// <summary>
        /// Round FA1: the checklist HUD's rows while the player stands in the site (XUiC_ScFacilityHud): what the level the player is
        /// working toward still needs. Any machine (a client reads its copy). Null: the facility has no checklist.
        /// </summary>
        public Func<FacState, List<FacCheck>> Checklist;
        /// <summary>
        /// Round FA3a: with no counted anchor, a piece of an anchor kind that does not count now (a range target without a clear lane)
        /// still holds a level-0 site (HasSite, Allowed 0), so the checklist shows beside it and names what is missing.
        /// </summary>
        public bool OffSite;
    }

    /// <summary>Round FA1: one row of the facility checklist HUD - its words and whether it is done, still to do, or only a note.</summary>
    public struct FacCheck
    {
        public const int Todo = 0, Done = 1, Note = 2;
        public string Text;
        public int State;
        public FacCheck(string text, int state) { Text = text ?? ""; State = state; }
    }

    /// <summary>
    /// Round FA1: one facility as last worked out: the level its best site allows (or, for capacity, the pieces that count), the
    /// counted pieces in that site, whether there is a site and its anchor, and by kind the pieces in it (In), the counted ones
    /// outside it (Out: "too far away") and the ones that do not count now (Off: a TV with no power). Extra: the facility's own
    /// figures for clients (the Latrine's).
    /// </summary>
    public sealed class FacState
    {
        public string Id = "";
        public int Allowed, InSite;
        public bool HasSite;
        public Vector3i Anchor;
        public int[] In = new int[0], Out = new int[0], Off = new int[0];
        /// <summary>Part 3 (review fix 5): the pieces not counted now (Off) that lie in the chosen site - the checklist's "TVs switched on".</summary>
        public int[] OffIn = new int[0];
        public int[] Extra = new int[0];
        /// <summary>
        /// FA2a re-check: server only - a facility's own figures worked out from the pieces this state was picked from (the
        /// Infirmary's beds and IV stands near a cabinet outside the site), cached on the state so each community keeps its own;
        /// null until worked out. Never saved or sent itself (the facility's Extras send what clients need).
        /// </summary>
        public int[] Near;
        /// <summary>
        /// Round BX1: the site's area - the box a piece's parent cell must lie in to count (Contains): the area the players set
        /// (Custom), else the square around the anchor (FacBox.Around(Anchor, Radius, Span)). Meaningful only with HasSite. A client
        /// reads it from faclv='s field 7, so it never needs the server's radius settings.
        /// </summary>
        public FacBox Box;
        /// <summary>Round BX1: the area was set by hand (the editor): pieces outside it are "outside its area", not "too far away".</summary>
        public bool Custom;
        /// <summary>Round BX1: a piece of an anchor kind lies in the site (counted or not). False: an area set by hand with none (level 0).</summary>
        public bool AnchorIn;
        /// <summary>
        /// Round BX1 (review fix 1): a site with its anchor - the default square always (it is built around one), an area set by hand
        /// only with an anchor piece inside. An area set by hand is a site even with none (level 0, so the checklist and the tab can
        /// name the anchor it needs); what needs a room (Recreation's game night, pool and counts, the Infirmary's beds) asks this.
        /// </summary>
        public bool Anchored { get { return HasSite && (!Custom || AnchorIn); } }
        /// <summary>
        /// Round FB1 fix F2 (user decision D5): the level the pieces give powered or not - every powered piece counted as lit
        /// and every range lane as clear (Pick's allOn; fix F3: a target still only at a square facing) - for upkeep only
        /// (ScFacilityKinds.Built), never for an effect. A client reads it from faclv='s field 8.
        /// </summary>
        public int AllOn;

        public int OutTotal { get { int n = 0; foreach (int v in Out) n += v; return n; } }
        public int OffTotal { get { int n = 0; foreach (int v in Off) n += v; return n; } }
        public int Extra1(int i) { return Extra != null && i >= 0 && i < Extra.Length ? Extra[i] : 0; }
    }

    /// <summary>
    /// Round FA1 (2026-12-01; FACILITIES_PLAN.md sections 2a, 4a, 5, 6; decisions 1, 5, 6, 24-27): the new facilities' pieces, sites
    /// and levels, built so later rounds plug in (the Infirmary's cabinet anchor and equipment levels, the gym, the range's lanes,
    /// the Kitchen's stoves): a round adds its kinds and its facility with RegisterKind / RegisterFacility.
    ///  - The scan (ScScan.Count) records every piece in the zone per chunk (Community.FacPieces) from a second type table
    ///    (BuildTable: KindOf each block name), each with its position, rotation and Aux (a powered piece's lit bit, read from the
    ///    chunk's own block - the model stub's copy is not kept up to date where no model is shown, a dedicated server). A chunk
    ///    not loaded keeps its last list; one that leaves the zone drops it; while any zone chunk was never counted the result
    ///    may rise but not fall (Derive).
    ///  - A changed list marks the community dirty; Derive then picks each facility's best site over the union of every chunk's
    ///    list (Pick): pieces carry world positions, so a room across a chunk border is one site.
    ///  - Levels: one per facility per community. Level 1 is free once the site allows it; 2 and 3 are bought (FacilityLevelCost)
    ///    in the Facilities tab (TryUpgrade, through facility.do) - ahead of the room too (user decision 2026-12-01), and each gives
    ///    the player who bought it the level's kit (FacDef.Kit: the Lounge's seats). The effect uses min(bought, what the site allows).
    ///  - Saves: facpieces= and faclit= (server only), faclevels=, latrinepits=, latrineclean=. Clients get faclv= in the derived
    ///    block, with each site's anchor for the checklist HUD (XUiC_ScFacilityHud).
    /// </summary>
    public static class ScFacilityKinds
    {
        public const string Lounge = "lounge", Latrine = "latrine";
        public const string KindSeat = "seat", KindTv = "tv", KindPotty = "potty";
        /// <summary>A powered piece's Aux bit: lit (powered and switched on) at the scan.</summary>
        public const int AuxLit = 1;
        /// <summary>A chunk keeps at most this many pieces of one kind (a whole hospital or church is under it).</summary>
        public const int MaxPerKindPerChunk = 64;
        /// <summary>The save's word for a chunk counted with no pieces (facpieces=c:cx:cz).</summary>
        private const string ChunkMark = "c";

        private static readonly List<FacKind> kinds = new List<FacKind> { null };
        private static readonly List<FacDef> defs = new List<FacDef>();

        static ScFacilityKinds()
        {
            byte seat = RegisterKind(new FacKind
            {
                Id = KindSeat, Facility = Lounge, Anchor = true, Names = () => ScConfig.LoungeBlocks, Excludes = () => ScConfig.LoungeBlocksExclude,
                OneKey = "scFacKindSeat1", ManyKey = "scFacKindSeatN",
            });
            byte tv = RegisterKind(new FacKind
            {
                Id = KindTv, Facility = Lounge, Powered = true, Names = () => ScConfig.LoungeTvBlocks, Excludes = () => null,
                OneKey = "scFacKindTv1", ManyKey = "scFacKindTvN",
            });
            byte potty = RegisterKind(new FacKind
            {
                Id = KindPotty, Facility = Latrine, Names = () => ScConfig.LatrineBlocks, Excludes = () => ScConfig.LatrineBlocksExclude,
                OneKey = "scFacKindPotty1", ManyKey = "scFacKindPottyN",
            });
            RegisterFacility(new FacDef
            {
                Id = Lounge, NameKey = "scUiFacLounge", Icon = "ui_game_symbol_beer", Bounded = true, Levels = true,
                Radius = () => ScConfig.LoungeRadius, Span = () => ScConfig.FacilitySpan,
                MaxLevel = () => Math.Min(ScConfig.LoungeLevelPieces.Length, ScConfig.FacilityLevelCost.Length + 1),
                Allowed = c => LevelFrom(Sum(c), ScConfig.LoungeLevelPieces),
                KindIdx = new[] { seat, tv },
                Kit = level => level == 2 ? ScConfig.LoungeKit2 : level == 3 ? ScConfig.LoungeKit3 : null,
                Checklist = s => ScLounge.Checklist(s),
            });
            RegisterFacility(new FacDef
            {
                Id = Latrine, NameKey = "scUiFacLatrine", Icon = "ui_game_symbol_dysentery", Bounded = false, Levels = false,
                Allowed = c => Sum(c),
                KindIdx = new[] { potty },
                Extras = s => ScLatrine.Extras(s),
            });
            ScKitchen.Register();      // round KS1: the stoves, the fridges and the Kitchen
            ScRecreation.Register();   // round LG1: the video game consoles, the pool tables and recreation
            ScInfirmary.Register();    // round FA2a: the pill cases (round IC1), beds, IV stands, sinks, X-ray viewers, curtains and the Infirmary
            ScGym.Register();          // round FA3a: the gym equipment and the Gym
            ScRange.Register();        // round FA3a: the targets (with their lanes) and the Range
        }

        // ------------------------------------------------------------------ the registry ----

        /// <summary>A later round's piece kind (call before the first world loads). Its table index; an id already known keeps the old one.</summary>
        public static byte RegisterKind(FacKind k)
        {
            if (k == null || string.IsNullOrEmpty(k.Id)) return 0;
            for (int i = 1; i < kinds.Count; i++) if (kinds[i].Id == k.Id) return kinds[i].Index;
            if (kinds.Count > 255) return 0;
            k.Index = (byte)kinds.Count;
            kinds.Add(k);
            return k.Index;
        }

        /// <summary>A later round's facility (call before the first world loads); one with the same id is replaced.</summary>
        public static void RegisterFacility(FacDef d)
        {
            if (d == null || string.IsNullOrEmpty(d.Id)) return;
            defs.RemoveAll(x => x.Id == d.Id);
            defs.Add(d);
        }

        public static IList<FacDef> Defs { get { return defs; } }
        public static int KindCount { get { return kinds.Count - 1; } }

        public static FacKind Kind(byte index) { return index > 0 && index < kinds.Count ? kinds[index] : null; }

        public static FacKind Kind(string id)
        {
            for (int i = 1; i < kinds.Count; i++) if (kinds[i].Id == id) return kinds[i];
            return null;
        }

        public static FacDef Def(string id)
        {
            for (int i = 0; i < defs.Count; i++) if (defs[i].Id == id) return defs[i];
            return null;
        }

        /// <summary>How many of steps (rising) n reaches: the level 2, 4, 8 pieces give.</summary>
        public static int LevelFrom(int n, int[] steps)
        {
            int lv = 0;
            if (steps == null) return 0;
            for (int i = 0; i < steps.Length; i++) if (n >= steps[i]) lv = i + 1;
            return lv;
        }

        private static int Sum(int[] a)
        {
            int n = 0;
            if (a != null) foreach (int v in a) n += v;
            return n;
        }

        // ------------------------------------------------------------------ classification ----

        /// <summary>
        /// The piece kind of a block name (0: none): the first kind with a name prefix that matches and no exclude prefix that
        /// does, never a name with Helper in it (a placement helper is never in the world). Case does not matter.
        /// </summary>
        public static byte KindOf(string name)
        {
            if (string.IsNullOrEmpty(name)) return 0;
            if (name.IndexOf("Helper", StringComparison.OrdinalIgnoreCase) >= 0) return 0;
            for (int i = 1; i < kinds.Count; i++)
            {
                FacKind k = kinds[i];
                if (!Prefixed(name, k.Names != null ? k.Names() : null)) continue;
                if (Prefixed(name, k.Excludes != null ? k.Excludes() : null)) continue;
                return k.Index;
            }
            return 0;
        }

        private static bool Prefixed(string name, List<string> list)
        {
            if (list == null) return false;
            for (int i = 0; i < list.Count; i++)
                if (!string.IsNullOrEmpty(list[i]) && name.StartsWith(list[i], StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>ScScan.EnsureTable: each block type's piece kind (0 none), once per world; types = how many are pieces.</summary>
        internal static byte[] BuildTable(Block[] list, out int types)
        {
            types = 0;
            var t = new byte[list.Length];
            for (int i = 1; i < list.Length; i++)
            {
                Block b = list[i];
                if (b == null) continue;
                string name;
                try { name = b.GetBlockName(); } catch (Exception) { continue; }
                byte k = KindOf(name);
                if (k == 0) continue;
                t[i] = k;
                types++;
            }
            return t;
        }

        // ------------------------------------------------------------------ the scan's side ----

        /// <summary>
        /// ScScan.Count: one piece at p (the stub's parent cell) - its rotation from the chunk's own block (the stub's copy is only
        /// refreshed where a model is shown, never on a dedicated server; BlockShapeModelEntity.OnBlockValueChanged). A powered
        /// piece's lit bit (Fable review fix 7) comes from its tile entity as vanilla's BlockPoweredLight.updateLightState reads it -
        /// powered and switched on (TileEntityPoweredBlock.IsPowered &amp;&amp; IsToggled) - not from meta bit 2, which a reload writes
        /// from IsPowered alone (TileEntityPoweredBlock.OnSetLocalChunkPosition, TileEntityPowered.UpdateTick's activateDirty), so a
        /// switched-off TV read lit. A tile entity with no power item yet (a dedicated server still attaching them after a load) is
        /// unknown: the piece keeps the lit bit it had at the last scan (prev, the chunk's last list), else not lit.
        /// </summary>
        internal static FacPiece MakePiece(Chunk ch, byte kind, Vector3i p, BlockValue stub, List<FacPiece> prev = null)
        {
            BlockValue bv = stub;
            try
            {
                BlockValue live = ch.GetBlockNoDamage(p.x & 15, p.y, p.z & 15);
                if (live.type == stub.type) bv = live;
            }
            catch (Exception) { }
            FacKind k = Kind(kind);
            int aux = 0;
            if (k != null && k.Powered)
            {
                bool known, lit = PoweredLit(ch, p, out known);
                aux = ResolveLit(known, lit, PrevAux(prev, kind, p));
            }
            if (k != null && k.AuxOf != null)
            {
                // round KS1: below 0 is "unknown now" (a plug's chunk not loaded, the power graph not stepped yet): the Aux above
                // stays - for a powered kind the last scan's lit bit (ResolveLit), so a stove does not flicker out between scans
                try
                {
                    int own = k.AuxOf(ch, p, bv);
                    if (own >= 0) aux = own;
                    else if (!k.Powered) aux = Math.Max(0, PrevAux(prev, kind, p));
                }
                catch (Exception e) { ScLog.Once("facility-aux-" + k.Id, e); }
            }
            return new FacPiece(kind, p.x, p.y, p.z, bv.rotation, aux);
        }

        /// <summary>
        /// Server: a powered block's state from its tile entity - lit = powered and switched on (vanilla's own test). known is false
        /// when there is no TileEntityPoweredBlock at p, it has no power item yet (the server attaches them after a load), or the
        /// power graph has not stepped since the load (PowerTicked: until then every powered item reads unpowered).
        /// </summary>
        internal static bool PoweredLit(Chunk ch, Vector3i p, out bool known)
        {
            known = false;
            try
            {
                TileEntityPoweredBlock te = ch != null ? ch.GetTileEntity(new Vector3i(p.x & 15, p.y, p.z & 15)) as TileEntityPoweredBlock : null;
                if (te == null || te.GetPowerItem() == null) return false;
                // part 3 (review fix 2): the power item is attached when the tile entity is read, but its isPowered is not saved and
                // reads false until the power graph's first step after the load - unknown until then
                if (!PowerTicked()) return false;
                bool lit = te.IsPowered && te.IsToggled;
                known = true;
                return lit;
            }
            catch (Exception e)
            {
                ScLog.Once("facility-powered-lit", e);
                return false;
            }
        }

        /// <summary>The lit bit to keep: the tile entity's when known, else the last scan's (prevAux; -1 = none: not lit).</summary>
        public static int ResolveLit(bool known, bool lit, int prevAux)
        {
            if (known) return lit ? AuxLit : 0;
            return prevAux >= 0 ? prevAux & AuxLit : 0;
        }

        /// <summary>The Aux the last scan gave a piece of this kind at p (-1: none there).</summary>
        internal static int PrevAux(List<FacPiece> prev, byte kind, Vector3i p)
        {
            if (prev == null) return -1;
            for (int i = 0; i < prev.Count; i++)
            {
                FacPiece f = prev[i];
                if (f.Kind == kind && f.X == p.x && f.Y == p.y && f.Z == p.z) return f.Aux;
            }
            return -1;
        }

        /// <summary>A chunk's pieces in one order (x, z, y, kind), each position once, at most MaxPerKindPerChunk of a kind.</summary>
        internal static List<FacPiece> Normalize(List<FacPiece> l)
        {
            var o = new List<FacPiece>();
            if (l == null || l.Count == 0) return o;
            var sorted = new List<FacPiece>(l);
            sorted.Sort(Compare);
            var per = new Dictionary<byte, int>();
            for (int i = 0; i < sorted.Count; i++)
            {
                FacPiece f = sorted[i];
                if (o.Count > 0 && o[o.Count - 1].X == f.X && o[o.Count - 1].Y == f.Y && o[o.Count - 1].Z == f.Z) continue;
                int n;
                per.TryGetValue(f.Kind, out n);
                if (n >= MaxPerKindPerChunk) continue;
                per[f.Kind] = n + 1;
                o.Add(f);
            }
            return o;
        }

        private static int Compare(FacPiece a, FacPiece b)
        {
            int s = a.X.CompareTo(b.X);
            if (s != 0) return s;
            s = a.Z.CompareTo(b.Z);
            if (s != 0) return s;
            s = a.Y.CompareTo(b.Y);
            return s != 0 ? s : a.Kind.CompareTo(b.Kind);
        }

        /// <summary>ScScan.Count: one counted chunk's pieces replace its last list (an empty one marks it counted). True when it changed.</summary>
        internal static bool NoteChunk(Community c, long key, List<FacPiece> pieces)
        {
            if (c.FacLitCounting) c.FacLitRecounted.Add(key);           // part 3: a waiting Lights out hold sees this chunk counted again
            List<FacPiece> now = Normalize(pieces), was;
            if (c.FacPieces.TryGetValue(key, out was) && Same(was, now)) return false;
            if (was != null) ScKitchen.Unstamp(ScKitchen.LeftStoves(was, now));   // round KS1 (review fix minor 1): a stove that left keeps no level
            c.FacPieces[key] = now;
            c.FacDirty = true;
            return true;
        }

        private static bool Same(List<FacPiece> a, List<FacPiece> b)
        {
            if (a == null || b == null || a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++) if (!a[i].Equals(b[i])) return false;
            return true;
        }

        /// <summary>
        /// ScScan.Run, after its pass: the lists of chunks no longer in the zone go (zone = ScanChunks, already trimmed), and the
        /// zone chunks never counted under FA1 are noted for Derive's "rise, not fall". Part 3: a waiting Lights out hold is released
        /// when due (worldTime: the world's time, 0 = unknown: only a full recount releases it). True when a list or the hold went.
        /// </summary>
        internal static bool AfterScan(Community c, ICollection<long> zoneChunks, ulong worldTime)
        {
            bool changed = false;
            if (c.FacPieces.Count > 0)
            {
                var drop = new List<long>();
                foreach (long k in c.FacPieces.Keys) if (!c.ScanChunks.ContainsKey(k)) drop.Add(k);
                for (int i = 0; i < drop.Count; i++)
                {
                    List<FacPiece> l;
                    if (c.FacPieces.TryGetValue(drop[i], out l)) ScKitchen.Unstamp(ScKitchen.LeftStoves(l, null));   // round KS1 (review fix minor 1)
                    c.FacPieces.Remove(drop[i]);
                }
                if (drop.Count > 0) { changed = true; c.FacDirty = true; }
            }
            int missing = 0;
            foreach (long k in zoneChunks) if (!c.FacPieces.ContainsKey(k)) missing++;
            if (missing != c.FacMissing) c.FacDirty = true;      // a held state ("rise, not fall") is worked out again once all are counted
            c.FacMissing = missing;
            if (CheckLitRelease(c, worldTime)) changed = true;
            c.FacLitCounting = false;
            if (ScLatrine.KeepClock(c)) changed = true;
            return changed;
        }

        /// <summary>
        /// A new home (ScScan.Run): the old home's pieces go, and (Fable review fix 9) its dug pits, its latrines' clean clock and the
        /// TVs held lit by Lights out with them - they were the old place's. The bought levels stay: they are the community's.
        /// </summary>
        internal static void ForgetHome(Community c)
        {
            foreach (List<FacPiece> l in c.FacPieces.Values) ScKitchen.Unstamp(ScKitchen.LeftStoves(l, null));   // round KS1 (review fix minor 1)
            c.FacPieces.Clear();
            ScFacilityArea.ForgetAll(c, c.HasScanHome);  // round BX1: the old home's areas go with its pieces (review fix 8: a move moves every counter on)
            ScBaseAreas.ForgetAll(c, c.HasScanHome);     // rounds RA1 and SA1: the roam and safe areas too (the order ends)
            c.FacStates = null;
            c.FacDirty = true;
            c.LatrinePits = 0;
            c.LatrineCleanDay = ScLatrine.NoClock;
            c.LatrineIdleDay = ScLatrine.NoClock;
            ReleaseLit(c);
        }

        // ------------------------------------------------------------------ Lights out (Fable review fix 4) ----

        /// <summary>
        /// ScLightsOut.Order (server), before its generators go off: every powered piece lit at the last scan is held lit while the
        /// order lasts, so a lounge does not lose its TVs to an order the players gave for the night. A hold still waiting to be
        /// released (a new order soon after the last one ended) keeps its TVs: the scan may not have seen them on again yet. Returns
        /// how many.
        /// </summary>
        internal static int HoldLit(Community c)
        {
            var keep = c.FacLitReleaseBy > 0UL ? new List<Vector3i>(c.FacLitHeld) : new List<Vector3i>();
            c.FacLitHeld.Clear();
            foreach (List<FacPiece> l in c.FacPieces.Values)
                foreach (FacPiece f in l)
                {
                    if (!Holdable(Kind(f.Kind))) continue;
                    if (((f.Aux & AuxLit) != 0 || keep.Contains(f.Pos)) && !c.FacLitHeld.Contains(f.Pos)) c.FacLitHeld.Add(f.Pos);
                }
            ClearRelease(c);
            c.FacDirty = true;
            return c.FacLitHeld.Count;
        }

        /// <summary>A kind Lights out holds lit: powered, and not NoHold (round KS1: the electric stoves count only with power).</summary>
        internal static bool Holdable(FacKind k)
        {
            return k != null && k.Powered && !k.NoHold;
        }

        /// <summary>A hold ends now (released, or a new home).</summary>
        internal static void ReleaseLit(Community c)
        {
            bool had = c.FacLitHeld.Count > 0 || c.FacLitReleaseBy > 0UL;
            c.FacLitHeld.Clear();
            ClearRelease(c);
            if (had) c.FacDirty = true;
        }

        private static void ClearRelease(Community c)
        {
            c.FacLitReleaseBy = 0UL;
            c.FacLitSettleAt = 0f;
            c.FacLitCounting = false;
            c.FacLitRecounted.Clear();
        }

        /// <summary>World time a hold may outlast the order by at most (1000 = one game hour): it can never stick.</summary>
        public const ulong LitReleaseTicks = 1000UL;

        /// <summary>
        /// Part 3 (review fix 1). ScLightsOut.End (the lights back at dawn, canceled, or the home moved): the generators are
        /// switched on in the same call, but the pieces still hold the night's unlit bits until a scan sees the TVs again - up to a
        /// scan's interval with the lounge a level down. So the hold stays until the first scan, from settleAt on (the session's
        /// Time.unscaledTime: the power graph's next tick has passed), that counted every held TV's chunk with the power ticking
        /// (BeginPass, NoteChunk, AfterScan), and at the latest until worldTime + LitReleaseTicks (a part of the base nobody is
        /// near is never counted). Kept across a save (faclit='s end@T).
        /// </summary>
        internal static void ReleaseLitLater(Community c, ulong worldTime, float settleAt)
        {
            if (c.FacLitHeld.Count == 0) { ReleaseLit(c); return; }
            c.FacLitReleaseBy = Math.Max(1UL, worldTime + LitReleaseTicks);
            c.FacLitSettleAt = settleAt;
            c.FacLitCounting = false;
            c.FacLitRecounted.Clear();
            c.FacDirty = true;
        }

        /// <summary>The hold applies: Lights out is on, or it has ended and the release is still waiting.</summary>
        internal static bool HoldActive(Community c)
        {
            return c.FacLitHeld.Count > 0 && (c.LightsOutUntil > 0UL || c.FacLitReleaseBy > 0UL);
        }

        /// <summary>
        /// Server: the power graph has run since the world loaded - PowerManager.Update only steps on a server with a player in a
        /// started game, and its first step sets updateTime above 0 for good (0 until then; PowerManager is new for each world).
        /// Before it, a powered item's isPowered (not saved) still reads false, so a TV's state is not known yet.
        /// </summary>
        internal static bool PowerTicked()
        {
            try { return PowerManager.HasInstance && PowerManager.Instance.updateTime > 0f; }
            catch (Exception) { return false; }
        }

        /// <summary>ScScan.Run, before its pass: may this pass's counts release a waiting hold (settled, and the power ticking)?</summary>
        internal static void BeginPass(Community c, float now, bool powerTicked)
        {
            c.FacLitCounting = c.FacLitReleaseBy > 0UL && powerTicked && now >= c.FacLitSettleAt;
        }

        /// <summary>
        /// AfterScan: a waiting hold goes once every held TV's chunk was counted in a pass that may release it, or once the world
        /// time passes FacLitReleaseBy (or lies far before it: the clock set back). True when it went. Released by time (part 3's
        /// re-check): a held TV whose chunk was not counted again since the lights came back gets its lit bit back in the pieces -
        /// the night's scans recorded it unlit, and with nobody near its chunk is not counted again, so under the scan's rule (an
        /// unloaded chunk keeps its last count) it keeps the state it had before Lights out instead of the night's. A recounted
        /// chunk keeps the scan's bit; a release because the clock was set back restores nothing (a new home drops the pieces).
        /// </summary>
        internal static bool CheckLitRelease(Community c, ulong worldTime)
        {
            if (c.FacLitReleaseBy == 0UL) return false;
            if (c.LightsOutUntil > 0UL) return false;                        // a new order: HoldLit took over
            bool byTime = worldTime > 0UL && worldTime >= c.FacLitReleaseBy;
            bool due = byTime || (worldTime > 0UL && worldTime + 2UL * LitReleaseTicks < c.FacLitReleaseBy);
            if (!due)
            {
                due = true;
                foreach (Vector3i v in c.FacLitHeld)
                    if (!c.FacLitRecounted.Contains(ChunkKeyOf(v))) { due = false; break; }
            }
            if (!due) return false;
            int restored = byTime ? RestoreUnrecounted(c) : 0;
            ScLog.Verbose("lights out: the " + c.FacLitHeld.Count + " held TV(s) released (" + (byTime ? "time; " + restored + " not counted again keep their lit state"
                          : c.FacLitRecounted.Count > 0 ? "counted again with the power back" : "the clock set back") + ")");
            ReleaseLit(c);
            return true;
        }

        private static long ChunkKeyOf(Vector3i v) { return WorldChunkCache.MakeChunkKey(World.toChunkXZ(v.x), World.toChunkXZ(v.z)); }

        /// <summary>A release by time: each held TV in a chunk not counted again gets its lit bit back in FacPieces. How many.</summary>
        private static int RestoreUnrecounted(Community c)
        {
            int n = 0;
            foreach (Vector3i v in c.FacLitHeld)
            {
                long key = ChunkKeyOf(v);
                List<FacPiece> l;
                if (c.FacLitRecounted.Contains(key) || !c.FacPieces.TryGetValue(key, out l) || l == null) continue;
                for (int i = 0; i < l.Count; i++)
                {
                    FacPiece f = l[i];
                    if (!Holdable(Kind(f.Kind)) || f.X != v.x || f.Y != v.y || f.Z != v.z || (f.Aux & AuxLit) != 0) continue;
                    f.Aux |= AuxLit;
                    l[i] = f;
                    n++;
                }
            }
            if (n > 0) c.FacDirty = true;
            return n;
        }

        /// <summary>The pieces a facility is worked out from: a held TV (Lights out) reads lit while the hold applies.</summary>
        internal static List<FacPiece> PiecesForDerive(Community c)
        {
            List<FacPiece> all = AllPieces(c);
            if (!HoldActive(c)) return all;
            for (int i = 0; i < all.Count; i++)
            {
                FacPiece f = all[i];
                if (!Holdable(Kind(f.Kind)) || (f.Aux & AuxLit) != 0 || !c.FacLitHeld.Contains(f.Pos)) continue;
                f.Aux |= AuxLit;
                all[i] = f;
            }
            return all;
        }

        // ------------------------------------------------------------------ the site picker ----

        /// <summary>
        /// One facility's best site over every piece the base has (any chunk). Pieces of other facilities are ignored; a powered one
        /// that is not lit counts nowhere (Off; OffIn: those in the chosen site). Not bounded: every counted piece is in. Bounded: each anchor in (x, z, y) order
        /// takes the counted pieces with max(|dx|, |dz|) &lt;= Radius and |dy| &lt;= Span; the best is the one whose pieces allow the
        /// highest level, then the one with the most pieces; a tie stays with the first (the lowest x, z, y), so the pick never
        /// flips between two equal rooms. Pure: no game state but the settings the def reads.
        /// </summary>
        public static FacState Pick(FacDef def, IList<FacPiece> all) { return Pick(def, all, false); }

        /// <summary>
        /// Pick, and round FB1 fix F2 (user decision D5): allOn counts every piece as if it counted now - a powered one as
        /// lit, a range target as having a clear lane (Sort; fix F3: at a square facing only, FacKind.Placed) - so its Allowed
        /// is the level the pieces give powered or not (FacState.AllOn).
        /// </summary>
        public static FacState Pick(FacDef def, IList<FacPiece> all, bool allOn)
        {
            int nk = def.KindIdx.Length;
            var st = new FacState { Id = def.Id, In = new int[nk], Out = new int[nk], Off = new int[nk], OffIn = new int[nk] };
            var counted = new List<FacPiece>();
            var slot = new List<int>();
            var unlit = new List<KeyValuePair<FacPiece, int>>();      // part 3: where the pieces not counted lie (OffIn)
            Sort(def, all, st, counted, slot, unlit, allOn);
            if (!def.Bounded)
            {
                Array.Copy(st.Off, st.OffIn, nk);
                for (int j = 0; j < counted.Count; j++) st.In[slot[j]]++;
                st.InSite = counted.Count;
                st.HasSite = counted.Count > 0;
                st.Allowed = Math.Max(0, def.Allowed(st.In));
                return st;
            }
            int r = Math.Max(0, def.Radius()), v = Math.Max(0, def.Span());
            var anchors = new List<int>();
            for (int j = 0; j < counted.Count; j++)
            {
                FacKind fk = Kind(counted[j].Kind);
                if (fk != null && fk.Anchor) anchors.Add(j);
            }
            anchors.Sort((a, b) =>
            {
                FacPiece pa = counted[a], pb = counted[b];
                int s = pa.X.CompareTo(pb.X);
                if (s != 0) return s;
                s = pa.Z.CompareTo(pb.Z);
                if (s != 0) return s;
                s = pa.Y.CompareTo(pb.Y);
                return s != 0 ? s : a.CompareTo(b);
            });
            int bestA = -1, bestLv = -1, bestN = -1;
            int[] bestIn = null;
            bool[] bestMask = null;
            for (int ai = 0; ai < anchors.Count; ai++)
            {
                FacPiece a = counted[anchors[ai]];
                var inK = new int[nk];
                var mask = new bool[counted.Count];
                int n = 0;
                for (int j = 0; j < counted.Count; j++)
                {
                    FacPiece f = counted[j];
                    if (Math.Abs(f.X - a.X) > r || Math.Abs(f.Z - a.Z) > r || Math.Abs(f.Y - a.Y) > v) continue;
                    inK[slot[j]]++;
                    mask[j] = true;
                    n++;
                }
                int lv = Math.Max(0, def.Allowed(inK));
                if (lv > bestLv || (lv == bestLv && n > bestN))
                {
                    bestA = anchors[ai]; bestLv = lv; bestN = n; bestIn = inK; bestMask = mask;
                }
            }
            if (bestA < 0 && def.OffSite) OffSite(def, st, unlit, r, v);     // round FA3a: a level-0 site at a piece that does not count
            if (bestA < 0)
            {
                for (int j = 0; j < counted.Count; j++) st.Out[slot[j]]++;
                if (st.HasSite) { st.Box = FacBox.Around(st.Anchor, r, v); st.AnchorIn = true; }   // round BX1: the square the off-site anchor holds
                return st;
            }
            st.HasSite = true;
            st.AnchorIn = true;
            st.Anchor = counted[bestA].Pos;
            st.Box = FacBox.Around(st.Anchor, r, v);                        // round BX1: the default area, exactly the square tested above
            st.In = bestIn;
            st.InSite = bestN;
            st.Allowed = bestLv;
            for (int j = 0; j < counted.Count; j++) if (!bestMask[j]) st.Out[slot[j]]++;
            FacPiece an = counted[bestA];
            foreach (KeyValuePair<FacPiece, int> u in unlit)
                if (Math.Abs(u.Key.X - an.X) <= r && Math.Abs(u.Key.Z - an.Z) <= r && Math.Abs(u.Key.Y - an.Y) <= v) st.OffIn[u.Value]++;
            return st;
        }

        /// <summary>
        /// Round FA3a (FacDef.OffSite): with no counted anchor, the piece of an anchor kind that does not count now with the most such
        /// pieces around it (Radius, Span) holds a level-0 site - a tie to the lowest (x, z, y) - and OffIn counts those pieces.
        /// </summary>
        private static void OffSite(FacDef def, FacState st, List<KeyValuePair<FacPiece, int>> off, int r, int v)
        {
            int best = -1, bestN = -1;
            for (int i = 0; i < off.Count; i++)
            {
                FacPiece a = off[i].Key;
                FacKind fk = Kind(a.Kind);
                if (fk == null || !fk.Anchor) continue;
                int n = 0;
                foreach (KeyValuePair<FacPiece, int> u in off)
                    if (Math.Abs(u.Key.X - a.X) <= r && Math.Abs(u.Key.Z - a.Z) <= r && Math.Abs(u.Key.Y - a.Y) <= v) n++;
                if (best >= 0)
                {
                    FacPiece b = off[best].Key;
                    bool lower = a.X < b.X || (a.X == b.X && (a.Z < b.Z || (a.Z == b.Z && a.Y < b.Y)));
                    if (n < bestN || (n == bestN && !lower)) continue;
                }
                best = i;
                bestN = n;
            }
            if (best < 0) return;
            FacPiece an = off[best].Key;
            st.HasSite = true;
            st.Anchor = an.Pos;
            st.Allowed = 0;
            st.InSite = 0;
            foreach (KeyValuePair<FacPiece, int> u in off)
                if (Math.Abs(u.Key.X - an.X) <= r && Math.Abs(u.Key.Z - an.Z) <= r && Math.Abs(u.Key.Y - an.Y) <= v) st.OffIn[u.Value]++;
        }

        /// <summary>
        /// Pick's first pass: def's pieces of all sorted into the counted ones (with their kind's slot) and the ones that do not count
        /// now (a powered piece not lit, a range target with no clear lane: Off, kept with their slot for OffIn). Round FB1
        /// fix F2: allOn counts them all (the level the pieces give powered or not); fix F3: but a kind's Placed (a range
        /// target's facing) still holds, as Counts would.
        /// </summary>
        private static void Sort(FacDef def, IList<FacPiece> all, FacState st, List<FacPiece> counted, List<int> slot, List<KeyValuePair<FacPiece, int>> unlit,
                                 bool allOn)
        {
            if (all == null) return;
            for (int i = 0; i < all.Count; i++)
            {
                FacPiece f = all[i];
                int k = Array.IndexOf(def.KindIdx, f.Kind);
                if (k < 0) continue;
                FacKind fk = Kind(f.Kind);
                if (!allOn && fk != null && fk.Powered && (f.Aux & AuxLit) == 0) { st.Off[k]++; unlit.Add(new KeyValuePair<FacPiece, int>(f, k)); continue; }
                if (!allOn && fk != null && fk.Counts != null && !fk.Counts(f)) { st.Off[k]++; unlit.Add(new KeyValuePair<FacPiece, int>(f, k)); continue; }   // round FA3a
                if (allOn && fk != null && fk.Placed != null && !fk.Placed(f))   // round FB1 fix F3: its facing still holds
                {
                    st.Off[k]++;
                    unlit.Add(new KeyValuePair<FacPiece, int>(f, k));
                    continue;
                }
                counted.Add(f);
                slot.Add(k);
            }
        }

        /// <summary>
        /// Round BX1 (decision 92): a bounded facility's site in an area the players set. No anchor loop: the area is the site
        /// (HasSite, Custom). Every counted piece of def whose parent cell lies in box is In, the others Out ("outside its area");
        /// the pieces not counted now that lie in it are OffIn. The level comes from In - but only with a counted anchor inside
        /// (a site needs its anchor, as in the square rule): else 0, and AnchorIn says whether an anchor piece is there at all (a
        /// range target with no clear lane is). Anchor: the first anchor piece inside in (x, z, y) order, counted first; with none,
        /// the box's bottom center. Pure.
        /// </summary>
        public static FacState Pick(FacDef def, IList<FacPiece> all, FacBox box) { return Pick(def, all, box, false); }

        /// <summary>Pick in an area, and round FB1 fix F2 (user decision D5): allOn as Pick's.</summary>
        public static FacState Pick(FacDef def, IList<FacPiece> all, FacBox box, bool allOn)
        {
            int nk = def.KindIdx.Length;
            var st = new FacState { Id = def.Id, In = new int[nk], Out = new int[nk], Off = new int[nk], OffIn = new int[nk] };
            var counted = new List<FacPiece>();
            var slot = new List<int>();
            var unlit = new List<KeyValuePair<FacPiece, int>>();
            Sort(def, all, st, counted, slot, unlit, allOn);
            st.HasSite = true;
            st.Custom = true;
            st.Box = box;
            bool countedAnchor = false, anyAnchor = false;
            Vector3i anchor = new Vector3i((box.X1 + box.X2) / 2, box.Y1, (box.Z1 + box.Z2) / 2);
            FacPiece? first = null;
            bool firstCounted = false;
            for (int j = 0; j < counted.Count; j++)
            {
                FacPiece f = counted[j];
                if (!box.Contains(f.X, f.Y, f.Z)) { st.Out[slot[j]]++; continue; }
                st.In[slot[j]]++;
                st.InSite++;
                FacKind fk = Kind(f.Kind);
                if (fk == null || !fk.Anchor) continue;
                countedAnchor = anyAnchor = true;
                if (!firstCounted || Lower(f, first.Value)) { first = f; firstCounted = true; }
            }
            foreach (KeyValuePair<FacPiece, int> u in unlit)
            {
                if (!box.Contains(u.Key.X, u.Key.Y, u.Key.Z)) continue;
                st.OffIn[u.Value]++;
                FacKind fk = Kind(u.Key.Kind);
                if (fk == null || !fk.Anchor) continue;
                anyAnchor = true;
                if (!firstCounted && (first == null || Lower(u.Key, first.Value))) first = u.Key;
            }
            if (first != null) anchor = first.Value.Pos;
            st.Anchor = anchor;
            st.AnchorIn = anyAnchor;
            st.Allowed = countedAnchor ? Math.Max(0, def.Allowed(st.In)) : 0;
            return st;
        }

        /// <summary>a before b in (x, z, y) order.</summary>
        private static bool Lower(FacPiece a, FacPiece b)
        {
            return a.X < b.X || (a.X == b.X && (a.Z < b.Z || (a.Z == b.Z && a.Y < b.Y)));
        }

        /// <summary>
        /// Round BX1: a facility's site in c - Pick in the area the players saved (ScFacilityArea.TryCustom), else today's square
        /// around the best anchor. Pure but for c's saved areas.
        /// </summary>
        public static FacState PickFor(Community c, FacDef def, IList<FacPiece> all) { return PickFor(c, def, all, false); }

        /// <summary>PickFor, and round FB1 fix F2 (user decision D5): allOn as Pick's (Derive's FacState.AllOn).</summary>
        public static FacState PickFor(Community c, FacDef def, IList<FacPiece> all, bool allOn)
        {
            FacBox box;
            return ScFacilityArea.TryCustom(c, def, out box) ? Pick(def, all, box, allOn) : Pick(def, all, allOn);
        }

        /// <summary>Is a better than b (the level it allows, then its pieces)? Derive's "rise, not fall".</summary>
        public static bool Better(FacState a, FacState b)
        {
            if (a == null) return false;
            if (b == null) return true;
            return a.Allowed > b.Allowed || (a.Allowed == b.Allowed && a.InSite > b.InSite);
        }

        /// <summary>Every piece the base has, over every chunk's list.</summary>
        public static List<FacPiece> AllPieces(Community c)
        {
            var all = new List<FacPiece>();
            foreach (List<FacPiece> l in c.FacPieces.Values) all.AddRange(l);
            return all;
        }

        /// <summary>
        /// Server: every facility as it stands (cached until the pieces change). While a zone chunk was never counted
        /// (Community.FacMissing, from the last scan), a facility may rise but not fall: the state worked out before stays when it
        /// was better. Then the facility's own Extras (the Latrine's need and clean state, which follow the day) are added fresh.
        /// While Lights out is in force the TVs lit at its order read lit (PiecesForDerive, Fable review fix 4).
        /// Round BX1: each bounded facility in its saved area (PickFor); an area edit drops FacStates, so no state worked out in the
        /// old area is held over the edit.
        /// </summary>
        public static Dictionary<string, FacState> Derive(Community c)
        {
            if (c.FacDirty || c.FacStates == null)
            {
                List<FacPiece> all = PiecesForDerive(c);
                var next = new Dictionary<string, FacState>(StringComparer.Ordinal);
                foreach (FacDef d in defs)
                {
                    FacState s = PickFor(c, d, all);                 // round BX1: the area the players set, else the square
                    // round FB1 fix F2 (user decision D5): the level the pieces give powered or not - the upkeep's level
                    int allOn = d.Levels ? PickFor(c, d, all, true).Allowed : s.Allowed;
                    FacState was;
                    if (c.FacMissing > 0 && c.FacStates != null && c.FacStates.TryGetValue(d.Id, out was) && was != null)
                    {
                        if (Better(was, s)) s = was;
                        allOn = Math.Max(allOn, was.AllOn);         // may rise, not fall, as the state
                    }
                    s.AllOn = allOn;
                    next[d.Id] = s;
                }
                c.FacStates = next;
                c.FacDirty = false;
            }
            return c.FacStates;
        }

        // ------------------------------------------------------------------ reads (any machine) ----

        private static FacState Empty(string id)
        {
            FacDef d = Def(id);
            int nk = d != null ? d.KindIdx.Length : 0;
            return new FacState { Id = id ?? "", In = new int[nk], Out = new int[nk], Off = new int[nk], OffIn = new int[nk] };
        }

        /// <summary>A facility of the community in scope: the server's own working-out, or a client's copy (faclv=). Never null.</summary>
        public static FacState State(string id)
        {
            try
            {
                if (!ScRegistry.Ready) return Empty(id);
                if (ScMirror.Active) return MirrorState(id);
                FacState s;
                return Derive(ScRegistry.Community).TryGetValue(id ?? "", out s) && s != null ? s : Empty(id);
            }
            catch (Exception e)
            {
                ScLog.Once("facility-state", e);
                return Empty(id);
            }
        }

        /// <summary>The level bought (at least the free 1; a facility with no levels: 0).</summary>
        public static int Bought(string id)
        {
            FacDef d = Def(id);
            if (d == null || !d.Levels || !ScRegistry.Ready) return d != null && d.Levels ? 1 : 0;
            int lv;
            return ScRegistry.Community.FacLevels.TryGetValue(id, out lv) ? Math.Max(1, Math.Min(lv, Top(id))) : 1;
        }

        /// <summary>The top level (FacilityLevelCost's length + 1, and no more than the facility has steps for).</summary>
        public static int Top(string id)
        {
            FacDef d = Def(id);
            return d != null && d.Levels ? Math.Max(1, d.MaxLevel()) : 0;
        }

        /// <summary>The rule: min(bought, what the site allows, the top), and 0 with no site.</summary>
        public static int EffectiveLevel(int bought, int allowed, int top)
        {
            if (allowed <= 0 || top <= 0) return 0;
            return Math.Max(0, Math.Min(Math.Min(Math.Max(1, bought), allowed), top));
        }

        /// <summary>
        /// The level that works now (0: none, or a facility with no levels). Round FB1: 0 while the facility is stopped for want
        /// of its upkeep (ScUpkeep) - WorkingLevel is the one gate, so every reader (the tab, the checklist HUD, morale, training,
        /// the Infirmary's care, the Kitchen's stoves) agrees.
        /// </summary>
        public static int Effective(string id)
        {
            FacDef d = Def(id);
            if (d == null || !d.Levels) return 0;
            return WorkingLevel(id, Bought(id), State(id).Allowed, Top(id));
        }

        /// <summary>Round FB1: EffectiveLevel, and 0 while the facility is stopped (ScUpkeep: unpaid upkeep, until
        /// repaired).</summary>
        public static int WorkingLevel(string id, int bought, int allowed, int top)
        {
            return Stopped(id) ? 0 : EffectiveLevel(bought, allowed, top);
        }

        /// <summary>
        /// Round FB1: the level the room is built and bought for, stopped or not - its upkeep's level. Round FB1 fix F2 (user
        /// decision D5): the level its pieces give powered or not (FacState.AllOn: every powered piece lit, every range lane
        /// clear), up to the level bought - so a room switched off or without power at the day's end still owes its upkeep; a
        /// level bought ahead of its pieces and a room with no pieces owe none. Effective / WorkingLevel (the level that works
        /// now) stay the effects' level.
        /// </summary>
        public static int Built(string id)
        {
            FacDef d = Def(id);
            if (d == null || !d.Levels) return 0;
            return EffectiveLevel(Bought(id), State(id).AllOn, Top(id));
        }

        /// <summary>Round FB1: stopped for want of its upkeep until repaired (Community.FacStopped; a client: its copy). Any
        /// machine.</summary>
        public static bool Stopped(string id)
        {
            return id != null && ScRegistry.Ready && ScRegistry.Community.FacStopped.Contains(id);
        }

        /// <summary>
        /// Round FB1: "is it working" - the one helper for anything that hangs on a facility (round FB2's passive bonuses too): a
        /// level that works now, and not stopped. The water sources have theirs (ScUpkeep.WaterWorking).
        /// </summary>
        public static bool Working(string id) { return Effective(id) > 0; }

        /// <summary>Materials the given level costs (2 and 3: FacilityLevelCost; 0 for level 1 or past the list).</summary>
        public static int CostOf(int level)
        {
            int i = level - 2;
            int[] cost = ScConfig.FacilityLevelCost;
            return cost != null && i >= 0 && i < cost.Length ? Math.Max(0, cost[i]) : 0;
        }

        // ------------------------------------------------------------------ the level kits (user decision 2026-12-01) ----

        /// <summary>
        /// A kit setting read: item:count entries split by ',' (a count left out is 1; a count above 99 is 99). Entries it cannot read are
        /// skipped. Pure: whether the items exist is GiveStacks' business (the item list is not loaded when the settings are).
        /// </summary>
        public static List<KeyValuePair<string, int>> ParseKit(string text)
        {
            var o = new List<KeyValuePair<string, int>>();
            foreach (string raw in (text ?? "").Split(','))
            {
                string part = raw.Trim();
                if (part.Length == 0) continue;
                string[] f = part.Split(':');
                string name = f[0].Trim();
                int n = 1;
                if (name.Length == 0 || (f.Length > 1 && !TryInt(f[1], out n)) || f.Length > 2) continue;
                if (n < 1) continue;
                o.Add(new KeyValuePair<string, int>(name, Math.Min(n, 99)));
            }
            return o;
        }

        /// <summary>The kit text of a facility's level (FacDef.Kit; "" when none).</summary>
        public static string KitOf(string id, int level)
        {
            FacDef d = Def(id);
            try { return d != null && d.Kit != null ? d.Kit(level) ?? "" : ""; }
            catch (Exception) { return ""; }
        }

        /// <summary>The level's kit as item stacks (split to each item's stack size); an item the game does not know is left out, with one warning.</summary>
        public static List<ItemStack> KitStacks(string id, int level)
        {
            var o = new List<ItemStack>();
            foreach (KeyValuePair<string, int> e in ParseKit(KitOf(id, level)))
            {
                try
                {
                    ItemValue iv = ItemClass.GetItem(e.Key, true);
                    if (iv == null || iv.IsEmpty() || iv.ItemClass == null)
                    {
                        ScLog.Once("facility-kit-" + e.Key, "facility kit: no item named '" + e.Key + "' (" + id + " level " + level + ") - left out");
                        continue;
                    }
                    int per = Math.Max(1, iv.ItemClass.Stacknumber.Value), left = e.Value;
                    while (left > 0)
                    {
                        int n = Math.Min(per, left);
                        o.Add(new ItemStack(iv.Clone(), n));
                        left -= n;
                    }
                }
                catch (Exception ex) { ScLog.Once("facility-kit-" + e.Key, ex); }
            }
            return o;
        }

        /// <summary>The kit in words for the tab and the message: "Ugly Chair x2" (the item's own name; its setting name when it has none).</summary>
        public static string KitText(string id, int level)
        {
            var parts = new List<string>();
            foreach (KeyValuePair<string, int> e in ParseKit(KitOf(id, level)))
            {
                string name = e.Key;
                try
                {
                    ItemClass ic = ItemClass.GetItemClass(e.Key, true);
                    if (ic == null) continue;                    // not in the game: not given, not named
                    string loc = ic.GetLocalizedItemName();
                    if (!string.IsNullOrEmpty(loc)) name = loc;
                }
                catch (Exception) { }
                parts.Add(name + " x" + e.Value.ToString(CultureInfo.InvariantCulture));
            }
            return string.Join(", ", parts.ToArray());
        }

        private static string KitLog(List<ItemStack> kit)
        {
            var parts = new List<string>();
            foreach (ItemStack s in kit)
            {
                string n = s != null && s.itemValue != null && s.itemValue.ItemClass != null ? s.itemValue.ItemClass.GetItemName() : "?";
                parts.Add(n + " x" + (s != null ? s.count : 0));
            }
            return string.Join(", ", parts.ToArray());
        }

        // ------------------------------------------------------------------ the upgrade ----

        /// <summary>
        /// Why the next level cannot be bought now, as a finished line; null = it can. A read (a client asks its copy). User decision
        /// 2026-12-01: a level can be bought ahead of the room - before it has the pieces (or before there is a room at all); what
        /// works stays min(bought, what the room allows), and the kit the level gives is the pieces it adds.
        /// </summary>
        public static string WhyNotUpgrade(string id)
        {
            FacDef d = Def(id);
            if (d == null || !d.Levels) return Localization.Get("scInternal");
            if (!ScRegistry.Ready || !ScRegistry.Community.HasHome) return Localization.Get("scNeedHome");
            // round FB1: a stopped room is repaired first (its row's Repair)
            if (Stopped(id)) return string.Format(Localization.Get("scFacStoppedWhy"), Name(id), ScUpkeep.RepairCost);
            int bought = Bought(id), top = Top(id);
            if (bought >= top) return string.Format(Localization.Get("scFacLevelTop"), Name(id), top);
            int next = bought + 1;
            int cost = CostOf(next), have = ScRegistry.Community.Get(Resource.Materials);
            if (have < cost) return string.Format(Localization.Get("scFacLevelNoMats"), cost, have, next);
            return null;
        }

        /// <summary>
        /// The next level for stockpile materials (the Facilities tab's Upgrade, through facility.do: the server, for the player
        /// who pressed; the button's id carries the level shown, so a second press never buys two). Never on a client's copy.
        /// give gets the level's kit (FacDef.Kit) for the player who pressed: facility.do hands it to that player's own machine.
        /// </summary>
        public static bool TryUpgrade(string id, EntityPlayer player, out string message, List<ItemStack> give = null)
        {
            message = null;
            if (!ScCommunity.IsHost || !ScRegistry.Loaded) { message = Localization.Get("scHostOnly"); return false; }
            message = WhyNotUpgrade(id);
            if (message != null) return false;
            try
            {
                Community c = ScRegistry.Community;
                int next = Bought(id) + 1, cost = CostOf(next);
                c.Add(Resource.Materials, -cost);
                c.FacLevels[id] = next;
                ScRegistry.SaveAtomic();
                ScMorale.Recompute();
                ScKitchen.AfterLevelChange(id);                       // round KS1 (review fix minor 1): the stoves get it now, not at the next scan
                List<ItemStack> kit = KitStacks(id, next);
                if (give != null) give.AddRange(kit);
                string kitText = KitText(id, next);
                message = string.Format(Localization.Get("scFacLevelBought"), Name(id), next, cost);
                if (kit.Count > 0 && kitText.Length > 0) message += " " + string.Format(Localization.Get("scFacLevelKitGiven"), kitText);
                ScLog.Out("facility: " + id + " level " + next + " bought for " + cost + " materials" + (player != null ? " by " + player.EntityName : "")
                          + " (the site allows " + State(id).Allowed + "; " + c.Get(Resource.Materials) + " materials left)"
                          + (kit.Count > 0 ? "; kit: " + KitLog(kit) : ""));
                return true;
            }
            catch (Exception e)
            {
                ScLog.Once("facility-upgrade", e);
                message = Localization.Get("scInternal");
                return false;
            }
        }

        /// <summary>A facility's name ("Lounge").</summary>
        public static string Name(string id)
        {
            FacDef d = Def(id);
            string s = d != null ? Localization.Get(d.NameKey) : id;
            return string.IsNullOrEmpty(s) ? id : s;
        }

        /// <summary>"1 seat", "3 TVs" (a piece kind's words).</summary>
        public static string CountText(byte kind, int n)
        {
            FacKind k = Kind(kind);
            if (k == null) return n.ToString(CultureInfo.InvariantCulture);
            try { return n == 1 ? Localization.Get(k.OneKey) : string.Format(Localization.Get(k.ManyKey), n); }
            catch (FormatException) { return n + " " + k.Id; }
        }

        /// <summary>The pieces of a per-kind array as words ("1 seat, 2 TVs"); "" when every one is 0.</summary>
        public static string CountsText(string id, int[] counts)
        {
            FacDef d = Def(id);
            if (d == null || counts == null) return "";
            var parts = new List<string>();
            for (int i = 0; i < d.KindIdx.Length && i < counts.Length; i++) if (counts[i] > 0) parts.Add(CountText(d.KindIdx[i], counts[i]));
            return string.Join(", ", parts.ToArray());
        }

        // ------------------------------------------------------------------ the morale cap (decision 6) ----

        /// <summary>
        /// The positive part of Facilities + Lounge + Latrines together at most cap (0: no cap); negatives are never touched. What is
        /// over comes off Facilities first (the workshop's +3 a station), then the Lounge, then the Latrines, so the new facilities'
        /// own figures show as long as they can. Returns how much came off.
        /// </summary>
        public static int ApplyMoraleCap(ref int facilities, ref int lounge, ref int latrines, int cap)
        {
            if (cap <= 0) return 0;
            int over = Math.Max(0, facilities) + Math.Max(0, lounge) + Math.Max(0, latrines) - cap;
            if (over <= 0) return 0;
            int cut = over;
            Trim(ref facilities, ref over);
            Trim(ref lounge, ref over);
            Trim(ref latrines, ref over);
            return cut - over;
        }

        private static void Trim(ref int v, ref int over)
        {
            if (over <= 0 || v <= 0) return;
            int t = Math.Min(v, over);
            v -= t;
            over -= t;
        }

        // ------------------------------------------------------------------ save keys ----

        /// <summary>ScRegistry.ParseCommunity: facpieces=, faclevels=, latrinepits=, latrineclean= (an older build ignores all four).</summary>
        public static void ParseKey(Community c, string key, string val)
        {
            switch (key)
            {
                case "facpieces":
                    ParsePieces(val, c.FacPieces);
                    c.FacDirty = true;
                    break;
                case "faclevels":
                    ParseLevels(val, c.FacLevels);
                    break;
                case ScFacilityArea.SaveKey:                         // round BX1: facbox= (the areas the players set; clients too)
                    ScFacilityArea.Parse(val, c.FacBoxes);
                    c.FacDirty = true;
                    break;
                case "latrinepits": c.LatrinePits = Math.Max(0, Int(val)); break;
                case "latrineclean":
                {
                    // D[:I] - the clean day, any day, below 0 too (review fix 11; unreadable: no clock), and while there is no latrine the
                    // day the last one went (part 3, review fix 3: the clock frozen)
                    string[] f = (val ?? "").Split(':');
                    int d, idle;
                    c.LatrineCleanDay = TryInt(f[0], out d) && d != ScLatrine.NoClock ? d : ScLatrine.NoClock;
                    c.LatrineIdleDay = c.LatrineCleanDay != ScLatrine.NoClock && f.Length > 1 && TryInt(f[1], out idle) && idle != ScLatrine.NoClock ? idle : ScLatrine.NoClock;
                    break;
                }
                case "faclit":
                    // Lights out's held TVs ([end@T;]x,y,z;x,y,z) - server only; end@T: the lights are back, released by world time T
                    c.FacLitHeld.Clear();
                    c.FacLitReleaseBy = 0UL;
                    foreach (string part in (val ?? "").Split(';'))
                    {
                        string e = part.Trim();
                        ulong t;
                        if (e.StartsWith("end@", StringComparison.Ordinal))
                        {
                            if (ulong.TryParse(e.Substring(4), NumberStyles.Integer, CultureInfo.InvariantCulture, out t) && t > 0UL) c.FacLitReleaseBy = t;
                            continue;
                        }
                        Vector3i v;
                        if (TryVec(e, out v) && !c.FacLitHeld.Contains(v)) c.FacLitHeld.Add(v);
                    }
                    c.FacDirty = true;
                    break;
            }
        }

        /// <summary>
        /// facpieces=: entries split by ';'. A piece is kind:x,y,z:rot[:aux[:more]] - any number of fields from three on, so a later
        /// build may add some and this one reads its first four; an unknown kind is skipped (its chunk still counts as counted). A
        /// chunk counted with no pieces is c:cx:cz. Pieces go to the chunk their position is in, each position once.
        /// </summary>
        public static void ParsePieces(string val, Dictionary<long, List<FacPiece>> into)
        {
            into.Clear();
            foreach (string raw in (val ?? "").Split(';'))
            {
                string part = raw.Trim();
                if (part.Length == 0) continue;
                string[] f = part.Split(':');
                if (f.Length < 3) continue;
                if (f[0] == ChunkMark)
                {
                    int cx, cz;
                    if (!TryInt(f[1], out cx) || !TryInt(f[2], out cz)) continue;
                    long ck = WorldChunkCache.MakeChunkKey(cx, cz);
                    if (!into.ContainsKey(ck)) into[ck] = new List<FacPiece>();
                    continue;
                }
                Vector3i v;
                int rot;
                if (!TryVec(f[1], out v) || !TryInt(f[2], out rot)) continue;
                long key = WorldChunkCache.MakeChunkKey(World.toChunkXZ(v.x), World.toChunkXZ(v.z));
                List<FacPiece> l;
                if (!into.TryGetValue(key, out l)) into[key] = l = new List<FacPiece>();
                FacKind k = Kind(f[0]);
                if (k == null) continue;
                int aux = 0;
                if (f.Length > 3) TryInt(f[3], out aux);
                bool dup = false;
                for (int i = 0; i < l.Count; i++) if (l[i].X == v.x && l[i].Y == v.y && l[i].Z == v.z) { dup = true; break; }
                if (!dup) l.Add(new FacPiece(k.Index, v.x, v.y, v.z, (byte)Math.Max(0, Math.Min(255, rot)), Math.Max(0, aux)));
            }
            var keys = new List<long>(into.Keys);
            foreach (long k in keys) into[k] = Normalize(into[k]);
        }

        /// <summary>facpieces='s text: the chunks in (cx, cz) order, each as its pieces or c:cx:cz. "" with none.</summary>
        public static string WritePieces(Dictionary<long, List<FacPiece>> from)
        {
            var keys = new List<long>(from.Keys);
            keys.Sort((a, b) =>
            {
                int s = WorldChunkCache.extractX(a).CompareTo(WorldChunkCache.extractX(b));
                return s != 0 ? s : WorldChunkCache.extractZ(a).CompareTo(WorldChunkCache.extractZ(b));
            });
            var sb = new StringBuilder();
            foreach (long key in keys)
            {
                List<FacPiece> l = from[key];
                int written = 0;
                if (l != null)
                {
                    foreach (FacPiece f in l)
                    {
                        FacKind k = Kind(f.Kind);
                        if (k == null) continue;
                        if (sb.Length > 0) sb.Append(';');
                        sb.Append(k.Id).Append(':').Append(I(f.X)).Append(',').Append(I(f.Y)).Append(',').Append(I(f.Z)).Append(':').Append(I(f.Rot));
                        if (f.Aux != 0) sb.Append(':').Append(I(f.Aux));
                        written++;
                    }
                }
                if (written > 0) continue;
                if (sb.Length > 0) sb.Append(';');
                sb.Append(ChunkMark).Append(':').Append(I(WorldChunkCache.extractX(key))).Append(':').Append(I(WorldChunkCache.extractZ(key)));
            }
            return sb.ToString();
        }

        /// <summary>faclevels=id:level,... (levels above 1; any id is kept, so a later round's facility survives this build).</summary>
        public static void ParseLevels(string val, Dictionary<string, int> into)
        {
            into.Clear();
            foreach (string raw in (val ?? "").Split(','))
            {
                string[] f = raw.Trim().Split(':');
                int lv;
                if (f.Length < 2 || f[0].Length == 0 || !TryInt(f[1], out lv) || lv <= 1) continue;
                into[f[0]] = Math.Min(lv, 99);
            }
        }

        public static string WriteLevels(Dictionary<string, int> from)
        {
            var ids = new List<string>();
            foreach (KeyValuePair<string, int> kv in from) if (kv.Value > 1 && Clean(kv.Key)) ids.Add(kv.Key);
            ids.Sort(StringComparer.Ordinal);
            var sb = new StringBuilder();
            foreach (string id in ids) { if (sb.Length > 0) sb.Append(','); sb.Append(id).Append(':').Append(I(from[id])); }
            return sb.ToString();
        }

        private static bool Clean(string id)
        {
            return !string.IsNullOrEmpty(id) && id.IndexOfAny(new[] { ':', ',', ';', '=', '\n', '\r' }) < 0;
        }

        /// <summary>
        /// ScRegistry's writer: facpieces= and faclit= (never to a client: positions stay on the server), faclevels=, facbox= (round
        /// BX1, clients too), latrinepits=, latrineclean= (while there is a clock - any day, below 0 too).
        /// </summary>
        public static void WriteKeys(Community c, StringBuilder sb, bool forClients)
        {
            if (!forClients && c.FacPieces.Count > 0)
            {
                string fp = WritePieces(c.FacPieces);
                if (fp.Length > 0) sb.AppendLine("facpieces=" + fp);
            }
            if (c.FacLevels.Count > 0)
            {
                string fl = WriteLevels(c.FacLevels);
                if (fl.Length > 0) sb.AppendLine("faclevels=" + fl);
            }
            if (c.FacBoxes.Count > 0)
            {
                string fb = ScFacilityArea.Write(c.FacBoxes);             // round BX1: to clients too (the editor starts from it)
                if (fb.Length > 0) sb.AppendLine(ScFacilityArea.SaveKey + "=" + fb);
            }
            if (c.LatrinePits > 0) sb.AppendLine("latrinepits=" + I(c.LatrinePits));
            if (c.LatrineCleanDay != ScLatrine.NoClock)
                sb.AppendLine("latrineclean=" + I(c.LatrineCleanDay) + (c.LatrineIdleDay != ScLatrine.NoClock ? ":" + I(c.LatrineIdleDay) : ""));
            if (!forClients && HoldActive(c))
            {
                var lit = new StringBuilder();
                if (c.LightsOutUntil == 0UL) lit.Append("end@").Append(c.FacLitReleaseBy.ToString(CultureInfo.InvariantCulture));   // part 3: released after a scan
                foreach (Vector3i v in c.FacLitHeld) { if (lit.Length > 0) lit.Append(';'); lit.Append(I(v.x)).Append(',').Append(I(v.y)).Append(',').Append(I(v.z)); }
                sb.AppendLine("faclit=" + lit);
            }
        }

        // ------------------------------------------------------------------ the clients' copy (faclv=) ----

        /// <summary>The derived block's key.</summary>
        public const string MirrorKey = "faclv";

        /// <summary>
        /// Server, ScMirror.BuildDerivedIn (the community in scope): every facility as id|allowed|insite|site|kind/in/out/off/offin,...|extra,...|ax,ay,az
        /// joined by ';' - the only position is a site's anchor (for the checklist HUD; empty with no site). Round BX1: a bounded
        /// facility with a site adds |x1,y1,z1,x2,y2,z2,c - its effective area, c 1 when set by hand (an anchor inside: its kind's
        /// in + offin, AnchorInFrom). Round FB1 fix F2: field 7 is always written (empty with no site, read as none) and field 8
        /// is FacState.AllOn, the level the pieces give powered or not (an older text without it reads the level allowed).
        /// A client never works a facility out; it reads this (MirrorState).
        /// </summary>
        public static string EncodeDerived()
        {
            var sb = new StringBuilder();
            Dictionary<string, FacState> d = Derive(ScRegistry.Community);
            foreach (FacDef def in defs)
            {
                FacState s;
                if (!d.TryGetValue(def.Id, out s) || s == null) s = Empty(def.Id);
                int[] extra = def.Extras != null ? def.Extras(s) : null;
                if (sb.Length > 0) sb.Append(';');
                sb.Append(Encode(def, s, extra));
            }
            return sb.ToString();
        }

        /// <summary>One facility's faclv= entry.</summary>
        public static string Encode(FacDef def, FacState s, int[] extra)
        {
            var sb = new StringBuilder();
            sb.Append(def.Id).Append('|').Append(I(s.Allowed)).Append('|').Append(I(s.InSite)).Append('|').Append(s.HasSite ? '1' : '0').Append('|');
            for (int i = 0; i < def.KindIdx.Length; i++)
            {
                FacKind k = Kind(def.KindIdx[i]);
                if (i > 0) sb.Append(',');
                sb.Append(k != null ? k.Id : "?").Append('/').Append(I(At(s.In, i))).Append('/').Append(I(At(s.Out, i))).Append('/').Append(I(At(s.Off, i)))
                  .Append('/').Append(I(At(s.OffIn, i)));      // part 3: the ones of those in the site
            }
            sb.Append('|');
            if (extra != null) for (int i = 0; i < extra.Length; i++) { if (i > 0) sb.Append(','); sb.Append(I(extra[i])); }
            // the checklist HUD's site (round FA1, user decision 2026-12-01): the anchor only - the bounds are the settings' R and V
            sb.Append('|');
            if (def.Bounded && s.HasSite) sb.Append(I(s.Anchor.x)).Append(',').Append(I(s.Anchor.y)).Append(',').Append(I(s.Anchor.z));
            // round BX1: field 7, the effective area (x1,y1,z1,x2,y2,z2,custom), so a client tests the same box the server does
            sb.Append('|');
            if (def.Bounded && s.HasSite) sb.Append(s.Box.Text()).Append(',').Append(s.Custom ? '1' : '0');
            // round FB1 fix F2 (user decision D5): field 8, the level the pieces give powered or not (the upkeep's, Built)
            sb.Append('|').Append(I(s.AllOn));
            return sb.ToString();
        }

        private static int At(int[] a, int i) { return a != null && i < a.Length ? a[i] : 0; }

        /// <summary>
        /// faclv='s text read back: each known facility's state (Extra holds its extras). Any length: missing fields read 0, more fields
        /// than this build knows are ignored, an unknown facility or kind is skipped.
        /// </summary>
        public static Dictionary<string, FacState> DecodeDerived(string text)
        {
            var o = new Dictionary<string, FacState>(StringComparer.Ordinal);
            foreach (string entry in (text ?? "").Split(';'))
            {
                if (entry.Length == 0) continue;
                string[] f = entry.Split('|');
                FacDef def = Def(f[0]);
                if (def == null) continue;
                FacState s = Empty(def.Id);
                int n;
                if (f.Length > 1 && TryInt(f[1], out n)) s.Allowed = Math.Max(0, n);
                if (f.Length > 2 && TryInt(f[2], out n)) s.InSite = Math.Max(0, n);
                if (f.Length > 3) s.HasSite = f[3] == "1";
                if (f.Length > 4)
                {
                    foreach (string kc in f[4].Split(','))
                    {
                        string[] q = kc.Split('/');
                        FacKind k = q.Length > 0 ? Kind(q[0]) : null;
                        int slot = k != null ? Array.IndexOf(def.KindIdx, k.Index) : -1;
                        if (slot < 0) continue;
                        if (q.Length > 1 && TryInt(q[1], out n)) s.In[slot] = Math.Max(0, n);
                        if (q.Length > 2 && TryInt(q[2], out n)) s.Out[slot] = Math.Max(0, n);
                        if (q.Length > 3 && TryInt(q[3], out n)) s.Off[slot] = Math.Max(0, n);
                        if (q.Length > 4 && TryInt(q[4], out n)) s.OffIn[slot] = Math.Max(0, n);
                    }
                }
                if (f.Length > 5 && f[5].Length > 0)
                {
                    string[] e = f[5].Split(',');
                    s.Extra = new int[e.Length];
                    for (int i = 0; i < e.Length; i++) { TryInt(e[i], out n); s.Extra[i] = n; }
                }
                Vector3i anchor;
                if (f.Length > 6 && TryVec(f[6], out anchor)) s.Anchor = anchor;
                // round BX1: field 7, the effective area; an older server (none): the square around the anchor, with this machine's R and V
                FacBox box;
                if (f.Length > 7 && TryBox(f[7], out box, out s.Custom)) s.Box = box;
                else if (def.Bounded && s.HasSite) s.Box = FacBox.Around(s.Anchor, def.Radius(), def.Span());
                s.AnchorIn = def.Bounded && s.HasSite && AnchorInFrom(def, s);
                // round FB1 fix F2: field 8, the level the pieces give powered or not; none (an older text): the level allowed
                s.AllOn = f.Length > 8 && TryInt(f[8], out n) ? Math.Max(0, n) : s.Allowed;
                o[def.Id] = s;
            }
            return o;
        }

        private static int mirrorVersion = -1;
        private static Dictionary<string, FacState> mirrorStates;

        private static FacState MirrorState(string id)
        {
            if (mirrorStates == null || mirrorVersion != ScMirror.Version)
            {
                mirrorStates = DecodeDerived(ScMirror.Str(MirrorKey));
                mirrorVersion = ScMirror.Version;
            }
            FacState s;
            return mirrorStates.TryGetValue(id ?? "", out s) ? s : Empty(id);
        }

        /// <summary>Per-world reset: the client's cache.</summary>
        public static void Reset()
        {
            mirrorStates = null;
            mirrorVersion = -1;
        }

        // ------------------------------------------------------------------ console ----

        /// <summary>sc facility: a line per new facility - its site, pieces, levels (and the Latrine's state) - and the scan's piece lists.</summary>
        public static List<string> ConsoleLines(bool pieces)
        {
            var o = new List<string>();
            Community c = ScRegistry.Community;
            int n = 0, chunks = 0, empty = 0;
            foreach (List<FacPiece> l in c.FacPieces.Values) { chunks++; n += l.Count; if (l.Count == 0) empty++; }
            o.Add("new facilities (round FA1): " + n + " piece(s) in " + chunks + " counted chunk(s) (" + empty + " with none), " + c.FacMissing
                  + " zone chunk(s) never counted for pieces" + (c.FacMissing > 0 ? " - each facility may rise, not fall" : "") + "; " + KindCount + " kind(s), "
                  + ScScan.FacPieceTypes + " block type(s) recognized");
            if (c.FacLitHeld.Count > 0)
                o.Add("  Lights out holds " + c.FacLitHeld.Count + " TV(s) lit (lit when it was ordered)" + (c.LightsOutUntil > 0UL ? ""
                      : c.FacLitReleaseBy > 0UL ? " - the lights are back: until a scan sees them again (" + c.FacLitRecounted.Count + " chunk(s) counted so far), by world time " + c.FacLitReleaseBy + " at the latest"
                      : " - not in force, ignored"));
            foreach (FacDef d in defs)
            {
                FacState s = State(d.Id);
                var sb = new StringBuilder("  ").Append(d.Id).Append(": ");
                if (d.Levels)
                    sb.Append("level ").Append(Effective(d.Id)).Append(" (bought ").Append(Bought(d.Id)).Append(" of ").Append(Top(d.Id)).Append(", the site allows ")
                      .Append(s.Allowed).Append(")");
                else sb.Append(s.Allowed).Append(" counted");
                if (d.Bounded)
                    sb.Append(!s.HasSite ? "; no site (no anchor piece)"
                              : s.Custom ? "; area set by hand " + ScFacilityArea.Describe(s.Box) + (s.AnchorIn ? "" : " with no anchor inside") + ": " + s.InSite + " piece(s)"   // round BX1
                              : "; site at " + s.Anchor.x + " " + s.Anchor.y + " " + s.Anchor.z + " (R " + d.Radius() + ", " + d.Span() + " up or down): " + s.InSite + " piece(s)");
                string inText = CountsText(d.Id, s.In), outText = CountsText(d.Id, s.Out), offText = CountsText(d.Id, s.Off);
                if (inText.Length > 0) sb.Append(" - ").Append(inText);
                if (outText.Length > 0) sb.Append(s.Custom ? "; outside its area: " : "; too far: ").Append(outText);
                if (offText.Length > 0) sb.Append(d.Id == ScRange.Id ? "; no clear lane: " : "; not lit: ").Append(offText);     // round FA3a: the range's Off
                o.Add(sb.ToString());
                if (d.Id == Latrine) o.Add("    " + ScLatrine.ConsoleLine());
                if (d.Id == ScKitchen.Id) o.Add("    " + ScKitchen.ConsoleLine());
                if (d.Id == ScRecreation.Id) o.Add("    " + ScRecreation.ConsoleLine());     // round LG1
                if (d.Id == ScInfirmary.Id) { o.Add("    " + ScInfirmary.ConsoleLine()); o.Add("    " + ScSickness.ConsoleLine()); }   // round FA2a
                if (d.Id == ScGym.Id) o.Add("    " + ScGym.ConsoleLine());          // round FA3a
                if (d.Id == ScRange.Id) o.Add("    " + ScRange.ConsoleLine());      // round FA3a
                if (d.Id == ScRange.Id) o.Add("    " + ScRangePractice.ConsoleLine());   // round FA3b: target practice's state and counts
                if (d.Id == ScRange.Id) o.Add("    " + ScTraining.ConsoleLine());        // round AS1: assigned gym sessions and range strings
            }
            if (pieces)
            {
                foreach (FacPiece f in AllPieces(c))
                {
                    FacKind k = Kind(f.Kind);
                    o.Add("    " + (k != null ? k.Id : "?") + " at " + f.X + " " + f.Y + " " + f.Z + " rot " + f.Rot + (f.Aux != 0 ? " aux " + f.Aux : "")
                          + (k != null && k.Powered ? ((f.Aux & AuxLit) != 0 ? " (lit)" : " (not lit)") : "")
                          + (k != null && k.Id == ScRange.KindTarget ? " - " + ScRange.Describe(f) : ""));      // round FA3a: the lane
                }
            }
            return o;
        }

        // ------------------------------------------------------------------ helpers ----

        private static string I(int v) { return v.ToString(CultureInfo.InvariantCulture); }

        private static int Int(string s)
        {
            int v;
            return TryInt(s, out v) ? v : 0;
        }

        private static bool TryInt(string s, out int v)
        {
            return int.TryParse((s ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out v);
        }

        /// <summary>Round BX1: faclv='s field 7, x1,y1,z1,x2,y2,z2[,custom] (more fields are ignored).</summary>
        public static bool TryBox(string s, out FacBox box, out bool custom)
        {
            box = default(FacBox);
            custom = false;
            string[] p = (s ?? "").Split(',');
            if (p.Length < 6 || !FacBox.TryParse(string.Join(",", p, 0, 6), out box)) return false;
            custom = p.Length > 6 && p[6].Trim() == "1";
            return true;
        }

        /// <summary>Round BX1: is a piece of an anchor kind in the site - counted (In) or not counted now (OffIn)? Any machine.</summary>
        public static bool AnchorInFrom(FacDef def, FacState s)
        {
            for (int i = 0; i < def.KindIdx.Length; i++)
            {
                FacKind k = Kind(def.KindIdx[i]);
                if (k != null && k.Anchor && At(s.In, i) + At(s.OffIn, i) > 0) return true;
            }
            return false;
        }

        private static bool TryVec(string s, out Vector3i v)
        {
            v = Vector3i.zero;
            string[] p = (s ?? "").Split(',');
            int x, y, z;
            if (p.Length != 3 || !TryInt(p[0], out x) || !TryInt(p[1], out y) || !TryInt(p[2], out z)) return false;
            v = new Vector3i(x, y, z);
            return true;
        }
    }
}
