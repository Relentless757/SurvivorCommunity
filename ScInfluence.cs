using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SurvivorCommunity
{
    // round IN1, 2026-11-29: Influence, the core - a currency of the community's opinion of each player. This round holds the
    // balances, saves them, moves them through the MP7 lifecycle and gives the admin a console; nothing earns or spends yet (IN2
    // earns, IN3 spends, IN4 shows it to players and sends it to clients).
    // round IN2: the earns are ScInfluenceEarn's (it calls Earn and Penalize here, through the EntityPlayer overloads).
    //
    // The user's decisions (2026-11-28 and 2026-11-29, the Influence plan's section 7) are the spec:
    // - Per player per community (option B): CommunityState.Influence maps a platform id to an Entry (the balance and whether the
    //   starting grant was given). A player with no community holds theirs on their personal record (the same table on that
    //   record, their own entry).
    // - Found: the personal record becomes the community, so the entry carries over, plus the starting grant. Join (Merge): the
    //   record's balance adds into their entry with the community joined (the record retires: its balance is 0 after).
    // - Leave (Move to none): the entry stays with the community; it is there again if they rejoin, with no new grant. Their new
    //   personal record starts empty. No copy goes with them.
    // - Disband: where its players lose their community (PerPlayer/PerParty: back to their own relations; Shared mode's community 0
    //   reset in place) its balances are lost, and each player online who had some is told how much. Round IN1 (review), the user's
    //   decision: in Shared mode an extra community (1+) folds into community 0, and each player's balance folds with them into their
    //   community 0 entry (its pool while that is on), with no second community 0 grant for a player who had one there.
    // - Starting grant: InfluenceStart (50) once per player per community, joiners included (Entry.Granted). At every load the
    //   known players of each founded community (owner, listed players) get theirs when they have none yet - so a save from before
    //   IN1 grants every current player once; the others get theirs at their next spawn (or their first change).
    //   Round IN3, the user's decision: once per player per WORLD - the first community a player is ever in grants it; founding again,
    //   joining another or Shared community 0's restart never does (the found/disband/refound loop is closed). ScWorldState.InfluenceGranted
    //   ([world] inflgranted=, never to a client) remembers who was granted; at load every community's grant flags join it (an older save's
    //   granted players count as granted), and the per-community flags are still written and read.
    // - Round IN3: the spends are ScInfluenceSpend's (the stockpile's Take, the radio) and ScInfluenceGear's (a member's own gear); a Take
    //   given back (stock.refund) comes back through Refund, into the community it was charged in.
    // - Floor 0: TrySpend refuses a spend the balance cannot cover and reports the shortfall; Penalize takes up to what is there.
    //   The owner pays like everyone else (no exemption anywhere).
    // - InfluenceShared (a host setting, off by default): one pool per community (CommunityState.InfluencePool) everyone earns into
    //   and spends from. Switched on: the pool starts as the sum of every entry of the community, each entry going to 0. While it is
    //   on, anything that would land on an entry lands in the pool (a grant, a joiner's personal balance). Switched off: the pool
    //   splits evenly over the community's entries, the remainder one each from the owner down (then by platform id). Nothing is
    //   ever created or lost by a switch. Personal records never pool.
    // - Visibility: nothing goes to a client in IN1 ([community] infl= and inflpool= are never written forClients); admins see every
    //   balance with "sc influence". No transfers.
    // - Round IN1 (review): the empty platform id is only ever this machine's own player when the platform gives them none (IdOk): a
    //   client whose id did not resolve also answers "" from ScPlayers.IdOf, and is refused rather than reaching the host's balance.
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

        /// <summary>
        /// Round IN2 (review): Take at a packing station (stock.withdraw) charges Influence. False in IN2: nothing charges it yet, so a
        /// deposit pays nothing (ScInfluenceEarn.Deposit) - Take 1, deposit it, repeat would net the stockpile 0 and bank free Influence
        /// that IN3 makes spendable. Round IN3 sets this true where it adds the Take charge, and the deposit earn starts with it.
        /// Round IN3: true - stock.withdraw charges (ScActionsStock.WithdrawFrom, ScInfluenceSpend.TakeCost), so deposits earn; a deposited
        /// unit never earns as much as taking it costs (ScInfluenceSpend.DepositCeiling), so a take-then-deposit loop always loses.
        /// </summary>
        internal static bool TakeCharged = true;

        /// <summary>The server, its registry loaded, on the main thread: where the balances live and may change.</summary>
        private static bool ServerReady
        {
            get { return ScCommunity.IsHost && ScRegistry.Loaded && ThreadManager.IsMainThread(); }
        }

        // ------------------------------------------------------------------ the API ----
        // Round IN1 (review): IN2 and IN3 callers pass the player who acted as an EntityPlayer (the op's sender) - the EntityPlayer
        // overloads. The string overloads are for a platform id the caller already holds (an offline player's, a record's): they never take
        // the empty id, which only this machine's own player with no platform id has, and only an EntityPlayer can show that it is local
        // (a client whose ClientInfo did not resolve also answers "" from ScPlayers.IdOf).

        /// <summary>
        /// The balance the player spends from now: their entry with their community (or personal record), or the community's pool while
        /// InfluenceShared has it on. Their starting grant is settled first when it is due (once), so the number is the one a spend
        /// would see. 0 off the server, for an empty id in PerPlayer/PerParty, and for a player in no community.
        /// </summary>
        public static int Get(string pid)
        {
            return PublicId(pid, "Get") ? GetId(pid) : 0;
        }

        private static int GetId(string pid)
        {
            if (!ServerReady || !IdOk(pid, "Get")) return 0;
            CommunityState cs = Locate(pid, false);
            if (cs == null) return 0;
            if (On && Prepare(cs, pid)) ScRegistry.SaveAtomic();
            return BalanceOf(cs, pid);
        }

        /// <summary>Get for a player online.</summary>
        public static int Get(EntityPlayer p)
        {
            string pid = PidOf(p, "Get");
            return pid != null ? GetId(pid) : 0;
        }

        /// <summary>
        /// The player earns amount (positive) for reason: into their entry with their community (or personal record), or the pool. Logs,
        /// keeps the session history, saves. False when Influence is off, amount is not positive, off the server, or the player is in no
        /// community (a player online always has a record in PerPlayer/PerParty: one is made here when they have none).
        /// </summary>
        public static bool Earn(string pid, int amount, string reason)
        {
            return PublicId(pid, "Earn") && EarnId(pid, amount, reason);
        }

        private static bool EarnId(string pid, int amount, string reason)
        {
            if (!ServerReady || !On || amount <= 0 || !IdOk(pid, "Earn")) return false;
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
            string pid = PidOf(p, "Earn");
            return pid != null && EarnId(pid, amount, reason);
        }

        /// <summary>
        /// A spend (refuse if short): takes amount from the balance the player spends from, or takes nothing and answers false with
        /// shortfall = what is missing. Never clamps. With Influence off nothing is charged and it answers true (every spend passes). An
        /// amount of 0 or less passes with nothing taken. Off the server, or for a player in no community, it refuses (shortfall = amount).
        /// Logs (a refusal too), keeps the session history, saves.
        /// </summary>
        public static bool TrySpend(string pid, int amount, string reason, out int shortfall)
        {
            if (amount > 0 && !PublicId(pid, "TrySpend")) { shortfall = amount; return false; }
            return TrySpendId(pid, amount, reason, out shortfall);
        }

        private static bool TrySpendId(string pid, int amount, string reason, out int shortfall)
        {
            shortfall = 0;
            if (amount <= 0) return true;
            if (!ServerReady || !IdOk(pid, "TrySpend")) { shortfall = amount; return false; }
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
            string pid = PidOf(p, "TrySpend");
            if (pid == null) { shortfall = Math.Max(0, amount); return amount <= 0; }
            return TrySpendId(pid, amount, reason, out shortfall);
        }

        /// <summary>
        /// A penalty (take what is there): takes up to amount from the balance the player spends from, never below 0. Returns what was
        /// taken (0 when Influence is off, off the server, for a player in no community, or with nothing there). Logs, keeps the session
        /// history, saves.
        /// </summary>
        public static int Penalize(string pid, int amount, string reason)
        {
            return PublicId(pid, "Penalize") ? PenalizeId(pid, amount, reason) : 0;
        }

        private static int PenalizeId(string pid, int amount, string reason)
        {
            if (!ServerReady || !On || amount <= 0 || !IdOk(pid, "Penalize")) return 0;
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
            string pid = PidOf(p, "Penalize");
            return pid != null ? PenalizeId(pid, amount, reason) : 0;
        }

        /// <summary>
        /// The floor-0 rule in one call: a positive delta earns (Earn), a negative one spends (TrySpend: refused with shortfall when the
        /// balance cannot cover it, never clamped). 0 passes. For a penalty that takes what is there, call Penalize.
        /// </summary>
        public static bool Add(string pid, int delta, string reason, out int shortfall)
        {
            shortfall = 0;
            if (delta > 0) return Earn(pid, delta, reason);
            // round IN1 (review): -int.MinValue overflows to itself (a spend of "nothing"): asked as the most there is, which no balance covers
            if (delta < 0) return TrySpend(pid, delta == int.MinValue ? int.MaxValue : -delta, reason, out shortfall);
            return true;
        }

        /// <summary>
        /// The starting grant (InfluenceStart) for the player in their current community, when it is a founded community and they never
        /// had it there - round IN3: nor anywhere else in this world (EnsureGranted). True when given now. Saves.
        /// </summary>
        public static bool Grant(string pid)
        {
            return PublicId(pid, "Grant") && GrantId(pid);
        }

        /// <summary>Grant for a player online.</summary>
        public static bool Grant(EntityPlayer p)
        {
            string pid = PidOf(p, "Grant");
            return pid != null && GrantId(pid);
        }

        private static bool GrantId(string pid)
        {
            if (!ServerReady || !On || !IdOk(pid, "Grant")) return false;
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

        // ------------------------------------------------------------------ round IN1 (review): who may hold a balance ----

        /// <summary>
        /// Round IN1 (review): a string overload's platform id - never null, never empty (the empty id is this machine's own player's, and
        /// reaches the API only through the EntityPlayer overloads; see the API's note). A refused empty id is logged once per call.
        /// </summary>
        private static bool PublicId(string pid, string what)
        {
            if (pid == null) return false;
            if (pid.Length > 0) return true;
            ScLog.Once("in1-emptyid-string-" + what, "influence: " + what + " with an empty platform id refused - this machine's own player with no id"
                       + " goes through the EntityPlayer overload; a client whose id did not resolve is never the host");
            return false;
        }

        /// <summary>
        /// Round IN1 (review): the platform id may hold a balance - any non-empty id, and the empty id only while this machine's own player
        /// has no platform id (single player, a listen host; Shared mode keeps their entry under it). A client whose ClientInfo did not
        /// resolve also answers "" from ScPlayers.IdOf: refused (logged once per caller), so it never earns into or spends from the host's.
        /// </summary>
        internal static bool IdOk(string pid, string what)
        {
            if (pid == null) return false;
            if (pid.Length > 0 || LocalWithNoId() != null) return true;
            ScLog.Once("in1-emptyid-" + what, "influence: " + what + " refused for an empty platform id that is not this machine's own player"
                       + " (a client whose id did not resolve) - nothing changed");
            return false;
        }

        /// <summary>Round IN1 (review): this machine's own player when the platform gives them no id (their entry is the empty id's), else null.</summary>
        internal static EntityPlayer LocalWithNoId()
        {
            EntityPlayerLocal lp = ScCommunity.LocalPlayer;
            return lp != null && ScPlayers.IdOf(lp).Length == 0 ? lp : null;
        }

        /// <summary>
        /// Round IN1 (review): the EntityPlayer overloads' platform id - null (refused, logged once per body) for a remote player whose id did
        /// not resolve; this machine's own player keeps theirs, "" included.
        /// </summary>
        private static string PidOf(EntityPlayer p, string what)
        {
            if (p == null) return null;
            string id = ScPlayers.IdOf(p);
            if (id.Length > 0 || p is EntityPlayerLocal) return id;
            ScLog.Once("in1-noid-" + p.entityId, "influence: " + what + " refused for " + (p.PlayerDisplayName ?? "a player") + " (entity " + p.entityId
                       + "): no platform id resolved for them");
            return null;
        }

        /// <summary>
        /// Round IN1 (review): a platform id the server knows - a player online, one the membership map lists, the owner of a record, one
        /// with an Influence entry, or one in the game's player list (players.xml). The console names no other: a mistyped id would make a
        /// personal record for good (PerPlayer/PerParty) or a community 0 entry that takes a share of every pool split (Shared).
        /// </summary>
        internal static bool KnownId(string pid)
        {
            // round IN1 (re-check): the id as the game writes it (a differently typed form of a known id is known as that id)
            string canon = pid != null && pid.IndexOf('_') > 0 ? CanonicalId(pid) : null;
            if (canon != null) pid = canon;
            if (string.IsNullOrEmpty(pid)) return false;
            if (ScPlayers.ById(pid) != null || ScRegistry.WorldState.Membership.ContainsKey(pid)) return true;
            foreach (CommunityState cs in ScCommunities.All)
                if (cs.Influence.ContainsKey(pid) || string.Equals(cs.Community.OwnerId, pid, StringComparison.Ordinal)) return true;
            try
            {
                PlatformUserIdentifierAbs uid;
                PersistentPlayerList pp = GameManager.Instance != null ? GameManager.Instance.persistentPlayers : null;
                if (pp != null && pid.IndexOf('_') > 0 && PlatformUserIdentifierAbs.TryFromCombinedString(pid, out uid) && uid != null && pp.GetPlayerData(uid) != null) return true;
            }
            catch (Exception e) { ScLog.Once("in1-known-id", e); }
            return false;
        }

        /// <summary>Round IN1 (re-check): a typed platform id's canonical form (PlatformUserIdentifierAbs' CombinedString), or null when it does not parse.</summary>
        internal static string CanonicalId(string typed)
        {
            try
            {
                PlatformUserIdentifierAbs uid;
                if (!string.IsNullOrEmpty(typed) && PlatformUserIdentifierAbs.TryFromCombinedString(typed.Trim(), out uid) && uid != null)
                {
                    string c = uid.CombinedString;
                    return string.IsNullOrEmpty(c) ? null : c;
                }
            }
            catch (Exception e) { ScLog.Once("in1-canonical-id", e); }
            return null;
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
                    cs.InfluencePool = Clamp((long)cs.InfluencePool + moved, cs, null);
                    e.Balance = 0;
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
        /// Round IN3, the user's decision: once per player per WORLD - a player granted in any community (WorldGranted: the world record,
        /// or a grant flag on any community's entry) is never granted again, so founding again after a disband, joining another community
        /// or Shared community 0's restart gives nothing (the found/disband/refound loop is closed). No entry is made for them then (an
        /// empty one while the shared pool is on: they are one of its players). A grant given now is noted in the world record
        /// (ScWorldState.InfluenceGranted), and the per-community flag is still set.
        /// </summary>
        internal static bool EnsureGranted(CommunityState cs, string pid)
        {
            if (!On || cs == null || pid == null || cs.Id < 0 || !ScMembership.IsFounded(cs)) return false;
            Entry e = EntryOf(cs, pid, false);
            if (e != null && e.Granted) return false;
            if (WorldGranted(pid))
            {
                // round IN3: granted in this world already (another community, or one gone since) - nothing given; while the shared pool is on
                // they still count as one of its players (an empty entry: their share when it splits), as a grant would have made them
                if (cs.InfluencePoolOn) EntryOf(cs, pid, true);
                return false;
            }
            e = EntryOf(cs, pid, true);
            e.Granted = true;
            NoteWorldGrant(pid);                        // round IN3
            int amount = Math.Max(0, ScConfig.InfluenceStart);
            if (amount > 0) Credit(cs, pid, amount, ReasonGrant);
            else ScLog.Out("influence: " + Who(pid) + "'s starting grant in " + cs.Label + " is 0 (InfluenceStart 0) - marked given");
            return true;
        }

        // ------------------------------------------------------------------ round IN3: the starting grant once per player per world ----

        /// <summary>
        /// Round IN3: the player was given the starting grant in this world already - the world record (ScWorldState.InfluenceGranted) holds
        /// them, or any community's entry for them carries the grant flag (IN1's per-community flags stay readable: a save from before IN3
        /// counts its granted players as granted, before the load's migration writes them into the world record too).
        /// </summary>
        internal static bool WorldGranted(string pid)
        {
            if (pid == null) return false;
            if (ScRegistry.WorldState.InfluenceGranted.Contains(pid)) return true;
            foreach (CommunityState cs in ScCommunities.All)
            {
                Entry e;
                if (cs.Influence.TryGetValue(pid, out e) && e != null && e.Granted) return true;
            }
            return false;
        }

        /// <summary>Round IN3: a grant given (or its moment passed) - the player goes into the world record.</summary>
        private static void NoteWorldGrant(string pid)
        {
            if (pid != null) ScRegistry.WorldState.InfluenceGranted.Add(pid);
        }

        /// <summary>
        /// Round IN3: every grant flag of community cs goes into the world record - before a record goes (a disband, a fold into community 0),
        /// so its players stay granted in this world after their entries are gone. Returns how many were new there.
        /// </summary>
        internal static int KeepGrantFlags(CommunityState cs)
        {
            if (cs == null) return 0;
            int added = 0;
            foreach (KeyValuePair<string, Entry> kv in cs.Influence)
                if (kv.Value != null && kv.Value.Granted && ScRegistry.WorldState.InfluenceGranted.Add(kv.Key)) added++;
            return added;
        }

        /// <summary>Round IN3: how the world record writes the empty id (this machine's own player with no platform id; a real id is never "-").</summary>
        private const string EmptyIdToken = "-";

        /// <summary>
        /// Round IN3: [world] inflgranted=id,id,... - who had the starting grant in this world, sorted; ids %-escaped (commas too), the empty
        /// id as "-". Nothing while nobody was granted (a save without Influence writes nothing new). Only the save's [world]
        /// (ScRegistry.BuildSaveText): never in a client's snapshot.
        /// </summary>
        internal static void WriteWorld(StringBuilder sb, ScWorldState ws)
        {
            if (sb == null || ws == null || ws.InfluenceGranted.Count == 0) return;
            var ids = new List<string>(ws.InfluenceGranted);
            ids.Sort(StringComparer.Ordinal);
            var line = new StringBuilder();
            foreach (string id in ids)
            {
                if (line.Length > 0) line.Append(',');
                line.Append(id.Length == 0 ? EmptyIdToken : Esc(id).Replace(",", "%2C").Replace("-", "%2D"));
            }
            sb.AppendLine("inflgranted=" + line);
        }

        /// <summary>Round IN3: an inflgranted= line into the world record (more than one line adds up; an empty part is a stray comma).</summary>
        internal static void ParseWorld(ScWorldState ws, string val)
        {
            if (ws == null || string.IsNullOrEmpty(val)) return;
            foreach (string part in val.Split(','))
            {
                string id = part.Trim();
                if (id.Length == 0) continue;
                ws.InfluenceGranted.Add(id == EmptyIdToken ? "" : Unesc(id));
            }
        }

        /// <summary>
        /// Round IN3: a charge given back (stock.refund) - into the payer's balance with the community it was charged in (cid: its pool while
        /// that is on), wherever the payer is now; with that community gone, where they are now. No grant, no daily cap, no Leadership bonus:
        /// exactly what was taken comes back. Runs with Influence off too (what was taken is given back). Logs, notes, saves. True when given.
        /// </summary>
        internal static bool Refund(int cid, string pid, int amount, string reason)
        {
            if (!ServerReady || amount <= 0 || pid == null || !IdOk(pid, "Refund")) return false;
            CommunityState cs = cid >= 0 ? ScCommunities.ById(cid) : null;
            if (cs == null) cs = Locate(pid, true);
            if (cs == null) return false;
            if (On) SyncPool(cs);
            Credit(cs, pid, amount, reason);
            ScRegistry.SaveAtomic();
            return true;
        }

        /// <summary>Adds amount to what the player spends from in cs (the pool while it is on, else their entry), logged and noted.</summary>
        private static void Credit(CommunityState cs, string pid, int amount, string reason)
        {
            int after;
            if (cs.InfluencePoolOn)
            {
                cs.InfluencePool = after = Clamp((long)cs.InfluencePool + amount, cs, null);
                EntryOf(cs, pid, true);                 // the player is one of the pool's (its split when it is switched off)
            }
            else
            {
                Entry e = EntryOf(cs, pid, true);
                e.Balance = after = Clamp((long)e.Balance + amount, cs, pid);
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

        /// <summary>Round IN1 (review): Cap for a balance being set - what goes past MaxBalance is logged, never dropped silently.</summary>
        private static int Clamp(long v, CommunityState cs, string pid)
        {
            if (v <= MaxBalance) return v < 0 ? 0 : (int)v;
            ScLog.Warn("influence: " + (pid != null ? Who(pid) + "'s balance" : "the shared pool") + " in " + (cs != null ? cs.Label : "?") + " would be " + v
                       + " - capped at " + MaxBalance + " (" + (v - MaxBalance) + " not kept)");
            return MaxBalance;
        }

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
                cs.InfluencePool = Clamp(cs.InfluencePool + sum, cs, null);    // a pool parsed off with a value keeps it (never with this build)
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
                e.Balance = Clamp((long)e.Balance + give, cs, order[i]);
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
        /// ScMembership.Merge: every balance on record from adds into the same player's entry with community into (its pool while that is
        /// on), and from's goes to 0 (round IN1 (re-check): all or nothing - planned first, then applied; a community's entries and their grant
        /// flags stay at 0 until it retires). Two callers: a personal record joining a community (Move), and round IN1 (review)'s Shared-mode disband
        /// of an extra community (1+) folding into community 0 (DisbandMerged; the user's decision: the balances fold with the players) -
        /// a pool of from's is split over its entries first (the switch rule), so every player's share folds with them. A sum, never "the
        /// better value": a fresh personal record starts at 0, so nothing is counted twice. from's grant flags mean nothing in into and are
        /// not carried (Move and DisbandMerged give into's grant only to a player who never had it there). Runs with Influence off too (the
        /// balances must never be lost with a retired record). Round IN1 (re-check): the moves are planned first and then applied as plain
        /// assignments, so a throw in the plan changes no balance (from's pool may already be split over its entries - the total is kept,
        /// and SyncPool pools it again). Returns the Influence moved (the sum before any MaxBalance clamp, which is logged).
        /// </summary>
        internal static int MergeInto(CommunityState from, CommunityState into)
        {
            if (from == null || into == null || from == into) return 0;
            if (!from.Personal) KeepGrantFlags(from);       // round IN3: its players stay granted in this world after it retires
            if (from.InfluencePoolOn) SplitPool(from);
            if (from.Influence.Count == 0) return 0;
            if (On) SyncPool(into);
            string reason = from.Personal ? ReasonMerge : "brought from " + from.Label + " (disbanded)";
            bool pool = into.InfluencePoolOn;
            // round IN1 (re-check): all or nothing - 1. the plan, nothing changed yet (a throw here leaves both records as they were)
            var ids = new List<string>(from.Influence.Keys);
            ids.Sort(StringComparer.Ordinal);
            var moves = new List<KeyValuePair<string, int>>();
            long sum = 0;
            foreach (string pid in ids)
            {
                int amount = from.Influence[pid].Balance;
                if (amount <= 0) continue;
                moves.Add(new KeyValuePair<string, int>(pid, amount));
                sum += amount;
            }
            var targets = new List<Entry>();
            var afters = new List<int>();
            int poolAfter = into.InfluencePool;
            if (pool) poolAfter = Clamp(into.InfluencePool + sum, into, null);
            foreach (KeyValuePair<string, int> mv in moves)
            {
                Entry t = EntryOf(into, mv.Key, false) ?? new Entry();
                targets.Add(t);
                afters.Add(pool ? 0 : Clamp((long)t.Balance + mv.Value, into, mv.Key));
            }
            // 2. the moves: plain assignments
            if (pool) into.InfluencePool = poolAfter;
            for (int i = 0; i < moves.Count; i++)
            {
                if (!into.Influence.ContainsKey(moves[i].Key)) into.Influence[moves[i].Key] = targets[i];      // a pool's player (its split) or a new entry
                if (!pool) targets[i].Balance = afters[i];
                from.Influence[moves[i].Key].Balance = 0;
            }
            // 3. a personal record's entries go (it retires next); a community's stay, at 0 with their grant flags, until it retires - a
            //    disband that stops before its Retire never grants its players again (round IN1 (re-check), as OnDisbanded)
            if (from.Personal) from.Influence.Clear();
            // 4. the history and the log (what moved has moved)
            try
            {
                for (int i = 0; i < moves.Count; i++)
                {
                    Note(moves[i].Key, from, -moves[i].Value, 0, "to " + into.Label, false);
                    Note(moves[i].Key, into, moves[i].Value, pool ? poolAfter : afters[i], reason, pool);
                    ScLog.Out("influence: " + Who(moves[i].Key) + " +" + moves[i].Value + " (" + reason + ") in " + into.Label
                              + (pool ? " - the shared pool holds " + poolAfter : " - now " + afters[i]));
                }
            }
            catch (Exception e) { ScLog.Once("in1-merge-log", e); }
            return Cap(sum);
        }

        /// <summary>
        /// Round IN1 (re-check): ScMembership.Merge's fallback when MergeInto threw (it changed nothing then) - every balance on from moves to
        /// the same player's entry with into as it is (into's pool when that is on; no log line per player), each on its own, so a record about
        /// to retire loses none. Returns what moved (before any MaxBalance clamp, which is logged).
        /// </summary>
        internal static int MergeFallback(CommunityState from, CommunityState into)
        {
            if (from == null || into == null || from == into) return 0;
            long moved = 0;
            foreach (string pid in new List<string>(from.Influence.Keys))
            {
                try
                {
                    Entry e = from.Influence[pid];
                    if (e == null || e.Balance <= 0) continue;
                    if (into.InfluencePoolOn) { into.InfluencePool = Clamp((long)into.InfluencePool + e.Balance, into, null); EntryOf(into, pid, true); }
                    else { Entry t = EntryOf(into, pid, true); t.Balance = Clamp((long)t.Balance + e.Balance, into, pid); }
                    moved += e.Balance;
                    e.Balance = 0;
                }
                catch (Exception ex) { ScLog.Once("in1-merge-fallback-" + ex.GetType().Name, ex); }
            }
            ScLog.Warn("influence: " + from.Label + "'s balances moved to " + into.Label + " as they were (" + Cap(moved) + ") after the merge step failed - see the error above");
            return Cap(moved);
        }

        /// <summary>Round IN1 (review): everything community cs holds - its entries' balances and its pool (the console, the disband's counts).</summary>
        internal static int Total(CommunityState cs)
        {
            if (cs == null) return 0;
            long t = cs.InfluencePool;
            foreach (Entry e in cs.Influence.Values) t += e.Balance;
            return Cap(t);
        }

        /// <summary>
        /// Round db1's Disband where its players lose their community (PerPlayer/PerParty, Shared mode's community 0 reset in place), once
        /// nothing can stop it (after the stockpile is lost): every balance of community cs is lost with it (the user's decision 3), its pool
        /// too. Each player online who had some is told how much (scIn1Lost; scIn1LostShared names the shared pool to its players online), a
        /// leaver whose entry stayed with it included. One log line with every amount. Runs with Influence off too. Returns the total lost.
        /// Round IN1 (review): the balances go to 0 here, but the entries and their grant flags stay until the record itself goes (Retire or
        /// ResetZero) - a disband that fails before that leaves a community whose players are never granted twice. Shared mode's extra
        /// communities never come here: their balances fold into community 0 (MergeInto).
        /// </summary>
        internal static int OnDisbanded(CommunityState cs, List<string> pids, string whose)
        {
            if (cs == null) return 0;
            KeepGrantFlags(cs);         // round IN3: its players stay granted in this world (no grant when they found or join again)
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
                    EntityPlayer p = pid.Length == 0 ? LocalWithNoId() : ScPlayers.ById(pid);       // round IN1 (review): the host with no id too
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
                    // round IN1 (re-check): DisbandPlayers never lists the host with no platform id (the empty id): told here when they are of it
                    EntityPlayer host = LocalWithNoId();
                    if (host != null && ScPlayers.CommunityOf(host) == cs.Id)
                    {
                        Note("", cs, -pool, 0, "lost: the community was disbanded (the shared pool)", true);
                        ScCommunity.TellKey(host, "scIn1LostShared", "", pool, whose ?? "");
                    }
                }
                if (lost > 0 || cs.Influence.Count > 0)
                    ScLog.Out("influence: " + cs.Label + " disbanded - " + Cap(lost) + " Influence lost with it" + (parts.Count > 0 ? " (" + string.Join(", ", parts.ToArray()) + ")" : "")
                              + "; its " + cs.Influence.Count + " entr" + (cs.Influence.Count == 1 ? "y goes" : "ies go") + " with the record (the grant flags too)");
            }
            catch (Exception e) { ScLog.Once("in1-disband", e); }
            foreach (Entry e in cs.Influence.Values) e.Balance = 0;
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
            ScInfluenceEarn.OnRegistryLoaded();      // round IN2: who played today and the daily cap's counts start over with the session
            ScInfluenceKills.OnRegistryLoaded();     // round IN5: no queued kill, tell or credited victim carries into a new session
            try
            {
                // round IN3: the world record of who was granted takes every grant flag of every community (a save from before IN3: its
                // granted players count as granted - the user's decision), before anything can grant
                int migrated = 0;
                foreach (CommunityState cs in ScCommunities.All) migrated += KeepGrantFlags(cs);
                if (migrated > 0)
                    ScLog.Out("influence: " + migrated + " player(s) with a starting grant on record in a community count as granted in this world (the grant is once per player per world now)");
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
        /// (after MP7 made their record). Saves when anything changed. local: this machine's own player (the only one the empty id may be).
        /// </summary>
        internal static void OnPlayerSpawned(string pid, bool local)
        {
            try
            {
                if (!ServerReady || !On || pid == null) return;
                // round IN1 (review): a remote spawn whose id did not resolve (a null InternalId) is never the host's empty id
                if (pid.Length == 0 && !local) { ScLog.Once("in1-spawn-noid", "influence: a player spawned with no platform id resolved - no starting grant for them (the empty id is the host's own)"); return; }
                if (!IdOk(pid, "the spawn")) return;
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
        /// sc influence &lt;player&gt; add|set: the admin changes the player's balance in cs. A player of cs: what they spend from (the pool
        /// while it is on), their starting grant settled first (so a set is final). Round IN1 (review): a player NOT in cs (sc community use
        /// named another community): their kept entry there changes directly - no grant, never the pool, so they never join its split - and
        /// with no entry there it is refused. add: a negative n is refused when the balance cannot cover it (the floor; set 0 takes all);
        /// long math, so no n overflows, and a result past MaxBalance is capped (logged). Logs, notes, saves. Works with Influence off too (it
        /// says so). Returns the console's line.
        /// </summary>
        internal static string AdminChange(CommunityState cs, string pid, bool set, long n)
        {
            if (cs == null || pid == null) return "no such community";
            if (!ScRegistry.Loaded) return "the community data is not loaded here";
            if (!IdOk(pid, "the console")) return "refused: an empty platform id is only this machine's own player";
            if (set && n < 0) return "refused: a balance is never below 0 (set 0 empties it)";
            if (n > 1000L * MaxBalance || n < -1000L * MaxBalance) return "refused: " + n + " is far beyond any balance (at most " + MaxBalance + ")";
            bool member = Locate(pid, false) == cs;
            Entry kept = member ? null : EntryOf(cs, pid, false);
            if (!member && kept == null)
                return "refused: " + Who(pid) + " is not in " + cs.Label + " and has no balance kept there - nothing to change (sc community use none: the community they are in)";
            if (member && Prepare(cs, pid)) ScRegistry.SaveAtomic();
            long before = member ? BalanceOf(cs, pid) : kept.Balance;
            long target = set ? n : before + n;
            if (target < 0)
                return "refused: " + Who(pid) + " holds " + before + (member && cs.InfluencePoolOn ? " (the shared pool)" : "") + " - taking " + (-n) + " would go " + (-target)
                       + " below 0 (the floor). sc influence <player> set 0 empties it";
            int to = Clamp(target, cs, member && cs.InfluencePoolOn ? null : pid);
            int delta = (int)(to - before);
            if (!member)
            {
                kept.Balance = to;
                Note(pid, cs, delta, to, ReasonAdmin + " (kept entry: not in it)", false);
                ScLog.Out("influence: " + Who(pid) + " " + (delta >= 0 ? "+" : "") + delta + " (" + ReasonAdmin + ") on their entry kept in " + cs.Label + " (not in it now) - now " + to);
            }
            else if (delta > 0) Credit(cs, pid, delta, ReasonAdmin);
            else if (delta < 0) Debit(cs, pid, -delta, ReasonAdmin);
            else EntryOf(cs, pid, true);
            ScRegistry.SaveAtomic();
            return Who(pid) + ": " + before + " -> " + (member ? BalanceOf(cs, pid) : kept.Balance) + " in " + cs.Label
                   + (!member ? " (their entry kept there: they are not in it now, so no starting grant and no shared pool)"
                      : cs.InfluencePoolOn ? " (the shared pool: every player of it spends from it)" : "")
                   + (On ? "" : " - note: Influence is off (Influence false): nothing is granted, earned or charged until it is on");
        }

        /// <summary>
        /// Round IN1 (review): "sc influence"'s words - list (none, or "list" alone), log [player] ("log" first), show &lt;player&gt;, or change
        /// &lt;player&gt; add|set &lt;n&gt; (the last two words; n read invariantly, as a long). "player" first takes every word after it as the
        /// player's (sc influence player log addresses a player named log). False: no player named where one is needed (usage).
        /// </summary>
        internal static bool ParseCommand(List<string> p, out string verb, out string player, out bool set, out long n)
        {
            verb = "list"; player = ""; set = false; n = 0;
            if (p == null || p.Count <= 1) return true;
            string first = p[1].ToLowerInvariant();
            if (first == "list" && p.Count == 2) return true;
            if (first == "log")
            {
                verb = "log";
                player = string.Join(" ", p.GetRange(2, p.Count - 2).ToArray()).Trim();
                return true;
            }
            int start = first == "player" ? 2 : 1;
            int words = p.Count - start;
            long v;
            bool change = words >= 3 && long.TryParse(p[p.Count - 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out v)
                          && (p[p.Count - 2].Equals("add", StringComparison.OrdinalIgnoreCase) || p[p.Count - 2].Equals("set", StringComparison.OrdinalIgnoreCase));
            if (change)
            {
                long.TryParse(p[p.Count - 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out n);
                set = p[p.Count - 2].Equals("set", StringComparison.OrdinalIgnoreCase);
            }
            player = words > 0 ? string.Join(" ", p.GetRange(start, words - (change ? 2 : 0)).ToArray()).Trim() : "";
            verb = change ? "change" : "show";
            return player.Length > 0;
        }

        /// <summary>
        /// Round IN1 (review): the player "sc influence" names. In order - nothing: the sender (this machine's own player with no id: the empty
        /// id); an entity id online; an exact name online, then this machine's own player's with no id, then a player's with an entry (an exact
        /// match always beats a part of a name); a platform id the server knows (KnownId: never a mistyped one); else the only player online or
        /// with an entry whose name contains it.
        /// </summary>
        internal static bool FindPlayer(string arg, EntityPlayer sender, out string pid, out string who)
        {
            pid = ""; who = "";
            arg = (arg ?? "").Trim();
            EntityPlayer local = LocalWithNoId();
            if (arg.Length == 0)
            {
                if (sender == null) return false;
                pid = ScPlayers.IdOf(sender);
                who = sender.PlayerDisplayName ?? "";
                return pid.Length > 0 || ReferenceEquals(sender, local);
            }
            int eid;
            if (int.TryParse(arg, NumberStyles.Integer, CultureInfo.InvariantCulture, out eid))
            {
                EntityPlayer byId = ScPlayers.ByEntity(eid);
                if (byId != null && (ScPlayers.IdOf(byId).Length > 0 || ReferenceEquals(byId, local))) { pid = ScPlayers.IdOf(byId); who = byId.PlayerDisplayName ?? ""; return true; }
            }
            foreach (EntityPlayer pl in ScPlayers.All)
            {
                if (pl == null || !string.Equals(pl.PlayerDisplayName, arg, StringComparison.OrdinalIgnoreCase)) continue;
                string id = ScPlayers.IdOf(pl);
                if (id.Length > 0 || ReferenceEquals(pl, local)) { pid = id; who = pl.PlayerDisplayName; return true; }
            }
            var entryIds = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (CommunityState cs in ScCommunities.All)
                foreach (string id in cs.Influence.Keys)
                    if (id.Length > 0 && seen.Add(id)) entryIds.Add(id);
            entryIds.Sort(StringComparer.Ordinal);
            foreach (string id in entryIds)
                if (string.Equals(id, arg, StringComparison.Ordinal) || string.Equals(ScMembership.NameOf(id), arg, StringComparison.OrdinalIgnoreCase)) { pid = id; who = ScMembership.NameOf(id); return true; }
            // round IN1 (re-check): a typed platform id is keyed by its canonical form (the parsed identifier's CombinedString), never as typed;
            // one that does not parse counts only as an id the server already holds exactly (a key, so it can make no new one)
            string canon = arg.IndexOf('_') > 0 ? (CanonicalId(arg) ?? arg) : null;
            if (canon != null && KnownId(canon)) { pid = canon; who = ScMembership.NameOf(canon); return true; }
            string partial = null, partialName = null;
            int partials = 0;
            var counted = new HashSet<string>(StringComparer.Ordinal);
            foreach (EntityPlayer pl in ScPlayers.All)
            {
                if (pl == null || pl.PlayerDisplayName == null || pl.PlayerDisplayName.IndexOf(arg, StringComparison.OrdinalIgnoreCase) < 0) continue;
                string id = ScPlayers.IdOf(pl);
                if ((id.Length == 0 && !ReferenceEquals(pl, local)) || !counted.Add(id)) continue;
                partial = id; partialName = pl.PlayerDisplayName; partials++;
            }
            foreach (string id in entryIds)
            {
                string nm = ScMembership.NameOf(id);
                if (nm.IndexOf(arg, StringComparison.OrdinalIgnoreCase) < 0 || !counted.Add(id)) continue;
                partial = id; partialName = nm; partials++;
            }
            if (partials == 1) { pid = partial; who = partialName; return true; }
            return false;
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
                // round IN3: once per player per world - a player granted before (elsewhere, or in a community gone since) is not due
                lines.Add("  " + Who(pid) + ": no entry yet" + (!On || !ScMembership.IsFounded(cs) ? ""
                          : WorldGranted(pid) ? " - their starting grant was given in this world before (once per world)"
                          : " - the starting grant is due (their next spawn or change)"));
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
            bool due = cur != null && On && ScMembership.IsFounded(cur) && (ce == null || !ce.Granted) && !WorldGranted(pid);    // round IN3: once per world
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
            return (On ? "on" : "OFF (Influence false)") + ", starting grant " + ScConfig.InfluenceStart + " (once per player per world: "
                   + ScRegistry.WorldState.InfluenceGranted.Count + " granted so far)"           // round IN3
                   + ", " + (ScConfig.InfluenceShared ? "one shared pool per community (InfluenceShared)" : "per player (InfluenceShared false)")
                   + ", " + ScInfluenceSpend.CostsText();                                          // round IN3: what the spends cost
        }

        // ------------------------------------------------------------------ the save ----

        /// <summary>
        /// [community] inflpool=N (while its pool is on), round IN2 (review): inflpaid=N (the last stipend day paid, once one was), and infl=&lt;platform id&gt;:&lt;balance&gt;[:g] - one line per entry with a balance or a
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
            // round IN2 (review): the last day whose stipend was paid (never before one was): a restart never pays that day twice
            if (cs.InfluencePaidDay >= 0) sb.AppendLine("inflpaid=" + cs.InfluencePaidDay.ToString(CultureInfo.InvariantCulture));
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
            if (key != "infl" && key != "inflpool" && key != "inflpaid") return false;      // round IN2 (review): inflpaid
            CommunityState cs = c != null ? ScCommunities.ById(c.Id) : null;
            if (cs == null) return true;
            val = (val ?? "").Trim();
            int n;
            if (key == "inflpaid")
            {
                // round IN2 (review): the last stipend day paid (ScInfluenceEarn); an older build ignores the key and drops it at its next save
                if (!int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) || n < 0) { ScLog.Warn("registry: skipped an Influence line it cannot read: inflpaid=" + val); return true; }
                cs.InfluencePaidDay = n;
                return true;
            }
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

        internal static string Esc(string s)       // round IN3 (review M1): internal (ScInfluenceSpend's callpaid= escapes its payer the same way)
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

        internal static string Unesc(string s)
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
            ScInfluenceView.Touch();                // round IN4 (review m2): the host's own view reads it again now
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
        internal static string Who(string pid)      // round IN2: internal (ScInfluenceEarn's log lines)
        {
            if (string.IsNullOrEmpty(pid)) return "the host (no platform id)";
            string n = ScMembership.NameOf(pid);
            return string.IsNullOrEmpty(n) || n == pid ? pid : n + " (" + pid + ")";
        }

        private static string Clean(string s) { return (s ?? "").Replace("\r", "").Replace("\n", " ").Trim(); }
    }
}
