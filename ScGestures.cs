#if SC_V34
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using NPCSdcsCharacters.Pure;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round GS1 (2026-12-04, the user's decisions 1-4): members gesture. 0-XNPCCore 3.4.05+ has waves, nods, head shakes,
    /// talk gestures, cheers and idle moments, but plays its reactions and idle moments for hires only (Leader or Owner set)
    /// and its greeting wave through Voice Control's greeting, which SC's own greetings replace - so a community's residents
    /// hardly ever moved. SC now starts them itself, on the server (the host), always through 0-XNPCCore's listed-clip path
    /// (ScTraining.PlayClip: AvatarSdcsNpcController.SdcsStartListedClip), which sends the clip to the clients:
    ///  - homecoming (ScGreetings' tracker: back in the home zone after ScGreetAwaySeconds away; a fresh join is not one): the
    ///    member whose greeting is said gestures by the band her line came from (GestureBand: ScMorale.GreetBand, Thriving
    ///    when Steady and her mood and the community's morale are at HighMoraleThreshold or more), then up to
    ///    GestureSilentWavers more, silently, one after another (TickWavers) once that greeting was said (or WaverWaitSeconds
    ///    into the homecoming with none): free residents within GestureWaverRange who can see the player
    ///    (ScGreetings.Sees), each once per homecoming. Breaking members never wave silently. A member on watch nods from
    ///    her post. A torch in her hand: nods only;
    ///  - an ordinary greeting (not a homecoming): GestureGreetChance of the time, a nod (Uneasy and Breaking: their own
    ///    pools); an enclave's people by their standing (allied or friendly a hand wave, neutral a nod), a trusted band a wave;
    ///  - the talk window (SC's own dialogue, on the talker's machine): her opening line by mood, a nod when she agrees to an
    ///    order, a head shake when she refuses one, a talk gesture on her progress report - at most one every
    ///    GestureTalkGapSeconds, none while Voice Control says something of its own on her. A client asks the server with
    ///    the op member.gesture (NetPackageScAction; protocol 20); the server checks that the asker has a talk with her open
    ///    (OpenTalkWhy), that nothing links her to another player (LinkWhy), her, the pool and the gap;
    ///  - idle moments (TickIdle): a free resident standing still IdleStillSeconds near a player plays one every
    ///    GestureIdleMinSeconds-GestureIdleMaxSeconds, at most GestureIdleMaxAtOnce at once per community, by mood (the
    ///    female-only idles for women, a yawn at night, the torch-safe ones with a torch);
    ///  - chatter: 0-XNPCCore's talk gesture on the speaker (its line reaction "smalltalk.open", as small talk does), when
    ///    she is free (FreeWhy, the chatter pool);
    ///  - a base attack held (the all clear): up to GestureAllClearCount free residents within GestureAllClearRange of a
    ///    player cheer (Uneasy: a hard nod; Breaking: nothing).
    /// Never while she is busy (FreeWhy: ScSocial.MemberWhy and BodyWhy, a clip on her, seated, crouched, small talk or the
    /// campfire, her voice line, walking unless relaxed); a clip already on her (SC's or 0-XNPCCore's) is never stopped or
    /// replaced, and a refused start is skipped, never retried. Patch_NoTalkSalute: 0-XNPCCore's hire salute is kept off a
    /// member in a talk hold (the hold's Owner link made her salute at every talk start). Main thread only.
    /// </summary>
    public static class ScGestures
    {
        // ------------------------------------------------------------------ bands and pools ----

        /// <summary>ScMorale's three bands, plus Thriving (Steady at HighMoraleThreshold or more).</summary>
        public const int BandBreaking = 0, BandUneasy = 1, BandSteady = 2, BandThriving = 3;

        /// <summary>PoolChatter (review M1): 0-XNPCCore's own talk gesture on a chatter line - no clips of SC's, only
        /// FreeWhy's rules and the counters.</summary>
        public const int PoolHomecoming = 0, PoolWaver = 1, PoolGreet = 2, PoolWatch = 3, PoolFriendly = 4, PoolNeutral = 5,
                         PoolOpener = 6, PoolAgree = 7, PoolRefuse = 8, PoolReport = 9, PoolIdle = 10, PoolAllClear = 11,
                         PoolChatter = 12, PoolTour = 13, PoolGoodbye = 14, PoolEvent = 15, PoolCount = 16;      // round EV1: an event's

        internal static readonly string[] PoolNames =
            { "homecoming", "waver", "greet", "watch", "friendly", "neutral", "opener", "agree", "refuse", "report", "idle", "allclear",
              "chatter", "tour", "goodbye", "event" };

        /// <summary>The talk window's kinds - the op's second number (ScActionArgs.Int(1)).</summary>
        public const int TalkOpener = 1, TalkAgree = 2, TalkRefuse = 3, TalkReport = 4;

        /// <summary>The op a talk gesture is asked for with (the talker's machine to the server; the host calls it too).</summary>
        public const string Op = "member.gesture";

        /// <summary>A resident is "standing still" after this long within IdleStillMeters (0-XNPCCore's own StillSeconds,
        /// 20).</summary>
        internal const float IdleStillSeconds = 20f;
        internal const float IdleStillMeters = 0.5f;
        /// <summary>The same member greets with a gesture at most this often (a homecoming's once excepted).</summary>
        internal const float GreetGapSeconds = 120f;
        /// <summary>Silent wavers start this far apart, the first this long after the homecoming's first voiced greeting
        /// (OnGreeted) - or, with no greeting said, WaverWaitSeconds after the homecoming was first seen.</summary>
        internal const float WaverGapSeconds = 2f;
        /// <summary>Review L4: the silent wavers wait this long for the voiced greeting, then may wave anyway.</summary>
        internal const float WaverWaitSeconds = 10f;
        /// <summary>Review L3: the silent wavers' scan runs this often.</summary>
        internal const float WaverScanSeconds = 1.5f;
        /// <summary>
        /// Review M2: a remote talker's open talk (ScTalkContext's Open, Held and TalkClosed) - with heartbeats (a linked
        /// talk), open until TalkBeatGraceSeconds after the last one; without (a talk with no hold: outside the home zone,
        /// a follower), OpenTalkSeconds after its Open; after its TalkClosed, ClosedTalkGraceSeconds more (the answer to
        /// an order given as the talk closed).
        /// </summary>
        internal const float OpenTalkSeconds = 300f, TalkBeatGraceSeconds = 10f, ClosedTalkGraceSeconds = 10f;
        /// <summary>Between the turn to the player and the clip's start.</summary>
        internal const float FaceSeconds = 0.6f;
        /// <summary>The all clear's reactions start this long after the attack is held, this far apart.</summary>
        internal const float AllClearDelaySeconds = 3f, AllClearStaggerSeconds = 0.5f;

        internal static readonly string[] None = new string[0];
        internal static readonly string[] Waves = { "handwave1", "handwave2", "wave" };
        internal static readonly string[] Cheers = { "cheer1", "cheer2" };
        internal static readonly string[] UneasyGreet = { "nod1", "nod_yes", "talk_ack" };
        internal static readonly string[] BreakingGreet = { "nod_long", "talk_lookaway", "shake_thoughtful" };
        internal static readonly string[] PlainNod = { "nod1" };
        internal static readonly string[] TorchNods = { "nod1", "nod_yes" };
        internal static readonly string[] SlowNod = { "nod_long" };
        internal static readonly string[] HandWaves = { "handwave1", "handwave2" };
        internal static readonly string[] OpenerThriving = { "talk_happy", "handwave2" };
        internal static readonly string[] OpenerSteady = { "talk_happy", "nod1", "talk_ack" };
        internal static readonly string[] OpenerUneasy = { "nod1", "talk_ack" };
        internal static readonly string[] OpenerBreaking = { "talk_lookaway", "nod_long" };
        internal static readonly string[] AgreeNods = { "nod_yes", "nod1" };
        internal static readonly string[] RefuseShakes = { "shake_no", "shake_thoughtful" };
        internal static readonly string[] RefuseBreaking = { "shake_annoyed", "shake_no" };
        internal static readonly string[] ReportThriving = { "talk1", "talk2", "talk3", "talk_happy" };
        internal static readonly string[] ReportSteady = { "talk1", "talk2", "talk3" };
        internal static readonly string[] ReportUneasy = { "talk1", "talk_ack", "talk_lookaway" };
        internal static readonly string[] ReportBreaking = { "talk_lookaway", "talk_dismiss" };
        internal static readonly string[] IdleSteady =
            { "stretch", "neckstretch", "lookaround", "standingidlelookaround", "breathingidle", "aaidle2", "neutralidle", "idle_weightshift" };
        /// <summary>0-XNPCCore's FemaleOnlyClips (Settings.xml Emotes/Idle): women only.</summary>
        internal static readonly string[] IdleFemaleOnly = { "weightshiftidle", "standingshortidle" };
        internal static readonly string[] IdleUneasy = { "lookaround", "nervouslookaround", "lookingbehind", "bored", "idle_weightshift" };
        internal static readonly string[] IdleBreaking = { "bored", "yawn", "nervouslookaround" };
        internal const string NightYawn = "yawn";
        internal static readonly string[] AllClearUp = { "cheer1", "cheer2", "fistbump" };
        internal static readonly string[] AllClearUneasy = { "nod_hard" };
        /// <summary>
        /// Round TG1 (PoolTour, PoolGoodbye; the user's draft): the base tour's clips (ScTour.ClipsOf, by stop) and the
        /// goodbyes' (ScGoodbyes, by who says it). The callers pass them; Clips gives none for these pools.
        /// </summary>
        internal static readonly string[] TourClips =
            { "craft_use", "shake_thoughtful", "lookaround", "nod_long", "nod_yes", "talk_lookaway", "standingidlelookaround", "nod1",
              "talk_happy", "gather1", "loot_open_in", "loot_open_loop", "loot_open_out", "handwave1", "nervouslookaround" };
        internal static readonly string[] ProspectBye = { "nod1", "handwave1" };
        internal static readonly string[] FriendlyBye = { "handwave1" };

        /// <summary>Every clip id SC asks 0-XNPCCore for (gs1h checks each against its SdcsAnimClips.xml).</summary>
        internal static string[] AllClipIds()
        {
            var all = new List<string>();
            foreach (string[] a in new[] { Waves, Cheers, UneasyGreet, BreakingGreet, PlainNod, TorchNods, SlowNod, HandWaves, OpenerThriving,
                                           OpenerSteady, OpenerUneasy, OpenerBreaking, AgreeNods, RefuseShakes, RefuseBreaking, ReportThriving,
                                           ReportSteady, ReportUneasy, ReportBreaking, IdleSteady, IdleFemaleOnly, IdleUneasy, IdleBreaking,
                                           new[] { NightYawn }, AllClearUp, AllClearUneasy, TourClips, ProspectBye, FriendlyBye })   // round TG1
                foreach (string id in a) if (!all.Contains(id)) all.Add(id);
            return all.ToArray();
        }

        // ------------------------------------------------------------------ pure rules (gs1h tests them) ----

        /// <summary>
        /// The band a member gestures from: ScMorale.GreetBand (greetBand), and Thriving when that is Steady while her mood -
        /// and with GreetBandByCommunity the community's morale too - is at HighMoraleThreshold (high) or more.
        /// </summary>
        internal static int GestureBandOf(int greetBand, int mood, int communityMorale, bool byCommunity, int high)
        {
            if (greetBand != ScMorale.BandSteady) return greetBand <= ScMorale.BandBreaking ? BandBreaking : BandUneasy;
            return mood >= high && (!byCommunity || communityMorale >= high) ? BandThriving : BandSteady;
        }

        internal static string BandWord(int band)
        {
            return band == BandThriving ? "thriving" : band == BandSteady ? "steady" : band == BandUneasy ? "uneasy" : band == BandBreaking ? "breaking" : "-";
        }

        /// <summary>
        /// A pool's clips for a band. cheer: a Thriving voiced greeter's roll came up (GestureCheerChance). night: the yawn
        /// joins the idle moments. female: the female-only idles join a Steady or Thriving woman's.
        /// </summary>
        internal static string[] Clips(int pool, int band, bool cheer, bool night, bool female)
        {
            bool up = band >= BandSteady;
            switch (pool)
            {
                case PoolHomecoming: return up ? (band == BandThriving && cheer ? Cheers : Waves) : band == BandUneasy ? UneasyGreet : BreakingGreet;
                case PoolWaver: return up ? Waves : band == BandUneasy ? UneasyGreet : None;      // Breaking never waves silently
                case PoolGreet: return up ? PlainNod : band == BandUneasy ? UneasyGreet : BreakingGreet;
                case PoolWatch: return band == BandBreaking ? SlowNod : TorchNods;
                case PoolFriendly: return HandWaves;
                case PoolNeutral: return PlainNod;
                case PoolOpener: return band == BandThriving ? OpenerThriving : up ? OpenerSteady : band == BandUneasy ? OpenerUneasy : OpenerBreaking;
                case PoolAgree: return band == BandBreaking ? SlowNod : AgreeNods;
                case PoolRefuse: return band == BandBreaking ? RefuseBreaking : RefuseShakes;
                case PoolReport: return band == BandThriving ? ReportThriving : up ? ReportSteady : band == BandUneasy ? ReportUneasy : ReportBreaking;
                case PoolIdle: return IdleClips(band, night, female);
                case PoolAllClear: return up ? AllClearUp : band == BandUneasy ? AllClearUneasy : None;
            }
            return None;
        }

        private static string[] IdleClips(int band, bool night, bool female)
        {
            var list = new List<string>(band >= BandSteady ? IdleSteady : band == BandUneasy ? IdleUneasy : IdleBreaking);
            if (female && band >= BandSteady) list.AddRange(IdleFemaleOnly);
            if (night && !list.Contains(NightYawn)) list.Add(NightYawn);
            return list.ToArray();
        }

        /// <summary>The greeting pools (a torch in her hand: nods only). Round TG1: a goodbye is one too.</summary>
        internal static bool GreetingPool(int pool)
        {
            return pool == PoolHomecoming || pool == PoolWaver || pool == PoolGreet || pool == PoolWatch || pool == PoolFriendly
                   || pool == PoolNeutral || pool == PoolOpener || pool == PoolGoodbye;
        }

        internal static bool TalkPool(int pool)
        {
            return pool == PoolOpener || pool == PoolAgree || pool == PoolRefuse || pool == PoolReport;
        }

        /// <summary>
        /// With a torch held (torch): a greeting pool keeps its torch-safe nods (none: nod1, nod_yes - the torch-safe ones);
        /// any other pool its torch-safe clips (none: nothing plays, as 0-XNPCCore's own reactions). Without one, unchanged.
        /// </summary>
        internal static string[] TorchPick(string[] clips, int pool, bool torch, Func<string, bool> torchSafe)
        {
            if (!torch || clips == null) return clips ?? None;
            var list = new List<string>();
            bool greeting = GreetingPool(pool);
            foreach (string id in clips)
                if (torchSafe(id) && (!greeting || id.StartsWith("nod", StringComparison.Ordinal))) list.Add(id);
            if (list.Count == 0 && greeting)
                foreach (string id in TorchNods) if (torchSafe(id)) list.Add(id);
            return list.ToArray();
        }

        /// <summary>One clip of the list, not the last one played when there is another (r: 0 up to 1).</summary>
        internal static string Pick(string[] clips, string last, double r)
        {
            if (clips == null || clips.Length == 0) return null;
            if (clips.Length == 1) return clips[0];
            int i = Math.Min(clips.Length - 1, Math.Max(0, (int)(r * clips.Length)));
            if (clips[i] == last) i = (i + 1) % clips.Length;
            return clips[i];
        }

        /// <summary>A gap since the last one (last below 0: never) has passed.</summary>
        internal static bool GapPassed(float last, float now, float gap)
        {
            return last < 0f || now - last >= gap;
        }

        /// <summary>
        /// The next silent waver: the nearest of the first n candidates within range that is ok (free, sees the player, not
        /// yet in this homecoming, past her gap) and not Breaking; -1 when done waves have reached max, or none qualifies.
        /// </summary>
        internal static int PickWaver(float[] dist, int[] band, bool[] ok, int n, float range, int done, int max)
        {
            if (done >= max || dist == null) return -1;
            int best = -1;
            n = Math.Min(n, Math.Min(dist.Length, Math.Min(band.Length, ok.Length)));
            for (int i = 0; i < n; i++)
            {
                if (!ok[i] || band[i] == BandBreaking || dist[i] > range) continue;
                if (best < 0 || dist[i] < dist[best]) best = i;
            }
            return best;
        }

        /// <summary>
        /// Review L4: the silent wavers may start now - their gap (nextAt) has passed, and the homecoming's voiced greeting
        /// was said (greetedAt, -1: not yet) or the wait for it (wait) has run out since the homecoming was first seen
        /// (openedAt).
        /// </summary>
        internal static bool WaversMayStart(float now, float openedAt, float greetedAt, float nextAt, float wait)
        {
            if (now < nextAt) return false;
            return greetedAt >= 0f || now - openedAt >= wait;
        }

        /// <summary>The wait before her next idle moment (r: 0 up to 1).</summary>
        internal static float NextIdleIn(double r, float min, float max)
        {
            if (max < min) max = min;
            return min + (float)(r * (max - min));
        }

        /// <summary>
        /// Why her idle moment is not due now (null: due) - its time, standing still long enough, a player near, the
        /// community's cap of idle moments at once.
        /// </summary>
        internal static string IdleWhy(float now, float dueAt, float stillSince, float stillNeed, bool playerNear, int playing, int cap)
        {
            if (dueAt < 0f || now < dueAt) return "not due yet";
            if (stillSince < 0f || now - stillSince < stillNeed) return "not standing still long enough";
            if (!playerNear) return "no player near";
            if (playing >= cap) return "the community's cap (" + cap + " at once)";
            return null;
        }

        /// <summary>The talk window's kind for a statement: the opener, her progress report (0-XNPCCore's Progress*), else
        /// 0.</summary>
        internal static int StatementKind(string statementId, bool first)
        {
            if (first) return TalkOpener;
            return statementId != null && statementId.StartsWith("Progress", StringComparison.Ordinal) ? TalkReport : 0;
        }

        /// <summary>
        /// Review L6: the refusals of the machinery, not hers (no head shake): the server or her record, another player's
        /// hold, a community or a home that is not there, a run or a posting that keeps her away or has changed, an order
        /// that is off. Everything else an order is refused with (her mood, Stubborn, a full party, on watch, training, no
        /// tool) is hers.
        /// </summary>
        internal static readonly string[] MachineryKeys =
        {
            "scInternal", "scHostOnly", "scNotLoaded", "scMemberGone", "scEncJoinOnTheWay", "scNoCommunity", "scWorkHeldOther",
            "scNeedHome", "scOnRun", "scOpPostedAway", "scOpOnTheWay", "scRunNotOut", "scRunHeadingHome", "scRunNotHome",
            "scRunTooMany", "scRunNoLuxury", "scMineOff"
        };

        /// <summary>A reply hint (ScActionReply.SetHint): the refusal is the machinery's, though its text is formatted (review
        /// L6: TalkFollow's scFollowingOther).</summary>
        public const string HintNotHers = "gsNotHers";

        /// <summary>
        /// An order's answer: done is agreeing, a refusal of hers is refusing; a refusal of the machinery (nothing said, the
        /// action layer's scAction*, the net's scNet*, MachineryKeys, or the hint notHers) is neither.
        /// </summary>
        internal static int ReplyKind(bool ok, string message, bool notHers)
        {
            if (ok) return TalkAgree;
            if (notHers || string.IsNullOrEmpty(message) || message.StartsWith("scAction", StringComparison.Ordinal)
                || message.StartsWith("scNet", StringComparison.Ordinal) || Array.IndexOf(MachineryKeys, message) >= 0) return 0;
            return TalkRefuse;
        }

        /// <summary>
        /// Review M2: why her talk gesture is not the sender's to ask for (null: it is) - her hold or work shift (shiftOwner),
        /// her Leader or her Owner names another player (0: none).
        /// </summary>
        internal static string LinkWhy(int shiftOwner, int leader, int owner, int sender)
        {
            if (shiftOwner > 0 && shiftOwner != sender) return "her talk hold or work shift is another player's";
            if (leader > 0 && leader != sender) return "she follows another player";
            if (owner > 0 && owner != sender) return "she is linked to another player (Owner)";
            return null;
        }

        /// <summary>
        /// Review M2: a remote talker's talk is still open - closedAt (-1: no TalkClosed yet) within ClosedTalkGraceSeconds;
        /// else seen (its Open or last heartbeat) within TalkBeatGraceSeconds when it beats, OpenTalkSeconds when not.
        /// </summary>
        internal static bool TalkStillOpen(float now, float seen, bool beats, float closedAt)
        {
            if (closedAt >= 0f) return now - closedAt <= ClosedTalkGraceSeconds;
            return now - seen <= (beats ? TalkBeatGraceSeconds : OpenTalkSeconds);
        }

        /// <summary>
        /// Review L2: a call into 0-XNPCCore threw - only a missing member or type (an older or changed 0-XNPCCore) turns
        /// that call off for the session; anything else is logged once and the next call tries again.
        /// </summary>
        internal static bool BridgeMissing(Exception e)
        {
            return e is MissingMethodException || e is MissingFieldException || e is TypeLoadException;
        }

        internal static int PoolOfTalk(int kind)
        {
            return kind == TalkOpener ? PoolOpener : kind == TalkAgree ? PoolAgree : kind == TalkRefuse ? PoolRefuse : kind == TalkReport ? PoolReport : -1;
        }

        // ---------------------------------------------------------- state (server; the talk gap on the talker's machine too) ----

        private sealed class Body
        {
            public float LastGesture = -1f;
            public string LastClip;
            public float PlayingUntil = -1f;
            public int PlayingPool = -1;
            public int Community = -1;
            public Vector3 StillAt;
            public float StillSince = -1f;
            public float IdleDue = -1f;
            public float TalkLast = -1f;          // the server's gap
            public float TalkAsked = -1f;         // the talker's machine's gap
            public float WhyLogged = -999f;
        }

        private sealed class Homecoming
        {
            // ScGreetings' count of this player's homecomings (a pause shifts the time, not this)
            public int ReturnNo;
            public readonly HashSet<int> Done = new HashSet<int>();
            // review L3: a member's waver refusal is counted once per homecoming
            public readonly HashSet<int> RefusedOnce = new HashSet<int>();
            public int Wavers;
            public float NextWaverAt;
            // review L4: when this homecoming was first seen here, and its first voiced greeting (-1: none yet)
            public float OpenedAt;
            public float GreetedAt = -1f;
        }

        /// <summary>Review M2: a remote player's open talk (the server's record of ScTalkContext's packages).</summary>
        private sealed class OpenTalk
        {
            public int Npc;
            public float Seen;
            public bool Beats;
            public float ClosedAt = -1f;
        }

        private sealed class Pending
        {
            public int Npc, Member = -1, Player = -1, Pool, Band;
            public string[] Clips;
            public float At;
            public bool Voiced;
            public string Note;
        }

        private static readonly Dictionary<int, Body> bodies = new Dictionary<int, Body>();
        private static readonly Dictionary<int, Homecoming> homecomings = new Dictionary<int, Homecoming>();
        private static readonly List<Pending> pending = new List<Pending>();
        private static readonly Dictionary<int, float> allClearAt = new Dictionary<int, float>();
        private static readonly Dictionary<string, int> plays = new Dictionary<string, int>();
        private static readonly Dictionary<string, int> refusals = new Dictionary<string, int>();
        private static readonly Dictionary<string, float> requestLogged = new Dictionary<string, float>();
        private static readonly Dictionary<int, int> idlePlaying = new Dictionary<int, int>();
        private static readonly Dictionary<int, OpenTalk> openTalks = new Dictionary<int, OpenTalk>();
        private static readonly List<int> scratch = new List<int>();
        // review L3: the silent wavers' scan reuses these (grown as needed, never shrunk)
        private static readonly List<Member> waverMembers = new List<Member>();
        private static readonly List<EntityAlive> waverNpcs = new List<EntityAlive>();
        private static float[] waverDist = new float[8];
        private static int[] waverBand = new int[8];
        private static bool[] waverOk = new bool[8], waverWatch = new bool[8];
        private static readonly System.Random rnd = new System.Random();
        private static float nextTick, nextWaverTick, nextIdleTick;
        private static int chatterAsked, talkRequests, talkRefused, salutesHeld;
        // review L2: each 0-XNPCCore call is turned off on its own, and only when it is missing (BridgeMissing)
        private static bool canPlayMissing, torchSafeMissing, lineReactionMissing;

        /// <summary>GameStarting (through ScGreetings.Reset): nothing carries into a new world.</summary>
        public static void Reset()
        {
            bodies.Clear();
            homecomings.Clear();
            pending.Clear();
            allClearAt.Clear();
            plays.Clear();
            refusals.Clear();
            requestLogged.Clear();
            idlePlaying.Clear();
            openTalks.Clear();
            waverMembers.Clear();
            waverNpcs.Clear();
            nextTick = nextWaverTick = nextIdleTick = 0f;
            chatterAsked = talkRequests = talkRefused = salutesHeld = 0;
            canPlayMissing = torchSafeMissing = lineReactionMissing = false;
        }

        /// <summary>A player left (ScGreetings.ForgetPlayer): their homecoming and open talk go with their tracker.</summary>
        internal static void ForgetPlayer(int entityId)
        {
            homecomings.Remove(entityId);
            openTalks.Remove(entityId);
        }

        // ------------------------------------------------------------------ open talks (server, review M2) ----

        /// <summary>ScTalkContext.OnTalkOpen (server): a remote player's client opened a talk with npcId within talking reach
        /// (a new Open replaces the player's last one: one talk at a time).</summary>
        internal static void NoteTalkOpen(EntityPlayer p, int npcId)
        {
            if (p == null || p is EntityPlayerLocal) return;
            OpenTalk t;
            if (!openTalks.TryGetValue(p.entityId, out t) || t.Npc != npcId)
            {
                if (openTalks.Count > 256) openTalks.Clear();
                openTalks[p.entityId] = t = new OpenTalk { Npc = npcId };
            }
            t.Seen = Time.time;
            t.ClosedAt = -1f;
        }

        /// <summary>ScTalkContext.OnTalkHeld (server): the heartbeat of a remote player's linked talk - only for the talk the
        /// record has (an older talk's last beats after a new Open are ignored).</summary>
        internal static void NoteTalkBeat(EntityPlayer p, int npcId)
        {
            OpenTalk t;
            if (p == null || !openTalks.TryGetValue(p.entityId, out t) || t.Npc != npcId) return;
            t.Seen = Time.time;
            t.Beats = true;
            t.ClosedAt = -1f;
        }

        /// <summary>ScTalkContext.OnTalkClosed (server): a remote player's client says its talk with npcId is over.</summary>
        internal static void NoteTalkClosed(EntityPlayer p, int npcId)
        {
            OpenTalk t;
            if (p != null && openTalks.TryGetValue(p.entityId, out t) && t.Npc == npcId && t.ClosedAt < 0f) t.ClosedAt = Time.time;
        }

        /// <summary>
        /// Review M2: why the sender has no talk with her open (null: open). The host's own: ScWork.TalkOpen on this machine's
        /// windows (its order answers come in the same frame). A remote one: the server's record (TalkStillOpen).
        /// </summary>
        private static string OpenTalkWhy(EntityPlayer sender, EntityAlive npc, float now)
        {
            if (sender is EntityPlayerLocal)
            {
                bool dialog;
                return ScWork.TalkOpen(npc, out dialog) ? null : "no talk with her is open";
            }
            OpenTalk t;
            bool has = openTalks.TryGetValue(sender.entityId, out t);
            return RemoteTalkWhy(has, has ? t.Npc : -1, npc.entityId, now, has ? t.Seen : 0f, has && t.Beats, has ? t.ClosedAt : -1f);
        }

        /// <summary>Review M2, the rule for a remote sender: their record (has: any; recordNpc: whom it is with) names her and
        /// is still open (TalkStillOpen). Null: open.</summary>
        internal static string RemoteTalkWhy(bool has, int recordNpc, int npcId, float now, float seen, bool beats, float closedAt)
        {
            if (!has || recordNpc != npcId) return "the talker has no talk with her open";
            return TalkStillOpen(now, seen, beats, closedAt) ? null : "the talker's talk with her is over";
        }

        /// <summary>ScGreetings tracks homecomings for the gestures too (its back lines' rule off or not).</summary>
        internal static bool TracksHome { get { return ScConfig.MemberGestures && ScConfig.GestureHomecoming; } }

        private static Body BodyOf(int entityId)
        {
            Body b;
            if (!bodies.TryGetValue(entityId, out b))
            {
                if (bodies.Count > 512) bodies.Clear();
                bodies[entityId] = b = new Body();
            }
            return b;
        }

        // ------------------------------------------------------------------ the tick (ScBarks.Tick, not while paused) ----

        public static void Tick()
        {
            if (!ScConfig.MemberGestures)
            {
                if (pending.Count > 0) pending.Clear();
                return;
            }
            float now = Time.time;
            if (now < nextTick) return;
            nextTick = now + 0.25f;
            try
            {
                if (!ScCommunity.IsHost || !ScRegistry.Loaded) return;
                World w = ScCommunity.World;
                if (w == null) return;
                StartDue(w, now);
                if (allClearAt.Count > 0) TickAllClear(w, now);
                if (ScConfig.GestureHomecoming && ScConfig.GestureSilentWavers > 0 && now >= nextWaverTick)
                {
                    nextWaverTick = now + WaverScanSeconds;
                    TickWavers(w, now);
                }
                if (ScConfig.GestureIdle && now >= nextIdleTick)
                {
                    nextIdleTick = now + 2f;
                    TickIdle(w, now);
                }
            }
            catch (Exception e)
            {
                ScLog.Once("gestures-tick", e);
            }
        }

        /// <summary>The queued gestures whose turn has come: checked again (a silent one: is she still free?), then
        /// started.</summary>
        private static void StartDue(World w, float now)
        {
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                Pending p = pending[i];
                if (now < p.At) continue;
                pending.RemoveAt(i);
                EntityAlive npc = w.GetEntity(p.Npc) as EntityAlive;
                if (npc == null || npc.IsDead()) { Refused(p.Pool, null, "gone"); continue; }
                Member m = p.Member >= 0 ? ScRegistry.GetMember(p.Member) : null;
                string why;
                bool watch;
                using (m != null ? ScRegistry.Use(m) : default(ScScope)) why = FreeWhy(m, npc, p.Pool, p.Voiced, out watch);
                if (why != null) { Refused(p.Pool, npc, why); continue; }
                EntityPlayer player = p.Player >= 0 ? w.GetEntity(p.Player) as EntityPlayer : null;
                float dist = player != null ? Vector3.Distance(player.position, npc.position) : -1f;
                Start(npc, p.Pool, p.Band, p.Clips, dist, p.Voiced, p.Note, out why);
            }
        }

        /// <summary>Queues one gesture: she turns to the player first (face) and it starts FaceSeconds later (delay).</summary>
        private static void Queue(EntityAlive npc, Member m, EntityPlayer player, int pool, int band, string[] clips, bool voiced, bool face,
                                  float delay, string note)
        {
            if (face && player != null) ScBarks.Face(npc, player);
            pending.Add(new Pending
            {
                Npc = npc.entityId, Member = m != null ? m.Id : -1, Player = player != null ? player.entityId : -1, Pool = pool, Band = band,
                Clips = clips, At = Time.time + delay, Voiced = voiced, Note = note
            });
        }

        /// <summary>
        /// Round TG1 (ScGoodbyes, server): a goodbye's gesture on her for the player who closed the talk - she turns to him and it
        /// starts after delay, checked again then (FreeWhy's goodbye rules: a talk's own holds never make her busy). Nothing
        /// with MemberGestures off.
        /// </summary>
        internal static void QueueGoodbye(EntityAlive npc, EntityPlayer player, string[] clips, float delay, string note)
        {
            if (!ScConfig.MemberGestures || npc == null || clips == null || clips.Length == 0 || !ScCommunity.IsHost) return;
            try
            {
                Member m = ScRegistry.Loaded ? ScRegistry.GetMember(npc.entityId) : null;
                Queue(npc, m, player, PoolGoodbye, m != null ? BandOf(m) : BandSteady, clips, true, true, delay, note);
            }
            catch (Exception e)
            {
                ScLog.Once("gestures-goodbye", e);
            }
        }

        /// <summary>
        /// Round TG1 (ScTour, server): one of these clips on her now, for forSeconds (a looping clip; below 0: its own length) -
        /// FreeWhy's tour rules (her tour, her leader and her own line never make her busy), the torch filter, never over a
        /// clip already on her, never retried. seconds: how long it plays. False (why) when nothing started.
        /// </summary>
        internal static bool PlayNow(EntityAlive npc, int pool, string[] clips, float forSeconds, string note, out float seconds, out string why)
        {
            seconds = 0f;
            why = null;
            if (!ScConfig.MemberGestures) { why = "MemberGestures is off"; return false; }
            if (npc == null || !ScCommunity.IsHost) { why = "not the server"; return false; }
            try
            {
                Member m = ScRegistry.Loaded ? ScRegistry.GetMember(npc.entityId) : null;
                bool watch;
                why = FreeWhy(m, npc, pool, true, out watch);
                if (why != null) { Refused(pool, npc, why); return false; }
                if (!Start(npc, pool, BandSteady, clips, -1f, true, note, out why, forSeconds)) return false;
                Body b = BodyOf(npc.entityId);
                seconds = Math.Max(0.5f, b.PlayingUntil - Time.time);
                return true;
            }
            catch (Exception e)
            {
                ScLog.Once("gestures-playnow", e);
                why = e.GetType().Name;
                return false;
            }
        }

        // ------------------------------------------------------------------ playing one ----

        /// <summary>
        /// Starts one clip of the pool on her: the torch filter, the clips 0-XNPCCore can resolve for her body, not her last one,
        /// then ScTraining.PlayClip (refused when a clip is on her: never stopped, never retried). True when it started.
        /// </summary>
        private static bool Start(EntityAlive npc, int pool, int band, string[] clips, float dist, bool voiced, string note, out string why,
                                  float forSeconds = -1f)
        {
            why = null;
            bool torch = HoldsTorch(npc);
            string[] list = TorchPick(clips, pool, torch, TorchSafe);
            list = Playable(npc, list);
            if (list.Length == 0)
            {
                why = clips == null || clips.Length == 0 ? "nothing in the " + BandWord(band) + " pool"
                    : torch ? "no torch-safe clip while she holds a torch" : "no clip 0-XNPCCore can play on her";
                Refused(pool, npc, why);
                return false;
            }
            Body b = BodyOf(npc.entityId);
            string clip = Pick(list, b.LastClip, rnd.NextDouble());
            float secs;
            if (!ScTraining.PlayClip(npc, clip, out secs, out why, forSeconds))      // round TG1: forSeconds (a looping clip, the tour's)
            {
                Refused(pool, npc, "0-XNPCCore refused " + clip + ": " + why);
                return false;
            }
            float now = Time.time;
            b.LastClip = clip;
            b.LastGesture = now;
            b.PlayingUntil = now + Math.Max(1f, secs);
            b.PlayingPool = pool;
            Count(plays, PoolNames[pool] + "/" + BandWord(band));
            ScLog.Verbose("gestures: " + Who(npc) + " " + clip + " (" + PoolNames[pool] + ", " + BandWord(band) + MoodText(npc)
                          + (dist >= 0f ? ", " + dist.ToString("0.0", CultureInfo.InvariantCulture) + " m" : "") + ", " + (voiced ? "voiced" : "silent")
                          + (torch ? ", torch" : "") + (string.IsNullOrEmpty(note) ? "" : ", " + note) + ")");
            return true;
        }

        private static string[] Playable(EntityAlive npc, string[] clips)
        {
            if (clips.Length == 0 || canPlayMissing) return clips;
            var list = new List<string>(clips.Length);
            try
            {
                foreach (string id in clips) if (CanPlayCore(npc, id)) list.Add(id);
            }
            catch (Exception e)
            {
                // PlayClip's own refusal still guards each start: this one goes unchecked
                if (BridgeMissing(e))
                {
                    canPlayMissing = true;     // an older or changed 0-XNPCCore
                    ScLog.Warn("gestures: 0-XNPCCore's SdcsAnimBridgeHandlers.AnyWeaponSdcsAnimCanPlay is missing - clips are not pre-checked: " + e.Message);
                }
                else ScLog.Once("gestures-canplay", e);
                return clips;
            }
            return list.ToArray();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool CanPlayCore(EntityAlive npc, string id)
        {
            return SdcsAnimBridgeHandlers.AnyWeaponSdcsAnimCanPlay(npc, id);
        }

        private static bool TorchSafe(string id)
        {
            if (torchSafeMissing) return false;
            try { return TorchSafeCore(id); }
            catch (Exception e)
            {
                if (BridgeMissing(e))
                {
                    torchSafeMissing = true;
                    ScLog.Warn("gestures: 0-XNPCCore's SdcsAnimClipSource.Row is missing - no gesture with a torch in hand: " + e.Message);
                }
                else ScLog.Once("gestures-torchsafe", e);
                return false;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool TorchSafeCore(string id)
        {
            SdcsAnimClipRow row = SdcsAnimClipSource.Row(id);
            return row != null && row.TorchSafe;
        }

        /// <summary>0-XNPCCore's torch test (SdcsEmoteReactions.HoldsTorch): its torch in her right hand or its left-hand
        /// prop.</summary>
        internal static bool HoldsTorch(EntityAlive npc)
        {
            return npc != null && npc.Buffs != null && (npc.Buffs.GetCustomVar("SdcsTorchHeld") > 0f || npc.Buffs.GetCustomVar("SdcsTorchLeft") > 0f);
        }

        // ------------------------------------------------------------------ is she free ----

        /// <summary>
        /// Why she may not gesture now (null: free). m: her member record (null: an enclave's or a band's person). A member on
        /// watch is free for a greeting from her post (watch). The talk pools leave out what the talk itself makes her (its
        /// hold, following, Voice Control's chat) and her voice (the talker's machine checked it). voiced: her greeting line is
        /// the voice playing.
        /// </summary>
        internal static string FreeWhy(Member m, EntityAlive npc, int pool, bool voiced, out bool watch)
        {
            watch = false;
            if (npc == null || npc.IsDead()) return "gone";
            // round TG1: the base tour and a goodbye as the talk pools - what the tour or the talk makes her (following her leader,
            // a talk's hold) never makes her busy; her own line is the voice playing
            bool talk = TalkPool(pool) || pool == PoolTour || pool == PoolGoodbye || pool == PoolEvent;
            string why;
            if (talk)
            {
                why = ScBaseAttack.Open ? "a base attack" : ScSocial.BodyWhy(npc, false, true);
            }
            else if (m != null && m.Status == MemberStatus.Resident && ScWatch.OnWatch(m))
            {
                watch = true;
                if (!GreetingPool(pool)) return "on watch";
                why = ScMissing.IsMissing(m) ? "missing" : ScBaseAttack.Open ? "a base attack" : ScSocial.BodyWhy(npc);
            }
            else why = m != null ? ScSocial.MemberWhy(m, npc) : ScSocial.BodyWhy(npc);
            if (why != null) return why;
            if (npc.AttachedToEntity != null) return "seated";
            if (ScOwnClips.Probing(npc)) return "a clip is playing on her";
            if (npc.IsCrouching || (npc.Buffs != null && npc.Buffs.GetCustomVar("CrouchOverride") > 0f)) return "crouched";
            if (!talk)
            {
                if (ScSocial.InExchange(npc) || ScSocial.Holds(npc)) return "in small talk";
                if (ScSocial.Gathering(npc)) return "at the campfire";
                if (!voiced && ScVoice.Busy(npc)) return "her voice line is playing";
            }
            if (npc.moveHelper != null && npc.moveHelper.IsActive && !((GreetingPool(pool) || talk) && ScRelax.IsRelaxed(npc))) return "walking";
            return null;
        }

        /// <summary>Her gesture band (GestureBandOf with her record's GreetBand, mood and community morale).</summary>
        internal static int BandOf(Member m)
        {
            if (m == null) return BandSteady;
            return GestureBandOf(ScMorale.GreetBand(m), m.Mood, ScMorale.CommunityMoraleOf(m), ScConfig.GreetBandByCommunity, ScConfig.HighMoraleThreshold);
        }

        // ------------------------------------------------------------------ greetings (ScGreetings.Greet, server) ----

        /// <summary>
        /// ScGreetings.Greet said a greeting from her to lp (server). rel: ScGreetings.Relation's word; lineBand: the band her
        /// line came from (ScMorale.GreetBand, -1 for anyone else). An enclave's people go by their standing toward lp's
        /// community (ScGreetings.StandingOf, read here, inside the try).
        /// </summary>
        internal static void OnGreeted(EntityAlive npc, EntityPlayer lp, string rel, int lineBand)
        {
            if (!ScConfig.MemberGestures || npc == null || lp == null || !ScCommunity.IsHost) return;
            try
            {
                float now = Time.time;
                Body b = BodyOf(npc.entityId);
                if (rel == "member")
                {
                    Member m = ScRegistry.GetMember(npc.entityId);
                    if (m == null) return;
                    int band = lineBand >= 0
                        ? GestureBandOf(lineBand, m.Mood, ScMorale.CommunityMoraleOf(m), ScConfig.GreetBandByCommunity, ScConfig.HighMoraleThreshold)
                        : BandOf(m);
                    int returnNo;
                    bool watch = ScWatch.OnWatch(m);
                    if (ScConfig.GestureHomecoming && ScGreetings.Homecoming(lp, out returnNo))
                    {
                        Homecoming h = HomecomingOf(lp, returnNo, now);
                        if (h.GreetedAt < 0f) h.GreetedAt = now;          // review L4: the silent wavers may follow it now
                        if (h.Done.Contains(m.Id)) return;                 // once per homecoming (she waved silently already)
                        h.Done.Add(m.Id);
                        h.NextWaverAt = Math.Max(h.NextWaverAt, now + WaverGapSeconds);
                        bool cheer = band == BandThriving && rnd.NextDouble() < ScConfig.GestureCheerChance;
                        int pool = watch ? PoolWatch : PoolHomecoming;
                        Queue(npc, m, lp, pool, band, Clips(pool, band, cheer, false, false), true, false, 0.4f, "greeting " + Name(lp) + (cheer ? ", cheer" : ""));
                        return;
                    }
                    if (!GapPassed(b.LastGesture, now, GreetGapSeconds) || rnd.NextDouble() >= ScConfig.GestureGreetChance) return;
                    int p2 = watch ? PoolWatch : PoolGreet;
                    Queue(npc, m, lp, p2, band, Clips(p2, band, false, false, false), true, false, 0.4f, "greeting " + Name(lp));
                    return;
                }
                string standing = rel == "enclave" ? ScGreetings.StandingOf(npc, lp) : null;
                int pool2 = rel == "enclave" ? (standing == "allied" || standing == "friendly" ? PoolFriendly : standing == "neutral" ? PoolNeutral : -1)
                          : rel == ScGreetings.BandRel ? PoolFriendly : -1;
                if (pool2 < 0) return;                                     // strangers, recruits, visitors, followers: none
                if (!GapPassed(b.LastGesture, now, GreetGapSeconds) || rnd.NextDouble() >= ScConfig.GestureGreetChance) return;
                Queue(npc, null, lp, pool2, BandSteady, Clips(pool2, BandSteady, false, false, false), true, false, 0.4f,
                      rel + (standing != null ? " (" + standing + ")" : "") + " greeting " + Name(lp));
            }
            catch (Exception e)
            {
                ScLog.Once("gestures-greeted", e);
            }
        }

        /// <summary>This player's homecoming record, a new one when ScGreetings' tracker saw a new return (returnNo), first seen
        /// now.</summary>
        private static Homecoming HomecomingOf(EntityPlayer p, int returnNo, float now)
        {
            Homecoming h;
            if (!homecomings.TryGetValue(p.entityId, out h) || h.ReturnNo != returnNo)
            {
                homecomings[p.entityId] = h = new Homecoming { ReturnNo = returnNo, OpenedAt = now };
                ScLog.Verbose("gestures: " + Name(p) + " came home - a greeting gesture and up to " + ScConfig.GestureSilentWavers + " silent waver(s)");
            }
            return h;
        }

        /// <summary>
        /// The silent wavers, every WaverScanSeconds: for each player whose homecoming is open, once its voiced greeting was
        /// said (or WaverWaitSeconds after it was first seen with none: WaversMayStart), the next free resident of their
        /// community within GestureWaverRange who can see them (nearest first, never Breaking), one every WaverGapSeconds, up
        /// to GestureSilentWavers, each once per homecoming and once per GreetGapSeconds. A member's refusal is counted once
        /// per homecoming.
        /// </summary>
        private static void TickWavers(World w, float now)
        {
            List<EntityPlayer> all = ScPlayers.All;
            float range = ScConfig.GestureWaverRange;
            for (int i = 0; i < all.Count; i++)
            {
                EntityPlayer p = all[i];
                int returnNo;
                if (p == null || p.IsDead() || !ScGreetings.Homecoming(p, out returnNo)) continue;
                Homecoming h = HomecomingOf(p, returnNo, now);
                if (h.Wavers >= ScConfig.GestureSilentWavers || !WaversMayStart(now, h.OpenedAt, h.GreetedAt, h.NextWaverAt, WaverWaitSeconds)) continue;
                waverMembers.Clear();
                waverNpcs.Clear();
                using (ScRegistry.Use(p))
                {
                    foreach (Member m in ScRegistry.Members.Values)
                    {
                        if (m.Status != MemberStatus.Resident || h.Done.Contains(m.Id)) continue;
                        EntityAlive npc = ScCommunity.FindNpc(m.Id);
                        if (npc == null || (npc.position - p.position).sqrMagnitude > range * range) continue;
                        waverMembers.Add(m);
                        waverNpcs.Add(npc);
                    }
                    int n = waverMembers.Count;
                    if (n == 0) continue;
                    if (waverDist.Length < n)
                    {
                        int size = Math.Max(n, waverDist.Length * 2);
                        waverDist = new float[size];
                        waverBand = new int[size];
                        waverOk = new bool[size];
                        waverWatch = new bool[size];
                    }
                    for (int k = 0; k < n; k++)
                    {
                        waverOk[k] = waverWatch[k] = false;
                        waverDist[k] = Vector3.Distance(waverNpcs[k].position, p.position);
                        waverBand[k] = BandOf(waverMembers[k]);
                        if (waverBand[k] == BandBreaking) continue;            // never a silent wave: not counted as a refusal
                        if (!GapPassed(BodyOf(waverNpcs[k].entityId).LastGesture, now, GreetGapSeconds)) continue;
                        string why = FreeWhy(waverMembers[k], waverNpcs[k], PoolWaver, false, out waverWatch[k]);
                        if (why != null)
                        {
                            if (h.RefusedOnce.Add(waverMembers[k].Id)) Refused(PoolWaver, waverNpcs[k], why);
                            continue;
                        }
                        waverOk[k] = true;
                    }
                    // the line of sight last, nearest first
                    int pick;
                    while ((pick = PickWaver(waverDist, waverBand, waverOk, n, range, h.Wavers, ScConfig.GestureSilentWavers)) >= 0)
                    {
                        if (ScGreetings.Sees(w, p, waverNpcs[pick])) break;
                        waverOk[pick] = false;
                    }
                    if (pick < 0) continue;
                    Member wm = waverMembers[pick];
                    EntityAlive wn = waverNpcs[pick];
                    h.Done.Add(wm.Id);
                    h.Wavers++;
                    h.NextWaverAt = now + WaverGapSeconds;
                    int pool = waverWatch[pick] ? PoolWatch : PoolWaver;
                    Queue(wn, wm, p, pool, waverBand[pick], Clips(pool, waverBand[pick], false, false, false), false, true, FaceSeconds,
                          "silent waver " + h.Wavers + " of " + ScConfig.GestureSilentWavers + " for " + Name(p)
                          + (h.GreetedAt < 0f ? ", no greeting said" : ""));
                }
            }
            waverMembers.Clear();
            waverNpcs.Clear();
        }

        // ------------------------------------------------------------------ the talk window ----

        /// <summary>
        /// XUiC_ScDialogLine, the talker's machine: a new statement in a talk with her. first: the talk's first statement (her
        /// opener); silent: shown again unvoiced (a quick re-talk) - no opener gesture then.
        /// </summary>
        internal static void OnTalkStatement(EntityAlive npc, BaseStatement st, bool first, bool silent)
        {
            if (!ScConfig.MemberGestures || !ScConfig.GestureTalk || npc == null || st == null) return;
            try
            {
                int kind = StatementKind(st.ID, first);
                if (kind == 0 || (kind == TalkOpener && silent)) return;
                AskTalk(npc, kind);
            }
            catch (Exception e)
            {
                ScLog.Once("gestures-talk-line", e);
            }
        }

        /// <summary>DialogOps' order answers (follow, go home, head home, a run), the talker's machine: she agrees or
        /// refuses.</summary>
        internal static void OnTalkReply(EntityAlive npc, ScActionReply r)
        {
            if (!ScConfig.MemberGestures || !ScConfig.GestureTalk || npc == null || r == null) return;
            try
            {
                int kind = ReplyKind(r.Ok, r.Message, r.HasHint(HintNotHers));
                if (kind != 0) AskTalk(npc, kind);
            }
            catch (Exception e)
            {
                ScLog.Once("gestures-talk-reply", e);
            }
        }

        /// <summary>The talker's machine: asks the server (the host: itself) for a talk gesture on one of this player's
        /// members.</summary>
        private static void AskTalk(EntityAlive npc, int kind)
        {
            EntityPlayer me = ScCommunity.LocalPlayer;
            Member m = ScRegistry.Ready ? ScRegistry.GetMember(npc.entityId) : null;
            if (me == null || m == null || ScGates.IsForeignMember(npc, me)) return;
            Body b = BodyOf(npc.entityId);
            float now = Time.time;
            int pool = PoolOfTalk(kind);
            if (!GapPassed(b.TalkAsked, now, ScConfig.GestureTalkGapSeconds)) { Refused(pool, npc, "within the talk gap (" + ScConfig.GestureTalkGapSeconds + " s)"); return; }
            if (ScVoice.VcSpeaksOwn(npc)) { Refused(pool, npc, "Voice Control is saying something of its own on her"); return; }
            b.TalkAsked = now;
            ScActions.Request(Op, r =>
            {
                if (r != null && !r.Ok && !string.IsNullOrEmpty(r.Message)) ScLog.Verbose("gestures: the " + PoolNames[pool] + " gesture on " + Who(npc) + " was refused: " + r.Message);
            }, m.Id, kind);
        }

        /// <summary>
        /// Round GS1, server (any player, the host's own through ScActions.Request): a talk gesture on one of the sender's
        /// community's members (ints: member id, kind). Checked: the kind, her record and body; a remote sender within talking
        /// reach; the sender's talk with her open (OpenTalkWhy: the host's own windows, or the server's record of a remote
        /// talker's Open, heartbeats and close); nothing linking her to another player (LinkWhy: her hold or work shift, her
        /// Leader, her Owner); the gap; she is free (the talk's own holds aside). The pool is her band's. Done or refused with
        /// no words (the talker shows nothing either way).
        /// </summary>
        [ScAction(Op, ScActionAccess.Community, Quiet = true)]
        private static void TalkGestureOp(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            talkRequests++;
            string why = TalkOnServer(sender, ScGates.OwnMember(args.Int(0, -1)), args.Int(1, 0));
            if (why == null) { reply.Done(); return; }
            talkRefused++;
            reply.Fail("");
            if (!(sender is EntityPlayerLocal))
            {
                // a client's request refused: one line a minute per sender and member
                string key = (sender != null ? sender.entityId : -1) + "/" + args.Int(0, -1);
                float at;
                float now = Time.time;
                if (!requestLogged.TryGetValue(key, out at) || now - at >= 60f)
                {
                    if (requestLogged.Count > 256) requestLogged.Clear();
                    requestLogged[key] = now;
                    ScLog.Out("gestures: refused " + (sender != null ? sender.PlayerDisplayName : "?") + "'s talk gesture (kind " + args.Int(1, 0) + ") on member "
                              + args.Int(0, -1) + ": " + why);
                }
            }
        }

        private static string TalkOnServer(EntityPlayer sender, Member m, int kind)
        {
            if (!ScConfig.MemberGestures || !ScConfig.GestureTalk) return "talk gestures are off";
            int pool = PoolOfTalk(kind);
            if (pool < 0) return "an unknown kind";
            if (m == null) return "not a member of the sender's community";
            EntityAlive npc = ScCommunity.FindNpc(m.Id);
            if (npc == null) return "her body is not here";
            if (sender == null) return "no sender";
            if (!(sender is EntityPlayerLocal) && (npc.position - sender.position).sqrMagnitude > ScTalkContext.TalkRange * ScTalkContext.TalkRange)
                return "the talker is out of talking reach";
            float now = Time.time;
            string open = OpenTalkWhy(sender, npc, now);
            if (open != null) return open;
            string link = npc.Buffs == null ? "no buffs"
                : LinkWhy(ScWork.ShiftOwnerOf(m.Id), (int)npc.Buffs.GetCustomVar("Leader"), (int)npc.Buffs.GetCustomVar("Owner"), sender.entityId);
            if (link != null) return link;
            Body b = BodyOf(npc.entityId);
            if (!GapPassed(b.TalkLast, now, ScConfig.GestureTalkGapSeconds)) return Refused(pool, npc, "within the talk gap");
            bool watch;
            string why = FreeWhy(m, npc, pool, true, out watch);
            if (why != null) return Refused(pool, npc, why);
            int band = BandOf(m);
            if (!Start(npc, pool, band, Clips(pool, band, false, false, false), Vector3.Distance(npc.position, sender.position), true,
                       "talk with " + Name(sender), out why)) return why;
            b.TalkLast = now;
            return null;
        }

        // ------------------------------------------------------------------ chatter (ScGreetings.Chatter, server) ----

        /// <summary>
        /// A resident said an ordinary chatter line: 0-XNPCCore's talk gesture on her (its line reaction, as small talk) when
        /// she is free (review M1: FreeWhy's rules for the chatter pool, voiced - a watch, a work shift, a gym, range or
        /// latrine session, walking, a clip on her refuse it and are counted; 0-XNPCCore's own Talk reaction checks less).
        /// </summary>
        internal static void OnChatter(EntityAlive npc)
        {
            if (!ScConfig.MemberGestures || !ScConfig.GestureChatter || npc == null || lineReactionMissing) return;
            string why;
            try
            {
                Member m = ScRegistry.Loaded ? ScRegistry.GetMember(npc.entityId) : null;
                bool watch;
                using (m != null ? ScRegistry.Use(m) : default(ScScope)) why = FreeWhy(m, npc, PoolChatter, true, out watch);
            }
            catch (Exception e)
            {
                ScLog.Once("gestures-chatter-free", e);
                return;
            }
            if (why != null) { Refused(PoolChatter, npc, why); return; }
            try
            {
                LineReactionCore(npc, "smalltalk.open");
                chatterAsked++;
                ScLog.Verbose("gestures: " + Who(npc) + " chatter - 0-XNPCCore's talk gesture asked (smalltalk.open)");
            }
            catch (Exception e)
            {
                if (BridgeMissing(e))
                {
                    lineReactionMissing = true;
                    ScLog.Warn("gestures: 0-XNPCCore's line reaction (SdcsAnimBridgeHandlers.AnyWeaponSdcsAnimLineReaction) is missing - no chatter gesture: " + e.Message);
                }
                else ScLog.Once("gestures-chatter", e);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void LineReactionCore(EntityAlive npc, string lineId)
        {
            SdcsAnimBridgeHandlers.AnyWeaponSdcsAnimLineReaction(npc, lineId);
        }

        // ------------------------------------------------------------------ idle moments (server) ----

        /// <summary>
        /// Every 2 s: each resident's stillness and next moment; a due one plays when she has stood still IdleStillSeconds, a
        /// player is within GestureIdleRange and her community has fewer than GestureIdleMaxAtOnce playing. A busy or refused
        /// moment is skipped (the next one is GestureIdleMinSeconds-GestureIdleMaxSeconds on).
        /// </summary>
        private static void TickIdle(World w, float now)
        {
            idlePlaying.Clear();
            foreach (KeyValuePair<int, Body> kv in bodies)
                if (kv.Value.PlayingPool == PoolIdle && kv.Value.PlayingUntil > now && kv.Value.Community >= 0)
                {
                    int c;
                    idlePlaying.TryGetValue(kv.Value.Community, out c);
                    idlePlaying[kv.Value.Community] = c + 1;
                }
            bool night = !w.IsDaytime();
            float min = ScConfig.GestureIdleMinSeconds, max = ScConfig.GestureIdleMaxSeconds;
            foreach (Member m in ScCommunities.AllMembers())
            {
                if (m.Status != MemberStatus.Resident) continue;
                EntityAlive npc = ScCommunity.FindNpc(m.Id);
                if (npc == null || npc.IsDead()) continue;
                Body b = BodyOf(npc.entityId);
                b.Community = m.CommunityId;
                if (b.StillSince < 0f || (npc.position - b.StillAt).sqrMagnitude > IdleStillMeters * IdleStillMeters)
                {
                    b.StillAt = npc.position;
                    b.StillSince = now;
                }
                if (b.IdleDue < 0f) b.IdleDue = now + NextIdleIn(rnd.NextDouble(), min, max);
                int playing;
                idlePlaying.TryGetValue(m.CommunityId, out playing);
                if (IdleWhy(now, b.IdleDue, b.StillSince, IdleStillSeconds, PlayerNear(npc.position, ScConfig.GestureIdleRange), playing,
                            ScConfig.GestureIdleMaxAtOnce) != null) continue;
                b.IdleDue = now + NextIdleIn(rnd.NextDouble(), min, max);       // played or skipped, the next one is later
                string why;
                bool watch;
                int band;
                using (ScRegistry.Use(m))
                {
                    why = FreeWhy(m, npc, PoolIdle, false, out watch);
                    band = BandOf(m);
                }
                if (why != null) { Refused(PoolIdle, npc, why); continue; }
                if (Start(npc, PoolIdle, band, Clips(PoolIdle, band, false, night, !npc.IsMale), -1f, false, night ? "night" : null, out why))
                    idlePlaying[m.CommunityId] = playing + 1;
            }
        }

        private static bool PlayerNear(Vector3 at, float range)
        {
            List<EntityPlayer> all = ScPlayers.All;
            float r2 = range * range;
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null && !all[i].IsDead() && (all[i].position - at).sqrMagnitude <= r2) return true;
            return false;
        }

        // ------------------------------------------------------------------ the all clear (ScBaseAttack.Held, server) ----

        /// <summary>A base attack was held with no stragglers let go (the guard's all clear): the reactions come
        /// AllClearDelaySeconds later.</summary>
        internal static void OnAllClear(int communityId)
        {
            if (!ScConfig.MemberGestures || !ScConfig.GestureAllClear || ScConfig.GestureAllClearCount <= 0) return;
            allClearAt[communityId] = Time.time + AllClearDelaySeconds;
            ScLog.Verbose("gestures: community " + communityId + " held its base - up to " + ScConfig.GestureAllClearCount + " resident(s) react in "
                          + AllClearDelaySeconds + " s");
        }

        private static void TickAllClear(World w, float now)
        {
            scratch.Clear();
            foreach (KeyValuePair<int, float> kv in allClearAt) if (now >= kv.Value) scratch.Add(kv.Key);
            foreach (int cid in scratch)
            {
                allClearAt.Remove(cid);
                using (ScRegistry.Use(cid)) AllClear(now);
            }
        }

        /// <summary>Up to GestureAllClearCount free residents within GestureAllClearRange of a player, nearest first; Breaking
        /// ones do nothing.</summary>
        private static void AllClear(float now)
        {
            float r2 = ScConfig.GestureAllClearRange * ScConfig.GestureAllClearRange;
            List<EntityPlayer> players = ScPlayers.All;
            var picks = new List<KeyValuePair<float, Member>>();
            foreach (Member m in ScRegistry.Members.Values)
            {
                if (m.Status != MemberStatus.Resident) continue;
                EntityAlive npc = ScCommunity.FindNpc(m.Id);
                if (npc == null) continue;
                float best = float.MaxValue;
                for (int i = 0; i < players.Count; i++)
                    if (players[i] != null && !players[i].IsDead()) best = Math.Min(best, (players[i].position - npc.position).sqrMagnitude);
                if (best <= r2) picks.Add(new KeyValuePair<float, Member>(best, m));
            }
            picks.Sort((a, b) => a.Key.CompareTo(b.Key));
            int queued = 0;
            foreach (KeyValuePair<float, Member> kv in picks)
            {
                if (queued >= ScConfig.GestureAllClearCount) break;
                Member m = kv.Value;
                EntityAlive npc = ScCommunity.FindNpc(m.Id);
                int band = BandOf(m);
                if (band == BandBreaking) continue;
                bool watch;
                string why = FreeWhy(m, npc, PoolAllClear, false, out watch);
                if (why != null) { Refused(PoolAllClear, npc, why); continue; }
                EntityPlayer near = Nearest(players, npc.position);
                Queue(npc, m, near, PoolAllClear, band, Clips(PoolAllClear, band, false, false, false), false, true,
                      FaceSeconds + queued * AllClearStaggerSeconds, "the all clear");
                queued++;
            }
        }

        private static EntityPlayer Nearest(List<EntityPlayer> players, Vector3 at)
        {
            EntityPlayer best = null;
            float bd = float.MaxValue;
            for (int i = 0; i < players.Count; i++)
            {
                EntityPlayer p = players[i];
                if (p == null || p.IsDead()) continue;
                float d = (p.position - at).sqrMagnitude;
                if (d < bd) { bd = d; best = p; }
            }
            return best;
        }

        // ------------------------------------------------------------------ counters and logs ----

        private static void Count(Dictionary<string, int> d, string key)
        {
            int n;
            d.TryGetValue(key, out n);
            if (n == 0 && d.Count > 200) return;
            d[key] = n + 1;
        }

        /// <summary>A refusal: counted by pool and reason, and one line a minute per body (DebugLogging). Returns why.</summary>
        private static string Refused(int pool, EntityAlive npc, string why)
        {
            Count(refusals, (pool >= 0 && pool < PoolCount ? PoolNames[pool] : "?") + ": " + why);
            if (npc != null && ScConfig.Verbose)
            {
                Body b = BodyOf(npc.entityId);
                float now = Time.time;
                if (now - b.WhyLogged >= 60f)
                {
                    b.WhyLogged = now;
                    ScLog.Verbose("gestures: " + Who(npc) + " - no " + (pool >= 0 && pool < PoolCount ? PoolNames[pool] : "?") + " gesture: " + why);
                }
            }
            return why;
        }

        private static string Who(EntityAlive npc)
        {
            return npc != null ? ScCommunity.DisplayName(npc) + " (" + npc.entityId + ")" : "?";
        }

        private static string Name(EntityPlayer p)
        {
            return p == null ? "?" : p is EntityPlayerLocal ? "you" : p.PlayerDisplayName;
        }

        private static string MoodText(EntityAlive npc)
        {
            Member m = npc != null && ScRegistry.Ready ? ScRegistry.GetMember(npc.entityId) : null;
            if (m == null) return "";
            return ", mood " + m.Mood + ", morale " + ScMorale.CommunityMoraleOf(m);
        }

        // ------------------------------------------------------------------ 0-XNPCCore's hire salute (Patch_NoTalkSalute) ----

        /// <summary>
        /// SdcsEmoteReactions.Try(EntityAlive, SdcsEmoteReaction, out bool) - internal static class, private static method
        /// (0-XNPCCore 3.4.05+); null when it is not there. A missing type (SaluteTargetCore names three of 0-XNPCCore's) is
        /// caught here, so it never escapes Prepare or ModApi.ExpectedTargets (as ModApi's AddBooks).
        /// </summary>
        public static MethodBase SaluteTarget()
        {
            try { return SaluteTargetCore(); }
            catch (Exception e)
            {
                ScLog.Once("gestures-salute-target", e);
                return null;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static MethodBase SaluteTargetCore()
        {
            Type t = typeof(AvatarSdcsNpcController).Assembly.GetType("SdcsEmoteReactions", false);
            MethodInfo m = t != null
                ? HarmonyLib.AccessTools.DeclaredMethod(t, "Try", new[] { typeof(EntityAlive), typeof(SdcsEmoteReaction), typeof(bool).MakeByRefType() })
                : null;
            return m != null && m.IsStatic && m.ReturnType == typeof(SdcsReactionVerdict) ? m : null;
        }

        /// <summary>
        /// Round GS1: 0-XNPCCore salutes when a body becomes "hired or owned" (its Leader or Owner cvar: SdcsHireWatch, the Hire
        /// reaction, chance 1, no cooldown, within 3 s). SC's talk hold (ScWork.StartTalk) sets Owner to the talker, so every
        /// resident saluted at the start of every talk. Her Hire reaction is answered Off while she is in a talk hold (the
        /// pending salute is then dropped: SdcsEmoteReactionRules.HireSaluteTried). Followers and work shifts keep it.
        /// </summary>
        [HarmonyLib.HarmonyPatch]
        public static class Patch_NoTalkSalute
        {
            [HarmonyLib.HarmonyPrepare]
            public static bool Prepare()
            {
                if (SaluteTarget() != null) return true;
                ScLog.Err("gestures: 0-XNPCCore's SdcsEmoteReactions.Try(EntityAlive, SdcsEmoteReaction, out bool) was not found (0-XNPCCore update?)"
                          + " - a member still salutes when a talk with her starts");
                return false;
            }

            [HarmonyLib.HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return SaluteTarget(); }

            [HarmonyLib.HarmonyPrefix]
            public static bool Prefix(EntityAlive __0, SdcsEmoteReaction __1, ref bool __2, ref SdcsReactionVerdict __result)
            {
                try
                {
                    if (__1 != SdcsEmoteReaction.Hire || __0 == null || !ScRegistry.Loaded) return true;
                    Member m = ScRegistry.GetMember(__0.entityId);
                    if (m == null || !ScWork.InTalk(m.Id)) return true;
                    __2 = false;
                    __result = SdcsReactionVerdict.Off;
                    salutesHeld++;
                    ScLog.Verbose("gestures: " + Who(__0) + " - 0-XNPCCore's hire salute kept off (a talk hold, not a hire)");
                    return false;
                }
                catch (Exception e)
                {
                    ScLog.Once("gestures-salute", e);
                    return true;
                }
            }
        }

        // ------------------------------------------------------------------ console ----

        /// <summary>
        /// sc gestures - the keys, plays by pool and band, refusals by reason, the idle moments now; sc gesture &lt;id|name&gt;
        /// &lt;clip&gt; - play one now (0-XNPCCore's refusal said); sc gesture why &lt;id|name&gt; - why she would not gesture
        /// now.
        /// </summary>
        public static void ConsoleCmd(List<string> p, Action<string> output)
        {
            ScConfig.EnsureParsed();
            World w = ScCommunity.World;
            if (w == null || !ScRegistry.Loaded) { output("[SC] no world, or the registry is not loaded (a client: the server's console)"); return; }
            string sub = p.Count > 0 ? p[0].ToLowerInvariant() : "gestures";
            if (sub == "gestures" || p.Count < 2)
            {
                Report(w, output);
                if (sub == "gesture") output("[SC] usage: sc gesture <id|name> <clip> | sc gesture why <id|name>");
                return;
            }
            bool why = p[1].Equals("why", StringComparison.OrdinalIgnoreCase);
            Member m = FindMember(why ? (p.Count > 2 ? p[2] : "") : p[1]);
            EntityAlive npc = m != null ? ScCommunity.FindNpc(m.Id) : null;
            if (m == null || npc == null) { output("[SC] no loaded member '" + (why ? (p.Count > 2 ? p[2] : "") : p[1]) + "' - sc gesture why <id|name> | sc gesture <id|name> <clip>"); return; }
            if (why)
            {
                using (ScRegistry.Use(m)) WhyLines(m, npc, output);
                return;
            }
            if (p.Count < 3) { output("[SC] usage: sc gesture <id|name> <clip> (a clip id of 0-XNPCCore's Config/SdcsAnimClips.xml)"); return; }
            float secs;
            string err;
            if (ScTraining.PlayClip(npc, p[2], out secs, out err))
            {
                Body b = BodyOf(npc.entityId);
                b.LastClip = p[2];
                b.LastGesture = Time.time;
                output("[SC] " + Who(npc) + " plays " + p[2] + " (" + secs.ToString("0.0", CultureInfo.InvariantCulture) + " s)");
            }
            else output("[SC] " + Who(npc) + " does not play " + p[2] + ": " + err);
        }

        private static void Report(World w, Action<string> output)
        {
            output("[SC] members gesture (round GS1): " + ScConfig.GesturesLine());
            output("[SC] played (pool/band): " + Join(plays) + "; chatter gestures asked of 0-XNPCCore: " + chatterAsked
                   + "; talk requests " + talkRequests + " (" + talkRefused + " refused); hire salutes kept off a talk hold: " + salutesHeld
                   + (canPlayMissing || torchSafeMissing || lineReactionMissing
                      ? "; 0-XNPCCore calls missing:" + (canPlayMissing ? " CanPlay" : "") + (torchSafeMissing ? " TorchSafe" : "")
                        + (lineReactionMissing ? " LineReaction" : "") : ""));
            output("[SC] refused (pool: why): " + Join(refusals));
            float now = Time.time;
            var sb = new StringBuilder();
            foreach (Member m in ScRegistry.Members.Values)
            {
                if (m.Status != MemberStatus.Resident) continue;
                EntityAlive npc = ScCommunity.FindNpc(m.Id);
                Body b;
                if (npc == null || !bodies.TryGetValue(npc.entityId, out b)) continue;
                if (sb.Length > 0) sb.Append("; ");
                sb.Append(m.Name).Append(' ').Append(BandWord(BandOf(m)))
                  .Append(b.PlayingUntil > now ? " playing " + b.LastClip : "")
                  .Append(b.IdleDue >= 0f ? ", idle in " + Math.Max(0f, b.IdleDue - now).ToString("0", CultureInfo.InvariantCulture) + " s" : "")
                  .Append(b.StillSince >= 0f ? ", still " + (now - b.StillSince).ToString("0", CultureInfo.InvariantCulture) + " s" : "");
            }
            output("[SC] residents: " + (sb.Length > 0 ? sb.ToString() : "none seen yet"));
            foreach (EntityPlayer pl in ScPlayers.All)
            {
                int returnNo;
                bool open = ScGreetings.Homecoming(pl, out returnNo);
                Homecoming h;
                if (!homecomings.TryGetValue(pl.entityId, out h) || h.ReturnNo != returnNo) h = null;
                output("[SC] " + pl.PlayerDisplayName + ": homecoming " + (open ? "OPEN" : "closed") + (h != null && open ? " - " + h.Done.Count
                       + " gestured, " + h.Wavers + " silent waver(s)" : "") + " (sc voice hello back on: open one now)");
            }
        }

        private static void WhyLines(Member m, EntityAlive npc, Action<string> output)
        {
            float now = Time.time;
            Body b = BodyOf(npc.entityId);
            bool watch;
            int band = BandOf(m);
            output("[SC] " + Who(npc) + ": band " + BandWord(band) + MoodText(npc) + (HoldsTorch(npc) ? ", a torch in hand" : "")
                   + (npc.IsMale ? ", male" : ", female") + ", " + (w0().IsDaytime() ? "day" : "night"));
            foreach (int pool in new[] { PoolWaver, PoolIdle, PoolOpener, PoolAllClear, PoolChatter })
            {
                string why = FreeWhy(m, npc, pool, pool == PoolChatter, out watch);
                output("[SC]   " + PoolNames[pool] + ": " + (why ?? "free") + (watch ? " (on watch: a nod from her post)" : "")
                       + (pool == PoolChatter ? " - 0-XNPCCore's own talk gesture"
                          : " - clips " + string.Join(",", Clips(pool, band, false, !w0().IsDaytime(), !npc.IsMale))));
            }
            int playing;
            idlePlaying.TryGetValue(m.CommunityId, out playing);
            string idle = IdleWhy(now, b.IdleDue, b.StillSince, IdleStillSeconds, PlayerNear(npc.position, ScConfig.GestureIdleRange), playing,
                                  ScConfig.GestureIdleMaxAtOnce);
            output("[SC]   idle moment: " + (idle ?? "due now") + (b.IdleDue >= 0f ? " (due in " + Math.Max(0f, b.IdleDue - now).ToString("0", CultureInfo.InvariantCulture)
                   + " s)" : "") + "; talk gap " + (GapPassed(b.TalkLast, now, ScConfig.GestureTalkGapSeconds) ? "passed" : "running")
                   + "; last gesture " + (b.LastGesture >= 0f ? (now - b.LastGesture).ToString("0", CultureInfo.InvariantCulture) + " s ago (" + b.LastClip + ")" : "never"));
        }

        private static World w0() { return ScCommunity.World; }

        private static string Join(Dictionary<string, int> d)
        {
            if (d.Count == 0) return "none";
            var keys = new List<string>(d.Keys);
            keys.Sort(StringComparer.Ordinal);
            var sb = new StringBuilder();
            foreach (string k in keys)
            {
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(k).Append(' ').Append(d[k]);
            }
            return sb.ToString();
        }

        private static Member FindMember(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            int id;
            if (int.TryParse(key, out id)) return ScRegistry.GetMember(id);
            foreach (Member m in ScRegistry.Members.Values)
                if (m.Name != null && m.Name.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0) return m;
            return null;
        }
    }
}
#endif
