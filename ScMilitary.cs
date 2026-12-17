using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SurvivorCommunity
{
    /// <summary>Round MIL1: GRANITE's reputation bands (ScConfig.MilitaryBands: where each one begins).</summary>
    public enum MilBand { Unknown = 0, Recognized = 1, Trusted = 2, Honored = 3 }

    /// <summary>
    /// Round MIL1: one community's standing with GRANITE (Community.Mil) - the reputation, the freeze, the request clocks, the
    /// passive gains' daily count, the counters, and the aimed drops on their way (ScMilDrops). Saved as the [community] keys
    /// milrep=, milfreeze=, milclock=, milpass=, milstat= (to clients too) and milcall= (the server's only); an older build has
    /// no case for them (ParseCommunity has no default), so it ignores them and drops them at its next save. Round MILv:
    /// milcontact= (the server's only), GRANITE's first contact made.
    /// </summary>
    public sealed class ScMilState
    {
        /// <summary>0-100; -1: never set - ScConfig.MilitaryRepStart (a new community, and every save from before MIL1).</summary>
        public int Rep = -1;
        /// <summary>The world time a freeze ends (0: none).</summary>
        public ulong FreezeUntil;
        /// <summary>The next world time each request kind may be made ("res": supply drops). The standard drop keeps Community.RadioNextDrop (radiodrop=). Unknown kinds are kept.</summary>
        public readonly SortedDictionary<string, ulong> Clocks = new SortedDictionary<string, ulong>(StringComparer.Ordinal);
        /// <summary>The request clock's day the passive gains were last counted, and how much they gave that day (the cap's).</summary>
        public int PassDay = -1, PassGained;
        /// <summary>Counters for the console and the tab ("drops": aimed crates landed). Unknown counters are kept.</summary>
        public readonly SortedDictionary<string, int> Stats = new SortedDictionary<string, int>(StringComparer.Ordinal);
        /// <summary>The aimed drops called and not landed yet (ScMilDrops), oldest first. The server's only.</summary>
        public readonly List<ScMilCall> Calls = new List<ScMilCall>();
        /// <summary>
        /// Round MILv: GRANITE has spoken to this community (its first contact line went out: ScMilVoice), saved as milcontact=1
        /// (the server's only; an older build ignores it and drops it at its next save, so first contact may come once more).
        /// </summary>
        public bool Contact;
    }

    /// <summary>Round MIL1: one aimed drop on its way (ScMilDrops) - what, when, who called and paid, and the clock it set.</summary>
    public sealed class ScMilCall
    {
        /// <summary>ScMilDrops.KindStandard ("std", the clock radiodrop=) or KindSupplies ("res", milclock=res:).</summary>
        public string Kind = "";
        /// <summary>A supply drop's resource ((int)Resource); 0 for the standard drop.</summary>
        public int Pick;
        /// <summary>The world time it is due; from then the crate falls as soon as a spot near the caller is open.</summary>
        public ulong Due;
        /// <summary>The caller's platform id ("": this machine's own player when the platform gives none) - the crate comes to them, the charge goes back to them.</summary>
        public string Payer = "";
        /// <summary>The Influence charged (0: free) and the community it was charged in.</summary>
        public int Charge, ChargeCid = -1;
        /// <summary>The clock before the call set it, and what the call set it to: a refund puts it back while it still reads ClockSet.</summary>
        public ulong ClockBefore, ClockSet;
        /// <summary>Session only: the real time the search for a spot began (-1: not due yet this session).</summary>
        public float SearchSince = -1f;
    }

    /// <summary>
    /// Round MIL1 (the military design, sections 3.1-3.2, the user's answers 2026-12-16): GRANITE - a remnant airlift and support
    /// detachment off the map, the unit that flew the supply crates all along. Never hostile, never a trader, never a place to
    /// visit. Each community has its own reputation with them (Community.Mil, 0-100, start MilitaryRepStart - 0 for every save
    /// from before MIL1): Unknown, Recognized, Trusted and Honored from MilitaryBands (20, 50, 80). Recognized opens the aimed
    /// drops (ScMilDrops: the standard drop lands by the caller, a day sooner; seven supply drops); Trusted and Honored open what
    /// later rounds add (Honored: the standard drop two days sooner).
    /// Reputation moves through AddRep only (as ScEnclaves.AddStanding): clamped to 0-100, a ledger line, the community told
    /// (a band change with what it opens), logged, saved. MIL1's gains are passive (Passive): an infestation cleared with a
    /// community player near (+3), a raider band wiped out by or near one (+3), an enclave's siege won (+3), a base attack held
    /// (+2) - at most MilitaryPassiveCap (+6) a day of the request clock per community. There are no losses yet (the contracts
    /// and the soldiers come later); a freeze (the console's sc mil freeze) refuses every military request until it ends, the
    /// standard drop's plane too. Host only for every change; a client reads its copy (the snapshot's milrep= and the rest)
    /// and the radio view's hints (ScActionsMilitary).
    /// </summary>
    public static class ScMilitary
    {
        /// <summary>The radio's call sign in text (never in a voiced line).</summary>
        public const string CallSign = "GRANITE";
        public const int RepMax = 100;
        /// <summary>The longest freeze (sc mil freeze's limit, MilitaryFreezeDays' too).</summary>
        public const int MaxFreezeDays = 30;
        private const ulong TicksPerDay = 24000UL, TicksPerHour = 1000UL;

        // ------------------------------------------------------------------ reading (every machine) ----

        /// <summary>The community's reputation (the scope's unless given): its own, or MilitaryRepStart when it never had one.</summary>
        public static int Rep(Community c = null)
        {
            c = c ?? ScRegistry.Community;
            if (c == null) return 0;
            return c.Mil.Rep >= 0 ? Math.Min(RepMax, c.Mil.Rep) : Math.Max(0, Math.Min(RepMax, ScConfig.MilitaryRepStart));
        }

        public static MilBand BandOf(int rep)
        {
            int[] b = ScConfig.MilitaryBands;
            return rep >= b[2] ? MilBand.Honored : rep >= b[1] ? MilBand.Trusted : rep >= b[0] ? MilBand.Recognized : MilBand.Unknown;
        }

        /// <summary>The scope's band; Unknown while Military is off.</summary>
        public static MilBand Band() { return ScConfig.Military ? BandOf(Rep()) : MilBand.Unknown; }

        /// <summary>Where a band begins (Unknown: 0).</summary>
        public static int BandStart(MilBand b) { return b == MilBand.Unknown ? 0 : ScConfig.MilitaryBands[(int)b - 1]; }

        /// <summary>The band's name: scMilBandUnknown, scMilBandRecognized, scMilBandTrusted, scMilBandHonored.</summary>
        public static string BandKey(MilBand b) { return "scMilBand" + b; }

        /// <summary>The world's time now (0 without a world).</summary>
        public static ulong Now() { World w = ScCommunity.World; return w != null ? w.worldTime : 0UL; }

        /// <summary>Whole hours from now until a world time (0 when it is past), rounded up.</summary>
        public static int HoursUntil(ulong at)
        {
            ulong now = Now();
            return at > now ? (int)((at - now + TicksPerHour - 1UL) / TicksPerHour) : 0;
        }

        /// <summary>The freeze's hours left for the scope's community (0: none; never while Military is off).</summary>
        public static int FrozenHours(Community c = null)
        {
            c = c ?? ScRegistry.Community;
            return c != null && ScConfig.Military ? HoursUntil(c.Mil.FreezeUntil) : 0;
        }

        /// <summary>The words for a freeze ("Channel closed: 2 days."), "" with none.</summary>
        public static string FrozenText(int hours)
        {
            if (hours <= 0) return "";
            return hours > 24 ? string.Format(Localization.Get("scMilClosedDays"), (hours + 23) / 24) : string.Format(Localization.Get("scMilClosedHours"), hours);
        }

        /// <summary>
        /// The reputation line under the band (milnext): the freeze while there is one, the next band and what it opens, or the top.
        /// "" while Military is off (the tab says so in its own words).
        /// </summary>
        public static string NextText(int rep, int frozenHours)
        {
            if (!ScConfig.Military) return Localization.Get("scMilOff");
            if (frozenHours > 0) return FrozenText(frozenHours);
            MilBand b = BandOf(rep);
            if (b == MilBand.Honored) return Localization.Get("scMilNextTop");
            MilBand next = b + 1;
            return string.Format(Localization.Get("scMilNext" + next), Localization.Get(BandKey(next)), BandStart(next));
        }

        // ------------------------------------------------------------------ changing (the server) ----

        /// <summary>
        /// Reputation by delta for a reason (reasonKey: a localization key, "an infestation cleared"): clamped to 0-100, a ledger
        /// line, the community told (a band change with what it opens), logged, saved. Returns the change made. Host only.
        /// </summary>
        public static int AddRep(int delta, string reasonKey, string logWhy)
        {
            try
            {
                if (!ScCommunity.IsHost || !ScRegistry.Loaded || delta == 0) return 0;
                Community c = ScRegistry.Community;
                if (c == null) return 0;
                int was = Rep(c), now = Math.Max(0, Math.Min(RepMax, was + delta));
                c.Mil.Rep = now;
                int d = now - was;
                if (d == 0) { ScRegistry.SaveAtomic(); return 0; }      // at the floor or the top: the start value is the community's own now
                string signed = (d > 0 ? "+" : "") + d.ToString(CultureInfo.InvariantCulture);
                ScOutposts.NoteLedger(string.Format(Localization.Get("scMilLedgerRep"), now, signed, Localization.Get(reasonKey)));
                MilBand before = BandOf(was), after = BandOf(now);
                if (after > before) ScPlayers.TellCommunityKey("scMilBandUp" + after, "", now);
                else if (after < before) ScPlayers.TellCommunityKey("scMilBandDown", "", ScCommunity.LocArg(BandKey(after)), now);
                else ScPlayers.TellCommunityKey(d > 0 ? "scMilRepUp" : "scMilRepDown", "", signed, ScCommunity.LocArg(reasonKey), now);
                // round MILv: GRANITE says it too - a band reached or lost, else a gain within the band (a loss within it: the text alone)
                if (after > before) ScMilVoice.ToCommunity(ScMilVoice.BandUp(after));
                else if (after < before) ScMilVoice.ToCommunity(ScMilVoice.BandDown);
                else if (d > 0) ScMilVoice.ToCommunity(ScMilVoice.RepGain);
                ScLog.Out("military: " + ScRegistry.Current.Label + " reputation " + was + " -> " + now + " (" + signed + ", " + logWhy + ")"
                          + (after != before ? " - " + before + " -> " + after : ""));
                ScRegistry.SaveAtomic();
                return d;
            }
            catch (Exception e)
            {
                ScLog.Once("mil-addrep", e);
                return 0;
            }
        }

        /// <summary>
        /// A passive gain for the scope's community (MIL1's only gains): at most MilitaryPassiveCap a day of the request clock
        /// (ScEncRequests.Now, milpass=), nothing while Military is off (a freeze refuses requests, not gains: the design's 3.2).
        /// Returns the gain made.
        /// </summary>
        public static int Passive(int amount, string reasonKey, string logWhy)
        {
            try
            {
                if (!ScCommunity.IsHost || !ScRegistry.Loaded || !ScConfig.Military || amount <= 0) return 0;
                Community c = ScRegistry.Community;
                if (c == null) return 0;
                int day = ScEncRequests.Now;
                if (c.Mil.PassDay != day) { c.Mil.PassDay = day; c.Mil.PassGained = 0; }
                int room = Math.Max(0, ScConfig.MilitaryPassiveCap - c.Mil.PassGained);
                int gain = Math.Min(amount, room);
                if (gain <= 0)
                {
                    ScLog.Out("military: " + logWhy + " - the day's passive reputation is used up (+" + c.Mil.PassGained + " of " + ScConfig.MilitaryPassiveCap + ")");
                    return 0;
                }
                c.Mil.PassGained += gain;              // before AddRep, which saves
                int made = AddRep(gain, reasonKey, logWhy + (gain < amount ? ", " + gain + " of " + amount + " (the day's cap)" : ""));
                if (made < gain)
                {
                    c.Mil.PassGained -= gain - Math.Max(0, made);      // at the top: only what was added counts
                    ScRegistry.SaveAtomic();
                }
                return made;
            }
            catch (Exception e)
            {
                ScLog.Once("mil-passive", e);
                return 0;
            }
        }

        /// <summary>
        /// The communities to credit for something that happened in the world (an infestation cleared, a raider band wiped out): each
        /// with a living player of theirs near it (near), and with by the community of the player who did it. Each passive gain
        /// then runs in that community's scope; a personal record (no radio) gets none.
        /// </summary>
        public static void PassiveNear(Func<EntityPlayer, bool> near, EntityPlayer by, int amount, string reasonKey, string logWhy)
        {
            try
            {
                if (!ScCommunity.IsHost || !ScConfig.Military || amount <= 0) return;
                var cids = new List<int>();
                int bc;
                if (by != null && ScPlayers.TryCommunityOf(by, out bc) && bc >= 0) cids.Add(bc);
                List<EntityPlayer> all = ScPlayers.All;
                for (int i = 0; i < all.Count; i++)
                {
                    EntityPlayer p = all[i];
                    int pc;
                    if (p == null || p.IsDead() || !ScPlayers.TryCommunityOf(p, out pc) || pc < 0 || cids.Contains(pc)) continue;
                    if (near != null && near(p)) cids.Add(pc);
                }
                foreach (int cid in cids)
                {
                    CommunityState cs = ScCommunities.ById(cid);
                    if (cs == null || cs.Personal) continue;            // a personal record has no radio (and no GRANITE)
                    using (ScRegistry.Use(cid)) Passive(amount, reasonKey, logWhy);
                }
            }
            catch (Exception e)
            {
                ScLog.Once("mil-passive-near", e);
            }
        }

        /// <summary>Closes the channel to the scope's community for days (0: opens it again). Told, logged, saved. Host only.</summary>
        public static void Freeze(int days, string logWhy)
        {
            if (!ScCommunity.IsHost || !ScRegistry.Loaded) return;
            Community c = ScRegistry.Community;
            if (c == null) return;
            c.Mil.FreezeUntil = days > 0 ? Now() + (ulong)days * TicksPerDay : 0UL;
            if (days > 0) ScPlayers.TellCommunityKey("scMilFrozen", "ui_denied", days);
            else ScPlayers.TellCommunityKey("scMilUnfrozen", "");
            ScMilVoice.ToCommunity(days > 0 ? ScMilVoice.Closed : ScMilVoice.Reopened);          // round MILv
            ScLog.Out("military: " + ScRegistry.Current.Label + (days > 0 ? " - the channel is closed for " + days + " day(s)" : " - the channel is open again") + " (" + logWhy + ")");
            ScRegistry.SaveAtomic();
        }

        /// <summary>A counter up by one ("drops").</summary>
        internal static void Count(Community c, string stat)
        {
            int n;
            c.Mil.Stats.TryGetValue(stat, out n);
            c.Mil.Stats[stat] = n + 1;
        }

        /// <summary>
        /// The world clock went back (an older save, a time command): a freeze, a clock or a call more than its own span ahead is
        /// brought back to that span from now, so nothing waits for a time the world will take days to reach again. Host, the scope's.
        /// </summary>
        internal static void Normalize(Community c, ulong now)
        {
            if (c == null) return;
            ulong freezeMax = now + (ulong)MaxFreezeDays * TicksPerDay;          // the longest a freeze is ever set for
            if (c.Mil.FreezeUntil > freezeMax) c.Mil.FreezeUntil = freezeMax;
            ulong suppliesMax = now + (ulong)Math.Max(1, ScConfig.MilitaryClockSupplies) * TicksPerDay;
            ulong t;
            if (c.Mil.Clocks.TryGetValue(ScMilDrops.KindSupplies, out t) && t > suppliesMax) c.Mil.Clocks[ScMilDrops.KindSupplies] = suppliesMax;
        }

        // ------------------------------------------------------------------ the save ----

        /// <summary>The [community] keys: milrep=, milfreeze=, milclock=, milpass=, milstat= (clients too), milcall= and round MILv's milcontact= (never to a client).</summary>
        internal static void WriteKeys(Community c, StringBuilder sb, bool forClients)
        {
            if (c == null || sb == null) return;
            ScMilState m = c.Mil;
            if (m.Rep >= 0) sb.AppendLine("milrep=" + Num(m.Rep));
            if (m.FreezeUntil > 0UL) sb.AppendLine("milfreeze=" + m.FreezeUntil.ToString(CultureInfo.InvariantCulture));
            if (m.Clocks.Count > 0)
            {
                var s = new StringBuilder();
                foreach (KeyValuePair<string, ulong> kv in m.Clocks)
                {
                    if (s.Length > 0) s.Append(',');
                    s.Append(kv.Key).Append(':').Append(kv.Value.ToString(CultureInfo.InvariantCulture));
                }
                sb.AppendLine("milclock=" + s);
            }
            if (m.PassDay >= 0) sb.AppendLine("milpass=" + Num(m.PassDay) + ":" + Num(m.PassGained));
            if (m.Stats.Count > 0)
            {
                var s = new StringBuilder();
                foreach (KeyValuePair<string, int> kv in m.Stats)
                {
                    if (s.Length > 0) s.Append(',');
                    s.Append(kv.Key).Append(':').Append(Num(kv.Value));
                }
                sb.AppendLine("milstat=" + s);
            }
            if (!forClients && m.Calls.Count > 0)
            {
                // kind:pick:due:chargecid:charge:clockbefore:clockset:payer, ';' between calls (the payer %-escaped as infl= escapes ids)
                var s = new StringBuilder();
                foreach (ScMilCall k in m.Calls)
                {
                    if (s.Length > 0) s.Append(';');
                    s.Append(k.Kind).Append(':').Append(Num(k.Pick)).Append(':').Append(k.Due.ToString(CultureInfo.InvariantCulture)).Append(':')
                     .Append(Num(k.ChargeCid)).Append(':').Append(Num(k.Charge)).Append(':').Append(k.ClockBefore.ToString(CultureInfo.InvariantCulture)).Append(':')
                     .Append(k.ClockSet.ToString(CultureInfo.InvariantCulture)).Append(':').Append(ScInfluence.Esc(k.Payer ?? ""));
                }
                sb.AppendLine("milcall=" + s);
            }
            if (!forClients && m.Contact) sb.AppendLine("milcontact=1");          // round MILv: GRANITE's first contact made
        }

        /// <summary>One of the keys into the community. A value that does not read is skipped, logged.</summary>
        internal static void ParseKey(Community c, string key, string val)
        {
            if (c == null) return;
            ScMilState m = c.Mil;
            val = val ?? "";
            switch (key)
            {
                case "milrep":
                {
                    int n;
                    if (int.TryParse(val.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) m.Rep = Math.Max(0, Math.Min(RepMax, n));
                    else Bad(key, val);
                    break;
                }
                case "milfreeze":
                {
                    ulong u;
                    if (ulong.TryParse(val.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out u)) m.FreezeUntil = u; else Bad(key, val);
                    break;
                }
                case "milclock":
                    m.Clocks.Clear();
                    foreach (string part in val.Split(','))
                    {
                        int colon = part.IndexOf(':');
                        ulong u;
                        if (colon <= 0 || !ulong.TryParse(part.Substring(colon + 1).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out u)) { if (part.Trim().Length > 0) Bad(key, part); continue; }
                        m.Clocks[part.Substring(0, colon).Trim()] = u;
                    }
                    break;
                case "milpass":
                {
                    string[] f = val.Split(':');
                    int d, g;
                    if (f.Length >= 2 && int.TryParse(f[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out d)
                        && int.TryParse(f[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out g)) { m.PassDay = d; m.PassGained = Math.Max(0, g); }
                    else Bad(key, val);
                    break;
                }
                case "milstat":
                    m.Stats.Clear();
                    foreach (string part in val.Split(','))
                    {
                        int colon = part.IndexOf(':');
                        int n;
                        if (colon <= 0 || !int.TryParse(part.Substring(colon + 1).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) { if (part.Trim().Length > 0) Bad(key, part); continue; }
                        m.Stats[part.Substring(0, colon).Trim()] = Math.Max(0, n);
                    }
                    break;
                case "milcontact":                                                  // round MILv
                    m.Contact = val.Trim() == "1";
                    break;
                case "milcall":
                    m.Calls.Clear();
                    foreach (string part in val.Split(';'))
                    {
                        if (part.Trim().Length == 0) continue;
                        string[] f = part.Split(new[] { ':' }, 8);
                        int pick, ccid, charge;
                        ulong due, before, set;
                        if (f.Length < 8 || (f[0] != ScMilDrops.KindStandard && f[0] != ScMilDrops.KindSupplies)
                            || !int.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out pick)
                            || !ulong.TryParse(f[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out due)
                            || !int.TryParse(f[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out ccid)
                            || !int.TryParse(f[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out charge)
                            || !ulong.TryParse(f[5], NumberStyles.Integer, CultureInfo.InvariantCulture, out before)
                            || !ulong.TryParse(f[6], NumberStyles.Integer, CultureInfo.InvariantCulture, out set))
                        {
                            Bad(key, part);
                            continue;
                        }
                        m.Calls.Add(new ScMilCall { Kind = f[0], Pick = pick, Due = due, ChargeCid = ccid, Charge = Math.Max(0, Math.Min(charge, ScInfluence.MaxBalance)),
                                                    ClockBefore = before, ClockSet = set, Payer = ScInfluence.Unesc(f[7]) });
                    }
                    break;
            }
        }

        private static void Bad(string key, string val)
        {
            ScLog.Warn("registry: skipped a military value it cannot read: " + key + "=" + val);
        }

        private static string Num(int n) { return n.ToString(CultureInfo.InvariantCulture); }

        // ------------------------------------------------------------------ the console ----

        /// <summary>
        /// sc mil [rep &lt;n|+n|-n&gt; | freeze [days|off] | clocks reset | drop &lt;standard|supplies&gt; [resource] | fail] - the console
        /// community's standing (sc community use scoping), its clocks and the drops on their way. drop: a forced aimed drop to the
        /// typing player, free, no clock, any band; fail: every drop on its way fails now (its Influence and clock back).
        /// Round MILv: voice [say &lt;moment&gt; [force] | contact reset] - GRANITE's voice (ScMilVoice.ConsoleCmd).
        /// </summary>
        public static void ConsoleCmd(List<string> p, Action<string> output, EntityPlayer me)
        {
            string sub = p.Count > 1 ? p[1].ToLowerInvariant() : "";
            if (!ScCommunity.IsHost) { output("[SC] mil: the server's only"); return; }
            Community c = ScRegistry.Loaded ? ScRegistry.Community : null;
            if (c == null) { output("[SC] mil: no community registry loaded yet"); return; }
            switch (sub)
            {
                case "":
                case "status":
                    foreach (string line in StatusLines(c)) output("[SC] " + line);
                    return;
                case "rep":
                {
                    int n;
                    string a = p.Count > 2 ? p[2].Trim() : "";
                    bool rel = a.StartsWith("+") || a.StartsWith("-");
                    if (!int.TryParse(a, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) { output("[SC] usage: sc mil rep <n | +n | -n>"); return; }
                    int target = rel ? Rep(c) + n : n;
                    int made = AddRep(Math.Max(0, Math.Min(RepMax, target)) - Rep(c), "scMilWhyConsole", "sc mil rep " + a);
                    output("[SC] GRANITE reputation " + Rep(c) + " (" + BandOf(Rep(c)) + ")" + (made == 0 ? " - unchanged" : ""));
                    return;
                }
                case "freeze":
                {
                    string a = p.Count > 2 ? p[2].ToLowerInvariant() : "";
                    int days = ScConfig.MilitaryFreezeDays;
                    if (a == "off" || a == "0") days = 0;
                    else if (a.Length > 0 && (!int.TryParse(a, NumberStyles.Integer, CultureInfo.InvariantCulture, out days) || days < 0 || days > MaxFreezeDays)) { output("[SC] usage: sc mil freeze [days 1-" + MaxFreezeDays + " | off]"); return; }
                    Freeze(days, "sc mil freeze");
                    output("[SC] GRANITE's channel " + (days > 0 ? "closed for " + days + " day(s)" : "open"));
                    return;
                }
                case "clocks":
                    if (p.Count < 3 || p[2].ToLowerInvariant() != "reset") { output("[SC] usage: sc mil clocks reset"); return; }
                    c.RadioNextDrop = 0UL;
                    c.Mil.Clocks.Clear();
                    ScRegistry.SaveAtomic();
                    output("[SC] GRANITE's clocks reset: the standard drop and supply drops are ready");
                    return;
                case "drop":
                {
                    if (me == null) { output("[SC] sc mil drop needs a player in the world (it lands by you)"); return; }
                    string cat = p.Count > 2 ? p[2].ToLowerInvariant() : "";
                    Resource r = Resource.Food;
                    if (cat == "standard" || cat == "std") { output("[SC] " + ScMilDrops.Forced(me, ScMilDrops.CatStandard, 0)); return; }
                    if ((cat == "supplies" || cat == "supply") && (p.Count < 4 || ScNames.TryResource(p[3], out r)))
                    {
                        output("[SC] " + ScMilDrops.Forced(me, ScMilDrops.CatSupplies, (int)r));
                        return;
                    }
                    output("[SC] usage: sc mil drop <standard | supplies [food|water|meds|ammo|mats|fuel|luxury]> - forced and free, lands by you");
                    return;
                }
                case "fail":
                    output("[SC] " + ScMilDrops.FailAll("sc mil fail") + " drop(s) on their way failed (their Influence and clocks back)");
                    return;
                case "voice":                                                       // round MILv
                    ScMilVoice.ConsoleCmd(p, output, me);
                    return;
                default:
                    output("[SC] usage: sc mil [rep <n|+n|-n> | freeze [days|off] | clocks reset | drop <standard | supplies [resource]> | fail"
                           + " | voice [say <moment> [force] | contact reset]]");
                    return;
            }
        }

        /// <summary>sc mil's answer: the standing, the passive gains today, the freeze, the clocks, the drops on their way, the counters.</summary>
        private static List<string> StatusLines(Community c)
        {
            var o = new List<string>();
            int rep = Rep(c);
            o.Add("GRANITE (" + ScRegistry.Current.Label + "): " + (ScConfig.Military ? "on" : "OFF (Military false)") + " - reputation " + rep + " of " + RepMax
                  + " (" + BandOf(rep) + (c.Mil.Rep < 0 ? ", the start value: never changed" : "") + "), bands " + ScConfig.MilitaryBands[0] + "/" + ScConfig.MilitaryBands[1]
                  + "/" + ScConfig.MilitaryBands[2]);
            o.Add("passive today (day " + ScEncRequests.Now + "): +" + (c.Mil.PassDay == ScEncRequests.Now ? c.Mil.PassGained : 0) + " of " + ScConfig.MilitaryPassiveCap);
            int fh = FrozenHours(c);
            o.Add("freeze: " + (fh > 0 ? fh + " h left" : "none"));
            o.Add("clocks: standard drop " + ClockWords(c.RadioNextDrop) + ", supplies " + ClockWords(Clock(c, ScMilDrops.KindSupplies)));
            o.Add("on their way: " + (c.Mil.Calls.Count == 0 ? "none" : ""));
            foreach (ScMilCall k in c.Mil.Calls) o.Add("  " + ScMilDrops.Describe(k));
            var st = new StringBuilder();
            foreach (KeyValuePair<string, int> kv in c.Mil.Stats) st.Append(st.Length > 0 ? ", " : "").Append(kv.Key).Append(' ').Append(kv.Value);
            o.Add("counters: " + (st.Length > 0 ? st.ToString() : "none"));
            o.Add("voice: " + (ScMilVoice.On ? "on" : "off") + ", first contact " + (c.Mil.Contact ? "made" : "not yet") + " (sc mil voice for more)");   // round MILv
            o.Add("settings: " + ScConfig.MilitaryLine());
            return o;
        }

        /// <summary>
        /// Round MIL1p (review): the community holds something of GRANITE's worth keeping its record for - reputation above 0, a
        /// drop on its way (charged and not landed: a refund still owed), a freeze or a request clock still running (the supply
        /// drops' milclock= and the standard drop's radiodrop=, Community.RadioNextDrop, which the radio's own air drop shares).
        /// Not the counters (milstat=: display only - reputation can fall back to 0, and a counter alone would keep the record
        /// for good), nor first contact alone (milcontact=: it plays again). ScMembership.HoldsNothing asks, so a personal record
        /// holding only this is not pruned at load. Reads no scope.
        /// </summary>
        internal static bool HoldsAnything(Community c)
        {
            if (c == null) return false;
            ScMilState m = c.Mil;
            if (m.Rep > 0 || m.Calls.Count > 0) return true;
            ulong now = LoadNow();
            if (m.FreezeUntil > now || c.RadioNextDrop > now) return true;
            foreach (KeyValuePair<string, ulong> kv in m.Clocks) if (kv.Value > now) return true;
            return false;
        }

        /// <summary>
        /// HoldsAnything's now: the world's time, or with no world yet - the registry loads from PersistentPlayerList.ReadXML's
        /// postfix, ahead of createWorld, and PruneEmptyPersonal and AfterParse's AnyCommunityStarted ask then - the start of the
        /// last day the world daily ran (ScWorldState.LastDay, parsed by then: [world] lastday=, or an older file's community's).
        /// That is never later than the saved world's time (unless its clock was set back, or "sc day" saved a day ahead of it),
        /// so a clock still running is never read as run out (only one that ran out on the save's last day is read as running:
        /// kept, the safe side). No day yet (a new save): 0.
        /// </summary>
        private static ulong LoadNow()
        {
            World w = ScCommunity.World;
            if (w != null) return w.worldTime;
            return (ulong)Math.Max(0, ScRegistry.WorldState.LastDay - 1) * TicksPerDay;
        }

        /// <summary>A clock's next time (0: ready).</summary>
        internal static ulong Clock(Community c, string kind)
        {
            ulong t;
            return c != null && c.Mil.Clocks.TryGetValue(kind, out t) ? t : 0UL;
        }

        private static string ClockWords(ulong at)
        {
            int h = HoursUntil(at);
            return h > 0 ? "in " + h + " h" : "ready";
        }
    }
}
