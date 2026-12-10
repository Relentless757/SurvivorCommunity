#if SC_V34
using System;
using System.Collections.Generic;
using System.Text;
using NPCSdcsCharacters.Pure;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FA2b (2026-12-02; FACILITIES_PLAN.md section 2c Patients, Medic rounds and Comfort, section 9's patient risks, decisions
    /// 30-32; BOUNDS_POWER_RANGE_RESEARCH.md B2 and B3): patients in the Infirmary's beds, and a medic's rounds. Server only, 1 Hz
    /// from ScTicker in each community's pass, right after the night lease. Nothing here is saved.
    ///
    /// Patients. By day, a sick or injured member at home who is free (no watch, work shift, talk, run, follow, order, fight, defense
    /// or retreat; not down, not reviving anyone, not healing herself nor about to) gets an Infirmary bed in the site (ScInfirmary.SiteBeds): one
    /// patient per bed, the most hurt first (the lowest health, then the injured before the only sick, then the member id); one
    /// clearly more hurt (PreemptMargin) takes the bed of the least hurt. She walks to the floor beside it (ScPatient, 3.78: the
    /// ReviveSC walk at her walking pace) and lies down through ScPatientPose (0-XNPCCore's sleep posture) until she is healed or
    /// cured, is called away (any refusal above, an order, a talk), a fight starts (an awake enemy within FightMeters, a live foe, a
    /// base attack: she gets up at once), her bed goes, or the night comes - at dusk everyone gets up and the night lease (ScSleep)
    /// takes over as for anyone; at dawn, once the lease has let her go, she is a patient again. A walk with no meter gained in
    /// WalkGiveUpSeconds gives up (the sk1 rule: the cell goes on the base's list, ScStuck.RememberSpot) and waits GiveUpRetrySeconds.
    /// A drying-out member is no patient unless she is also sick or injured: Dry out's beds are a count (BedsInSite), not a bed she
    /// lies in, so patients may use every bed.
    ///
    /// Rounds. Every InfirmaryRoundHours (game hours; the first as soon as someone lies down) a free medic at home (the Medicine
    /// specialty, not squeamish, not a patient, above ReviveMedicMinHealth) walks to each lying patient's bedside, nearest first
    /// (ScRounds, 3.776), faces her and plays 0-XNPCCore's bandage motion with its display prop, nothing used up (ScPatientPose.Check).
    /// Treat everyone keeps its bookkeeping exactly as before and then sends a round of its own (OnTreatEveryone): each treated
    /// patient lying down stays in bed until the medic has been to her, and the medic uses an item of her own on her through
    /// 0-XNPCCore's public SdcsMedic.Begin (LowHealth, the cheapest that fits), or a plain check with none (or with less than
    /// TreatMinMissing health missing). With no medic they get up.
    ///
    /// Round FA2b fix (the Fable review): the lying posture's clips set SdcsAnimBusy, which holds every TryHeal, so one who would heal
    /// herself (ScMedic.WouldTreatSelf) does that first; every hold is stamped each pass and lapses StaleSeconds after the tick stops;
    /// a fault in one patient's pass lets her go; a lying patient taken away from her spot gets up; a bed with no floor beside it
    /// waits BedBlockSeconds while the next nearest is tried; a fight near her walk backs off ThreatRetrySeconds, logged once.
    ///
    /// Comfort (decision 32, the mood half): a patient lying in a bed with a clean curtain within CurtainCells blocks feels
    /// InfirmaryCurtainMood better (MoodTerm, ScMorale).
    ///
    /// Multiplayer: the posture is 0-XNPCCore's and reaches every client and a late joiner by itself (ScPatientPose); everything here
    /// is the server's. A load, a quit or a chunk reload leaves nobody lying: the held set is empty after a load, and Sweep zeroes a
    /// member's saved lying cvars with no posture behind them.
    /// </summary>
    public static class ScPatients
    {
        public const float RetrySeconds = 30f, GotUpRetrySeconds = 120f, GiveUpRetrySeconds = 300f, PreemptRetrySeconds = 120f;
        public const float WalkGiveUpSeconds = 30f, LieXZ = 1.0f, LieDy = 1.2f, LieCheckSeconds = 2f, TreatWaitSeconds = 240f;
        public const float FightMeters = 20f, LiveFoeMeters = 30f, PreemptMargin = 0.15f;
        public const int CurtainCells = 2;
        public const float RoundReachXZ = 2.2f, RoundReachDy = 1.5f, CheckSeconds = 5f, RoundMaxSeconds = 300f;
        /// <summary>No free medic for a round that is due: asked again this many world ticks later (10 game minutes).</summary>
        public const ulong NoMedicTicks = 166;
        /// <summary>
        /// Round FA2b fix (the Fable review): the retry after her own heal and after a fight near her walk, the drift that ends a
        /// lie-down, how old a hold's stamp may be (the tick stopped), the curtain's re-check, a floorless bed's pause, and the least
        /// missing health a Treat everyone visit spends an item on.
        /// </summary>
        public const float HealRetrySeconds = 20f, ThreatRetrySeconds = 120f, LyingDriftMeters = 2.5f, StaleSeconds = 5f, CurtainCheckSeconds = 5f, BedBlockSeconds = 120f;
        public const int TreatMinMissing = 5;

        /// <summary>One patient: the bed and the floor beside it, and where she is in it.</summary>
        internal sealed class Patient
        {
            public int Id, Cid, BedType;
            public string Name = "";
            public Vector3i Bed;
            public Vector3 Spot;
            public bool Lying, Curtain, TreatWait, Injured, Sick;
            public float Since, LaidAt, GainAt, Best = float.MaxValue, TreatSince;
            public float Ratio;
            public float Stamp, CurtainAt;                 // round FA2b fix: the last pass that kept her; the curtain's next re-check
            public List<(int x, int z)> Cells;             // round FA2b fix: the bed's cells, for that re-check
            /// <summary>
            /// Round PL1: since when a Voice Control chat pauses her (-1: none; ChatState); the last pass that saw her (a pass
            /// while the game is paused moves her clocks on by the time since: Shift); when her walk's route check (ScRoute.Step)
            /// last had her waiting at a route that stops short (-1: never; her no-gain clock waits meanwhile); and why it gave
            /// her bed's floor up (null: it did not - the next pass lets her go).
            /// </summary>
            public float ChatSince = -1f, PassAt, RouteWaitAt = -1f;
            public string RouteGaveUp;
        }

        /// <summary>One community's round: the medic, the beds still to visit (member ids, nearest first) and the visit now.</summary>
        internal sealed class Round
        {
            public ulong NextAt;
            public int Medic = -1;
            public readonly List<int> Queue = new List<int>();
            public bool Treat, Checking;
            public float StartedAt, VisitGainAt, VisitBest = float.MaxValue, CheckUntil;
            public string LastNoMedic = "";
            public int Done;
            public float Stamp;                            // round FA2b fix: the last pass that saw this round
            /// <summary>Round PL1: since when a Voice Control chat pauses the medic (-1: none; ChatState); the last pass
            /// (Shift).</summary>
            public float ChatSince = -1f, PassAt;
        }

        private static readonly Dictionary<int, Patient> held = new Dictionary<int, Patient>();
        private static readonly Dictionary<int, float> retryAt = new Dictionary<int, float>();
        private static readonly ScHomeState<Round> rounds = new ScHomeState<Round>();
        private static readonly List<EntityAlive> foes = new List<EntityAlive>();
        private static readonly List<Entity> scratch = new List<Entity>();
        private static int laid, released, sweeps, roundsDone, visits;
        private static string lastOff = "";
        // round FA2b fix (the Fable review): every round's medic, kept with rounds (MedicRound copies the rows only for one); the members a
        // fight near their walk let go this cycle (logged once until they lie down); the beds with no free floor beside them, until when
        private static readonly HashSet<int> medics = new HashSet<int>();
        private static readonly HashSet<int> quiet = new HashSet<int>();
        private static readonly Dictionary<Vector3i, float> badBeds = new Dictionary<Vector3i, float>();
        private static readonly HashSet<Vector3i> floorless = new HashSet<Vector3i>();     // the re-check: logged once until a patient gets it again

        /// <summary>
        /// Round FA2b fix: the clock every patient and round time here is kept in. The re-check: Time.unscaledTime, the 1 Hz ticker's
        /// own, so a debug time scale never makes a hold look stale between two passes (the harness sets its own).
        /// </summary>
        internal static Func<float> Clock = () => Time.unscaledTime;

        /// <summary>
        /// Round PL1: the game is paused (GameManager.IsPaused: single player's pause menu). The ticker runs on in unscaled time
        /// while the world stands still, so a pass then only stamps the holds and moves their clocks on (Shift) - before PL1 a
        /// walk's no-gain clock ran out in the pause menu (the user's log: "no meter gained in 30 s" with the game paused for 35
        /// of those seconds). The harness sets its own.
        /// </summary>
        internal static Func<bool> GamePaused = () => GameManager.Instance != null && GameManager.Instance.IsPaused();

        /// <summary>Round PL1: chats that paused a walk, a lying patient or a medic; walks given up for a route that stops short;
        /// passes skipped while the game was paused.</summary>
        private static int chatPauses, routeGiveUps, pausedPasses;
        /// <summary>Round PL1 review: the last pass (Clock; 0: none yet) - a paused pass moves retryAt and badBeds on from
        /// it.</summary>
        private static float lastPassAt;

        public static void Reset()
        {
            held.Clear();
            retryAt.Clear();
            rounds.ForEach((cid, r) =>
            {
                r.NextAt = 0; r.Medic = -1; r.Queue.Clear(); r.Treat = r.Checking = false; r.Done = 0; r.LastNoMedic = ""; r.ChatSince = -1f;
            });
            medics.Clear();
            quiet.Clear();
            badBeds.Clear();
            floorless.Clear();
            laid = released = sweeps = roundsDone = visits = 0;
            chatPauses = routeGiveUps = pausedPasses = 0;
            lastPassAt = 0f;
            lastOff = "";
            ScPatientPose.Reset();
        }

        /// <summary>The body is gone (ScLooks.Forget): her record goes, with no get-up (a body loaded again is swept).</summary>
        public static void Forget(int entityId)
        {
            Patient p;
            bool mood = held.TryGetValue(entityId, out p) && p.Lying && p.Curtain;
            if (p != null) Unhold(p);
            retryAt.Remove(entityId);
            quiet.Remove(entityId);
            foreach (KeyValuePair<int, Round> kv in rounds.Rows())
            {
                Round r = kv.Value;
                r.Queue.Remove(entityId);
                if (r.Medic == entityId) { SetMedic(r, -1); r.Queue.Clear(); r.Checking = false; }
            }
            // round FA2b fix (review nit): her curtain's mood goes with her now, not at the next recompute
            if (mood && ScConfig.InfirmaryCurtainMood > 0 && ScRegistry.Loaded)
            {
                try { using (ScRegistry.Use(p.Cid)) ScMorale.Recompute(); }
                catch (Exception e) { ScLog.Once("patients-forget-mood", e); }
            }
        }

        // ------------------------------------------------------------------ reads (the UAI, ScSleep, ScSocial, ScInvestigate, the ticker) ----

        /// <summary>
        /// She is a patient now: walking to her Infirmary bed or lying in it, and a pass kept her within StaleSeconds (round FA2b fix:
        /// a hold never outlives the tick). A pure read.
        /// </summary>
        public static bool Held(EntityAlive npc) { Patient p; return npc != null && held.TryGetValue(npc.entityId, out p) && LiveHold(p); }

        /// <summary>A patient (walking or lying) or the medic of a round, both live: the watchdog leaves her be (the ticker).</summary>
        public static bool SkipsWatchdog(int entityId) { Patient p; return (held.TryGetValue(entityId, out p) && LiveHold(p)) || MedicRound(entityId) != null; }

        /// <summary>Round FA2b fix (review m3): a pass stamped this hold within StaleSeconds.</summary>
        private static bool LiveHold(Patient p) { return p != null && Clock() - p.Stamp <= StaleSeconds; }

        /// <summary>Round FA2b fix: a pass saw this round within StaleSeconds.</summary>
        private static bool LiveRound(Round r) { return r != null && Clock() - r.Stamp <= StaleSeconds; }

        /// <summary>
        /// ScPatient's walk (UAITaskPatientSC): the floor beside her bed; handsOff while 0-XNPCCore's posture runs on her (round FA2b
        /// fix: its own flag only - a lying record with no posture under it is the ticker's to let go).
        /// </summary>
        public static bool WalkSpot(EntityAlive npc, out Vector3 spot, out bool handsOff)
        {
            spot = Vector3.zero;
            handsOff = false;
            Patient p;
            if (npc == null || !held.TryGetValue(npc.entityId, out p) || !LiveHold(p)) return false;
            spot = p.Spot;
            handsOff = ScPatientPose.Running(npc);
            return true;
        }

        /// <summary>Round PL1: her route check gave her walk up - the task holds her until the next pass lets her go.</summary>
        public static bool RouteGivenUp(EntityAlive npc)
        {
            Patient p;
            return npc != null && held.TryGetValue(npc.entityId, out p) && p.RouteGaveUp != null;
        }

        /// <summary>Round PL1: the point she faces when put on her bed's floor (ScRoute.Step) - the bed's own cell; her spot
        /// without one.</summary>
        public static Vector3 BedPoint(EntityAlive npc)
        {
            Patient p;
            if (npc == null || !held.TryGetValue(npc.entityId, out p)) return npc != null ? npc.position : Vector3.zero;
            return new Vector3(p.Bed.x + 0.5f, p.Bed.y + 0.5f, p.Bed.z + 0.5f);
        }

        /// <summary>
        /// Round PL1, the walk's route check (UAITaskPatientSC, ScRoute.Step): she waits at a route that stops short of her bed's
        /// floor - her no-gain clock waits too (Keep), as a trainee's clocks wait.
        /// </summary>
        public static void RouteWaiting(EntityAlive npc)
        {
            Patient p;
            if (npc != null && held.TryGetValue(npc.entityId, out p)) p.RouteWaitAt = Clock();
        }

        /// <summary>
        /// Round PL1: ScRoute.Step gave her bed's floor up (seen for TrainingPlaceWaitSeconds, or TrainingPlaceUnseen off, or the
        /// spot is no longer hers) - the next pass lets her go (KeepGiveUp: asked again in GiveUpRetrySeconds). why: for the line.
        /// </summary>
        public static void RouteGaveUp(EntityAlive npc, string why)
        {
            Patient p;
            if (npc != null && held.TryGetValue(npc.entityId, out p) && !p.Lying && p.RouteGaveUp == null) p.RouteGaveUp = why ?? "";
        }

        /// <summary>
        /// Round PL1, ScRoute.Step's stand check while she waits to be put on her bed's floor: null - she is still a walking
        /// patient and the floor is free to stand on (ScPatientPose.Standable, the rule her spot was picked by); else why not.
        /// </summary>
        public static string SpotProblem(EntityAlive npc)
        {
            Patient p;
            if (npc == null || !held.TryGetValue(npc.entityId, out p) || !LiveHold(p)) return "no longer a patient";
            if (p.Lying) return "lying down already";
            World w = npc.world;
            if (w == null) return "";
            int x = Mathf.FloorToInt(p.Spot.x), y = Mathf.FloorToInt(p.Spot.y), z = Mathf.FloorToInt(p.Spot.z);
            return ScPatientPose.Standable(w, x, y, z) ? null : "her bed's floor is blocked now";
        }

        /// <summary>A medic on her rounds (ScOnRounds): true while a round has her and a patient left to visit.</summary>
        public static bool OnRounds(EntityAlive npc)
        {
            Round r = npc != null ? MedicRound(npc.entityId) : null;
            return r != null && r.Queue.Count > 0;
        }

        /// <summary>The rounds' walk (UAITaskRoundsSC): the patient she visits now, and where to look.</summary>
        public static bool RoundTarget(EntityAlive npc, out Vector3 at, out Vector3 look)
        {
            at = look = Vector3.zero;
            Round r = npc != null ? MedicRound(npc.entityId) : null;
            if (r == null || r.Queue.Count == 0) return false;
            EntityAlive p = ScCommunity.FindNpc(r.Queue[0]);
            if (p == null) return false;
            at = p.position;
            look = p.position + new Vector3(0f, 0.3f, 0f);
            return true;
        }

        private static Round MedicRound(int entityId)
        {
            if (entityId < 0 || !medics.Contains(entityId)) return null;      // round FA2b fix (review nit): no copy of the rows for anyone else
            foreach (KeyValuePair<int, Round> kv in rounds.Rows()) if (kv.Value.Medic == entityId) return LiveRound(kv.Value) ? kv.Value : null;
            return null;
        }

        /// <summary>Round FA2b fix (review nit): a round's medic, with the medics set kept alongside.</summary>
        private static void SetMedic(Round r, int id)
        {
            if (r.Medic >= 0) medics.Remove(r.Medic);
            r.Medic = id;
            if (id >= 0) medics.Add(id);
        }

        /// <summary>ScMorale.Recompute: InfirmaryCurtainMood while she lies in a bed with a clean curtain beside it, else 0.</summary>
        public static int MoodTerm(Member m)
        {
            Patient p;
            return m != null && ScConfig.InfirmaryCurtainMood > 0 && held.TryGetValue(m.Id, out p) && LiveHold(p) && p.Lying && p.Curtain ? ScConfig.InfirmaryCurtainMood : 0;
        }

        // ------------------------------------------------------------------ the rules (pure) ----

        /// <summary>What the tick knows about one body, for FreeWhy.</summary>
        internal struct Facts
        {
            public bool Member, Resident, Missing, Body, Dead, Remote, Down, Reviving, OnWatch, OnShift, InTalk, Leader, Owner, NotGuard;
            public bool Lease, Voice, VcChat, Window, Healing, Retreat, AtHome, Intruder, Fight, OnRounds;
            /// <summary>Round AS1: in a gym session or a range assignment (ScTraining.Busy).</summary>
            public bool Training;
            /// <summary>Round SA1 fix (review M1): under the safe area order (ScSafeArea.Holds).</summary>
            public bool Safe;
            /// <summary>Round RD2 (the RD1 follow-up): seated in a vehicle (sc drivetest; a run's car) - no bed pulls her off the seat.</summary>
            public bool Seated;
        }

        /// <summary>
        /// Why she may not be a patient (or keep being one) now, null when she may. threat: she gets up at once (a fight, a retreat, an
        /// intruder she answers). retry (round FA2b fix): KeepHeal for her own heal, KeepThreat for a threat, else KeepRetry. Pure.
        /// Round SA1 fix (review M1): the safe area order (SafeWhy) gets her up at once too, before the retreat: 0-XNPCCore runs
        /// SC's retreat (the X5 close-range tick) only while SdcsAnimBusy is under 0.5, and her lying loop holds it, so the order
        /// could never reach her in bed. KeepRetry (RetrySeconds 30), not KeepThreat's 120 s: refused while the order lasts, she
        /// lies down again within 30 s of All clear.
        /// </summary>
        internal static string FreeWhy(Facts f, out bool threat, out int retry)
        {
            threat = false;
            retry = KeepRetry;
            if (!f.Member) return "no longer a member";
            if (!f.Resident || f.Missing) return "not living at home";
            if (!f.Body || f.Dead) return "not in the world";
            if (f.Remote) return "not a local body";
            if (f.Down) return "down";
            if (f.Seated) return "seated in a vehicle (driving)";                 // round RD2
            if (f.Reviving) return "on the way to revive a downed member";
            if (f.OnWatch) return "on watch";
            if (f.OnShift) return f.InTalk ? "in a talk with you" : "on a work shift";
            if (f.Training) return "training";                                     // round AS1
            if (f.Leader) return "following";
            if (f.Owner) return "busy with you (a talk or a work shift)";
            if (f.NotGuard) return "not on the Guard order (an order of yours)";
            if (f.Lease) return "in 0-XNPCCore's night routine (the night lease)";
            if (f.Voice) return "in a talk with you";
            if (f.VcChat) return VcChatWhy;
            if (f.Window) return "her inventory window is open";
            if (f.Safe) { threat = true; return SafeWhy; }                       // round SA1 fix (review M1): KeepRetry
            if (f.Retreat) { threat = true; retry = KeepThreat; return "sheltering or kiting hurt"; }
            if (!f.AtHome) return "not at home";
            if (f.Intruder) { threat = true; retry = KeepThreat; return "answering an intruder"; }
            if (f.Fight) { threat = true; retry = KeepThreat; return "a fight"; }
            // the re-check (review m1): after the threats, so one hurt in a fight gets up at once for the fight, not slowly for her heal
            if (f.Healing) { retry = KeepHeal; return "healing herself"; }
            if (f.OnRounds) return "on her rounds";
            return null;
        }

        /// <summary>Why nobody lies in this community's beds now (null: they may). Pure.</summary>
        internal static string OffWhy(bool on, bool posture, bool home, int level, bool day, bool attack, out bool threat)
        {
            threat = false;
            if (!on) return "InfirmaryPatients is off";
            if (!posture) return "no posture (0-XNPCCore's sleep posture is missing)";
            if (!home) return "no home";
            if (level < 1) return "no working Infirmary";
            if (attack) { threat = true; return "a base attack"; }
            if (!day) return "night (the night lease has her)";
            return null;
        }

        /// <summary>The release kinds Keep answers with: how long before she is asked again.</summary>
        internal const int KeepRetry = 0, KeepGotUp = 1, KeepGiveUp = 2, KeepGone = 3, KeepHeal = 4, KeepThreat = 5;

        /// <summary>
        /// Why a patient stops now (null: she stays). free: FreeWhy's answer (freeThreat and freeRetry its threat and retry); needsCare:
        /// still sick or injured; bedThere: the same bed block still stands at her bed; running: 0-XNPCCore's posture runs on her;
        /// drift (round FA2b fix): lying, how far she is from her spot. retry: KeepRetry and the others above. Pure.
        /// </summary>
        internal static string KeepWhy(string free, bool freeThreat, int freeRetry, bool needsCare, bool treatWait, bool treatTimedOut, bool bedThere, bool lying,
                                       bool running, float drift, float sinceLaid, float sinceGain, out int retry, out bool threat)
        {
            retry = KeepRetry;
            threat = false;
            if (free != null) { threat = freeThreat; retry = freeRetry; return free; }
            if (!bedThere) { threat = true; return "her bed is gone"; }
            if (lying && drift > LyingDriftMeters) { threat = true; return "taken away from her bed (carried, pushed or teleported)"; }
            if (treatWait && treatTimedOut) return "the medic did not come";
            if (!needsCare && !treatWait) return "well again";
            if (lying)
            {
                if (!running && sinceLaid >= LieCheckSeconds) { retry = KeepGotUp; return "got up (a talk, a wake or an order)"; }
                return null;
            }
            if (sinceGain > WalkGiveUpSeconds) { retry = KeepGiveUp; return "could not get to her bed (no meter gained in " + (int)WalkGiveUpSeconds + " s)"; }
            return null;
        }

        /// <summary>The seconds before one let go is asked again.</summary>
        internal static float RetryFor(int kind)
        {
            return kind == KeepGotUp ? GotUpRetrySeconds : kind == KeepGiveUp ? GiveUpRetrySeconds : kind == KeepGone ? PreemptRetrySeconds
                 : kind == KeepHeal ? HealRetrySeconds : kind == KeepThreat ? ThreatRetrySeconds : RetrySeconds;
        }

        /// <summary>Round SA1 fix (review M1): FreeWhy's answer under the safe area order.</summary>
        internal const string SafeWhy = "under the safe area order";

        /// <summary>FreeWhy's answer for a Voice Control chat (round PL1: only a new walk is refused for it, and a chat over
        /// ChatPauseMaxSeconds).</summary>
        internal const string VcChatWhy = "chatting with you through Voice Control";

        /// <summary>
        /// Round PL1: a Voice Control chat pauses a held body (a walking or lying patient, a medic on her rounds) - Voice Control
        /// stops her and turns her to you, and she goes on after - instead of letting her go. Longer than this, she is let go as
        /// before PL1 (a dialog or a window left open on her).
        /// </summary>
        public const float ChatPauseMaxSeconds = 300f;

        /// <summary>Round PL1: ChatState's answers - no chat; chatting (she pauses); the chat ended this pass; chatting longer
        /// than ChatPauseMaxSeconds (she is let go).</summary>
        internal const int ChatOff = 0, ChatPaused = 1, ChatOver = 2, ChatTooLong = 3;

        /// <summary>
        /// Round PL1: one pass of a held body's chat. chatting: Voice Control chats with her now; since: when this chat began (-1:
        /// none); next: the value to keep (-1 once it is over). Pure.
        /// </summary>
        internal static int ChatState(bool chatting, float since, float now, out float next)
        {
            if (!chatting)
            {
                next = -1f;
                return since >= 0f ? ChatOver : ChatOff;
            }
            next = since >= 0f ? since : now;
            return now - next > ChatPauseMaxSeconds ? ChatTooLong : ChatPaused;
        }

        /// <summary>
        /// Round PL1: her no-gain clock waits this pass (GainAt = now, her best distance from where she stands): a chat pauses
        /// her, it ended this pass, or her route check had her waiting within StaleSeconds. Pure.
        /// </summary>
        internal static bool GainWaits(int chat, float routeWaitAt, float now)
        {
            return chat == ChatPaused || chat == ChatOver || (routeWaitAt >= 0f && now - routeWaitAt <= StaleSeconds);
        }

        /// <summary>
        /// Round PL1: a pass while the game is paused - every clock of hers moves on by dt (the time since her last pass), so the
        /// pause counts for nothing: the no-gain clock, the lie check, Treat everyone's wait, a chat's start, a route wait. Pure.
        /// </summary>
        internal static void Shift(Patient p, float dt)
        {
            if (p == null || dt <= 0f) return;
            p.GainAt += dt;
            p.LaidAt += dt;
            p.TreatSince += dt;
            if (p.ChatSince >= 0f) p.ChatSince += dt;
            if (p.RouteWaitAt >= 0f) p.RouteWaitAt += dt;
        }

        /// <summary>Round PL1: the same for a round - its length, the visit's no-gain clock, the check's end, a chat's start.
        /// Pure.</summary>
        internal static void ShiftRound(Round r, float dt)
        {
            if (r == null || dt <= 0f) return;
            r.StartedAt += dt;
            r.VisitGainAt += dt;
            r.CheckUntil += dt;
            if (r.ChatSince >= 0f) r.ChatSince += dt;
        }

        /// <summary>The order beds are given in: the lowest health first, then the injured before the only sick, then the member id. Pure.</summary>
        internal static int Compare(float ratioA, bool injuredA, int idA, float ratioB, bool injuredB, int idB)
        {
            int c = ratioA.CompareTo(ratioB);
            if (c != 0) return c;
            if (injuredA != injuredB) return injuredA ? -1 : 1;
            return idA.CompareTo(idB);
        }

        /// <summary>One who may lie down: her id, health share, why (null: free) and where she stands.</summary>
        internal sealed class Cand
        {
            public int Id;
            public float Ratio;
            public bool Injured, Sick;
            public string Why;
            public Vector3 Pos;
        }

        /// <summary>
        /// The beds given this pass: each free candidate who needs care, in Compare's order, gets the nearest bed nobody has, as
        /// (candidate id, bed index). taken: the beds already held. Pure.
        /// </summary>
        internal static List<KeyValuePair<int, int>> PlanBeds(List<Cand> cands, List<Vector3i> beds, HashSet<int> taken)
        {
            var plan = new List<KeyValuePair<int, int>>();
            var list = new List<Cand>();
            foreach (Cand c in cands) if (c != null && c.Why == null && (c.Injured || c.Sick)) list.Add(c);
            list.Sort((a, b) => Compare(a.Ratio, a.Injured, a.Id, b.Ratio, b.Injured, b.Id));
            var used = new HashSet<int>(taken ?? new HashSet<int>());
            foreach (Cand c in list)
            {
                int best = -1;
                float bestD = float.MaxValue;
                for (int i = 0; i < beds.Count; i++)
                {
                    if (used.Contains(i)) continue;
                    float d = (new Vector3(beds[i].x + 0.5f, beds[i].y, beds[i].z + 0.5f) - c.Pos).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = i; }
                }
                if (best < 0) break;
                used.Add(best);
                plan.Add(new KeyValuePair<int, int>(c.Id, best));
            }
            return plan;
        }

        /// <summary>
        /// Round FA2b fix (review m5): PlanBeds, with spotOk(candidate id, bed index) asked of each placement in order: a bed it refuses
        /// (no free floor beside it) goes on blocked and out of this pass, and the rest are planned again - the most hurt gets the next
        /// nearest bed in the same pass. Pure (spotOk aside).
        /// </summary>
        internal static List<KeyValuePair<int, int>> PlaceBeds(List<Cand> cands, List<Vector3i> beds, HashSet<int> taken, Func<int, int, bool> spotOk, List<int> blocked)
        {
            var done = new List<KeyValuePair<int, int>>();
            var used = new HashSet<int>(taken ?? new HashSet<int>());
            var left = new List<Cand>(cands);
            for (int pass = 0; pass <= beds.Count; pass++)
            {
                bool again = false;
                foreach (KeyValuePair<int, int> kv in PlanBeds(left, beds, used))
                {
                    used.Add(kv.Value);
                    if (spotOk == null || spotOk(kv.Key, kv.Value))
                    {
                        done.Add(kv);
                        int id = kv.Key;
                        left.RemoveAll(c => c != null && c.Id == id);
                        continue;
                    }
                    if (blocked != null) blocked.Add(kv.Value);
                    again = true;
                    break;
                }
                if (!again) break;
            }
            return done;
        }

        /// <summary>A clean curtain (one of CurtainKind's pieces) within CurtainCells blocks sideways and up or down of a bed cell. Pure.</summary>
        internal static bool CurtainNear(List<(int x, int z)> cells, int bedY, List<FacPiece> pieces, byte curtainKind)
        {
            if (cells == null || pieces == null || curtainKind == 0) return false;
            foreach (FacPiece f in pieces)
            {
                if (f.Kind != curtainKind || Math.Abs(f.Y - bedY) > CurtainCells) continue;
                foreach ((int x, int z) c in cells)
                    if (Math.Abs(f.X - c.x) <= CurtainCells && Math.Abs(f.Z - c.z) <= CurtainCells) return true;
            }
            return false;
        }

        /// <summary>A round is due: rounds on, none running, someone lying and its time come (the first at once). Pure.</summary>
        internal static bool RoundDue(int hours, ulong now, ulong nextAt, int lying, bool active)
        {
            return hours > 0 && !active && lying > 0 && now >= nextAt;
        }

        /// <summary>When the next round is due after one ends at now (InfirmaryRoundHours game hours, 1000 world ticks each). Pure.</summary>
        internal static ulong NextRoundAt(ulong now, int hours)
        {
            return hours > 0 ? now + (ulong)hours * 1000UL : ulong.MaxValue;
        }

        /// <summary>Round FA2b fix (review m2): Treat everyone's visit spends an item only with TreatMinMissing health or more missing. Pure.</summary>
        internal static bool VisitUsesItem(int missing) { return missing >= TreatMinMissing; }

        // ------------------------------------------------------------------ the tick ----

        /// <summary>1 Hz from ScTicker, each community's pass (its own members, its own Infirmary).</summary>
        public static void Tick(World w, EntityPlayer player)
        {
            if (w == null || !ScCommunity.IsHost || !ScRegistry.Loaded) return;
            try
            {
                int cid = ScRegistry.CurrentId;
                float now = Clock();
                float sinceLast = lastPassAt > 0f ? now - lastPassAt : 0f;
                lastPassAt = now;
                // round PL1: the world stands still in the pause menu - the holds are only stamped and their clocks moved on
                if (GamePaused())
                {
                    PausedPass(cid, now, sinceLast);
                    return;
                }
                bool offThreat;
                string off = OffWhy(ScConfig.InfirmaryPatients, ScPatientPose.Available, ScRegistry.Community.HasHome, ScInfirmary.Level(), w.IsDaytime(),
                                    ScBaseAttack.Open, out offThreat);
                if (off != null && off != lastOff) ScLog.Verbose("patients: nobody lies in the Infirmary's beds now - " + off);
                lastOff = off ?? "";
                if (off != null && quiet.Count > 0) quiet.RemoveWhere(id => ScRegistry.GetMember(id) != null);     // round FA2b fix: a new cycle
                ScanFoes(w);
                foreach (Patient p in new List<Patient>(held.Values))
                {
                    if (p.Cid != cid) continue;
                    // round FA2b fix (review m3): one patient's fault lets her go and never ends the others' pass; each kept one is stamped
                    try
                    {
                        p.PassAt = now;
                        if (off != null) Release(p, off, offThreat, RetrySeconds, now);
                        else Keep(w, p, now);
                        p.Stamp = now;
                    }
                    catch (Exception e) { Fault(p, e, now); }
                }
                Sweep(cid);
                Rounds(w, cid, now, off != null);
                if (off == null) Assign(w, cid, now);
            }
            catch (Exception e) { ScLog.Once("patients-tick", e); }
        }

        /// <summary>
        /// Round PL1: a pass while the game is paused - this community's holds and its round are stamped (so they stay live) and
        /// their clocks moved on by the time since their last pass (Shift); nobody is kept, let go, given a bed or visited.
        /// Round PL1 review: the members' next asks (retryAt) and the blocked beds (badBeds) move on by sinceLast too.
        /// </summary>
        private static void PausedPass(int cid, float now, float sinceLast)
        {
            pausedPasses++;
            ShiftUntil(retryAt, sinceLast);
            ShiftUntil(badBeds, sinceLast);
            foreach (Patient p in held.Values)
            {
                if (p.Cid != cid) continue;
                if (p.PassAt > 0f) Shift(p, now - p.PassAt);
                p.PassAt = now;
                p.Stamp = now;
            }
            Round r = rounds.Current;
            if (r.Medic >= 0 && r.PassAt > 0f) ShiftRound(r, now - r.PassAt);
            r.PassAt = now;
            r.Stamp = now;
        }

        /// <summary>Round PL1 review, pure: every "until" time in d moves on by dt (none for dt 0 or below).</summary>
        internal static void ShiftUntil<K>(Dictionary<K, float> d, float dt)
        {
            if (dt <= 0f || d == null || d.Count == 0) return;
            foreach (K k in new List<K>(d.Keys)) d[k] += dt;
        }

        /// <summary>
        /// The awake enemies around the Infirmary's site this pass (FightMeters from a body is a fight). Round BX1: an area set by
        /// hand is searched as its own cells plus twice FightMeters sideways and FightMeters up or down; the default square as before.
        /// </summary>
        private static void ScanFoes(World w)
        {
            foes.Clear();
            FacState s = ScFacilityKinds.State(ScInfirmary.Id);
            if (s == null || !s.Anchored) return;          // round BX1 (review fix 1): as SiteBeds
            FacDef d = ScFacilityKinds.Def(ScInfirmary.Id);
            Bounds around;
            if (s.Custom)
            {
                around = new Bounds();
                around.SetMinMax(new Vector3(s.Box.X1 - FightMeters * 2f, s.Box.Y1 - FightMeters, s.Box.Z1 - FightMeters * 2f),
                                 new Vector3(s.Box.X2 + 1f + FightMeters * 2f, s.Box.Y2 + 1f + FightMeters, s.Box.Z2 + 1f + FightMeters * 2f));
            }
            else
            {
                float half = (d != null ? d.Radius() : ScConfig.InfirmaryRadius) + FightMeters * 2f;
                float span = (d != null ? d.Span() : 4) + FightMeters;
                Vector3 c = new Vector3(s.Anchor.x + 0.5f, s.Anchor.y, s.Anchor.z + 0.5f);
                around = new Bounds(c, new Vector3(half * 2f, span * 2f, half * 2f));
            }
            scratch.Clear();
            w.GetEntitiesInBounds(typeof(EntityAlive), around, scratch);
            foreach (Entity e in scratch)
            {
                EntityAlive a = e as EntityAlive;
                if (a != null && !a.IsDead() && !a.IsSleeping && !(a is EntityPlayer)) foes.Add(a);
            }
            scratch.Clear();
        }

        private static bool Fight(EntityAlive npc)
        {
            float r2 = FightMeters * FightMeters;
            foreach (EntityAlive a in foes)
                if (a != npc && a != null && !a.IsDead() && (a.position - npc.position).sqrMagnitude <= r2 && EntityTargetingUtilities.IsEnemy(npc, a)) return true;
            if (ScCommunity.LiveFoe(npc, LiveFoeMeters) != null) return true;
            try { return UAI.SCoreUtils.IsEnemyNearby(npc, 15f); }
            catch (Exception e) { ScLog.Once("patients-enemy-near", e); return false; }
        }

        /// <summary>The facts about one member's body for FreeWhy (npc may be null).</summary>
        private static Facts FactsOf(Member m, EntityAlive npc, bool roundsCheck)
        {
            var f = new Facts { Member = m != null && ScRegistry.GetMember(m.Id) != null };
            if (m == null) return f;
            f.Resident = m.Status == MemberStatus.Resident;
            f.Missing = ScMissing.IsMissing(m);
            f.Body = npc != null;
            if (npc == null) return f;
            f.Dead = npc.IsDead();
            f.Remote = npc.isEntityRemote;
            if (f.Dead || f.Remote || npc.Buffs == null) { f.Body = npc.Buffs != null; return f; }
            f.Down = ScDowned.IsDown(npc);
            f.Seated = npc.AttachedToEntity != null || ScResidentDrive.Holds(npc.entityId);   // round RD2
            f.Reviving = ScDowned.IsReviving(npc.entityId);
            f.OnWatch = ScWatch.OnWatch(m);
            f.OnShift = ScWork.OnShift(m.Id);
            f.InTalk = ScWork.InTalk(m.Id);
            f.Training = ScTraining.Busy(m);
            f.Leader = npc.Buffs.GetCustomVar("Leader") > 0f;
            f.Owner = npc.Buffs.GetCustomVar("Owner") > 0f;
            f.NotGuard = !npc.Buffs.HasCustomVar("CurrentOrder") || Mathf.RoundToInt(npc.Buffs.GetCustomVar("CurrentOrder")) != (int)EntityUtilities.Orders.Guard;
            f.Lease = npc.Buffs.GetCustomVar("SdcsResident") >= 0.5f;
            f.Voice = ScVoice.Holds(npc);
            f.VcChat = ScSocial.VcChatting(npc);
            f.Window = ScAmmo.IsWindowOpen(npc.entityId);
            // round FA2b fix (review M1): or about to - an SC use running, or low (or bleeding) with what TryHeal would use. 0-XNPCCore's
            // lying posture sets SdcsAnimBusy, which holds every TryHeal, so she heals first and lies down after
            f.Healing = npc.Buffs.HasBuff("SdcsIsHealing") || npc.GetCVar("SdcsHealSeq") >= 0.5f || ScMedic.IsUsing(npc.entityId) || ScMedic.WouldTreatSelf(npc);
            f.Retreat = ScRetreat.Owns(npc);
            f.Safe = ScSafeArea.Holds(m);                                         // round SA1 fix (review M1)
            f.AtHome = UAI.UAIConsiderationScNotHomeMember.AtHome(npc.position);
            f.Intruder = ScInvestigate.IntruderOf(npc) != null;
            f.Fight = Fight(npc);
            f.OnRounds = roundsCheck && MedicRound(npc.entityId) != null;
            return f;
        }

        /// <summary>Why this member may not be a patient now (null: she may); threat: she gets up at once.</summary>
        private static string Free(Member m, EntityAlive npc, out bool threat, out int retry)
        {
            return FreeWhy(FactsOf(m, npc, true), out threat, out retry);
        }

        private static void Keep(World w, Patient p, float now)
        {
            Member m = ScRegistry.GetMember(p.Id);
            EntityAlive npc = ScCommunity.FindNpc(p.Id);
            if (npc == null) { Drop(p, "her body is not loaded", now); return; }
            // round PL1: a Voice Control chat pauses her - Voice Control stops her and turns her to you (its own hold;
            // NoActiveChat scores ScPatient 0 meanwhile) - and she goes on to her bed at once after it: no longer a let-go (which
            // handed her to the roam for RetrySeconds), not a failed try (her no-gain clock waits), and no lying down mid-chat.
            // Every other refusal still lets her go; a chat over ChatPauseMaxSeconds too, as before
            Facts facts = FactsOf(m, npc, true);
            float chatWas = p.ChatSince;
            int chat = ChatState(facts.VcChat, p.ChatSince, now, out p.ChatSince);
            bool chatting = chat == ChatPaused;
            if (chatting) facts.VcChat = false;
            bool freeThreat;
            int freeRetry;
            string free = FreeWhy(facts, out freeThreat, out freeRetry);
            if (chat == ChatTooLong && free == VcChatWhy) free += " for over " + (int)ChatPauseMaxSeconds + " s";
            if (chatting && chatWas < 0f)
            {
                chatPauses++;
                string line = "patients: " + p.Name + " stops " + (p.Lying ? "in her Infirmary bed" : "on her way to her Infirmary bed")
                              + " to chat with you (Voice Control) - she goes on after it";
                if (p.Lying) ScLog.Verbose(line);
                else ScLog.Out(line);
            }
            bool needs = m != null && (m.Injured || ScSickness.IsSick(m));
            // round FA2b fix (review m6): her health share, injury and sickness now - Preempt and the logs read them
            if (m != null) { p.Injured = m.Injured; p.Sick = ScSickness.IsSick(m); }
            int max = npc.GetMaxHealth();
            if (max > 0) p.Ratio = (float)npc.Health / max;
            if (now >= p.CurtainAt) ResampleCurtain(p, now);
            BlockValue bv = w.GetBlock(p.Bed);
            bool bedThere = !bv.isair && bv.type == p.BedType;
            float d = ScRunners.XZ(npc.position, p.Spot);
            // round PL1: a chat that ended 0-XNPCCore's lying posture on her stood her up for the chat - no "got up": she walks
            // back and lies down again after it. Round PL1 review: on the pass the chat ends too (its last second may be the one
            // that stood her up)
            if ((chatting || chat == ChatOver) && p.Lying && !ScPatientPose.Running(npc) && now - p.LaidAt >= LieCheckSeconds)
            {
                p.Lying = false;
                ScLog.Out("patients: " + p.Name + " stood up from her Infirmary bed to chat with you - she lies down again "
                          + (chatting ? "after it" : "now"));
                if (p.Curtain && ScConfig.InfirmaryCurtainMood > 0) ScMorale.Recompute();
            }
            if (chat == ChatOver)
            {
                // round PL1 review: waiting for Treat everyone's medic (her round keeps her place), the wait starts again
                if (p.TreatWait) p.TreatSince = now;
                string line = "patients: " + p.Name + "'s chat with you is over after " + (int)(now - chatWas) + " s - she "
                              + (p.Lying ? "lies on in her Infirmary bed" : "goes on to her Infirmary bed at " + p.Bed);
                if (p.Lying) ScLog.Verbose(line);
                else ScLog.Out(line);
            }
            if (!p.Lying && GainWaits(chat, p.RouteWaitAt, now)) { p.Best = d; p.GainAt = now; }   // round PL1: no failed try
            else if (!p.Lying && d < p.Best - 1f) { p.Best = d; p.GainAt = now; }
            // round FA2b fix (review m4): lying, her body stays on her spot (0-XNPCCore moves only the hips onto the bed), so a carry, a
            // push or a teleport shows as distance from it
            float drift = p.Lying ? Vector3.Distance(npc.position, p.Spot) : 0f;
            int retry;
            bool threat;
            // round PL1 review: no "the medic did not come" mid-chat (the wait starts again after it)
            string why = KeepWhy(free, freeThreat, freeRetry, needs, p.TreatWait, p.TreatWait && !chatting && now - p.TreatSince > TreatWaitSeconds, bedThere, p.Lying,
                                 ScPatientPose.Running(npc), drift, now - p.LaidAt, now - p.GainAt, out retry, out threat);
            // round PL1: her route check gave her bed's floor up (a route that stops short, seen too long) - a give-up as the
            // no-gain one
            if (why == null && !p.Lying && p.RouteGaveUp != null)
            {
                routeGiveUps++;
                why = "could not get to her bed (her route stops short of it" + (p.RouteGaveUp.Length > 0 ? ": " + p.RouteGaveUp : "") + ")";
                retry = KeepGiveUp;
                threat = false;
            }
            if (why != null)
            {
                // round PL1: where the walk ended, for the stairs (the cell ahead she pushed at, her path), and a "route:" line -
                // her way back from her bed's floor with the first step over the climb limit and the first link she may not use
                if (retry == KeepGiveUp && !p.Lying) WalkEndLine(p, npc, d);
                if (retry == KeepGiveUp) ScStuck.RememberSpot(npc, "patient walk");
                Release(p, why, threat, RetryFor(retry), now, retry == KeepThreat && !p.Lying);
                return;
            }
            if (p.Lying) return;
            if (chatting) return;          // round PL1: no lying down mid-chat - after it
            if (d > LieXZ || Mathf.Abs(npc.position.y - p.Spot.y) > LieDy) return;
            string refused = ScPatientPose.Lie(npc, p.Bed, p.Spot);
            if (refused != null)
            {
                Release(p, "0-XNPCCore did not lay her down (" + refused + ")", false, RetrySeconds, now);
                return;
            }
            p.Lying = true;
            p.LaidAt = now;
            laid++;
            quiet.Remove(p.Id);         // round FA2b fix: she got there - a fight that breaks a later walk off is news again
            ScLog.Out("patients: " + p.Name + " lies down in the Infirmary bed at " + p.Bed + (p.Curtain ? " (a clean curtain beside it)" : "")
                      + " - " + (p.Injured && p.Sick ? "injured and sick" : p.Injured ? "injured" : "sick"));
            if (p.Curtain && ScConfig.InfirmaryCurtainMood > 0) ScMorale.Recompute();
        }

        private static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;

        /// <summary>
        /// Round PL1: a walk given up, for the log - where she stands and on what, her bed's floor (how far, how much up or down),
        /// her move and path (ScCommunity.NavLine), the cell ahead of her on that path she pushed at (ScStuck.AheadText); then
        /// ScRoute's diagnosis of her way back from that floor (a "route:" line once both of its answers are in: the first step
        /// over the climb limit, and walked her way the first step she has no link for - the stairs' first bad step).
        /// </summary>
        private static void WalkEndLine(Patient p, EntityAlive npc, float d)
        {
            try
            {
                float dy = p.Spot.y - npc.position.y;
                ScLog.Out("patients: " + p.Name + "'s walk ends at " + ScStuck.WhereText(npc) + ", " + d.ToString("0.0", Inv)
                          + " m from her bed's floor at " + ScRoute.CellText(ScRoute.Cell(p.Spot)) + " (" + (dy >= 0f ? "up " : "down ")
                          + Mathf.Abs(dy).ToString("0.0", Inv) + " m); " + ScCommunity.NavLine(npc) + "; the cell ahead of her: "
                          + ScStuck.AheadText(npc));
                ScRoute.DiagnoseFor(npc, p.Spot, "her Infirmary bed's floor");
            }
            catch (Exception e) { ScLog.Once("patients-walk-end", e); }
        }

        /// <summary>Round FA2b fix (review nit): the curtain sampled again (one put up or taken down while she lies), the mood with it.</summary>
        private static void ResampleCurtain(Patient p, float now)
        {
            p.CurtainAt = now + CurtainCheckSeconds;
            bool c = p.Cells != null && CurtainNear(p.Cells, p.Bed.y, ScFacilityKinds.AllPieces(ScRegistry.Community), ScInfirmary.CurtainKind);
            if (c == p.Curtain) return;
            p.Curtain = c;
            if (p.Lying && ScConfig.InfirmaryCurtainMood > 0) ScMorale.Recompute();
        }

        /// <summary>Round FA2b fix (review m3): a fault in her pass (logged once) lets her go, so a hold never outlives a broken pass.</summary>
        private static void Fault(Patient p, Exception e, float now)
        {
            ScLog.Once("patients-keep", e);
            try { Release(p, "a fault in her pass (" + e.GetType().Name + ")", false, GiveUpRetrySeconds, now); }
            catch (Exception e2)
            {
                ScLog.Once("patients-fault", e2);
                Unhold(p);
                retryAt[p.Id] = now + GiveUpRetrySeconds;
            }
        }

        /// <summary>
        /// Her record goes, and her bed's pause with it (the re-check, review nit 3): a bed is paused while held only by Preempt, and
        /// a free bed is asked about again at the next pass.
        /// </summary>
        private static void Unhold(Patient p)
        {
            held.Remove(p.Id);
            badBeds.Remove(p.Bed);
        }

        /// <summary>
        /// Lets her go: up (at once for a threat), the walk's counts back to zero, asked again after retry seconds. loop (round FA2b
        /// fix): a fight near her walk, logged once until she next lies down (it can come back every ThreatRetrySeconds).
        /// </summary>
        private static void Release(Patient p, string why, bool threat, float retry, float now, bool loop = false)
        {
            Unhold(p);
            retryAt[p.Id] = now + retry;
            released++;
            EntityAlive npc = ScCommunity.FindNpc(p.Id);
            if (npc != null && !npc.IsDead() && (p.Lying || ScPatientPose.Running(npc))) ScPatientPose.Rise(npc, threat);
            Member m = ScRegistry.GetMember(p.Id);
            if (m != null)
            {
                ScCommunity.ResetStill(m);
                ScStuck.ResetGain(m);
                m.AwaySeconds = 0;
            }
            string line = "patients: " + p.Name + (p.Lying ? " gets up" : " stops walking to her Infirmary bed") + " - " + why
                          + (retry > RetrySeconds ? " (asked again in " + (int)retry + " s)" : "");
            if (!loop || quiet.Add(p.Id)) ScLog.Out(line);
            else ScLog.Verbose(line);
            if (p.Lying && p.Curtain && ScConfig.InfirmaryCurtainMood > 0) ScMorale.Recompute();
        }

        /// <summary>Her body went (unloaded): the record goes; a body loaded again lying is swept.</summary>
        private static void Drop(Patient p, string why, float now)
        {
            Unhold(p);
            retryAt[p.Id] = now + RetrySeconds;
            ScLog.Verbose("patients: " + p.Name + " is no longer held - " + why);
            if (p.Lying && p.Curtain && ScConfig.InfirmaryCurtainMood > 0) ScMorale.Recompute();
        }

        /// <summary>
        /// A member lying with nothing behind it - the saved SdcsSleepBed / SdcsSleepLoop of a body loaded again after a load, a quit or a
        /// chunk reload, with no posture running and no night lease (0-XNPCCore's own) - is stood up (ScPatientPose.Clear).
        /// </summary>
        private static void Sweep(int cid)
        {
            foreach (Member m in ScRegistry.Members.Values)
            {
                if (held.ContainsKey(m.Id)) continue;
                EntityAlive npc = ScCommunity.FindNpc(m.Id);
                if (npc == null || npc.isEntityRemote || npc.IsDead() || npc.Buffs == null || !ScSleep.IsAsleep(npc)) continue;
                if (npc.Buffs.GetCustomVar("SdcsResident") >= 0.5f || ScPatientPose.Running(npc)) continue;
                if (!ScPatientPose.Clear(npc)) continue;
                sweeps++;
                ScLog.Out("patients: " + m.Name + " was shown lying with no posture behind it (a load or a reload) - she stands");
            }
        }

        /// <summary>Gives the free beds to the free members who need care, the most hurt first; one clearly more hurt takes the least hurt's bed.</summary>
        private static void Assign(World w, int cid, float now)
        {
            List<FacPiece> pieces = ScInfirmary.SiteBeds();
            if (pieces.Count == 0) return;
            var beds = new List<Vector3i>();
            foreach (FacPiece f in pieces) beds.Add(f.Pos);
            var taken = new HashSet<int>();
            foreach (Patient p in held.Values)
            {
                int i = beds.IndexOf(p.Bed);
                if (i >= 0) taken.Add(i);
            }
            // round FA2b fix (review m5): a bed with no free floor beside it is left out until its pause ends
            for (int i = 0; i < beds.Count; i++)
            {
                float until;
                if (!badBeds.TryGetValue(beds[i], out until)) continue;
                if (now < until) taken.Add(i);
                else badBeds.Remove(beds[i]);
            }
            var cands = new List<Cand>();
            var bodies = new Dictionary<int, EntityAlive>();
            foreach (Member m in ScRegistry.Members.Values)
            {
                if (held.ContainsKey(m.Id)) continue;
                bool injured = m.Injured, sick = ScSickness.IsSick(m);
                if (!injured && !sick) continue;
                float at;
                if (retryAt.TryGetValue(m.Id, out at) && now < at) continue;
                EntityAlive npc = ScCommunity.FindNpc(m.Id);
                if (npc == null) continue;
                bool threat;
                int kind;
                string why = Free(m, npc, out threat, out kind);
                if (why == null && (ScSleep.IsAsleep(npc) || ScPatientPose.Running(npc))) why = "already shown lying";
                int max = npc.GetMaxHealth();
                cands.Add(new Cand { Id = m.Id, Ratio = max > 0 ? (float)npc.Health / max : 1f, Injured = injured, Sick = sick, Why = why, Pos = npc.position });
                bodies[m.Id] = npc;
            }
            if (cands.Count == 0) return;
            if (taken.Count >= beds.Count) { Preempt(w, cands, now); return; }
            List<FacPiece> all = ScFacilityKinds.AllPieces(ScRegistry.Community);
            // round FA2b fix (review m5): the floor beside each planned bed is found as the plan goes; a bed with none is paused and the
            // rest planned again in this pass (PlaceBeds), so the most hurt is not left waiting on it
            var spots = new Dictionary<int, KeyValuePair<Vector3, List<(int x, int z)>>>();
            var blocked = new List<int>();
            Func<int, int, bool> spotOk = (id, bi) =>
            {
                EntityAlive body;
                if (!bodies.TryGetValue(id, out body)) return true;
                var cells = new List<(int x, int z)>();
                Vector3 spot;
                if (!ScPatientPose.Spot(w, beds[bi], body.position, cells, out spot)) return false;
                spots[id] = new KeyValuePair<Vector3, List<(int x, int z)>>(spot, cells);
                return true;
            };
            List<KeyValuePair<int, int>> placed = PlaceBeds(cands, beds, taken, spotOk, blocked);
            foreach (int bi in blocked) Block(beds[bi], now);
            foreach (KeyValuePair<int, int> kv in placed)
            {
                Member m = ScRegistry.GetMember(kv.Key);
                EntityAlive npc;
                KeyValuePair<Vector3, List<(int x, int z)>> found;
                if (m == null || !bodies.TryGetValue(kv.Key, out npc) || !spots.TryGetValue(kv.Key, out found)) continue;
                Vector3i bed = beds[kv.Value];
                Vector3 spot = found.Key;
                List<(int x, int z)> cells = found.Value;
                Cand c = cands.Find(x => x.Id == m.Id);
                var p = new Patient
                {
                    Id = m.Id, Cid = cid, Name = m.Name, Bed = bed, BedType = w.GetBlock(bed).type, Spot = spot, Since = now, GainAt = now,
                    Injured = c != null && c.Injured, Sick = c != null && c.Sick, Ratio = c != null ? c.Ratio : 1f,
                    Curtain = CurtainNear(cells, bed.y, all, ScInfirmary.CurtainKind), Cells = cells, CurtainAt = now + CurtainCheckSeconds, Stamp = now,
                    PassAt = now,
                };
                p.Best = ScRunners.XZ(npc.position, spot);
                held[m.Id] = p;
                floorless.Remove(bed);          // the re-check: it has floor again - a later loss of it is news
                ScCommunity.ResetStill(m);
                ScStuck.ResetGain(m);
                string line = "patients: " + m.Name + " (" + (p.Injured && p.Sick ? "injured and sick" : p.Injured ? "injured" : "sick") + ", health "
                              + Mathf.RoundToInt(p.Ratio * 100f) + "%) walks to the Infirmary bed at " + bed;
                if (quiet.Contains(m.Id)) ScLog.Verbose(line);      // round FA2b fix: a fight broke her last walk off - logged once
                else ScLog.Out(line);
            }
        }

        /// <summary>
        /// Round FA2b fix (review m5): no free floor beside this bed - nobody is sent to it for BedBlockSeconds. Logged once until a
        /// patient is given it again (the re-check: not every pause).
        /// </summary>
        private static void Block(Vector3i bed, float now)
        {
            badBeds[bed] = now + BedBlockSeconds;
            if (floorless.Add(bed)) ScLog.Out("patients: no free floor beside the Infirmary bed at " + bed + " (a cell to stand in, two blocks high, beside it) - nobody is sent to it for "
                                + (int)BedBlockSeconds + " s");
        }

        private static bool Blocked(Vector3i bed, float now)
        {
            float until;
            return badBeds.TryGetValue(bed, out until) && now < until;
        }

        /// <summary>Every bed is held: the most hurt free candidate takes the bed of the least hurt patient when PreemptMargin more hurt.</summary>
        private static void Preempt(World w, List<Cand> cands, float now)
        {
            Cand best = null;
            foreach (Cand c in cands)
                if (c.Why == null && (best == null || Compare(c.Ratio, c.Injured, c.Id, best.Ratio, best.Injured, best.Id) < 0)) best = c;
            if (best == null) return;
            Patient least = null;
            foreach (Patient p in held.Values)
                if (p.Cid == ScRegistry.CurrentId && !p.TreatWait && !Blocked(p.Bed, now)
                    && (least == null || Compare(p.Ratio, p.Injured, p.Id, least.Ratio, least.Injured, least.Id) > 0)) least = p;
            if (least == null || least.Ratio < best.Ratio + PreemptMargin) return;
            // round FA2b fix (review m5): only for a bed the new patient can be laid in from its floor
            var cells = new List<(int x, int z)>();
            Vector3 spot;
            if (!ScPatientPose.Spot(w, least.Bed, best.Pos, cells, out spot)) { Block(least.Bed, now); return; }
            Release(least, "gives her bed to " + NameOf(best.Id) + ", who is more hurt", false, PreemptRetrySeconds, now);
        }

        private static string NameOf(int id)
        {
            Member m = ScRegistry.GetMember(id);
            return m != null ? m.Name : "#" + id;
        }

        // ------------------------------------------------------------------ rounds ----

        private static List<Patient> LyingIn(int cid)
        {
            var l = new List<Patient>();
            foreach (Patient p in held.Values) if (p.Cid == cid && p.Lying) l.Add(p);
            return l;
        }

        /// <summary>
        /// Why this member may not do a round now (null: she may). going: on her round already - her own heal or medic sequence
        /// waits, and (round PL1) a Voice Control chat only pauses her (Continue's ChatState), so it is no refusal here.
        /// </summary>
        private static string MedicWhy(Member m, EntityAlive npc, bool going = false)
        {
            if (m == null || m.Specialty != Specialty.Medicine) return "not a medic";
            if (!ScTraitEffects.CanBeMedic(m)) return "squeamish (never the medic)";
            bool threat;
            int retry;
            Facts f = FactsOf(m, npc, false);
            if (going)
            {
                f.Healing = false;
                f.VcChat = false;           // round PL1
            }
            string why = FreeWhy(f, out threat, out retry);
            if (why != null) return why;
            if (held.ContainsKey(m.Id)) return "a patient herself";
            int max = npc.GetMaxHealth();
            if (max > 0 && (float)npc.Health / max < ScConfig.ReviveMedicMinHealth) return "badly hurt herself";
            return null;
        }

        /// <summary>The free medic for a round: the most stars, then the nearest to the first bed. preferred first when she is free.</summary>
        private static Member PickMedic(Vector3 near, Member preferred, out EntityAlive body, out string why)
        {
            body = null;
            why = "no medic at home";
            if (preferred != null)
            {
                EntityAlive pb = ScCommunity.FindNpc(preferred.Id);
                string pw = pb != null ? MedicWhy(preferred, pb) : "not loaded";
                if (pw == null) { body = pb; why = null; return preferred; }
            }
            Member best = null;
            float bestD = float.MaxValue;
            foreach (Member m in ScRegistry.Members.Values)
            {
                if (m.Specialty != Specialty.Medicine) continue;
                EntityAlive npc = ScCommunity.FindNpc(m.Id);
                if (npc == null) { why = m.Name + ": not loaded"; continue; }
                string w = MedicWhy(m, npc);
                if (w != null) { why = m.Name + ": " + w; continue; }
                float d = (npc.position - near).sqrMagnitude;
                if (best == null || m.SpecLevel > best.SpecLevel || (m.SpecLevel == best.SpecLevel && d < bestD)) { best = m; bestD = d; body = npc; }
            }
            if (best != null) why = null;
            return best;
        }

        /// <summary>The beds to visit, nearest first from where the medic stands (each next from the last).</summary>
        private static void Queue(Round r, Vector3 from, List<Patient> list)
        {
            r.Queue.Clear();
            var left = new List<Patient>(list);
            Vector3 at = from;
            while (left.Count > 0)
            {
                int bi = 0;
                float bd = float.MaxValue;
                for (int i = 0; i < left.Count; i++)
                {
                    float d = (left[i].Spot - at).sqrMagnitude;
                    if (d < bd) { bd = d; bi = i; }
                }
                r.Queue.Add(left[bi].Id);
                at = left[bi].Spot;
                left.RemoveAt(bi);
            }
        }

        private static void Rounds(World w, int cid, float now, bool off)
        {
            Round r = rounds.Current;
            r.Stamp = now;          // round FA2b fix (review m3): a round's hold lapses with the tick, as a patient's does
            r.PassAt = now;         // round PL1: a paused pass moves its clocks on from here
            if (r.Medic >= 0)
            {
                if (off && !r.Treat) { EndRound(w, r, "nobody lies in the beds now", now); return; }
                Continue(w, r, now);
                return;
            }
            if (off) return;
            List<Patient> lying = LyingIn(cid);
            if (!RoundDue(ScConfig.InfirmaryRoundHours, w.worldTime, r.NextAt, lying.Count, false)) return;
            EntityAlive body;
            string why;
            Member medic = PickMedic(lying[0].Spot, null, out body, out why);
            if (medic == null)
            {
                r.NextAt = w.worldTime + NoMedicTicks;
                if (why != r.LastNoMedic) ScLog.Out("patients: a round is due but nobody can do it - " + why + " (asked again in 10 game minutes)");
                r.LastNoMedic = why;
                return;
            }
            r.LastNoMedic = "";
            StartRound(r, medic, body, lying, false, now);
        }

        private static void StartRound(Round r, Member medic, EntityAlive body, List<Patient> list, bool treat, float now)
        {
            SetMedic(r, medic.Id);
            r.Stamp = now;
            r.Treat = treat;
            r.Checking = false;
            r.StartedAt = now;
            r.ChatSince = -1f;          // round PL1
            r.Done = 0;
            Queue(r, body.position, list);
            NewVisit(r, now);
            ScCommunity.ResetStill(medic);
            ScStuck.ResetGain(medic);
            ScLog.Out("patients: " + medic.Name + " starts " + (treat ? "Treat everyone's round" : "her rounds") + " - " + r.Queue.Count + " bed(s) to visit");
        }

        private static void NewVisit(Round r, float now)
        {
            r.Checking = false;
            r.VisitGainAt = now;
            r.VisitBest = float.MaxValue;
        }

        private static void Continue(World w, Round r, float now)
        {
            Member mm = ScRegistry.GetMember(r.Medic);
            EntityAlive me = ScCommunity.FindNpc(r.Medic);
            if (mm == null || me == null) { EndRound(w, r, "the medic is gone", now); return; }
            // round PL1: a Voice Control chat pauses her round (Voice Control stops her and turns her to you) - the round's length
            // and the visit's no-gain clock wait, and she goes on after it; one over ChatPauseMaxSeconds calls her away as before
            float chatWas = r.ChatSince;
            int chat = ChatState(!r.Checking && ScSocial.VcChatting(me), r.ChatSince, now, out r.ChatSince);
            if (chat == ChatOver)
            {
                r.StartedAt += now - chatWas;
                r.VisitGainAt = now;
                ScLog.Out("patients: " + mm.Name + "'s chat with you is over after " + (int)(now - chatWas) + " s - she goes on with her rounds");
            }
            if (chat != ChatPaused && now - r.StartedAt > RoundMaxSeconds) { EndRound(w, r, "it took too long", now); return; }
            if (chat == ChatTooLong) { EndRound(w, r, mm.Name + " is called away - " + VcChatWhy + " for over " + (int)ChatPauseMaxSeconds + " s", now); return; }
            string why = r.Checking ? null : MedicWhy(mm, me, true);
            if (why != null) { EndRound(w, r, mm.Name + " is called away - " + why, now); return; }
            if (chat == ChatPaused)
            {
                if (chatWas < 0f)
                {
                    chatPauses++;
                    ScLog.Out("patients: " + mm.Name + " stops on her rounds to chat with you (Voice Control) - she goes on after it");
                }
                r.VisitGainAt = now;
                return;
            }
            // round PL1 review: a patient up from her bed (still held, her body here: a chat stood her up, she lies down again
            // after it) keeps her place - at the queue's end; all of them up, the round waits (its length runs on). One dropped
            // for good (let go, her body gone) has her TreatWait cleared, as EndRound does: never let go later with "the medic
            // did not come"
            int turns = r.Queue.Count;
            while (r.Queue.Count > 0)
            {
                Patient p;
                int id = r.Queue[0];
                bool here = held.TryGetValue(id, out p) && ScCommunity.FindNpc(id) != null;
                if (here && p.Lying) break;
                if (here && turns-- <= 0) { r.VisitGainAt = now; return; }
                r.Queue.RemoveAt(0);
                NewVisit(r, now);
                if (here) { r.Queue.Add(id); continue; }
                if (p != null && p.TreatWait) p.TreatWait = false;
            }
            if (r.Queue.Count == 0) { EndRound(w, r, null, now); return; }
            Patient pt = held[r.Queue[0]];
            EntityAlive pb = ScCommunity.FindNpc(pt.Id);
            if (r.Checking)
            {
                if (now < r.CheckUntil || Busy(me)) return;
                visits++;
                r.Done++;
                if (pt.TreatWait) { pt.TreatWait = false; ScLog.Out("patients: " + mm.Name + " has seen to " + pt.Name + " (Treat everyone)"); }
                r.Queue.RemoveAt(0);
                NewVisit(r, now);
                return;
            }
            // her own heal or a medic sequence of 0-XNPCCore's (its medic action, 7) runs first: the visit waits, its no-gain clock too
            if (Busy(me) || me.Buffs.HasBuff("SdcsIsHealing")) { r.VisitGainAt = now; return; }
            float d = ScRunners.XZ(me.position, pb.position);
            if (d < r.VisitBest - 1f) { r.VisitBest = d; r.VisitGainAt = now; }
            if (d <= RoundReachXZ && Mathf.Abs(me.position.y - pb.position.y) < RoundReachDy)
            {
                string how = Visit(me, pb, r.Treat && pt.TreatWait);
                ScLog.Verbose("patients: " + mm.Name + " at " + pt.Name + "'s bed - " + how);
                r.Checking = true;
                r.CheckUntil = now + CheckSeconds;
                return;
            }
            if (now - r.VisitGainAt > ScConfig.ReviveNoGainSeconds)
            {
                ScStuck.RememberSpot(me, "medic rounds");
                ScLog.Out("patients: " + mm.Name + " cannot get to " + pt.Name + "'s bed (no meter gained in " + (int)ScConfig.ReviveNoGainSeconds + " s) - the next one");
                if (pt.TreatWait) pt.TreatWait = false;
                r.Queue.RemoveAt(0);
                NewVisit(r, now);
                ScCommunity.ResetStill(mm);
                ScStuck.ResetGain(mm);
            }
        }

        /// <summary>The medic's own animation still runs (0-XNPCCore's busy clip, its heal or medic sequence).</summary>
        private static bool Busy(EntityAlive me)
        {
            return me.GetCVar("SdcsAnimBusy") >= 0.5f || me.GetCVar("SdcsMedicSeq") >= 0.5f || me.GetCVar("SdcsHealSeq") >= 0.5f;
        }

        /// <summary>
        /// At the bedside: Treat everyone's visit uses an item of the medic's own on her through 0-XNPCCore's SdcsMedic.Begin (LowHealth,
        /// the cheapest that fits her missing health); any other visit, one with no item, or (round FA2b fix) one to a patient missing
        /// less than TreatMinMissing health, is the check. Returns what was done.
        /// </summary>
        private static string Visit(EntityAlive me, EntityAlive patient, bool treat)
        {
            if (treat)
            {
                int missing = Math.Max(0, patient.GetMaxHealth() - patient.Health);
                if (!VisitUsesItem(missing))
                    return "nothing to heal (" + missing + " health missing), nothing used - " + (ScPatientPose.Check(me) ? "the check" : "a look (the check clip did not start)");
                try
                {
                    string item = MedicItem(me, missing);
                    if (item != null && Begin(me, patient, item)) return "used " + item + " on her (SdcsMedic.Begin)";
                    if (item == null) ScLog.Verbose("patients: " + me.EntityName + " carries nothing for Treat everyone's visit - a check instead");
                }
                catch (Exception e) { ScLog.Once("patients-medic-begin", e); }
            }
            return ScPatientPose.Check(me) ? "the check" : "a look (the check clip did not start)";
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static string MedicItem(EntityAlive me, int missing)
        {
            return MedicRules.CheapestItem(MedicCondition.LowHealth, missing, SdcsMedic.MedicalItems(me));
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static bool Begin(EntityAlive me, EntityAlive patient, string item)
        {
            return SdcsMedic.Begin(me, patient, MedicCondition.LowHealth, item);
        }

        private static void EndRound(World w, Round r, string why, float now)
        {
            Member mm = ScRegistry.GetMember(r.Medic);
            foreach (int id in r.Queue)
            {
                Patient p;
                if (held.TryGetValue(id, out p) && p.TreatWait) p.TreatWait = false;     // treated already: up at the next pass
            }
            ScLog.Out("patients: " + (mm != null ? mm.Name + "'s " : "the ") + (r.Treat ? "Treat everyone round" : "round") + " ends - "
                      + (why ?? r.Done + " bed(s) visited") + (ScConfig.InfirmaryRoundHours > 0 ? "; the next in " + ScConfig.InfirmaryRoundHours + " game hour(s)" : ""));
            SetMedic(r, -1);
            r.Queue.Clear();
            r.Checking = false;
            r.Treat = false;
            r.ChatSince = -1f;          // round PL1
            r.NextAt = NextRoundAt(w.worldTime, ScConfig.InfirmaryRoundHours);
            roundsDone++;
            if (mm != null)
            {
                ScCommunity.ResetStill(mm);
                ScStuck.ResetGain(mm);
                mm.AwaySeconds = 0;
            }
        }

        /// <summary>
        /// Treat everyone (ScInfirmary.Treat, after its bookkeeping): the treated patients lying down stay in bed until a medic has
        /// been to them - medic first (Treat everyone's own), else any free one; with none they get up at the next pass.
        /// </summary>
        internal static void OnTreatEveryone(Member medic, List<Member> sick, int sickDone, List<Member> hurt, int hurtDone)
        {
            try
            {
                if (!ScCommunity.IsHost || !ScRegistry.Loaded || ScCommunity.World == null) return;
                int cid = ScRegistry.CurrentId;
                float now = Clock();
                var treated = new HashSet<int>();
                for (int i = 0; sick != null && i < sickDone && i < sick.Count; i++) treated.Add(sick[i].Id);
                for (int i = 0; hurt != null && i < hurtDone && i < hurt.Count; i++) treated.Add(hurt[i].Id);
                var list = new List<Patient>();
                foreach (Patient p in held.Values)
                {
                    if (p.Cid != cid || !p.Lying || !treated.Contains(p.Id)) continue;
                    p.TreatWait = true;
                    p.TreatSince = now;
                    list.Add(p);
                }
                if (list.Count == 0) return;
                World w = ScCommunity.World;
                Round r = rounds.Current;
                if (r.Medic >= 0) EndRound(w, r, "Treat everyone sends a round of its own", now);
                EntityAlive body;
                string why;
                Member m = PickMedic(list[0].Spot, medic, out body, out why);
                if (m == null)
                {
                    foreach (Patient p in list) p.TreatWait = false;
                    ScLog.Out("patients: Treat everyone - nobody can do the round (" + why + "); the treated get up");
                    return;
                }
                StartRound(r, m, body, list, true, now);
            }
            catch (Exception e) { ScLog.Once("patients-treat", e); }
        }

        // ------------------------------------------------------------------ console ----

        /// <summary>sc facility infirmary patients: the posture, everyone held, and every member's verdict.</summary>
        public static void ConsolePatients(Action<string> output)
        {
            World w = ScCommunity.World;
            if (w == null || !ScRegistry.Loaded) { output("[SC] no world, or the registry is not loaded"); return; }
            bool offThreat;
            string off = OffWhy(ScConfig.InfirmaryPatients, ScPatientPose.Available, ScRegistry.Community.HasHome, ScInfirmary.Level(), w.IsDaytime(), ScBaseAttack.Open, out offThreat);
            output("[SC] patients: " + (off == null ? "on" : "nobody lies down now - " + off) + "; " + ScInfirmary.SiteBeds().Count + " Infirmary bed(s) in the site; this session "
                   + laid + " lay down, " + released + " let go, " + sweeps + " left-over posture(s) stood up; round PL1: " + chatPauses
                   + " chat(s) paused a patient or a medic, " + routeGiveUps + " walk(s) given up for a route that stops short, " + pausedPasses
                   + " pass(es) skipped in the pause menu");
            output("[SC] " + ScPatientPose.ConsoleLine());
            float now = Clock();
            int paused = 0;
            foreach (KeyValuePair<Vector3i, float> kv in badBeds) if (now < kv.Value) paused++;
            if (paused > 0) output("[SC] " + paused + " bed(s) with no free floor beside them, paused (" + (int)BedBlockSeconds + " s each)");
            ScanFoes(w);
            foreach (Member m in ScRegistry.Members.Values)
            {
                bool injured = m.Injured, sick = ScSickness.IsSick(m);
                Patient p;
                bool isHeld = held.TryGetValue(m.Id, out p);
                if (!injured && !sick && !isHeld) continue;
                EntityAlive npc = ScCommunity.FindNpc(m.Id);
                string state;
                if (isHeld)
                    state = (p.Lying ? "LYING" : "walking") + " - bed " + p.Bed + ", her spot " + ScRoute.CellText(ScRoute.Cell(p.Spot))
                            + (p.ChatSince >= 0f ? ", chatting with you (paused " + (int)(now - p.ChatSince) + " s)" : "") + (p.Curtain ? " (a curtain: +" + ScConfig.InfirmaryCurtainMood + " mood)" : "") + (p.TreatWait ? ", waits for Treat everyone's medic" : "")
                            + (p.Lying && npc != null ? ", posture " + (ScPatientPose.Running(npc) ? "running" : "NOT running") : "")
                            + (LiveHold(p) ? "" : ", STALE (no pass kept her for " + (int)(now - p.Stamp) + " s: her hold does not count)");
                else
                {
                    float at;
                    bool threat;
                    int kind;
                    string why = npc == null ? "not loaded" : Free(m, npc, out threat, out kind);
                    state = "not a patient - " + (why ?? (retryAt.TryGetValue(m.Id, out at) && now < at ? "asked again in " + (int)(at - now) + " s" : "waiting for a free bed"));
                }
                output("  " + m.Name + " (" + m.Id + ", " + (injured && sick ? "injured and sick" : injured ? "injured" : sick ? "sick" : "well") + ", health "
                       + (npc != null && npc.GetMaxHealth() > 0 ? Mathf.RoundToInt(100f * npc.Health / npc.GetMaxHealth()) + "%" : "?") + "): " + state);
            }
        }

        /// <summary>sc facility infirmary rounds [now]: the round now and the next; now: one is due at once.</summary>
        public static void ConsoleRounds(bool now, Action<string> output)
        {
            World w = ScCommunity.World;
            if (w == null || !ScRegistry.Loaded) { output("[SC] no world, or the registry is not loaded"); return; }
            Round r = rounds.Current;
            if (now)
            {
                if (r.Medic >= 0) EndRound(w, r, "sc facility infirmary rounds now", Clock());
                r.NextAt = 0;
                output("[SC] a round is due now (it starts at the next pass if someone lies in a bed and a medic is free)");
            }
            Member mm = ScRegistry.GetMember(r.Medic);
            output("[SC] rounds: every " + ScConfig.InfirmaryRoundHours + " game hour(s)" + (ScConfig.InfirmaryRoundHours <= 0 ? " (OFF)" : "") + "; "
                   + (mm != null ? mm.Name + " is on " + (r.Treat ? "Treat everyone's round" : "her rounds") + ", " + r.Queue.Count + " bed(s) left" + (r.Checking ? ", checking now" : "")
                      : "none now, the next " + (r.NextAt == ulong.MaxValue ? "never" : r.NextAt <= w.worldTime ? "when someone lies down" : "in " + (int)((r.NextAt - w.worldTime) * 60 / 1000) + " game minute(s)"))
                   + (r.LastNoMedic.Length > 0 ? "; last: no medic (" + r.LastNoMedic + ")" : "") + "; this session " + roundsDone + " round(s), " + visits + " bedside visit(s)");
        }
    }
}
#endif
