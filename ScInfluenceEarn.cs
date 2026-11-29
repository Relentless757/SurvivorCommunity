using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    // round IN2, 2026-11-29: Influence earnings - the moments a player earns Influence (or, robbing an enclave, loses it), on top of
    // round IN1's balances (ScInfluence). The Influence plan's section 3b holds the numbers and the user's IN2 decisions (its section 7)
    // are the spec:
    // - Deposit (stock.deposit, after CreditDeposit): InfluenceDeposit (3) a unit, InfluenceDepositValuable (4) for Meds, Ammo and
    //   Luxury, to the depositor.
    // - A finished enclave request (ScEncRequests.Close, Done): its standing gain (GainFor: 10-30; a gun's its own points) x
    //   InfluenceRequestPercent, to its acceptor (AcceptedBy; "" is the host's own player). A siege also pays each community player
    //   present at the fight (within twice EnclaveSiegeArriveRange of the enclave: where the fight is still theirs).
    // - A survivor's favor done (ScFavours.MarkDone, which takes the player now): InfluenceFavor (15) to the player who finished it.
    // - A runner's rescue (ScRadio.Rescued): InfluenceRescue (20) to each community player at the call.
    // - An outpost held against an attack (ScOutpostRisk.Won): InfluenceOutpostHeld (20) to each community player at the fight.
    // - The home held (ScBaseAttack.Held): InfluenceBaseHeld (20) to each community player within BaseAttackLeaveRange.
    // - A contested outpost cleared again (ScOutposts.Retake): InfluenceOutpostRetaken (10) to the clearer - the living community
    //   player nearest its building, within the outpost fight's reach (twice RescueTriggerRange of the footprint).
    // - The daily stipend (ScDaily.Run, after ScMorale.Daily): InfluenceStipend (5) at morale InfluenceStipendMorale (60)+, or
    //   InfluenceStipendHigh (10) at HighMoraleThreshold (75)+, to each player of the community seen online on the day that ended;
    //   none below 60, with no members, or on a personal record.
    // - Threatening an enclave (ScEnclavePeople.Threaten): InfluenceThreat (25) taken from the threatener (Penalize: never below 0).
    // - Survivor Origins (the user's decision 11): every earn x (1 + InfluenceLeadership (0.05) x the earning player's own Leadership
    //   level), rounded; the level is read from their own $soLeadXpMult (ScLeadership.LevelOf). No SO: level 0, x1.
    // - InfluenceDailyCap (decision 20; 0 = no cap, the default): the most one player earns in a game day, every earn together; what
    //   goes past it is dropped and logged, and they are told.
    // - Who played today (for the stipend): each community's players online, by platform id, per world day (the ticker's pass,
    //   NoteOnline). Session only, never saved, like the cap's counts.
    // - Tells: one per player per action, by localization key (ScCommunity.TellKey: each in their own language), the amount always
    //   {0}. Balances still never reach a client (protocol 12); IN4 adds the UI.
    // - Personal records (decision 4): a player with no community earns from favors and requests into their own relations (Earn finds
    //   their record); the other earns need a community, and so happen only to players in one.
    // Every earn goes through ScInfluence's EntityPlayer overloads (Pay). The one exception is a player who is not online at the moment
    // they are paid - the stipend for one who played that day and logged off before the rollover, a request's acceptor who is away:
    // PayOffline pays them by their platform id, which is never the empty id (that is only this machine's own player with no id, who is
    // online whenever the server ticks); it refuses one anyway. Server, main thread.

    /// <summary>Round IN2: Influence earnings - the earn moments' rules, the Leadership bonus, the daily cap, who played today (see the file's top).</summary>
    public static class ScInfluenceEarn
    {
        // ---- the tells (Config/Localization.csv): {0} is always the amount, the rest follow ----
        public const string TellDeposit = "scIn2Deposit", TellDepositOne = "scIn2DepositOne", TellRequest = "scIn2Request", TellSiege = "scIn2Siege",
                            TellFavor = "scIn2Favor", TellRescue = "scIn2Rescue", TellOutpostHeld = "scIn2OutpostHeld", TellBaseHeld = "scIn2BaseHeld",
                            TellRetaken = "scIn2Retaken", TellStipend = "scIn2Stipend", TellThreat = "scIn2Threat", TellCapped = "scIn2Capped";

        /// <summary>Days of "who played" kept per community (the stipend reads yesterday's; a world day going back drops the later ones).</summary>
        private const int SeenDaysKept = 3;

        /// <summary>The server, its registry loaded, Influence on.</summary>
        private static bool Ready
        {
            get { return ScCommunity.IsHost && ScRegistry.Loaded && ScInfluence.On; }
        }

        // ------------------------------------------------------------------ the numbers ----

        /// <summary>The Leadership bonus: amount x (1 + InfluenceLeadership x level), rounded half away from zero (0-100 levels). 0 for amount 0 or less.</summary>
        internal static int Scaled(int amount, int level)
        {
            if (amount <= 0) return 0;
            double f = 1.0 + Math.Max(0.0, ScConfig.InfluenceLeadership) * Mathf.Clamp(level, 0, 100);
            double v = Math.Round(amount * f, MidpointRounding.AwayFromZero);
            return v >= ScInfluence.MaxBalance ? ScInfluence.MaxBalance : (int)v;
        }

        /// <summary>A deposit's earn before the bonus: InfluenceDeposit a unit, InfluenceDepositValuable for Meds, Ammo and Luxury.</summary>
        internal static int DepositBase(int[] counts)
        {
            if (counts == null) return 0;
            long sum = 0;
            for (int i = 0; i < counts.Length && i < ScNames.ResourceCount; i++)
            {
                if (counts[i] <= 0) continue;
                sum += (long)counts[i] * Math.Max(0, PerUnit((Resource)i));
            }
            return sum >= ScInfluence.MaxBalance ? ScInfluence.MaxBalance : (int)sum;
        }

        /// <summary>One deposited unit's earn: InfluenceDepositValuable for Meds, Ammo and Luxury, else InfluenceDeposit.</summary>
        internal static int PerUnit(Resource r)
        {
            return r == Resource.Meds || r == Resource.Ammo || r == Resource.Luxury ? ScConfig.InfluenceDepositValuable : ScConfig.InfluenceDeposit;
        }

        /// <summary>A finished request's earn before the bonus: its standing gain x InfluenceRequestPercent / 100 (rounded down).</summary>
        internal static int RequestBase(int gain)
        {
            if (gain <= 0) return 0;
            long v = (long)gain * Math.Max(0, ScConfig.InfluenceRequestPercent) / 100;
            return v >= ScInfluence.MaxBalance ? ScInfluence.MaxBalance : (int)v;
        }

        /// <summary>
        /// The day's stipend for one player: none with no members; InfluenceStipendHigh at HighMoraleThreshold or more; InfluenceStipend
        /// at InfluenceStipendMorale or more; else none.
        /// </summary>
        internal static int StipendFor(int morale, int members)
        {
            if (members <= 0) return 0;
            if (morale >= ScConfig.HighMoraleThreshold) return Math.Max(0, ScConfig.InfluenceStipendHigh);
            if (morale >= ScConfig.InfluenceStipendMorale) return Math.Max(0, ScConfig.InfluenceStipend);
            return 0;
        }

        // ------------------------------------------------------------------ the daily cap (session only) ----

        private static int capDay = int.MinValue;
        /// <summary>What each player (platform id) earned on capDay - every earn together. Never saved: a restart starts the day's count over.</summary>
        private static readonly Dictionary<string, int> earnedToday = new Dictionary<string, int>(StringComparer.Ordinal);

        private static void RollCap(int day)
        {
            if (day == capDay) return;
            earnedToday.Clear();
            capDay = day;
        }

        /// <summary>What the player may still earn on world day 'day' (int.MaxValue with no cap).</summary>
        internal static int CapRoom(string key, int day)
        {
            int cap = ScConfig.InfluenceDailyCap;
            if (cap <= 0) return int.MaxValue;
            RollCap(day);
            int had;
            earnedToday.TryGetValue(key ?? "", out had);
            return Math.Max(0, cap - had);
        }

        /// <summary>The player earned amount on world day 'day' (counted while a cap is set).</summary>
        internal static void CapRecord(string key, int day, int amount)
        {
            if (ScConfig.InfluenceDailyCap <= 0 || amount <= 0) return;
            RollCap(day);
            int had;
            earnedToday.TryGetValue(key ?? "", out had);
            earnedToday[key ?? ""] = (int)Math.Min(int.MaxValue, (long)had + amount);
        }

        /// <summary>What the player earned on world day 'day' as the cap counts it (0 with no cap set).</summary>
        internal static int EarnedOn(string key, int day)
        {
            if (day != capDay) return 0;
            int had;
            return earnedToday.TryGetValue(key ?? "", out had) ? had : 0;
        }

        // ------------------------------------------------------------------ who played today (session only) ----

        private sealed class Seen
        {
            /// <summary>World day -> the platform ids of this community's players seen online that day.</summary>
            public readonly Dictionary<int, HashSet<string>> Days = new Dictionary<int, HashSet<string>>();
            /// <summary>The days whose stipend was paid (once each, "sc day" included).</summary>
            public readonly HashSet<int> Paid = new HashSet<int>();
            public int Last = int.MinValue;
        }

        private static readonly Dictionary<int, Seen> seen = new Dictionary<int, Seen>();

        /// <summary>A new session (ScMembership.OnRegistryLoaded, through ScInfluence.OnRegistryLoaded): nobody seen yet, no cap counted.</summary>
        internal static void OnRegistryLoaded()
        {
            seen.Clear();
            earnedToday.Clear();
            capDay = int.MinValue;
        }

        /// <summary>
        /// The ticker, at the top of each community's pass (ScTicker.TickCommunity, in its scope): its players online now are seen on
        /// world day 'day'. A client whose platform id did not resolve is skipped (never the host's empty id).
        /// </summary>
        internal static void NoteOnline(int cid, int day)
        {
            try
            {
                if (!Ready) return;
                List<EntityPlayer> mine = ScPlayers.Community(cid);
                for (int i = 0; i < mine.Count; i++)
                {
                    EntityPlayer p = mine[i];
                    if (p == null) continue;
                    string id = ScPlayers.IdOf(p);
                    if (id.Length == 0 && !(p is EntityPlayerLocal)) continue;
                    NoteSeen(cid, id, day);
                }
            }
            catch (Exception e) { ScLog.Once("in2-seen", e); }
        }

        /// <summary>One player (platform id) seen online in community cid on world day 'day'. A day earlier than the last one noted (the world day went back) drops what was noted after it.</summary>
        internal static void NoteSeen(int cid, string pid, int day)
        {
            if (pid == null) return;
            Seen s;
            if (!seen.TryGetValue(cid, out s)) seen[cid] = s = new Seen();
            if (day < s.Last)
            {
                foreach (int d in new List<int>(s.Days.Keys)) if (d > day) s.Days.Remove(d);
                s.Paid.RemoveWhere(d => d > day);
            }
            s.Last = day;
            HashSet<string> set;
            if (!s.Days.TryGetValue(day, out set))
            {
                s.Days[day] = set = new HashSet<string>(StringComparer.Ordinal);
                foreach (int d in new List<int>(s.Days.Keys)) if (d < day - SeenDaysKept) s.Days.Remove(d);
                s.Paid.RemoveWhere(d => d < day - SeenDaysKept);
            }
            set.Add(pid);
        }

        /// <summary>The platform ids seen online in community cid on world day 'day', sorted (empty when none).</summary>
        internal static List<string> SeenOn(int cid, int day)
        {
            var l = new List<string>();
            Seen s;
            HashSet<string> set;
            if (seen.TryGetValue(cid, out s) && s.Days.TryGetValue(day, out set)) l.AddRange(set);
            l.Sort(StringComparer.Ordinal);
            return l;
        }

        // ------------------------------------------------------------------ paying ----

        /// <summary>
        /// Pays player p (online) baseAmount for reason: their own Leadership bonus (Scaled), the daily cap (what goes past it is dropped
        /// and logged), ScInfluence.Earn - their community, or their personal record - then one tell, tellKey ({0} the amount, then args;
        /// null: none), and the cap's tell when it cut. Returns what was earned (0: nothing - Influence off, not the server, no community,
        /// the cap reached).
        /// </summary>
        internal static int Pay(EntityPlayer p, int baseAmount, string reason, string tellKey, params object[] args)
        {
            try
            {
                if (p == null || baseAmount <= 0 || !Ready) return 0;
                string key = ScPlayers.IdOf(p);
                // a client whose platform id did not resolve: Earn refuses them (never the host's empty id) - nor may they touch its cap count
                if (key.Length == 0 && !(p is EntityPlayerLocal)) { ScLog.Once("in2-pay-noid-" + p.entityId, "influence: an earn (" + reason + ") for entity " + p.entityId + " refused - no platform id resolved for them"); return 0; }
                int level = ScLeadership.LevelOf(p);
                int scaled = Scaled(baseAmount, level);
                int day = ScCommunity.Today;
                int give = Math.Min(scaled, CapRoom(key, day));
                string why = reason + LeadershipNote(baseAmount, scaled, level);
                if (give <= 0)
                {
                    ScLog.Out("influence: " + ScInfluence.Who(key) + " would earn +" + scaled + " (" + why + ") - past today's cap of " + ScConfig.InfluenceDailyCap + ", nothing earned");
                    ScCommunity.TellKey(p, TellCapped, "", ScConfig.InfluenceDailyCap, scaled);
                    return 0;
                }
                if (give < scaled) why += " (" + (scaled - give) + " more past today's cap of " + ScConfig.InfluenceDailyCap + " dropped)";
                if (!ScInfluence.Earn(p, give, why)) return 0;
                CapRecord(key, day, give);
                if (tellKey != null) ScCommunity.TellKey(p, tellKey, "", TellArgs(give, args));
                if (give < scaled) ScCommunity.TellKey(p, TellCapped, "", ScConfig.InfluenceDailyCap, scaled - give);
                return give;
            }
            catch (Exception e)
            {
                ScLog.Once("in2-pay", e);
                return 0;
            }
        }

        /// <summary>
        /// Pays a player who is not online, by their platform id (never empty: refused, logged once): no Leadership bonus (no entity to
        /// read it from; logged), the daily cap, ScInfluence.Earn by id. No tell (they are not here to read it). Returns what was earned.
        /// </summary>
        internal static int PayOffline(string pid, int baseAmount, string reason)
        {
            try
            {
                if (baseAmount <= 0 || !Ready) return 0;
                if (string.IsNullOrEmpty(pid)) { ScLog.Once("in2-offline-noid", "influence: an earn for a player offline with no platform id refused (" + reason + ")"); return 0; }
                int day = ScCommunity.Today;
                int give = Math.Min(baseAmount, CapRoom(pid, day));
                string why = reason + " (offline: no Leadership bonus read)";
                if (give <= 0)
                {
                    ScLog.Out("influence: " + ScInfluence.Who(pid) + " would earn +" + baseAmount + " (" + why + ") - past today's cap of " + ScConfig.InfluenceDailyCap + ", nothing earned");
                    return 0;
                }
                if (give < baseAmount) why += " (" + (baseAmount - give) + " more past today's cap of " + ScConfig.InfluenceDailyCap + " dropped)";
                if (!ScInfluence.Earn(pid, give, why)) return 0;
                CapRecord(pid, day, give);
                return give;
            }
            catch (Exception e)
            {
                ScLog.Once("in2-pay-offline", e);
                return 0;
            }
        }

        /// <summary>Pay for each player of 'to' once (a player listed twice is paid once). Returns how many earned.</summary>
        internal static int PayEach(List<EntityPlayer> to, int baseAmount, string reason, string tellKey, params object[] args)
        {
            if (to == null || to.Count == 0 || baseAmount <= 0 || !Ready) return 0;
            int n = 0;
            var done = new HashSet<int>();
            EntityPlayer[] list = to.ToArray();        // copied: a tell can re-enter code that reuses a players list
            for (int i = 0; i < list.Length; i++)
            {
                EntityPlayer p = list[i];
                if (p == null || !done.Add(p.entityId)) continue;
                if (Pay(p, baseAmount, reason, tellKey, args) > 0) n++;
            }
            return n;
        }

        private static object[] TellArgs(int amount, object[] rest)
        {
            int n = rest != null ? rest.Length : 0;
            var a = new object[n + 1];
            a[0] = amount;
            for (int i = 0; i < n; i++) a[i + 1] = rest[i];
            return a;
        }

        private static string LeadershipNote(int baseAmount, int scaled, int level)
        {
            if (level <= 0 || scaled == baseAmount) return "";
            return " (Leadership " + level + ": " + baseAmount + " x" + (1.0 + ScConfig.InfluenceLeadership * level).ToString("0.##", CultureInfo.InvariantCulture) + ")";
        }

        /// <summary>A resource count line for the log, in English ("2 food, 4 meds").</summary>
        private static string CountsText(int[] counts)
        {
            var sb = new StringBuilder();
            for (int i = 0; counts != null && i < counts.Length && i < ScNames.ResourceCount; i++)
            {
                if (counts[i] <= 0) continue;
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(counts[i]).Append(' ').Append(ScNames.Key((Resource)i));
            }
            return sb.Length > 0 ? sb.ToString() : "nothing";
        }

        // ------------------------------------------------------------------ the earns ----

        /// <summary>stock.deposit, after CreditDeposit (the sender's community's scope): the depositor earns for each unit that went in.</summary>
        internal static void Deposit(EntityPlayer sender, int[] counts, int moved)
        {
            try
            {
                int b = DepositBase(counts);
                if (b <= 0 || sender == null) return;
                Pay(sender, b, "deposited " + moved + " bundle(s): " + CountsText(counts), moved == 1 ? TellDepositOne : TellDeposit, moved);
            }
            catch (Exception e) { ScLog.Once("in2-deposit", e); }
        }

        /// <summary>
        /// ScEncRequests.Close, a request Done (its community's scope): its standing gain (RequestBase) to the acceptor - online, through
        /// Pay; away, by their platform id - when they are still of the community it belongs to (a leaver carries nothing into another).
        /// A siege also pays each community player present (within twice EnclaveSiegeArriveRange of the enclave), the acceptor once.
        /// </summary>
        internal static void RequestDone(EnclaveRequest r, Enclave e, int gain)
        {
            try
            {
                if (r == null || !Ready) return;
                int amount = RequestBase(gain);
                if (amount <= 0) return;
                int cid = ScRegistry.CurrentId;
                string name = e != null ? e.Name ?? "" : "";
                string why = "enclave request #" + r.Id + (name.Length > 0 ? " for " + name : "") + " done";
                string acc = r.AcceptedBy ?? "";
                // "" is the host's own player (a save from before MP4 too): their entity, whatever platform id they have
                EntityPlayer acceptor = acc.Length == 0 ? (EntityPlayer)ScCommunity.LocalPlayer : ScPlayers.ById(acc);
                if (acceptor != null)
                {
                    if (ScPlayers.InCommunity(acceptor, cid)) Pay(acceptor, amount, why, TellRequest, name);
                    else ScLog.Out("influence: " + why + " - its acceptor " + ScInfluence.Who(ScPlayers.IdOf(acceptor)) + " is not of " + ScRegistry.Current.Label + " now: not paid");
                }
                else if (acc.Length > 0)
                {
                    if (ScPlayers.CommunityOfId(acc) == cid) PayOffline(acc, amount, why);
                    else ScLog.Out("influence: " + why + " - its acceptor " + ScInfluence.Who(acc) + " is not of " + ScRegistry.Current.Label + " now: not paid");
                }
                else ScLog.Out("influence: " + why + " - the host's own player accepted it and there is none here (a dedicated server): not paid");
                if (r.Kind != EnclaveRequest.KindSiege || e == null) return;
                float range = ScConfig.EnclaveSiegeArriveRange * 2f;
                var present = new List<EntityPlayer>();
                List<EntityPlayer> mine = ScPlayers.Community(cid);
                for (int i = 0; i < mine.Count; i++)
                {
                    EntityPlayer p = mine[i];
                    if (p == null || ReferenceEquals(p, acceptor)) continue;
                    if (e.DistanceXZ(p.position.x, p.position.z) <= range) present.Add(p);
                }
                PayEach(present, amount, "helped hold the siege at " + name, TellSiege, name);
            }
            catch (Exception ex) { ScLog.Once("in2-request", ex); }
        }

        /// <summary>ScFavours.MarkDone, the favor just done: InfluenceFavor to the player who finished it (their community, or their own relations: decision 4).</summary>
        internal static void FavorDone(EntityPlayer by, Prospect p)
        {
            try
            {
                if (p == null || !Ready || ScConfig.InfluenceFavor <= 0) return;
                if (by == null) { ScLog.Once("in2-favor-nobody", "influence: a favor was marked done with no player named - nobody paid (" + p.Name + ")"); return; }
                Pay(by, ScConfig.InfluenceFavor, "favor for " + p.Name + " done", TellFavor, p.Name ?? "");
            }
            catch (Exception e) { ScLog.Once("in2-favor", e); }
        }

        /// <summary>ScRadio.Rescued: InfluenceRescue to each community player at the call (the list the rescue's tells went to).</summary>
        internal static void Rescue(List<EntityPlayer> at, string memberName)
        {
            try
            {
                if (ScConfig.InfluenceRescue <= 0) return;
                PayEach(at, ScConfig.InfluenceRescue, "rescued " + memberName, TellRescue, memberName ?? "");
            }
            catch (Exception e) { ScLog.Once("in2-rescue", e); }
        }

        /// <summary>ScOutpostRisk.Won: InfluenceOutpostHeld to each community player at the fight (the list its tells go to).</summary>
        internal static void OutpostHeld(List<EntityPlayer> at, string outpostName)
        {
            try
            {
                if (ScConfig.InfluenceOutpostHeld <= 0) return;
                PayEach(at, ScConfig.InfluenceOutpostHeld, "held outpost " + outpostName + " against an attack", TellOutpostHeld, outpostName ?? "");
            }
            catch (Exception e) { ScLog.Once("in2-outpost-held", e); }
        }

        /// <summary>ScBaseAttack.Held: InfluenceBaseHeld to each community player within BaseAttackLeaveRange (the list Leadership's event goes to).</summary>
        internal static void BaseHeld(List<EntityPlayer> at)
        {
            try
            {
                if (ScConfig.InfluenceBaseHeld <= 0) return;
                PayEach(at, ScConfig.InfluenceBaseHeld, "held the home against an attack", TellBaseHeld);
            }
            catch (Exception e) { ScLog.Once("in2-base-held", e); }
        }

        /// <summary>
        /// ScOutposts.Retake, a contested outpost that reads clear again (its building has sleeper volumes): InfluenceOutpostRetaken to
        /// the clearer - the living community player nearest its building, within twice RescueTriggerRange of the footprint (the outpost
        /// fight's reach). Nobody that near (cleared from afar, or found clear at the rollover): nobody is paid, logged.
        /// </summary>
        internal static void OutpostRetaken(Outpost o)
        {
            try
            {
                if (o == null || !Ready || ScConfig.InfluenceOutpostRetaken <= 0) return;
                float best = ScConfig.RescueTriggerRange * 2f;
                EntityPlayer by = null;
                List<EntityPlayer> mine = ScPlayers.Community();
                for (int i = 0; i < mine.Count; i++)
                {
                    EntityPlayer p = mine[i];
                    if (p == null || p.IsDead()) continue;
                    float d = ScOutposts.DistanceToBox(o, p.position);
                    if (d <= best) { best = d; by = p; }
                }
                if (by == null)
                {
                    ScLog.Out("influence: outpost " + o.Id + " (" + o.Name + ") is ours again with no community player within " + (ScConfig.RescueTriggerRange * 2) + " m of it - nobody paid");
                    return;
                }
                Pay(by, ScConfig.InfluenceOutpostRetaken, "cleared outpost " + o.Name + " again", TellRetaken, o.Name ?? "");
            }
            catch (Exception e) { ScLog.Once("in2-retaken", e); }
        }

        /// <summary>ScDaily.Run, after ScMorale.Daily (the community's scope): the day's stipend (Stipend(day, worldDay) with the world's day).</summary>
        internal static void Stipend(int day)
        {
            World w = ScCommunity.World;
            Stipend(day, w != null ? GameUtils.WorldTimeToDays(w.worldTime) : int.MaxValue);
        }

        /// <summary>
        /// The stipend for rollover 'day' in the community in scope: StipendFor(its morale now, its members) to each player seen online on
        /// the day that ended (day - 1; "sc day" runs ahead of the world: the world's own day then), once per such day. A player online is
        /// paid through Pay (their bonus, a tell); one who logged off since, by platform id (PayOffline). A player seen that day who is no
        /// longer of the community gets nothing here. Never on a personal record (no members). One log line. Returns how many earned.
        /// </summary>
        internal static int Stipend(int day, int worldDay)
        {
            try
            {
                if (!Ready) return 0;
                CommunityState cs = ScRegistry.Current;
                if (cs == null || cs.Id < 0 || cs.Personal) return 0;
                int members = ScRegistry.Members.Count, morale = ScRegistry.Community.Morale;
                int amount = StipendFor(morale, members);
                int from = Math.Min(day - 1, worldDay);
                List<string> ids = SeenOn(cs.Id, from);
                if (amount <= 0)
                {
                    ScLog.Out("influence: no stipend in " + cs.Label + " for day " + from + " (morale " + morale + ", " + members + " member(s); it pays "
                              + ScConfig.InfluenceStipend + " from morale " + ScConfig.InfluenceStipendMorale + " and " + ScConfig.InfluenceStipendHigh + " from "
                              + ScConfig.HighMoraleThreshold + ", with members)");
                    return 0;
                }
                if (ids.Count == 0)
                {
                    ScLog.Out("influence: no stipend in " + cs.Label + " for day " + from + ": none of its players was seen online that day");
                    return 0;
                }
                Seen s = seen[cs.Id];
                if (!s.Paid.Add(from))
                {
                    ScLog.Out("influence: the stipend in " + cs.Label + " for day " + from + " was paid already (sc day)");
                    return 0;
                }
                string why = "stipend for day " + from + " (morale " + morale + ")";
                int paid = 0;
                var parts = new List<string>();
                foreach (string pid in ids)
                {
                    EntityPlayer p = pid.Length == 0 ? ScInfluence.LocalWithNoId() : ScPlayers.ById(pid);
                    int got;
                    if (p != null)
                    {
                        if (!ScPlayers.InCommunity(p, cs.Id)) { parts.Add(ScInfluence.Who(pid) + " 0 (not of it now)"); continue; }
                        got = Pay(p, amount, why, TellStipend, morale);
                    }
                    else if (pid.Length > 0)
                    {
                        if (ScPlayers.CommunityOfId(pid) != cs.Id) { parts.Add(ScInfluence.Who(pid) + " 0 (not of it now)"); continue; }
                        got = PayOffline(pid, amount, why);
                    }
                    else continue;          // the host with no platform id is never away while the server ticks
                    if (got > 0) paid++;
                    parts.Add(ScInfluence.Who(pid) + " " + got + (p == null ? " (offline)" : ""));
                }
                ScLog.Out("influence: the stipend in " + cs.Label + " for day " + from + " (morale " + morale + ", " + members + " member(s)): " + amount
                          + " each to the " + ids.Count + " player(s) seen that day - " + string.Join(", ", parts.ToArray()));
                return paid;
            }
            catch (Exception e)
            {
                ScLog.Once("in2-stipend", e);
                return 0;
            }
        }

        /// <summary>ScEnclavePeople.Threaten (the threatener's community's scope): InfluenceThreat taken from the threatener (Penalize: never below 0), told when anything was.</summary>
        internal static void Threat(EntityPlayer p, Enclave e)
        {
            try
            {
                if (p == null || !Ready || ScConfig.InfluenceThreat <= 0) return;
                string name = e != null ? e.Name ?? "" : "";
                int took = ScInfluence.Penalize(p, ScConfig.InfluenceThreat, "threatened " + (name.Length > 0 ? name : "an enclave"));
                if (took > 0) ScCommunity.TellKey(p, TellThreat, "ui_denied", took, name);
            }
            catch (Exception ex) { ScLog.Once("in2-threat", ex); }
        }
    }
}
