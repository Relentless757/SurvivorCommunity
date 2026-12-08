using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FA3a (2026-12-02; FACILITIES_PLAN.md section 2g, revision 2; BOUNDS_POWER_RANGE_RESEARCH.md section C; decisions 4, 13,
    /// 23, 33-35, 38): the Shooting Range.
    ///  - Pieces (FA1's framework): vanilla targets (RangeBlocks: the shooting range target, the target posters; placed with SC's
    ///    scRangeTargetHelper). A target counts only with a CLEAR LANE (decisions 33-35), worked out in the scan from block reads
    ///    (no colliders): from the target's cell, block by block along its facing - the +Z of its rotation; a two-sided target
    ///    (RangeTwoSidedBlocks) also the other way, the better lane kept - no block that stops a bullet (Block.IsCollideBullets) at
    ///    the target's height or one above, for at least RangeLaneMin blocks (measured up to RangeLaneMax), with a spot to stand on
    ///    (ScCommunity.StandableWalk's rule: two cells of room over a floor that is not water) in the lane RangeStandMin or more
    ///    blocks away, on the target's floor or one down (FA3a review: one up was never reachable - its floor would be a lane cell,
    ///    which passes bullets). Only the four square rotations (0-3) count; vanilla's shootingRangeTarget gets AllowedRotations
    ///    Basic90 (Config/blocks.xml; the posters extend it), so the helper turns it in quarter turns. A lane that reaches a chunk
    ///    not loaded is unknown: the piece keeps the lane the last scan gave it (FacKind.AuxOf's -1), unless what is known already
    ///    counts.
    ///  - The lane is saved with the piece in facpieces='s aux field: bits 0-4 the lane's length, 5-9 the nearest standing spot's
    ///    distance (0: none), bit 10 the back side of a two-sided target (FA3b walks there). A target without a clear lane does not
    ///    count (FacKind.Counts: Off, like an unpowered TV); with no counted target such a target still holds a level-0 site
    ///    (FacDef.OffSite), so the checklist shows beside it and says the lane is missing.
    ///  - Site: RangeRadius (8) around a target with a lane; levels 1, 2, 3 at RangeLevelTargets (1, 2, 3) targets with lanes.
    ///  - The rollover: RangeShootingXp (6/12/18) Shooting XP for each resident at home x(1 + RangeBonus: the best Firearms
    ///    Instructor at home) x Gun Nut (rangexp=1.5) - with RangeXpNeedsBout (decision 38) only for a resident who fired a
    ///    practice bout the day before (NoteBout, which round FA3b's live practice calls - ScRangePractice); each bout pays once.
    ///    Round FA3b: the bout record is saved in the community's facday= as bout.&lt;member id&gt;:D (it was this session's only), so a
    ///    bout fired before a quit still pays at the next rollover; the rollover drops it once paid, and any older one.
    /// </summary>
    public static class ScRange
    {
        public const string Id = "range";
        public const string KindTarget = "target";
        /// <summary>FA3b's once-a-day Target practice (facday=practice:D).</summary>
        public const string PracticeDay = "practice";
        /// <summary>Live practice exists (round FA3b, ScRangePractice): the range's XP is live unless RangePractice is switched off.</summary>
        public static bool PracticeBuilt = true;
        /// <summary>A lane's length and a standing spot's distance are saved in 5 bits each.</summary>
        public const int LaneCap = 31;
        private const int LaneMask = 31, StandShift = 5, BackBit = 1 << 10;
        /// <summary>A cell's flags for the lane rule (WorldCell; -1: not known). Round PL1 review: CellTrap - spikes, barbed wire,
        /// a cactus or a mine (Trap), never a floor to stand on (StandDy); 8 is ScLatrine's CellStep.</summary>
        public const int CellBullet = 1, CellRoom = 2, CellWater = 4, CellTrap = 16;

        private static byte targetKind;
        private static int daysTrained, lanesRead, lanesUnknown;

        /// <summary>ScFacilityKinds' static constructor: the Range's kind and facility (before the first world loads).</summary>
        internal static void Register()
        {
            targetKind = ScFacilityKinds.RegisterKind(new FacKind
            {
                Id = KindTarget, Facility = Id, Anchor = true, Names = () => ScConfig.RangeBlocks, Excludes = () => ScConfig.RangeBlocksExclude,
                OneKey = "scFacKindTarget1", ManyKey = "scFacKindTargetN", AuxOf = TargetAux,
                Counts = f => Counts(f.Rot, f.Aux, ScConfig.RangeLaneMin, ScConfig.RangeStandMin),
                Placed = f => SquareFacing(f.Rot),
            });
            ScFacilityKinds.RegisterFacility(new FacDef
            {
                Id = Id, NameKey = "scUiFacRange", Icon = "ui_game_symbol_marksmanship", Bounded = true, Levels = true, OffSite = true,
                Radius = () => ScConfig.RangeRadius, Span = () => ScConfig.FacilitySpan,
                MaxLevel = () => Math.Min(ScConfig.RangeLevelTargets.Length, ScConfig.FacilityLevelCost.Length + 1),
                Allowed = c => ScFacilityKinds.LevelFrom(c != null && c.Length > 0 ? c[0] : 0, ScConfig.RangeLevelTargets),
                KindIdx = new[] { targetKind },
                Kit = level => level == 2 ? ScConfig.RangeKit2 : level == 3 ? ScConfig.RangeKit3 : null,
                Checklist = s => Checklist(s),
            });
        }

        public static byte TargetKind { get { return targetKind; } }

        public static void Reset()
        {
            daysTrained = 0;
            lanesRead = 0;
            lanesUnknown = 0;
        }

        /// <summary>The level that works now (0: no range). Any machine (a client: its copy).</summary>
        public static int Level() { return ScFacilityKinds.Effective(Id); }

        // ------------------------------------------------------------------ the lane (pure) ----

        /// <summary>The aux a target piece keeps: its lane's length, the nearest standing spot's distance, the side.</summary>
        public static int PackAux(int lane, int stand, bool back)
        {
            return Math.Max(0, Math.Min(LaneCap, lane)) | (Math.Max(0, Math.Min(LaneCap, stand)) << StandShift) | (back ? BackBit : 0);
        }

        public static int LaneOf(int aux) { return aux & LaneMask; }
        public static int StandOf(int aux) { return (aux >> StandShift) & LaneMask; }
        public static bool BackOf(int aux) { return (aux & BackBit) != 0; }

        /// <summary>Does a target with this rotation and aux count (a square rotation, a lane of laneMin or more, a spot standMin or more away in it)?</summary>
        public static bool Counts(int rot, int aux, int laneMin, int standMin)
        {
            int lane = LaneOf(aux), stand = StandOf(aux);
            return SquareFacing(rot) && lane >= Math.Max(1, laneMin) && stand >= Math.Max(1, standMin) && stand <= lane;
        }

        /// <summary>
        /// Round FB1 fix F3: Counts' facing alone - a square rotation (0 to 3, upright), never one on its side, head first or at
        /// 45 degrees. The kind's Placed: what the upkeep's pieces level (allOn) still asks; the lane and the spot it skips.
        /// </summary>
        public static bool SquareFacing(int rot) { return rot >= 0 && rot <= 3; }

        /// <summary>The way a target's front faces at a square rotation (the +Z of the rotation: 0 +Z, 1 +X, 2 -Z, 3 -X); zero for any other.</summary>
        public static Vector3i Facing(int rot)
        {
            switch (rot)
            {
                case 0: return new Vector3i(0, 0, 1);
                case 1: return new Vector3i(1, 0, 0);
                case 2: return new Vector3i(0, 0, -1);
                case 3: return new Vector3i(-1, 0, 0);
                default: return Vector3i.zero;
            }
        }

        /// <summary>
        /// One side's lane from a target at p along dir (pure): cell(v) gives a cell's flags (CellBullet, CellRoom, CellWater) or -1 when
        /// it cannot tell (its chunk not loaded). Step k = 1..max: the cells at the target's height and one above must not stop a
        /// bullet; the lane is the run of such steps. stand: the nearest step at standMin or more, within the run, with a spot to stand
        /// on (StandAt); 0 with none. Returns the run, or -1 when a cell it needed was not known - unless the run so far already
        /// counts (laneMin or more with a spot to stand: the FA3a review), which it returns as it is.
        /// </summary>
        public static int LaneSide(Vector3i p, Vector3i dir, int max, int laneMin, int standMin, Func<Vector3i, int> cell, out int stand)
        {
            stand = 0;
            int run = 0;
            for (int k = 1; k <= max; k++)
            {
                var at = new Vector3i(p.x + dir.x * k, p.y, p.z + dir.z * k);
                int lo = cell(at), hi = cell(new Vector3i(at.x, at.y + 1, at.z));
                if (lo < 0 || hi < 0) return Qualifies(run, stand, laneMin) ? run : -1;
                if ((lo & CellBullet) != 0 || (hi & CellBullet) != 0) break;
                run = k;
                if (stand == 0 && k >= standMin)
                {
                    int s = StandAt(at, cell);
                    if (s < 0) return Qualifies(run, stand, laneMin) ? run : -1;
                    if (s > 0) stand = k;
                }
            }
            return run;
        }

        /// <summary>Does a run with this stand spot already count (laneMin or more, a spot to stand within it)?</summary>
        private static bool Qualifies(int run, int stand, int laneMin)
        {
            return run >= Math.Max(1, laneMin) && stand > 0 && stand <= run;
        }

        /// <summary>
        /// A spot to stand on in the column of at (pure): on the target's floor or one cell lower (in that order), two cells of room
        /// (air or grass) over a floor that is neither room nor water - ScCommunity.StandableWalk's rule - nor a trap (round PL1
        /// review: a spike trap or barbed wire has no movement collision, so it read as a floor). 1 yes, 0 no, -1 not known.
        /// One cell higher is never tried (the FA3a review): its floor would be the lane's own cell, which passes bullets.
        /// </summary>
        public static int StandAt(Vector3i at, Func<Vector3i, int> cell)
        {
            bool unknown;
            return StandDy(at, cell, out unknown) != int.MinValue ? 1 : unknown ? -1 : 0;
        }

        /// <summary>
        /// Round FA3b (pure): where she stands in the column of at - StandAt's rule, the same order - as the feet cell's offset from
        /// the target's height (0 or -1), or int.MinValue for none; unknown: a cell it needed was not known.
        /// </summary>
        public static int StandDy(Vector3i at, Func<Vector3i, int> cell, out bool unknown)
        {
            unknown = false;
            foreach (int dy in new[] { 0, -1 })
            {
                int h = at.y + dy;
                int floor = cell(new Vector3i(at.x, h - 1, at.z)), c0 = cell(new Vector3i(at.x, h, at.z)), c1 = cell(new Vector3i(at.x, h + 1, at.z));
                if (floor < 0 || c0 < 0 || c1 < 0) { unknown = true; continue; }
                if ((c0 & CellRoom) != 0 && (c1 & CellRoom) != 0 && (floor & (CellRoom | CellWater | CellTrap)) == 0) return dy;
            }
            return int.MinValue;
        }

        /// <summary>
        /// A target's aux (pure): 0 for a rotation that is not square (no lane); its front's lane, and for a two-sided target the back's
        /// too - the one that counts wins, then the longer, a tie to the front. -1 when it cannot tell: a side it needed reached a cell not
        /// known - except that a known side that counts with the lane at max cannot be beaten, so it stands.
        /// </summary>
        public static int LaneAux(Vector3i p, int rot, bool twoSided, int max, int laneMin, int standMin, Func<Vector3i, int> cell)
        {
            if (rot < 0 || rot > 3 || cell == null) return 0;
            max = Math.Max(1, Math.Min(LaneCap, max));
            Vector3i f = Facing(rot);
            int sf, sb;
            int lf = LaneSide(p, f, max, laneMin, standMin, cell, out sf);
            int front = lf >= 0 ? PackAux(lf, sf, false) : -1;
            if (!twoSided) return front;
            int lb = LaneSide(p, new Vector3i(-f.x, 0, -f.z), max, laneMin, standMin, cell, out sb);
            int back = lb >= 0 ? PackAux(lb, sb, true) : -1;
            if (front >= 0 && back >= 0) return Score(back, laneMin, standMin) > Score(front, laneMin, standMin) ? back : front;
            int known = front >= 0 ? front : back;
            if (known >= 0 && Counts(0, known, laneMin, standMin) && LaneOf(known) >= max) return known;
            return -1;
        }

        private static int Score(int aux, int laneMin, int standMin)
        {
            return (Counts(0, aux, laneMin, standMin) ? 1000 : 0) + LaneOf(aux);
        }

        // ------------------------------------------------------------------ the world's side (the scan) ----

        /// <summary>A block's flags for the lane rule: stops bullets, room (ScCommunity.Room: air or grass), water, a trap (round
        /// PL1 review: Trap; ScCommunity.Room is never one).</summary>
        public static int Flags(BlockValue b)
        {
            int f = 0;
            if (!b.isair)
            {
                Block bl = b.Block;
                if (bl != null && bl.IsCollideBullets) f |= CellBullet;
                if (Trap(bl)) f |= CellTrap;
            }
            if (ScCommunity.Room(b)) f |= CellRoom;
            if (b.isWater) f |= CellWater;
            return f;
        }

        /// <summary>
        /// Server, main thread (the scan): a cell's flags from its chunk's own block; -1 while that chunk is not loaded or not ready
        /// (decorating, unloading - the scan's own test). Below the world is solid, above it is air. Water lives in the chunk's own
        /// water layer since the game's water rework (BlockValue.isWater only knows the old water blocks): a cell with water in it is
        /// water and not room, so nobody stands in it and it is no floor; it does not stop a bullet.
        /// </summary>
        public static int WorldCell(World w, Vector3i v)
        {
            if (v.y < 0) return CellBullet;
            if (v.y > 255) return CellRoom;
            Chunk ch = w.GetChunkSync(World.toChunkXZ(v.x), World.toChunkXZ(v.z)) as Chunk;
            if (ch == null || ch.NeedsDecoration || ch.InProgressUnloading) return -1;
            int bx = World.toBlockXZ(v.x), bz = World.toBlockXZ(v.z);
            int f = Flags(ch.GetBlockNoDamage(bx, v.y, bz));
            if (ch.IsWater(bx, v.y, bz)) f = (f & ~CellRoom) | CellWater;
            return f;
        }

        /// <summary>Round PL1 review: a block that hurts a body in it - spikes, barbed wire, a cactus (BlockDamage and its
        /// kinds) or a mine (BlockMine). Never room (ScCommunity.Room) and never a floor to stand on (StandDy,
        /// ScLatrine.Standable).</summary>
        public static bool Trap(Block bl) { return bl is BlockDamage || bl is BlockMine; }

        /// <summary>Is this target one that can be shot from either side (RangeTwoSidedBlocks, prefixes)?</summary>
        public static bool TwoSided(string blockName)
        {
            if (string.IsNullOrEmpty(blockName)) return false;
            foreach (string p in ScConfig.RangeTwoSidedBlocks)
                if (!string.IsNullOrEmpty(p) && blockName.StartsWith(p, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>The scan's aux of a target (FacKind.AuxOf; the server's main thread): its lane, or -1 (keep the last) while unknown.</summary>
        private static int TargetAux(Chunk ch, Vector3i p, BlockValue bv)
        {
            GameManager gm = GameManager.Instance;
            World w = gm != null ? gm.World : null;
            if (w == null) return -1;
            string name = bv.Block != null ? bv.Block.GetBlockName() : "";
            int aux = LaneAux(p, bv.rotation, TwoSided(name), ScConfig.RangeLaneMax, ScConfig.RangeLaneMin, ScConfig.RangeStandMin, v => WorldCell(w, v));
            lanesRead++;
            if (aux < 0) lanesUnknown++;
            return aux;
        }

        // ------------------------------------------------------------------ practice bouts (decision 38; round FA3b feeds them) ----

        /// <summary>The bout record's facday= id for a member (round FA3b): bout.&lt;member id&gt;.</summary>
        public static string BoutKey(Member m) { return ScRangePractice.BoutPrefix + m.Id.ToString(CultureInfo.InvariantCulture); }

        /// <summary>A member fired a practice bout on this day (her Range XP at the next rollover). Server; the community in scope; saved (facday=).</summary>
        public static void NoteBout(Member m, int day)
        {
            NoteBout(ScRegistry.Ready ? ScRegistry.Community : null, m, day);
        }

        /// <summary>Pure: the bout record of c (facday=bout.&lt;id&gt;:day).</summary>
        public static void NoteBout(Community c, Member m, int day)
        {
            if (c != null && m != null) ScFacDay.Mark(c, BoutKey(m), day);
        }

        /// <summary>
        /// Did she fire a bout on the day the rollover of day `day` closes (day - 1)? Only that day (the FA3a review): a bout pays once,
        /// at the next rollover (PaidBout drops it), and a clock set back never replays one. The community in scope.
        /// </summary>
        public static bool FiredBout(Member m, int day)
        {
            return FiredBout(ScRegistry.Ready ? ScRegistry.Community : null, m, day);
        }

        /// <summary>Pure: FiredBout on c's record.</summary>
        public static bool FiredBout(Community c, Member m, int day)
        {
            int d;
            return c != null && m != null && c.FacDays.TryGetValue(BoutKey(m), out d) && d == day - 1;
        }

        /// <summary>Pure: has she a bout noted for this very day (fired today: no second one counts)?</summary>
        public static bool FiredOn(Community c, Member m, int day)
        {
            int d;
            return c != null && m != null && c.FacDays.TryGetValue(BoutKey(m), out d) && d == day;
        }

        /// <summary>The rollover paid her bout: it is gone, so it never pays again. The community in scope.</summary>
        public static void PaidBout(Member m)
        {
            PaidBout(ScRegistry.Ready ? ScRegistry.Community : null, m);
        }

        /// <summary>Pure: PaidBout on c's record.</summary>
        public static void PaidBout(Community c, Member m)
        {
            if (c != null && m != null) c.FacDays.Remove(BoutKey(m));
        }

        /// <summary>Pure, the rollover of day `day`: c's bouts from before day - 1 can never pay; they are dropped. How many.</summary>
        public static int DropStale(Community c, int day)
        {
            if (c == null || c.FacDays.Count == 0) return 0;
            var stale = new List<string>();
            foreach (KeyValuePair<string, int> kv in c.FacDays)
                if (kv.Key.StartsWith(ScRangePractice.BoutPrefix, StringComparison.Ordinal) && kv.Value < day - 1) stale.Add(kv.Key);
            foreach (string k in stale) c.FacDays.Remove(k);
            return stale.Count;
        }

        /// <summary>Bouts noted in c's record now (fired today or yesterday, not yet paid).</summary>
        public static int BoutsNoted(Community c)
        {
            int n = 0;
            if (c != null) foreach (string k in c.FacDays.Keys) if (k.StartsWith(ScRangePractice.BoutPrefix, StringComparison.Ordinal)) n++;
            return n;
        }

        /// <summary>
        /// Is the Range's daily XP live: without the bout rule (RangeXpNeedsBout false), or with live practice built and switched on
        /// (round FA3b: RangePractice)? Gun Nut and Firearms Instructor are inert while it is not (ScFeatures.Has(Range), the FA3a
        /// review), and the tab says the XP waits.
        /// </summary>
        public static bool XpLive()
        {
            return !ScConfig.RangeXpNeedsBout || (PracticeBuilt && ScConfig.RangePractice);
        }

        /// <summary>Pure: does she earn the Range's XP - always without the bout rule, else only after a bout.</summary>
        public static bool Earns(bool needsBout, bool firedBout)
        {
            return !needsBout || firedBout;
        }

        /// <summary>The instructor's multiplier now: the best Firearms Instructor at home (1 with none). who: her, or null.</summary>
        public static float InstructorMult(out Member who)
        {
            float bonus = ScLifeSkills.RangeBonus(out who);
            return 1f + bonus;
        }

        /// <summary>
        /// Server, the rollover (ScStockpile.DailyConsume, after the Gym; the community in scope): the Range's Shooting XP for each
        /// resident at home who earns it (Earns: with RangeXpNeedsBout only after a fired bout), and the instructor's own XP for it.
        /// </summary>
        public static void Daily(int day, StringBuilder summary)
        {
            try
            {
                DropStale(ScRegistry.Community, day);
                int lv = Level();
                int baseXp = ScGym.XpAt(lv, ScConfig.RangeShootingXp);
                if (lv <= 0 || baseXp <= 0) return;
                Member instructor;
                float mult = InstructorMult(out instructor);
                int n = 0, noBout = 0;
                foreach (Member m in ScRegistry.Members.Values)
                {
                    if (!ScGym.AtHome(m)) continue;
                    bool fired = FiredBout(m, day);
                    if (fired) PaidBout(m);                // each bout pays once (the FA3a review)
                    if (!Earns(ScConfig.RangeXpNeedsBout, fired)) { noBout++; continue; }
                    ScSkills.AddXp(m, Skill.Shooting, ScGym.XpFor(baseXp, mult, ScTraitEffects.RangeXpMult(m)));
                    n++;
                }
                if (n == 0)
                {
                    // once per load (the FA3a review: every rollover of every range said it)
                    if (noBout > 0) ScLog.OnceOut("range-no-bout", "range: level " + lv + " - no Shooting XP: none of the " + noBout
                                                  + " resident(s) at home fired a practice bout the day before (day " + day + "; said once per load)");
                    return;
                }
                daysTrained++;
                if (instructor != null) ScLifeSkills.OnRangeTrained(instructor);
                if (summary != null)
                {
                    if (summary.Length > 0) summary.Append(' ');
                    summary.Append(string.Format(Localization.Get("scDailyRange"), n, Math.Max(1, (int)Math.Round(baseXp * mult))));
                }
                ScLog.Out("range: level " + lv + " trained " + n + " resident(s), +" + baseXp + " Shooting XP x" + mult.ToString("0.##", CultureInfo.InvariantCulture)
                          + (instructor != null ? " (instructor " + instructor.Name + ")" : "") + (noBout > 0 ? "; " + noBout + " without a bout" : "") + " (day " + day + ")");
            }
            catch (Exception e)
            {
                ScLog.Once("range-daily", e);
            }
        }

        // ------------------------------------------------------------------ the checklist HUD ----

        /// <summary>The checklist rows now (XUiC_ScFacilityHud through FacDef.Checklist). Any machine: a client reads its copy.</summary>
        public static List<FacCheck> Checklist(FacState s)
        {
            int have = ScRegistry.Ready ? ScRegistry.Community.Get(Resource.Materials) : 0;
            return ChecklistFor(s, ScFacilityKinds.Bought(Id), ScFacilityKinds.Top(Id), have);
        }

        /// <summary>
        /// The rows for a state, the level bought, the top and the stockpile's materials: the targets with a clear lane the target level
        /// needs, buying it when it is above the level bought, the targets in the site without a clear lane (and what a lane is), and the
        /// targets too far away to count; at the top, "Top level reached".
        /// </summary>
        public static List<FacCheck> ChecklistFor(FacState s, int bought, int top, int materials)
        {
            var o = new List<FacCheck>();
            int target = ScLounge.Target(bought, s.Allowed, top);
            int[] steps = ScConfig.RangeLevelTargets;
            int lanes = s.In != null && s.In.Length > 0 ? s.In[0] : 0;
            if (target <= 0) o.Add(new FacCheck(Localization.Get("scUiFacTopLevel"), FacCheck.Done));
            else
            {
                int want = steps != null && target <= steps.Length ? steps[target - 1] : 0;
                o.Add(new FacCheck(string.Format(Localization.Get("scFacHudTargets"), target, lanes, want), lanes >= want ? FacCheck.Done : FacCheck.Todo));
                if (target > Math.Max(1, bought))
                    o.Add(new FacCheck(string.Format(Localization.Get("scFacHudBuy"), target, ScFacilityKinds.CostOf(target), materials), FacCheck.Todo));
            }
            int noLane = s.OffIn != null && s.OffIn.Length > 0 ? s.OffIn[0] : 0;
            if (noLane > 0)
            {
                o.Add(new FacCheck(string.Format(Localization.Get("scFacHudNoLane"), noLane), FacCheck.Todo));
                o.Add(new FacCheck(string.Format(Localization.Get("scFacHudLaneRule"), ScConfig.RangeLaneMin, ScConfig.RangeStandMin), FacCheck.Note));
            }
            string far = ScFacilityKinds.CountsText(Id, s.Out);
            if (far.Length > 0) o.Add(new FacCheck(string.Format(Localization.Get(s.Custom ? "scFacHudOutside" : "scFacHudFar"), far), FacCheck.Note));
            return o;
        }

        // ------------------------------------------------------------------ console ----

        /// <summary>sc facility's Range line.</summary>
        public static string ConsoleLine()
        {
            int lv = Level();
            Member instructor;
            float mult = InstructorMult(out instructor);
            return "range: level " + lv + " gives +" + ScGym.XpAt(lv, ScConfig.RangeShootingXp) + " Shooting XP a day"
                   + (ScConfig.RangeXpNeedsBout ? " to each resident who fired a practice bout (" + BoutsNoted(ScRegistry.Ready ? ScRegistry.Community : null) + " bout(s) noted, unpaid"
                                                  + (XpLive() ? "" : "; target practice is switched off") + ")"
                                                : " to each resident at home")
                   + ", x" + mult.ToString("0.##", CultureInfo.InvariantCulture) + (instructor != null ? " (instructor " + instructor.Name + ")" : " (no instructor at home)")
                   + "; lanes read this session: " + lanesRead + " (" + lanesUnknown + " unknown, kept the last); " + daysTrained + " training day(s)";
        }

        /// <summary>sc facility pieces: a target's lane in words.</summary>
        public static string Describe(FacPiece f)
        {
            int lane = LaneOf(f.Aux), stand = StandOf(f.Aux);
            bool counts = Counts(f.Rot, f.Aux, ScConfig.RangeLaneMin, ScConfig.RangeStandMin);
            if (f.Rot > 3) return "not square (rotation " + f.Rot + "): no lane";
            return (counts ? "counts: " : "no clear lane: ") + "lane " + lane + " block(s) " + (BackOf(f.Aux) ? "behind (two-sided)" : "in front")
                   + ", " + (stand > 0 ? "a spot to stand " + stand + " away" : "no spot to stand " + ScConfig.RangeStandMin + "+ away");
        }
    }
}
