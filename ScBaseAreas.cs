using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Rounds RA1 and SA1 (research/areas BASE_AREAS_PLAN sections 4 and 5; the user's decisions Z3 to Z6): a community's two
    /// base areas, each one box at most, world-fixed once saved, edited with round AE1's editor (XUiC_ScFacilityArea's box
    /// kinds, from the Facilities tab's Roam area and Safe area rows).
    ///  - The roam area (Roam): daytime zone roaming picks its floors inside it, on every storey of it (UaiOps ZoneTarget,
    ///    PickInBox). None: roaming as before (the whole zone, at her level, her post's and the column's top).
    ///  - The safe area (Safe): the shelter's first choice and where the safe area order sends people (ScSafeArea). None: no
    ///    order, and the shelter as before.
    /// Saved in Community.AreaBoxes as areabox= (ScFacilityArea's form: kind:x1,y1,z1,x2,y2,z2:edits; '-': none, the counter
    /// kept), clients too. Saved by the op base.area (Owner access, as facility.area; an edit counter against stale saves);
    /// Reset removes the box (the safe area's Reset gives All clear too). A new home drops both (ForgetAll, from
    /// ScFacilityKinds.ForgetHome). Per-kind caps (Limit, Push; pure): the roam box may cover the zone's whole bounding
    /// rectangle and RoamMaxHeight; the safe box SafeMaxSide across and SafeMaxHeight tall; both stay inside the zone's
    /// rectangle and the world's height.
    /// </summary>
    public static class ScBaseAreas
    {
        public const string Roam = "roam", Safe = "safe";
        /// <summary>The Facilities tab's row keys (FacilityEntry.Key; KindOfRow maps them to the kinds).</summary>
        public const string RowRoam = "roamarea", RowSafe = "safearea";
        public const string SaveKey = "areabox";
        public const string Op = "base.area";
        /// <summary>
        /// The roam box's height cap: 32 cells, eight storeys of four. Its sides have no cap but the zone's rectangle (the brief:
        /// it may cover the whole zone). A roam pick reads one column bottom to top, so this also bounds a pick's cost.
        /// </summary>
        public const int RoamMaxHeight = 32;
        /// <summary>
        /// The roam box it starts as: the zone's whole rectangle, from 3 below the claim block (a yard a step or two down, a
        /// sunken floor) to 12 above it (three storeys of four over the claim's floor), 16 tall.
        /// </summary>
        public const int RoamStartBelow = 3, RoamStartAbove = 12;
        /// <summary>
        /// The safe box's caps: 32 across (a large room or a fenced yard; room for a whole community spread 3 m apart) and 12
        /// tall (three storeys: a safe room and the floors over it).
        /// </summary>
        public const int SafeMaxSide = 32, SafeMaxHeight = 12;
        /// <summary>The safe box it starts as: 9 by 9 around the player's feet, from 1 below to 3 above them (5 tall).</summary>
        public const int SafeStartRadius = 4, SafeStartBelow = 1, SafeStartAbove = 3;
        /// <summary>The lowest and highest cell a body may stand in (ScCommunity.Standable's range).</summary>
        public const int StandMinY = 2, StandMaxY = 250;
        /// <summary>A roam pick: this many columns tried (the zone's own pick tries 10 points).</summary>
        public const int RoamAttempts = 12;
        /// <summary>
        /// The roof rule (Roof): a floor that is its column's highest block with an open cell within this many under it (a
        /// building's roof, a raised deck over open ground) is no roam floor.
        /// </summary>
        public const int RoofAirDepth = 3;
        /// <summary>
        /// The partial-route rule (PartialRoute): a path whose goal is the pick (within GoalXZ across and GoalDy up or down)
        /// but whose real end stops more than ShortXZ across or ShortDy up or down from its goal is the pathfinder's partial
        /// route. Round RA1 fix (review L1a): ShortXZ is 1.5 m, not vanilla's 1.2 ("unreachable side",
        /// EntityMoveHelper.CalcIfUnreachablePos: 1.44 squared) - a pick cell with no node of its own ends on a diagonal
        /// neighbor's node, 1.41 m off, and is reachable; the raised-floor trap still ends a level down (ShortDy).
        /// </summary>
        public const float GoalXZ = 1f, GoalDy = 1.5f, ShortXZ = 1.5f, ShortDy = 1.5f;

        public static bool IsKind(string kind) { return kind == Roam || kind == Safe; }

        /// <summary>
        /// The Facilities tab's row key to its box kind (roamarea: roam, safearea: safe); null for any other key.
        /// </summary>
        public static string KindOfRow(string key)
        {
            return key == RowRoam ? Roam : key == RowSafe ? Safe : null;
        }

        /// <summary>The area's name in this machine's language: "Roam area", "Safe area".</summary>
        public static string Name(string kind)
        {
            return Localization.Get(kind == Roam ? "scAreaRoamName" : "scAreaSafeName");
        }

        // ------------------------------------------------------------------ limits (pure) ----

        /// <summary>
        /// The kind's cap across: the zone rectangle's longer side for the roam box, SafeMaxSide for the safe box.
        /// </summary>
        public static int MaxSide(string kind, int xMin, int xMax, int zMin, int zMax)
        {
            if (kind != Roam) return SafeMaxSide;
            return Math.Max(1, Math.Max(xMax - xMin + 1, zMax - zMin + 1));
        }

        public static int MaxHeight(string kind) { return kind == Roam ? RoamMaxHeight : SafeMaxHeight; }

        /// <summary>ScFacilityArea.Limit with the kind's caps. Pure.</summary>
        public static FacBox Limit(string kind, FacBox b, int xMin, int xMax, int zMin, int zMax)
        {
            return ScFacilityArea.Limit(b, xMin, xMax, zMin, zMax, MaxSide(kind, xMin, xMax, zMin, zMax), MaxHeight(kind));
        }

        /// <summary>ScFacilityArea.Push with the kind's caps (the editor's -/+ and keys mode's keys). Pure.</summary>
        public static FacBox Push(string kind, FacBox b, int side, int delta, int xMin, int xMax, int zMin, int zMax)
        {
            return ScFacilityArea.Push(b, side, delta, xMin, xMax, zMin, zMax, MaxSide(kind, xMin, xMax, zMin, zMax), MaxHeight(kind));
        }

        /// <summary>Limit with the zone of the community in scope (ScZone.Bounds). Any machine.</summary>
        public static FacBox LimitToZone(string kind, FacBox b)
        {
            int xMin, xMax, zMin, zMax;
            ScZone.Bounds(out xMin, out xMax, out zMin, out zMax);
            return Limit(kind, b, xMin, xMax, zMin, zMax);
        }

        /// <summary>Push with the zone of the community in scope. Any machine.</summary>
        public static FacBox PushInZone(string kind, FacBox b, int side, int delta)
        {
            int xMin, xMax, zMin, zMax;
            ScZone.Bounds(out xMin, out xMax, out zMin, out zMax);
            return Push(kind, b, side, delta, xMin, xMax, zMin, zMax);
        }

        /// <summary>
        /// The box the editor starts with when none is saved (pure): the roam area the zone's rectangle from RoamStartBelow under
        /// the claim block to RoamStartAbove over it; the safe area SafeStartRadius around the feet, SafeStartBelow under them to
        /// SafeStartAbove over them - each limited to the kind's caps and the zone.
        /// </summary>
        public static FacBox StartBox(string kind, Vector3i claim, Vector3i feet, int xMin, int xMax, int zMin, int zMax)
        {
            FacBox b = kind == Roam
                ? new FacBox(xMin, claim.y - RoamStartBelow, zMin, xMax, claim.y + RoamStartAbove, zMax)
                : new FacBox(feet.x - SafeStartRadius, feet.y - SafeStartBelow, feet.z - SafeStartRadius,
                             feet.x + SafeStartRadius, feet.y + SafeStartAbove, feet.z + SafeStartRadius);
            return Limit(kind, b, xMin, xMax, zMin, zMax);
        }

        // ------------------------------------------------------------------ reads ----

        /// <summary>The kind's box in c, when one is set.</summary>
        public static bool TryBox(Community c, string kind, out FacBox box)
        {
            box = default(FacBox);
            FacArea a;
            if (c == null || c.AreaBoxes == null || kind == null || !c.AreaBoxes.TryGetValue(kind, out a) || a == null || !a.Custom) return false;
            box = a.Box;
            return true;
        }

        /// <summary>The kind's edit counter in c (0 when never edited).</summary>
        public static int Edits(Community c, string kind)
        {
            FacArea a;
            return c != null && c.AreaBoxes != null && kind != null && c.AreaBoxes.TryGetValue(kind, out a) && a != null ? a.Edits : 0;
        }

        // ------------------------------------------------------------------ changes (server) ----

        private static FacArea Entry(Community c, string kind)
        {
            FacArea a;
            if (!c.AreaBoxes.TryGetValue(kind, out a) || a == null) c.AreaBoxes[kind] = a = new FacArea();
            return a;
        }

        /// <summary>Saves box as the kind's area in c (one more edit). Pure but for c; the caller saves.</summary>
        public static void Set(Community c, string kind, FacBox box)
        {
            FacArea a = Entry(c, kind);
            a.Box = box;
            a.Custom = true;
            a.Edits++;
        }

        /// <summary>Reset: the kind's area removed (one more edit; the counter stays). The caller saves.</summary>
        public static void Clear(Community c, string kind)
        {
            FacArea a = Entry(c, kind);
            a.Custom = false;
            a.Box = default(FacBox);
            a.Edits++;
        }

        /// <summary>
        /// ScFacilityKinds.ForgetHome: the old home's areas go, as the facility areas do (ScFacilityArea.ForgetAll). moved (a home
        /// before this one): both counters move on, so an editor open over the move is refused; the first home only drops areas
        /// set by hand (none on a new save). The safe area order ends with the safe area (ScSafeArea.ClearOrders).
        /// </summary>
        internal static void ForgetAll(Community c, bool moved)
        {
            if (c == null || c.AreaBoxes == null) return;
            if (moved) { Entry(c, Roam); Entry(c, Safe); }
            foreach (FacArea a in c.AreaBoxes.Values)
            {
                if (a == null || (!moved && !a.Custom)) continue;
                a.Custom = false;
                a.Box = default(FacBox);
                a.Edits++;
            }
#if SC_V34
            ScSafeArea.ClearOrders(c, "the home moved");
#endif
        }

        // ------------------------------------------------------------------ the op ----

        /// <summary>
        /// base.area (Owner: anyone unless SharedOwnerOnly - facility.area's access). strs: the kind (roam, safe). ints: mode
        /// (ScFacilityArea.ModeSave 0, ModeReset 1), the draft x1, y1, z1, x2, y2, z2, and the edit counter the editor opened
        /// at (a moved one is refused: scFacAreaChanged). The draft is limited on the server too (the kind's caps, the zone).
        /// Hints: edits, box (the saved box; "" after a reset), cleared (SA1: the members the safe area's reset gave All clear).
        /// </summary>
        [ScAction(Op, ScActionAccess.Owner)]
        private static void AreaOp(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            string kind = args.Str(0);
            int mode = args.Int(0, -1);
            if (!IsKind(kind)) { reply.Fail("scFacAreaNoBox"); return; }
            Community c = ScRegistry.Community;
            if (!c.HasHome) { reply.Fail("scNeedHome"); return; }
            if (mode != ScFacilityArea.ModeSave && mode != ScFacilityArea.ModeReset) { reply.Fail("scActionChanged"); return; }
            if (args.Int(7, -1) != Edits(c, kind)) { reply.Fail("scFacAreaChanged"); return; }
            FacBox draft = LimitToZone(kind, new FacBox(args.Int(1), args.Int(2), args.Int(3), args.Int(4), args.Int(5), args.Int(6)));
            int cleared = 0;
            FacBox was;
            bool had = TryBox(c, kind, out was);
            if (mode == ScFacilityArea.ModeReset)
            {
                Clear(c, kind);
#if SC_V34
                if (kind == Safe) cleared = ScSafeArea.ClearOrders(c, "the safe area was removed");
#endif
            }
            else Set(c, kind, draft);
            ScRegistry.SaveAtomic();
            reply.SetHint("edits", Edits(c, kind));
            reply.SetHint("box", mode == ScFacilityArea.ModeReset ? "" : draft.Text());
            if (cleared > 0) reply.SetHint("cleared", cleared);
            ScLog.Out("base area: the " + kind + " area " + (mode == ScFacilityArea.ModeReset ? (had ? "removed (was " + ScFacilityArea.Describe(was) + ")" : "reset (none was set)")
                      : "set to " + ScFacilityArea.Describe(draft)) + " (edit " + Edits(c, kind) + ")" + (cleared > 0 ? "; All clear for " + cleared + " member(s)" : "")
                      + (sender != null ? " by " + sender.EntityName : ""));
            reply.Done(mode == ScFacilityArea.ModeReset ? (kind == Roam ? "scAreaRoamRemoved" : "scAreaSafeRemoved") : "scAreaSaved");
        }

        /// <summary>
        /// A save's or reset's line on the machine that asked, in its own language ("Roam area saved."); a refusal: its reason.
        /// </summary>
        public static string DoneText(string kind, ScActionReply r)
        {
            if (r == null) return "";
            if (!r.Ok) return r.Text;
            return string.Format(r.Text, Name(kind));
        }

        /// <summary>
        /// A client after its own save or reset went through: the reply's counter and box into its areabox= copy at once (the
        /// facility areas' review fix 3), so an editor opened again before the next areabox= arrives starts from them. The host
        /// has the real entry already. Returns whether it changed the entry.
        /// </summary>
        public static bool ApplyReply(Community c, string kind, int mode, ScActionReply r)
        {
            if (c == null || c.AreaBoxes == null || r == null || !r.Ok || !IsKind(kind)) return false;
            if (mode != ScFacilityArea.ModeSave && mode != ScFacilityArea.ModeReset) return false;
            int edits = r.HintInt("edits", -1);
            if (edits < 0) return false;
            FacArea a = Entry(c, kind);
            if (a.Edits > edits) return false;                 // a newer areabox= came first
            a.Edits = edits;
            FacBox box;
            if (mode == ScFacilityArea.ModeSave && FacBox.TryParse(r.HintStr("box"), out box)) { a.Box = box; a.Custom = true; }
            else if (mode == ScFacilityArea.ModeReset) { a.Box = default(FacBox); a.Custom = false; }
            return true;
        }

        // ------------------------------------------------------------------ the save (areabox=) ----

        /// <summary>areabox='s text into into (ScFacilityArea.Parse: any clean kind kept, an unreadable entry skipped).</summary>
        public static void Parse(string val, Dictionary<string, FacArea> into)
        {
            ScFacilityArea.Parse(val, into);
        }

        /// <summary>ScRegistry's writer: areabox= while an area is set or was ever edited (to clients too).</summary>
        public static void WriteKeys(Community c, StringBuilder sb)
        {
            if (c == null || c.AreaBoxes.Count == 0) return;
            string t = ScFacilityArea.Write(c.AreaBoxes);
            if (t.Length > 0) sb.AppendLine(SaveKey + "=" + t);
        }

        // ------------------------------------------------------------------ roaming (RA1) ----

        /// <summary>
        /// The roof rule (pure): the standable cell (x, y, z) stands on its column's highest block (columnTop: World.GetHeight,
        /// the highest block that is not air) with an open cell (airAt) within RoofAirDepth under that block - a roof or a deck
        /// over open ground, which today's roaming never picks (the zone pick's "never a roof", review F3). A floor with
        /// something over it (a storey under a roof, a yard under a tree) and a floor on solid ground (terrain, a patio of cubes)
        /// is no roof.
        /// </summary>
        public static bool Roof(int y, int columnTop, Func<int, bool> airAt)
        {
            if (columnTop != y - 1) return false;
            for (int d = 2; d <= RoofAirDepth + 1; d++)
                if (y - d >= ScFacilityArea.WorldMinY && airAt(y - d)) return true;
            return false;
        }

        /// <summary>
        /// A roam pick inside box (pure; RA1, the user's Z3: every storey): up to attempts random columns (x, z) of the box (rand:
        /// lo inclusive, hi exclusive), each at least minStep across from (fromX, fromZ); in each, every cell from the box's
        /// bottom to its top that floor accepts (the cheap rules: the zone, Standable, SolidFloor, no roof) - then one of them at
        /// random that good accepts (the dear ones: not unreachable lately, GoodPost with its wreck test), so every storey of the
        /// column has the same chance. scratch is the caller's list (cleared here). False when no attempt found one.
        /// </summary>
        public static bool PickInBox(FacBox box, float fromX, float fromZ, float minStep, int attempts, Func<int, int, int> rand,
                                     Func<int, int, int, bool> floor, Func<int, int, int, bool> good, List<int> scratch, out Vector3i pick)
        {
            pick = default(Vector3i);
            for (int a = 0; a < attempts; a++)
            {
                int x = rand(box.X1, box.X2 + 1), z = rand(box.Z1, box.Z2 + 1);
                float dx = x + 0.5f - fromX, dz = z + 0.5f - fromZ;
                if (dx * dx + dz * dz < minStep * minStep) continue;
                scratch.Clear();
                int lo = Math.Max(box.Y1, StandMinY), hi = Math.Min(box.Y2, StandMaxY);
                for (int y = lo; y <= hi; y++) if (floor(x, y, z)) scratch.Add(y);
                while (scratch.Count > 0)
                {
                    int i = rand(0, scratch.Count);
                    int y = scratch[i];
                    if (good(x, y, z)) { pick = new Vector3i(x, y, z); return true; }
                    scratch.RemoveAt(i);
                }
            }
            return false;
        }

        /// <summary>
        /// The least walk of a roam pick inside a box (pure): the zone roam's MinZoneStep, but at most half the box's longer side,
        /// so a small box still has picks.
        /// </summary>
        public static float MinStep(FacBox box, float minZoneStep)
        {
            return Math.Min(minZoneStep, 0.5f * Math.Max(box.SizeX, box.SizeZ));
        }

        /// <summary>
        /// The partial-route rule (pure; RA1 item 4): the path's goal (PathEntity.toPos: the requested end plus Origin, world
        /// space) is the pick, within GoalXZ and GoalDy - a path to anywhere else is not this walk's to judge - and its real end
        /// (rawEndPos: the last node of the route ASPPathFinder.OnPathFinished kept) stops more than ShortXZ across or ShortDy
        /// up or down from that goal. 3.4's pathfinder answers an unreachable target with such a route to the nearest reachable
        /// node; under a raised floor that is the ground straight below it (memory: the partial path trap).
        /// </summary>
        public static bool PartialRoute(Vector3 target, Vector3 toPos, Vector3 rawEnd)
        {
            float gx = toPos.x - target.x, gz = toPos.z - target.z;
            if (gx * gx + gz * gz > GoalXZ * GoalXZ || Math.Abs(toPos.y - target.y) > GoalDy) return false;
            float ex = toPos.x - rawEnd.x, ez = toPos.z - rawEnd.z;
            return ex * ex + ez * ez > ShortXZ * ShortXZ || Math.Abs(toPos.y - rawEnd.y) > ShortDy;
        }

        /// <summary>
        /// The game side of the partial-route rule: the navigator's path when it is a fresh one (not seen before: seen keeps the
        /// last one looked at, as round nv1's gap check), planned (not pending) and not finished - partial (PartialRoute)?
        /// why says where it ended. False while there is nothing new to judge. Round RA1 fix (review L1b): offGrid - no loaded
        /// A* grid holds her, the target and the route's end GridMarginCells inside it (OnGrid): the grid is 76 m round each
        /// player, and a target off it, or a route cut by its edge, ends at the edge whether the spot is reachable or not. Such
        /// a route says nothing about the spot: the caller picks again (or pauses) without marking it unreachable.
        /// </summary>
        internal static bool PathPartial(EntityAlive self, Vector3 target, ref GamePath.PathEntity seen, out string why, out bool offGrid)
        {
            why = null;
            offGrid = false;
            GamePath.PathNavigate nav = self != null ? self.getNavigator() : null;
            GamePath.PathEntity path = nav != null ? nav.getPath() : null;
            if (path == null || path.isFinished() || ScCommunity.PathPending(self) || ReferenceEquals(seen, path)) return false;
            seen = path;
            if (!PartialRoute(target, path.toPos, path.rawEndPos)) return false;
            offGrid = !OnGrid(self.position, target, path.rawEndPos);
            why = "its route comes back partial: it ends at " + path.rawEndPos.x.ToString("0.#") + " " + path.rawEndPos.y.ToString("0.#") + " "
                  + path.rawEndPos.z.ToString("0.#") + ", short of " + path.toPos.x.ToString("0.#") + " " + path.toPos.y.ToString("0.#") + " "
                  + path.toPos.z.ToString("0.#") + (offGrid ? " (off the loaded path grid or at its edge: not marked)" : "") + " (rounds RA1 and SA1)";
            return true;
        }

        /// <summary>
        /// Round RA1 fix (review L1b): the three points (in a graph's own cells: GridGraph.transform's inverse, as
        /// ScRoute.OnGraph) lie ScRoute.GridMarginCells inside one width x depth graph. Pure.
        /// </summary>
        public static bool GridHoldsAll(Vector3 a, Vector3 b, Vector3 c, int width, int depth)
        {
            float m = ScRoute.GridMarginCells;
            return ScRoute.InsideGrid(a.x, a.z, width, depth, m) && ScRoute.InsideGrid(b.x, b.z, width, depth, m)
                   && ScRoute.InsideGrid(c.x, c.z, width, depth, m);
        }

        /// <summary>
        /// Round RA1 fix (review L1b): one loaded A* graph (AstarPath.active's GridGraphs: AstarManager's 76 m round each player
        /// and the hordes' and runs' lines) holds from, target and end (world positions) GridMarginCells inside it. False with
        /// no graph (nothing is judged then). A graph's own footprint off its transform: no node lookup (ScRoute.OnGraph's way).
        /// </summary>
        internal static bool OnGrid(Vector3 from, Vector3 target, Vector3 end)
        {
            AstarPath astar = AstarPath.active;
            Pathfinding.NavGraph[] graphs = astar != null && astar.data != null ? astar.graphs : null;
            if (graphs == null) return false;
            Vector3 o = Origin.position;
            for (int i = 0; i < graphs.Length; i++)
            {
                var g = graphs[i] as Pathfinding.GridGraph;
                if (g == null || g.transform == null) continue;
                if (GridHoldsAll(g.transform.InverseTransform(from - o), g.transform.InverseTransform(target - o), g.transform.InverseTransform(end - o),
                                 g.width, g.depth)) return true;
            }
            return false;
        }

        /// <summary>
        /// The roam floor rule on the world (the game side of PickInBox's floor test and the roam kind's editor tiles):
        /// ScCommunity.Standable over ScCommunity.SolidFloor, and no roof (Roof, on World.GetHeight).
        /// </summary>
        internal static bool RoamFloor(World w, int x, int y, int z)
        {
            if (y < StandMinY || y > StandMaxY || !ScCommunity.Standable(w, x, y, z)) return false;
            if (!ScCommunity.SolidFloor(w.GetBlock(new Vector3i(x, y - 1, z)))) return false;
            int top = w.GetHeight(x, z);
            if (top != y - 1) return true;                     // something over her floor: no roof (no closure made)
            return !Roof(y, top, yy => w.GetBlock(new Vector3i(x, yy, z)).isair);
        }

        // ------------------------------------------------------------------ the Facilities tab's rows ----

        /// <summary>The Roam area row (after Defense): the box's size or "Whole zone", what it does; Edit area edits it.</summary>
        internal static void AddRoamRow(List<FacilityEntry> into, EntityPlayer viewer)
        {
            Community c = ScRegistry.Community;
            if (c == null || !c.HasHome) return;
            FacBox b;
            bool set = TryBox(c, Roam, out b);
            var e = new FacilityEntry
            {
                Key = RowRoam,
                Name = Name(Roam),
                Icon = "ui_game_symbol_compass",
                Status = set ? SizeShort(b) : Localization.Get("scUiAreaRoamNone"),
                StatusColor = set ? ScFacilityTab.Good : ScFacilityTab.Dim,
                Sub = Localization.Get("scUiAreaRoamSub"),
                About = Localization.Get("scUiAreaRoamAbout"),
            };
            e.Fact("scUiAreaFactBox", set ? ScFacilityArea.SizeText(b) : Localization.Get("scUiAreaRoamNone"), set ? ScFacilityTab.Body : ScFacilityTab.Dim);
            into.Add(e);
        }

        /// <summary>The Safe area row (after the Roam area): the box's size or "Not set", how many are in it now.</summary>
        internal static void AddSafeRow(List<FacilityEntry> into, EntityPlayer viewer)
        {
            Community c = ScRegistry.Community;
            if (c == null || !c.HasHome) return;
            FacBox b;
            bool set = TryBox(c, Safe, out b);
            int n = 0;
#if SC_V34
            n = ScSafeArea.Count();
#endif
            var e = new FacilityEntry
            {
                Key = RowSafe,
                Name = Name(Safe),
                Icon = "ui_game_symbol_map_house",
                Status = set ? SizeShort(b) : Localization.Get("scUiAreaSafeNone"),
                StatusColor = set ? ScFacilityTab.Good : ScFacilityTab.Dim,
                Sub = n > 0 ? string.Format(Localization.Get("scUiSafeCount"), n) : Localization.Get("scUiAreaSafeSub"),
                About = Localization.Get("scUiAreaSafeAbout"),
            };
            e.Fact("scUiAreaFactBox", set ? ScFacilityArea.SizeText(b) : Localization.Get("scUiAreaSafeNone"), set ? ScFacilityTab.Body : ScFacilityTab.Dim);
            e.Fact("scUiAreaFactOrder", string.Format(Localization.Get("scUiSafeCount"), n), n > 0 ? ScFacilityTab.Warn : ScFacilityTab.Body);
            into.Add(e);
        }

        /// <summary>"12 by 9, 5 tall" for a row's status.</summary>
        private static string SizeShort(FacBox b)
        {
            return string.Format(Localization.Get("scUiAreaSet"), b.SizeX, b.SizeZ, b.SizeY);
        }

        // ------------------------------------------------------------------ console ----

        /// <summary>sc area &lt;roam|safe&gt; [show|reset] (server). Returns the lines to print.</summary>
        public static List<string> ConsoleCmd(string kind, string what)
        {
            var o = new List<string>();
            kind = (kind ?? "").ToLowerInvariant();
            if (!IsKind(kind))
            {
                o.Add("usage: sc area <roam|safe> [show|reset]");
                return o;
            }
            Community c = ScRegistry.Community;
            what = (what ?? "show").ToLowerInvariant();
            if (what == "reset")
            {
                FacBox was;
                bool had = TryBox(c, kind, out was);
                Clear(c, kind);
                int cleared = 0;
#if SC_V34
                if (kind == Safe) cleared = ScSafeArea.ClearOrders(c, "sc area safe reset");
#endif
                ScRegistry.SaveAtomic();
                o.Add(kind + " area: " + (had ? "removed (was " + ScFacilityArea.Describe(was) + ")" : "none was set") + " (edit " + Edits(c, kind) + ")"
                      + (cleared > 0 ? "; All clear for " + cleared + " member(s)" : ""));
            }
            else if (what != "show")
            {
                o.Add("usage: sc area " + kind + " [show|reset]");
                return o;
            }
            int xMin, xMax, zMin, zMax;
            ScZone.Bounds(out xMin, out xMax, out zMin, out zMax);
            FacBox b;
            o.Add(kind + " area: " + (TryBox(c, kind, out b) ? "set to " + ScFacilityArea.Describe(b) : "none set" + (kind == Roam ? " (roaming uses the whole zone)" : ""))
                  + "; edits " + Edits(c, kind) + "; caps " + MaxSide(kind, xMin, xMax, zMin, zMax) + " across, " + MaxHeight(kind) + " tall; the zone's rectangle "
                  + xMin + ".." + xMax + " x " + zMin + ".." + zMax);
#if SC_V34
            if (kind == Safe) o.Add("  " + ScSafeArea.Count() + " member(s) under the safe area order");
#endif
            return o;
        }
    }
}
