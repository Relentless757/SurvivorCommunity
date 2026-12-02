using System;
using System.Text;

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
    ///    them all away and putting one back never cleans them; only a new home starts it again (ScFacilityKinds.ForgetHome).
    ///  - Morale part "Latrines": with a need, enough usable ones +LatrineMorale, short -LatrineShortMorale per one missing; no need, 0.
    ///  - Clean the latrines: LatrineCleanWater Water per latrine, resets the clock - only once they are dirty (review fix 11: nothing
    ///    to clean is refused, never charged). Dig a pit latrine: LatrinePitMaterials Materials, +1 latrine with no block, at most
    ///    LatrinePitsMax; a pit gets dirty with the rest.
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
                return Work(s.Allowed, c.LatrinePits, ScRegistry.Members.Count, c.LatrineCleanDay, ScCommunity.Today);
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
            Facts f = Work(s != null ? s.Allowed : 0, c.LatrinePits, ScRegistry.Members.Count, c.LatrineCleanDay, ScCommunity.Today);
            return new[] { f.Need, f.Usable, f.Dirty ? 1 : 0, f.DaysLeft, f.Total, f.Pits };
        }

        /// <summary>The morale part now (server; ScMorale.Compute - a client reads the server's).</summary>
        public static int Morale()
        {
            Facts f = Now();
            return MoraleFor(f.Need, f.Usable);
        }

        /// <summary>
        /// Server: the clean clock follows the latrines - it starts the day the first one is counted and is pulled back to today if
        /// the world's day was set back. Review fix 8: the base having none no longer resets it - the last clean day stays, so a
        /// latrine put back after every one was taken away is still dirty if they were. True when it changed.
        /// </summary>
        internal static bool KeepClock(Community c)
        {
            if (c == null || !ScRegistry.Loaded) return false;
            FacState s;
            int potties = ScFacilityKinds.Derive(c).TryGetValue(Id, out s) && s != null ? s.Allowed : 0;
            int total = potties + PitsCounted(c.LatrinePits), today = ScCommunity.Today, was = c.LatrineCleanDay;
            if (c.LatrineCleanDay == NoClock) { if (total > 0) c.LatrineCleanDay = today; }
            else if (c.LatrineCleanDay > today) c.LatrineCleanDay = today;
            if (was == c.LatrineCleanDay) return false;
            ScLog.Verbose("latrine: clean clock " + was + " -> " + c.LatrineCleanDay + " (" + total + " latrine(s), day " + today + ")");
            return true;
        }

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

        /// <summary>Why the latrines cannot be cleaned now, as a finished line; null = they can. A read (a client asks its copy).</summary>
        public static string WhyNotClean()
        {
            if (!ScRegistry.Ready || !ScRegistry.Community.HasHome) return Localization.Get("scNeedHome");
            Facts f = Now();
            if (f.Total <= 0) return Localization.Get("scLatNoneToClean");
            // review fix 11: only dirty latrines are cleaned - with LatrineDirtyDays 0 they never are, and clean ones cost nothing
            if (ScConfig.LatrineDirtyDays <= 0) return Localization.Get("scLatNeverDirty");
            if (!f.Dirty)
                return f.DaysLeft == 1 ? Localization.Get("scLatNotDirtyOne") : string.Format(Localization.Get("scLatNotDirty"), Math.Max(0, f.DaysLeft));
            Community c = ScRegistry.Community;
            int cost = CleanCost(f), water = c.Get(Resource.Water);
            if (water < cost) return string.Format(Localization.Get("scLatCleanNoWater"), cost, water, f.Total);
            return null;
        }

        /// <summary>The Water cleaning takes: LatrineCleanWater for each latrine (porta potties and pits).</summary>
        public static int CleanCost(Facts f) { return Math.Max(0, ScConfig.LatrineCleanWater) * Math.Max(0, f.Total); }

        /// <summary>Cleans every latrine: the Water leaves the stockpile and the clock starts again today. Server only (facility.do).</summary>
        public static bool Clean(EntityPlayer player, out string message)
        {
            if (!ScCommunity.IsHost || !ScRegistry.Loaded) { message = Localization.Get("scHostOnly"); return false; }
            message = WhyNotClean();
            if (message != null) return false;
            try
            {
                Community c = ScRegistry.Community;
                Facts f = Now();
                int cost = CleanCost(f);
                bool wasDirty = f.Dirty;
                c.Add(Resource.Water, -cost);
                c.LatrineCleanDay = ScCommunity.Today;
                ScRegistry.SaveAtomic();
                ScMorale.Recompute();
                message = string.Format(Localization.Get("scLatCleaned"), f.Total, cost, Math.Max(1, ScConfig.LatrineDirtyDays));
                ScLog.Out("latrine: " + f.Total + " latrine(s) cleaned for " + cost + " water" + (wasDirty ? " (they were dirty)" : "") + (player != null ? " by " + player.EntityName : "")
                          + "; clean until day " + (c.LatrineCleanDay + ScConfig.LatrineDirtyDays) + "; morale now " + c.Morale);
                return true;
            }
            catch (Exception e)
            {
                ScLog.Once("latrine-clean", e);
                message = Localization.Get("scInternal");
                return false;
            }
        }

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

        // ------------------------------------------------------------------ console ----

        /// <summary>sc facility's Latrine line.</summary>
        public static string ConsoleLine()
        {
            Facts f = Now();
            int today = ScCommunity.Today;
            string clock = f.CleanDay == NoClock ? "no clock yet" : "clock day " + f.CleanDay;
            return f.Potties + " porta potty(ies) + " + f.Pits + " pit(s) (at most " + ScConfig.LatrinePitsMax + ") = " + f.Total + "; need " + f.Need + " for " + f.Members
                   + " member(s) (1 per " + ScConfig.LatrineMembersPer + " from " + ScConfig.LatrineFromMembers + "); "
                   + (f.Total == 0 ? "none (" + clock + (f.CleanDay != NoClock && IsDirty(f.CleanDay, today) ? ", dirty: one put back is dirty too" : "") + ")"
                      : f.Dirty ? "DIRTY (cleaned day " + f.CleanDay + ", today " + today + ")"
                      : "clean (" + clock + ", " + (f.DaysLeft < 0 ? "never dirty" : f.DaysLeft + " day(s) left") + ")")
                   + "; usable " + f.Usable + "; morale " + MoraleFor(f.Need, f.Usable);
        }

        /// <summary>Console: the clock set so the latrines are dirty now (dirty; below day 0 early on) or clean from today (clean); pits set to n.</summary>
        public static string ConsoleSet(string what, int n)
        {
            Community c = ScRegistry.Community;
            switch (what)
            {
                case "dirty": c.LatrineCleanDay = ScCommunity.Today - Math.Max(1, ScConfig.LatrineDirtyDays); break;   // review fix 11: day 1 gives -2, a real day
                case "clean": c.LatrineCleanDay = ScCommunity.Today; break;
                case "pits": c.LatrinePits = Math.Max(0, n); KeepClock(c); break;
                default: return "usage: sc facility latrine dirty|clean|pits <n>";
            }
            ScRegistry.SaveAtomic();
            ScMorale.Recompute();
            return "latrine: " + ConsoleLine();
        }
    }
}
