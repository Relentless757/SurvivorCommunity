using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round KS1 (2026-12-02; FACILITIES_PLAN.md section 2b and revision 5, decisions 7, 39-42, 47-49, 52-68): the Kitchen.
    ///  - Pieces (FA1's framework, ScFacilityKinds): SC's working stoves (KitchenStoveBlocks: BlockScStove blocks) anchor its site
    ///    (KitchenRadius sideways, FacilitySpan up or down) and count only while working - a gas stove always (it burns gas cans
    ///    like a campfire burns wood), an electric stove or wall oven while a powered appliance plug touches it; vanilla fridges
    ///    (KitchenFridgeBlocks) count only while a powered plug touches them. The plug rule (Touch) is the same everywhere: any
    ///    face of any cell of the appliance against a powered BlockScAppliancePlug.
    ///  - Levels 1, 2, 3 at KitchenLevelStoves (1, 2, 3) working stoves in the site; from KitchenFridgeFromLevel (2) on the site
    ///    also needs a powered fridge. Level 1 is free, 2 and 3 are bought (FA1's TryUpgrade), each with its kit.
    ///  - Cooking speed (decisions 7, 47-49, 59-61): the Kitchen's KitchenSpeed (10/20/30%) for anything made at a working stove
    ///    inside its site, and a cook's CookSpeedPerLevel (2%) per Cooking level for food she makes anywhere; the two add up
    ///    (Factor), so a level 3 Kitchen and a 7-star cook cut 44%. A campfire with no cook cooks at vanilla speed.
    ///  - Each working stove also counts in the morale Facilities term like a campfire (decision 63), and the feast needs a working
    ///    stove or a campfire (decision 64).
    /// The level a stove cooks at is worked out where it is needed, from the community's own state (LevelAt): the site's anchor and
    /// the level that works, which a client has in faclv=. No save key of its own: the pieces are in facpieces=, the level bought
    /// in faclevels=kitchen:N, both FA1's (an FA1 build skips the unknown kinds and keeps the level).
    /// </summary>
    public static class ScKitchen
    {
        public const string Id = "kitchen";
        public const string KindStove = "stove", KindFridge = "fridge";

        private static byte stoveKind, fridgeKind;

        /// <summary>ScFacilityKinds' static constructor: the Kitchen's kinds and facility (before the first world loads).</summary>
        internal static void Register()
        {
            stoveKind = ScFacilityKinds.RegisterKind(new FacKind
            {
                Id = KindStove, Facility = Id, Anchor = true, Powered = true, NoHold = true, Names = () => ScConfig.KitchenStoveBlocks, Excludes = () => null,
                OneKey = "scFacKindStove1", ManyKey = "scFacKindStoveN", AuxOf = StoveAux,
            });
            fridgeKind = ScFacilityKinds.RegisterKind(new FacKind
            {
                Id = KindFridge, Facility = Id, Powered = true, Names = () => ScConfig.KitchenFridgeBlocks, Excludes = () => ScConfig.KitchenFridgeBlocksExclude,
                OneKey = "scFacKindFridge1", ManyKey = "scFacKindFridgeN", AuxOf = PluggedAux,
            });
            ScFacilityKinds.RegisterFacility(new FacDef
            {
                Id = Id, NameKey = "scUiFacKitchen", Icon = "ui_game_symbol_cookware", Bounded = true, Levels = true,
                Radius = () => ScConfig.KitchenRadius, Span = () => ScConfig.FacilitySpan,
                MaxLevel = () => Math.Min(ScConfig.KitchenLevelStoves.Length, ScConfig.FacilityLevelCost.Length + 1),
                Allowed = c => AllowedFor(c != null && c.Length > 0 ? c[0] : 0, c != null && c.Length > 1 ? c[1] : 0, ScConfig.KitchenLevelStoves, ScConfig.KitchenFridgeFromLevel),
                KindIdx = new[] { stoveKind, fridgeKind },
                Kit = level => level == 2 ? ScConfig.KitchenKit2 : level == 3 ? ScConfig.KitchenKit3 : null,
                Checklist = s => Checklist(s),
            });
        }

        public static byte StoveKind { get { return stoveKind; } }
        public static byte FridgeKind { get { return fridgeKind; } }

        // ------------------------------------------------------------------ levels (pure) ----

        /// <summary>
        /// The level a site allows: the highest L whose step (stoves[L-1]) the working stoves reach, and from fridgeFrom on (0:
        /// never) only with a powered fridge. 0 without a working stove.
        /// </summary>
        public static int AllowedFor(int stoves, int fridges, int[] steps, int fridgeFrom)
        {
            int lv = 0;
            if (steps == null) return 0;
            for (int i = 0; i < steps.Length; i++)
            {
                int level = i + 1;
                if (stoves < steps[i]) break;
                if (fridgeFrom > 0 && level >= fridgeFrom && fridges < 1) break;
                lv = level;
            }
            return lv;
        }

        /// <summary>The level that works now (0: no Kitchen). Any machine (a client: its copy).</summary>
        public static int Level() { return ScFacilityKinds.Effective(Id); }

        // ------------------------------------------------------------------ cooking speed (pure) ----

        /// <summary>The Kitchen's percent at a level (KitchenSpeed[level - 1]; 0 below level 1).</summary>
        public static int KitchenPercent(int level, int[] speed)
        {
            if (level < 1 || speed == null || speed.Length == 0) return 0;
            return Math.Max(0, speed[Math.Min(level, speed.Length) - 1]);
        }

        /// <summary>A cook's percent: perLevel per Cooking level (0 when she is not a cook or the recipe is not one of Cooking's).</summary>
        public static float CookPercent(bool isCook, bool cookingRecipe, int specLevel, float perLevel)
        {
            if (!isCook || !cookingRecipe || specLevel <= 0 || perLevel <= 0f) return 0f;
            return specLevel * perLevel;
        }

        /// <summary>
        /// The time factor for the two parts (decision 59: they add up - "X% faster" cuts the time by X%): 1 - (kitchen + cook)/100,
        /// the cut at most maxCut percent. 1 when both are 0.
        /// </summary>
        public static float Factor(float kitchenPercent, float cookPercent, int maxCut)
        {
            float cut = Math.Max(0f, kitchenPercent) + Math.Max(0f, cookPercent);
            cut = Math.Min(cut, Math.Max(0, Math.Min(95, maxCut)));
            return 1f - cut / 100f;
        }

        /// <summary>The Kitchen's percent for a stove at pos now: its level when the stove lies in the site (the community in scope; any machine).</summary>
        public static int KitchenPercentAt(Vector3i pos)
        {
            return KitchenPercent(LevelAt(pos), ScConfig.KitchenSpeed);
        }

        /// <summary>The level a working stove at pos cooks at: the Kitchen's level when pos is in its site, else 0 (the community in scope).</summary>
        public static int LevelAt(Vector3i pos)
        {
            try
            {
                FacDef d = ScFacilityKinds.Def(Id);
                if (d == null || !ScRegistry.Ready) return 0;
                FacState s = ScFacilityKinds.State(Id);
                if (!s.HasSite || !s.Box.Contains(pos)) return 0;          // round BX1: the Kitchen's area (set by hand, else the square)
                // round FB1: WorkingLevel, 0 while the kitchen is stopped
                return ScFacilityKinds.WorkingLevel(Id, ScFacilityKinds.Bought(Id), s.Allowed, ScFacilityKinds.Top(Id));
            }
            catch (Exception e)
            {
                ScLog.Once("kitchen-level-at", e);
                return 0;
            }
        }

        /// <summary>A member's cook percent for a recipe (her Cooking level when Cooking is her specialty and the recipe trains it).</summary>
        public static float CookPercentOf(Member m, string recipeName)
        {
            if (m == null) return 0f;
            bool cook = m.Specialty == Specialty.Cooking;
            return CookPercent(cook, cook && ScCraft.Counts(Specialty.Cooking, recipeName), m.SpecLevel, ScConfig.CookSpeedPerLevel);
        }

        // ------------------------------------------------------------------ the plug touch rule ----

        private static readonly Vector3i[] Faces =
        {
            new Vector3i(1, 0, 0), new Vector3i(-1, 0, 0), new Vector3i(0, 1, 0), new Vector3i(0, -1, 0), new Vector3i(0, 0, 1), new Vector3i(0, 0, -1)
        };

        /// <summary>
        /// Pure: an appliance's cells (parent + each offset) touch a powered plug? probe(neighbor) is 1 for a powered plug, 0 for
        /// anything else, -1 when it cannot tell (its chunk not loaded). 1 as soon as one face touches a powered plug; else -1 when
        /// any neighbor was unknown; else 0. The appliance's own cells are never its neighbors.
        /// </summary>
        public static int Touch(Vector3i parent, IList<Vector3i> cells, Func<Vector3i, int> probe)
        {
            var own = new HashSet<Vector3i>();
            if (cells == null || cells.Count == 0) own.Add(parent);
            else for (int i = 0; i < cells.Count; i++) own.Add(parent + cells[i]);
            bool unknown = false;
            foreach (Vector3i at in own)
            {
                for (int f = 0; f < Faces.Length; f++)
                {
                    Vector3i n = at + Faces[f];
                    if (own.Contains(n)) continue;
                    int s = probe(n);
                    if (s > 0) return 1;
                    if (s < 0) unknown = true;
                }
            }
            return unknown ? -1 : 0;
        }

        /// <summary>A block's cells as offsets from its parent at its rotation (one cell, (0,0,0), for a plain block).</summary>
        public static List<Vector3i> CellsOf(BlockValue bv)
        {
            var o = new List<Vector3i>();
            Block b = bv.Block;
            if (b != null && b.isMultiBlock && b.multiBlockPos != null)
            {
                for (int i = 0; i < b.multiBlockPos.Length; i++) o.Add(b.multiBlockPos.Get(i, bv.type, bv.rotation));
            }
            if (!o.Contains(Vector3i.zero)) o.Add(Vector3i.zero);
            return o;
        }

        /// <summary>The world's probe: 1 a powered appliance plug, 0 anything else, -1 a chunk not loaded.</summary>
        public static int ProbePlug(WorldBase world, Vector3i n)
        {
            if (world == null || world.GetChunkFromWorldPos(n) == null) return -1;
            BlockValue b = world.GetBlock(n);
            return b.Block is BlockScAppliancePlug && BlockScPoweredProp.IsOn(b) ? 1 : 0;
        }

        /// <summary>Does a powered plug touch the appliance at parent (any machine: the plug's on bit travels with the block)? -1 unknown.</summary>
        public static int Plugged(WorldBase world, Vector3i parent, BlockValue bv)
        {
            if (world == null) return -1;
            return Touch(parent, CellsOf(bv), n => ProbePlug(world, n));
        }

        /// <summary>Plugged, read as yes or no (unknown: no).</summary>
        public static bool IsPlugged(WorldBase world, Vector3i parent, BlockValue bv)
        {
            return Plugged(world, parent, bv) > 0;
        }

        /// <summary>
        /// The scan's Aux of a stove (the server, its main thread): lit for a gas stove; for an electric one, lit while a powered plug
        /// touches it - and -1 (keep the last scan's) while that is unknown (a neighbor's chunk not loaded, the power graph not
        /// stepped yet since the load).
        /// </summary>
        private static int StoveAux(Chunk ch, Vector3i p, BlockValue bv)
        {
            BlockScStove st = bv.Block as BlockScStove;
            if (st == null) return 0;
            if (!st.UsesPower) return ScFacilityKinds.AuxLit;
            return PluggedAux(ch, p, bv);
        }

        /// <summary>The scan's Aux of anything that runs on the plug: lit when one touches it, -1 while unknown.</summary>
        private static int PluggedAux(Chunk ch, Vector3i p, BlockValue bv)
        {
            if (!ScFacilityKinds.PowerTicked()) return -1;
            GameManager gm = GameManager.Instance;
            int t = Plugged(gm != null ? gm.World : null, p, bv);
            return t < 0 ? -1 : t > 0 ? ScFacilityKinds.AuxLit : 0;
        }

        // ------------------------------------------------------------------ the level on the stove (meta2) ----

        /// <summary>The Kitchen level a stove block carries (meta2, written by the server's Stamp; 0 outside a Kitchen). Any machine.</summary>
        public static int LevelOf(BlockValue bv)
        {
            return bv.Block is BlockScStove && !bv.ischild ? Math.Min((int)bv.meta2, 15) : 0;
        }

        /// <summary>The level a stove should carry (pure): the Kitchen's level that works when the stove lies in its site, else 0.</summary>
        public static int WantedLevel(bool hasSite, bool inSite, int effective)
        {
            return hasSite && inSite ? Math.Max(0, Math.Min(effective, 15)) : 0;
        }

        /// <summary>
        /// Server, ScScan.Run after its pass (the community in scope): every SC stove the scan holds in a loaded chunk gets the
        /// Kitchen's level in meta2 when it lies in the Kitchen's site, else 0 - with SetBlockRPC, only when it changed, so every
        /// machine (an ally at your stove too) reads the same speed from the block. Returns how many changed.
        /// </summary>
        public static int Stamp(Community c, World w)
        {
            if (c == null || w == null || stoveKind == 0) return 0;
            int changed = 0;
            try
            {
                FacDef d = ScFacilityKinds.Def(Id);
                FacState s = ScFacilityKinds.State(Id);
                // round FB1: WorkingLevel, 0 while the kitchen is stopped
                int lv = ScFacilityKinds.WorkingLevel(Id, ScFacilityKinds.Bought(Id), s.Allowed, ScFacilityKinds.Top(Id));
                foreach (List<FacPiece> l in c.FacPieces.Values)
                {
                    foreach (FacPiece f in l)
                    {
                        if (f.Kind != stoveKind) continue;
                        Vector3i p = f.Pos;
                        if (w.GetChunkFromWorldPos(p) == null) continue;
                        BlockValue bv = w.GetBlock(p);
                        if (bv.ischild || !(bv.Block is BlockScStove)) continue;
                        int want = WantedLevel(s.HasSite, d != null && s.Box.Contains(p), lv);     // round BX1: the stove's parent cell in the area
                        if (bv.meta2 == want) continue;
                        bv.meta2 = (byte)want;
                        w.SetBlockRPC(p, bv);
                        changed++;
                    }
                }
                if (changed > 0) ScLog.Verbose("kitchen: " + changed + " stove(s) now cook at Kitchen level " + lv + " or 0 (outside its site)");
            }
            catch (Exception e)
            {
                ScLog.Once("kitchen-stamp", e);
            }
            return changed;
        }

        /// <summary>
        /// Pure (review fix minor 1): the stove pieces of was that now does not hold at the same cell (now null: all of them) - the
        /// stoves that left the community's pieces (the zone shrank or moved, the home moved, a chunk left the scan).
        /// </summary>
        public static List<Vector3i> LeftStoves(IList<FacPiece> was, IList<FacPiece> now)
        {
            var o = new List<Vector3i>();
            if (was == null || stoveKind == 0) return o;
            var stay = new HashSet<Vector3i>();
            if (now != null) for (int i = 0; i < now.Count; i++) if (now[i].Kind == stoveKind) stay.Add(now[i].Pos);
            for (int i = 0; i < was.Count; i++)
                if (was[i].Kind == stoveKind && !stay.Contains(was[i].Pos) && !o.Contains(was[i].Pos)) o.Add(was[i].Pos);
            return o;
        }

        /// <summary>
        /// Server (review fix minor 1): stoves that left the pieces carry no level any more - meta2 back to 0 now on every loaded one
        /// (SetBlockRPC, only when it changed), not when its chunk next loads. One in an unloaded chunk is lowered by CheckLoaded.
        /// </summary>
        public static int Unstamp(List<Vector3i> gone)
        {
            int changed = 0;
            if (gone == null || gone.Count == 0 || !ScCommunity.IsHost) return 0;
            try
            {
                GameManager gm = GameManager.Instance;
                World w = gm != null ? gm.World : null;
                if (w == null) return 0;
                for (int i = 0; i < gone.Count; i++)
                {
                    Vector3i p = gone[i];
                    if (w.GetChunkFromWorldPos(p) == null) continue;
                    BlockValue bv = w.GetBlock(p);
                    if (bv.ischild || !(bv.Block is BlockScStove) || bv.meta2 == 0) continue;
                    bv.meta2 = 0;
                    w.SetBlockRPC(p, bv);
                    changed++;
                }
                if (changed > 0) ScLog.Verbose("kitchen: " + changed + " stove(s) left the community's pieces - they cook at Kitchen level 0 now");
            }
            catch (Exception e)
            {
                ScLog.Once("kitchen-unstamp", e);
            }
            return changed;
        }

        /// <summary>
        /// Server (review fix minor 1): a level bought (TryUpgrade) or set (sc facility setlevel), the community in scope: the
        /// Kitchen's stoves get the level that works now, not at the next scan.
        /// </summary>
        public static void AfterLevelChange(string facility)
        {
            if (facility != Id || !ScCommunity.IsHost || !ScRegistry.Loaded) return;
            GameManager gm = GameManager.Instance;
            Stamp(ScRegistry.Community, gm != null ? gm.World : null);
        }

        /// <summary>
        /// Server, a stove's chunk loaded (BlockScStove.OnBlockLoaded, a frame later): its level can only go down here - to 0 outside
        /// every community's Kitchen site (a zone that shrank, a stove carried off), or to the level that works now; the scan raises it.
        /// </summary>
        public static void CheckLoaded(World w, Vector3i p)
        {
            if (w == null || !ScRegistry.Loaded) return;           // before the registry loads nothing is known: the scan sets it
            BlockValue bv = w.GetBlock(p);
            if (bv.ischild || !(bv.Block is BlockScStove) || bv.meta2 == 0) return;
            int cid = ScZone.CommunityAt(p);
            int want = 0;
            if (cid >= 0)
                using (ScRegistry.Use(cid)) want = LevelAt(p);
            if (want >= bv.meta2) return;
            bv.meta2 = (byte)Math.Max(0, want);
            w.SetBlockRPC(p, bv);
        }

        // ------------------------------------------------------------------ the server's counts ----

        /// <summary>The working stoves of the community's zone (the morale Facilities term counts each like a campfire, decision 63).</summary>
        public static int WorkingStoveCount(Community c)
        {
            int n = 0;
            if (c == null || stoveKind == 0) return 0;
            foreach (FacPiece f in ScFacilityKinds.PiecesForDerive(c))
                if (f.Kind == stoveKind && (f.Aux & ScFacilityKinds.AuxLit) != 0) n++;
            return n;
        }

        /// <summary>Is there a working SC stove in the zone (the feast's station with a campfire)? Any machine: a client reads its copy.</summary>
        public static bool HasWorkingStove()
        {
            FacState s = ScFacilityKinds.State(Id);
            return At(s.In, 0) + At(s.Out, 0) > 0;
        }

        /// <summary>The working stoves in the zone (in the site and too far), any machine.</summary>
        public static int WorkingStoves()
        {
            FacState s = ScFacilityKinds.State(Id);
            return At(s.In, 0) + At(s.Out, 0);
        }

        private static int At(int[] a, int i) { return a != null && i >= 0 && i < a.Length ? a[i] : 0; }

        // ------------------------------------------------------------------ the repair (decision 68) ----

        /// <summary>The SC stove a vanilla block becomes (StoveRepairMap; null: none). Pure but for the settings.</summary>
        public static string RepairTargetName(string vanillaName)
        {
            string to;
            return !string.IsNullOrEmpty(vanillaName) && ScConfig.StoveRepairMap.TryGetValue(vanillaName, out to) ? to : null;
        }

        /// <summary>The SC stove block a vanilla block value becomes (an existing BlockScStove), null for anything else or with the repair off.</summary>
        public static Block RepairTarget(BlockValue bv)
        {
            if (!ScConfig.StoveRepair || bv.Block == null) return null;
            string to = RepairTargetName(bv.Block.GetBlockName());
            if (to == null) return null;
            Block b = Block.GetBlockByName(to, true);
            return b is BlockScStove ? b : null;
        }

        // ------------------------------------------------------------------ the checklist HUD (decision 71) ----

        /// <summary>The checklist rows now (XUiC_ScFacilityHud through FacDef.Checklist). Any machine: a client reads its copy.</summary>
        public static List<FacCheck> Checklist(FacState s)
        {
            int have = ScRegistry.Ready ? ScRegistry.Community.Get(Resource.Materials) : 0;
            return ChecklistFor(s, ScFacilityKinds.Bought(Id), ScFacilityKinds.Top(Id), have);
        }

        /// <summary>
        /// The rows for a state, the level bought, the top and the stockpile's materials: the working stoves the target level needs,
        /// its powered fridge, buying it when it is above the level bought, the room's stoves and fridges without power, and the
        /// working stoves too far away to count; at the top, "Top level reached".
        /// </summary>
        public static List<FacCheck> ChecklistFor(FacState s, int bought, int top, int materials)
        {
            var o = new List<FacCheck>();
            int target = ScLounge.Target(bought, s.Allowed, top);
            int[] steps = ScConfig.KitchenLevelStoves;
            int stoves = At(s.In, 0), fridges = At(s.In, 1);
            if (target <= 0) o.Add(new FacCheck(Localization.Get("scUiFacTopLevel"), FacCheck.Done));
            else
            {
                int want = steps != null && target <= steps.Length ? steps[target - 1] : 0;
                o.Add(new FacCheck(string.Format(Localization.Get("scFacHudStoves"), target, stoves, want), stoves >= want ? FacCheck.Done : FacCheck.Todo));
                if (ScConfig.KitchenFridgeFromLevel > 0 && target >= ScConfig.KitchenFridgeFromLevel)
                    o.Add(new FacCheck(string.Format(Localization.Get("scFacHudFridge"), Math.Min(1, fridges)), fridges >= 1 ? FacCheck.Done : FacCheck.Todo));
                if (target > Math.Max(1, bought))
                    o.Add(new FacCheck(string.Format(Localization.Get("scFacHudBuy"), target, ScFacilityKinds.CostOf(target), materials), FacCheck.Todo));
            }
            int stovesOff = At(s.OffIn, 0), fridgesOff = At(s.OffIn, 1);
            if (stovesOff > 0) o.Add(new FacCheck(string.Format(Localization.Get("scFacHudStovesOff"), stovesOff), FacCheck.Todo));
            if (fridgesOff > 0) o.Add(new FacCheck(string.Format(Localization.Get("scFacHudFridgesOff"), fridgesOff), FacCheck.Todo));
            string far = ScFacilityKinds.CountsText(Id, s.Out);
            if (far.Length > 0) o.Add(new FacCheck(string.Format(Localization.Get(s.Custom ? "scFacHudOutside" : "scFacHudFar"), far), FacCheck.Note));
            return o;
        }

        /// <summary>sc facility's Kitchen line: the speed at each level and this machine's view of it.</summary>
        public static string ConsoleLine()
        {
            int lv = Level();
            return "kitchen: level " + lv + " cooks " + KitchenPercent(lv, ScConfig.KitchenSpeed).ToString(CultureInfo.InvariantCulture) + "% faster at its working stoves; "
                   + WorkingStoves() + " working stove(s) in the zone; plug and stove hits: " + Patches_Kitchen.Report();
        }
    }
}
