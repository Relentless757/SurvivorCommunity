using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round MIL4: one community's Overwatch loan (ScMilOverwatch), saved as [community] milow= (the server's only). Stage:
    /// ScMilOverwatch.Stage*. LastName stays when a loan ends: the next soldier never has it.
    /// </summary>
    public sealed class ScMilOwState
    {
        public int Stage;
        /// <summary>His entity id (-1: no body yet, or gone).</summary>
        public int SoldierId = -1;
        /// <summary>Who called him (the platform id; "" for a player with none, single player) and their name for the lines.</summary>
        public string Caller = "", CallerName = "";
        /// <summary>The Influence charged and the community it was charged in (refunded when he never comes).</summary>
        public int Charge, ChargeCid = -1;
        /// <summary>The Overwatch clock before the call, and the value the call set (a refund puts it back only if unchanged).</summary>
        public ulong ClockBefore, ClockSet;
        /// <summary>The world time his loan ends (set when he comes; 0 before).</summary>
        public ulong Until;
        /// <summary>His first name (this loan's), the last loan's (never again the next time).</summary>
        public string Name = "", LastName = "";
        /// <summary>Leaving: GRANITE counted him lost (left down too long, or killed).</summary>
        public bool Lost;
        /// <summary>His rounds were cut to MilitaryOverwatchAmmo (once per body).</summary>
        public bool Ammo;

        public void Clear()
        {
            Stage = ScMilOverwatch.StageNone;
            SoldierId = -1;
            Caller = CallerName = Name = "";
            Charge = 0;
            ChargeCid = -1;
            ClockBefore = ClockSet = Until = 0UL;
            Lost = Ammo = false;
        }
    }

    /// <summary>
    /// Round MIL4 (research/mil/MIL_DESIGN.md section 3.6, changed by the user's decisions of 2026-12-20): GRANITE's Overwatch -
    /// a sniper on loan, a normal follower. From level 3 (Trusted, MilitaryLevelOverwatch), for MilitaryCostOverwatch Influence,
    /// one per community at a time and one every MilitaryClockOverwatch game days (the clock "ow", milclock=).
    ///  - The call: refused before any charge while the caller leads all the followers they can (ScFollowers.Full; the loan
    ///    counts as one of theirs from the call on: FollowsCount). mil.overwatchsent.
    ///  - On the way (Sent): a spot out of every player's sight EnclaveCallSpawnMin..Max meters from the caller (E9's FighterSpot);
    ///    none within GiveUpSeconds of searching (the caller offline or dead counts too): the call fails, its Influence and clock
    ///    back; the caller no longer in the community: it fails at once (the review's L1).
    ///  - The man: SC's top-tier male survivor class, a new face and a first name the last loan's soldier did not have; the
    ///    armor of MilitaryOverwatchArmor (ScArmorSets: "Ghillie|Nomad"); a sniper rifle (ScLoadout.TaggedFirearms: an NPC-safe
    ///    rifle of the XnpcWeapons rows tagged MilitaryOverwatchGunTag, "eftBoltAction", at trader tier MilitaryOverwatchGunTier
    ///    or above; none: MilitaryOverwatchGun, the game's sniper rifle), a melee weapon of tier MilitaryOverwatchMeleeTier or
    ///    above, MilitaryOverwatchAmmo rounds. The body's own survivor voice. His rounds kept up while he is out (round MIL4a:
    ///    KeepAmmo, MilitaryOverwatchInfiniteAmmo).
    ///  - With the caller (With) for MilitaryOverwatchHours game hours: hired the SC way (leader and owner, never billed, never a
    ///    member); he obeys follow, stay and guard and fights; no trade, no gear, no recruit (the dialog hides those rows on his
    ///    synced sc_milow; ScCommunity.CanRecruit refuses him). Essential: always downed, never killed (Patches_Downed), revived
    ///    as often as needed - left down MilitaryOverwatchDownMinutes: GRANITE counts him lost (-MilitaryOverwatchLostRep
    ///    reputation, mil.soldierlost) and the loan ends; a real death all the same (torn apart): lost too, whoever did it,
    ///    recorded as he dies (OnBodyDied: a corpse gone before the next tick costs the same and never sends him again).
    ///  - The end: mil.overwatchend; a fight on: he waits for it to end (FightCapSeconds at most). He walks off out of sight
    ///    (Leaving) and is removed. "Head back" (the talk's row, his caller only; the user's decision of 2026-12-20: OpHeadBack)
    ///    ends it early the same way, at once: no refund, the clock stands; never while he is down (the loss stands).
    ///  - The community ends (a disband, a record joining another: Retire): the call fails (refunded) or he is taken out of the
    ///    world. A loaded body with his mark that no loan holds is removed (Sweep; the review's M1).
    /// The body carries sc_milow (his community + 1, synced). Server only; the ticker, each community online in its scope.
    /// </summary>
    public static class ScMilOverwatch
    {
        public const int StageNone = 0, StageSent = 1, StageWith = 2, StageLeaving = 3;
        private static readonly string[] StageNames = { "none", "on the way", "with the caller", "leaving" };

        /// <summary>His community + 1 (synced): the body is GRANITE's Overwatch soldier.</summary>
        public const string Cvar = "sc_milow";
        /// <summary>The request clock's kind (ScMilState.Clocks, milclock=).</summary>
        public const string Kind = "ow";
        /// <summary>The talk's "Yes. Head back." (DialogActionScMilOwHeadBack): the soldier's entity id. Round MIL4.</summary>
        public const string OpHeadBack = "mil.ow.headback";

        private const float TickSeconds = 1f;
        /// <summary>Round MIL4a: his rounds are looked at this often (seconds of play) while he is out (KeepAmmo).</summary>
        private const float AmmoSeconds = 3f;
        /// <summary>Round MIL4a: a refill's ask of Locked and Loaded - more than his magazines hold, so every one fills.</summary>
        private const int RefillAsk = 100000;
        /// <summary>No spot this long (seconds of play, the caller online): the call fails and its Influence and clock go back (E9's).</summary>
        private const float GiveUpSeconds = 300f;
        private const int SpotTries = 16;
        /// <summary>His body not found this long with the caller online: a body with his mark is taken, else he comes again.</summary>
        private const float LostSeconds = 20f;
        /// <summary>The loan's end with a fight on: he waits this long at most (seconds of play).</summary>
        private const float FightCapSeconds = 180f;
        /// <summary>Leaving: he walks at least this long, then goes out of every player's sight or this far from all (the intro's).</summary>
        private const float WalkSeconds = 6f, GoneRange = 80f, WalkCapSeconds = 300f;
        private const float AwayDistance = 150f, StepSeconds = 5f;
        private const int ArmorQuality = 3;
        /// <summary>"Head back" counts from a player this near him (the talk), never from afar.</summary>
        private const float TalkRange = 10f;
        /// <summary>The sweep for marked bodies no loan holds (Sweep), this often (seconds of play).</summary>
        private const float SweepSeconds = 10f;
        private const ulong TicksPerDay = 24000UL, TicksPerHour = 1000UL;
        private static readonly Vector3 Nudge = new Vector3(0f, 0.002f, 0f);

        /// <summary>Session state per community (never saved).</summary>
        private sealed class Run
        {
            public float NextTick, SearchSince = -1f, LostSince = -1f, DownSince = -1f, BusySince = -1f, DepartAt = -1f, NextStep;
            public int CallerEid = -1;
            public bool DownTold;
            /// <summary>Round MIL4a (KeepAmmo): the next look; the body looked at; the most rounds seen in his magazines on it; the loan's first refill logged.</summary>
            public float NextAmmo;
            public int AmmoBody = -1, MagMax;
            public bool AmmoTold;
            public Vector3 AwayTo;
            /// <summary>Round MILVO: when the soldier says the loan's goodbye (sol.depart: a moment after GRANITE's recall); -1 none.</summary>
            public float DepartLineAt = -1f;
        }

        private static readonly Dictionary<int, Run> runs = new Dictionary<int, Run>();
        private static readonly HashSet<int> diedHandled = new HashSet<int>();
        /// <summary>Bodies that died a real death, recorded (OnBodyDied): taken out of the world at the next tick, never from SetDead.</summary>
        private static readonly HashSet<int> corpses = new HashSet<int>();
        private static int sent, came, lost, refunded, realDeaths, headedBack, retired, orphans;
        /// <summary>Round MIL4a: refills this session (KeepAmmo) and the rounds they put in.</summary>
        private static int refills, refillRounds;
        private static float nextSweep;

        /// <summary>Per world (ModApi).</summary>
        public static void Reset()
        {
            runs.Clear();
            diedHandled.Clear();
            corpses.Clear();
            sent = came = lost = refunded = realDeaths = headedBack = retired = orphans = refills = refillRounds = 0;
            nextSweep = 0f;
        }

        private static Run RunOf(int cid)
        {
            Run r;
            if (!runs.TryGetValue(cid, out r)) runs[cid] = r = new Run();
            return r;
        }

        private static string L(string key) { return Localization.Get(key); }

        // ------------------------------------------------------------------ his body (every machine) ----

        /// <summary>The Overwatch soldier's body (sc_milow above 0, synced: true on a client too).</summary>
        public static bool IsSoldierBody(EntityAlive e)
        {
            return e != null && e.Buffs != null && e.Buffs.GetCustomVar(Cvar) > 0f;
        }

        /// <summary>
        /// Patches_Downed: he is always downed, never killed (as the stranded soldier, ScMilIntro.Essential) - 0-XNPCCore's fragile
        /// window after a revive cleared each time it asks; nothing in SCore's loot container. True for his body.
        /// </summary>
        public static bool Essential(EntityAlive npc)
        {
            if (!IsSoldierBody(npc)) return false;
            try
            {
                if (npc.Buffs.GetCustomVar("SdcsDownedRedown") > 0f) npc.Buffs.SetCustomVar("SdcsDownedRedown", 0f);
                ClearLoot(npc);
            }
            catch (Exception e) { ScLog.Once("mil-ow-redown", e); }
            return true;
        }

        private static void ClearLoot(EntityAlive npc)
        {
            EntityAliveSDXV4 v4 = npc as EntityAliveSDXV4;
            if (v4 != null && v4.lootContainer != null && !v4.lootContainer.IsEmpty()) v4.lootContainer.SetEmpty();
        }

        /// <summary>
        /// Patches_Npc.Patch_SetDead (host): a real death (0-XNPCCore's downed state lets a few kills through: disintegrated,
        /// dismembered, a marked kill) drops nothing - his bag, window and loot container emptied - and is recorded now (the delta
        /// review's NIT d: RecordDeath), his corpse removed at the next tick. True for his body.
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
                    ScLog.Warn("military: the Overwatch soldier (entity " + e.entityId + ") died a real death (0-XNPCCore's downed state let the kill through) -"
                               + " nothing dropped; GRANITE counts him lost (round MIL4)");
                    RecordDeath(e);
                }
            }
            catch (Exception ex) { ScLog.Once("mil-ow-died", ex); }
            return true;
        }

        /// <summary>
        /// The delta review's NIT d: the loan whose body this is (his mark's community, his id) learns of the death now, not at
        /// its next tick - with the caller: counted lost (-MilitaryOverwatchLostRep, whoever did it); leaving: gone. The loan is
        /// over either way, so a corpse removed before that tick never reads as a body gone missing (he would come again). Host.
        /// </summary>
        private static void RecordDeath(EntityAlive e)
        {
            corpses.Add(e.entityId);
            if (!ScRegistry.Loaded) return;
            CommunityState cs = ScCommunities.ById(Mathf.RoundToInt(e.Buffs.GetCustomVar(Cvar)) - 1);
            ScMilOwState s = cs != null && cs.Community != null ? cs.Community.Mil.Ow : null;
            if (s == null || s.Stage == StageNone || s.SoldierId != e.entityId) return;
            using (ScRegistry.Use(cs.Id))
            {
                bool with = s.Stage == StageWith;
                if (with) Lose(cs, s, "a real death");
                ClearState(s, RunOf(cs.Id), with ? "died a real death (counted lost)" : "died a real death on his way off");
            }
        }

        /// <summary>
        /// ScFollowers.Count: the loans this player's followers include - one sent (on the way: his place is kept) or with them,
        /// called by this player (single player, solo: every loan). Server only; any scope.
        /// </summary>
        internal static int FollowsCount(EntityPlayer player, bool solo)
        {
            if (!ScRegistry.Loaded) return 0;
            string pid = player != null ? ScPlayers.IdOf(player) : "";
            int n = 0;
            CommunityState[] all = ScCommunities.Array;
            for (int i = 0; i < all.Length; i++)
            {
                Community c = all[i] != null ? all[i].Community : null;
                if (c == null) continue;
                ScMilOwState s = c.Mil.Ow;
                if (s.Stage != StageSent && s.Stage != StageWith) continue;
                if (solo || (player != null && string.Equals(s.Caller ?? "", pid, StringComparison.Ordinal))) n++;
            }
            return n;
        }

        // ------------------------------------------------------------------ the save ----

        /// <summary>milow=: st:&lt;stage&gt; then ';' and name:value pairs (names %-escaped). Server only; nothing with no loan and no name kept.</summary>
        internal static void Write(Community c, StringBuilder sb)
        {
            if (c == null || sb == null) return;
            ScMilOwState s = c.Mil.Ow;
            if (s.Stage == StageNone && string.IsNullOrEmpty(s.LastName)) return;
            var o = new StringBuilder();
            o.Append("st:").Append(Num(s.Stage));
            if (s.SoldierId >= 0) o.Append(";sol:").Append(Num(s.SoldierId));
            if (s.Stage != StageNone)
            {
                o.Append(";by:").Append(ScInfluence.Esc(s.Caller ?? "")).Append(";byn:").Append(ScInfluence.Esc(s.CallerName ?? ""));
                o.Append(";chg:").Append(Num(s.Charge)).Append(";cid:").Append(Num(s.ChargeCid));
                o.Append(";cb:").Append(s.ClockBefore.ToString(CultureInfo.InvariantCulture)).Append(";cs:").Append(s.ClockSet.ToString(CultureInfo.InvariantCulture));
                if (s.Until > 0UL) o.Append(";until:").Append(s.Until.ToString(CultureInfo.InvariantCulture));
                if (!string.IsNullOrEmpty(s.Name)) o.Append(";nm:").Append(ScInfluence.Esc(s.Name));
                if (s.Lost) o.Append(";lost:1");
                if (s.Ammo) o.Append(";amm:1");
            }
            if (!string.IsNullOrEmpty(s.LastName)) o.Append(";last:").Append(ScInfluence.Esc(s.LastName));
            sb.AppendLine("milow=" + o);
        }

        /// <summary>milow= into the community. A part that does not read is skipped (logged); unknown parts are a later build's.</summary>
        internal static void Parse(Community c, string val)
        {
            if (c == null) return;
            ScMilOwState s = c.Mil.Ow;
            s.Clear();
            s.LastName = "";
            foreach (string part in (val ?? "").Split(';'))
            {
                int colon = part.IndexOf(':');
                if (colon <= 0) { if (part.Trim().Length > 0) Bad(part); continue; }
                string k = part.Substring(0, colon).Trim(), v = part.Substring(colon + 1).Trim();
                int n;
                ulong u;
                switch (k)
                {
                    case "st": if (I(v, out n) && n >= StageNone && n <= StageLeaving) s.Stage = n; else Bad(part); break;
                    case "sol": if (I(v, out n)) s.SoldierId = n; else Bad(part); break;
                    case "by": s.Caller = ScInfluence.Unesc(v); break;
                    case "byn": s.CallerName = ScInfluence.Unesc(v); break;
                    case "chg": if (I(v, out n)) s.Charge = Math.Max(0, n); else Bad(part); break;
                    case "cid": if (I(v, out n)) s.ChargeCid = n; else Bad(part); break;
                    case "cb": if (U(v, out u)) s.ClockBefore = u; else Bad(part); break;
                    case "cs": if (U(v, out u)) s.ClockSet = u; else Bad(part); break;
                    case "until": if (U(v, out u)) s.Until = u; else Bad(part); break;
                    case "nm": s.Name = ScInfluence.Unesc(v); break;
                    case "last": s.LastName = ScInfluence.Unesc(v); break;
                    case "lost": s.Lost = v == "1"; break;
                    case "amm": s.Ammo = v == "1"; break;
                }
            }
        }

        private static void Bad(string part) { ScLog.Warn("registry: milow part '" + part + "' does not read - skipped (round MIL4)"); }
        private static string Num(int n) { return n.ToString(CultureInfo.InvariantCulture); }
        private static bool I(string s, out int n) { return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out n); }
        private static bool U(string s, out ulong u) { return ulong.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out u); }

        // ------------------------------------------------------------------ the request (the server) ----

        /// <summary>The loan's Influence now (0: free - Influence or InfluenceRadio off).</summary>
        public static int Cost()
        {
            if (!ScInfluence.On || !ScConfig.InfluenceRadio) return 0;
            return Math.Max(0, ScConfig.MilitaryCostOverwatch);
        }

        /// <summary>Why this player cannot call Overwatch now (null: they can; Influence not asked), and GRANITE's spoken refusal. The scope's community.</summary>
        public static string WhyNot(EntityPlayer p, out string refusal)
        {
            refusal = null;
            if (!ScCommunity.IsHost) return L("scHostOnly");
            if (!ScRegistry.Loaded) return L("scActionNotReady");
            if (!ScConfig.Military) return L("scMilOff");
            if (!ScMilIntro.Contacted()) return L("scMiliNoContact");
            int need = Math.Max(1, ScConfig.MilitaryLevelOverwatch);
            if (ScMilitary.Level() < need)
            {
                refusal = ScMilVoice.RefuseBand;
                return string.Format(L("scMilNeedLevel"), ScMilitary.LevelLine(need), ScMilitary.LevelStart(need));
            }
            int fh = ScMilitary.FrozenHours();
            if (fh > 0) { refusal = ScMilVoice.RefuseClosed; return ScMilitary.FrozenText(fh); }
            Community c = ScRegistry.Community;
            if (c.Mil.Ow.Stage != StageNone) return L("scMilOwBusy");
            ulong t = ScMilitary.Clock(c, Kind);
            if (ScMilitary.Now() < t) { refusal = ScMilVoice.RefuseWait; return string.Format(L("scMilOwWait"), ScMilitary.HoursUntil(t)); }
            if (p != null && ScFollowers.Full(p)) return string.Format(L("scMilOwFull"), ScConfig.MaxFollowers);
            return null;
        }

        /// <summary>radio.mil.overwatch's act (ScActionsMilitary, after the radio's checks): WhyNot, the Influence, the charge, the clock, the loan.</summary>
        public static void Request(EntityPlayer sender, ScActionReply reply)
        {
            string refusal;
            string no = WhyNot(sender, out refusal);
            if (no != null)
            {
                reply.Fail(no);
                if (refusal != null) ScMilVoice.ToCaller(sender, refusal);
                return;
            }
            int cost = Cost(), have, shortfall, charged;
            string pid = ScPlayers.IdOf(sender);
            if (!ScInfluenceSpend.CanPay(sender, cost, out have, out shortfall))
            {
                ScLog.Out("influence: " + ScInfluence.Who(pid) + " cannot pay " + cost + " for GRANITE's Overwatch soldier - holds " + have + ", " + shortfall + " short: refused");
                reply.Fail(ScInfluenceSpend.ShortText(ScInfluenceSpend.KeyRadioShort, cost, shortfall, L("scMilWhatOverwatch")));
                ScMilVoice.ToCaller(sender, ScMilVoice.RefuseInfluence);
                return;
            }
            if (!ScInfluenceSpend.Charge(sender, cost, "GRANITE's Overwatch soldier", out charged, out shortfall))
            {
                ScLog.Warn("influence: GRANITE's Overwatch soldier was called but " + ScInfluence.Who(pid) + " could not be charged " + cost + " (" + shortfall + " short) - free this time");
                charged = 0;
            }
            Community c = ScRegistry.Community;
            int days = Math.Max(1, ScConfig.MilitaryClockOverwatch);
            ScMilOwState s = c.Mil.Ow;
            string last = s.LastName;
            s.Clear();
            s.LastName = last;
            s.Stage = StageSent;
            s.Caller = pid ?? "";
            s.CallerName = sender.PlayerDisplayName ?? "";
            s.Charge = charged;
            CommunityState payer = charged > 0 ? ScInfluence.Locate(pid, false) : null;
            s.ChargeCid = payer != null ? payer.Id : ScRegistry.CurrentId;
            s.ClockBefore = ScMilitary.Clock(c, Kind);
            s.ClockSet = ScMilitary.Now() + (ulong)days * TicksPerDay;
            c.Mil.Clocks[Kind] = s.ClockSet;
            Run run = RunOf(ScRegistry.CurrentId);
            run.CallerEid = sender.entityId;
            run.SearchSince = -1f;
            run.LostSince = -1f;
            sent++;
            string who = s.CallerName;
            ScOutposts.NoteLedger(string.Format(L("scMilLedgerDrop"), L("scMilWhatOverwatch"), charged, who));
            int hours = Math.Max(1, ScConfig.MilitaryOverwatchHours);
            string tell = charged > 0 ? "scMilOwSent" : "scMilOwSentFree";
            ScCommunity.TellKey(sender, tell, "", hours, charged);
            ScMilVoice.ToCaller(sender, ScMilVoice.OverwatchSent);
            ScLog.Out("military: " + who + " called GRANITE's Overwatch soldier (" + ScRegistry.Current.Label + ", level " + ScMilitary.Level() + ") for " + charged
                      + " Influence - " + hours + " game hours; the Overwatch clock now " + days + " day(s)");
            ScRegistry.SaveAtomic();
            reply.Done(string.Format(L(tell), hours, charged));
        }

        // ------------------------------------------------------------------ the loan (the server, each community's pass) ----

        /// <summary>Once a second (ScTicker), each community online in its scope: the loan's stage.</summary>
        public static void Tick(World w, EntityPlayer player)
        {
            try
            {
                if (!ScCommunity.IsHost || w == null || !ScRegistry.Loaded) return;
                float now = Time.time;
                if (corpses.Count > 0) RemoveCorpses(w);                                  // the delta review's NIT d
                if (now >= nextSweep) { nextSweep = now + SweepSeconds; Sweep(w); }     // the review's M1: stray marked bodies
                CommunityState cs = ScRegistry.Current;
                if (cs == null || cs.Personal) return;
                ScMilOwState s = cs.Community.Mil.Ow;
                if (s.Stage == StageNone) return;
                Run run = RunOf(cs.Id);
                if (now < run.NextTick) return;
                run.NextTick = now + TickSeconds;
                if (!ScConfig.Military)
                {
                    // GRANITE off: a call not come yet fails (refunded); a soldier with a player heads back
                    if (s.Stage == StageSent && s.Until == 0UL) { Fail(w, cs, s, run, "GRANITE is off (Military false)"); return; }
                    if (s.Stage != StageLeaving)
                    {
                        EntityAlive body = s.SoldierId >= 0 ? ScNpc.As(ScNpc.Loaded(w, s.SoldierId)) as EntityAlive : null;
                        Depart(w, cs, s, run, body != null && !body.IsDead() ? body : null, "GRANITE is off (Military false)", false);
                        return;
                    }
                }
                switch (s.Stage)
                {
                    case StageSent: TickSent(w, cs, s, run, now); break;
                    case StageWith: TickWith(w, cs, s, run, now); break;
                    case StageLeaving: TickLeaving(w, cs, s, run, now); break;
                }
            }
            catch (Exception e)
            {
                ScLog.Once("mil-ow-tick", e);
            }
        }

        private static EntityPlayer CallerOf(ScMilOwState s, Run run)
        {
            EntityPlayer p = ScMilDrops.CallerOf(run.CallerEid, s.Caller);
            if (p != null) run.CallerEid = p.entityId;
            return p;
        }

        /// <summary>
        /// On the way: a spot out of sight near the caller (online, alive, in the community) - he is made there and follows them.
        /// No spot in GiveUpSeconds of searching: the call fails (refunded) - the caller offline or dead counts too, the same budget
        /// (the review's L1: the call never waits forever). The caller no longer in the community (left, or put out, online or
        /// not): it fails at once. A loan already under way (his body lost): he comes again, with no refund, until his time is up
        /// (its caller out of the community: the loan is over).
        /// </summary>
        private static void TickSent(World w, CommunityState cs, ScMilOwState s, Run run, float now)
        {
            bool resume = s.Until > 0UL;
            if (resume && ScMilitary.Now() >= s.Until) { Gone(w, cs, s, run, "his time ran out before he found the caller again", false); return; }
            if (!string.IsNullOrEmpty(s.Caller) && ScPlayers.CommunityOfId(s.Caller) != cs.Id)
            {
                if (resume) Gone(w, cs, s, run, "his caller is no longer in the community", false);
                else Fail(w, cs, s, run, "the caller is no longer in the community");
                return;
            }
            if (run.SearchSince < 0f || now < run.SearchSince) run.SearchSince = now;
            EntityPlayer p = CallerOf(s, run);
            Vector3 pos;
            if (p != null && !p.IsDead() && Spot(w, p, out pos))
            {
                string why;
                EntityAlive npc = Make(w, cs, s, pos, p, out why);
                if (npc != null)
                {
                    Join(w, cs, s, run, npc, p, resume);
                    return;
                }
                ScLog.Once("mil-ow-make-" + why, "military: the Overwatch soldier could not be made - " + why + " (round MIL4; logged once per reason)");
            }
            if (now - run.SearchSince <= GiveUpSeconds) return;
            if (resume) { run.SearchSince = now; return; }       // a loan under way: on trying while his time lasts
            Fail(w, cs, s, run, (p == null ? "the caller offline at the end; " : p.IsDead() ? "the caller dead at the end; " : "") + "no spot within "
                 + ScConfig.EnclaveCallSpawnMin + "-" + ScConfig.EnclaveCallSpawnMax + " m out of sight in " + Mathf.RoundToInt(GiveUpSeconds) + " s");
        }

        /// <summary>E9's FighterSpot, any side: EnclaveCallSpawnMin..Max meters from the player, loose ground, out of every player's sight, settled.</summary>
        private static bool Spot(World w, EntityPlayer player, out Vector3 pos)
        {
            pos = Vector3.zero;
            GameRandom r = w.GetGameRandom();
            if (r == null) return false;
            float min = Mathf.Max(5f, ScConfig.EnclaveCallSpawnMin), max = Mathf.Max(min, ScConfig.EnclaveCallSpawnMax);
            for (int i = 0; i < SpotTries; i++)
            {
                float ang = r.RandomFloat * 360f;
                float dist = min + r.RandomFloat * (max - min);
                Vector3 at = player.position + Quaternion.Euler(0f, ang, 0f) * Vector3.forward * dist;
                Vector3 q;
                if (!ScBaseAttack.LooseSpot(w, at, player.position.y, min * 0.8f, out q)) continue;
                if (ScEnclavePeople.SeenByAny(w, q) || !ScRunners.Settled(w, q)) continue;
                pos = q;
                return true;
            }
            return false;
        }

        /// <summary>
        /// The soldier: round MILVO (the user's decision of 2026-12-20), a woman with MilitaryOverwatchFemaleChance, else a man -
        /// SC's top-tier survivor class of that sex (its Names: a first name of that sex), a rolled face of it (its race is the
        /// one ScVoice.SoldierChain reads, so the voice matches), MilitaryOverwatchArmor's armor, the sniper rifle and a melee
        /// weapon (Loadout), the same either way; a new first name (never LastName); pinned (Persist, StaticSpawner), marked
        /// (sc_milow). Null and why.
        /// </summary>
        private static EntityAlive Make(World w, CommunityState cs, ScMilOwState s, Vector3 at, EntityPlayer p, out string why)
        {
            why = null;
            GameRandom rnd = w.GetGameRandom();
            bool male = rnd.RandomFloat >= Mathf.Clamp01(ScConfig.MilitaryOverwatchFemaleChance);    // round MILVO: the coin
            string clsName = ScXnpc.ClassFor(male, 2);
            if (string.IsNullOrEmpty(clsName) && !male)
            {
                male = true;                                    // no female survivor class in this game: a man, as before MILVO
                clsName = ScXnpc.ClassFor(true, 2);
            }
            int cls = string.IsNullOrEmpty(clsName) ? 0 : EntityClass.FromString(clsName);
            if (cls == 0 || !ScCommunity.ClassExists(cls)) { why = "no survivor class to make the soldier of"; return null; }
            Look look = ScLooks.Roll(male, rnd, true);
            string set;
            string[] armor = ScArmorSets.Pick(ScConfig.MilitaryOverwatchArmor, rnd, out set);
            if (armor != null)
                for (int i = 0; i < ScArmorSets.Slots; i++)
                {
                    look.Gear[i] = armor[i];
                    look.Quality[i] = ArmorQuality;
                }
            string gun = Gun(rnd);
            string melee = ScLoadout.RandomMelee(rnd, Math.Max(0, ScConfig.MilitaryOverwatchMeleeTier));
            Loadout loadout = gun != null || melee != null ? new Loadout(gun, melee) : null;
            Vector3 d = p.position - at;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            EntityAlive npc;
            try
            {
                npc = ScSpawn.Create(cls, at + Nudge, new Vector3(0f, yaw, 0f), look, loadout, null, "GRANITE soldier");
                if (npc == null) { why = "no body could be made (class " + clsName + ")"; return null; }
                w.SpawnEntityInWorld(npc);
            }
            catch (Exception e)
            {
                ScLog.Once("mil-ow-spawn", e);
                why = "the spawn threw";
                return null;
            }
            NewName(npc, cls, s.LastName);
            npc.Buffs.SetCustomVar("Persist", 1f);
            ScCommunity.SetSynced(npc, Cvar, cs.Id + 1);
            npc.SetSpawnerSource(EnumSpawnerSource.StaticSpawner);
            ScDoors.Enable(npc, true);
            ScLog.Verbose("military: the Overwatch soldier (" + (male ? "a man" : "a woman") + ", " + clsName + ") wears " + (armor != null ? set + " (" + string.Join(", ", armor) + ")" : "the rolled gear")
                          + ", carries " + (gun ?? "a rolled gun") + " and " + (melee ?? "a rolled melee weapon"));
            return npc;
        }

        /// <summary>His first name: the one his spawn gave (a free name, ScUniqueNames / ScStreamerNames), unless it is the last loan's.</summary>
        private static void NewName(EntityAlive npc, int cls, string last)
        {
            EntityAliveSDXV4 v4 = npc as EntityAliveSDXV4;
            string now = v4 != null ? v4.FirstName : null;
            if (string.IsNullOrEmpty(last) || !string.Equals(now, last, StringComparison.OrdinalIgnoreCase)) return;
            for (int i = 1; i <= 8; i++)
            {
                string pick = ScUniqueNames.FreeName(cls, npc.entityId + i * 7919);
                if (!string.IsNullOrEmpty(pick) && !string.Equals(pick, last, StringComparison.OrdinalIgnoreCase))
                {
                    ScNpc.SetFirstName(npc, pick);
                    return;
                }
            }
        }

        /// <summary>
        /// The sniper rifle: one of ScLoadout.TaggedFirearms(MilitaryOverwatchGunTag, MilitaryOverwatchGunTier) at random (EFTX's
        /// bolt-action rifles of tier 3 and up when it is loaded), else MilitaryOverwatchGun when it is an item; null: neither.
        /// </summary>
        public static string Gun(GameRandom rnd)
        {
            List<string> pool = Guns();
            if (pool.Count > 0) return pool[rnd != null ? rnd.RandomRange(pool.Count) : 0];
            string g = ScConfig.MilitaryOverwatchGun;
            return !string.IsNullOrEmpty(g) && ItemClass.GetItemClass(g, true) != null ? g : null;
        }

        /// <summary>The rifles the rule finds in this game (empty: none - the fallback gun).</summary>
        public static List<string> Guns()
        {
            string tag = ScConfig.MilitaryOverwatchGunTag;
            return string.IsNullOrEmpty(tag) ? new List<string>() : ScLoadout.TaggedFirearms(tag, ScConfig.MilitaryOverwatchGunTier);
        }

        /// <summary>He has come: hired by the caller (or back with them after a load), his time set (the first coming), told, saved.</summary>
        private static void Join(World w, CommunityState cs, ScMilOwState s, Run run, EntityAlive npc, EntityPlayer p, bool resume)
        {
            s.SoldierId = npc.entityId;
            s.Ammo = false;
            TrimAmmo(npc, s);
            EntityAliveSDXV4 v4 = npc as EntityAliveSDXV4;
            s.Name = v4 != null && !string.IsNullOrEmpty(v4.FirstName) ? v4.FirstName : ScCommunity.DisplayName(npc);
            if (!resume) s.Until = ScMilitary.Now() + (ulong)Math.Max(1, ScConfig.MilitaryOverwatchHours) * TicksPerHour;
            s.Stage = StageWith;
            Hire(npc, p);
            run.SearchSince = run.LostSince = run.DownSince = run.BusySince = -1f;
            run.DepartLineAt = -1f;                      // round MILVO
            run.DownTold = false;
            if (!resume) came++;
            ScRegistry.SaveAtomic();
            string where = ScEnclaves.Where(p.position, npc.position);
            ScCommunity.TellKey(p, resume ? "scMilOwBack" : "scMilOwArrived", "", s.Name, where);
            if (!resume) Says(npc, "arrive", p);         // round MILVO: reporting in (the loan's first coming, not a reload)
            ScLog.Out("military: GRANITE's Overwatch soldier " + s.Name + " (entity " + npc.entityId + ", " + ScCommunity.ClassName(npc) + ") "
                      + (resume ? "is back with " : "came to ") + p.PlayerDisplayName + " - spawned " + Mathf.RoundToInt(ScRunners.XZ(npc.position, p.position))
                      + " m away at " + World.worldToBlockPos(npc.position) + "; with them until " + ClockText(s.Until) + " (round MIL4)");
        }

        /// <summary>
        /// With the caller: his body each second (lost: his mark looked for, else he comes again); the caller's lead kept; his downs
        /// (left down too long: lost); his time up - after a fight, mil.overwatchend and he leaves.
        /// </summary>
        private static void TickWith(World w, CommunityState cs, ScMilOwState s, Run run, float now)
        {
            EntityAlive npc = Body(w, cs, s, run, now);
            if (npc == null)
            {
                if (s.Stage == StageWith && s.SoldierId < 0 && ScMilitary.Now() >= s.Until) Gone(w, cs, s, run, "his time ran out while his body was away", false);
                return;
            }
            ClearLoot(npc);
            if (!s.Ammo) TrimAmmo(npc, s);
            KeepAmmo(npc, s, run, now);         // round MIL4a
            EntityPlayer p = CallerOf(s, run);
            bool down = ScDowned.IsDown(npc);
            if (DownWatch(cs, s, run, npc, down, now)) return;
            if (!down && p != null && !p.IsDead() && ScPlayers.InCommunity(p, cs.Id) && ScCommunity.HiredBy(npc) != p.entityId)
            {
                if (ScCommunity.HiredBy(npc) > 0) Unhire(npc);
                Hire(npc, p);
                ScLog.Out("military: the Overwatch soldier " + s.Name + " (entity " + npc.entityId + ") follows " + p.PlayerDisplayName + " again");
            }
            if (ScMilitary.Now() < s.Until || down) { run.BusySince = -1f; return; }
            if (InFight(npc))
            {
                if (run.BusySince < 0f || now < run.BusySince) run.BusySince = now;
                if (now - run.BusySince < FightCapSeconds) return;
            }
            if (p != null) ScMilVoice.ToCaller(p, ScMilVoice.OverwatchEnd);
            ScPlayers.TellCommunityKey("scMilOwEnd", "", s.Name);
            Depart(w, cs, s, run, npc, "his " + Math.Max(1, ScConfig.MilitaryOverwatchHours) + " hours are up"
                   + (run.BusySince >= 0f ? " (the fight went on " + Mathf.RoundToInt(now - run.BusySince) + " s)" : ""), false);
            run.DepartLineAt = now + DepartLineSeconds;   // round MILVO: the goodbye, once GRANITE's recall has been heard (TickLeaving)
        }

        /// <summary>A target of his alive: he is in a fight (the loan's end waits for it).</summary>
        private static bool InFight(EntityAlive npc)
        {
            EntityAlive t = npc.GetAttackTarget();
            if (t != null && !t.IsDead()) return true;
            t = npc.GetRevengeTarget();
            return t != null && !t.IsDead();
        }

        /// <summary>
        /// His downs: down - the community told (once per down), the clock started; up again - cleared. Down MilitaryOverwatchDownMinutes:
        /// lost (true: the loan ended here).
        /// </summary>
        private static bool DownWatch(CommunityState cs, ScMilOwState s, Run run, EntityAlive npc, bool down, float now)
        {
            if (!down)
            {
                if (run.DownSince >= 0f)
                {
                    ScLog.Out("military: the Overwatch soldier " + s.Name + " (entity " + npc.entityId + ") is up again");
                    Says(npc, "revived", NearestPlayer(ScCommunity.World, npc.position));    // round MILVO: thanks for the revive
                }
                run.DownSince = -1f;
                run.DownTold = false;
                return false;
            }
            if (run.DownSince < 0f || now < run.DownSince) run.DownSince = now;
            int minutes = Math.Max(1, ScConfig.MilitaryOverwatchDownMinutes);
            if (!run.DownTold)
            {
                run.DownTold = true;
                ScPlayers.TellCommunityKey("scMilOwDown", "", s.Name, minutes);
                ScLog.Out("military: the Overwatch soldier " + s.Name + " (entity " + npc.entityId + ") is down - lost in " + minutes + " min unless revived");
            }
            if (now - run.DownSince < minutes * 60f) return false;
            Lose(cs, s, "left down " + minutes + " min");
            Depart(ScCommunity.World, cs, s, run, npc, "GRANITE counted him lost", true);
            return true;
        }

        /// <summary>GRANITE counts him lost: -MilitaryOverwatchLostRep reputation, mil.soldierlost, the community told. The loan ends (the caller's next step).</summary>
        private static void Lose(CommunityState cs, ScMilOwState s, string why)
        {
            s.Lost = true;
            lost++;
            int rep = Math.Max(0, ScConfig.MilitaryOverwatchLostRep);
            int made = rep > 0 ? ScMilitary.AddRep(-rep, "scMilWhyOwLost", "the Overwatch soldier " + s.Name + " lost: " + why, true) : 0;
            ScPlayers.TellCommunityKey("scMilOwLost", "", s.Name, made);          // made: the change, -5 (0 at the floor)
            ScMilVoice.ToCommunity(ScMilVoice.SoldierLost);
            ScLog.Out("military: GRANITE counts the Overwatch soldier " + s.Name + " lost (" + why + ") - " + made + " reputation (round MIL4)");
        }

        /// <summary>
        /// His body, loaded and alive, else null. A real death: lost, the loan over. An id that does not load for LostSeconds with
        /// the caller online: a loaded body with his mark is taken, else he comes again (Sent, no refund) while his time lasts.
        /// </summary>
        private static EntityAlive Body(World w, CommunityState cs, ScMilOwState s, Run run, float now)
        {
            EntityAlive npc = s.SoldierId >= 0 ? ScNpc.As(ScNpc.Loaded(w, s.SoldierId)) as EntityAlive : null;
            if (npc != null && npc.IsDead())
            {
                int id = s.SoldierId;
                if (s.Stage == StageWith) Lose(cs, s, "a real death");
                RemoveBody(w, id);
                ClearState(s, run, s.Stage == StageWith ? "died a real death (counted lost)" : "died a real death on his way off");
                return null;
            }
            if (npc != null) { run.LostSince = -1f; return npc; }
            if (s.Stage != StageWith) return null;
            EntityPlayer p = CallerOf(s, run);
            if (p == null) { run.LostSince = -1f; return null; }        // the caller away: his body may well be away with the world
            if (run.LostSince < 0f || now < run.LostSince) run.LostSince = now;
            if (now - run.LostSince < LostSeconds) return null;
            EntityAlive found = FindMarked(w, cs.Id, s.SoldierId);
            run.LostSince = -1f;
            if (found != null)
            {
                ScLog.Out("military: the Overwatch soldier's body is entity " + found.entityId + " now (was " + s.SoldierId + ")");
                s.SoldierId = found.entityId;
                ScRegistry.SaveAtomic();
                return found;
            }
            ScLog.Out("military: the Overwatch soldier's body (entity " + s.SoldierId + ") did not load near " + p.PlayerDisplayName + " - he comes again");
            if (s.SoldierId >= 0) ScRegistry.Doomed.Add(s.SoldierId);
            s.SoldierId = -1;
            s.Ammo = false;
            s.Stage = StageSent;
            run.SearchSince = -1f;
            ScRegistry.SaveAtomic();
            return null;
        }

        /// <summary>A loaded body with this community's Overwatch mark (not skip), extras removed. Null: none.</summary>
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
                    || Mathf.RoundToInt(e.Buffs.GetCustomVar(Cvar)) != cid + 1) continue;
                if (found == null) found = e; else extra.Add(e);
            }
            foreach (EntityAlive e in extra) RemoveBody(w, e.entityId);
            return found;
        }

        /// <summary>He leaves (lost: GRANITE counted him lost): unhired, a walk away from the nearest player (Leaving); no body: gone now.</summary>
        private static void Depart(World w, CommunityState cs, ScMilOwState s, Run run, EntityAlive npc, string why, bool lostNow)
        {
            if (npc == null) { Gone(w, cs, s, run, why + " (his body away)", false); return; }
            Unhire(npc);
            EntityPlayer p = NearestPlayer(w, npc.position);
            Vector3 dir = p != null ? npc.position - p.position : Vector3.forward;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = Quaternion.Euler(0f, w.GetGameRandom().RandomFloat * 360f, 0f) * Vector3.forward;
            run.AwayTo = npc.position + dir.normalized * AwayDistance;
            run.DepartAt = Time.time;
            run.NextStep = 0f;
            s.Stage = StageLeaving;
            if (lostNow) s.Lost = true;
            ScRegistry.SaveAtomic();
            ScLog.Out("military: the Overwatch soldier " + s.Name + " (entity " + npc.entityId + ") heads back - " + why + " (round MIL4)");
        }

        /// <summary>Leaving: his walk away (a downed body lies until it is out of sight); out of every player's sight or far: removed.</summary>
        private static void TickLeaving(World w, CommunityState cs, ScMilOwState s, Run run, float now)
        {
            EntityAlive npc = s.SoldierId >= 0 ? ScNpc.As(ScNpc.Loaded(w, s.SoldierId)) as EntityAlive : null;
            if (npc == null || npc.IsDead()) { Gone(w, cs, s, run, npc == null ? "his body is not loaded" : "his body died", npc == null); return; }
            ClearLoot(npc);
            KeepAmmo(npc, s, run, now);         // round MIL4a: until he is gone, never after
            if (run.DepartAt < 0f || now < run.DepartAt) { run.DepartAt = now; run.AwayTo = npc.position + Vector3.forward * AwayDistance; }
            if (ScCommunity.HiredBy(npc) > 0) Unhire(npc);
            bool down = ScDowned.IsDown(npc);
            if (run.DepartLineAt >= 0f && now >= run.DepartLineAt)
            {
                run.DepartLineAt = -1f;
                if (!down) Says(npc, "depart", NearestPlayer(w, npc.position));    // round MILVO: "That's my time. Heading back."
            }
            if (!down && now >= run.NextStep)
            {
                run.NextStep = now + StepSeconds;
                Vector3 at;
                if (ScEnclaveDeals.StepToward(w, npc.position, run.AwayTo, out at)) ScEnclavePeople.GuardAt(npc, at, run.AwayTo);
            }
            float walked = now - run.DepartAt;
            if (walked < WalkSeconds) return;
            bool far = NearestPlayerDistance(w, npc.position) > GoneRange;
            if (far || !ScEnclavePeople.SeenByAny(w, npc.position) || walked > WalkCapSeconds)
                Gone(w, cs, s, run, far ? "far from every player" : walked > WalkCapSeconds ? "the walk's cap" : "out of sight", false);
        }

        /// <summary>He is gone: his body out of the world (unloaded: removed when it loads), the loan over.</summary>
        private static void Gone(World w, CommunityState cs, ScMilOwState s, Run run, string why, bool unloaded)
        {
            int id = s.SoldierId;
            RemoveBody(w, id);
            ClearState(s, run, why + (unloaded ? " (removed when it loads)" : ""));
        }

        /// <summary>The loan's record cleared (the name kept as the last), saved, logged.</summary>
        private static void ClearState(ScMilOwState s, Run run, string why)
        {
            string name = s.Name, last = !string.IsNullOrEmpty(s.Name) ? s.Name : s.LastName;
            int id = s.SoldierId;
            s.Clear();
            s.LastName = last ?? "";
            run.DepartAt = run.DownSince = run.BusySince = run.LostSince = run.SearchSince = -1f;
            run.DepartLineAt = -1f;             // round MILVO
            run.DownTold = false;
            run.NextAmmo = 0f;                  // round MIL4a: the next loan starts its own count and its own first-refill line
            run.AmmoBody = -1;
            run.MagMax = 0;
            run.AmmoTold = false;
            ScRegistry.SaveAtomic();
            ScLog.Out("military: GRANITE's Overwatch loan is over" + (string.IsNullOrEmpty(name) ? "" : " - " + name) + (id >= 0 ? " (entity " + id + ")" : "") + ": " + why);
        }

        /// <summary>
        /// The call fell through before he came: Influence back to the caller in the community it was charged in, the clock back
        /// when unchanged, the caller told, a ledger line, mil.calledoff. noRefundTell: the refund is not told (Retire on a disband
        /// that zeroes the Influence next: "called off" only).
        /// </summary>
        private static void Fail(World w, CommunityState cs, ScMilOwState s, Run run, string why, bool noRefundTell = false)
        {
            Community c = cs.Community;
            if (ScMilitary.Clock(c, Kind) == s.ClockSet)
            {
                if (s.ClockBefore == 0UL) c.Mil.Clocks.Remove(Kind);
                else c.Mil.Clocks[Kind] = s.ClockBefore;
            }
            int back = 0;
            if (s.Charge > 0)
            {
                if (ScInfluence.Refund(s.ChargeCid, s.Caller ?? "", s.Charge, "GRANITE's Overwatch soldier never came (" + why + ")")) back = s.Charge;
                else ScLog.Warn("influence: GRANITE's Overwatch soldier never came (" + why + ") - the " + s.Charge + " could not go back to " + ScInfluence.Who(s.Caller ?? ""));
            }
            EntityPlayer p = CallerOf(s, run);
            if (p != null)
            {
                ScCommunity.TellKey(p, back > 0 && !noRefundTell ? "scMilDropRefund" : "scMilDropFailed", "ui_denied", ScCommunity.LocArg("scMilWhatOverwatch"), back);
                ScMilVoice.ToCaller(p, ScMilVoice.CalledOff);
            }
            ScOutposts.NoteLedger(string.Format(L("scMilLedgerRefund"), L("scMilWhatOverwatch"), back));
            refunded++;
            int id = s.SoldierId;
            if (id >= 0) RemoveBody(w, id);
            ClearState(s, run, "the call failed (" + why + ") - " + back + " Influence back, the clock back");
        }

        // ------------------------------------------------------------------ his body's handling ----

        /// <summary>
        /// His loose rounds for the gun made MilitaryOverwatchAmmo (100; the user's decision of 2026-12-20), once per body: the
        /// starting stack cut to it, or topped up to it with the gun's first ammo (into his bag) - nobody can hand him more. Not
        /// with Locked and Loaded's magazines: their rounds are L&amp;L's.
        /// </summary>
        private static void TrimAmmo(EntityAlive npc, ScMilOwState s)
        {
            s.Ammo = true;
            try
            {
                if (ScMags.Active) return;
                ItemClass gun = ScAmmo.PairGun(npc);
                ItemActionRanged r = ScAmmo.RangedAction(gun);
                if (r == null) return;
                int keep = Math.Max(0, ScConfig.MilitaryOverwatchAmmo), took = 0, added = 0;
                ItemValue first = null;
                foreach (string name in r.MagazineItemNames)
                {
                    ItemValue iv = ItemClass.GetItem(name, true);
                    if (iv == null || iv.IsEmpty()) continue;
                    if (first == null) first = iv;
                    int have = ScAmmo.InStores(npc, iv.type);
                    if (have > keep) took += ScAmmo.TakeRounds(npc, iv, have - keep);
                    keep = Math.Max(0, keep - have);
                }
                if (keep > 0 && first != null) added = ScAmmo.AddRounds(npc, first, keep);
                if (took > 0 || added > 0)
                    ScLog.Verbose("military: the Overwatch soldier carries " + ScConfig.MilitaryOverwatchAmmo + " round(s) - " + took + " taken, " + added + " added");
            }
            catch (Exception e) { ScLog.Once("mil-ow-ammo", e); }
            ScRegistry.SaveAtomic();
        }

        /// <summary>
        /// Round MIL4a (the user, 2026-12-20: with Locked and Loaded he spawned with 4 magazines, 40 rounds, and ran dry after
        /// about 22 kills): his rounds kept up while he is out - With and Leaving, until he is gone, never after (no body is
        /// left: Gone removes it) - every AmmoSeconds, on the host, while MilitaryOverwatchInfiniteAmmo is on. A top-up, not a
        /// patch on ammo use:
        ///  - He reloads his rifle by L&amp;L magazine (ScMags.Carries: one seated in it, or one for it in his bag or toolbelt):
        ///    once the rounds L&amp;L counts for it (ScMags.TryRounds: his magazines for it plus the one in the gun) fall below
        ///    half the most seen on this body (his starting allotment, or more after a refill), every magazine for it in his
        ///    bag and toolbelt is filled (ScMags.Refill with each of the gun's ammo names: same-ammo part-loaded ones first,
        ///    then the empties). Only magazines already there: none is made, so the empties a reload leaves fill up instead
        ///    of piling up. The magazine in the gun is never touched (L&amp;L keeps it in the gun's own count, and its reload
        ///    takes the incoming magazine from the bag in one step on this same thread), so a reload under way is never broken.
        ///    Half, not "any round short": each refill is one line of L&amp;L's own log, so this asks about once every two
        ///    magazines.
        ///  - Else (no L&amp;L, its adapter off, or a gun it has no magazines for: he reloads from loose rounds): his loose rounds
        ///    for the gun kept at MilitaryOverwatchAmmo (the gun's first ammo into his bag, ScAmmo.AddRounds: never past the
        ///    bag's room, never dropped).
        /// Nothing of it can be taken: his gear is locked (scMilGearStays), a real death empties his bag, window and loot
        /// (OnBodyDied, after L&amp;L's own SetDead prefix put the magazine in the gun into the bag) and removes the corpse,
        /// and every other end takes the body out of the world (RemoveBody, no drop). One log line at a loan's first refill.
        /// </summary>
        private static void KeepAmmo(EntityAlive npc, ScMilOwState s, Run run, float now)
        {
            if (!ScConfig.MilitaryOverwatchInfiniteAmmo || npc == null || npc.IsDead() || now < run.NextAmmo) return;
            run.NextAmmo = now + AmmoSeconds;
            try
            {
                ItemClass gun = ScAmmo.PairGun(npc);
                ItemActionRanged r = ScAmmo.RangedAction(gun);
                if (r == null) return;
                if (run.AmmoBody != npc.entityId) { run.AmmoBody = npc.entityId; run.MagMax = 0; }
                string gunName = gun.GetItemName();
                int added = 0;
                string how;
                if (ScMags.Active && ScMags.Carries(npc, ScMags.GunValue(npc, gun)))
                {
                    int have;
                    if (!ScMags.TryRounds(npc, gunName, out have)) return;
                    if (have > run.MagMax) run.MagMax = have;
                    // Below half of the most seen, or no loaded spare left (the rounds outside the gun he holds): after a
                    // load the most seen starts at what he has, so a low start would otherwise wait for 0 (the review's L2).
                    ItemValue held = ScMags.GunValue(npc, gun);
                    int spare = have - (held != null ? held.Meta : 0);
                    if (have * 2 >= Math.Max(1, run.MagMax) && spare > 0) return;
                    foreach (string ammo in r.MagazineItemNames) added += ScMags.Refill(npc, gunName, ammo, RefillAsk);
                    int after;
                    if (added > 0 && ScMags.TryRounds(npc, gunName, out after) && after > run.MagMax) run.MagMax = after;
                    how = "his Locked and Loaded magazines refilled, " + have + " -> " + (have + added) + " round(s)";
                }
                else
                {
                    int keep = Math.Max(0, ScConfig.MilitaryOverwatchAmmo), have = 0;
                    ItemValue first = null;
                    foreach (string name in r.MagazineItemNames)
                    {
                        ItemValue iv = ItemClass.GetItem(name, true);
                        if (iv == null || iv.IsEmpty()) continue;
                        if (first == null) first = iv;
                        have += ScAmmo.InStores(npc, iv.type);
                    }
                    if (first == null || have >= keep) return;
                    added = ScAmmo.AddRounds(npc, first, keep - have);
                    how = "his loose rounds kept at " + keep + ", " + have + " -> " + (have + added);
                }
                if (added <= 0) return;
                refills++;
                refillRounds += added;
                if (run.AmmoTold) return;
                run.AmmoTold = true;
                ScLog.Out("military: the Overwatch soldier " + s.Name + " (entity " + npc.entityId + ", " + gunName + ") gets his rounds kept up while he is out - "
                          + how + " (round MIL4a; later refills are counted in sc mil overwatch, not logged)");
            }
            catch (Exception e) { ScLog.Once("mil-ow-keepammo", e); }
        }

        /// <summary>His body out of the world (loaded: now; else when it loads: ScRegistry.Doomed).</summary>
        private static void RemoveBody(World w, int id)
        {
            if (id < 0 || w == null) return;
            EntityAlive npc = ScNpc.As(ScNpc.Loaded(w, id)) as EntityAlive;
            if (npc == null) { ScRegistry.Doomed.Add(id); return; }
            try
            {
                if (ScCommunity.HiredBy(npc) > 0) Unhire(npc);
                ScCommunity.ClearSynced(npc, Cvar);
                ScRuns.RemoveEntity(npc);
                ScRunners.ClearScoreCaches(id);
                ScLooks.Forget(id);
            }
            catch (Exception e) { ScLog.Once("mil-ow-remove", e); }
        }

        /// <summary>He follows the player: SC's hire shape (as the stranded soldier's: leader and owner, Persist, the default stance), never billed.</summary>
        private static void Hire(EntityAlive npc, EntityPlayer player)
        {
            ScCommunity.DropPath(npc);
            ScNpc.SetLeaderAndOwner(npc.entityId, player.entityId);
            if (npc.Buffs.HasCustomVar("Leader")) npc.Buffs.SetCustomVar("Leader", npc.Buffs.GetCustomVar("Leader"), true, CVarOperation.set, true);
            if (npc.Buffs.HasCustomVar("Owner")) npc.Buffs.SetCustomVar("Owner", npc.Buffs.GetCustomVar("Owner"), true, CVarOperation.set, true);
            npc.Buffs.SetCustomVar("Persist", 1f);
            ScOrders.DefaultStanceOnce(npc);
        }

        private static void Unhire(EntityAlive npc)
        {
            int lead = ScCommunity.HiredBy(npc);
            World w = ScCommunity.World;
            EntityPlayer pl = lead > 0 && w != null ? w.GetEntity(lead) as EntityPlayer : null;
            ScCommunity.Detach(npc, pl);
        }

        private static EntityPlayer NearestPlayer(World w, Vector3 at)
        {
            EntityPlayer best = null;
            float bd = float.MaxValue;
            List<EntityPlayer> list = w.Players != null ? w.Players.list : null;
            if (list == null) return null;
            for (int i = 0; i < list.Count; i++)
            {
                EntityPlayer p = list[i];
                if (p == null || p.IsDead()) continue;
                float d = ScRunners.XZ(p.position, at);
                if (d < bd) { best = p; bd = d; }
            }
            return best;
        }

        private static float NearestPlayerDistance(World w, Vector3 at)
        {
            EntityPlayer p = NearestPlayer(w, at);
            return p != null ? ScRunners.XZ(p.position, at) : float.MaxValue;
        }

        private static string ClockText(ulong t)
        {
            return "day " + GameUtils.WorldTimeToDays(t) + " " + GameUtils.WorldTimeToHours(t).ToString("00", CultureInfo.InvariantCulture) + ":"
                   + GameUtils.WorldTimeToMinutes(t).ToString("00", CultureInfo.InvariantCulture);
        }

        // ------------------------------------------------------------------ the community's end, stray bodies ----

        /// <summary>
        /// The review's M1: the community's loan ends with the community (ScMembership: a disband, a record joining another;
        /// beside ScMilContracts.RetireAll) - a first coming still on its way fails and is refunded (Fail: the clock back too; on a
        /// disband the refund then goes the way of the community's other Influence); a soldier who came is unhired and taken out of
        /// the world now (no community is left to walk him home; an unloaded body when it loads). influenceLost: the disband then
        /// zeroes the community's Influence, so the caller is not told of a refund (the delta review's NIT c: the disband's own
        /// tell says what was lost). Server, main thread.
        /// </summary>
        internal static void Retire(CommunityState cs, string why, bool influenceLost)
        {
            if (cs == null || cs.Community == null) return;
            ScMilOwState s = cs.Community.Mil.Ow;
            if (s.Stage == StageNone) return;
            try
            {
                using (ScRegistry.Use(cs.Id))
                {
                    World w = ScCommunity.World;
                    Run run = RunOf(cs.Id);
                    retired++;
                    if (s.Stage == StageSent && s.Until == 0UL) Fail(w, cs, s, run, why, influenceLost);
                    else Gone(w, cs, s, run, why, s.SoldierId >= 0 && (w == null || ScNpc.Loaded(w, s.SoldierId) == null));
                }
                runs.Remove(cs.Id);
            }
            catch (Exception e)
            {
                ScLog.Once("mil-ow-retire", e);
            }
        }

        /// <summary>The real deaths RecordDeath saw: each corpse still loaded taken out of the world (its mark cleared). Host.</summary>
        private static void RemoveCorpses(World w)
        {
            foreach (int id in corpses)
                if (ScNpc.Loaded(w, id) != null) RemoveBody(w, id);
            corpses.Clear();
        }

        /// <summary>
        /// The review's M1: a loaded body with the Overwatch mark that no loan holds is taken out of the world - its community gone
        /// or at no loan, or a second body while the loan's own is loaded or the loan is not With (a With loan whose own body is
        /// missing keeps it: Body's FindMarked may take it). Host, every SweepSeconds.
        /// </summary>
        private static void Sweep(World w)
        {
            List<Entity> all = w.Entities != null ? w.Entities.list : null;
            if (all == null) return;
            List<int> drop = null;
            for (int i = 0; i < all.Count; i++)
            {
                EntityAlive e = all[i] as EntityAlive;
                if (e == null || e.IsDead() || !IsSoldierBody(e)) continue;
                CommunityState c = ScCommunities.ById(Mathf.RoundToInt(e.Buffs.GetCustomVar(Cvar)) - 1);
                ScMilOwState s = c != null && c.Community != null ? c.Community.Mil.Ow : null;
                if (s != null && s.Stage != StageNone)
                {
                    if (s.SoldierId == e.entityId) continue;
                    if (s.Stage == StageWith && (s.SoldierId < 0 || ScNpc.Loaded(w, s.SoldierId) == null)) continue;
                }
                if (drop == null) drop = new List<int>();
                drop.Add(e.entityId);
            }
            if (drop == null) return;
            foreach (int id in drop)
            {
                RemoveBody(w, id);
                orphans++;
                ScLog.Out("military: a body with the Overwatch mark (entity " + id + ") that no loan holds was taken out of the world (round MIL4)");
            }
        }

        // ------------------------------------------------------------------ "Head back" (the talk's op) ----

        /// <summary>
        /// mil.ow.headback (DialogActionScMilOwHeadBack, the talk's "Yes. Head back."; the user's decision of 2026-12-20): the
        /// soldier heads back now. The loan is found by his mark, not the sender's community (the delta review's NIT b: a caller
        /// who left the community since keeps him, his row and this). His caller only (the row shows to his leader; the server
        /// checks the caller's id), from beside him (TalkRange), never while he is down (the delta review's L1: the loss and its
        /// reputation stand). Each refusal is told (NIT a). Mil.overwatchend's first line to the caller (L2: its second is "time's
        /// up"), the community told, the walk off as at the normal end (Depart: unhired at once, so his follower place frees). No
        /// refund; the clock stands.
        /// </summary>
        [ScAction(OpHeadBack, ScActionAccess.Anyone)]
        private static void HeadBack(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            int id = args.Int(0, -1);
            World w = ScCommunity.World;
            EntityAlive npc = w != null && id >= 0 ? ScNpc.As(ScNpc.Loaded(w, id)) as EntityAlive : null;
            CommunityState cs = npc != null && IsSoldierBody(npc) ? ScCommunities.ById(Mathf.RoundToInt(npc.Buffs.GetCustomVar(Cvar)) - 1) : null;
            ScMilOwState s = cs != null && !cs.Personal && cs.Community != null ? cs.Community.Mil.Ow : null;
            if (sender == null) { reply.Done(); return; }
            string who = sender.PlayerDisplayName ?? "";
            string key = null, why = null;
            if (s == null || s.Stage != StageWith || s.SoldierId != id || npc.IsDead()) { key = "scActionFailed"; why = "no loan of his is with its caller now"; }
            else if (!string.Equals(s.Caller ?? "", ScPlayers.IdOf(sender) ?? "", StringComparison.Ordinal)) { key = "scMilOwHeadBackNotYours"; why = "not his caller"; }
            else if (Vector3.Distance(sender.position, npc.position) > TalkRange) { key = "scNotLoaded"; why = "not within " + TalkRange + " m of him"; }
            else if (ScDowned.IsDown(npc)) { key = "scDownedBusy"; why = "he is down (revived first: Head back never ends a loan he is being lost from)"; }
            if (key != null)
            {
                ScCommunity.TellKey(sender, key, "ui_denied", s != null && !string.IsNullOrEmpty(s.Name) ? s.Name : npc != null ? ScCommunity.DisplayName(npc) : "");
                ScLog.Out("military: a Head back for the Overwatch soldier (entity " + id + ") from " + who + " refused - " + why);
                // round MILVO: the soldier says it too - "Only the one who called me in can send me back." - to that player
                if (key == "scMilOwHeadBackNotYours") Refuses(npc, "notyours", "Head back from a player who did not call them", sender);
                reply.Done();
                return;
            }
            using (ScRegistry.Use(cs.Id))
            {
                headedBack++;
                Refuses(npc, "headback", "Head back", sender);  // round MILVO: "Copy. Heading back." (a talk line to the player who chose it)
                ScMilVoice.ToCaller(sender, ScMilVoice.OverwatchEnd, 1);
                ScPlayers.TellCommunityKey("scMilOwHeadedBack", "", s.Name, who);
                if (ScPlayers.CommunityOf(sender) != cs.Id) ScCommunity.TellKey(sender, "scMilOwHeadedBack", "", s.Name, who);   // a caller who left since
                Depart(w, cs, s, RunOf(cs.Id), npc, who + " sent him back early (Head back: no refund, the clock stands)", false);
            }
            reply.Done();
        }

        // ------------------------------------------------------------------ round MILVO: the soldier's own moments ----

        /// <summary>Round MILVO: the goodbye (sol.depart) this long after GRANITE's recall on the radio (Time.time seconds).</summary>
        private const float DepartLineSeconds = 3f;

        /// <summary>
        /// Round MILVO: one of the soldier's own moments (sol.&lt;moment&gt;: arrive, revived, depart) in a soldier's voice, for
        /// everyone in earshot (ScBarks.Say); they turn to faceTo. Clip-only: not recorded yet, nothing is said. Server.
        /// </summary>
        private static void Says(EntityAlive npc, string moment, Entity faceTo)
        {
            try
            {
                if (npc == null || npc.IsDead() || !ScConfig.VoiceLines) return;
                ScBarks.Say(npc, "sol." + moment, "the Overwatch soldier's " + moment + " (round MILVO)", true, false, faceTo);
            }
            catch (Exception e)
            {
                ScLog.Once("mil-ow-says-" + moment, e);
            }
        }

        /// <summary>Round MILVO: the soldier's answer to a talk's choice (sol.&lt;moment&gt;: headback, notyours), as SC's refusals are said (ScVoiceRoutes.SayRefusalOf).</summary>
        private static void Refuses(EntityAlive npc, string moment, string why, EntityPlayer talker)
        {
            ScVoiceRoutes.SayRefusalOf(npc, "sol." + moment, why + " (round MILVO)", false, talker);
        }

        // ------------------------------------------------------------------ the radio's line ----

        /// <summary>
        /// The Support section's Overwatch line for this player (the server's words): the loan (on the way, with whom and how long,
        /// down, heading back), else why it cannot be called (ready false), else what it does and costs. ready: Request can be pressed.
        /// </summary>
        public static string Line(EntityPlayer p, out bool ready)
        {
            ready = false;
            if (!ScCommunity.IsHost || !ScRegistry.Loaded) return "";
            ScMilOwState s = ScRegistry.Community.Mil.Ow;
            string label = L("scMilSupportOverwatch");
            string caller = s.CallerName.Length > 0 ? s.CallerName : "?";
            switch (s.Stage)
            {
                case StageSent:
                    return string.Format(L("scMilOwOnWay"), caller);
                case StageWith:
                {
                    Run run;
                    if (runs.TryGetValue(ScRegistry.CurrentId, out run) && run.DownSince >= 0f)
                    {
                        float left = Math.Max(1, ScConfig.MilitaryOverwatchDownMinutes) * 60f - (Time.time - run.DownSince);
                        return string.Format(L("scMilOwDownLine"), s.Name, ScMilRecon.ClockText(left));
                    }
                    ulong now = ScMilitary.Now();
                    int hours = s.Until > now ? (int)Math.Ceiling((s.Until - now) / (double)TicksPerHour) : 0;
                    return string.Format(L("scMilOwWith"), s.Name, caller, Math.Max(0, hours));
                }
                case StageLeaving:
                    return string.Format(L("scMilOwLeaving"), s.Name);
            }
            string refusal;
            string why = WhyNot(p, out refusal);
            if (why != null) return string.Format(L("scMilSupportWhy"), label, why);
            ready = true;
            int cost = Cost();
            return string.Format(L("scMilOwOffer"), cost > 0 ? string.Format(L("scMilCost"), cost) : L("scMilCostFree"), Math.Max(1, ScConfig.MilitaryOverwatchHours));
        }

        // ------------------------------------------------------------------ the console ----

        /// <summary>
        /// sc mil overwatch [send | end | lose | status]: send - a soldier comes to me now, free, no clock (any level); end - his time is
        /// up now (he leaves after a fight); lose - GRANITE counts him lost now (the reputation too); status (default) - the loan, the
        /// rifles the rule finds, the counters.
        /// </summary>
        public static void ConsoleCmd(List<string> p, Action<string> output, EntityPlayer me)
        {
            string a = p.Count > 2 ? p[2].ToLowerInvariant() : "status";
            CommunityState cs = ScRegistry.Current;
            ScMilOwState s = cs.Community.Mil.Ow;
            Run run = RunOf(cs.Id);
            World w = ScCommunity.World;
            switch (a)
            {
                case "send":
                {
                    if (me == null) { output("[SC] sc mil overwatch send needs a player in the world (he comes to you)"); return; }
                    if (s.Stage != StageNone) { output("[SC] a loan is under way (" + StageNames[s.Stage] + ") - sc mil overwatch end first"); return; }
                    string last = s.LastName;
                    s.Clear();
                    s.LastName = last;
                    s.Stage = StageSent;
                    s.Caller = ScPlayers.IdOf(me) ?? "";
                    s.CallerName = me.PlayerDisplayName ?? "";
                    s.ChargeCid = cs.Id;
                    s.ClockBefore = s.ClockSet = ulong.MaxValue;        // forced: the clock untouched
                    run.CallerEid = me.entityId;
                    run.SearchSince = -1f;
                    ScRegistry.SaveAtomic();
                    output("[SC] an Overwatch soldier is on his way to you (forced: free, no clock) - he comes from " + ScConfig.EnclaveCallSpawnMin + "-"
                           + ScConfig.EnclaveCallSpawnMax + " m out of sight");
                    return;
                }
                case "end":
                    if (s.Stage == StageNone) { output("[SC] no loan for " + cs.Label); return; }
                    if (s.Stage == StageSent && s.Until == 0UL) { Fail(w, cs, s, run, "sc mil overwatch end"); output("[SC] the call is called off (refunded)"); return; }
                    if (s.Stage == StageWith) { s.Until = ScMilitary.Now(); ScRegistry.SaveAtomic(); output("[SC] his time is up now - he leaves after any fight"); return; }
                    Gone(w, cs, s, run, "sc mil overwatch end", false);
                    output("[SC] the soldier is gone");
                    return;
                case "lose":
                {
                    if (s.Stage != StageWith) { output("[SC] no soldier with a player now"); return; }
                    EntityAlive npc = s.SoldierId >= 0 && w != null ? ScNpc.As(ScNpc.Loaded(w, s.SoldierId)) as EntityAlive : null;
                    Lose(cs, s, "sc mil overwatch lose");
                    Depart(w, cs, s, run, npc, "GRANITE counted him lost (the console)", true);
                    output("[SC] GRANITE counts him lost - the reputation and line as in play");
                    return;
                }
                case "status":
                    foreach (string line in StatusLines(cs)) output("[SC] " + line);
                    return;
                default:
                    output("[SC] usage: sc mil overwatch [send | end | lose | status]");
                    return;
            }
        }

        /// <summary>sc mil overwatch status and sc mil: the loan, the gear rule's answers, the counters.</summary>
        internal static List<string> StatusLines(CommunityState cs)
        {
            var o = new List<string>();
            ScMilOwState s = cs.Community.Mil.Ow;
            Run run;
            runs.TryGetValue(cs.Id, out run);
            if (s.Stage == StageNone) o.Add("Overwatch: no loan" + (s.LastName.Length > 0 ? " (the last soldier: " + s.LastName + ")" : ""));
            else
                o.Add("Overwatch: " + StageNames[s.Stage] + " - " + (s.Name.Length > 0 ? s.Name + ", " : "") + "entity " + s.SoldierId + ", called by "
                      + (s.CallerName.Length > 0 ? s.CallerName : "?") + ", " + s.Charge + " Influence"
                      + (s.Until > 0UL ? ", until " + ClockText(s.Until) : "") + (s.Lost ? ", lost" : "")
                      + (run != null && run.DownSince >= 0f ? ", down " + Mathf.RoundToInt(Time.time - run.DownSince) + " s" : "")
                      + (s.ClockSet == ulong.MaxValue ? " (forced)" : ""));
            List<string> guns = Guns();
            o.Add("Overwatch rifles (" + ScConfig.MilitaryOverwatchGunTag + ", tier " + ScConfig.MilitaryOverwatchGunTier + "+): "
                  + (guns.Count > 0 ? string.Join(", ", guns.ToArray()) : "none - " + (ScConfig.MilitaryOverwatchGun ?? "") + " (the fallback)"));
            // round MIL4a: his rounds now (a loaded body) and whether they are kept up
            World w = ScCommunity.World;
            EntityAlive npc = w != null && s.Stage != StageNone && s.SoldierId >= 0 ? ScNpc.As(ScNpc.Loaded(w, s.SoldierId)) as EntityAlive : null;
            ItemClass gun = npc != null ? ScAmmo.PairGun(npc) : null;
            string mags = gun != null && ScMags.Active ? ScMags.Describe(npc, gun) : "";
            o.Add("Overwatch ammo: " + (gun != null ? "his " + gun.GetItemName() + " has " + ScAmmo.Rounds(npc, gun) + " round(s)" + (mags.Length > 0 ? " (" + mags + ")" : "") + "; " : "")
                  + (ScConfig.MilitaryOverwatchInfiniteAmmo ? "kept up (" + refills + " refill(s), " + refillRounds + " round(s) this session; "
                  + (ScMags.Active ? "Locked and Loaded's magazines, else " : "") + "loose rounds at " + ScConfig.MilitaryOverwatchAmmo + ")" : "what he spawns with (MilitaryOverwatchInfiniteAmmo off)"));
            o.Add("Overwatch counters: " + sent + " called, " + came + " came, " + lost + " lost, " + refunded + " refunded, " + realDeaths + " real death(s), "
                  + headedBack + " sent back early, " + retired + " ended with their community, " + orphans + " stray bodies removed");
            return o;
        }
    }
}

/// <summary>
/// Round MIL4 (the user's decision of 2026-12-20): the talk's "Yes. Head back." - GRANITE's Overwatch soldier heads back early
/// (mil.ow.headback; host or client). The server checks that the sender is his caller.
/// </summary>
public class DialogActionScMilOwHeadBack : BaseDialogAction
{
    public override void PerformAction(EntityPlayer player)
    {
        try
        {
            if (!(player is EntityPlayerLocal)) return;
            EntityAlive npc = SurvivorCommunity.ScFavours.CurrentNpc(player);
            if (npc != null && SurvivorCommunity.ScMilOverwatch.IsSoldierBody(npc))
                SurvivorCommunity.ScActions.Request(SurvivorCommunity.ScMilOverwatch.OpHeadBack, null, npc.entityId);
        }
        catch (Exception e) { SurvivorCommunity.ScLog.Once("act-milow-headback", e); }
    }
}
