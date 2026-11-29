using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SurvivorCommunity
{
    // round IN1, 2026-11-29: Influence, the core - a currency of the community's opinion of each player. This round holds the
    // balances, saves them, moves them through the MP7 lifecycle and gives the admin a console; nothing earns or spends yet (IN2
    // earns, IN3 spends, IN4 shows it to players and sends it to clients).
    //
    // The user's decisions (2026-11-28 and 2026-11-29, the Influence plan's section 7) are the spec:
    // - Per player per community (option B): CommunityState.Influence maps a platform id to an Entry (the balance and whether the
    //   starting grant was given). A player with no community holds theirs on their personal record (the same table on that
    //   record, their own entry).
    // - Found: the personal record becomes the community, so the entry carries over, plus the starting grant. Join (Merge): the
    //   record's balance adds into their entry with the community joined (the record retires: its balance is 0 after).
    // - Leave (Move to none): the entry stays with the community; it is there again if they rejoin, with no new grant. Their new
    //   personal record starts empty. No copy goes with them.
    // - Disband (every path): the community's balances are lost; each player online who had some is told how much.
    // - Starting grant: InfluenceStart (50) once per player per community, joiners included (Entry.Granted). At every load the
    //   known players of each founded community (owner, listed players) get theirs when they have none yet - so a save from before
    //   IN1 grants every current player once; the others get theirs at their next spawn (or their first change).
    // - Floor 0: TrySpend refuses a spend the balance cannot cover and reports the shortfall; Penalize takes up to what is there.
    //   The owner pays like everyone else (no exemption anywhere).
    // - InfluenceShared (a host setting, off by default): one pool per community (CommunityState.InfluencePool) everyone earns into
    //   and spends from. Switched on: the pool starts as the sum of every entry of the community, each entry going to 0. While it is
    //   on, anything that would land on an entry lands in the pool (a grant, a joiner's personal balance). Switched off: the pool
    //   splits evenly over the community's entries, the remainder one each from the owner down (then by platform id). Nothing is
    //   ever created or lost by a switch. Personal records never pool.
    // - Visibility: nothing goes to a client in IN1 ([community] infl= and inflpool= are never written forClients); admins see every
    //   balance with "sc influence". No transfers.
    // Server, main thread.

    /// <summary>Round IN1: the Influence balances - the store's rules, the API later rounds call, the lifecycle hooks and the save (see the file's top).</summary>
    public static class ScInfluence
    {
        /// <summary>Round IN1: one player's Influence with one community (or their personal record).</summary>
        public sealed class Entry
        {
            /// <summary>The balance, never below 0. 0 while the community's shared pool is on (InfluenceShared): the pool holds it.</summary>
            public int Balance;
            /// <summary>The starting grant (InfluenceStart) was given with this community - never again, also after a leave and rejoin.</summary>
            public bool Granted;
        }

        /// <summary>Round IN1: one change in a player's session history (never saved; IN4's UI reads the last few).</summary>
        public sealed class Change
        {
            /// <summary>The community (or personal record) whose balance changed.</summary>
            public int Cid;
            public int Delta;
            /// <summary>The balance after the change (the pool's, when Pool).</summary>
            public int After;
            public string Reason = "";
            /// <summary>The world day it happened on.</summary>
            public int Day;
            /// <summary>The change was to the community's shared pool (InfluenceShared).</summary>
            public bool Pool;
        }

        // ---- reasons the core itself uses (later rounds pass their own words) ----
        public const string ReasonGrant = "starting grant";
        public const string ReasonMerge = "brought from their own relations";
        public const string ReasonAdmin = "admin";
        public const string ReasonPoolOn = "into the shared pool";
        public const string ReasonPoolOff = "share of the shared pool";

        /// <summary>A balance never goes past this (a guard against an overflow; far above any real earning).</summary>
        public const int MaxBalance = 1000000000;

        /// <summary>The master switch (Influence): off, nothing is granted, earned or charged (every spend passes); the balances are kept.</summary>
        public static bool On { get { return ScConfig.Influence; } }

        /// <summary>The server, its registry loaded, on the main thread: where the balances live and may change.</summary>
        private static bool ServerReady
        {
            get { return ScCommunity.IsHost && ScRegistry.Loaded && ThreadManager.IsMainThread(); }
        }

        // ------------------------------------------------------------------ the API ----

        /// <summary>
        /// The balance the player spends from now: their entry with their community (or personal record), or the community's pool while
        /// InfluenceShared has it on. Their starting grant is settled first when it is due (once), so the number is the one a spend
        /// would see. 0 off the server, for an empty id in PerPlayer/PerParty, and for a player in no community.
        /// </summary>
        public static int Get(string pid)
        {
            if (!ServerReady || pid == null) return 0;
            CommunityState cs = Locate(pid, false);
            if (cs == null) return 0;
            if (On && Prepare(cs, pid)) ScRegistry.SaveAtomic();
            return BalanceOf(cs, pid);
        }

        /// <summary>Get for a player online.</summary>
        public static int Get(EntityPlayer p)
        {
            return p != null ? Get(ScPlayers.IdOf(p)) : 0;
        }

        /// <summary>
        /// The player earns amount (positive) for reason: into their entry with their community (or personal record), or the pool. Logs,
        /// keeps the session history, saves. False when Influence is off, amount is not positive, off the server, or the player is in no
        /// community (a player online always has a record in PerPlayer/PerParty: one is made here when they have none).
        /// </summary>
        public static bool Earn(string pid, int amount, string reason)
        {
            if (!ServerReady || !On || amount <= 0 || pid == null) return false;
            CommunityState cs = Locate(pid, true);
            if (cs == null) return false;
            Prepare(cs, pid);
            Credit(cs, pid, amount, reason);
            ScRegistry.SaveAtomic();
            return true;
        }

        /// <summary>Earn for a player online.</summary>
        public static bool Earn(EntityPlayer p, int amount, string reason)
        {
            return p != null && Earn(ScPlayers.IdOf(p), amount, reason);
        }

        /// <summary>
        /// A spend (refuse if short): takes amount from the balance the player spends from, or takes nothing and answers false with
        /// shortfall = what is missing. Never clamps. With Influence off nothing is charged and it answers true (every spend passes). An
        /// amount of 0 or less passes with nothing taken. Off the server, or for a player in no community, it refuses (shortfall = amount).
        /// Logs (a refusal too), keeps the session history, saves.
        /// </summary>
        public static bool TrySpend(string pid, int amount, string reason, out int shortfall)
        {
            shortfall = 0;
            if (amount <= 0) return true;
            if (!ServerReady || pid == null) { shortfall = amount; return false; }
            if (!On) return true;
            CommunityState cs = Locate(pid, true);
            if (cs == null) { shortfall = amount; return false; }
            bool changed = Prepare(cs, pid);
            int have = BalanceOf(cs, pid);
            if (have < amount)
            {
                shortfall = amount - have;
                ScLog.Out("influence: " + Who(pid) + " cannot pay " + amount + " (" + Clean(reason) + ") in " + cs.Label + " - holds " + have + ", " + shortfall + " short"
                          + (cs.InfluencePoolOn ? " (the shared pool)" : ""));
                if (changed) ScRegistry.SaveAtomic();
                return false;
            }
            Debit(cs, pid, amount, reason);
            ScRegistry.SaveAtomic();
            return true;
        }

        /// <summary>TrySpend for a player online.</summary>
        public static bool TrySpend(EntityPlayer p, int amount, string reason, out int shortfall)
        {
            if (p == null) { shortfall = Math.Max(0, amount); return amount <= 0; }
            return TrySpend(ScPlayers.IdOf(p), amount, reason, out shortfall);
        }

        /// <summary>
        /// A penalty (take what is there): takes up to amount from the balance the player spends from, never below 0. Returns what was
        /// taken (0 when Influence is off, off the server, for a player in no community, or with nothing there). Logs, keeps the session
        /// history, saves.
        /// </summary>
        public static int Penalize(string pid, int amount, string reason)
        {
            if (!ServerReady || !On || amount <= 0 || pid == null) return 0;
            CommunityState cs = Locate(pid, true);
            if (cs == null) return 0;
            bool changed = Prepare(cs, pid);
            int take = Math.Min(amount, BalanceOf(cs, pid));
            if (take > 0) Debit(cs, pid, take, reason + (take < amount ? " (" + amount + " due, " + take + " there)" : ""));
            else ScLog.Out("influence: " + Who(pid) + " owes " + amount + " (" + Clean(reason) + ") in " + cs.Label + " - nothing there to take");
            if (take > 0 || changed) ScRegistry.SaveAtomic();
            return take;
        }

        /// <summary>Penalize for a player online.</summary>
        public static int Penalize(EntityPlayer p, int amount, string reason)
        {
            return p != null ? Penalize(ScPlayers.IdOf(p), amount, reason) : 0;
        }

        /// <summary>
        /// The floor-0 rule in one call: a positive delta earns (Earn), a negative one spends (TrySpend: refused with shortfall when the
        /// balance cannot cover it, never clamped). 0 passes. For a penalty that takes what is there, call Penalize.
        /// </summary>
        public static bool Add(string pid, int delta, string reason, out int shortfall)
        {
            shortfall = 0;
            if (delta > 0) return Earn(pid, delta, reason);
            if (delta < 0) return TrySpend(pid, -delta, reason, out shortfall);
            return true;
        }

        /// <summary>
        /// The starting grant (InfluenceStart) for the player in their current community, when it is a founded community and they never
        /// had it there. True when given now. Saves.
        /// </summary>
        public static bool Grant(string pid)
        {
            if (!ServerReady || !On || pid == null) return false;
            CommunityState cs = Locate(pid, true);
            if (cs == null) return false;
            SyncPool(cs);
            bool given = EnsureGranted(cs, pid);
            ScRegistry.SaveAtomic();
            return given;
        }

        /// <summary>The player's session history, oldest first (at most InfluenceHistory changes; empty when none). Never null.</summary>
        public static IReadOnlyList<Change> History(string pid)
        {
            List<Change> l;
            return pid != null && history.TryGetValue(pid, out l) ? (IReadOnlyList<Change>)l : new Change[0];
        }

        // ------------------------------------------------------------------ the store's rules ----

        /// <summary>
        /// The community (or personal record) whose balance the player spends from: CommunityOfId (Shared: unlisted is community 0;
        /// PerPlayer/PerParty: their community, the one they own, or their personal record). make: in PerPlayer/PerParty a player with no
        /// record gets one now (EnsurePersonal), as ScPlayers.CommunityOf does for a player online. Null: none.
        /// </summary>
        internal static CommunityState Locate(string pid, bool make)
        {
            if (pid == null) return null;
            int cid = ScPlayers.CommunityOfId(pid);
            if (cid == ScPlayers.NoCommunity && make && ScMembership.Separate && pid.Length > 0)
                cid = ScMembership.EnsurePersonal(ScPlayers.ById(pid), pid, null);
            return cid == ScPlayers.NoCommunity ? null : ScCommunities.ById(cid);
        }

        /// <summary>The player's entry with community cs; made (empty) when make. Null otherwise.</summary>
        internal static Entry EntryOf(CommunityState cs, string pid, bool make)
        {
            if (cs == null || pid == null) return null;
            Entry e;
            if (cs.Influence.TryGetValue(pid, out e)) return e;
            if (!make) return null;
            e = new Entry();
            cs.Influence[pid] = e;
            return e;
        }

        /// <summary>What the player spends from in cs: the pool while it is on, else their entry (0 with none).</summary>
        internal static int BalanceOf(CommunityState cs, string pid)
        {
            if (cs == null) return 0;
            if (cs.InfluencePoolOn) return cs.InfluencePool;
            Entry e = EntryOf(cs, pid, false);
            return e != null ? e.Balance : 0;
        }

        /// <summary>
        /// Before any change for the player in cs: the shared pool follows InfluenceShared (SyncPool), an entry balance left outside an
        /// open pool joins it, and the starting grant is given when due (EnsureGranted). True when anything changed (the caller saves).
        /// Nothing while Influence is off (the balances stay as they are).
        /// </summary>
        private static bool Prepare(CommunityState cs, string pid)
        {
            if (!On || cs == null) return false;
            bool changed = SyncPool(cs);
            if (cs.InfluencePoolOn)
            {
                Entry e = EntryOf(cs, pid, false);
                if (e != null && e.Balance > 0)
                {
                    int moved = e.Balance;
                    e.Balance = 0;
                    cs.InfluencePool = Cap((long)cs.InfluencePool + moved);
                    Note(pid, cs, -moved, 0, ReasonPoolOn, false);
                    ScLog.Out("influence: " + Who(pid) + "'s " + moved + " joined " + cs.Label + "'s shared pool - the pool holds " + cs.InfluencePool);
                    changed = true;
                }
            }
            if (EnsureGranted(cs, pid)) changed = true;
            return changed;
        }

        /// <summary>
        /// The starting grant: InfluenceStart to the player in cs (the pool while it is on), once - when Influence is on, cs is a founded
        /// community (never a personal record, nor an unstarted one) and the player's entry there was never granted. The flag is set even
        /// when InfluenceStart is 0 (the moment passed). Logged. True when given now. The caller saves.
        /// </summary>
        internal static bool EnsureGranted(CommunityState cs, string pid)
        {
            if (!On || cs == null || pid == null || cs.Id < 0 || !ScMembership.IsFounded(cs)) return false;
            Entry e = EntryOf(cs, pid, true);
            if (e.Granted) return false;
            e.Granted = true;
            int amount = Math.Max(0, ScConfig.InfluenceStart);
            if (amount > 0) Credit(cs, pid, amount, ReasonGrant);
            else ScLog.Out("influence: " + Who(pid) + "'s starting grant in " + cs.Label + " is 0 (InfluenceStart 0) - marked given");
            return true;
        }

        /// <summary>Adds amount to what the player spends from in cs (the pool while it is on, else their entry), logged and noted.</summary>
        private static void Credit(CommunityState cs, string pid, int amount, string reason)
        {
            int after;
            if (cs.InfluencePoolOn)
            {
                cs.InfluencePool = after = Cap((long)cs.InfluencePool + amount);
                EntryOf(cs, pid, true);                 // the player is one of the pool's (its split when it is switched off)
            }
            else
            {
                Entry e = EntryOf(cs, pid, true);
                e.Balance = after = Cap((long)e.Balance + amount);
            }
            Note(pid, cs, amount, after, reason, cs.InfluencePoolOn);
            ScLog.Out("influence: " + Who(pid) + " +" + amount + " (" + Clean(reason) + ") in " + cs.Label + (cs.InfluencePoolOn ? " - the shared pool holds " : " - now ") + after);
        }

        /// <summary>Takes amount (the caller checked it is there) from what the player spends from in cs, logged and noted.</summary>
        private static void Debit(CommunityState cs, string pid, int amount, string reason)
        {
            int after;
            if (cs.InfluencePoolOn) cs.InfluencePool = after = Math.Max(0, cs.InfluencePool - amount);
            else
            {
                Entry e = EntryOf(cs, pid, true);
                e.Balance = after = Math.Max(0, e.Balance - amount);
            }
            Note(pid, cs, -amount, after, reason, cs.InfluencePoolOn);
            ScLog.Out("influence: " + Who(pid) + " -" + amount + " (" + Clean(reason) + ") in " + cs.Label + (cs.InfluencePoolOn ? " - the shared pool holds " : " - now ") + after);
        }

        private static int Cap(long v) { return v < 0 ? 0 : v > MaxBalance ? MaxBalance : (int)v; }

        // ------------------------------------------------------------------ the shared pool (InfluenceShared) ----

        /// <summary>
        /// The community's pool follows InfluenceShared (founded communities only: personal records never pool): switched on, the pool
        /// starts as the sum of every entry of the community (each to 0); switched off, it splits evenly over the community's entries
        /// (SplitPool). True when it switched. Nothing while Influence is off.
        /// </summary>
        internal static bool SyncPool(CommunityState cs)
        {
            if (!On || cs == null || cs.Id < 0) return false;
            // a founded community only: a personal record never pools, and an unstarted one (Shared mode's community 0 before its home)
            // keeps per-player entries until it starts (OnFounded pools them then)
            bool want = ScConfig.InfluenceShared && ScMembership.IsFounded(cs);
            if (want == cs.InfluencePoolOn) return false;
            if (want)
            {
                long sum = 0;
                var ids = new List<string>(cs.Influence.Keys);
                ids.Sort(StringComparer.Ordinal);
                foreach (string pid in ids)
                {
                    Entry e = cs.Influence[pid];
                    if (e.Balance <= 0) continue;
                    sum += e.Balance;
                    Note(pid, cs, -e.Balance, 0, ReasonPoolOn, false);
                    e.Balance = 0;
                }
                cs.InfluencePoolOn = true;
                cs.InfluencePool = Cap(cs.InfluencePool + sum);    // a pool parsed off with a value keeps it (never with this build)
                ScLog.Out("influence: " + cs.Label + " has one shared balance now (InfluenceShared) - the pool starts at " + cs.InfluencePool + ", the sum of its "
                          + ids.Count + " player entr" + (ids.Count == 1 ? "y" : "ies"));
            }
            else SplitPool(cs);
            return true;
        }

        /// <summary>
        /// The pool switched off: it splits evenly over the community's entries, the remainder one each from the owner down, then by
        /// platform id - so the total stays exactly what it was. A pool with no entry goes to the owner's entry (made), else it is lost
        /// (logged; never with a real community: every grant made an entry).
        /// </summary>
        private static void SplitPool(CommunityState cs)
        {
            int pool = cs.InfluencePool;
            cs.InfluencePoolOn = false;
            cs.InfluencePool = 0;
            var order = new List<string>(cs.Influence.Keys);
            order.Sort(StringComparer.Ordinal);
            string owner = cs.Community.OwnerId ?? "";
            if (owner.Length > 0 && order.Remove(owner)) order.Insert(0, owner);
            if (order.Count == 0)
            {
                if (pool > 0 && owner.Length > 0)
                {
                    order.Add(owner);
                    EntryOf(cs, owner, true);
                }
                else
                {
                    if (pool > 0) ScLog.Warn("influence: " + cs.Label + "'s shared pool of " + pool + " had no player to split to - lost");
                    return;
                }
            }
            int share = pool / order.Count, rest = pool % order.Count;
            for (int i = 0; i < order.Count; i++)
            {
                int give = share + (i < rest ? 1 : 0);
                Entry e = cs.Influence[order[i]];
                e.Balance = Cap((long)e.Balance + give);
                if (give > 0) Note(order[i], cs, give, e.Balance, ReasonPoolOff, false);
            }
            ScLog.Out("influence: " + cs.Label + "'s shared pool of " + pool + " split evenly over its " + order.Count + " player entr" + (order.Count == 1 ? "y" : "ies")
                      + " (InfluenceShared off): " + share + " each" + (rest > 0 ? ", " + rest + " of them 1 more (the owner first)" : ""));
        }

        // ------------------------------------------------------------------ the lifecycle (ScMembership and friends) ----

        /// <summary>
        /// A community just started (ScZone.SetHome's first home: "Start a community here" in every mode, home.set, sc home set,
        /// AutoHomeFirstClaim's adoption): its pool follows InfluenceShared and its players (the owner, its listed players, those online in
        /// it) get the starting grant when they never had it there. In PerPlayer/PerParty the founder's personal record is this record
        /// now, so their balance is already their entry. The caller saves.
        /// </summary>
        internal static void OnFounded(CommunityState cs)
        {
            try
            {
                if (cs == null || !ScRegistry.Loaded || !On || !ScMembership.IsFounded(cs)) return;
                SyncPool(cs);
                foreach (string pid in ScMembership.DisbandPlayers(cs)) EnsureGranted(cs, pid);
            }
            catch (Exception e) { ScLog.Once("in1-founded", e); }
        }

        /// <summary>
        /// Move put the player into community target (a join, a merge, an admin's move, Shared's way back to community 0; never a personal
        /// record): the starting grant when they never had it there (a rejoin finds their entry granted). The caller saves.
        /// </summary>
        internal static void OnArrived(CommunityState target, string pid)
        {
            try
            {
                if (target == null || target.Personal || pid == null || !ScRegistry.Loaded || !On) return;
                SyncPool(target);
                EnsureGranted(target, pid);
            }
            catch (Exception e) { ScLog.Once("in1-arrived", e); }
        }

        /// <summary>
        /// ScMembership.Merge (a personal record joins community into): every balance on the record adds into the same player's entry with
        /// into (its pool while that is on), and the record's goes to 0. A sum, never "the better value": a fresh personal record starts at
        /// 0, so nothing is counted twice. The record's grant flag means nothing in into and is not carried. Runs with Influence off too
        /// (the balances must never be lost with a retired record). Returns the Influence moved.
        /// </summary>
        internal static int MergeInto(CommunityState from, CommunityState into)
        {
            if (from == null || into == null || from == into || from.Influence.Count == 0) return 0;
            if (On) SyncPool(into);
            long moved = 0;
            var ids = new List<string>(from.Influence.Keys);
            ids.Sort(StringComparer.Ordinal);
            foreach (string pid in ids)
            {
                Entry e = from.Influence[pid];
                int amount = e.Balance;
                e.Balance = 0;
                if (amount <= 0) continue;
                moved += amount;
                Note(pid, from, -amount, 0, "joined " + into.Label, false);
                Credit(into, pid, amount, ReasonMerge);
            }
            from.Influence.Clear();
            return Cap(moved);
        }

        /// <summary>
        /// Round db1's Disband, once nothing can stop it (after the stockpile is lost): every balance of community cs is lost with it (the
        /// user's decision 3), its pool too. Each player online who had some is told how much (scIn1Lost; scIn1LostShared names the shared
        /// pool to its players online), a leaver whose entry stayed with it included. One log line with every amount. Runs with Influence off
        /// too. Returns the total lost.
        /// </summary>
        internal static int OnDisbanded(CommunityState cs, List<string> pids, string whose)
        {
            if (cs == null) return 0;
            long lost = 0;
            var parts = new List<string>();
            try
            {
                var ids = new List<string>(cs.Influence.Keys);
                ids.Sort(StringComparer.Ordinal);
                foreach (string pid in ids)
                {
                    int had = cs.Influence[pid].Balance;
                    if (had <= 0) continue;
                    lost += had;
                    parts.Add(Who(pid) + " " + had);
                    Note(pid, cs, -had, 0, "lost: the community was disbanded", false);
                    EntityPlayer p = ScPlayers.ById(pid);
                    if (p != null) ScCommunity.TellKey(p, "scIn1Lost", "", had, whose ?? "");
                }
                if (cs.InfluencePoolOn && cs.InfluencePool > 0)
                {
                    int pool = cs.InfluencePool;
                    lost += pool;
                    parts.Add("the shared pool " + pool);
                    if (pids != null)
                        foreach (string pid in pids)
                        {
                            Note(pid, cs, -pool, 0, "lost: the community was disbanded (the shared pool)", true);
                            EntityPlayer p = ScPlayers.ById(pid);
                            if (p != null) ScCommunity.TellKey(p, "scIn1LostShared", "", pool, whose ?? "");
                        }
                }
                if (lost > 0 || cs.Influence.Count > 0)
                    ScLog.Out("influence: " + cs.Label + " disbanded - " + Cap(lost) + " Influence lost with it" + (parts.Count > 0 ? " (" + string.Join(", ", parts.ToArray()) + ")" : "")
                              + "; " + cs.Influence.Count + " entr" + (cs.Influence.Count == 1 ? "y" : "ies") + " and their grants gone");
            }
            catch (Exception e) { ScLog.Once("in1-disband", e); }
            cs.Influence.Clear();
            cs.InfluencePool = 0;
            cs.InfluencePoolOn = false;
            return Cap(lost);
        }

        /// <summary>
        /// ScMembership.SwitchMode (Shared to PerPlayer/PerParty, once): every entry stays with its community - a player moved out to their
        /// own relations gets theirs back if they rejoin (their new record starts at 0). The owners now listed and the communities' other
        /// listed players get the starting grant when they never had it. The caller saves.
        /// </summary>
        internal static void OnModeSwitched()
        {
            try
            {
                if (!ScRegistry.Loaded || !On) return;
                foreach (CommunityState cs in ScCommunities.All)
                {
                    if (!ScMembership.IsFounded(cs)) continue;
                    SyncPool(cs);
                    foreach (string pid in ScMembership.DisbandPlayers(cs)) EnsureGranted(cs, pid);
                }
            }
            catch (Exception e) { ScLog.Once("in1-switch", e); }
        }

        /// <summary>
        /// ScMembership.OnRegistryLoaded (server): a new session's history; each community's pool follows InfluenceShared; every known
        /// player of each founded community (its owner, its listed players) gets the starting grant when they never had it - the "existing
        /// saves" grant of a save from before IN1, once (the flag is saved). Players nobody lists (Shared mode's community 0) get theirs at
        /// their next spawn. One log line. No save here: the next save carries it (a crash before it repeats the same steps at the next load).
        /// </summary>
        internal static void OnRegistryLoaded()
        {
            history.Clear();
            try
            {
                int granted = 0, pools = 0;
                if (On)
                    foreach (CommunityState cs in ScCommunities.All)
                    {
                        if (SyncPool(cs)) pools++;
                        if (!ScMembership.IsFounded(cs)) continue;
                        foreach (string pid in ScMembership.DisbandPlayers(cs)) if (EnsureGranted(cs, pid)) granted++;
                    }
                int entries = 0, holders = 0;
                long total = 0;
                foreach (CommunityState cs in ScCommunities.All)
                {
                    if (cs.Influence.Count > 0 || cs.InfluencePoolOn) holders++;
                    entries += cs.Influence.Count;
                    total += cs.InfluencePool;
                    foreach (Entry e in cs.Influence.Values) total += e.Balance;
                }
                if (!On)
                {
                    ScLog.Out("influence: off (Influence false) - " + entries + " balance(s) kept as they are, nothing granted, earned or charged");
                    return;
                }
                ScLog.Out("influence: " + entries + " balance(s) in " + holders + " communit" + (holders == 1 ? "y" : "ies") + " at load, " + Cap(total) + " in all"
                          + (granted > 0 ? "; the starting grant (" + ScConfig.InfluenceStart + ") given now to " + granted + " player(s) who never had it (a save from before IN1, or new since)" : "")
                          + (pools > 0 ? "; " + pools + " shared pool(s) switched " + (ScConfig.InfluenceShared ? "on" : "off") + " (InfluenceShared " + (ScConfig.InfluenceShared ? "true" : "false") + ")" : ""));
            }
            catch (Exception e) { ScLog.Once("in1-loaded", e); }
        }

        /// <summary>
        /// ScMembership.OnPlayerSpawned (server): the spawning player's pool and starting grant are settled in the community they are in now
        /// (after MP7 made their record). Saves when anything changed.
        /// </summary>
        internal static void OnPlayerSpawned(string pid)
        {
            try
            {
                if (!ServerReady || !On || pid == null) return;
                CommunityState cs = Locate(pid, false);
                if (cs != null && Prepare(cs, pid)) ScRegistry.SaveAtomic();
            }
            catch (Exception e) { ScLog.Once("in1-spawned", e); }
        }

        /// <summary>ScMembership.HoldsNothing: the record holds Influence (a balance, or a pool with something in it) - a personal record that does is never pruned.</summary>
        internal static bool Holds(CommunityState cs)
        {
            if (cs == null) return false;
            if (cs.InfluencePoolOn && cs.InfluencePool > 0) return true;
            foreach (Entry e in cs.Influence.Values) if (e.Balance > 0) return true;
            return false;
        }

        // ------------------------------------------------------------------ the admin's console (sc influence) ----

        /// <summary>
        /// sc influence &lt;player&gt; add|set: the admin changes what the player spends from in cs (the pool while it is on). The starting
        /// grant is settled first (so a set is final). add: a negative n is refused when the balance cannot cover it (the floor; set 0 takes
        /// all). Logs, notes, saves. Works with Influence off too (it says so). Returns the console's line.
        /// </summary>
        internal static string AdminChange(CommunityState cs, string pid, bool set, int n)
        {
            if (cs == null || pid == null) return "no such community";
            if (!ScRegistry.Loaded) return "the community data is not loaded here";
            if (set && n < 0) return "refused: a balance is never below 0 (set 0 empties it)";
            Prepare(cs, pid);
            int before = BalanceOf(cs, pid);
            int target = set ? Math.Min(n, MaxBalance) : before + n;
            if (!set && target < 0)
            {
                ScRegistry.SaveAtomic();
                return "refused: " + Who(pid) + " holds " + before + (cs.InfluencePoolOn ? " (the shared pool)" : "") + " - taking " + (-n) + " would go " + (-target)
                       + " below 0 (the floor). sc influence <player> set 0 empties it";
            }
            int delta = target - before;
            if (delta > 0) Credit(cs, pid, delta, ReasonAdmin);
            else if (delta < 0) Debit(cs, pid, -delta, ReasonAdmin);
            else EntryOf(cs, pid, true);
            ScRegistry.SaveAtomic();
            return Who(pid) + ": " + before + " -> " + BalanceOf(cs, pid) + " in " + cs.Label + (cs.InfluencePoolOn ? " (the shared pool: every player of it spends from it)" : "")
                   + (On ? "" : " - note: Influence is off (Influence false): nothing is granted, earned or charged until it is on");
        }

        /// <summary>
        /// sc influence: community cs's balances, one line each (owner first, then by name), and its players with no entry yet. Reads only:
        /// a pool or a grant that is due is said, and settles at the player's next change, spawn or the next load.
        /// </summary>
        internal static List<string> ListLines(CommunityState cs)
        {
            var lines = new List<string>();
            if (cs == null || cs.Id < 0) { lines.Add("this console acts in no community (sc community use <id> picks one)"); return lines; }
            lines.Add("Influence in " + cs.Label + (cs.Personal ? " (a player's own relations)" : ScMembership.IsFounded(cs) ? "" : " (not started: no starting grant until it is)")
                      + ": " + SettingsText() + "; " + cs.Influence.Count + " entr" + (cs.Influence.Count == 1 ? "y" : "ies"));
            if (cs.InfluencePoolOn) lines.Add("  shared pool: " + cs.InfluencePool + " (every player of it earns into it and spends from it; their entries below hold 0)");
            bool wantPool = ScConfig.InfluenceShared && ScMembership.IsFounded(cs);
            if (On && wantPool != cs.InfluencePoolOn)
                lines.Add("  InfluenceShared is " + (wantPool ? "true: the entries pool" : "false: the shared pool splits evenly over the entries") + " at the next change or load");
            var players = ScMembership.DisbandPlayers(cs);
            var ids = new List<string>(cs.Influence.Keys);
            string owner = cs.Community.OwnerId ?? "";
            ids.Sort((a, b) =>
            {
                if (a == b) return 0;
                if (a == owner) return -1;
                if (b == owner) return 1;
                int c = string.Compare(Who(a), Who(b), StringComparison.OrdinalIgnoreCase);
                return c != 0 ? c : string.CompareOrdinal(a, b);
            });
            foreach (string pid in ids)
            {
                Entry e = cs.Influence[pid];
                int now = ScPlayers.CommunityOfId(pid);
                string where = now == cs.Id ? (ScPlayers.ById(pid) != null ? "online" : "offline")
                             : "not in it now (in " + (ScCommunities.ById(now) != null ? ScCommunities.ById(now).Label : "no community") + "): kept here, back if they rejoin";
                lines.Add("  " + Who(pid) + ": " + e.Balance + (e.Granted ? ", starting grant given" : "")
                          + (pid == owner && owner.Length > 0 ? ", owner" : "") + " - " + where);
            }
            foreach (string pid in players)
            {
                if (cs.Influence.ContainsKey(pid)) continue;
                lines.Add("  " + Who(pid) + ": no entry yet" + (On && ScMembership.IsFounded(cs) ? " - the starting grant is due (their next spawn or change)" : ""));
            }
            return lines;
        }

        /// <summary>
        /// sc influence &lt;player&gt;: what they spend from now, and every community's entry for them (admins see all). Reads only: a starting
        /// grant that is due is said (it comes with their next spawn or change).
        /// </summary>
        internal static List<string> PlayerLines(string pid)
        {
            var lines = new List<string>();
            CommunityState cur = Locate(pid, false);
            Entry ce = cur != null ? EntryOf(cur, pid, false) : null;
            bool due = cur != null && On && ScMembership.IsFounded(cur) && (ce == null || !ce.Granted);
            lines.Add(Who(pid) + " " + (cur != null
                      ? "is in " + cur.Label + (cur.Personal ? " (their own relations)" : "") + ": spends from " + (cur.InfluencePoolOn ? "its shared pool, " : "their entry, ") + BalanceOf(cur, pid)
                        + (due ? " (the starting grant " + ScConfig.InfluenceStart + " is due: their next spawn or change)" : "")
                      : "is in no community now (their own relations come with their next spawn)") + (On ? "" : " - Influence is off (Influence false)"));
            foreach (CommunityState cs in ScCommunities.All)
            {
                Entry e = EntryOf(cs, pid, false);
                if (e == null) continue;
                lines.Add("  " + cs.Label + (cs.Personal ? " [personal]" : "") + ": " + e.Balance + (e.Granted ? ", starting grant given" : "")
                          + (cs.InfluencePoolOn ? " (its shared pool holds " + cs.InfluencePool + ")" : "") + (cs == cur ? " - where they are" : " - kept there"));
            }
            if (lines.Count == 1) lines.Add("  no entry anywhere yet");
            return lines;
        }

        /// <summary>sc influence log [player]: this session's changes - one player's (every community), or every player's in community cs.</summary>
        internal static List<string> LogLines(string pid, CommunityState cs)
        {
            var lines = new List<string>();
            var ids = new List<string>();
            if (pid != null) ids.Add(pid);
            else { ids.AddRange(history.Keys); ids.Sort(StringComparer.Ordinal); }
            foreach (string id in ids)
            {
                List<Change> l;
                if (!history.TryGetValue(id, out l)) continue;
                var mine = new List<Change>();
                foreach (Change c in l) if (pid != null || cs == null || c.Cid == cs.Id) mine.Add(c);
                if (mine.Count == 0) continue;
                lines.Add(Who(id) + ", the last " + mine.Count + " change(s) this session:");
                foreach (Change c in mine)
                    lines.Add("  day " + c.Day + ", community " + c.Cid + ": " + (c.Delta >= 0 ? "+" : "") + c.Delta + " (" + c.Reason + ") -> " + c.After + (c.Pool ? " (the shared pool)" : ""));
            }
            if (lines.Count == 0) lines.Add("no Influence change this session" + (pid != null ? " for " + Who(pid) : cs != null ? " in " + cs.Label : "") + " (InfluenceHistory " + ScConfig.InfluenceHistory + " a player)");
            return lines;
        }

        /// <summary>The settings in one phrase (the console's header).</summary>
        internal static string SettingsText()
        {
            return (On ? "on" : "OFF (Influence false)") + ", starting grant " + ScConfig.InfluenceStart + ", " + (ScConfig.InfluenceShared ? "one shared pool per community (InfluenceShared)" : "per player (InfluenceShared false)");
        }

        // ------------------------------------------------------------------ the save ----

        /// <summary>
        /// [community] inflpool=N (while its pool is on) and infl=&lt;platform id&gt;:&lt;balance&gt;[:g] - one line per entry with a balance or a
        /// grant (every entry while the pool is on: they are its players), sorted by id; g = the starting grant was given. Never to a client (forClients). Ids are escaped (% : = ; and line breaks as
        /// %XX), so a line splits at its colons whatever a platform id holds. Nothing for a community with no entry (a save without Influence
        /// writes nothing new).
        /// </summary>
        internal static void Write(StringBuilder sb, Community c, bool forClients)
        {
            if (forClients || c == null || sb == null) return;
            CommunityState cs = ScCommunities.ById(c.Id);
            if (cs == null || !ReferenceEquals(cs.Community, c)) return;
            if (cs.InfluencePoolOn) sb.AppendLine("inflpool=" + cs.InfluencePool.ToString(CultureInfo.InvariantCulture));
            if (cs.Influence.Count == 0) return;
            var ids = new List<string>(cs.Influence.Keys);
            ids.Sort(StringComparer.Ordinal);
            foreach (string pid in ids)
            {
                Entry e = cs.Influence[pid];
                if (e.Balance <= 0 && !e.Granted && !cs.InfluencePoolOn) continue;      // while the pool is on every entry is one of its players (its split)
                sb.AppendLine("infl=" + Esc(pid) + ":" + Math.Max(0, e.Balance).ToString(CultureInfo.InvariantCulture) + (e.Granted ? ":g" : ""));
            }
        }

        /// <summary>
        /// ScRegistry.ParseCommunity: an infl= or inflpool= line (true: handled here). A line that does not read is skipped with a warning
        /// (never a reason to call the file unreadable).
        /// </summary>
        internal static bool Parse(Community c, string key, string val)
        {
            if (key != "infl" && key != "inflpool") return false;
            CommunityState cs = c != null ? ScCommunities.ById(c.Id) : null;
            if (cs == null) return true;
            val = (val ?? "").Trim();
            int n;
            if (key == "inflpool")
            {
                if (!int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) || n < 0) { ScLog.Warn("registry: skipped an Influence line it cannot read: inflpool=" + val); return true; }
                cs.InfluencePoolOn = true;
                cs.InfluencePool = Math.Min(n, MaxBalance);
                return true;
            }
            string[] f = val.Split(':');
            string pid = f.Length >= 2 ? Unesc(f[0]) : null;
            if (pid == null || !int.TryParse(f[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out n) || n < 0)
            {
                ScLog.Warn("registry: skipped an Influence line it cannot read: infl=" + val);
                return true;
            }
            Entry e = EntryOf(cs, pid, true);
            e.Balance = Math.Min(n, MaxBalance);
            e.Granted = f.Length >= 3 && f[2].IndexOf('g') >= 0;        // more flags or fields after: a later build's, ignored
            return true;
        }

        private static string Esc(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            StringBuilder sb = null;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                bool bad = c == '%' || c == ':' || c == '=' || c == ';' || c == '\r' || c == '\n';
                if (bad && sb == null) sb = new StringBuilder(s.Substring(0, i));
                if (sb == null) continue;
                if (bad) sb.Append('%').Append(((int)c).ToString("X2", CultureInfo.InvariantCulture));
                else sb.Append(c);
            }
            return sb != null ? sb.ToString() : s;
        }

        private static string Unesc(string s)
        {
            if (string.IsNullOrEmpty(s) || s.IndexOf('%') < 0) return s ?? "";
            return Uri.UnescapeDataString(s);
        }

        // ------------------------------------------------------------------ the session history and the log's words ----

        /// <summary>Each player's last InfluenceHistory changes this session (platform id; never saved).</summary>
        private static readonly Dictionary<string, List<Change>> history = new Dictionary<string, List<Change>>(StringComparer.Ordinal);

        private static void Note(string pid, CommunityState cs, int delta, int after, string reason, bool pool)
        {
            if (pid == null || cs == null || delta == 0) return;
            int keep = ScConfig.InfluenceHistory;
            if (keep <= 0) return;
            List<Change> l;
            if (!history.TryGetValue(pid, out l)) history[pid] = l = new List<Change>();
            l.Add(new Change { Cid = cs.Id, Delta = delta, After = after, Reason = Clean(reason), Day = ScCommunity.Today, Pool = pool });
            while (l.Count > keep) l.RemoveAt(0);
        }

        /// <summary>
        /// A player for the log and the console: "Name (platform id)", the id alone when no name is known, "the host (no platform id)" for
        /// this machine's own player when the platform gives none (Shared mode keeps that player's entry under the empty id).
        /// </summary>
        private static string Who(string pid)
        {
            if (string.IsNullOrEmpty(pid)) return "the host (no platform id)";
            string n = ScMembership.NameOf(pid);
            return string.IsNullOrEmpty(n) || n == pid ? pid : n + " (" + pid + ")";
        }

        private static string Clean(string s) { return (s ?? "").Replace("\r", "").Replace("\n", " ").Trim(); }
    }
}
