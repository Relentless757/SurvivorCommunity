using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FA1 (2026-12-01; FACILITIES_PLAN.md section 2d with revision 4: decisions 26, 50, 51): the Latrine. Capacity, no site and
    /// no levels: every porta potty in the home zone (LatrineBlocks, minus its loose parts and damaged ones) plus the pits dug
    /// (Community.LatrinePits, at most LatrinePitsMax). Toilets do not count (no water system yet; LatrineBlocks can add them).
    ///  - Need: ceil(members / LatrineMembersPer), from LatrineFromMembers members (fewer: none needed).
    ///  - Dirty: one clean clock for the whole community (Community.LatrineCleanDay, latrineclean=). It starts the day the first
    ///    latrine is counted, and a new latrine shares the clock of the ones already there. Not cleaned for LatrineDirtyDays days,
    ///    every latrine is dirty and counts as missing. Fable review fix 8: the clock stays when the last latrine goes, so taking
    ///    them all away and putting one back never cleans them; part 3 (review fix 3): it is also frozen while there are none
    ///    (Community.LatrineIdleDay, CleanDayNow), so one put back has the days left - or the dirt - the old ones had. Only a new
    ///    home starts it again (ScFacilityKinds.ForgetHome).
    ///  - Morale part "Latrines": with a need, enough usable ones +LatrineMorale, short -LatrineShortMorale per one missing; no need, 0.
    ///  - Clean the latrines: LatrineCleanWater Water per latrine, resets the clock - only once they are dirty (review fix 11: nothing
    ///    to clean is refused, never charged); at once until round LT1, a member's job since (below). Dig a pit latrine:
    ///    LatrinePitMaterials Materials, +1 latrine with no block, at most LatrinePitsMax; a pit gets dirty with the rest.
    ///  - Round LT1 (2026-12-03, the user's spec): Clean the latrines is an Assign - the player picks one free member (one cleaner
    ///    at a time); the Water is spent when she accepts; she walks to the nearest porta potty (with only pits: beside the land
    ///    claim block, Community.Home), stands at it facing it and cleans for LatrineCleanMinutes real minutes, playing SC's own
    ///    clips (CleanClips, ScOwnClips) in a rotation, each its own length, never the same twice in a row. Done, the clock starts
    ///    again and she goes back to her routine. Her job is a ScTraining session of kind KindLatrine (train=), so she is busy as
    ///    a trainee is, a fight pauses her, hurt, sick, down or away ends it, and the gym's deadline applies (GymDeadlineFactor x
    ///    its length). An early end - stopped, or any other - gives nothing back. VoiceStart, VoiceDuring and VoiceEnd are the
    ///    voice hooks: round INT10 fills them with round VO13's latrine lines (ScActivityVoice), and TickJob ticks those lines
    ///    each second while her body is loaded. Review fix: while her body is unloaded the time runs on as if she kept
    ///    cleaning (TickJob), so the job can finish while the players are away. Round FX10 (review): her start line at her
    ///    arrival (the first tick she works at her spot), as the gym's, not at the Assign.
    /// FA2's sickness reads the same figures. A client reads the server's (faclv='s extras: Extras).
    /// </summary>
    public static class ScLatrine
    {
        public const string Id = ScFacilityKinds.Latrine;
        /// <summary>
        /// "No clock yet" (review fix 11: int.MinValue, not -1, so a clean day below 0 is a real day - the console's "dirty" on
        /// world day 1 or 2 sets one).
        /// </summary>
        public const int NoClock = int.MinValue;

        /// <summary>The figures the tab, morale and the console read.</summary>
        public struct Facts
        {
            public int Potties, Pits, Total, Members, Need, Usable, CleanDay, DaysLeft;
            public bool Dirty;
        }

        // ------------------------------------------------------------------ the rules (pure) ----

        /// <summary>Latrines needed for this many members: ceil(members / LatrineMembersPer) from LatrineFromMembers members, else 0.</summary>
        public static int NeedFor(int members)
        {
            if (members <= 0 || members < ScConfig.LatrineFromMembers) return 0;
            int per = Math.Max(1, ScConfig.LatrineMembersPer);
            return (members + per - 1) / per;
        }

        /// <summary>Dirty: the clock runs (cleanDay set, any day, below 0 too) and LatrineDirtyDays or more days passed since (0: never dirty).</summary>
        public static bool IsDirty(int cleanDay, int today)
        {
            int days = ScConfig.LatrineDirtyDays;
            return days > 0 && cleanDay != NoClock && (long)today - cleanDay >= days;
        }

        /// <summary>Days until they are dirty (0: dirty now; -1: never, or no clock).</summary>
        public static int DaysLeft(int cleanDay, int today)
        {
            int days = ScConfig.LatrineDirtyDays;
            if (days <= 0 || cleanDay == NoClock) return -1;
            return (int)Math.Max(0L, days - ((long)today - cleanDay));
        }

        /// <summary>The morale part: 0 with no need; +LatrineMorale with enough usable; -LatrineShortMorale per one short.</summary>
        public static int MoraleFor(int need, int usable)
        {
            if (need <= 0) return 0;
            if (usable >= need) return ScConfig.LatrineMorale;
            return -ScConfig.LatrineShortMorale * (need - Math.Max(0, usable));
        }

        /// <summary>The pits that count (no more than LatrinePitsMax, if the setting was lowered).</summary>
        public static int PitsCounted(int pits) { return Math.Max(0, Math.Min(pits, ScConfig.LatrinePitsMax)); }

        /// <summary>All the figures from the counts, the members, the clock and the day.</summary>
        public static Facts Work(int potties, int pits, int members, int cleanDay, int today)
        {
            var f = new Facts { Potties = Math.Max(0, potties), Pits = PitsCounted(pits), Members = Math.Max(0, members), CleanDay = cleanDay };
            f.Total = f.Potties + f.Pits;
            f.Need = NeedFor(f.Members);
            f.Dirty = f.Total > 0 && IsDirty(cleanDay, today);
            f.Usable = f.Dirty ? 0 : f.Total;
            f.DaysLeft = f.Total > 0 ? DaysLeft(cleanDay, today) : -1;
            return f;
        }

        // ------------------------------------------------------------------ the community's figures ----

        /// <summary>
        /// The community in scope's figures: the server works them out; a client reads the server's (faclv='s extras), so both show
        /// the same. Never throws.
        /// </summary>
        public static Facts Now()
        {
            try
            {
                if (!ScRegistry.Ready) return new Facts { CleanDay = NoClock, DaysLeft = -1 };
                FacState s = ScFacilityKinds.State(Id);
                if (ScMirror.Active)
                {
                    var f = new Facts
                    {
                        Potties = s.Allowed, Need = s.Extra1(0), Usable = s.Extra1(1), Dirty = s.Extra1(2) != 0, DaysLeft = s.Extra.Length > 3 ? s.Extra[3] : -1,
                        Total = s.Extra1(4), Pits = s.Extra1(5), Members = ScRegistry.Members.Count, CleanDay = ScRegistry.Community.LatrineCleanDay,
                    };
                    return f;
                }
                Community c = ScRegistry.Community;
                int today = ScCommunity.Today;
                return Work(s.Allowed, c.LatrinePits, ScRegistry.Members.Count, CleanDayNow(c.LatrineCleanDay, c.LatrineIdleDay, today), today);
            }
            catch (Exception e)
            {
                ScLog.Once("latrine-now", e);
                return new Facts { CleanDay = NoClock, DaysLeft = -1 };
            }
        }

        /// <summary>Server (ScFacilityKinds.EncodeDerived): what clients get - need, usable, dirty, days left, total, pits.</summary>
        internal static int[] Extras(FacState s)
        {
            Community c = ScRegistry.Community;
            int today = ScCommunity.Today;
            Facts f = Work(s != null ? s.Allowed : 0, c.LatrinePits, ScRegistry.Members.Count, CleanDayNow(c.LatrineCleanDay, c.LatrineIdleDay, today), today);
            return new[] { f.Need, f.Usable, f.Dirty ? 1 : 0, f.DaysLeft, f.Total, f.Pits };
        }

        /// <summary>The morale part now (server; ScMorale.Compute - a client reads the server's).</summary>
        public static int Morale()
        {
            Facts f = Now();
            return MoraleFor(f.Need, f.Usable);
        }

        /// <summary>
        /// The clean day as it counts today: while the base has no latrine (idleDay set: the day the last one went) the clock is
        /// frozen, so the days since idleDay are added back - a latrine put back has the days left, or the dirt, the old ones had
        /// when the last went. Pure.
        /// </summary>
        public static int CleanDayNow(int cleanDay, int idleDay, int today)
        {
            if (cleanDay == NoClock || idleDay == NoClock) return cleanDay;
            long d = (long)cleanDay + Math.Max(0L, (long)today - idleDay);
            return (int)Math.Max(int.MinValue + 1L, Math.Min(int.MaxValue, d));
        }

        /// <summary>
        /// The clock rule (pure; KeepClock applies it): it starts the day the first latrine is counted; with none left it freezes
        /// (idle = the day the last went; review fix 8 then part 3's review fix 3: neither reset nor running, so taking them all away
        /// never cleans them and a long empty spell never dirties them); the first one back thaws it (the empty days are added to the
        /// clean day); a clean or idle day after today (the world's day set back) is pulled back to today.
        /// </summary>
        public static void Clock(int total, int today, ref int cleanDay, ref int idleDay)
        {
            if (cleanDay == NoClock)
            {
                idleDay = NoClock;
                if (total > 0) cleanDay = today;
                return;
            }
            if (idleDay != NoClock && idleDay > today) idleDay = today;
            if (total <= 0) { if (idleDay == NoClock) idleDay = today; }
            else if (idleDay != NoClock) { cleanDay = CleanDayNow(cleanDay, idleDay, today); idleDay = NoClock; }
            if (cleanDay > today) cleanDay = today;
        }

        /// <summary>Server: the clean clock follows the latrines (Clock). True when it changed.</summary>
        internal static bool KeepClock(Community c)
        {
            if (c == null || !ScRegistry.Loaded) return false;
            FacState s;
            int potties = ScFacilityKinds.Derive(c).TryGetValue(Id, out s) && s != null ? s.Allowed : 0;
            int total = potties + PitsCounted(c.LatrinePits), today = ScCommunity.Today, was = c.LatrineCleanDay, wasIdle = c.LatrineIdleDay;
            int clean = c.LatrineCleanDay, idle = c.LatrineIdleDay;
            Clock(total, today, ref clean, ref idle);
            c.LatrineCleanDay = clean;
            c.LatrineIdleDay = idle;
            if (was == clean && wasIdle == idle) return false;
            ScLog.Verbose("latrine: clean clock " + DayText(was) + " -> " + DayText(clean) + ", idle since " + DayText(wasIdle) + " -> " + DayText(idle) + " (" + total
                          + " latrine(s), day " + today + ")");
            return true;
        }

        private static string DayText(int d) { return d == NoClock ? "none" : d.ToString(System.Globalization.CultureInfo.InvariantCulture); }

        /// <summary>The day rollover (ScTicker, after the scan): the clock kept, and a line when the latrines that are needed are dirty.</summary>
        public static void Daily(int day, StringBuilder summary)
        {
            try
            {
                if (!ScRegistry.Loaded) return;
                KeepClock(ScRegistry.Community);
                Facts f = Now();
                if (f.Need > 0 && f.Dirty && summary != null) summary.Append(' ').Append(Localization.Get("scDailyLatrinesDirty"));
            }
            catch (Exception e) { ScLog.Once("latrine-daily", e); }
        }

        // ------------------------------------------------------------------ the actions (Facilities tab, facility.do) ----

        /// <summary>
        /// Why nobody can be assigned to clean the latrines now, as a finished line; null = she can. A read (a client asks its
        /// copy: the facts from faclv=, the stockpile and train= are all on a client). Round LT1: the checks to start a job;
        /// WhyNotAssign adds the one cleaner who may be stopped.
        /// </summary>
        public static string WhyNotClean()
        {
            if (!ScRegistry.Ready || !ScRegistry.Community.HasHome) return Localization.Get("scNeedHome");
            Facts f = Now();
            if (f.Total <= 0) return Localization.Get("scLatNoneToClean");
            // review fix 11: only dirty latrines are cleaned - with LatrineDirtyDays 0 they never are, and clean ones cost nothing
            if (ScConfig.LatrineDirtyDays <= 0) return Localization.Get("scLatNeverDirty");
            if (!f.Dirty)
                return f.DaysLeft == 1 ? Localization.Get("scLatNotDirtyOne")
                     : f.DaysLeft > 1 ? string.Format(Localization.Get("scLatNotDirty"), f.DaysLeft)
                     : Localization.Get("scLatNotDirtyYet");     // part 3 (review fix 6): no clock yet - no day count
            Community c = ScRegistry.Community;
            int cost = CleanCost(f), water = c.Get(Resource.Water);
            if (water < cost) return string.Format(Localization.Get("scLatCleanNoWater"), cost, water, f.Total);
            return null;
        }

        /// <summary>The Water cleaning takes: LatrineCleanWater for each latrine (porta potties and pits).</summary>
        public static int CleanCost(Facts f) { return Math.Max(0, ScConfig.LatrineCleanWater) * Math.Max(0, f.Total); }

        /// <summary>Why a pit latrine cannot be dug now; null = it can. A read.</summary>
        public static string WhyNotDig()
        {
            if (!ScRegistry.Ready || !ScRegistry.Community.HasHome) return Localization.Get("scNeedHome");
            Community c = ScRegistry.Community;
            if (ScConfig.LatrinePitsMax <= 0) return Localization.Get("scLatPitsOff");
            if (c.LatrinePits >= ScConfig.LatrinePitsMax) return string.Format(Localization.Get("scLatPitsFull"), ScConfig.LatrinePitsMax);
            int cost = Math.Max(0, ScConfig.LatrinePitMaterials), have = c.Get(Resource.Materials);
            if (have < cost) return string.Format(Localization.Get("scLatPitNoMats"), cost, have);
            return null;
        }

        /// <summary>Digs a pit latrine: Materials from the stockpile, one more latrine with no block. Server only (facility.do).</summary>
        public static bool Dig(EntityPlayer player, out string message)
        {
            if (!ScCommunity.IsHost || !ScRegistry.Loaded) { message = Localization.Get("scHostOnly"); return false; }
            message = WhyNotDig();
            if (message != null) return false;
            try
            {
                Community c = ScRegistry.Community;
                int cost = Math.Max(0, ScConfig.LatrinePitMaterials);
                c.Add(Resource.Materials, -cost);
                c.LatrinePits++;
                KeepClock(c);                       // the first latrine starts the clock; a new pit shares a running one
                ScRegistry.SaveAtomic();
                ScMorale.Recompute();
                message = string.Format(Localization.Get("scLatPitDug"), cost);
                ScLog.Out("latrine: a pit latrine dug for " + cost + " materials" + (player != null ? " by " + player.EntityName : "") + " (" + c.LatrinePits + " pit(s)); morale now " + c.Morale);
                return true;
            }
            catch (Exception e)
            {
                ScLog.Once("latrine-dig", e);
                message = Localization.Get("scInternal");
                return false;
            }
        }

        // ------------------------------------------------------------------ round LT1: the job (one member cleans) ----

        /// <summary>The refusal an order path gives the cleaner (ScTraining.BusyKeyOf), and what she says to a job
        /// order.</summary>
        public const string BusyKey = "scLatBusy", BusySayKey = "scLatBusySay";
        /// <summary>Her spot's kind word in train=: a porta potty (the facility kind's own word), or the land claim (only
        /// pits).</summary>
        public const string PiecePotty = ScFacilityKinds.KindPotty, PieceHome = "home";
        /// <summary>The clips she plays while she cleans (Resources/SCDailyLife.unity3d; not in the repo - see
        /// DEVELOPER.md).</summary>
        public static readonly string[] CleanClips =
        {
            "AS_DailyLife_Grooming_Mopping_01", "AS_DailyLife_Grooming_Mopping_02", "AS_DailyLife_Chores_WipeSurface_Standing_01",
        };
        /// <summary>A clip that would not start is tried again this much later; one ended early (a fight, a shove) waits this
        /// long.</summary>
        public const float ClipRetrySeconds = 2f;

        private static int jobsStarted, jobsDone, jobsStopped, jobsEnded, respots, clipsPlayed, clipsFailed, clipsCut;
        /// <summary>Review fix: the job's ticks with her body unloaded (the time running on without her).</summary>
        private static int unloadedTicks;
        private static readonly Dictionary<string, int> jobEnds = new Dictionary<string, int>();
        private static readonly System.Random roll = new System.Random();

        public static void Reset()
        {
            jobsStarted = jobsDone = jobsStopped = jobsEnded = respots = clipsPlayed = clipsFailed = clipsCut = unloadedTicks = 0;
            jobEnds.Clear();
        }

        /// <summary>The member cleaning the latrines now (null: nobody). A read (a client's copy too).</summary>
        public static Member Cleaner()
        {
            if (!ScRegistry.Ready) return null;
            foreach (Member m in ScRegistry.Members.Values) if (ScTraining.LatrineOf(m) != null) return m;
            return null;
        }

        /// <summary>The Assign's WhyNot (asked before the pick opens): with someone cleaning it stays usable to stop her; else
        /// WhyNotClean.</summary>
        public static string WhyNotAssign()
        {
            if (!ScRegistry.Ready || !ScRegistry.Community.HasHome) return Localization.Get("scNeedHome");
            if (Cleaner() != null) return null;
            return WhyNotClean();
        }

        /// <summary>The Assign's PickState: 0 she cleans (the pick stops her), 1 she does not.</summary>
        public static int PickState(Member m) { return ScTraining.LatrineOf(m) != null ? 0 : 1; }

        /// <summary>The Latrines row's line while someone cleans ("" nobody): who, and the minutes left. A read (a client's copy
        /// too).</summary>
        public static string NowLine()
        {
            Member m = Cleaner();
            if (m == null) return "";
            return string.Format(Localization.Get("scUiFacLatNow"), m.Name, ScTraining.MinutesLeft(m.Train, ScTraining.DayMinutes()));
        }

        /// <summary>
        /// Pure: the next clip of the rotation - any of count but last (-1: none yet), by roll in [0, 1): never the same twice in
        /// a row.
        /// </summary>
        public static int NextClip(int last, int count, double roll)
        {
            if (count <= 1) return 0;
            bool skip = last >= 0 && last < count;
            int n = skip ? count - 1 : count;
            int pick = (int)Math.Floor(Math.Max(0.0, Math.Min(0.999999, roll)) * n);
            return skip && pick >= last ? pick + 1 : pick;
        }

        /// <summary>The porta potties that count now (the Latrine's pieces of the potty kind; server: facpieces=).</summary>
        public static List<FacPiece> Potties(Community c)
        {
            var o = new List<FacPiece>();
            FacKind k = ScFacilityKinds.Kind(PiecePotty);
            if (c == null || k == null) return o;
            foreach (FacPiece f in ScFacilityKinds.AllPieces(c)) if (f.Kind == k.Index) o.Add(f);
            return o;
        }

        /// <summary>
        /// Pure: her spot - the nearest porta potty to from that is not in tried, else the land claim (home, when there is one and
        /// it is not tried), else none (false). kind: PiecePotty or PieceHome.
        /// </summary>
        public static bool PickSpot(List<Vector3i> potties, bool hasHome, Vector3i home, List<Vector3i> tried, Vector3 from, out string kind, out Vector3i at)
        {
            kind = null;
            at = Vector3i.zero;
            float best = float.MaxValue;
            if (potties != null)
                foreach (Vector3i p in potties)
                {
                    if (tried != null && tried.Contains(p)) continue;
                    float d = (new Vector3(p.x + 0.5f, p.y, p.z + 0.5f) - from).sqrMagnitude;
                    if (d < best) { best = d; at = p; kind = PiecePotty; }
                }
            if (kind != null) return true;
            if (hasHome && (tried == null || !tried.Contains(home))) { kind = PieceHome; at = home; return true; }
            return false;
        }

        private static List<Vector3i> PottyCells(Community c)
        {
            var o = new List<Vector3i>();
            foreach (FacPiece f in Potties(c)) o.Add(f.Pos);
            return o;
        }

        /// <summary>
        /// The Latrines row's Assign on a member (facility.do; server): she cleans - the Water leaves the stockpile now - or,
        /// cleaning, she stops (nothing back). One cleaner at a time; a trainee is refused (stop her session first).
        /// </summary>
        public static bool JobPick(Member m, EntityPlayer player, out string message)
        {
            message = null;
            if (!ScCommunity.IsHost || !ScRegistry.Loaded) { message = Localization.Get("scHostOnly"); return false; }
            if (m == null) { message = Localization.Get("scInternal"); return false; }
            if (ScTraining.LatrineOf(m) != null) return ScTraining.Stop(m, player, out message);
            if (ScTraining.Busy(m)) { message = Localization.Get(ScTraining.BusyKey); return false; }
            Member other = Cleaner();
            if (other != null) { message = string.Format(Localization.Get("scLatOneCleaner"), other.Name); return false; }
            message = WhyNotClean();
            if (message != null) return false;
            Community c = ScRegistry.Community;
            ScTraining.Session prev = m.Train;
            EntityAlive npc = null;
            int spent = 0;
            try
            {
                npc = ScCommunity.FindNpc(m.Id);
                message = WhyNotCleaner(m, npc);
                if (message != null) return false;
                string kind;
                Vector3i at;
                if (!PickSpot(PottyCells(c), c.HasHome, c.Home, null, npc.position, out kind, out at)) { message = Localization.Get("scLatNoSpot"); return false; }
                Facts f = Now();
                int cost = CleanCost(f), dayLen = ScTraining.DayMinutes(), minutes = ScConfig.LatrineCleanMinutes;
                World w = ScCommunity.World;
                // review fix: the whole job is made first and the Water taken last - a throw before it really starts takes
                // nothing, and one after is rolled back (below). Her day and count (the training cap's) and a bag's give-back
                // still due stay as they were.
                var s = new ScTraining.Session
                {
                    Kind = ScTraining.KindLatrine,
                    Day = prev != null ? prev.Day : -1,
                    Count = prev != null ? prev.Count : 0,
                    Back = prev != null ? prev.Back ?? "" : "",
                    Piece = kind,
                    At = at,
                    Start = w != null ? w.worldTime : 0UL,
                    Length = ScTraining.SessionTicks(minutes, dayLen),
                    Water = cost,
                };
                ScTraining.ClearMemory(s);
                s.ClipTurn = 0;                             // her first clip is her arrival's (the start line's), not one "during"
                string started = minutes == 1 ? "scLatStartedOne" : "scLatStarted";
                string text = string.Format(Localization.Get(started), m.Name, minutes, cost);
                m.Train = s;
                c.Add(Resource.Water, -cost);
                spent = cost;
                ScWork.EndFor(m, "assigned to clean the latrines");    // a talk hold she had is let go
                ScRegistry.SaveAtomic();
                jobsStarted++;
                message = text;
                ScLog.Out("latrine: " + m.Name + " cleans the " + f.Total + " latrine(s) at the " + SpotText(kind) + " at " + at + " for " + minutes
                          + " real minute(s) (" + s.Length + " ticks at a " + dayLen + "-minute day); " + cost + " water spent, " + c.Get(Resource.Water) + " left"
                          + (player != null ? " - by " + player.EntityName : ""));
            }
            catch (Exception e)
            {
                ScLog.Once("latrine-job-start", e);
                // review fix: rolled back - no job, and the Water (if it was taken) back in the stockpile
                try
                {
                    m.Train = prev;
                    if (spent > 0) c.Add(Resource.Water, spent);
                }
                catch (Exception e2)
                {
                    ScLog.Once("latrine-job-rollback", e2);
                }
                message = Localization.Get("scInternal");
                return false;
            }
            // round FX10 (review): no start line here - she is wherever she was at the Assign; it comes at her arrival (VoiceTick)
            return true;
        }

        /// <summary>
        /// The Assign's refusals for this member: ScTraining.WhyNotMember's (not the daily cap: cleaning is no training), with
        /// the cleaner's own line when she is hurt or sick (scLatHurt, not the trainee's scTrainHurt). Round FX10 (review): told
        /// by the refusal's key (ScTraining.HurtKey), not by comparing localized lines.
        /// </summary>
        public static string WhyNotCleaner(Member m, EntityAlive npc)
        {
            string key;
            string why = ScTraining.WhyNotMember(m, npc, false, out key);
            if (key == ScTraining.HurtKey && m != null) why = string.Format(Localization.Get("scLatHurt"), m.Name);
            return why;
        }

        private static string SpotText(string kind) { return kind == PieceHome ? "land claim (pits only)" : "porta potty"; }

        /// <summary>
        /// The 1 Hz tick (ScTraining.Tick, the server, after the shared ends): no latrine left ends it; her porta potty gone, or
        /// no spot beside it she can reach, sends her to the next one (then the claim); the time accrues while she stands at her
        /// spot and nothing pauses her; done at Length, or out of time at GymDeadlineFactor x Length.
        /// </summary>
        internal static void TickJob(World w, Member m, ScTraining.Session s, EntityAlive npc)
        {
            ulong wt = w.worldTime;
            if (wt < s.Start) s.Start = wt;                          // the world's time set back: the deadline counts from now
            Community c = ScRegistry.Community;
            Facts f = Now();
            if (f.Total <= 0) { ScTraining.Finish(m, "gone: no latrines left", false, true); return; }
            List<Vector3i> potties = PottyCells(c);
            bool spotGone = s.Piece == PieceHome ? !c.HasHome || c.Home != s.At : !potties.Contains(s.At);
            if (spotGone || s.NoReach)
            {
                List<Vector3i> tried = s.TriedSpots ?? (s.TriedSpots = new List<Vector3i>());
                if (s.NoReach && !tried.Contains(s.At)) tried.Add(s.At);
                string kind;
                Vector3i at;
                Vector3 from = npc != null ? npc.position : new Vector3(s.At.x, s.At.y, s.At.z);
                if (!PickSpot(potties, c.HasHome, c.Home, tried, from, out kind, out at))
                {
                    ScTraining.Finish(m, "reach: no latrine she can get to", false, true);
                    return;
                }
                ScLog.Out("latrine: " + m.Name + (spotGone ? "'s " + SpotText(s.Piece) + " at " + s.At + " no longer counts" : " could not get to the " + SpotText(s.Piece) + " at " + s.At)
                          + " - the " + SpotText(kind) + " at " + at + " instead");
                respots++;
                s.Piece = kind;
                s.At = at;
                s.StandKnown = false;
                s.Arrived = false;
                s.BadStands = null;
                s.NoReach = false;
                s.StandFrom = -1f;
                s.ApproachFrom = -1f;
                ScRegistry.SaveAtomic();
                return;
            }
            // review fix: while her body is unloaded (every player far away, or gone from a server) the time runs on as if she
            // kept cleaning, so the job can finish meanwhile - only a base attack pauses it then. A dead body still in the world
            // is no unloaded one (OnGone ends the job). Nothing counts twice over a reload or a rejoin: Done is saved (each minute
            // and at shutdown) with the world's time, and Accrue's step starts again from the first tick after a load (LastTick
            // is not saved: at most the second or two around the reload goes uncounted).
            bool unloaded = npc == null && ScCommunity.FindNpc(m.Id) == null;
            bool working = unloaded ? !ScTraining.Paused(null) : npc != null && Time.time <= s.AtUntil && !ScTraining.Paused(npc);
            if (unloaded) unloadedTicks++;
            // round INT10: her latrine lines each second while her body is loaded (VoiceTick) - a line that waits is tried again,
            // and her during lines come whether or not a clip plays. Round FX10 (review): resumed - the job was worked before
            // (Done, saved), so the first tick she works at her spot with nothing done yet is her arrival: her start line, as
            // the gym's
            if (npc != null) VoiceTick(m, npc, working, s.Done > 0);
            int dayLen = ScTraining.DayMinutes();
            ulong before = s.Done;
            ScTraining.Accrue(s, wt, working, 0, ScTraining.StepCap(dayLen));
            if (s.Done >= s.Length) { ScTraining.Finish(m, "done", true, true); return; }
            if (wt > s.Start + (ulong)ScTraining.GymDeadlineFactor * s.Length)
            {
                ScTraining.Finish(m, "time: not finished in " + ScTraining.GymDeadlineFactor + " times its length", false, true);
                return;
            }
            ulong minute = Math.Max(1UL, ScTraining.SessionTicks(1, dayLen));
            // each minute cleaned: saved, and the clients' copy follows
            if (before / minute != s.Done / minute) ScRegistry.SaveAtomic();
        }

        /// <summary>
        /// ScTraining.Finish's part for a latrine job (before it clears the session): our clip off her, and done - the clock
        /// starts again today (every latrine clean); any other end gives nothing back. The community hears it (tell): done, or why
        /// it ended. why: "done" (finished), "stopped" or "stopped by <player>" (picked again, the console), else the
        /// end's word first (gone, reach, time, hurt, sick, down, away, left) - VoiceEnd gets it as it is (VO13: an end line
        /// only for done, maxed or stopped).
        /// </summary>
        internal static void FinishJob(Member m, ScTraining.Session s, EntityAlive npc, string why, bool tell)
        {
            // round INT10: the voice hook first, in its own try, so every end reaches ScActivityVoice.SessionEnded (or her next
            // latrine job the same day skips its start line) whatever throws below; npc may be null (unloaded or dead)
            try
            {
                VoiceEnd(m, npc, why);
            }
            catch (Exception e)
            {
                ScLog.Once("latrine-voice-end", e);
            }
            bool done = why == "done";
            if (npc != null && s.ClipName != null) ScOwnClips.Stop(npc, "the latrine job ended");
            string key = ScTraining.WhyKey(why);
            int n;
            jobEnds.TryGetValue(key, out n);
            jobEnds[key] = n + 1;
            Community c = ScRegistry.Community;
            if (done)
            {
                jobsDone++;
                c.LatrineCleanDay = ScCommunity.Today;
                c.LatrineIdleDay = NoClock;
                KeepClock(c);
                ScMorale.Recompute();
            }
            else if (why.StartsWith("stopped", StringComparison.Ordinal)) jobsStopped++;
            else jobsEnded++;
            ScLog.Out("latrine: " + m.Name + "'s cleaning ended (" + why + ") after " + s.Done + " of " + s.Length + " ticks; " + s.Water + " water spent"
                      + (done ? " - the latrines are clean until day " + (c.LatrineCleanDay + ScConfig.LatrineDirtyDays) + ", morale now " + c.Morale : " - nothing given back, still dirty"));
            if (!tell) return;
            try
            {
                int days = Math.Max(1, ScConfig.LatrineDirtyDays);
                if (done) ScPlayers.TellCommunityKey(days == 1 ? "scLatJobDoneOne" : "scLatJobDone", "", m.Name, days);
                else ScPlayers.TellCommunityKey("scLatJobEnded", "", m.Name, ScCommunity.LocArg(WhyLoc(key)));
            }
            catch (Exception e)
            {
                ScLog.Once("latrine-job-tell", e);
            }
        }

        /// <summary>Pure: the tell's reason key - the latrine's own for no latrine left and none in reach, else the
        /// training's.</summary>
        public static string WhyLoc(string key)
        {
            return key == "gone" || key == "reach" ? "scLatWhy_" + key : "scTrainWhy_" + key;
        }

        /// <summary>
        /// The task, at her spot: the rotation - once no clip plays on her and the next is due, CleanClips' next (NextClip: never
        /// the same twice in a row) plays its own length. Our clip that ended before its time (a fight, a shove, an order) is told
        /// to the clients near her and the next waits ClipRetrySeconds. No clip (no bundle, not an SDCS body, refused): she stands
        /// at it.
        /// </summary>
        public static void CleanStep(EntityAlive self, Member m, ScTraining.Session s)
        {
            if (self == null || s == null) return;
            float now = Time.time;
            bool probing = ScOwnClips.Probing(self);
            if (s.ClipName != null)
            {
                if (probing && now < s.ClipUntil + 1f) return;          // ours plays (1 s of slack for its last frames)
                if (probing)
                {
                    // review nit: a clip still on past its time - stopped here (ours only: ScOwnClips.Stop leaves one of
                    // 0-XNPCCore's own, and round FX10 sends the clients no stop for it), so the name is dropped only once
                    // nothing of ours plays
                    ScOwnClips.Stop(self, "over its time");
                    probing = ScOwnClips.Probing(self);
                }
                else if (now < s.ClipUntil - 0.25f)
                {
                    clipsCut++;
                    ScOwnClips.Stop(self, "cut short");                 // the clients' copies end with it
                    s.NextClip = now + ClipRetrySeconds;
                }
                s.ClipName = null;
                s.ClipUntil = -1f;
            }
            // another clip on her (0-XNPCCore's own): it finishes first
            if (probing || now < s.NextClip) return;
            int next = NextClip(s.ClipTurn - 1, CleanClips.Length, roll.NextDouble());
            string name = CleanClips[next];
            float secs;
            string why;
            if (ScOwnClips.Play(self, name, out secs, out why))
            {
                // round FX10 (review): resumed only for a job worked before the reload (Done) - one not yet reached says its
                // start line at her arrival, as a new one does
                bool first = s.ClipTurn == 0, resumed = s.Resumed && s.Done > 0;
                clipsPlayed++;
                s.ClipTurn = next + 1;
                s.ClipName = name;
                s.ClipUntil = now + secs;
                s.NextClip = now;
                s.Resumed = false;
                // the hook after the state (review fix): not the start's own clip, except the first after a reload mid-job
                if (!first || resumed)
                {
                    try
                    {
                        VoiceDuring(m, self, name, resumed);
                    }
                    catch (Exception e)
                    {
                        ScLog.Once("latrine-voice-during", e);
                    }
                }
            }
            else
            {
                clipsFailed++;
                s.NextClip = now + ClipRetrySeconds;
                ScLog.Verbose("latrine: no " + name + " clip for " + self.EntityName + ": " + why);
            }
        }

        /// <summary>The task, paused (a danger: ScTraining.Paused), or (review fix) moving her (a shove off her spot, no spot to
        /// stand on): our clip on her ends, on the clients too; the rotation goes on after it.</summary>
        public static void CleanPause(EntityAlive self, ScTraining.Session s)
        {
            if (self == null || s == null || s.ClipName == null) return;
            clipsCut++;
            ScOwnClips.Stop(self, "paused");
            s.ClipName = null;
            s.ClipUntil = -1f;
            s.NextClip = Time.time + ClipRetrySeconds;
        }

        // ------------------------------------------------------------ round LT1: the voice hooks (round INT10: VO13's lines) ----

        // Each is called once where it happens (server), inside its caller's own try (a throw here never stops the job). Round
        // INT10 fills them with round VO13's activity lines (ScActivityVoice, activity "latrine": start, during, end): VoiceStart
        // and VoiceDuring -> ScActivityVoice.Tick(npc, m.Id, Latrine, working: true, resumed); VoiceEnd ->
        // ScActivityVoice.SessionEnded(m.Id, Latrine, why). A tick only at the clips (one every 4 to 13 s, none at all without
        // the bundle or while a danger pauses her) would leave a start line that could not be said at once untried until it is
        // dropped (it waits 20 s) and no during line without clips, so TickJob also ticks them each second (VoiceTick: working
        // while she is at her spot and nothing pauses her). The pacing is ScActivityVoice's own, by game time: a few lines a job.
        // Round FX10 (review): VoiceStart comes from VoiceTick at her arrival (the gym's rule), no longer from JobPick - the
        // Assign happens wherever she is. A job that ends before she arrives says neither a start nor an end line
        // (SessionEnded: an end line only for a session that started).

        /// <summary>Round LT1: she accepted the job. Round INT10: her start line. Round FX10 (review): at her arrival - the first
        /// tick she works at her spot on a job with nothing done yet (VoiceTick, from TickJob; resumed false), as the gym's start
        /// line; never at the Assign (JobPick), which happens wherever she is.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void VoiceStart(Member m, EntityAlive npc, bool resumed)
        {
            if (m == null) return;
            ScActivityVoice.Tick(npc, m.Id, ScActivityVoice.Latrine, true, resumed);
        }

        /// <summary>Round LT1: she starts another clip while cleaning (CleanStep; not the job's first clip). resumed: the first
        /// clip after a reload mid-job (the job came from the save: Session.Resumed), so a start line is not played
        /// again. Round INT10: a during line when one is due.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void VoiceDuring(Member m, EntityAlive npc, string clip, bool resumed)
        {
            if (m == null) return;
            ScActivityVoice.Tick(npc, m.Id, ScActivityVoice.Latrine, true, resumed);
        }

        /// <summary>Round LT1: her job ended (FinishJob; npc may be null - unloaded or dead). why as FinishJob's: "done", one
        /// starting "stopped", or another end's. Round INT10: her end line when one is due (ScActivityVoice.EndSays: done or
        /// stopped); any end clears her start mark, so her next job says its own start line.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void VoiceEnd(Member m, EntityAlive npc, string why)
        {
            if (m == null) return;
            ScActivityVoice.SessionEnded(m.Id, ScActivityVoice.Latrine, why);
        }

        /// <summary>
        /// Round INT10: TickJob's tick of her latrine lines (her body loaded): a line that waits (the start line she could not say
        /// at once) is tried again, a during line rolls when due while she works (at her spot, not paused). Round FX10 (review):
        /// resumed - the job was worked before (TickJob: Done above 0, saved); working on a job not worked yet is her arrival,
        /// so VoiceStart says her start line then. A state made again after a reload or a long unload of a job worked before does
        /// not say it (resumed), nor one the same day (ScActivityVoice's startedOf).
        /// </summary>
        internal static void VoiceTick(Member m, EntityAlive npc, bool working, bool resumed)
        {
            try
            {
                if (working && !resumed) VoiceStart(m, npc, false);
                else ScActivityVoice.Tick(npc, m.Id, ScActivityVoice.Latrine, working, resumed);
            }
            catch (Exception e)
            {
                ScLog.Once("latrine-voice-tick", e);
            }
        }

        /// <summary>sc facility latrine's job line: who cleans, where, the time, the clips.</summary>
        public static string JobLine(Member m, ScTraining.Session s, EntityAlive npc)
        {
            int dayLen = ScTraining.DayMinutes();
            return "cleaning the latrines at the " + SpotText(s.Piece) + " at " + s.At + ", " + s.Done + "/" + s.Length + " ticks (" + ScTraining.MinutesLeft(s, dayLen) + " min left), "
                   + s.Water + " water spent, " + (Time.time <= s.AtUntil ? "at the spot" : "not at the spot") + (s.ClipName != null ? ", clip " + s.ClipName : "")
                   + (npc != null && ScTraining.Paused(npc) ? ", PAUSED (danger)" : "") + "; train=" + s.Encode();
        }

        /// <summary>The job's counts this session (the console).</summary>
        public static string JobCounts()
        {
            var ends = new StringBuilder();
            foreach (KeyValuePair<string, int> kv in jobEnds) ends.Append(ends.Length > 0 ? ", " : "").Append(kv.Key).Append(' ').Append(kv.Value);
            Member who = Cleaner();
            return "cleaning (round LT1): " + (who != null ? who.Name + " now" : "nobody now") + "; this session " + jobsStarted + " started, " + jobsDone + " done, " + jobsStopped
                   + " stopped, " + jobsEnded + " ended early, " + respots + " new spot(s), " + unloadedTicks + " tick(s) with her body unloaded; clips " + clipsPlayed + " played / " + clipsFailed + " not, " + clipsCut + " cut short; "
                   + ScOwnClips.Report() + (ends.Length > 0 ? "; ends: " + ends : "");
        }

        // ------------------------------------------------------------------ console ----

        /// <summary>sc facility's Latrine line.</summary>
        public static string ConsoleLine()
        {
            Facts f = Now();
            int today = ScCommunity.Today;
            string clock = f.CleanDay == NoClock ? "no clock yet" : "clock day " + f.CleanDay;
            return f.Potties + " porta potty(ies) + " + f.Pits + " pit(s) (at most " + ScConfig.LatrinePitsMax + ") = " + f.Total + "; need " + f.Need + " for " + f.Members
                   + " member(s) (1 per " + ScConfig.LatrineMembersPer + " from " + ScConfig.LatrineFromMembers + "); "
                   + (f.Total == 0 ? "none (" + clock + IdleText(today) + ")"
                      : f.Dirty ? "DIRTY (cleaned day " + f.CleanDay + ", today " + today + ")"
                      : "clean (" + clock + ", " + (f.DaysLeft < 0 ? "never dirty" : f.DaysLeft + " day(s) left") + ")")
                   + "; usable " + f.Usable + "; morale " + MoraleFor(f.Need, f.Usable) + "; " + JobCounts();
        }

        /// <summary>The console's note while there is no latrine: the clock frozen, and what one put back would be.</summary>
        private static string IdleText(int today)
        {
            Community c = ScRegistry.Community;
            if (c.LatrineCleanDay == NoClock || ScMirror.Active) return "";
            int idle = c.LatrineIdleDay != NoClock ? c.LatrineIdleDay : today;
            int left = DaysLeft(c.LatrineCleanDay, idle);
            return ", frozen since day " + DayText(idle) + ": one put back is " + (left == 0 ? "dirty" : left < 0 ? "never dirty" : "clean for " + left + " more day(s)");
        }

        /// <summary>Console: the clock set so the latrines are dirty now (dirty; below day 0 early on) or clean from today (clean); pits set to n.</summary>
        public static string ConsoleSet(string what, int n)
        {
            Community c = ScRegistry.Community;
            switch (what)
            {
                case "dirty": c.LatrineCleanDay = ScCommunity.Today - Math.Max(1, ScConfig.LatrineDirtyDays); if (c.LatrineIdleDay != NoClock) c.LatrineIdleDay = ScCommunity.Today; break;   // review fix 11: day 1 gives -2, a real day
                case "clean": c.LatrineCleanDay = ScCommunity.Today; if (c.LatrineIdleDay != NoClock) c.LatrineIdleDay = ScCommunity.Today; break;
                case "pits": c.LatrinePits = Math.Max(0, n); KeepClock(c); break;
                default: return "usage: sc facility latrine dirty|clean|pits <n>";
            }
            ScRegistry.SaveAtomic();
            ScMorale.Recompute();
            return "latrine: " + ConsoleLine();
        }
    }
}
