using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round MILi: one community's military intro (ScMilIntro), saved as [community] milintro= (the server's only). Known: the
    /// state was read from the save or decided at the community's first look (an older save's community, with GRANITE state
    /// of its own, is decided as contacted then: Legacy).
    /// </summary>
    public sealed class ScMilIntroState
    {
        public bool Known;
        /// <summary>ScMilIntro.Stage*.</summary>
        public int Stage;
        /// <summary>Contacted before round MILi (the save held GRANITE state): Done with no intro.</summary>
        public bool Legacy;
        /// <summary>Scheduled: the world time the distress call goes out; Cleared: the world time he leaves unthanked.</summary>
        public ulong Due;
        /// <summary>Calling: the day of the next morning repeat.</summary>
        public int RepeatDay = -1;
        /// <summary>The building (its POI key, footprint and name), once the call names it.</summary>
        public bool HasPoi;
        public Vector3i Poi, Size;
        public string Building = "";
        /// <summary>The fight: how many zombies in all, how many are dead.</summary>
        public int Total, Killed;
        /// <summary>The soldier's entity id (-1: no body made yet, or gone).</summary>
        public int SoldierId = -1;
        /// <summary>His rounds were cut to MilitaryIntroAmmo (once per body).</summary>
        public bool Ammo;
        /// <summary>He left with nobody talking to him (GRANITE calls all the same).</summary>
        public bool Unthanked;
        /// <summary>GraniteDue: the day GRANITE's call comes (its morning).</summary>
        public int GraniteDay = -1;

        public void Clear()
        {
            Stage = ScMilIntro.StageNone;
            Legacy = Ammo = Unthanked = HasPoi = false;
            Due = 0UL;
            RepeatDay = GraniteDay = -1;
            Poi = Size = Vector3i.zero;
            Building = "";
            Total = Killed = 0;
            SoldierId = -1;
        }
    }

    /// <summary>
    /// Round MILi (research/mil/MIL_DESIGN.md section 9): GRANITE's first contact - the stranded soldier. GRANITE is locked until
    /// this is done (Contacted: no aimed or supply drops, no contracts, no passive reputation, no GRANITE voice; vanilla's air
    /// drop by plane works as before). The flow, per community, on the server:
    ///   None       the first time the community's radio (its land claim) has power: the distress call is scheduled
    ///              MilitaryIntroDelayHours later, and never before MilitaryIntroDelayDays after the community started (round LC3:
    ///              a community starts with power on its claim, so its radio is on from the first hour) (Scheduled).
    ///   Scheduled  due, no blood moon, the radio on: a building is picked (ScInfestations.IntroCandidate: uncleared, not
    ///              quest-locked, no trader, MilitaryIntroMin..Max from home), the scout's distress call goes out on the
    ///              radio with its message, and the building is marked (Calling).
    ///   Calling    each morning (MilitaryIntroMorningHour) the call again; a community player within EnclaveSpawnRange: the
    ///              soldier is made in the building (a man, never named; an armor set, the intro gun, few rounds, random
    ///              melee; essential: SC's downed state, never a real death); a community player within
    ///              MilitaryIntroFollowRange of him (or in the building): he follows them, the fight starts (Fighting).
    ///   Fighting   MilitaryIntroZombies game-stage zombies come at the building (at most MilitaryIntroZombiesAlive at once);
    ///              his lines when he goes down and is revived; all dead: his cleared line (Cleared).
    ///   Cleared    "Talk to the soldier.": the thanks (the dialog's mil.intro.thanks op, Thanked); nobody talks to him in
    ///              MilitaryIntroLeaveHours: he leaves all the same.
    ///   Thanked    the talk closed: he stops following and walks away (Departing), removed out of sight or far.
    ///   GraniteDue the next morning: GRANITE's intro call (mil.firstcontact.intro, its message) - first contact (milcontact);
    ///              the Military tab opens at the start reputation (Done).
    /// The soldier's body carries sc_soldier (his community + 1) and sc_soldier_st (1 waiting or fighting, 2 cleared, 3 thanked
    /// or leaving), both synced: the dialog's phases (DialogRequirementScMilSoldier) read them on every machine. The zombies are
    /// never saved (Dynamic): a fight loaded again spawns the ones left. Main thread; the ticker, each community online in its
    /// scope.
    /// </summary>
    public static class ScMilIntro
    {
        public const int StageNone = 0, StageScheduled = 1, StageCalling = 2, StageFighting = 3, StageCleared = 4, StageThanked = 5,
                         StageDeparting = 6, StageGraniteDue = 7, StageDone = 8;
        private static readonly string[] StageNames = { "none", "scheduled", "calling", "fighting", "cleared", "thanked", "departing", "granite due", "done" };

        /// <summary>His community + 1 (synced): the body is the soldier's.</summary>
        public const string SoldierCvar = "sc_soldier";
        /// <summary>1 waiting or fighting, 2 cleared (the thanks), 3 thanked or leaving (synced): the dialog's phase.</summary>
        public const string StageCvar = "sc_soldier_st";
        /// <summary>His name (a Localization key, saved with the body): never a person's name.</summary>
        public const string NameKey = "scMiliSoldier";
        /// <summary>The dialog's thanks (DialogActionScMilSoldierThanked): ints 0 the soldier's entity id.</summary>
        public const string OpThanks = "mil.intro.thanks";
        /// <summary>The gun when MilitaryIntroGun is no item: the game's Tactical Assault Rifle.</summary>
        public const string DefaultGun = "gunMGT2TacticalAR";

        // the scout's lines (ScVoiceLines.Scout; Resources/MilitaryVoices/male_Soldier_Scout)
        public const string LineDistress = "mili.distress.1";
        public const string LineRepeat = "mili.distress.repeat.1";
        public const string LineArrive = "mili.arrive.1";
        public const string LineDown = "mili.down.1";
        public const string LineRevived = "mili.revived.1";
        public const string LineCleared = "mili.cleared.1";
        public const string LineThanks = "mili.thanks.1";
        public const string LineGoodbye = "mili.goodbye.1";

        private const float TickSeconds = 1f;
        /// <summary>The building's chunks settled this long before he is made (as a favor's partner).</summary>
        private const float SettleSeconds = 3f;
        /// <summary>After a refusal for a player's view, no spot search for this long.</summary>
        private const float ViewBackoffSeconds = 5f;
        /// <summary>His body not found this long with a community player by the building: a loaded one is looked for, else made again.</summary>
        private const float LostSeconds = 20f;
        /// <summary>The zombies come up out of a ring this far beyond the building's edge (meters), never nearer a player than MinPlayerRange.</summary>
        private const float RingMin = 25f, RingMax = 45f, MinPlayerRange = 15f;
        /// <summary>One zombie at most this often (real seconds).</summary>
        private const float SpawnGapSeconds = 1.5f;
        /// <summary>A zombie with no target is sent at him (or the nearest player) again this often (real seconds).</summary>
        private const float SteerSeconds = 10f;
        /// <summary>Farther than this from the building, the zombies come at him where he is (a leader who led him away).</summary>
        private const float AnchorRange = 60f;
        /// <summary>Thanked: he leaves this long after the thanks at the soonest, once the talk is closed (real seconds).</summary>
        private const float ThanksHoldSeconds = 8f;
        /// <summary>Departing: he walks at least this long (real seconds), then goes out of every player's sight or this far from all.</summary>
        private const float WalkSeconds = 6f, GoneRange = 80f, WalkCapSeconds = 300f;
        /// <summary>His walk away: this far out from the nearest player, a new step this often.</summary>
        private const float AwayDistance = 150f, StepSeconds = 5f;
        /// <summary>
        /// Round MILi review (L4): he could not be made this many times for a reason that will not pass by itself (no spot, no
        /// class, the spawn failed), or for any reason this long (real seconds) with a community player near: another building.
        /// </summary>
        private const int RepickTries = 5;
        private const float RepickSeconds = 600f;
        /// <summary>The review's N1: the thanks counts from a player this near him (meters).</summary>
        private const float ThanksRange = 10f;
        /// <summary>The armor's quality.</summary>
        private const int ArmorQuality = 3;
        private const ulong TicksPerHour = 1000UL;
        private static readonly Vector3 Nudge = new Vector3(0f, 0.002f, 0f);

        /// <summary>Session state per community (never saved): the zombies alive, timers, the host's own marker.</summary>
        private sealed class Run
        {
            public float NextTick, SettledSince = -1f, ViewWaitUntil, LostSince = -1f, NextSpawn, NextSteer, ThankedAt = -1f,
                         DepartAt = -1f, NextStep, TalkClosedAt = -1f;
            public readonly List<int> Zombies = new List<int>();
            public bool WasDown, DownKnown;
            /// <summary>L4: his make's failures in a row that will not pass by themselves, and since when it has failed at all.</summary>
            public int MakeFails;
            public float MakeFailSince = -1f;
            public Vector3 AwayTo;
            public NavObject Marker;
            public string MarkerName;
        }

        private static readonly Dictionary<int, Run> runs = new Dictionary<int, Run>();
        private static int made, spawned, adopted, repicked, realDeaths;
        /// <summary>L1: the soldier bodies whose real death was handled (SetDead runs again for every hit on a dead body).</summary>
        private static readonly HashSet<int> diedHandled = new HashSet<int>();

        /// <summary>Per world (ModApi): the session state starts over (the host's own markers go with the world).</summary>
        public static void Reset()
        {
            runs.Clear();
            made = spawned = adopted = repicked = realDeaths = 0;
            diedHandled.Clear();
            scoutRows = null;
        }

        private static Run RunOf(int cid)
        {
            Run r;
            if (!runs.TryGetValue(cid, out r)) runs[cid] = r = new Run();
            return r;
        }

        // ------------------------------------------------------------------ contact (the gates) ----

        /// <summary>
        /// The scope's community has GRANITE's contact (the gates: drops beyond the plane, contracts, passive reputation, GRANITE's
        /// voice, the Military tab). True with MilitaryIntro off, for a personal record, and on a client (the server decides; the
        /// tab reads the view's mc).
        /// </summary>
        public static bool Contacted()
        {
            if (!ScCommunity.IsHost || !ScRegistry.Loaded) return true;
            return Contacted(ScRegistry.Current);
        }

        public static bool Contacted(CommunityState cs)
        {
            if (!ScConfig.MilitaryIntro || cs == null || cs.Personal) return true;
            ScMilIntroState s = cs.Community.Mil.Intro;
            if (s.Known) return s.Stage == StageDone;
            return HasLegacy(cs.Community.Mil);            // not looked at yet: an older save's GRANITE state counts
        }

        /// <summary>The save holds GRANITE state of a community from before round MILi (reputation, first contact, drops, counters, a board, a freeze, clocks, passive gains).</summary>
        private static bool HasLegacy(ScMilState m)
        {
            return m.Rep >= 0 || m.Contact || m.Calls.Count > 0 || m.Stats.Count > 0 || m.Board.Count > 0 || m.BoardDay >= 0 || m.FreezeUntil > 0UL
                   || m.Clocks.Count > 0 || m.PassDay >= 0;
        }

        // ------------------------------------------------------------------ the soldier's body (every machine) ----

        /// <summary>The soldier's body (sc_soldier above 0, synced: true on a client too).</summary>
        public static bool IsSoldierBody(EntityAlive e)
        {
            return e != null && e.Buffs != null && e.Buffs.GetCustomVar(SoldierCvar) > 0f;
        }

        /// <summary>
        /// Patches_Downed: the soldier is always downed, never killed - and 0-XNPCCore's fragile window after a revive
        /// (SdcsDownedRedown: a second down within it is a real death) is cleared each time it asks. True for his body.
        /// </summary>
        public static bool Essential(EntityAlive npc)
        {
            if (!IsSoldierBody(npc)) return false;
            try
            {
                if (npc.Buffs.GetCustomVar("SdcsDownedRedown") > 0f) npc.Buffs.SetCustomVar("SdcsDownedRedown", 0f);
                ClearLoot(npc);                                  // L1: nothing for 0-SCore's own death drop, should a kill get through
            }
            catch (Exception e) { ScLog.Once("mil-intro-redown", e); }
            return true;
        }

        /// <summary>
        /// The review's L1: 0-SCore's V4 loot container emptied (its SetDead drops it as a backpack when the leader is the local
        /// player). SC never puts anything in his; a cheap check, from Essential and his body's tick.
        /// </summary>
        private static void ClearLoot(EntityAlive npc)
        {
            EntityAliveSDXV4 v4 = npc as EntityAliveSDXV4;
            if (v4 != null && v4.lootContainer != null && !v4.lootContainer.IsEmpty()) v4.lootContainer.SetEmpty();
        }

        /// <summary>
        /// The review's L1 (Patches_Npc.Patch_SetDead, before SC's own drop): a real death of the soldier - 0-XNPCCore's downed
        /// catch lets some kills through (downs off, a marked kill, disintegrated or dismembered). Nothing drops and nothing can be
        /// farmed: his bag, his window and the loot container are emptied, never dropped; no member death, no Influence. Logged
        /// once per body as a warning; ScMilIntro's tick makes him again. True for his body (the caller skips the rest).
        /// </summary>
        internal static bool OnBodyDied(EntityAlive e)
        {
            if (!IsSoldierBody(e)) return false;
            try
            {
                ClearLoot(e);
                if (e.bag != null) e.bag.Clear();
                if (HarvestManager.Has(e.entityId))
                {
                    SCoreLootContainer window = HarvestManager.GetOrCreate(e.entityId);
                    if (window != null && !window.IsEmpty()) window.SetEmpty();
                    HarvestManager.Remove(e.entityId);
                }
                if (diedHandled.Add(e.entityId))
                {
                    realDeaths++;
                    ScLog.Warn("military intro: the soldier (entity " + e.entityId + ") died a real death (0-XNPCCore's downed state let the kill through) -"
                               + " nothing dropped; he is made again near his building (round MILi)");
                }
            }
            catch (Exception ex) { ScLog.Once("mil-intro-died", ex); }
            return true;
        }

        /// <summary>The dialog's phase on his body: 1 waiting or fighting, 2 cleared, 3 thanked or leaving; 0 none.</summary>
        public static int TalkStage(EntityAlive npc)
        {
            if (!IsSoldierBody(npc)) return 0;
            return Mathf.RoundToInt(npc.Buffs.GetCustomVar(StageCvar));
        }

        // ------------------------------------------------------------------ the save ----

        /// <summary>milintro=: st:&lt;stage&gt; then ';' and name:value pairs (the building's name %-escaped). Server only.</summary>
        internal static void Write(Community c, StringBuilder sb)
        {
            if (c == null || sb == null) return;
            ScMilIntroState s = c.Mil.Intro;
            if (!s.Known) return;
            var o = new StringBuilder();
            o.Append("st:").Append(Num(s.Stage));
            if (s.Legacy) o.Append(";leg:1");
            if (s.Due > 0UL) o.Append(";due:").Append(s.Due.ToString(CultureInfo.InvariantCulture));
            if (s.RepeatDay >= 0) o.Append(";rep:").Append(Num(s.RepeatDay));
            if (s.HasPoi) o.Append(";poi:").Append(V(s.Poi)).Append(";size:").Append(V(s.Size)).Append(";bld:").Append(ScInfluence.Esc(s.Building ?? ""));
            if (s.Total > 0) o.Append(";tot:").Append(Num(s.Total)).Append(";kil:").Append(Num(s.Killed));
            if (s.SoldierId >= 0) o.Append(";sol:").Append(Num(s.SoldierId));
            if (s.Ammo) o.Append(";amm:1");
            if (s.Unthanked) o.Append(";unth:1");
            if (s.GraniteDay >= 0) o.Append(";gd:").Append(Num(s.GraniteDay));
            sb.AppendLine("milintro=" + o);
        }

        /// <summary>milintro= into the community. A part that does not read is skipped (logged); unknown parts are a later build's.</summary>
        internal static void Parse(Community c, string val)
        {
            if (c == null) return;
            ScMilIntroState s = c.Mil.Intro;
            s.Clear();
            s.Known = true;
            foreach (string part in (val ?? "").Split(';'))
            {
                int colon = part.IndexOf(':');
                if (colon <= 0) { if (part.Trim().Length > 0) Bad(part); continue; }
                string k = part.Substring(0, colon).Trim(), v = part.Substring(colon + 1).Trim();
                int n;
                ulong u;
                switch (k)
                {
                    case "st": if (I(v, out n) && n >= StageNone && n <= StageDone) s.Stage = n; else Bad(part); break;
                    case "leg": s.Legacy = v == "1"; break;
                    case "due": if (ulong.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out u)) s.Due = u; else Bad(part); break;
                    case "rep": if (I(v, out n)) s.RepeatDay = n; else Bad(part); break;
                    case "poi": if (Vec(v, out s.Poi)) s.HasPoi = true; else Bad(part); break;
                    case "size": if (!Vec(v, out s.Size)) Bad(part); break;
                    case "bld": s.Building = ScInfluence.Unesc(v); break;
                    case "tot": if (I(v, out n)) s.Total = Math.Max(0, n); else Bad(part); break;
                    case "kil": if (I(v, out n)) s.Killed = Math.Max(0, n); else Bad(part); break;
                    case "sol": if (I(v, out n)) s.SoldierId = n; else Bad(part); break;
                    case "amm": s.Ammo = v == "1"; break;
                    case "unth": s.Unthanked = v == "1"; break;
                    case "gd": if (I(v, out n)) s.GraniteDay = n; else Bad(part); break;
                }
            }
            // a stage that needs the building without one (a save edited by hand): the call again
            if (!s.HasPoi && s.Stage >= StageCalling && s.Stage <= StageCleared) { s.Stage = StageScheduled; s.Due = 0UL; }
        }

        private static void Bad(string part) { ScLog.Warn("registry: milintro part '" + part + "' does not read - skipped (round MILi)"); }
        private static string Num(int n) { return n.ToString(CultureInfo.InvariantCulture); }
        private static bool I(string s, out int n) { return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out n); }
        private static string V(Vector3i v) { return Num(v.x) + "," + Num(v.y) + "," + Num(v.z); }

        private static bool Vec(string s, out Vector3i v)
        {
            v = Vector3i.zero;
            string[] f = s.Split(',');
            int x, y, z;
            if (f.Length != 3 || !I(f[0].Trim(), out x) || !I(f[1].Trim(), out y) || !I(f[2].Trim(), out z)) return false;
            v = new Vector3i(x, y, z);
            return true;
        }

        // ------------------------------------------------------------------ the tick (the server) ----

        /// <summary>The ticker, each community online in its scope, once a second. Never throws.</summary>
        public static void Tick(World w, EntityPlayer player)
        {
            try
            {
                if (!ScCommunity.IsHost || w == null || !ScRegistry.Loaded) return;
                CommunityState cs = ScRegistry.Current;
                if (cs == null || cs.Personal) return;          // a personal record has no radio (and no GRANITE)
                Run run = RunOf(cs.Id);
                float real = Time.unscaledTime;
                if (real < run.NextTick) return;
                run.NextTick = real + TickSeconds;
                ScMilIntroState s = cs.Community.Mil.Intro;
                if (!s.Known)
                {
                    // the first look at this community: an older save's GRANITE state is its contact (no intro)
                    s.Clear();
                    s.Known = true;
                    if (HasLegacy(cs.Community.Mil))
                    {
                        s.Stage = StageDone;
                        s.Legacy = true;
                        ScLog.Out("military intro: " + cs.Label + " had GRANITE's contact before round MILi - no intro");
                    }
                    ScRegistry.SaveAtomic();
                }
                if (!ScConfig.Military)
                {
                    // GRANITE off: an intro under way ends, and starts over when GRANITE is back
                    if (s.Stage > StageNone && s.Stage < StageDone) End(w, cs, s, run, StageNone, "Military is off");
                    return;
                }
                if (!ScConfig.MilitaryIntro)
                {
                    // the intro off: contact for good (a later switch on never runs it; sc mil intro reset does)
                    if (s.Stage != StageDone) End(w, cs, s, run, StageDone, "MilitaryIntro is off");
                    return;
                }
                switch (s.Stage)
                {
                    case StageNone: TickNone(w, cs, s); break;
                    case StageScheduled: TickScheduled(w, cs, s); break;
                    case StageCalling: TickCalling(w, cs, s, run, real); break;
                    case StageFighting: TickFighting(w, cs, s, run, real); break;
                    case StageCleared: TickCleared(w, cs, s, run, real); break;
                    case StageThanked: TickThanked(w, cs, s, run, real); break;
                    case StageDeparting: TickDeparting(w, cs, s, run, real); break;
                    case StageGraniteDue: TickGranite(w, cs, s); break;
                }
                HostMarker(cs, s, run);
            }
            catch (Exception e)
            {
                ScLog.Once("mil-intro-tick", e);
            }
        }

        private static ulong Now(World w) { return w.worldTime; }
        private static int Day(World w) { return GameUtils.WorldTimeToDays(w.worldTime); }
        private static int Hour(World w) { return GameUtils.WorldTimeToHours(w.worldTime); }

        /// <summary>The radio has power for the first time: the call is scheduled.</summary>
        private static void TickNone(World w, CommunityState cs, ScMilIntroState s)
        {
            if (!ScOutposts.RadioOnlineAnywhere()) return;
            int lo = ScConfig.MilitaryIntroDelayHoursMin, hi = Math.Max(lo, ScConfig.MilitaryIntroDelayHoursMax);
            GameRandom rnd = w.GetGameRandom();
            int minutes = lo * 60 + (hi > lo ? rnd.RandomRange(0, (hi - lo) * 60 + 1) : 0);
            s.Stage = StageScheduled;
            // round LC3: counted from the community's start (one from before the round has no start: from now); with the world clock set
            // back since then it is counted from now
            ulong now = Now(w), from = now, founded = cs.Community.FoundedAt;
            if (founded > 0UL) from = Math.Max(now, Math.Min(founded, now) + (ulong)Math.Max(0, ScConfig.MilitaryIntroDelayDays) * 24UL * TicksPerHour);
            s.Due = from + (ulong)minutes * TicksPerHour / 60UL;
            ScRegistry.SaveAtomic();
            ScLog.Out("military intro: " + cs.Label + "'s radio has power - the distress call in " + ((s.Due - now) / (float)TicksPerHour).ToString("0.#", CultureInfo.InvariantCulture)
                      + " game hour(s) (round MILi)");
        }

        /// <summary>Due: a building, the call. Never during a blood moon (it waits until after), never with the radio off.</summary>
        private static void TickScheduled(World w, CommunityState cs, ScMilIntroState s)
        {
            if (Now(w) < s.Due || ScBaseAttack.BloodMoonWindow(w) || !ScOutposts.RadioOnlineAnywhere()) return;
            string why;
            if (!StartCall(w, cs, s, null, out why))
            {
                s.Due = Now(w) + TicksPerHour;               // again in an hour
                ScRegistry.SaveAtomic();
                ScLog.Out("military intro: " + cs.Label + "'s distress call waits an hour: " + why);
            }
        }

        /// <summary>The call: a building (pe, or IntroCandidate's), the scout's distress call and its message (Calling). False and why: none.</summary>
        private static bool StartCall(World w, CommunityState cs, ScMilIntroState s, PoiEntry pe, out string why)
        {
            why = null;
            if (pe == null)
            {
                int min = ScConfig.MilitaryIntroMin, max = Math.Max(min, ScConfig.MilitaryIntroMax);
                pe = ScInfestations.IntroCandidate(w.GetGameRandom(), min, max, out why);
                if (pe == null) return false;
            }
            s.HasPoi = true;
            s.Poi = pe.Key;
            s.Size = pe.Size;
            s.Building = ScQuests.SafeName(pe.Pi != null ? ScSecurity.DisplayName(pe.Pi) : pe.Display) ?? "";
            s.Total = Math.Max(1, ScConfig.MilitaryIntroZombies);
            s.Killed = 0;
            s.SoldierId = -1;
            s.Ammo = s.Unthanked = false;
            s.Stage = StageCalling;
            s.RepeatDay = Day(w) + 1;
            ScRegistry.SaveAtomic();
            Distress(cs, s, false);
            ScLog.Out("military intro: " + cs.Label + " hears the distress call - the soldier is in " + s.Building + " at " + s.Poi + ", " + DistanceText(s)
                      + " from home (round MILi)");
            return true;
        }

        /// <summary>The scout's distress call on the radio (repeat: the morning's) and its message to the whole community.</summary>
        private static void Distress(CommunityState cs, ScMilIntroState s, bool repeat)
        {
            if (repeat) ScPlayers.TellCommunityKey("scMiliRepeat", "", s.Building);
            else ScPlayers.TellCommunityKey("scMiliDistress", "", s.Building, DistanceText(s));
            Radio(repeat ? LineRepeat : LineDistress);
        }

        /// <summary>The building's distance from home in meters, rounded to ten (the message's {distance}: "{1} m").</summary>
        private static string DistanceText(ScMilIntroState s)
        {
            if (!ScZone.HasHome) return "?";
            Vector3i h = ScZone.Home;
            Vector3 c = Center(s);
            float d = Mathf.Sqrt((c.x - h.x) * (c.x - h.x) + (c.z - h.z) * (c.z - h.z));
            return (Mathf.RoundToInt(d / 10f) * 10).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>The building's footprint center, at its base.</summary>
        private static Vector3 Center(ScMilIntroState s)
        {
            return new Vector3(s.Poi.x + Math.Max(1, s.Size.x) * 0.5f, s.Poi.y, s.Poi.z + Math.Max(1, s.Size.z) * 0.5f);
        }

        /// <summary>Within the building's footprint (flat), grown by margin meters.</summary>
        private static bool InBuilding(ScMilIntroState s, Vector3 p, float margin)
        {
            return p.x >= s.Poi.x - margin && p.x <= s.Poi.x + Math.Max(1, s.Size.x) + margin && p.z >= s.Poi.z - margin && p.z <= s.Poi.z + Math.Max(1, s.Size.z) + margin;
        }

        /// <summary>
        /// Calling: the morning repeat; the soldier made when a community player comes near the building; a community player in
        /// his area: he follows them and the fight starts.
        /// </summary>
        private static void TickCalling(World w, CommunityState cs, ScMilIntroState s, Run run, float real)
        {
            int day = Day(w);
            if (day >= s.RepeatDay && Hour(w) >= ScConfig.MilitaryIntroMorningHour && !ScBaseAttack.BloodMoonWindow(w) && ScOutposts.RadioOnlineAnywhere())
            {
                s.RepeatDay = day + 1;
                ScRegistry.SaveAtomic();
                Distress(cs, s, true);
                ScLog.Out("military intro: " + cs.Label + " hears the soldier's call again (day " + day + ")");
            }
            EntityAlive npc = Body(w, cs, s, run, real);
            if (npc == null) return;
            DownWatch(npc, run, true);                         // the review's L3: a down before anyone arrives is said too
            // L3: arriving counts while he is down (the player arrives, then revives him)
            EntityPlayer p = Arriving(w, cs, s, npc);
            if (p != null) Arrive(w, cs, s, run, npc, p);
        }

        /// <summary>A community player in his area: within MilitaryIntroFollowRange of him, or in the building with him.</summary>
        private static EntityPlayer Arriving(World w, CommunityState cs, ScMilIntroState s, EntityAlive npc)
        {
            EntityPlayer best = null;
            float bd = float.MaxValue;
            foreach (EntityPlayer p in ScPlayers.Community(cs.Id))
            {
                if (p == null || p.IsDead()) continue;
                float d = ScRunners.XZ(p.position, npc.position);
                bool inside = InBuilding(s, p.position, 1f) && InBuilding(s, npc.position, 1f) && Mathf.Abs(p.position.y - npc.position.y) < 6f;
                if ((d <= ScConfig.MilitaryIntroFollowRange || inside) && d < bd) { best = p; bd = d; }
            }
            return best;
        }

        /// <summary>He follows the player (a hire of SC's own: no contract, no bill, he never joins), says his line, the fight starts.</summary>
        private static void Arrive(World w, CommunityState cs, ScMilIntroState s, Run run, EntityAlive npc, EntityPlayer p)
        {
            Hire(npc, p);
            s.Stage = StageFighting;
            run.Zombies.Clear();
            run.NextSpawn = Time.unscaledTime + 2f;
            ScRegistry.SaveAtomic();
            bool down = ScDowned.IsDown(npc);
            Speak(npc, down ? LineDown : LineArrive);          // L3: found lying down - his down line, and the revive hint
            TellNear(cs, npc.position, "scMiliArrive");
            if (down) TellNear(cs, npc.position, "scMiliDown");
            ScLog.Out("military intro: the soldier (entity " + npc.entityId + ") is with " + p.PlayerDisplayName + " - the fight starts: " + (s.Total - s.Killed)
                      + " zombie(s) (round MILi)");
        }

        /// <summary>The fight: the dead counted, the rest spawned and steered at him, his downs and revives, all dead: cleared.</summary>
        private static void TickFighting(World w, CommunityState cs, ScMilIntroState s, Run run, float real)
        {
            EntityAlive npc = Body(w, cs, s, run, real);
            // the dead are counted whether or not he is loaded
            for (int i = run.Zombies.Count - 1; i >= 0; i--)
            {
                EntityAlive z = w.GetEntity(run.Zombies[i]) as EntityAlive;
                if (z == null) { run.Zombies.RemoveAt(i); continue; }        // gone (unloaded, despawned): spawned again
                if (z.IsDead())
                {
                    run.Zombies.RemoveAt(i);
                    s.Killed++;
                    ScRegistry.SaveAtomic();
                }
            }
            // the review's L2: with enemy spawning off (EntityFactory.EnemySpawnMode) none can come - the ones not in the world
            // count as dead, so the fight ends once those still standing are dead
            int unspawned = s.Total - s.Killed - run.Zombies.Count;
            if (unspawned > 0 && !EntityFactory.EnemySpawnMode)
            {
                s.Killed += unspawned;
                ScRegistry.SaveAtomic();
                ScLog.Warn("military intro: enemy spawning is off - " + unspawned + " zombie(s) of " + cs.Label + "'s fight counted as dead (round MILi)");
            }
            if (s.Killed >= s.Total)
            {
                s.Killed = s.Total;
                s.Stage = StageCleared;
                s.Due = Now(w) + (ulong)Math.Max(1, ScConfig.MilitaryIntroLeaveHours) * TicksPerHour;
                if (npc != null) ScCommunity.SetSynced(npc, StageCvar, 2f);
                ScRegistry.SaveAtomic();
                if (npc != null)
                {
                    Speak(npc, LineCleared);
                    TellNear(cs, npc.position, "scMiliCleared");
                }
                else ScPlayers.TellCommunityKey("scMiliCleared", "");
                ScLog.Out("military intro: " + cs.Label + "'s fight is won - " + s.Total + " zombie(s) dead (round MILi)");
                return;
            }
            if (npc == null) return;
            DownWatch(npc, run, true);
            KeepLeader(w, cs, npc);
            Vector3 anchor = ScRunners.XZ(npc.position, Center(s)) <= AnchorRange + Mathf.Max(s.Size.x, s.Size.z) * 0.5f ? Center(s) : npc.position;
            if (!PlayerNear(cs, anchor, ScConfig.EnclaveSpawnRange)) return;       // nobody there: the fight waits
            int left = s.Total - s.Killed - run.Zombies.Count;
            if (left > 0 && run.Zombies.Count < Math.Max(1, ScConfig.MilitaryIntroZombiesAlive) && real >= run.NextSpawn)
            {
                run.NextSpawn = real + SpawnGapSeconds;
                SpawnZombie(w, cs, s, run, npc, anchor);
            }
            if (real >= run.NextSteer)
            {
                run.NextSteer = real + SteerSeconds;
                foreach (int id in run.Zombies)
                {
                    EntityAlive z = w.GetEntity(id) as EntityAlive;
                    if (z != null && !z.IsDead() && z.GetAttackTarget() == null) Steer(z, npc, cs);
                }
            }
        }

        /// <summary>One zombie of the leader's game stage out of the ring round the anchor, out of every player's view. False: none this time.</summary>
        private static bool SpawnZombie(World w, CommunityState cs, ScMilIntroState s, Run run, EntityAlive npc, Vector3 anchor)
        {
            if (!AIDirector.CanSpawn() || !EntityFactory.EnemySpawnMode) return false;       // the live-zombie cap: wait for room
            GameRandom rnd = w.GetGameRandom();
            float edge = anchor == npc.position ? 0f : Mathf.Max(s.Size.x, s.Size.z) * 0.5f;
            for (int tries = 0; tries < 6; tries++)
            {
                float ang = rnd.RandomFloat * 360f, dist = edge + RingMin + rnd.RandomFloat * (RingMax - RingMin);
                Vector3 at = anchor + Quaternion.Euler(0f, ang, 0f) * Vector3.forward * dist;
                Vector3 pos;
                if (!ScBaseAttack.LooseSpot(w, at, npc.position.y, MinPlayerRange, out pos) || ScEnclavePeople.PopsInView(w, pos)) continue;
                int cls = ScBaseAttack.PickClass(ScBaseAttack.GroupFor(GameStage(cs, npc), rnd), rnd);
                if (cls == 0) return false;
                EntityAlive z = ScBaseAttack.SpawnHordeZombie(w, cls, pos);
                if (z == null) return false;
                ScFightMarkers.Mark(z, cs.Id);                  // round PT2: on the community's compass and map (Unflag clears it)
                run.Zombies.Add(z.entityId);
                spawned++;
                Steer(z, npc, cs);
                return true;
            }
            return false;
        }

        /// <summary>Every other zombie at him, the rest at the nearest community player (they close in either way).</summary>
        private static void Steer(EntityAlive z, EntityAlive npc, CommunityState cs)
        {
            try
            {
                EntityPlayer p = NearestPlayer(cs, z.position, ScConfig.EnclaveSpawnRange * 2f);
                EntityAlive target = (z.entityId & 1) == 0 || p == null ? npc : p;
                z.SetAttackTarget(target, 1200);
                z.SetInvestigatePosition(target.position, 1200, true);
            }
            catch (Exception e) { ScLog.Once("mil-intro-steer", e); }
        }

        /// <summary>The game stage the zombies are picked for: his leader's, else the nearest community player's.</summary>
        private static int GameStage(CommunityState cs, EntityAlive npc)
        {
            EntityPlayer p = ScCommunity.World.GetEntity(ScCommunity.HiredBy(npc)) as EntityPlayer ?? NearestPlayer(cs, npc.position, float.MaxValue);
            try { return p != null ? p.gameStage : 1; }
            catch (Exception) { return 1; }
        }

        /// <summary>
        /// Cleared: he follows his leader until somebody of his community thanks him (the op) - or MilitaryIntroLeaveHours pass
        /// with nobody talking to him: he leaves unthanked.
        /// </summary>
        private static void TickCleared(World w, CommunityState cs, ScMilIntroState s, Run run, float real)
        {
            EntityAlive npc = Body(w, cs, s, run, real);
            if (npc == null)
            {
                if (Now(w) >= s.Due && !PlayerNear(cs, Center(s), ScConfig.EnclaveSpawnRange))
                {
                    s.Unthanked = true;
                    Gone(w, cs, s, run, "he left while nobody was near (unthanked)", true);
                }
                return;
            }
            ScCommunity.SetSynced(npc, StageCvar, 2f);
            DownWatch(npc, run, true);
            KeepLeader(w, cs, npc);
            if (Now(w) >= s.Due && !InTalk(npc) && !ScDowned.IsDown(npc))
            {
                s.Unthanked = true;
                Depart(w, cs, s, run, npc, "nobody talked to him");
            }
        }

        /// <summary>Thanked: once the talk is closed (and a moment after the thanks), he goes.</summary>
        private static void TickThanked(World w, CommunityState cs, ScMilIntroState s, Run run, float real)
        {
            EntityAlive npc = Body(w, cs, s, run, real, false);
            if (npc == null) { Gone(w, cs, s, run, "his body is not loaded (thanked)", true); return; }
            if (run.ThankedAt < 0f || real < run.ThankedAt) run.ThankedAt = real;      // a load: the hold starts again
            if (InTalk(npc) || ScDowned.IsDown(npc)) { run.TalkClosedAt = -1f; return; }
            if (run.TalkClosedAt < 0f) run.TalkClosedAt = real;
            if (real - run.ThankedAt < ThanksHoldSeconds || real - run.TalkClosedAt < 1.5f) return;
            Depart(w, cs, s, run, npc, "thanked");
        }

        /// <summary>He stops following and walks away from the nearest player (Departing).</summary>
        private static void Depart(World w, CommunityState cs, ScMilIntroState s, Run run, EntityAlive npc, string why)
        {
            Unhire(npc);
            ScCommunity.SetSynced(npc, StageCvar, 3f);
            EntityPlayer p = NearestPlayer(cs, npc.position, float.MaxValue);
            Vector3 dir = p != null ? npc.position - p.position : Vector3.forward;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = Quaternion.Euler(0f, w.GetGameRandom().RandomFloat * 360f, 0f) * Vector3.forward;
            run.AwayTo = npc.position + dir.normalized * AwayDistance;
            run.DepartAt = Time.unscaledTime;
            run.NextStep = 0f;
            s.Stage = StageDeparting;
            ScRegistry.SaveAtomic();
            TellNear(cs, npc.position, "scMiliDeparts");
            ScLog.Out("military intro: the soldier (entity " + npc.entityId + ") heads home - " + why + " (round MILi)");
        }

        /// <summary>His walk away; out of every player's sight (or far from all) after a few steps: removed, and GRANITE's call is due.</summary>
        private static void TickDeparting(World w, CommunityState cs, ScMilIntroState s, Run run, float real)
        {
            EntityAlive npc = Body(w, cs, s, run, real, false);
            if (npc == null) { Gone(w, cs, s, run, "his body is not loaded", true); return; }
            if (run.DepartAt < 0f || real < run.DepartAt) { run.DepartAt = real; run.AwayTo = npc.position + Vector3.forward * AwayDistance; }
            if (ScCommunity.HiredBy(npc) > 0) Unhire(npc);
            if (real >= run.NextStep)
            {
                run.NextStep = real + StepSeconds;
                Vector3 at;
                if (ScEnclaveDeals.StepToward(w, npc.position, run.AwayTo, out at)) ScEnclavePeople.GuardAt(npc, at, run.AwayTo);
            }
            float walked = real - run.DepartAt;
            if (walked < WalkSeconds) return;
            bool far = NearestPlayerDistance(w, npc.position) > GoneRange;
            if (far || !ScEnclavePeople.SeenByAny(w, npc.position) || walked > WalkCapSeconds) Gone(w, cs, s, run, far ? "far from every player" : "out of sight", false);
        }

        /// <summary>
        /// He is gone: his body out of the world (unloaded: removed when it loads), the zombies left to the world, GRANITE's call
        /// due the next morning.
        /// </summary>
        private static void Gone(World w, CommunityState cs, ScMilIntroState s, Run run, string why, bool unloaded)
        {
            int id = s.SoldierId;
            RemoveBody(w, id);
            LetZombiesGo(w, run);
            s.SoldierId = -1;
            s.Stage = StageGraniteDue;
            s.GraniteDay = Day(w) + 1;
            run.DepartAt = run.ThankedAt = run.TalkClosedAt = -1f;
            ScRegistry.SaveAtomic();
            ScLog.Out("military intro: the soldier (entity " + id + ") is gone - " + why + "; GRANITE calls " + cs.Label + " on day " + s.GraniteDay
                      + " (round MILi)");
        }

        /// <summary>The morning after: GRANITE's intro call - first contact (Done).</summary>
        private static void TickGranite(World w, CommunityState cs, ScMilIntroState s)
        {
            if (Day(w) < s.GraniteDay || Hour(w) < ScConfig.MilitaryIntroMorningHour || ScBaseAttack.BloodMoonWindow(w) || !ScOutposts.RadioOnlineAnywhere()) return;
            GraniteCall(cs, s, "the morning after");
        }

        /// <summary>
        /// GRANITE's intro call: first contact made (milcontact - its usual first-contact line never comes), the intro done, the tab
        /// open at the start reputation; its message to the community, its line on the radio.
        /// </summary>
        private static void GraniteCall(CommunityState cs, ScMilIntroState s, string why)
        {
            s.Stage = StageDone;
            cs.Community.Mil.Contact = true;
            ScRegistry.SaveAtomic();
            ScPlayers.TellCommunityKey("scMiliGranite", "");
            ScMilVoice.ToCommunity(ScMilVoice.FirstContactIntro);
            ScLog.Out("military intro: GRANITE calls " + cs.Label + " (" + why + ") - first contact, the Military tab is open (round MILi)");
        }

        /// <summary>
        /// An intro under way ends (to: None - it starts over; Done - contact for good): his body out of the world, the zombies
        /// left to the world, the marker gone.
        /// </summary>
        private static void End(World w, CommunityState cs, ScMilIntroState s, Run run, int to, string why)
        {
            int id = s.SoldierId;
            if (id >= 0) RemoveBody(w, id);
            LetZombiesGo(w, run);
            RemoveMarker(run);
            bool legacy = s.Legacy;
            s.Clear();
            s.Known = true;
            s.Legacy = legacy && to == StageDone;
            s.Stage = to;
            runs.Remove(cs.Id);
            ScRegistry.SaveAtomic();
            ScLog.Out("military intro: " + cs.Label + "'s intro " + (to == StageDone ? "is done" : "starts over") + " - " + why + (id >= 0 ? " (the soldier, entity " + id + ", removed)" : ""));
        }

        // ------------------------------------------------------------------ his body ----

        /// <summary>
        /// His body, loaded and alive, else null. Missing: made in the building once a community player is near (Calling, Fighting,
        /// Cleared and Thanked only when make); an id the save named that does not load with a player by the building for
        /// LostSeconds: a loaded body carrying his mark is taken, else he is made again near the spot. Dead (a real death SC's
        /// downed state could not catch): made again, logged.
        /// </summary>
        private static EntityAlive Body(World w, CommunityState cs, ScMilIntroState s, Run run, float real, bool make = true)
        {
            EntityAlive npc = s.SoldierId >= 0 ? ScNpc.As(ScNpc.Loaded(w, s.SoldierId)) as EntityAlive : null;
            if (npc != null && npc.IsDead())
            {
                ScLog.Out("military intro: the soldier (entity " + npc.entityId + ") is dead - made again near " + s.Building + " (round MILi; the death's warning is above)");
                s.SoldierId = -1;
                s.Ammo = false;
                ScRegistry.SaveAtomic();
                npc = null;
            }
            if (npc != null)
            {
                run.LostSince = -1f;
                run.MakeFails = 0;
                run.MakeFailSince = -1f;
                if (!s.Ammo) TrimAmmo(npc, s);
                ClearLoot(npc);
                // round PT2: he opens doors on his way (ScDoors' opener, UsesOurOpener), and while nobody leads him he holds his
                // ground in a sleeper volume instead of 0-XNPCCore's walk out of it (the play test: stuck at the house's door)
                ScDoors.Enable(npc, true);
                if (ScCommunity.HiredBy(npc) <= 0) ScCommunity.HoldSleeperLeave(npc);
                return npc;
            }
            if (!make) return null;
            Vector3 center = Center(s);
            if (!PlayerNear(cs, center, ScConfig.EnclaveSpawnRange))
            {
                run.SettledSince = -1f;
                run.LostSince = -1f;
                run.MakeFails = 0;
                run.MakeFailSince = -1f;
                return null;
            }
            if (s.SoldierId >= 0)
            {
                // the save named him and he has not loaded: a while for his chunk, then a body with his mark, else a new one
                if (run.LostSince < 0f || real < run.LostSince) run.LostSince = real;
                if (real - run.LostSince < LostSeconds) return null;
                EntityAlive found = FindMarked(w, cs.Id, -1);
                if (found != null)
                {
                    adopted++;
                    ScLog.Out("military intro: the soldier's body is entity " + found.entityId + " now (was " + s.SoldierId + ")");
                    s.SoldierId = found.entityId;
                    ScRegistry.SaveAtomic();
                    run.LostSince = -1f;
                    return found;
                }
                ScLog.Out("military intro: the soldier's body (entity " + s.SoldierId + ") did not load - made again near " + s.Building);
                ScRegistry.Doomed.Add(s.SoldierId);           // removed if it ever loads
                s.SoldierId = -1;
                s.Ammo = false;
                ScRegistry.SaveAtomic();
            }
            string why;
            EntityAlive body = TryMake(w, cs, s, run, real, false, out why);
            if (body != null) { run.MakeFails = 0; run.MakeFailSince = -1f; return body; }
            MakeFailed(w, cs, s, run, real, why);
            return null;
        }

        /// <summary>
        /// The review's L4: why he could not be made is logged (once per reason); after RepickTries failures that will not pass
        /// by themselves, or RepickSeconds of failing with a community player near, he is called from another building (the
        /// fight's dead still counted) - or, after the fight, he has gone home.
        /// </summary>
        private static void MakeFailed(World w, CommunityState cs, ScMilIntroState s, Run run, float real, string why)
        {
            if (why == null || why == "settling") return;          // the usual few seconds before he is made
            ScLog.Once("mil-intro-make-" + s.Poi + "-" + why, "military intro: the soldier is not made yet in " + s.Building + " - " + why
                       + " (round MILi; logged once per reason)");
            if (run.MakeFailSince < 0f || real < run.MakeFailSince) run.MakeFailSince = real;
            bool passes = why == "a player would see him appear" || why.EndsWith("not settled", StringComparison.Ordinal);
            if (!passes) run.MakeFails++;
            if (run.MakeFails < RepickTries && real - run.MakeFailSince < RepickSeconds) return;
            string last = why;
            run.MakeFails = 0;
            run.MakeFailSince = -1f;
            if (s.Stage >= StageCleared)
            {
                s.Unthanked = s.Stage == StageCleared;
                Gone(w, cs, s, run, "he could not be made again (" + last + ")", false);
                return;
            }
            Repick(w, cs, s, run, last);
        }

        /// <summary>The review's L4: the call from another building (a new marker, the distress message again); none fits: tried again later.</summary>
        private static void Repick(World w, CommunityState cs, ScMilIntroState s, Run run, string why)
        {
            int min = ScConfig.MilitaryIntroMin, max = Math.Max(min, ScConfig.MilitaryIntroMax);
            string pickWhy;
            PoiEntry pe = ScInfestations.IntroCandidate(w.GetGameRandom(), min, max, out pickWhy);
            if (pe == null)
            {
                ScLog.Out("military intro: the soldier cannot be made in " + s.Building + " (" + why + ") and no other building fits: " + pickWhy + " - tried again later");
                return;
            }
            string was = s.Building;
            Vector3i wasAt = s.Poi;
            LetZombiesGo(w, run);
            RemoveMarker(run);
            if (s.SoldierId >= 0) RemoveBody(w, s.SoldierId);
            s.Poi = pe.Key;
            s.Size = pe.Size;
            s.Building = ScQuests.SafeName(pe.Pi != null ? ScSecurity.DisplayName(pe.Pi) : pe.Display) ?? "";
            s.SoldierId = -1;
            s.Ammo = false;
            if (s.Stage == StageFighting) s.Stage = StageCalling;    // the fight goes on when somebody reaches him there
            s.RepeatDay = Day(w) + 1;
            run.SettledSince = run.LostSince = -1f;
            run.DownKnown = false;
            repicked++;
            ScRegistry.SaveAtomic();
            Distress(cs, s, false);
            ScLog.Out("military intro: the soldier could not be made in " + was + " at " + wasAt + " (" + why + ") - he calls from " + s.Building + " at " + s.Poi
                      + " now, " + DistanceText(s) + " m from home (round MILi)");
        }

        /// <summary>A loaded body with this community's soldier mark (not skip), extras with it removed. Null: none.</summary>
        private static EntityAlive FindMarked(World w, int cid, int skip)
        {
            EntityAlive found = null;
            List<Entity> all = w.Entities != null ? w.Entities.list : null;
            if (all == null) return null;
            var extra = new List<EntityAlive>();
            for (int i = 0; i < all.Count; i++)
            {
                EntityAlive e = all[i] as EntityAlive;
                if (e == null || e.IsDead() || e.entityId == skip || ScRegistry.Doomed.Contains(e.entityId) || !IsSoldierBody(e)
                    || Mathf.RoundToInt(e.Buffs.GetCustomVar(SoldierCvar)) != cid + 1) continue;
                if (found == null) found = e; else extra.Add(e);
            }
            foreach (EntityAlive e in extra) RemoveBody(w, e.entityId);
            return found;
        }

        /// <summary>
        /// The soldier made in the building: its chunks settled SettleSeconds, a spot inside (beside a sleeper spot, as a favor's
        /// partner), out of every player's view (force: no settle wait or view test). Null and why.
        /// </summary>
        private static EntityAlive TryMake(World w, CommunityState cs, ScMilIntroState s, Run run, float real, bool force, out string why)
        {
            why = null;
            Vector3 center = Center(s);
            if (!ScRunners.Settled(w, center)) { run.SettledSince = -1f; why = "the building's chunks are not settled"; return null; }
            if (run.SettledSince < 0f || real < run.SettledSince) run.SettledSince = real;
            if (!force && real - run.SettledSince < SettleSeconds) { why = "settling"; return null; }
            if (!force && real < run.ViewWaitUntil) { why = "a player would see him appear"; return null; }
            Vector3i spot;
            int door, tight;
            // round PT2: a spot a body fits (BodyFits): never beside a door, room for him - the kinds passed over in the reason
            if (!FindSpot(w, s, out spot, out door, out tight)) { why = "no spot to stand in " + s.Building + ScFavorKeepsake.PassedOver(door, tight); return null; }
            var at = new Vector3(spot.x + 0.5f, spot.y, spot.z + 0.5f);
            if (!force && ScEnclavePeople.PopsInView(w, at)) { run.ViewWaitUntil = real + ViewBackoffSeconds; why = "a player would see him appear"; return null; }
            if (!ScRunners.Settled(w, at)) { why = "the spot's chunks are not settled"; return null; }
            EntityAlive npc = Make(w, cs.Id, at, out why);
            if (npc == null) return null;
            run.SettledSince = -1f;
            run.DownKnown = false;
            s.SoldierId = npc.entityId;
            s.Ammo = false;
            if (s.Stage >= StageCleared) ScCommunity.SetSynced(npc, StageCvar, s.Stage == StageCleared ? 2f : 3f);
            ScRegistry.SaveAtomic();
            made++;
            ScLog.Out("military intro: the soldier (entity " + npc.entityId + ", " + ScCommunity.ClassName(npc) + ") waits in " + s.Building + " at " + spot
                      + " for " + cs.Label + (force ? " (the console)" : "") + PassedCount(door, tight) + " (round MILi)");
            return npc;
        }

        /// <summary>Round PT2: for the made line - how many spots the search passed over ("" when none).</summary>
        internal static string PassedCount(int door, int tight)
        {
            if (door <= 0 && tight <= 0) return "";
            return " - passed over " + (door > 0 ? door + " beside a door" : "") + (door > 0 && tight > 0 ? " and " : "")
                   + (tight > 0 ? tight + " too tight" : "");
        }

        /// <summary>
        /// A spot to stand in the building (round PT2: FindBodySpot's - FindBoxSpot's search, never beside a door and with room
        /// for a body), or the standable ground at its middle if it passes the same test. door / tight: the spots passed over.
        /// </summary>
        private static bool FindSpot(World w, ScMilIntroState s, out Vector3i spot, out int door, out int tight)
        {
            spot = Vector3i.zero;
            PrefabInstance pi = ScSecurity.PoiByKey(s.Poi);
            door = tight = 0;
            if (pi != null && ScFavorKeepsake.FindBodySpot(w, pi, out spot, out door, out tight)) return true;
            Vector3 c = Center(s);
            int x = Mathf.FloorToInt(c.x), z = Mathf.FloorToInt(c.z), y;
            string why;
            if (!ScCommunity.FindStandable(w, x, z, pi != null ? pi.boundingBoxPosition.y : s.Poi.y, out y)) return false;
            spot = new Vector3i(x, y, z);
            if (!ScCommunity.GoodPost(w, spot, false, out why)) return false;
            if (ScCommunity.BodyFits(w, spot, out why)) return true;
            if (why == "door") door++;
            else tight++;
            return false;
        }

        /// <summary>
        /// The body: GRANITE's male soldier class (round MIL6, ScMilSoldier: 6 or 7 stars in everything), a rolled face with one armor set (MilitaryIntroArmor, round MIL4:
        /// ScArmorSets.Pick), the intro gun (MilitaryIntroGun, else the Tactical Assault Rifle) and a random melee weapon; named
        /// "Soldier" (scMiliSoldier), pinned (Persist, StaticSpawner) and guarding his spot. Null and why.
        /// </summary>
        private static EntityAlive Make(World w, int cid, Vector3 at, out string why)
        {
            why = null;
            string clsName = ScMilSoldier.ClassFor(true);       // round MIL6: a soldier's own class
            int cls = string.IsNullOrEmpty(clsName) ? 0 : EntityClass.FromString(clsName);
            if (cls == 0 || !ScCommunity.ClassExists(cls)) { why = "no survivor class to make him of"; return null; }
            GameRandom rnd = w.GetGameRandom();
            Look look = ScLooks.Roll(true, rnd, true);
            string set;
            string[] armor = ScArmorSets.Pick(ScConfig.MilitaryIntroArmor, rnd, out set);   // round MIL4: ScArmorSets (tiers, ArmorGroup)
            if (armor != null)
                for (int i = 0; i < ScArmorSets.Slots; i++)
                {
                    look.Gear[i] = armor[i];
                    look.Quality[i] = ArmorQuality;
                }
            string gun = GunName();
            Loadout loadout = gun != null ? new Loadout(gun, null) : null;
            EntityAlive npc = null;
            try
            {
                npc = ScSpawn.Create(cls, at + Nudge, new Vector3(0f, rnd.RandomFloat * 360f, 0f), look, loadout, null, "soldier");
                if (npc == null) { why = "no body could be made (class " + clsName + ")"; return null; }
                ScStreamerNames.Keep(npc);                      // never a name from the list: he is never named
                ScNpc.SetName(npc, NameKey, "");                // before the spawn (round MIL6b): joined players near are told of the body then, name and all
                w.SpawnEntityInWorld(npc);
            }
            catch (Exception e)
            {
                ScLog.Once("mil-intro-spawn", e);
                why = "the spawn threw";
                return null;
            }
            npc.Buffs.SetCustomVar("Persist", 1f);
            ScCommunity.SetSynced(npc, SoldierCvar, cid + 1);
            ScCommunity.SetSynced(npc, StageCvar, 1f);
            npc.SetSpawnerSource(EnumSpawnerSource.StaticSpawner);
            ScEnclavePeople.GuardAt(npc, at, at + Quaternion.Euler(0f, npc.rotation.y, 0f) * Vector3.forward * 4f);
            ScDoors.Enable(npc, true);                          // round PT2: as Body's loaded path
            ScCommunity.HoldSleeperLeave(npc);
            ScMilSoldier.Stamp(npc);                            // round MIL6: his stars' bonuses
            ScLog.Verbose("military intro: the soldier wears " + (armor != null ? set + " (" + string.Join(", ", armor) + ")" : "the rolled gear") + ", carries " + (gun ?? "a rolled gun"));
            return npc;
        }

        /// <summary>MilitaryIntroGun when it is an item, else the Tactical Assault Rifle; null when neither is.</summary>
        public static string GunName()
        {
            string g = ScConfig.MilitaryIntroGun;
            if (!string.IsNullOrEmpty(g) && ItemClass.GetItemClass(g, true) != null) return g;
            return ItemClass.GetItemClass(DefaultGun, true) != null ? DefaultGun : null;
        }

        /// <summary>
        /// ScLoadout.WieldableFamily's one exception: the intro's gun may carry a launcher (EFTX's M4A1 has an underbarrel one) - where
        /// a weapon is resolved only, never where one is given (ScLoadout.IntroOnly: the soldier's own loadout is the way through).
        /// </summary>
        internal static bool IsIntroGun(ItemClass ic)
        {
            return ic != null && !string.IsNullOrEmpty(ScConfig.MilitaryIntroGun) && string.Equals(ic.GetItemName(), ScConfig.MilitaryIntroGun, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// "Few rounds": his loose rounds for the gun cut to MilitaryIntroAmmo, once per body (the starting stack came at his
        /// PostInit). Not with Locked and Loaded's magazines: their rounds are L&amp;L's.
        /// </summary>
        private static void TrimAmmo(EntityAlive npc, ScMilIntroState s)
        {
            s.Ammo = true;
            try
            {
                if (ScMags.Active) return;
                ItemClass gun = ScAmmo.PairGun(npc);
                ItemActionRanged r = ScAmmo.RangedAction(gun);
                if (r == null) return;
                int keep = Math.Max(0, ScConfig.MilitaryIntroAmmo), took = 0;
                foreach (string name in r.MagazineItemNames)
                {
                    ItemValue iv = ItemClass.GetItem(name, true);
                    if (iv == null || iv.IsEmpty()) continue;
                    int have = ScAmmo.InStores(npc, iv.type);
                    if (have > keep) took += ScAmmo.TakeRounds(npc, iv, have - keep);
                    keep = Math.Max(0, keep - have);
                }
                if (took > 0) ScLog.Verbose("military intro: the soldier keeps " + ScConfig.MilitaryIntroAmmo + " round(s) - " + took + " taken");
            }
            catch (Exception e) { ScLog.Once("mil-intro-ammo", e); }
            ScRegistry.SaveAtomic();
        }

        /// <summary>His body out of the world (loaded: now; else when it loads: ScRegistry.Doomed).</summary>
        private static void RemoveBody(World w, int id)
        {
            if (id < 0) return;
            EntityAlive npc = ScNpc.As(ScNpc.Loaded(w, id)) as EntityAlive;
            if (npc == null) { ScRegistry.Doomed.Add(id); return; }
            try
            {
                if (ScCommunity.HiredBy(npc) > 0) Unhire(npc);
                ScCommunity.ClearSynced(npc, SoldierCvar);
                ScCommunity.ClearSynced(npc, StageCvar);
                ScRuns.RemoveEntity(npc);
                ScRunners.ClearScoreCaches(id);
                ScLooks.Forget(id);
            }
            catch (Exception e) { ScLog.Once("mil-intro-remove", e); }
        }

        /// <summary>The zombies still standing go back to the world's own rules (no longer held, despawn as any).</summary>
        private static void LetZombiesGo(World w, Run run)
        {
            foreach (int id in run.Zombies)
            {
                EntityAlive z = w.GetEntity(id) as EntityAlive;
                if (z != null && !z.IsDead()) ScBaseAttack.Unflag(z);
            }
            run.Zombies.Clear();
        }

        // ------------------------------------------------------------------ following ----

        /// <summary>
        /// He follows the player: SC's hire shape (leader and owner, force-sent; Persist; Voice Control's default stance), never a
        /// member, never billed (Patches_VoiceControl.NeverBilled).
        /// </summary>
        internal static void Hire(EntityAlive npc, EntityPlayer player)
        {
            ScCommunity.DropPath(npc);
            ScNpc.SetLeaderAndOwner(npc.entityId, player.entityId);
            if (npc.Buffs.HasCustomVar("Leader")) npc.Buffs.SetCustomVar("Leader", npc.Buffs.GetCustomVar("Leader"), true, CVarOperation.set, true);
            if (npc.Buffs.HasCustomVar("Owner")) npc.Buffs.SetCustomVar("Owner", npc.Buffs.GetCustomVar("Owner"), true, CVarOperation.set, true);
            npc.Buffs.SetCustomVar("Persist", 1f);
            ScOrders.DefaultStanceOnce(npc);
        }

        /// <summary>He stops following (his leader's side too, when the leader is loaded).</summary>
        internal static void Unhire(EntityAlive npc)
        {
            int lead = ScCommunity.HiredBy(npc);
            World w = ScCommunity.World;
            EntityPlayer pl = lead > 0 && w != null ? w.GetEntity(lead) as EntityPlayer : null;
            ScCommunity.Detach(npc, pl);
        }

        /// <summary>His leader gone (logged out, dead, left the community): the nearest community player in his area follows on.</summary>
        private static void KeepLeader(World w, CommunityState cs, EntityAlive npc)
        {
            if (ScDowned.IsDown(npc)) return;
            int lead = ScCommunity.HiredBy(npc);
            EntityPlayer leader = lead > 0 ? w.GetEntity(lead) as EntityPlayer : null;
            if (leader != null && !leader.IsDead() && ScPlayers.InCommunity(leader, cs.Id)) return;
            EntityPlayer next = NearestPlayer(cs, npc.position, ScConfig.MilitaryIntroFollowRange);
            if (next == null || (leader != null && next.entityId == leader.entityId)) return;
            if (lead > 0) Unhire(npc);
            Hire(npc, next);
            ScLog.Out("military intro: the soldier (entity " + npc.entityId + ") follows " + next.PlayerDisplayName + " now");
        }

        /// <summary>His downs and revives: his line and (down) the message, on each change after the first look.</summary>
        private static void DownWatch(EntityAlive npc, Run run, bool say)
        {
            bool down = ScDowned.IsDown(npc);
            if (!run.DownKnown) { run.DownKnown = true; run.WasDown = down; return; }
            if (down == run.WasDown) return;
            run.WasDown = down;
            if (!say) return;
            CommunityState cs = ScRegistry.Current;
            if (down)
            {
                Speak(npc, LineDown);
                TellNear(cs, npc.position, "scMiliDown");
                ScLog.Out("military intro: the soldier (entity " + npc.entityId + ") is down");
            }
            else
            {
                Speak(npc, LineRevived);
                ScLog.Out("military intro: the soldier (entity " + npc.entityId + ") is up again");
            }
        }

        /// <summary>A talk with him is open: this machine's own (the dialog's respondent) or a remote player's (his talk lock).</summary>
        internal static bool InTalk(EntityAlive npc)
        {
            try
            {
                if (!GameManager.IsDedicatedServer)
                {
                    LocalPlayerUI ui = LocalPlayerUI.GetUIForPrimaryPlayer();
                    EntityAlive r = ui != null && ui.xui != null && ui.xui.Dialog != null ? ui.xui.Dialog.Respondent as EntityAlive : null;
                    if (r != null && r.entityId == npc.entityId && ScBands.TalkWindowOpen(ui)) return true;      // round NB1 (review): the name alone may be left from a talk that never opened
                }
                LockManager lm = LockManager.Instance;
                IReadOnlyCollection<int> who;
                if (lm == null || !lm.sharedLocks.TryGetByValue(new LockManager.LockEntry(npc, 0), out who) || who == null) return false;
                World w = ScCommunity.World;
                int own = w != null ? w.GetPrimaryPlayerId() : -1;
                foreach (int id in who) if (id != own) return true;
            }
            catch (Exception e) { ScLog.Once("mil-intro-intalk", e); }
            return false;
        }

        // ------------------------------------------------------------------ players ----

        internal static bool PlayerNear(CommunityState cs, Vector3 at, float range)
        {
            return NearestPlayer(cs, at, range) != null;
        }

        /// <summary>The living community player nearest a point (flat) within range, or null.</summary>
        internal static EntityPlayer NearestPlayer(CommunityState cs, Vector3 at, float range)
        {
            EntityPlayer best = null;
            float bd = range;
            foreach (EntityPlayer p in ScPlayers.Community(cs.Id))
            {
                if (p == null || p.IsDead()) continue;
                float d = ScRunners.XZ(p.position, at);
                if (d <= bd) { best = p; bd = d; }
            }
            return best;
        }

        internal static float NearestPlayerDistance(World w, Vector3 at)
        {
            float best = float.MaxValue;
            List<EntityPlayer> list = w.Players != null ? w.Players.list : null;
            if (list == null) return best;
            for (int i = 0; i < list.Count; i++) if (list[i] != null) best = Mathf.Min(best, ScRunners.XZ(list[i].position, at));
            return best;
        }

        /// <summary>A message for the community players at the scene (within EnclaveSpawnRange of the point).</summary>
        private static void TellNear(CommunityState cs, Vector3 at, string key)
        {
            foreach (EntityPlayer p in ScPlayers.Community(cs.Id).ToArray())
                if (p != null && ScRunners.XZ(p.position, at) <= ScConfig.EnclaveSpawnRange) ScCommunity.TellKey(p, key, "");
        }

        // ------------------------------------------------------------------ his voice ----

        /// <summary>ScVoiceLines.Scout read once: each key's Localization row and English.</summary>
        private static Dictionary<string, string[]> scoutRows;

        private static void EnsureScout()
        {
            if (scoutRows != null) return;
            var d = new Dictionary<string, string[]>(StringComparer.Ordinal);
            string[] t = ScVoiceLines.Scout;
            for (int i = 0; i + 3 < t.Length; i += 4) d[t[i]] = new[] { t[i + 1], t[i + 3] };
            scoutRows = d;
        }

        /// <summary>A scout line's caption row (scMiliArrive_1Said), or null.</summary>
        internal static string RowOf(string key)
        {
            EnsureScout();
            string[] v;
            return key != null && scoutRows.TryGetValue(key, out v) ? v[0] : null;
        }

        /// <summary>A scout line's words in this machine's language: its row, else the table's English, else the key.</summary>
        internal static string WordsOf(string key)
        {
            EnsureScout();
            string[] v;
            if (key == null || !scoutRows.TryGetValue(key, out v)) return key ?? "";
            if (Localization.Exists(v[0]))
            {
                string s = Localization.Get(v[0]);
                if (!string.IsNullOrEmpty(s) && s != v[0]) return s;
            }
            return v[1];
        }

        /// <summary>His name for a caption ("Soldier").</summary>
        private static string SoldierName() { return Localization.Get(NameKey); }

        /// <summary>
        /// A line from him, in person (positional, lip sync): here when this machine plays sound, and to every player in earshot.
        /// No recording yet: his words as a caption alone.
        /// </summary>
        private static void Speak(EntityAlive npc, string key)
        {
            try
            {
                if (npc == null || npc.IsDead() || !ScConfig.VoiceLines) return;
                string path = ScVoice.MilitaryClip(key, ScVoice.ScoutVoice), row = RowOf(key), words = WordsOf(key), name = ScCommunity.DisplayName(npc);
                float secs = ScVoice.WordsSeconds(words);
                if (ScVoice.PlaysHere)
                {
                    if (path != null) ScVoice.PlayBark(npc, path, true, false, clip => { if (ScVoice.InEarshot(npc, false)) ScBarks.RemoteCaption(npc, name, words, clip.length + 1f, false); }, null);
                    else if (ScVoice.InEarshot(npc, false)) ScBarks.RemoteCaption(npc, name, words, secs + 1.5f, false);
                }
                else ScVoice.NoteBusy(npc, path != null ? ScVoice.ClipSecondsOr(path, secs) : secs);
                ScVoice.SendNear(npc.position, new NetPackageScVoice.Line
                {
                    Kind = NetPackageScVoice.KindBark, Npc = npc.entityId, Key = key, Voice = path != null ? ScVoice.ScoutVoice : "",
                    Caption = row != null ? NetPackageScVoice.CaptionLoc : NetPackageScVoice.CaptionText, CaptionKey = row ?? words,
                    Name = name, Flags = NetPackageScVoice.FlagLipSync
                }, ScVoice.EarshotRange);
                ScLog.Verbose("military intro: the soldier says " + key + (path != null ? "" : " (caption only: no recording yet)"));
            }
            catch (Exception e) { ScLog.Once("mil-intro-speak", e); }
        }

        /// <summary>
        /// His call on the radio, in his voice with the radio's effect, to every community player online (the host's own player by
        /// the radio's hearing rule, a client by its own; the caption "Soldier on the radio: ..."). Nothing without a recording:
        /// the message alone. VoiceLines and MilitaryVoice (the military channel's voices) both on.
        /// </summary>
        private static int Radio(string key)
        {
            try
            {
                if (!ScConfig.VoiceLines || !ScConfig.MilitaryVoice) return 0;
                string path = ScVoice.MilitaryClip(key, ScVoice.ScoutVoice);
                if (path == null) { ScLog.Verbose("military intro: the soldier's " + key + " has no recording yet - the message alone"); return 0; }
                string row = RowOf(key), words = WordsOf(key), name = SoldierName();
                int got = 0;
                foreach (EntityPlayer p in ScPlayers.Community(ScPlayers.CurrentCommunity).ToArray())
                {
                    if (p == null) continue;
                    EntityPlayerLocal lp = p as EntityPlayerLocal;
                    if (lp == null)
                    {
                        if (ScVoice.SendTo(p, new NetPackageScVoice.Line
                        {
                            Kind = NetPackageScVoice.KindRadio, Npc = -1, Key = key, Voice = ScVoice.ScoutVoice,
                            Caption = NetPackageScVoice.CaptionLoc, CaptionKey = row ?? "", Name = name,
                            Priority = (byte)RadioPriority.Runner, Tag = ScMilVoice.Tag
                        })) got++;
                        continue;
                    }
                    string how;
                    if (!ScRadioSpeaker.Hears(lp, out how)) { ScLog.Verbose("military intro: the soldier's " + key + " went unheard: " + how); continue; }
                    if (ScRadioTalk.QueueMilitary(name, key, words, path, ScVoice.ScoutVoice, false, lp)) got++;
                }
                return got;
            }
            catch (Exception e)
            {
                ScLog.Once("mil-intro-radio", e);
                return 0;
            }
        }

        // ------------------------------------------------------------------ the marker ----

        /// <summary>
        /// ScMarkers (every remote community player): the building while the call is out and through the fight, "Distress call"
        /// (vanilla's quest marker, as a runner's call for help). In the scope's community.
        /// </summary>
        internal static void CollectMarkers(List<ScMarkers.Entry> into)
        {
            if (!ScRegistry.Loaded || !ScConfig.Military || !ScConfig.MilitaryIntro) return;
            CommunityState cs = ScRegistry.Current;
            if (cs == null || cs.Personal) return;
            ScMilIntroState s = cs.Community.Mil.Intro;
            if (!Marked(s)) return;
            into.Add(new ScMarkers.Entry(ScMarkers.KindMilIntro, cs.Id, MarkerClass, MarkerPos(s), Localization.Get("scMiliMarker")));
        }

        private const string MarkerClass = "quest";

        private static bool Marked(ScMilIntroState s) { return s.HasPoi && (s.Stage == StageCalling || s.Stage == StageFighting); }

        /// <summary>A quarter block above the building's base at its center: never one of vanilla's integer quest positions.</summary>
        private static Vector3 MarkerPos(ScMilIntroState s) { return Center(s) + new Vector3(0f, 0.25f, 0f); }

        /// <summary>The listen host's own map (ScMarkers.HostOwner: the host's player when they are of this community): placed while marked, removed after.</summary>
        private static void HostMarker(CommunityState cs, ScMilIntroState s, Run run)
        {
            EntityPlayerLocal owner = ScMarkers.HostOwner();
            bool want = owner != null && Marked(s) && ScConfig.MilitaryIntro;
            if (!want) { RemoveMarker(run); return; }
            if (Owns(run)) return;
            run.Marker = null;
            AddMarker(run, MarkerPos(s), owner);
        }

        /// <summary>Vanilla's quest map object, as ScRunnerCall places a runner's (owner-only, by position, its recycled fields cleared).</summary>
        private static void AddMarker(Run run, Vector3 p, EntityPlayer owner)
        {
            try
            {
                if (GameManager.IsDedicatedServer || owner == null) return;
                NavObjectManager nav = NavObjectManager.Instance;
                if (nav == null || NavObjectClass.GetNavObjectClass(MarkerClass) == null) return;
                NavObject obj = nav.RegisterNavObject(MarkerClass, p, "", false, -1, owner);
                if (obj == null) return;
                if (HeldByQuest(owner, obj))
                {
                    obj = nav.RegisterNavObject(MarkerClass, p + new Vector3(0.01f, 0f, 0f), "", false, -1, owner);
                    if (obj == null || HeldByQuest(owner, obj)) return;
                }
                run.MarkerName = Localization.Get("scMiliMarker");
                obj.ExtraData = -1f;
                obj.hiddenOnMap = false;
                obj.HiddenDisplayName = null;
                obj.UseOverrideFontColor = false;
                obj.name = run.MarkerName;
                obj.IsActive = true;
                run.Marker = obj;
            }
            catch (Exception e) { ScLog.Once("mil-intro-marker", e); }
        }

        private static bool HeldByQuest(EntityPlayer owner, NavObject obj)
        {
            QuestJournal j = owner != null ? owner.QuestJournal : null;
            if (j == null || j.quests == null) return false;
            for (int i = 0; i < j.quests.Count; i++) if (j.quests[i] != null && j.quests[i].NavObject == obj) return true;
            return false;
        }

        private static bool Owns(Run run)
        {
            if (run.Marker == null || !NavObjectManager.HasInstance) return false;
            return NavObjectManager.Instance.NavObjectList.Contains(run.Marker) && run.Marker.name == run.MarkerName;
        }

        private static void RemoveMarker(Run run)
        {
            try
            {
                if (Owns(run)) NavObjectManager.Instance.UnRegisterNavObject(run.Marker);
            }
            catch (Exception e) { ScLog.Once("mil-intro-unmarker", e); }
            run.Marker = null;
        }

        /// <summary>ScGates.AddTakenPois: the building of every intro under way (no infestation, favor or contract picks it meanwhile).</summary>
        internal static void AddTakenPois(ICollection<Vector3i> into)
        {
            foreach (CommunityState cs in ScCommunities.Array)
            {
                ScMilIntroState s = cs.Community.Mil.Intro;
                if (s.HasPoi && s.Stage >= StageCalling && s.Stage <= StageThanked) into.Add(s.Poi);
            }
        }

        // ------------------------------------------------------------------ the thanks (the dialog's op) ----

        /// <summary>
        /// mil.intro.thanks (DialogActionScMilSoldierThanked: "Where will you go now?" / "Take care of yourself."): the sender's
        /// community's soldier, cleared, is thanked - he goes once the talk closes. Anyone else's thanks change nothing.
        /// </summary>
        [ScAction(OpThanks)]
        private static void Thanks(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            int id = args.Int(0, -1);
            CommunityState cs = ScRegistry.Current;
            ScMilIntroState s = cs != null && !cs.Personal ? cs.Community.Mil.Intro : null;
            if (s == null || id < 0 || s.SoldierId != id || s.Stage != StageCleared) { reply.Done(); return; }
            // the review's N1: from a player beside him (the talk), never from afar
            World w = ScCommunity.World;
            EntityAlive npc = w != null ? ScNpc.As(ScNpc.Loaded(w, id)) as EntityAlive : null;
            if (npc == null || sender == null || Vector3.Distance(sender.position, npc.position) > ThanksRange)
            {
                ScLog.Verbose("military intro: a thanks for the soldier (entity " + id + ") from " + (sender != null ? sender.PlayerDisplayName : "?")
                              + " not counted - not within " + ThanksRange + " m of him");
                reply.Done();
                return;
            }
            s.Stage = StageThanked;
            s.Unthanked = false;
            Run run = RunOf(cs.Id);
            run.ThankedAt = Time.unscaledTime;
            run.TalkClosedAt = -1f;
            ScCommunity.SetSynced(npc, StageCvar, 3f);
            ScRegistry.SaveAtomic();
            ScLog.Out("military intro: " + (sender != null ? sender.PlayerDisplayName : "?") + " thanked the soldier (entity " + id + ") (round MILi)");
            reply.Done();
        }

        // ------------------------------------------------------------------ the console ----

        /// <summary>One line for sc mil's status.</summary>
        internal static string StatusLine(CommunityState cs)
        {
            if (cs == null || cs.Personal) return "intro: none (a personal record)";
            ScMilIntroState s = cs.Community.Mil.Intro;
            return "intro (round MILi): " + (ScConfig.MilitaryIntro ? "" : "OFF (MilitaryIntro false) - ") + (s.Known ? StageNames[s.Stage] : "not looked at yet")
                   + (s.Legacy ? " (contacted before MILi)" : "") + ", contact " + (Contacted(cs) ? "made" : "not yet") + " (sc mil intro for more)";
        }

        /// <summary>sc mil intro [start [here] | skip | reset | granite]. Host; the console community.</summary>
        public static void ConsoleCmd(List<string> p, Action<string> output, EntityPlayer me)
        {
            string sub = p.Count > 2 ? p[2].ToLowerInvariant() : "";
            World w = ScCommunity.World;
            CommunityState cs = ScRegistry.Current;
            if (w == null || cs == null) { output("[SC] mil intro: no world"); return; }
            if (cs.Personal) { output("[SC] mil intro: " + cs.Label + " is a personal record - no radio, no intro"); return; }
            ScMilIntroState s = cs.Community.Mil.Intro;
            Run run = RunOf(cs.Id);
            switch (sub)
            {
                case "":
                case "status":
                    foreach (string line in StatusLines(w, cs, s, run)) output("[SC] " + line);
                    return;
                case "start":
                {
                    PoiEntry pe = null;
                    if (p.Count > 3 && p[3].ToLowerInvariant() == "here")
                    {
                        if (me == null) { output("[SC] sc mil intro start here needs a player in the world"); return; }
                        pe = PoiAt(me.position);
                        if (pe == null) { output("[SC] no POI at or within 40 m of you"); return; }
                    }
                    if (!ScZone.HasHome && pe == null) { output("[SC] " + cs.Label + " has no home: the distress call measures from it (try sc mil intro start here)"); return; }
                    if (s.Stage > StageNone && s.Stage < StageDone) End(w, cs, s, run, StageNone, "sc mil intro start");
                    s.Known = true;
                    s.Legacy = false;
                    string why;
                    if (!StartCall(w, cs, s, pe, out why)) { output("[SC] no building for the distress call: " + why); return; }
                    output("[SC] the distress call is out: the soldier waits in " + s.Building + " at " + s.Poi + " (" + DistanceText(s) + " m from home) - GRANITE is locked until"
                           + " its intro call");
                    return;
                }
                case "skip":
                    End(w, cs, s, run, StageDone, "sc mil intro skip");
                    output("[SC] the intro is skipped: GRANITE's tab is open (its usual first-contact line comes the first time it speaks, unless made already)");
                    return;
                case "reset":
                    End(w, cs, s, run, StageNone, "sc mil intro reset");
                    output("[SC] the intro starts over: the distress call is scheduled when " + cs.Label + "'s radio has power (GRANITE locked until its intro call)");
                    return;
                case "granite":
                    if (s.Stage > StageNone && s.Stage < StageGraniteDue) End(w, cs, s, run, StageGraniteDue, "sc mil intro granite");
                    s.Known = true;
                    GraniteCall(cs, s, "sc mil intro granite");
                    output("[SC] GRANITE's intro call went out: first contact made, the Military tab open");
                    return;
                default:
                    output("[SC] usage: sc mil intro [start [here] | skip | reset | granite]");
                    return;
            }
        }

        /// <summary>The POI the point stands in, else the nearest one whose center is within 40 m.</summary>
        private static PoiEntry PoiAt(Vector3 at)
        {
            if (!ScPoiIndex.EnsureBuilt()) return null;
            var near = new List<PoiEntry>();
            ScPoiIndex.Near(at.x, at.z, 200f, near);
            PoiEntry best = null;
            float bd = 40f;
            foreach (PoiEntry pe in near)
            {
                if (pe.Pi == null) continue;
                bool inside = at.x >= pe.Key.x && at.x <= pe.Key.x + pe.Size.x && at.z >= pe.Key.z && at.z <= pe.Key.z + pe.Size.z;
                float d = inside ? 0f : Mathf.Sqrt((pe.X - at.x) * (pe.X - at.x) + (pe.Z - at.z) * (pe.Z - at.z));
                if (d <= bd) { best = pe; bd = d; }
            }
            return best;
        }

        private static List<string> StatusLines(World w, CommunityState cs, ScMilIntroState s, Run run)
        {
            var o = new List<string>();
            o.Add(StatusLine(cs));
            if (s.HasPoi) o.Add("building: " + s.Building + " at " + s.Poi + " (" + DistanceText(s) + " m from home)");
            switch (s.Stage)
            {
                case StageScheduled:
                    o.Add("the call: " + (Now(w) >= s.Due ? "due now (waits for no blood moon, the radio's power and a building)" : "in " + ((s.Due - Now(w)) / (float)TicksPerHour).ToString("0.0", CultureInfo.InvariantCulture) + " game hour(s)"));
                    break;
                case StageCalling:
                    o.Add("the call again on day " + s.RepeatDay + " from " + ScConfig.MilitaryIntroMorningHour + ":00; the soldier is made when a community player is within " + ScConfig.EnclaveSpawnRange + " m of the building");
                    break;
                case StageGraniteDue:
                    o.Add("GRANITE calls on day " + s.GraniteDay + " from " + ScConfig.MilitaryIntroMorningHour + ":00 (no blood moon, the radio on)");
                    break;
            }
            if (s.Total > 0 && s.Stage >= StageFighting && s.Stage <= StageCleared) o.Add("the fight: " + s.Killed + " of " + s.Total + " zombie(s) dead, " + run.Zombies.Count + " alive now");
            if (s.SoldierId >= 0)
            {
                EntityAlive npc = ScNpc.As(ScNpc.Loaded(w, s.SoldierId)) as EntityAlive;
                if (npc == null) o.Add("the soldier: entity " + s.SoldierId + ", not loaded");
                else
                {
                    int lead = ScCommunity.HiredBy(npc);
                    EntityPlayer pl = lead > 0 ? w.GetEntity(lead) as EntityPlayer : null;
                    o.Add("the soldier: entity " + npc.entityId + " (" + ScCommunity.ClassName(npc) + ") at " + npc.GetBlockPosition() + (ScDowned.IsDown(npc) ? ", DOWN" : "")
                          + (pl != null ? ", following " + pl.PlayerDisplayName : ", following nobody") + ", talk phase " + TalkStage(npc) + ", gun " + (ScAmmo.PairGun(npc) != null ? ScAmmo.PairGun(npc).GetItemName() + " (" + ScAmmo.Rounds(npc, ScAmmo.PairGun(npc)) + " round(s))" : "none"));
                }
            }
            if (s.Unthanked) o.Add("he left unthanked");
            o.Add("session: " + made + " made, " + adopted + " found again, " + spawned + " zombie(s) spawned, " + repicked + " building(s) picked again, "
                  + realDeaths + " real death(s)");
            o.Add("settings: " + ScConfig.MilitaryIntroLine());
            return o;
        }
    }
}

/// <summary>
/// Round MILi: value="fighting" (waiting for a player, or the fight), "cleared" (the thanks) or "thanked" (leaving) - the
/// soldier's dialog phases (Config/dialogs.xml). Reads his synced sc_soldier_st, so every machine picks the same statement.
/// </summary>
public class DialogRequirementScMilSoldier : BaseDialogRequirement
{
    public override bool CheckRequirement(EntityPlayer player, EntityNPC talkingTo)
    {
        try
        {
            EntityAlive npc = talkingTo as EntityAlive ?? SurvivorCommunity.ScFavours.CurrentNpc(player);
            int st = SurvivorCommunity.ScMilIntro.TalkStage(npc);
            switch ((Value ?? "").Trim().ToLowerInvariant())
            {
                case "fighting": return st == 1;
                case "cleared": return st == 2;
                case "thanked": return st >= 3;
                default: return st > 0;
            }
        }
        catch (Exception e) { SurvivorCommunity.ScLog.Once("req-milsoldier", e); return false; }
    }
}

/// <summary>Round MILi: "Where will you go now?" / "Take care of yourself." - the soldier is thanked (mil.intro.thanks; host or client).</summary>
public class DialogActionScMilSoldierThanked : BaseDialogAction
{
    public override void PerformAction(EntityPlayer player)
    {
        try
        {
            if (!(player is EntityPlayerLocal)) return;
            EntityAlive npc = SurvivorCommunity.ScFavours.CurrentNpc(player);
            if (npc != null && SurvivorCommunity.ScMilIntro.IsSoldierBody(npc))
                SurvivorCommunity.ScActions.Request(SurvivorCommunity.ScMilIntro.OpThanks, null, npc.entityId);
        }
        catch (Exception e) { SurvivorCommunity.ScLog.Once("act-milsoldier", e); }
    }
}
