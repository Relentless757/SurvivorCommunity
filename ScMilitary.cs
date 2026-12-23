using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round MIL1: one community's standing with GRANITE (Community.Mil) - the reputation, the freeze, the request clocks, the
    /// passive gains' daily count, the counters, and the aimed drops on their way (ScMilDrops). Saved as the [community] keys
    /// milrep=, milfreeze=, milclock=, milpass=, milstat= (to clients too) and milcall= (the server's only); an older build has
    /// no case for them (ParseCommunity has no default), so it ignores them and drops them at its next save. Round MILv:
    /// milcontact= (the server's only), GRANITE's first contact made. Round MIL2: the day's contract board (ScMilContracts),
    /// milboard= (to clients too, without the takers' platform ids).
    /// </summary>
    public sealed class ScMilState
    {
        /// <summary>
        /// 0 to the top level's threshold (round MIL2; MIL1's 0-100 is read as it was: 100 is level 2); -1: never set -
        /// ScConfig.MilitaryRepStart (a new community, and every save from before MIL1).
        /// </summary>
        public int Rep = -1;
        /// <summary>The world time a freeze ends (0: none).</summary>
        public ulong FreezeUntil;
        /// <summary>The next world time each request kind may be made ("res": supply drops; round MIL3: "wpn" weapon drops, "veh" vehicle drops; round MIL4: "rcn" recon, "ow" Overwatch; round MIL5: "drone" the drone strike). The standard drop keeps Community.RadioNextDrop (radiodrop=). Unknown kinds are kept.</summary>
        public readonly SortedDictionary<string, ulong> Clocks = new SortedDictionary<string, ulong>(StringComparer.Ordinal);
        /// <summary>The request clock's day the passive gains were last counted, and how much they gave that day (the cap's).</summary>
        public int PassDay = -1, PassGained;
        /// <summary>Counters for the console and the tab ("drops": aimed crates landed; round MIL5: "strikes": drone strikes gone off). Unknown counters are kept.</summary>
        public readonly SortedDictionary<string, int> Stats = new SortedDictionary<string, int>(StringComparer.Ordinal);
        /// <summary>The aimed drops called and not landed yet (ScMilDrops), oldest first. The server's only.</summary>
        public readonly List<ScMilCall> Calls = new List<ScMilCall>();
        /// <summary>
        /// Round MILv: GRANITE has spoken to this community (its first contact line went out: ScMilVoice), saved as milcontact=1
        /// (the server's only; an older build ignores it and drops it at its next save, so first contact may come once more).
        /// </summary>
        public bool Contact;
        /// <summary>
        /// Round MIL2: the day's contract board (ScMilContracts) - the community day it was rolled for (-1: never), the next
        /// contract id, and the contracts by slot. Saved as milboard= (ScMilContracts.Write / Parse).
        /// </summary>
        public int BoardDay = -1, NextContractId = 1;
        public readonly List<MilContract> Board = new List<MilContract>();
        /// <summary>
        /// Round MILi: the military intro (ScMilIntro) - GRANITE's first contact through the stranded soldier; GRANITE is locked
        /// until it is done. Saved as milintro= (the server's only).
        /// </summary>
        public readonly ScMilIntroState Intro = new ScMilIntroState();
        /// <summary>Round MIL4: GRANITE's Overwatch loan (ScMilOverwatch). Saved as milow= (the server's only).</summary>
        public readonly ScMilOwState Ow = new ScMilOwState();
        /// <summary>Round MIL5: the drone strike paid for whose blast has not gone off yet (ScMilDrone; null: none). Saved as mildrone= (the server's only).</summary>
        public ScMilStrike Strike;
        /// <summary>Round MIL6b: the downed pilots and their wrecks (ScMilPilot), each until both are gone. Saved as milpilot= (the server's only).</summary>
        public readonly List<MilPilot> Pilots = new List<MilPilot>();
    }

    /// <summary>Round MIL1: one aimed drop on its way (ScMilDrops) - what, when, who called and paid, and the clock it set.</summary>
    public sealed class ScMilCall
    {
        /// <summary>
        /// ScMilDrops.KindStandard ("std", the clock radiodrop=) or KindSupplies ("res", milclock=res:); round MIL3: KindWeapons
        /// ("wpn", milclock=wpn:) or KindVehicle ("veh", milclock=veh:).
        /// </summary>
        public string Kind = "";
        /// <summary>A supply drop's resource ((int)Resource); 0 for the standard drop; round MIL3: a weapon drop's tier (1-3), a vehicle drop's vehicle tier (0-4).</summary>
        public int Pick;
        /// <summary>Round MIL3: a vehicle drop's placeable item name (ScMilVehicles); "" for every other kind.</summary>
        public string Item = "";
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
    /// visit. Each community has its own reputation with them (Community.Mil, start MilitaryRepStart - 0 for every save from
    /// before MIL1). Round MIL2: levels replace MIL1's bands - MilitaryLevels ("100,300,500") says where each level after the
    /// first begins: level 1 Unknown 0-99, 2 Recognized 100-299, 3 Trusted 300-499, 4 Honored 500; reputation stops at the last
    /// threshold. A level's name is the Localization row scMilLevel&lt;N&gt; (a level with no row is "Level N"); what a level opens
    /// is keyed by its number (LevelRecognized opens the aimed drops - ScMilDrops: the standard drop lands by the caller, a day
    /// sooner; seven supply drops - LevelHonored the standard drop two days sooner). MIL1's 0-100 saves keep their points.
    /// Reputation moves through AddRep only (as ScEnclaves.AddStanding): clamped to 0 and the top, a ledger line, the community
    /// told (a level reached or lost, with what it opens), logged, saved. The passive gains (Passive): an infestation cleared
    /// with a community player near (+3), a raider band wiped out by or near one (+3), an enclave's siege won (+3), a base attack
    /// held (+2) - at most MilitaryPassiveCap (+6) a day of the request clock per community. Round MIL2's contracts pay and cost
    /// reputation too (ScMilContracts). A freeze (the console's sc mil freeze) refuses every military request until it ends, the
    /// standard drop's plane too. Host only for every change; a client reads its copy (the snapshot's milrep= and the rest)
    /// and the radio view's hints (ScActionsMilitary).
    /// </summary>
    public static class ScMilitary
    {
        /// <summary>The radio's call sign in text (never in a voiced line).</summary>
        public const string CallSign = "GRANITE";
        /// <summary>Round MIL2: the levels that open MIL1's things, by number (a level's unlocks are keyed by its number).</summary>
        public const int LevelUnknown = 1, LevelRecognized = 2, LevelTrusted = 3, LevelHonored = 4;
        /// <summary>The longest freeze (sc mil freeze's limit, MilitaryFreezeDays' too).</summary>
        public const int MaxFreezeDays = 30;
        private const ulong TicksPerDay = 24000UL, TicksPerHour = 1000UL;

        // ------------------------------------------------------------------ reading (every machine) ----

        /// <summary>Round MIL2: the most reputation there is - the top level's threshold (MilitaryLevels' last number).</summary>
        public static int RepTop { get { int[] l = ScConfig.MilitaryLevels; return l != null && l.Length > 0 ? l[l.Length - 1] : 0; } }

        /// <summary>Round MIL2: how many levels there are (MilitaryLevels' numbers and one).</summary>
        public static int LevelCount { get { int[] l = ScConfig.MilitaryLevels; return (l != null ? l.Length : 0) + 1; } }

        /// <summary>The community's reputation (the scope's unless given): its own, or MilitaryRepStart when it never had one; 0 to RepTop.</summary>
        public static int Rep(Community c = null)
        {
            c = c ?? ScRegistry.Community;
            if (c == null) return 0;
            int top = RepTop;
            return c.Mil.Rep >= 0 ? Math.Min(top, c.Mil.Rep) : Math.Max(0, Math.Min(top, ScConfig.MilitaryRepStart));
        }

        /// <summary>Round MIL2: the level of a reputation - 1 and one for each threshold reached.</summary>
        public static int LevelOf(int rep)
        {
            int[] l = ScConfig.MilitaryLevels;
            int n = 1;
            if (l != null) for (int i = 0; i < l.Length; i++) if (rep >= l[i]) n = i + 2;
            return n;
        }

        /// <summary>The scope's level; 1 (Unknown) while Military is off.</summary>
        public static int Level() { return ScConfig.Military ? LevelOf(Rep()) : LevelUnknown; }

        /// <summary>
        /// Round MIL4: one of GRANITE's soldiers - the stranded soldier (ScMilIntro) or the Overwatch soldier on loan
        /// (ScMilOverwatch). Synced cvars: true on a client too. Never a member, a prospect, a trust subject or a hungry mouth.
        /// </summary>
        /// Round MIL6: and every body of the soldiers' own classes (ScXnpc.IsSoldierClass), whatever cvar it carries - the patrols'
        /// (IsPatrolBody) among them.
        public static bool IsGraniteBody(EntityAlive e)
        {
            return ScXnpc.IsSoldier(e) || ScMilIntro.IsSoldierBody(e) || ScMilOverwatch.IsSoldierBody(e) || ScMilPilot.IsPilotBody(e);
        }

        /// <summary>
        /// Round MIL6: one of GRANITE's soldiers who speaks in the soldiers' own voices (ScVoice.SoldierChain) and says what SC
        /// refuses in their words: the Overwatch soldier (the old class's too) and every soldier of the new classes but the stranded
        /// soldier, who has a voice of his own.
        /// </summary>
        public static bool SpeaksAsSoldier(EntityAlive e)
        {
            return ScMilOverwatch.IsSoldierBody(e) || ScMilPilot.IsPilotBody(e) || (ScXnpc.IsSoldier(e) && !ScMilIntro.IsSoldierBody(e));
        }

        /// <summary>
        /// Round MIL6: one of GRANITE's patrol soldiers - a soldier's class with a band's mark (ScBands.BandCvar, synced; the patrol is
        /// a band of its own kind: Band.Patrol). True on a client too.
        /// </summary>
        public static bool IsPatrolBody(EntityAlive e)
        {
            return ScXnpc.IsSoldier(e) && ScBands.IsBandNpc(e);
        }

        /// <summary>Where a level begins (level 1: 0; past the top: the top).</summary>
        public static int LevelStart(int level)
        {
            int[] l = ScConfig.MilitaryLevels;
            if (level <= 1 || l == null || l.Length == 0) return 0;
            return l[Math.Min(level - 2, l.Length - 1)];
        }

        /// <summary>The level's name row: scMilLevel1 (Unknown), scMilLevel2 (Recognized), ... - LevelName falls back when a level has none.</summary>
        public static string LevelKey(int level) { return "scMilLevel" + level.ToString(CultureInfo.InvariantCulture); }

        /// <summary>The level's name in this machine's language: its row, else "Level N" (a level added in the settings with no row yet).</summary>
        public static string LevelName(int level)
        {
            string key = LevelKey(level);
            return Localization.Exists(key) ? Localization.Get(key) : string.Format(Localization.Get("scMilLevelNoName"), level);
        }

        /// <summary>The tab's level line: "Level 2 - Recognized" (a level with no name row: "Level 5" alone).</summary>
        public static string LevelLine(int level)
        {
            return Localization.Exists(LevelKey(level)) ? string.Format(Localization.Get("scMilLevelLine"), level, LevelName(level))
                                                        : string.Format(Localization.Get("scMilLevelNoName"), level);
        }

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
        /// The reputation line under the level (milnext): the freeze while there is one, the next level and what it opens (its row
        /// scMilNextLevel&lt;N&gt;, else the plain "next level at"), or the top. GRANITE switched off: the tab's own words.
        /// </summary>
        public static string NextText(int rep, int frozenHours)
        {
            if (!ScConfig.Military) return Localization.Get("scMilOff");
            if (frozenHours > 0) return FrozenText(frozenHours);
            int level = LevelOf(rep);
            if (level >= LevelCount) return string.Format(Localization.Get("scMilNextTop"), LevelLine(level));
            int next = level + 1;
            string key = "scMilNextLevel" + next.ToString(CultureInfo.InvariantCulture);
            return string.Format(Localization.Get(Localization.Exists(key) ? key : "scMilNextLevel"), LevelLine(next), LevelStart(next));
        }

        /// <summary>Round MIL2: the tab's points ("140 / 300"): the reputation and where the next level begins (the top at the top).</summary>
        public static string PointsText(int rep)
        {
            int level = LevelOf(rep);
            return string.Format(Localization.Get("scMilRepOf"), rep, level >= LevelCount ? RepTop : LevelStart(level + 1));
        }

        /// <summary>Round MIL2: the bar's fill - the reputation of where the next level begins (full at the top).</summary>
        public static float PointsFill(int rep)
        {
            int level = LevelOf(rep);
            int of = level >= LevelCount ? RepTop : LevelStart(level + 1);
            return of > 0 ? Math.Max(0f, Math.Min(1f, rep / (float)of)) : 1f;
        }

        /// <summary>Round MIL2: a level as the log writes it ("2 Recognized").</summary>
        public static string LevelWords(int level) { return level + " " + (Localization.Exists(LevelKey(level)) ? Localization.Get(LevelKey(level)) : "(no name)"); }

        // ------------------------------------------------------------------ changing (the server) ----

        /// <summary>
        /// Reputation by delta for a reason (reasonKey: a localization key, "an infestation cleared"): clamped to 0 and the top level's
        /// threshold, a ledger line, the community told (a level reached or lost, with what it opens), logged, saved. Returns the
        /// change made. Host only. Round MIL2: quiet - no "+N reputation" tell, no GRANITE line (a contract's own tell and line
        /// carry it); a level reached or lost is told and said all the same.
        /// </summary>
        public static int AddRep(int delta, string reasonKey, string logWhy, bool quiet = false)
        {
            try
            {
                if (!ScCommunity.IsHost || !ScRegistry.Loaded || delta == 0) return 0;
                Community c = ScRegistry.Community;
                if (c == null) return 0;
                int was = Rep(c), now = Math.Max(0, Math.Min(RepTop, was + delta));
                c.Mil.Rep = now;
                int d = now - was;
                if (d == 0) { ScRegistry.SaveAtomic(); return 0; }      // at the floor or the top: the start value is the community's own now
                string signed = (d > 0 ? "+" : "") + d.ToString(CultureInfo.InvariantCulture);
                ScOutposts.NoteLedger(string.Format(Localization.Get("scMilLedgerRep"), now, signed, Localization.Get(reasonKey)));
                int before = LevelOf(was), after = LevelOf(now);
                // round MIL2: a level reached has its own row (scMilLevelUp2..4, what it opens), else the plain one; a level lost names it
                if (after > before)
                {
                    string up = "scMilLevelUp" + after.ToString(CultureInfo.InvariantCulture);
                    if (Localization.Exists(up)) ScPlayers.TellCommunityKey(up, "", now);
                    else ScPlayers.TellCommunityKey("scMilLevelUp", "", after, LevelArg(after), now);
                }
                else if (after < before) ScPlayers.TellCommunityKey("scMilLevelDown", "", after, LevelArg(after), now);
                else if (!quiet) ScPlayers.TellCommunityKey(d > 0 ? "scMilRepUp" : "scMilRepDown", "", signed, ScCommunity.LocArg(reasonKey), now);
                // round MILv: GRANITE says it too - a level reached (levels 2-4 have a line) or lost, else a gain within the level (a loss
                // within it: the text alone). Round MIL2: a quiet change (a contract's) has its own line
                if (after > before) ScMilVoice.ToCommunity(ScMilVoice.LevelUp(after));
                else if (after < before) ScMilVoice.ToCommunity(ScMilVoice.BandDown);
                else if (d > 0 && !quiet) ScMilVoice.ToCommunity(ScMilVoice.RepGain);
                ScLog.Out("military: " + ScRegistry.Current.Label + " reputation " + was + " -> " + now + " (" + signed + ", " + logWhy + ")"
                          + (after != before ? " - level " + LevelWords(before) + " -> " + LevelWords(after) : ""));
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
        /// Round MILi: nothing before GRANITE's contact (ScMilIntro.Contacted). Returns the gain made.
        /// </summary>
        public static int Passive(int amount, string reasonKey, string logWhy)
        {
            try
            {
                if (!ScCommunity.IsHost || !ScRegistry.Loaded || !ScConfig.Military || amount <= 0) return 0;
                if (!ScMilIntro.Contacted()) return 0;        // round MILi: GRANITE hears nothing of a community it has no contact with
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

        /// <summary>
        /// Round MIL2: a level's name as a tell argument - its row on each machine (LocArg), or "Level N" (made here: the row is
        /// missing on this machine too, as the settings are the server's).
        /// </summary>
        private static object LevelArg(int level)
        {
            string key = LevelKey(level);
            return Localization.Exists(key) ? (object)ScCommunity.LocArg(key) : LevelName(level);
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
            Clamp(c, ScMilDrops.KindSupplies, now + (ulong)Math.Max(1, ScConfig.MilitaryClockSupplies) * TicksPerDay);
            Clamp(c, ScMilDrops.KindWeapons, now + (ulong)Math.Max(1, ScConfig.MilitaryClockWeapons) * TicksPerDay);    // round MIL3
            Clamp(c, ScMilDrops.KindVehicle, now + (ulong)Math.Max(1, ScConfig.MilitaryClockVehicles) * TicksPerDay);
            Clamp(c, ScMilDrone.Kind, now + (ulong)Math.Max(1, ScConfig.MilitaryClockDrone) * TicksPerDay);              // round MIL5
            Clamp(c, ScMilPatrol.WalkClock, now + (ulong)Math.Max(1, ScConfig.MilitaryClockPatrolWalk) * TicksPerDay);   // round MIL6
        }

        /// <summary>A clock set further out than its setting allows now (a shorter setting, the world clock set back) comes back to that.</summary>
        private static void Clamp(Community c, string kind, ulong max)
        {
            ulong t;
            if (c.Mil.Clocks.TryGetValue(kind, out t) && t > max) c.Mil.Clocks[kind] = max;
        }

        // ------------------------------------------------------------------ the save ----

        /// <summary>The [community] keys: milrep=, milfreeze=, milclock=, milpass=, milstat= (clients too), milcall= and round MILv's milcontact= (never to a client); round MIL2's milboard= (ScMilContracts.Write); round MILi's milintro= (never to a client); round MIL4's milow= (ScMilOverwatch.Write, never to a client); round MIL5's mildrone= (ScMilDrone.Write, never to a client).</summary>
        internal static void WriteKeys(Community c, StringBuilder sb, bool forClients)
        {
            if (c == null || sb == null) return;
            ScMilContracts.Write(c, sb, forClients);            // round MIL2: milboard= (the day's board; the takers' ids server only)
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
                // kind:pick:due:chargecid:charge:clockbefore:clockset:payer, ';' between calls (the payer %-escaped as infl= escapes ids);
                // round MIL3: a vehicle drop adds :item (escaped the same way) - only the new kinds carry it, so an older build reads
                // std/res calls as before and skips (logs) the wpn/veh ones it does not know
                var s = new StringBuilder();
                foreach (ScMilCall k in m.Calls)
                {
                    if (s.Length > 0) s.Append(';');
                    s.Append(k.Kind).Append(':').Append(Num(k.Pick)).Append(':').Append(k.Due.ToString(CultureInfo.InvariantCulture)).Append(':')
                     .Append(Num(k.ChargeCid)).Append(':').Append(Num(k.Charge)).Append(':').Append(k.ClockBefore.ToString(CultureInfo.InvariantCulture)).Append(':')
                     .Append(k.ClockSet.ToString(CultureInfo.InvariantCulture)).Append(':').Append(ScInfluence.Esc(k.Payer ?? ""));
                    if (!string.IsNullOrEmpty(k.Item)) s.Append(':').Append(ScInfluence.Esc(k.Item));      // round MIL3
                }
                sb.AppendLine("milcall=" + s);
            }
            if (!forClients && m.Contact) sb.AppendLine("milcontact=1");          // round MILv: GRANITE's first contact made
            if (!forClients) ScMilIntro.Write(c, sb);                           // round MILi: milintro= (the intro's state)
            if (!forClients) ScMilOverwatch.Write(c, sb);                       // round MIL4: milow= (the Overwatch loan)
            if (!forClients) ScMilDrone.Write(c, sb);                           // round MIL5: mildrone= (a paid drone strike in the air)
            if (!forClients) ScMilPilot.Write(c, sb);                           // round MIL6b: milpilot= (the downed pilots, their wrecks)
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
                    // round MIL2: kept as saved (MIL1's 0-100 keeps its points); Rep() reads it within 0 and the top, so a lower
                    // MilitaryLevels never loses a higher number for good
                    if (int.TryParse(val.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) m.Rep = Math.Max(0, Math.Min(1000000, n));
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
                case "milintro":                                                    // round MILi
                    ScMilIntro.Parse(c, val);
                    break;
                case "milow":                                                       // round MIL4
                    ScMilOverwatch.Parse(c, val);
                    break;
                case "mildrone":                                                    // round MIL5
                    ScMilDrone.Parse(c, val);
                    break;
                case "milpilot":                                                    // round MIL6b
                    ScMilPilot.Parse(c, val);
                    break;
                case "milcall":
                    m.Calls.Clear();
                    foreach (string part in val.Split(';'))
                    {
                        if (part.Trim().Length == 0) continue;
                        string[] f = part.Split(new[] { ':' }, 9);                 // round MIL3: a ninth field, the vehicle's item
                        int pick, ccid, charge;
                        ulong due, before, set;
                        if (f.Length < 8 || !ScMilDrops.IsKind(f[0])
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
                                                    ClockBefore = before, ClockSet = set, Payer = ScInfluence.Unesc(f[7]), Item = f.Length > 8 ? ScInfluence.Unesc(f[8]) : "" });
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
        /// Round MIL3: drop weapon &lt;1-3&gt; and drop vehicle &lt;item&gt; (a forced weapon or vehicle drop, any vehicle the rule
        /// flies), and vehicles - every vehicle placeable with its verdict (ScMilVehicles.ConsoleLines). Round VS1: vehicles starts
        /// with the vehicle lineup and the day it changes; lineup [next | reset] shows it, moves it on a period or back (ScMilLineup).
        /// sc mil [rep &lt;n|+n|-n&gt; | freeze [days|off] | clocks reset | drop &lt;standard|supplies&gt; [resource] | fail] - the console
        /// community's standing (sc community use scoping), its clocks and the drops on their way. drop: a forced aimed drop to the
        /// typing player, free, no clock, any level; fail: every drop on its way fails now (its Influence and clock back).
        /// Round MILv: voice [say &lt;moment&gt; [force] | contact reset] - GRANITE's voice (ScMilVoice.ConsoleCmd).
        /// Round MIL2: rep sets the points (0 to the top level's threshold; a level reached or lost is told as in play); contract
        /// [list | roll | done &lt;slot&gt; | fail &lt;slot&gt; | spawn &lt;slot&gt;] - the day's board (ScMilContracts.ConsoleCmd).
        /// Round MIL4: recon [start | stop | status] (ScMilRecon.ConsoleCmd), overwatch [send | end | lose | status]
        /// (ScMilOverwatch.ConsoleCmd) and armor - what the three armor-set settings pick in this game (ScArmorSets.Describe).
        /// Round MIL5: drone [status | check [x z] | strike [x z] [force] | show [scale] [x z]] (ScMilDrone.ConsoleCmd; show: round MIL5a).
        /// Round MIL6: patrol [status | spawn [ghillie] | roll | here | go | walk | back | end | reset | gear] (ScBands.PatrolCommand).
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
                    if (!int.TryParse(a, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) { output("[SC] usage: sc mil rep <n | +n | -n> (points, 0-" + RepTop + ")"); return; }
                    long target = rel ? (long)Rep(c) + n : n;
                    int made = AddRep((int)Math.Max(0L, Math.Min(RepTop, target)) - Rep(c), "scMilWhyConsole", "sc mil rep " + a);
                    output("[SC] GRANITE reputation " + Rep(c) + " of " + RepTop + " (level " + LevelWords(LevelOf(Rep(c))) + ")" + (made == 0 ? " - unchanged" : ""));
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
                    output("[SC] GRANITE's clocks reset: the standard drop, supply, weapon and vehicle drops, recon, Overwatch and the drone strike are ready");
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
                    int tier;                                                       // round MIL3: weapons and vehicles
                    if ((cat == "weapon" || cat == "weapons") && p.Count > 3 && int.TryParse(p[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out tier)
                        && tier >= 1 && tier <= ScMilDrops.WeaponTiers)
                    {
                        output("[SC] " + ScMilDrops.Forced(me, ScMilDrops.CatWeapons, tier));
                        return;
                    }
                    if (cat == "vehicle" && p.Count > 3)
                    {
                        output("[SC] " + ScMilDrops.Forced(me, ScMilDrops.CatVehicle, 0, p[3]));
                        return;
                    }
                    output("[SC] usage: sc mil drop <standard | supplies [food|water|meds|ammo|mats|fuel|luxury] | weapon <1-" + ScMilDrops.WeaponTiers
                           + "> | vehicle <placeable item>> - forced and free, lands by you (sc mil vehicles lists the vehicles)");
                    return;
                }
                case "vehicles":                                                    // round MIL3
                    foreach (string line in ScMilLineup.ConsoleLines()) output("[SC] " + line);       // round VS1: the lineup first
                    foreach (string line in ScMilVehicles.ConsoleLines()) output("[SC] " + line);
                    return;
                case "lineup":                                                      // round VS1: the vehicle lineup
                {
                    string a = p.Count > 2 ? p[2].ToLowerInvariant() : "";
                    if (a == "next") ScMilLineup.Next();
                    else if (a == "reset") ScMilLineup.ResetOffset();
                    else if (a.Length > 0) { output("[SC] usage: sc mil lineup [next | reset] - next: the next period's vehicles now (until the world is left); reset: the day's again"); return; }
                    if (a.Length > 0) ScLog.Out("military: sc mil lineup " + a + " - the vehicle lineup is period " + ScMilLineup.Period() + " now (offset " + ScMilLineup.Offset + ")");
                    foreach (string line in ScMilLineup.ConsoleLines()) output("[SC] " + line);
                    return;
                }
                case "fail":
                    output("[SC] " + ScMilDrops.FailAll("sc mil fail") + " drop(s) on their way failed (their Influence and clocks back)");
                    return;
                case "voice":                                                       // round MILv
                    ScMilVoice.ConsoleCmd(p, output, me);
                    return;
                case "contract":                                                    // round MIL2
                case "contracts":
                    ScMilContracts.ConsoleCmd(p, output, me);
                    return;
                case "intro":                                                       // round MILi
                    ScMilIntro.ConsoleCmd(p, output, me);
                    return;
                case "recon":                                                       // round MIL4
                    ScMilRecon.ConsoleCmd(p, output, me);
                    return;
                case "overwatch":                                                   // round MIL4
                case "ow":
                    ScMilOverwatch.ConsoleCmd(p, output, me);
                    return;
                case "drone":                                                       // round MIL5
                    ScMilDrone.ConsoleCmd(p, output, me);
                    return;
                case "patrol":                                                      // round MIL6
                case "patrols":
                    ScBands.PatrolCommand(p, output, me);
                    return;
                case "armor":                                                       // round MIL4: the armor-set settings' answers
                    foreach (string line in ScArmorSets.Describe("MilitaryIntroArmor", ScConfig.MilitaryIntroArmor)) output("[SC] " + line);
                    foreach (string line in ScArmorSets.Describe("MilitaryOverwatchArmor", ScConfig.MilitaryOverwatchArmor)) output("[SC] " + line);
                    foreach (string line in ScArmorSets.Describe("MilitarySoldierArmor", ScConfig.MilitarySoldierArmor)) output("[SC] " + line);
                    return;
                default:
                    output("[SC] usage: sc mil [rep <n|+n|-n> | freeze [days|off] | clocks reset | drop <standard | supplies [resource] | weapon <1-3> | vehicle <item>> | fail | vehicles | lineup [next | reset]"
                           + " | voice [say <moment> [force] | contact reset] | contract [list | roll | done <slot> | fail <slot> | spawn <slot>]"
                           + " | intro [start [here] | skip | reset | granite] | recon [start | stop | status] | overwatch [send | end | lose | status] | drone [status | check [x z] | strike [x z] [force] | show [scale] [x z]] | armor]");
                    return;
            }
        }

        /// <summary>sc mil's answer: the standing, the passive gains today, the freeze, the clocks, the drops on their way, the counters, the board.</summary>
        private static List<string> StatusLines(Community c)
        {
            var o = new List<string>();
            int rep = Rep(c), level = LevelOf(rep);
            o.Add("GRANITE (" + ScRegistry.Current.Label + "): " + (ScConfig.Military ? "on" : "OFF (Military false)") + " - level " + LevelWords(level) + ", reputation "
                  + rep + (level < LevelCount ? " (level " + (level + 1) + " at " + LevelStart(level + 1) + ")" : " (the top)") + " of " + RepTop
                  + (c.Mil.Rep < 0 ? ", the start value: never changed" : "") + (c.Mil.Rep > RepTop ? ", saved " + c.Mil.Rep + " (above the top: read as the top)" : "")
                  + "; levels from " + ScConfig.LevelsText());
            o.Add("passive today (day " + ScEncRequests.Now + "): +" + (c.Mil.PassDay == ScEncRequests.Now ? c.Mil.PassGained : 0) + " of " + ScConfig.MilitaryPassiveCap);
            int fh = FrozenHours(c);
            o.Add("freeze: " + (fh > 0 ? fh + " h left" : "none"));
            o.Add("clocks: standard drop " + ClockWords(c.RadioNextDrop) + ", supplies " + ClockWords(Clock(c, ScMilDrops.KindSupplies))
                  + ", weapons " + ClockWords(Clock(c, ScMilDrops.KindWeapons)) + ", vehicles " + ClockWords(Clock(c, ScMilDrops.KindVehicle))   // round MIL3
                  + ", recon " + ClockWords(Clock(c, ScMilRecon.Kind)) + ", Overwatch " + ClockWords(Clock(c, ScMilOverwatch.Kind))             // round MIL4
                  + ", drone strike " + ClockWords(Clock(c, ScMilDrone.Kind))                                                                  // round MIL5
                  + ", a patrol's walk " + ClockWords(Clock(c, ScMilPatrol.WalkClock)));                                                       // round MIL6
            o.Add("on their way: " + (c.Mil.Calls.Count == 0 ? "none" : ""));
            foreach (ScMilCall k in c.Mil.Calls) o.Add("  " + ScMilDrops.Describe(k));
            var st = new StringBuilder();
            foreach (KeyValuePair<string, int> kv in c.Mil.Stats) st.Append(st.Length > 0 ? ", " : "").Append(kv.Key).Append(' ').Append(kv.Value);
            o.Add("counters: " + (st.Length > 0 ? st.ToString() : "none"));
            o.Add("voice: " + (ScMilVoice.On ? "on" : "off") + ", first contact " + (c.Mil.Contact ? "made" : "not yet") + " (sc mil voice for more)");   // round MILv
            o.Add(ScMilIntro.StatusLine(ScRegistry.Current));                    // round MILi
            o.AddRange(ScMilRecon.StatusLines());                               // round MIL4
            o.AddRange(ScMilOverwatch.StatusLines(ScRegistry.Current));
            o.AddRange(ScMilDrone.StatusLines());                               // round MIL5
            o.Add(ScBands.PatrolLine() + "; " + ScMilPatrol.Report());           // round MIL6
            ScMilContracts.StatusLines(c, o);                                   // round MIL2: the day's board
            ScMilPilot.StatusLines(ScCommunity.World, ScRegistry.Current, o);    // round MIL6b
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
            if (m.Ow.Stage != ScMilOverwatch.StageNone) return true;            // round MIL4: a loan under way (a refund may be owed)
            if (m.Strike != null) return true;                                 // round MIL5: a drone strike paid for (a refund may be owed)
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
