using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round AS1 (2026-12-02): what one kind of weapon does at the range in an assigned session - the weapons it takes, the
    /// rounds of a string, which hit counts as on the target, and the step at the target after each string. Firearms
    /// (FirearmPractice) came first; round AR1 adds bows and crossbows (BowPractice: 10-arrow strings, the arrows collected at
    /// the target) as one more kind on the same string loop (ScTraining's range tick, ScRangePractice's bouts).
    /// </summary>
    public abstract class PracticeKind
    {
        /// <summary>Its word in the log.</summary>
        public abstract string Id { get; }

        /// <summary>Does this weapon (her pair's ranged weapon) practice as this kind?</summary>
        public abstract bool Fits(ItemClass weapon);

        /// <summary>The rounds of one string (the last string of an assignment may be smaller: ScTraining.StringSize).</summary>
        public abstract int StringRounds();

        /// <summary>Pure: a round that hit this block (and its multi-block parent) is on her target. The target's own cells by default.</summary>
        public virtual bool CountsHit(Vector3i hitBlock, Vector3i hitParent, Vector3i target)
        {
            return ScTraining.OnTarget(hitBlock, target) || hitParent == target;
        }

        /// <summary>At the target after a string: how long she looks at it before her emote.</summary>
        public virtual float LookSeconds { get { return 3f; } }

        /// <summary>
        /// At the target, each update while she looks (since: seconds since she got there): a kind's own work there (collecting
        /// arrows). True while it still works, which holds the look's end. Firearms have none.
        /// </summary>
        public virtual bool AtTarget(EntityAlive self, ScRangePractice.Bout b, float since) { return false; }
    }

    /// <summary>Round AS1: firearms - ScRangePractice.Firearm (finite ammo, not a bow, crossbow or launcher); strings of RangeAssignStringRounds.</summary>
    public sealed class FirearmPractice : PracticeKind
    {
        public override string Id { get { return "firearm"; } }
        public override bool Fits(ItemClass weapon) { return ScRangePractice.Firearm(weapon); }
        public override int StringRounds() { return Math.Max(1, ScConfig.RangeAssignStringRounds); }
    }

    /// <summary>
    /// Round AR1 (2026-12-03; decisions 97-99): bows and crossbows - ScRangePractice.Bow (a launcher tagged bow or crossbow that
    /// takes a plain arrow or bolt: one that sticks and does not explode; never a rocket launcher or the nailgun); strings of
    /// RangeAssignStringArrows. At the target after each string she gathers her arrows lying near it (ScRangePractice.CollectStep:
    /// back into her bag) before her emote; the ones farther off despawn.
    /// </summary>
    public sealed class BowPractice : PracticeKind
    {
        public override string Id { get { return ScTraining.BowId; } }
        public override bool Fits(ItemClass weapon) { return ScRangePractice.Bow(weapon); }
        public override int StringRounds() { return Math.Max(1, ScConfig.RangeAssignStringArrows); }
        public override bool AtTarget(EntityAlive self, ScRangePractice.Bout b, float since) { return ScRangePractice.CollectStep(self, b); }
    }

    /// <summary>
    /// Round AS1 (2026-12-02; ASSIGN_GYM_RANGE_RESEARCH.md, decisions 83-91 and the user's change of the range loop the same day):
    /// assigning residents to the Gym and the Range from the Facilities tab.
    ///  - THE SESSION is one member key, train= (Member.Train; saved, sent to clients, a tolerant parser that reads forward): a gym
    ///    session (the piece, what she trains, its real-time clock, the time trained and the XP earned so far) or a range
    ///    assignment (the target, the rounds bought, handed out and fired, the ammo and its price, the range level, the last
    ///    string's score). Its day and count stay after it ends, for the daily cap (TrainSessionsPerDay, 0 = none).
    ///  - BUSY: while a session runs she is busy (Busy). Every order path refuses her with scTrainBusy - runs (and mining), outposts,
    ///    the watch (the console's too), work shifts and the talk hold, the tab's Call to work, following (Voice Control's too),
    ///    Voice Control's job order - and the AI's free tests skip her (ScSocial.BodyWhy: small talk, the campfire, automatic
    ///    bouts; ScPatients.FreeWhy: a patient's bed, a medic's rounds; the night lease; investigating an intruder). The list is
    ///    in DEVELOPER.md and the AS1 harness checks every gate.
    ///  - GYM: the member picked trains Fighting (a weight bar or bench press), Cardio (a treadmill) or both (a punching bag), on a
    ///    free piece, for GymSessionMinutes real minutes. The UAI action ScGymSession (UaiTraining.cs)
    ///    walks her to a standable cell beside the piece and keeps her there facing it (warm-up and stretch clips, swings at a bag);
    ///    GymSessionXp at the gym's level accrues while she stands at it (a fight, an enemy near or a base attack pause it), paid
    ///    when the session ends - whole, or what was done on an early end - with the trainer's multiplier on both skills and
    ///    Brawler's on Fighting.
    ///  - RANGE: RangeAssignBundles whole Ammo bundles leave the stockpile at once and become rounds of her ammo at its price
    ///    (ScAmmo.MilliPerRound); the points left over go to the open bundle. She fires them in strings (PracticeKind.StringRounds):
    ///    before each, the tick hands her the rounds the string needs from the credit, then starts an assigned bout at her
    ///    target (ScRangePractice.BeginAssigned, a spot rolled afresh each time, every safety rule of a bout kept, the daily slots
    ///    and the by-day rule not). After the string she walks up to the target, looks, and plays an emote by the string's score.
    ///    Only practice rounds count as fired. Done when every round is fired: RangeAssignXp at the range's level x fired / bought
    ///    as Shooting XP (the instructor and Gun Nut apply); each string also counts for the day's range XP. Any early end gives
    ///    the rounds never handed out back to the open bundle; the ordinary resupply skips her while credit is left.
    ///  - BOWS (round AR1, decisions 97-99): a member whose pair's ranged weapon is a bow or a crossbow (BowPractice) takes
    ///    RangeBowBundles whole Ammo bundles (their points, Paid) for RangeBowSessionMinutes real minutes (as the gym's: Length,
    ///    Done). She starts with RangeAssignStringArrows arrows of her ammo (a plain one: it sticks and
    ///    does not explode), fires them in strings of that many, walks to her target, collects the ones lying near it, emotes and
    ///    walks back. Before each string the session (never the stockpile: HasCredit keeps the resupply off her) hands her the
    ///    arrows lost since (Owed) or tops her up to a string's worth (BowGive), free. The clock runs while a string of hers is on
    ///    and she is not paused; at its end the string on finishes first. Pay: RangeAssignXp x the time trained / Length (BowXp);
    ///    an early end gives back the unused share of the bundle as open-bundle points (BowRefund). Her arrows are guarded until
    ///    they land, even after the string ends (ScRangePractice's arrows), and the ones she does not collect despawn.
    ///  - ENDS: done; stopped (the tab: picking her again; the console); hurt, sick, down or away from home (paid, refunded); the
    ///    piece or the range gone, her gun or ammo changed, nothing left to learn; death or leaving (refunded). A fight, an enemy
    ///    near or a base attack pause a session. Sessions run day and night: a trainee is never leased for the night.
    ///  - LATRINES (round LT1): cleaning the latrines is a job of the same kind (KindLatrine; ScLatrine has its rules): one member
    ///    at a time, picked on the Latrines row; the Water is spent at the start, she cleans at a porta potty (or by the claim
    ///    with only pits) for LatrineCleanMinutes real minutes, and done, the latrines' clock starts again. Busy and the ends as a
    ///    trainee's; her own busy line (BusyKeyOf); no pay, no daily count; an early end gives the Water back only when she
    ///    never cleaned at all (round PL1: ScLatrine.RefundDue).
    ///  - THE CLOCK (round FT2, 2026-12-04, the user's rule: a facility action lasts in real time): a session's times (Length,
    ///    Done, Elapsed) are real milliseconds of play on the community's real clock (ScRealClock, Tick's StepMs: nothing while
    ///    the game is paused, nothing while none of the community's players is online - its tick does not run - and at most 5 s
    ///    a step). They were world ticks from the day length before (AS1-LT1), so a sleep, a time set or a slower day changed
    ///    them; an older save's train= is converted once when it is read (ParseInto, TicksToMs).
    /// Server: everything but the reads; clients show train= from their copy. Main thread.
    /// </summary>
    public static class ScTraining
    {
        public const int KindNone = 0, KindGym = 1, KindRange = 2;
        /// <summary>Round LT1: cleaning the latrines (ScLatrine's job) - busy as a trainee, not training.</summary>
        public const int KindLatrine = 3;
        public const int TrainFighting = 1, TrainCardio = 2, TrainBoth = 3;
        /// <summary>The refusal every order path gives a trainee.</summary>
        public const string BusyKey = "scTrainBusy";
        /// <summary>The score bands of a string.</summary>
        public const int BandBad = 0, BandOk = 1, BandGood = 2;
        /// <summary>The emotes for a string's score (0-XNPCCore's listed clips; all emote profile).</summary>
        public static readonly string[] GoodEmotes = { "cheer1", "cheer2", "fistbump", "nod_hard", "talk_cocky" };
        public static readonly string[] OkEmotes = { "nod_yes", "shake_thoughtful", "talk_ack" };
        public static readonly string[] BadEmotes = { "shake_annoyed", "shake_no", "whatever", "talk_dismiss" };
        /// <summary>The gym's clips at a bench, a bar or a treadmill, one each ClipEverySeconds, in turn.</summary>
        public static readonly string[] GymClips = { "warmup", "stretch" };
        public const float ClipEverySeconds = 60f;
        /// <summary>At a bag: a swing each SwingSeconds, with nobody else within SwingClearMeters of the bag.</summary>
        public const float SwingSeconds = 1.5f, SwingClearMeters = 2.5f;
        /// <summary>Round FT2: a minute in the sessions' unit (real milliseconds).</summary>
        public const ulong MinuteMs = 60000UL;
        /// <summary>The task's mark that she stands at her piece lasts this long (the 1 Hz tick reads it).</summary>
        public const float AtPieceSeconds = 2.5f;
        /// <summary>
        /// A gym session not finished in this many times its length ends (paid for what was done). Round FT2: real time (Elapsed).
        /// </summary>
        public const int GymDeadlineFactor = 2;
        /// <summary>
        /// A range assignment that fires no string in this many session lengths ends (paid, refunded): a firearm one's are
        /// GymSessionMinutes (it has no length of its own), a bow one's RangeBowSessionMinutes (round FT2: it read
        /// GymSessionMinutes before). Round FT2: real time since her last string (Elapsed).
        /// </summary>
        public const int RangeStallFactor = 2;
        /// <summary>The wait before the next string after one ended (a string done: NextStringSeconds; anything else: RetrySeconds).</summary>
        public const float NextStringSeconds = 1f, RetrySeconds = 10f;
        /// <summary>The longest an emote holds the end of the visit.</summary>
        public const float EmoteHoldSeconds = 6f;
        /// <summary>
        /// Round AS1 review: walking this long to her standing spot at a gym piece without getting there, she tries another spot.
        /// Round PB3 review: this long without headway - moving StandProgressMeters (any way) starts the count again, so a long walk
        /// there does not use it up; StandApproachSeconds is the cap on one spot however she moves.
        /// </summary>
        public const float StandRepickSeconds = 20f;
        public const float StandProgressMeters = 1.5f, StandApproachSeconds = 60f;
        /// <summary>Round PB3 re-check: the StandApproachSeconds cap starts once she is this close to her spot (meters, any height) - a walk across a big base does not use it up.</summary>
        public const float StandApproachMeters = 15f;
        /// <summary>
        /// Round PB3 review: at a piece with a TrainAim (the punching bag) she counts as there within the task's arrival distance,
        /// then steps onto her spot's middle - to within SettleMeters, for at most SettleSeconds - so she stands square to the bag.
        /// </summary>
        public const float SettleMeters = 0.3f, SettleSeconds = 3f;
        /// <summary>Round AS1 review: while danger pauses a range session, how often her rounds are looked at (and topped up from her credit).</summary>
        public const float PausedRetrySeconds = 3f;

        /// <summary>Round AR1: the weapon kinds' words in train= (a range session's field 14; none there is a firearm session).</summary>
        public const string FirearmId = "firearm", BowId = "bow";

        /// <summary>The weapon kinds of an assigned range session (the first that fits): firearms, and (round AR1) bows and crossbows.</summary>
        public static readonly List<PracticeKind> Kinds = new List<PracticeKind> { new FirearmPractice(), new BowPractice() };

        /// <summary>A member's training: a session (Kind) and the daily cap's count (Day, Count), which outlives it.</summary>
        public sealed class Session
        {
            public int Kind;
            public int Day = -1, Count;
            /// <summary>Gym: the piece's kind word and position; range: the target (zero: any free one).</summary>
            public string Piece = "";
            public Vector3i At;
            /// <summary>Gym: TrainFighting, TrainCardio or TrainBoth.</summary>
            public int Trains;
            /// <summary>
            /// Round FT2: real milliseconds of play (the community's clock; world ticks before). Gym and latrine: its length and
            /// the time worked; Elapsed, the time since it started (its deadline's clock: GymDeadlineFactor x Length); Work: XP x
            /// ms trained (XP = Work / Length). Range: Elapsed is the time since her last string (the stall's clock); a bow
            /// session's Length and Done as the gym's.
            /// </summary>
            public ulong Elapsed, Length, Done;
            public long Work;
            /// <summary>Range: rounds bought, handed out and fired; the ammo; its price (thousandths of a point); the range level paid at.</summary>
            public int Rounds, Handed, Fired, Level;
            public string Ammo = "";
            public long Each;
            /// <summary>
            /// Range: the last string's hits and rounds (LastShots 0: none yet), the strings fired (Elapsed: the time since the
            /// last).
            /// </summary>
            public int LastHits, LastShots, Strings;
            /// <summary>
            /// Round AR1: the range session's weapon kind (FirearmId, BowId). A bow session: Length and Done are its clock (real
            /// ms), Paid the bundle's points, Owed the arrows lost since the last hand-out; Rounds 0, Handed and Fired count
            /// arrows.
            /// </summary>
            public string Weapon = FirearmId;
            public long Paid;
            public int Owed;
            /// <summary>
            /// Round AR1 review: a bow session's arrows lost at the target (Spent: fired in her strings, not collected) and picked up by a
            /// player (Taken). Handed - Spent + Taken are out of the session and not back (BowOut): never more than Paid buys (BowCredit),
            /// and at its end they come back out of her bag or off the refund.
            /// </summary>
            public int Spent, Taken;
            /// <summary>
            /// Round PB1 part 2: the item she held before a bag session put her pair's melee weapon (or bare hands) in her hand (ScArms.GymDraw) - her gun,
            /// to go back at the session's end, whichever way it ends (ScArms.GymBack; "": none) - her current pair's gun, and not when
            /// her hand changed meanwhile, her pair has no gun now, or the equip refused it 3 times. It outlives the session (Kind None), so a
            /// session that ended while she was away from the player still gives it back. Saved: a gym session's field 10, a no-session
            /// value's field 3 (an older build ignores both).
            /// </summary>
            public string Back = "";
            /// <summary>Round LT1: a latrine job's Water, taken at its start (for the log and the console). Round PL1: given back
            /// on an early end before she cleaned at all (ScLatrine.RefundDue).</summary>
            public int Water;

            /// <summary>Round AR1: a bow or crossbow session.</summary>
            public bool IsBow { get { return Kind == KindRange && Weapon == BowId; } }

            // ---- memory only ----
            /// <summary>Round FT2: read from an older save's train= in world ticks (ParseInto logs the conversion once).</summary>
            public bool FromTicks;
            public float AtUntil = -1f, RetryAt, NextClip, NextSwing = -1f;
            public int ClipTurn;
            public bool StandKnown, Arrived;
            public Vector3 Stand, Face;
            /// <summary>Round AS1 review: our own listed clip plays until then (-1: none) - the task's Stop keeps her mark at the piece meanwhile.</summary>
            public float ClipUntil = -1f;
            /// <summary>Round AS1 review: when her walk to the standing spot began (-1: there, or not walking); the spots she could not reach; none left to try.</summary>
            public float StandFrom = -1f;
            public List<Vector3i> BadStands;
            public bool NoReach;
            /// <summary>
            /// Round PB3 review: where she was when StandFrom last started (moving StandProgressMeters from it starts it again); when she
            /// came within StandApproachMeters of this spot (-1: not yet, or not walking to one); her spot is at a piece with a
            /// TrainAim; her last step onto it runs until SettleUntil (-1: none), its move set again from SettleMoveAt. Round PB3
            /// re-check: SettleMissed - a last step at this spot ended short of its middle, so it is not tried again there.
            /// </summary>
            public Vector3 StandFromPos;
            public float ApproachFrom = -1f, SettleUntil = -1f, SettleMoveAt;
            public bool StandAimed, SettleMissed;
            /// <summary>
            /// Round PF1 review fix 6, range: the targets whose spot (RouteLeftOut) or whose spot in front of it (VisitLeftOut)
            /// her route stopped short of and she gave up (ScRoute) - left out for the rest of this session (a spot is fixed by
            /// its target and her Shooting, so the target goes). Not saved: a reload tries them again.
            /// </summary>
            public List<Vector3i> RouteLeftOut, VisitLeftOut;
            /// <summary>Round AR1: a bow session's next danger top-up is due then (-1: any time; not saved).</summary>
            public float DangerNext = -1f;
            /// <summary>
            /// Round AR1 review: a bow session's time of the string on now (round FT2: real ms) - booked at its end by the arrows
            /// it fired (BowStringTime; not saved).
            /// </summary>
            public ulong Pending;
            public ItemValue WearItem;
            public float WearMark;
            /// <summary>Round LT1: a latrine job's spots she could not reach (by cell); our own clip's name while it plays (null:
            /// none).</summary>
            public List<Vector3i> TriedSpots;
            public string ClipName;
            /// <summary>
            /// Round PL1, a latrine job: the spots at this latrine given up for no headway (ScLatrine.GiveUpStand: the
            /// HeadwayGiveUpsMax-th sends her to the next latrine); why she could not get to it (the tick's line; null: not
            /// said); her spot in words ("in front, a step up").
            /// </summary>
            public int HeadwayGiveUps;
            public string NoReachWhy, StandWhere;
            /// <summary>Round PL1 review: the watchdog's last stuck verdict on her the latrine task has seen (Member.LastStuckAt,
            /// real time; ScLatrine.HeadwayStep) - a move back to the post is no headway.</summary>
            public float StuckSeenAt;
            /// <summary>Round LT1 review: a latrine job read from train= (a reload mid-job) whose first clip has not played yet -
            /// the voice hook is told it resumed.</summary>
            public bool Resumed;

            /// <summary>Encode for train= (its value).</summary>
            public string Encode()
            {
                var sb = new StringBuilder();
                switch (Kind)
                {
                    case KindGym:
                        // round FT2: the three times in real ms ("...ms"); an FT1 build cannot read them and keeps
                        // the day and count
                        sb.Append("gym:").Append(I(Day)).Append(':').Append(I(Count)).Append(':').Append(Piece).Append(':').Append(I(Trains)).Append(':').Append(V(At))
                          .Append(':').Append(Ms(Elapsed)).Append(':').Append(Ms(Length)).Append(':').Append(Ms(Done)).Append(':').Append(L(Work));
                        if (Back.Length > 0) sb.Append(':').Append(Back);          // round PB1 part 2: field 10
                        break;
                    case KindRange:
                        sb.Append("range:").Append(I(Day)).Append(':').Append(I(Count)).Append(':').Append(V(At)).Append(':').Append(I(Rounds)).Append(':').Append(I(Handed))
                          .Append(':').Append(I(Fired)).Append(':').Append(Ammo).Append(':').Append(L(Each)).Append(':').Append(I(Level)).Append(':').Append(I(LastHits))
                          // round FT2: real ms
                          .Append(':').Append(I(LastShots)).Append(':').Append(I(Strings)).Append(':').Append(Ms(Elapsed));
                        // round AR1: a bow session's kind and clock after AS1's 14 fields (Rounds 0 there, so an AS1 build keeps the day
                        // and count only); a firearm session is written exactly as AS1 wrote it
                        if (Weapon == BowId)
                            sb.Append(':').Append(BowId).Append(':').Append(Ms(Length)).Append(':').Append(Ms(Done)).Append(':').Append(L(Paid)).Append(':').Append(I(Owed))
                              .Append(':').Append(I(Spent)).Append(':').Append(I(Taken));      // round AR1 review: after owed, so the first AR1 build reads it
                        break;
                    case KindLatrine:
                        // round LT1: kind 3 - an older build reads "latrine" as a kind it does not know and keeps the day and
                        // count only
                        sb.Append("latrine:").Append(I(Day)).Append(':').Append(I(Count)).Append(':').Append(Piece).Append(':').Append(V(At)).Append(':').Append(Ms(Elapsed))
                          // round FT2: real ms
                          .Append(':').Append(Ms(Length)).Append(':').Append(Ms(Done)).Append(':').Append(I(Water));
                        if (Back.Length > 0) sb.Append(':').Append(Back);          // a bag's give-back still due: field 9
                        break;
                    default:
                        sb.Append("none:").Append(I(Day)).Append(':').Append(I(Count));
                        if (Back.Length > 0) sb.Append(':').Append(Back);          // round PB1 part 2: field 3
                        break;
                }
                return sb.ToString();
            }
        }

        /// <summary>
        /// Pure: train= read back - tolerant and forward-reading: a kind it does not know, or a field it cannot read, keeps only the day
        /// and count (no session); fields after the ones it knows are ignored (a later build's). Null for nothing usable. Round AR1: a
        /// range session's field 14 is its weapon kind (AS1's 14 fields: a firearm session; "bow": a bow session, its clock after it).
        /// Round AR1 review: a bow session's Spent and Taken follow its Owed (fields 19 and 20; none: 0).
        /// Round FT2: the time fields are real ms with "ms" after them; an older save's (world ticks, no suffix) are turned into
        /// real ms at dayMinutes real minutes a game day (TicksToMs; Work by the same factor, so the XP stays) and FromTicks is
        /// set. Their start (a world tick) cannot be turned into time on the new clock: a gym or latrine session's deadline clock
        /// (Elapsed) starts from the time worked (Done), a range session's stall clock from 0.
        /// </summary>
        public static Session Parse(string val, int dayMinutes)
        {
            if (string.IsNullOrEmpty(val)) return null;
            string[] f = val.Split(':');
            var s = new Session();
            int day, count;
            if (f.Length < 3 || !TryI(f[1], out day) || !TryI(f[2], out count)) return null;
            s.Day = day;
            s.Count = Math.Max(0, count);
            try
            {
                if (f[0] == "gym" && f.Length >= 10)
                {
                    int trains;
                    Vector3i at;
                    ulong elapsed, length, done;
                    long work;
                    bool ticks = false;
                    if (f[3].Length == 0 || !TryI(f[4], out trains) || trains < TrainFighting || trains > TrainBoth || !TryV(f[5], out at)
                        || !TryMs(f[6], dayMinutes, out elapsed, ref ticks) || !TryMs(f[7], dayMinutes, out length, ref ticks) || length == 0
                        || !TryMs(f[8], dayMinutes, out done, ref ticks) || !TryL(f[9], out work)) return s;
                    s.Kind = KindGym;
                    s.Piece = f[3];
                    s.Trains = trains;
                    s.At = at;
                    s.Length = length;
                    s.Done = Math.Min(done, length);
                    s.Work = ticks ? WorkToMs(work, dayMinutes) : Math.Max(0L, work);
                    s.Elapsed = ticks ? s.Done : elapsed;
                    s.FromTicks = ticks;
                    if (f.Length > 10) s.Back = f[10].Trim();         // round PB1 part 2: what goes back after a bag session
                    return s;
                }
                if (f[0] == "none" && f.Length > 3) { s.Back = f[3].Trim(); return s; }     // round PB1 part 2: a give-back still due
                if (f[0] == "latrine" && f.Length >= 9)
                {
                    // round LT1: latrine:day:count:piece:x,y,z:start:length:done:water[:back]
                    // (round FT2: elapsed, not start; real ms)
                    Vector3i at;
                    ulong elapsed, length, done;
                    int water;
                    bool ticks = false;
                    if (f[3].Length == 0 || !TryV(f[4], out at) || !TryMs(f[5], dayMinutes, out elapsed, ref ticks) || !TryMs(f[6], dayMinutes, out length, ref ticks)
                        || length == 0 || !TryMs(f[7], dayMinutes, out done, ref ticks) || !TryI(f[8], out water)) return s;
                    s.Kind = KindLatrine;
                    s.Piece = f[3];
                    s.At = at;
                    s.Length = length;
                    s.Done = Math.Min(done, length);
                    s.Elapsed = ticks ? s.Done : elapsed;
                    s.FromTicks = ticks;
                    s.Water = Math.Max(0, water);
                    if (f.Length > 9) s.Back = f[9].Trim();
                    s.Resumed = true;                       // review: read from the save, so mid-job (the voice hooks)
                    return s;
                }
                if (f[0] == "range" && f.Length >= 14)
                {
                    // round AR1: field 14 is the weapon kind - none (AS1's 14 fields) or "firearm" a firearm session, "bow" a bow
                    // session with its clock after it; a kind this build does not know keeps the day and count only
                    string weapon = f.Length > 14 ? f[14] : FirearmId;
                    bool bow = weapon == BowId;
                    if (!bow && weapon != FirearmId) return s;
                    int rounds, handed, fired, level, hits, shots, strings, owed = 0, spent = 0, taken = 0;
                    Vector3i at;
                    long each, paid = 0;
                    ulong since, length = 0, done = 0;
                    bool ticks = false;
                    if (!TryV(f[3], out at) || !TryI(f[4], out rounds) || (bow ? rounds < 0 : rounds <= 0) || !TryI(f[5], out handed) || !TryI(f[6], out fired) || f[7].Length == 0
                        || !TryL(f[8], out each) || (bow ? each < 0 : each <= 0) || !TryI(f[9], out level) || !TryI(f[10], out hits) || !TryI(f[11], out shots) || !TryI(f[12], out strings)
                        || !TryMs(f[13], dayMinutes, out since, ref ticks)) return s;
                    if (bow && (f.Length < 18 || !TryMs(f[15], dayMinutes, out length, ref ticks) || length == 0 || !TryMs(f[16], dayMinutes, out done, ref ticks)
                                || !TryL(f[17], out paid) || paid < 0
                                || (f.Length > 18 && !TryI(f[18], out owed)) || (f.Length > 19 && !TryI(f[19], out spent)) || (f.Length > 20 && !TryI(f[20], out taken)))) return s;
                    s.Kind = KindRange;
                    s.Weapon = bow ? BowId : FirearmId;
                    s.At = at;
                    s.Rounds = rounds;
                    if (bow)
                    {
                        s.Length = length;
                        s.Done = Math.Min(done, length);
                        s.Paid = paid;
                        s.Owed = Math.Max(0, owed);
                        s.Spent = Math.Max(0, spent);
                        s.Taken = Math.Max(0, taken);
                    }
                    s.Handed = bow ? Math.Max(0, handed) : Math.Max(0, Math.Min(handed, rounds));
                    s.Fired = bow ? Math.Max(0, fired) : Math.Max(0, Math.Min(fired, rounds));
                    s.Ammo = f[7];
                    s.Each = each;
                    s.Level = Math.Max(1, level);
                    s.LastShots = Math.Max(0, shots);
                    s.LastHits = Math.Max(0, Math.Min(hits, s.LastShots));
                    s.Strings = Math.Max(0, strings);
                    // round FT2: an older save's last string was a world tick - its stall clock starts again
                    s.Elapsed = ticks ? 0UL : since;
                    s.FromTicks = ticks;
                    return s;
                }
            }
            catch (Exception)
            {
                // a malformed field: the day and count only
            }
            return s;
        }

        private static string I(int v) { return v.ToString(CultureInfo.InvariantCulture); }
        /// <summary>Round FT2: a time field of train= - real milliseconds with "ms" after them.</summary>
        private static string Ms(ulong v) { return v.ToString(CultureInfo.InvariantCulture) + "ms"; }
        private static string L(long v) { return v.ToString(CultureInfo.InvariantCulture); }
        private static string V(Vector3i v) { return I(v.x) + "," + I(v.y) + "," + I(v.z); }
        private static bool TryI(string s, out int v) { return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v); }
        private static bool TryU(string s, out ulong v) { return ulong.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v); }

        /// <summary>
        /// Round FT2, pure: a time field of train= - "123456ms" (real ms), or an older save's world ticks (a bare number) turned
        /// into real ms at this day length (TicksToMs; ticks is set). False when it cannot be read.
        /// </summary>
        private static bool TryMs(string s, int dayMinutes, out ulong ms, ref bool ticks)
        {
            ms = 0UL;
            if (s == null) return false;
            s = s.Trim();
            if (s.EndsWith("ms", StringComparison.Ordinal)) return TryU(s.Substring(0, s.Length - 2), out ms);
            ulong t;
            if (!TryU(s, out t)) return false;
            ticks = true;
            ms = TicksToMs(t, dayMinutes);
            return true;
        }
        private static bool TryL(string s, out long v) { return long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v); }
        private static bool TryV(string s, out Vector3i v)
        {
            v = Vector3i.zero;
            string[] p = s.Split(',');
            int x, y, z;
            if (p.Length != 3 || !TryI(p[0], out x) || !TryI(p[1], out y) || !TryI(p[2], out z)) return false;
            v = new Vector3i(x, y, z);
            return true;
        }

        /// <summary>
        /// ScRegistry.ParseMember: train= onto her record (a value it cannot use leaves her untrained). Round FT2: an older save's
        /// session in world ticks is turned into real time at the world's day length (DayMinutes), logged once.
        /// </summary>
        public static void ParseInto(Member m, string val)
        {
            if (m == null) return;
            int day = DayMinutes();
            m.Train = Parse(val, day);
            Session s = m.Train;
            if (s == null || !s.FromTicks) return;
            ScLog.Out("training: " + m.Name + "'s " + KindWord(s) + " from an older save was in world ticks - now real time at a " + day + "-minute day: "
                      + s.Done / 1000UL + " of " + s.Length / 1000UL + " real second(s) done, " + s.Elapsed / 1000UL + " s on its "
                      + (s.Kind == KindRange ? "stall clock" : "deadline clock") + " (train=" + val + ")");
        }

        /// <summary>Round FT2: a session's kind for the log.</summary>
        private static string KindWord(Session s)
        {
            return s.Kind == KindGym ? "gym session" : s.Kind == KindLatrine ? "latrine job" : s.IsBow ? "bow session" : "range assignment";
        }

        /// <summary>ScRegistry.WriteMemberFields: her train= value, or null when there is nothing worth keeping (no session, no count).</summary>
        public static string EncodeOf(Member m)
        {
            Session s = m != null ? m.Train : null;
            if (s == null || (s.Kind == KindNone && s.Count <= 0 && s.Back.Length == 0)) return null;
            return s.Encode();
        }

        // ------------------------------------------------------------------ reads (any caller, a client's copy too) ----

        private static int sessionsStarted, sessionsDone, sessionsStopped, sessionsEnded, stringsFired, clipsPlayed, clipsFailed, swings;
        /// <summary>Round PB1 part 2: bag sessions' melee weapon taken (ScArms.GymDraw), the gun given back after one, and given up.</summary>
        private static int bagDraws, bagBacks, bagBacksDropped;
        private static long roundsRefunded;
        /// <summary>Round AR1: bow sessions' points given back on an early end, and arrows handed out.</summary>
        private static long pointsRefunded;
        private static int arrowsHanded;
        /// <summary>Round AR1 review: bow sessions' arrows taken back out of her bag at the end, the ones not back (their worth off the refund) and those points.</summary>
        private static int arrowsBack, arrowsNotBack;
        private static long pointsCharged;
        private static readonly Dictionary<string, int> endWhys = new Dictionary<string, int>();

        public static void Reset()
        {
            sessionsStarted = sessionsDone = sessionsStopped = sessionsEnded = stringsFired = clipsPlayed = clipsFailed = swings = 0;
            bagDraws = bagBacks = bagBacksDropped = 0;
            roundsRefunded = 0;
            pointsRefunded = 0;
            arrowsHanded = 0;
            arrowsBack = arrowsNotBack = 0;
            pointsCharged = 0;
            endWhys.Clear();
            ScActivityVoice.Reset();                 // round vo13: the activity lines
            clocks.Reset();                          // round FT2: every community's real clock starts again
        }

        /// <summary>She has a session (gym or range) - busy to every order.</summary>
        public static bool Busy(Member m) { return m != null && m.Train != null && m.Train.Kind != KindNone; }

        /// <summary>The body of a member with a session (ScSocial.BodyWhy, the AI's free tests).</summary>
        public static bool BusyBody(EntityAlive npc)
        {
            if (npc == null || !ScRegistry.Ready) return false;
            return Busy(ScRegistry.GetMember(npc.entityId));
        }

        /// <summary>Her live gym session (null: none).</summary>
        public static Session GymOf(Member m) { return m != null && m.Train != null && m.Train.Kind == KindGym ? m.Train : null; }

        /// <summary>Her live range session (null: none).</summary>
        public static Session RangeOf(Member m) { return m != null && m.Train != null && m.Train.Kind == KindRange ? m.Train : null; }

        /// <summary>Round LT1: her latrine job (null: none).</summary>
        public static Session LatrineOf(Member m) { return m != null && m.Train != null && m.Train.Kind == KindLatrine ? m.Train : null; }

        public static Session LatrineOf(int entityId) { return ScRegistry.Ready ? LatrineOf(ScRegistry.GetMember(entityId)) : null; }

        /// <summary>Round LT1: the refusal key an order path gives her - a cleaner's own (ScLatrine.BusyKey), else
        /// scTrainBusy.</summary>
        public static string BusyKeyOf(Member m) { return LatrineOf(m) != null ? ScLatrine.BusyKey : BusyKey; }

        /// <summary>Round LT1: what she says when an order finds her busy (Voice Control's job order).</summary>
        public static string BusySayKeyOf(Member m) { return LatrineOf(m) != null ? ScLatrine.BusySayKey : "scTrainBusySay"; }

        /// <summary>Round LT1: her busy reason for the log ("" not busy).</summary>
        public static string BusyWhat(Member m)
        {
            if (!Busy(m)) return "";
            return LatrineOf(m) != null ? "cleaning the latrines" : "training (a gym session or a range assignment)";
        }

        public static Session GymOf(int entityId) { return ScRegistry.Ready ? GymOf(ScRegistry.GetMember(entityId)) : null; }

        /// <summary>Round PB1 part 2 (ScArms.GymDraw): her bag session once she stands at her spot (null: none, or on her way there).</summary>
        public static Session BagAt(Member m)
        {
            Session s = GymOf(m);
            return s != null && s.Trains == TrainBoth && s.Arrived ? s : null;
        }

        /// <summary>
        /// Round PB1 part 2 (ScArms.GymBack): the item to put back in her hand now that her bag session is over - stopped, done, refused
        /// or gone, or ended while she was away (null: nothing due, or a bag session still on).
        /// </summary>
        public static string BackDue(Member m)
        {
            Session s = m != null ? m.Train : null;
            if (s == null || s.Back.Length == 0) return null;
            if (s.Kind == KindGym && s.Trains == TrainBoth) return null;
            return s.Back;
        }

        /// <summary>
        /// Pure (round PB1 part 2's review, a nit): an item name train= can hold as the give-back and read back the same - not empty,
        /// no ':' (its field separator), ';' or '=' (the save line's, which ScRegistry.Clean rewrites), no line break, no space at
        /// either end (Parse trims). ScArms.GymDraw makes no swap for a gun that fails it, so no swap goes without its give-back.
        /// </summary>
        public static bool Savable(string item)
        {
            return !string.IsNullOrEmpty(item) && item.IndexOfAny(Unsavable) < 0 && item.Trim().Length == item.Length;
        }

        private static readonly char[] Unsavable = { ':', ';', '=', '\r', '\n' };

        /// <summary>
        /// Pure (round PB1 part 2's review, minor 4): the gun the give-back draws - always her current pair's ranged weapon
        /// (pairRanged; null or "": her pair has none). The one the bag's swap took (back), or, when her pair changed during the
        /// session, the pair's new one (other = true): never an item outside her current pair, which SCore's equip by name could
        /// look for in an inventory that no longer holds it. Null when her pair has no gun now: the give-back is dropped.
        /// </summary>
        public static string BackChoice(string back, string pairRanged, out bool other)
        {
            other = false;
            if (string.IsNullOrEmpty(back) || string.IsNullOrEmpty(pairRanged)) return null;
            other = !string.Equals(back, pairRanged, StringComparison.OrdinalIgnoreCase);
            return pairRanged;
        }

        /// <summary>Round PB1 part 2 (ScArms.GymDraw): her pair's melee weapon (or bare hands) is in her hand for the bag; held is what goes back. Saved.</summary>
        public static void NoteDrawn(Member m, string held)
        {
            Session s = m != null ? m.Train : null;
            if (s == null) return;
            if (!Savable(held))
            {
                // GymDraw checks the name before it swaps; this is the net under it (the review's nit: never silent)
                ScLog.Once("training-back-unsavable", "training: " + m.Name + "'s give-back after the bag not noted: the item's name (" + (held ?? "none")
                           + ") cannot be saved in train= (logged once)");
                return;
            }
            if (s.Back.Length == 0) s.Back = held;       // a second draw in the same session (after a fight) keeps the first gun
            bagDraws++;
            ScRegistry.SaveAtomic();
        }

        /// <summary>Round PB1 part 2 (ScArms.GymBack): the give-back is made (why null) or given up (why: her hand changed, ...). Saved.</summary>
        public static void BackDone(Member m, string why)
        {
            Session s = m != null ? m.Train : null;
            if (s == null || s.Back.Length == 0) return;
            string item = s.Back;
            s.Back = "";
            if (why == null) bagBacks++;
            else
            {
                bagBacksDropped++;
                ScLog.Verbose("training: no " + item + " back for " + m.Name + " after the bag: " + why);
            }
            ScRegistry.SaveAtomic();
        }

        /// <summary>
        /// The ordinary resupply (ScAmmo.Resupply) skips her: a range session with rounds not yet handed out - the stockpile paid for
        /// them already. Round AR1: a bow session, while it may still hand out arrows (its arrows and their replacements come from
        /// the session; round AR1 review: BowCredit, what its points buy less the arrows out and not back).
        /// </summary>
        public static bool HasCredit(Member m)
        {
            Session s = RangeOf(m);
            if (s == null) return false;
            return s.IsBow ? BowCredit(s.Paid, s.Each, s.Handed, s.Spent, s.Taken) > 0 : s.Handed < s.Rounds;
        }

        /// <summary>A target held by another member's range session (the community in scope): one shooter per target, between strings too.</summary>
        public static bool TargetHeld(Vector3i t, int exceptMemberId)
        {
            if (!ScRegistry.Ready) return false;
            foreach (Member m in ScRegistry.Members.Values)
            {
                Session s = RangeOf(m);
                if (s != null && m.Id != exceptMemberId && s.At == t) return true;
            }
            return false;
        }

        /// <summary>The first weapon kind that takes this weapon (null: none - a launcher, or a bow with no plain arrow).</summary>
        public static PracticeKind KindFor(ItemClass weapon)
        {
            if (weapon == null) return null;
            foreach (PracticeKind k in Kinds) if (k.Fits(weapon)) return k;
            return null;
        }

        // ------------------------------------------------------------------ pure rules ----

        /// <summary>Round FT2, pure: a session of so many real minutes in real ms (at least a minute).</summary>
        public static ulong SessionMs(int minutes) { return (ulong)Math.Max(1, minutes) * MinuteMs; }

        /// <summary>
        /// Round FT2, pure: an older save's world ticks in real ms at this day length (dayMinutes real minutes a game day of 24000
        /// ticks: dayMinutes x 2.5 ms a tick) - the rule the session lengths were made by (minutes x 24000 / dayMinutes ticks).
        /// </summary>
        public static ulong TicksToMs(ulong ticks, int dayMinutes)
        {
            return (ulong)Math.Round(ticks * (double)Math.Max(1, dayMinutes) * 2.5);
        }

        /// <summary>
        /// Round FT2, pure: an older save's Work (XP x ticks) by the same factor, so Work / Length (the XP) stays.
        /// </summary>
        public static long WorkToMs(long work, int dayMinutes)
        {
            return (long)Math.Round(Math.Max(0L, work) * (double)Math.Max(1, dayMinutes) * 2.5);
        }

        /// <summary>Round FT2, pure: real seconds of a clock step (ScRealClock.Step: 0 to 5) in ms.</summary>
        public static ulong StepToMs(float seconds) { return seconds > 0f ? (ulong)Math.Round(seconds * 1000.0) : 0UL; }

        /// <summary>
        /// Pure: one tick of a session's clocks. Round FT2: stepMs real ms of play (the community's clock, StepMs: 0 while the
        /// game is paused, at most 5 s) - all of it to Elapsed (the deadline's or the stall's clock), and while she works (at her
        /// piece and not paused; a latrine job's own rule) to Done, never past Length, with xpAtLevel x it to Work. The ms applied
        /// to Done.
        /// </summary>
        public static ulong Accrue(Session s, ulong stepMs, bool working, int xpAtLevel)
        {
            if (s == null || stepMs == 0) return 0;
            s.Elapsed += stepMs;
            if (!working || s.Done >= s.Length) return 0;
            ulong dt = Math.Min(stepMs, s.Length - s.Done);
            s.Done += dt;
            s.Work += Math.Max(0, xpAtLevel) * (long)dt;
            return dt;
        }

        /// <summary>
        /// Round FT2, pure: a gym session or a latrine job past its deadline - Elapsed over GymDeadlineFactor x Length.
        /// </summary>
        public static bool PastDeadline(Session s) { return s != null && s.Length > 0 && s.Elapsed > (ulong)GymDeadlineFactor * s.Length; }

        /// <summary>
        /// Round FT2, pure: a range session with no string fired for RangeStallFactor x sessionMs (Elapsed: since her last
        /// string).
        /// </summary>
        public static bool Stalled(Session s, ulong sessionMs) { return s != null && s.Elapsed > (ulong)RangeStallFactor * sessionMs; }

        /// <summary>
        /// Round FT2, pure: does a tick that moved her clocks from (doneBefore, elapsedBefore) save? Once a minute: of the time
        /// worked while it grows (the clients' minutes left follow), else of Elapsed (a reload keeps the deadline's clock). The
        /// gym and the latrine use it; a range or bow session saves when a string ends and at shutdown (FT2 review).
        /// </summary>
        public static bool SaveDue(Session s, ulong doneBefore, ulong elapsedBefore)
        {
            if (s == null) return false;
            if (s.Done != doneBefore) return doneBefore / MinuteMs != s.Done / MinuteMs;
            return elapsedBefore / MinuteMs != s.Elapsed / MinuteMs;
        }

        /// <summary>Pure: the XP a gym session earned so far (Work / Length).</summary>
        public static float GymXp(Session s) { return s == null || s.Length == 0 ? 0f : (float)s.Work / s.Length; }

        /// <summary>Pure: a gym session's whole XP split by what she trains - all one skill, or the bag's half and half (Fighting gets the odd point).</summary>
        public static void SplitGym(int whole, int trains, out int fighting, out int cardio)
        {
            fighting = cardio = 0;
            if (whole <= 0) return;
            if (trains == TrainFighting) fighting = whole;
            else if (trains == TrainCardio) cardio = whole;
            else if (trains == TrainBoth) { fighting = (whole + 1) / 2; cardio = whole / 2; }
        }

        /// <summary>Pure: the rounds bought for so many points at a price (thousandths of a point a round).</summary>
        public static int RoundsFor(long points, long each)
        {
            return each <= 0 ? 0 : (int)Math.Min(int.MaxValue, ScCategories.PiecesFor(points, each));
        }

        /// <summary>Pure: the points left over after buying rounds (they go to the open bundle at once).</summary>
        public static long Leftover(long points, long each, int rounds) { return Math.Max(0L, points - ScCategories.PointsUp(each, rounds)); }

        /// <summary>Pure: the points of the rounds never handed out (an early end gives them back to the open bundle).</summary>
        public static long Refund(long each, int rounds, int handed)
        {
            if (rounds <= 0 || handed >= rounds) return 0;
            return Math.Max(0L, ScCategories.PointsUp(each, rounds) - ScCategories.PointsUp(each, Math.Max(0, handed)));
        }

        /// <summary>Pure: the rounds a string needs (its size, at most what is left to fire).</summary>
        public static int StringSize(int stringRounds, int rounds, int fired) { return Math.Max(0, Math.Min(Math.Max(1, stringRounds), rounds - fired)); }

        /// <summary>Pure: the rounds handed out before a string - up to its size plus the resupply's floor, never past the credit.</summary>
        public static int HandOut(int size, int below, int have, int rounds, int handed)
        {
            int want = Math.Max(0, size + Math.Max(0, below) - Math.Max(0, have));
            return Math.Max(0, Math.Min(want, rounds - handed));
        }

        /// <summary>Pure: a range session's whole Shooting XP - the level's figure x fired / bought, rounded.</summary>
        public static int RangeXp(int levelXp, int fired, int rounds)
        {
            if (levelXp <= 0 || rounds <= 0 || fired <= 0) return 0;
            return (int)Math.Round(levelXp * (double)Math.Min(fired, rounds) / rounds, MidpointRounding.AwayFromZero);
        }

        /// <summary>
        /// Round AR1, pure: a bow session's whole Shooting XP - the level's figure x the time trained / its length, rounded down as the
        /// AS1 review's gym XP (PaidWhole: a stop and a new start never pay a part twice); the whole figure once it is done.
        /// </summary>
        public static int BowXp(int levelXp, ulong done, ulong length)
        {
            if (levelXp <= 0 || length == 0 || done == 0) return 0;
            if (done >= length) return levelXp;
            return (int)Math.Floor(levelXp * (double)done / length + 0.0001);
        }

        /// <summary>
        /// Round AR1, pure: the points of a bow session's bundle(s) it did not use - paid x the time not trained / its length, rounded
        /// down (an early end gives them back to the open bundle); none once it is done.
        /// </summary>
        public static long BowRefund(long paid, ulong done, ulong length)
        {
            if (paid <= 0 || length == 0 || done >= length) return 0;
            return (long)Math.Floor(paid * (double)(length - done) / length);
        }

        /// <summary>
        /// Round AR1 review, pure: a bow session's arrows out and not back - handed out, less the ones lost at the target (her
        /// training used them up), plus the ones a player picked up (lost to her too, but a player has them). Never below 0.
        /// </summary>
        public static int BowOut(int handed, int spent, int taken)
        {
            return (int)Math.Max(0L, Math.Max(0L, handed) - Math.Max(0L, spent) + Math.Max(0L, taken));
        }

        /// <summary>
        /// Round AR1 review, pure: the arrows a bow session may still hand out - what its points buy at its price (PiecesFor, rounded
        /// down) less those out and not back (BowOut). So the arrows out are never worth more than it paid.
        /// </summary>
        public static int BowCredit(long paid, long each, int handed, int spent, int taken)
        {
            long buys = ScCategories.PiecesFor(paid, Math.Max(1L, each));
            return (int)Math.Max(0L, Math.Min(int.MaxValue, buys - BowOut(handed, spent, taken)));
        }

        /// <summary>
        /// Round AR1 review, pure: the points a bow session gives back - its unused share (BowRefund) less the worth of its arrows out
        /// and not back at its end (PointsUp: rounded up), never below 0. With BowCredit, no stop, stall or danger hand-out ever
        /// leaves the community more than it had.
        /// </summary>
        public static long BowBack(long refund, long each, int notBack)
        {
            return Math.Max(0L, refund - ScCategories.PointsUp(Math.Max(1L, each), Math.Max(0, notBack)));
        }

        /// <summary>
        /// Round AR1 review, pure: the ticks a bow string earns at its end - its time (pending) by the arrows it fired of its size:
        /// none for a string that fired nothing, all of it once it fired them all, else that share (rounded down).
        /// </summary>
        public static ulong BowStringTime(ulong pending, int shots, int size)
        {
            if (shots <= 0 || pending == 0) return 0;
            int n = Math.Max(1, size);
            if (shots >= n) return pending;
            return (ulong)Math.Floor(pending * (double)shots / n);
        }

        /// <summary>
        /// Round AR1, pure: the arrows handed to her before a string, free - the ones lost since the last hand-out (owed), or as many
        /// as bring her up to a string's arrows, whichever is more (her first string: a string's arrows less what she has).
        /// </summary>
        public static int BowGive(int stringArrows, int have, int owed)
        {
            return Math.Max(Math.Max(0, owed), Math.Max(1, stringArrows) - Math.Max(0, have));
        }

        /// <summary>Round AR1, pure: a bow string's arrows - a string's worth, at most what she has (none: no string).</summary>
        public static int BowStringSize(int stringArrows, int have) { return Math.Max(0, Math.Min(Math.Max(1, stringArrows), have)); }

        /// <summary>Round AR1, pure: the arrows of a string lost - fired and not collected at the target (never below 0).</summary>
        public static int Lost(int shots, int collected) { return Math.Max(0, Math.Max(0, shots) - Math.Max(0, collected)); }

        /// <summary>Pure: a string's score - hits on her target / rounds fired (0 with none fired).</summary>
        public static float Score(int hits, int shots) { return shots <= 0 ? 0f : (float)Math.Min(Math.Max(0, hits), shots) / shots; }

        /// <summary>Pure: the score's band - good at RangeScoreGood or more, OK at RangeScoreOk or more, else bad.</summary>
        public static int Band(float score, float good, float ok)
        {
            if (score >= good) return BandGood;
            return score >= ok ? BandOk : BandBad;
        }

        /// <summary>Pure: the emote for a band (roll in [0, 1)).</summary>
        public static string PickEmote(int band, double roll)
        {
            string[] list = band == BandGood ? GoodEmotes : band == BandOk ? OkEmotes : BadEmotes;
            int i = (int)(Math.Max(0.0, Math.Min(0.999999, roll)) * list.Length);
            return list[Math.Max(0, Math.Min(list.Length - 1, i))];
        }

        /// <summary>Pure: a block hit is on the target - its own cell or the one above it (a two-block poster), as the line test reads it.</summary>
        public static bool OnTarget(Vector3i hit, Vector3i target)
        {
            return hit.x == target.x && hit.z == target.z && hit.y >= target.y && hit.y <= target.y + 1;
        }

        /// <summary>Round AS1 review, pure: the whole XP a gym session pays - what it earned, rounded down (an early end under 1 XP pays nothing).</summary>
        public static int PaidWhole(float xp)
        {
            return xp <= 0f ? 0 : (int)Math.Floor(xp + 0.0001);
        }

        /// <summary>
        /// Round AS1 review, pure: rounds handed from her credit while danger pauses her session - as the resupply hands them (it skips
        /// her while credit is left): XnpcResupplyAmmo once she holds fewer than XnpcResupplyBelow, never past the credit.
        /// </summary>
        public static int DangerHandOut(int have, int below, int amount, int rounds, int handed)
        {
            if (have >= Math.Max(0, below)) return 0;
            return Math.Max(0, Math.Min(Math.Max(0, amount), rounds - handed));
        }

        /// <summary>
        /// Round AR1, pure: a bow trainee's arrows while danger pauses her session (free, from the session: the resupply skips her) -
        /// as the resupply hands a bow its arrows: XnpcResupplyArrows once she holds fewer than XnpcResupplyBelow, or what she is owed
        /// if that is more. DangerDue keeps it to once a XnpcResupplyCooldown.
        /// </summary>
        public static int BowDangerHandOut(int have, int below, int arrows, int owed)
        {
            if (have >= Math.Max(0, below)) return 0;
            return Math.Max(Math.Max(0, owed), Math.Max(0, arrows));
        }

        /// <summary>Round AR1, pure: a bow trainee's danger top-up is due (next: when the last one's cooldown ends; -1 none yet).</summary>
        public static bool DangerDue(float next, float now) { return next < 0f || now >= next; }

        /// <summary>Round AS1 review, pure: her mark at the piece through one of our clips (the clip's busy action holds the task meanwhile).</summary>
        public static float ClipMark(float atUntil, float now, float clipSeconds)
        {
            return Math.Max(atUntil, now + Math.Max(0f, clipSeconds) + AtPieceSeconds);
        }

        /// <summary>Round AS1 review, pure: our own clip still plays (the task's Stop then keeps her mark and her arrival).</summary>
        public static bool ClipHolds(float clipUntil, float now) { return clipUntil >= 0f && now < clipUntil; }

        /// <summary>Round AS1 review, pure: the wait before the next string after one ended - a string done, its visit too long included, or anything else.</summary>
        public static float NextWait(string why)
        {
            return why != null && why.StartsWith("string done", StringComparison.Ordinal) ? NextStringSeconds : RetrySeconds;
        }

        /// <summary>Round AS1 review, pure: a standing spot she has not failed to reach (by its column).</summary>
        public static bool StandAllowed(Vector3i v, List<Vector3i> bad)
        {
            if (bad == null) return true;
            foreach (Vector3i b in bad) if (b.x == v.x && b.z == v.z) return false;
            return true;
        }

        /// <summary>
        /// Round AS1 review, pure: walking to her spot too long without getting there - another spot is due. Round PB3 review: standFrom
        /// starts again whenever she Progressed, so this is StandRepickSeconds without headway.
        /// </summary>
        public static bool RepickDue(float standFrom, float now, bool arrived)
        {
            return !arrived && standFrom >= 0f && now - standFrom > StandRepickSeconds;
        }

        /// <summary>Round PB3 review, pure: she moved StandProgressMeters (any way, any height) since the count last started - not stuck.</summary>
        public static bool Progressed(Vector3 from, Vector3 now)
        {
            return (now - from).sqrMagnitude >= StandProgressMeters * StandProgressMeters;
        }

        /// <summary>Round PB3 review, pure: she came near this spot StandApproachSeconds ago and is not there - another spot is due however she moves.</summary>
        public static bool ApproachDue(float approachFrom, float now, bool arrived)
        {
            return !arrived && approachFrom >= 0f && now - approachFrom > StandApproachSeconds;
        }

        /// <summary>Round PB3 re-check, pure: near enough to her spot (StandApproachMeters, any height) for the cap's clock to start.</summary>
        public static bool ApproachNear(Vector3 pos, Vector3 stand)
        {
            return (pos - stand).sqrMagnitude <= StandApproachMeters * StandApproachMeters;
        }

        /// <summary>Round AS1 review, pure: a refund in whole bundles (back to the stockpile closed) and the points left (to the open bundle).</summary>
        public static void SplitRefund(long back, int perBundle, out int whole, out long rest)
        {
            int per = Math.Max(1, perBundle);
            whole = back > 0 ? (int)Math.Min(int.MaxValue, back / per) : 0;
            rest = back > 0 ? back - (long)whole * per : 0;
        }

        /// <summary>
        /// Round AS1 review, pure: the tell for a session's end, by what it paid (shown figures): scTrainDone* (done) or scTrainEnded*
        /// (anything else), then S (Shooting), FC, F, C or None. Its figures go as numbers, so each player reads it in their language.
        /// </summary>
        public static string TellKey(bool done, int fighting, int cardio, int shooting)
        {
            string p = done ? "scTrainDone" : "scTrainEnded";
            if (shooting > 0) return p + "S";
            if (fighting > 0 && cardio > 0) return p + "FC";
            if (fighting > 0) return p + "F";
            if (cardio > 0) return p + "C";
            return p + "None";
        }

        /// <summary>Round AS1 review, pure: a client's count of free pieces of one kind - those in the site (faclv=) less the other trainees on it.</summary>
        public static bool CountFree(int inSite, int heldByOthers) { return inSite > Math.Max(0, heldByOthers); }

        /// <summary>Pure: her day's sessions reached the cap (0: no cap).</summary>
        public static bool CapReached(Session s, int today, int cap)
        {
            return cap > 0 && s != null && s.Day == today && s.Count >= cap;
        }

        /// <summary>
        /// Pure: the order of the gym's choices - her weaker of Fighting and Cardio first (the lower level, then the less XP; a tie
        /// Fighting first), then the other, then both; a choice out when no free piece trains it or (canX false) it teaches her
        /// nothing.
        /// </summary>
        public static List<int> ChoiceOrder(int fightLevel, int fightXp, int cardioLevel, int cardioXp, bool canFight, bool canCardio, bool canBoth)
        {
            var o = new List<int>();
            bool cardioFirst = cardioLevel < fightLevel || (cardioLevel == fightLevel && cardioXp < fightXp);
            if (cardioFirst) { if (canCardio) o.Add(TrainCardio); if (canFight) o.Add(TrainFighting); }
            else { if (canFight) o.Add(TrainFighting); if (canCardio) o.Add(TrainCardio); }
            if (canBoth) o.Add(TrainBoth);
            return o;
        }

        /// <summary>Pure: the real minutes left of a session (rounded up). Round FT2: real ms, no day length.</summary>
        public static int MinutesLeft(Session s)
        {
            if (s == null || s.Length == 0 || s.Done >= s.Length) return 0;
            return (int)((s.Length - s.Done + MinuteMs - 1) / MinuteMs);
        }

        /// <summary>
        /// The game's day length in real minutes (60 when it cannot be read). Round FT2: GameStats' DayNightLength - the world's,
        /// which 3.4's sandbox options set (SandboxOptionManager) before the registry loads; GamePrefs' can differ. Only the
        /// older-save conversions read it now (ParseInto, ScRecreation's old boosts).
        /// </summary>
        public static int DayMinutes()
        {
            try
            {
                int d = GameStats.GetInt(EnumGameStats.DayNightLength);
                return d > 0 ? d : 60;
            }
            catch (Exception)
            {
                return 60;
            }
        }

        // ------------------------------------------------------------------ the gym's pieces ----

        /// <summary>The gym's piece kind for what she trains.</summary>
        public static byte KindByte(int trains)
        {
            return trains == TrainCardio ? ScGym.CardioKind : trains == TrainBoth ? ScGym.BagKind : ScGym.GearKind;
        }

        /// <summary>What a piece of this kind trains (0: not a gym piece).</summary>
        public static int TrainsOf(byte kind)
        {
            if (kind == 0) return 0;
            if (kind == ScGym.GearKind) return TrainFighting;
            if (kind == ScGym.CardioKind) return TrainCardio;
            if (kind == ScGym.BagKind) return TrainBoth;
            return 0;
        }

        /// <summary>The gym's pieces that count now (in its area: round BX1's box, set by hand or the default square of GymRadius and
        /// FacilitySpan around the anchor), in a fixed order.</summary>
        public static List<FacPiece> GymPieces(Community c)
        {
            var o = new List<FacPiece>();
            if (c == null) return o;
            FacState s = ScFacilityKinds.State(ScGym.Id);
            if (s == null || !s.HasSite || s.Allowed <= 0) return o;
            foreach (FacPiece f in ScFacilityKinds.AllPieces(c))
            {
                if (TrainsOf(f.Kind) == 0) continue;
                if (!s.Box.Contains(f.Pos)) continue;                                  // merged build: the area, not the anchor's square
                o.Add(f);
            }
            o.Sort((a, b) => a.X != b.X ? a.X.CompareTo(b.X) : a.Z != b.Z ? a.Z.CompareTo(b.Z) : a.Y.CompareTo(b.Y));
            return o;
        }

        /// <summary>A gym piece held by another member's session (the community in scope).</summary>
        public static bool PieceHeld(Vector3i p, int exceptMemberId)
        {
            if (!ScRegistry.Ready) return false;
            foreach (Member m in ScRegistry.Members.Values)
            {
                Session s = GymOf(m);
                if (s != null && m.Id != exceptMemberId && s.At == p) return true;
            }
            return false;
        }

        /// <summary>The free pieces that train this (nearest to near first; near null: the list's order).</summary>
        public static List<FacPiece> FreePieces(Community c, int trains, int exceptMemberId, Vector3? near)
        {
            var o = new List<FacPiece>();
            byte k = KindByte(trains);
            foreach (FacPiece f in GymPieces(c)) if (f.Kind == k && !PieceHeld(f.Pos, exceptMemberId)) o.Add(f);
            if (near.HasValue)
            {
                Vector3 n = near.Value;
                o.Sort((a, b) => (new Vector3(a.X, a.Y, a.Z) - n).sqrMagnitude.CompareTo((new Vector3(b.X, b.Y, b.Z) - n).sqrMagnitude));
            }
            return o;
        }

        /// <summary>Her skill(s) for a choice have room to grow (the bag: either of them).</summary>
        public static bool CanLearn(Member m, int trains)
        {
            if (m == null) return false;
            bool f = m.Skill(Skill.Fighting).Level < Member.MaxStars, c = m.Skill(Skill.Cardio).Level < Member.MaxStars;
            return trains == TrainFighting ? f : trains == TrainCardio ? c : (f || c);
        }

        public static string TrainsText(int trains)
        {
            switch (trains)
            {
                case TrainFighting: return Localization.Get("scSkillFighting");
                case TrainCardio: return Localization.Get("scSkillCardio");
                default: return Localization.Get("scTrainBothText");
            }
        }

        /// <summary>The cells a piece covers at its own height (its parent and a multi-block's children).</summary>
        public static List<Vector3i> Footprint(World w, Vector3i p)
        {
            var o = new List<Vector3i> { p };
            if (w == null) return o;
            BlockValue bv = w.GetBlock(p);
            Block bl = bv.Block;
            if (bl == null || !bl.isMultiBlock || bl.multiBlockPos == null || bv.ischild) return o;
            for (int i = 0; i < bl.multiBlockPos.Length; i++)
            {
                Vector3i c = p + bl.multiBlockPos.Get(i, bv.type, bv.rotation);
                if (c.y == p.y && !o.Contains(c)) o.Add(c);
            }
            return o;
        }

        /// <summary>
        /// Pure: where she stands at a piece - of the cells beside its footprint (the four sides of each of its cells, not in it), the
        /// standable one (ScRange.StandDy: on its floor or one lower, two cells of room) nearest to from; false with none.
        /// </summary>
        public static bool PickStand(List<Vector3i> foot, Func<Vector3i, int> cell, Func<Vector3i, bool> allowed, Vector3 from, out Vector3i feet)
        {
            feet = Vector3i.zero;
            if (foot == null || foot.Count == 0 || cell == null) return false;
            float best = float.MaxValue;
            bool any = false;
            var sides = new[] { new Vector3i(1, 0, 0), new Vector3i(-1, 0, 0), new Vector3i(0, 0, 1), new Vector3i(0, 0, -1) };
            foreach (Vector3i c in foot)
                foreach (Vector3i d in sides)
                {
                    var at = new Vector3i(c.x + d.x, c.y, c.z + d.z);
                    if (foot.Contains(at) || (allowed != null && !allowed(at))) continue;
                    bool unknown;
                    int dy = ScRange.StandDy(at, cell, out unknown);
                    if (dy == int.MinValue) continue;
                    float dist = (new Vector3(at.x + 0.5f, at.y + dy, at.z + 0.5f) - from).sqrMagnitude;
                    if (dist < best) { best = dist; feet = new Vector3i(at.x, at.y + dy, at.z); any = true; }
                }
            return any;
        }

        /// <summary>Round PB1: the block property naming the point a trainee faces at a piece (ParseAim's "x,y,z").</summary>
        public const string PropTrainAim = "TrainAim";

        /// <summary>
        /// Round PB1, pure: a piece's TrainAim - "x,y,z", meters from its parent cell's floor middle in the model's own frame (before
        /// the block's turn); the punching bag's is its bag's middle, off to one side of its post. False when empty or not three numbers.
        /// </summary>
        public static bool ParseAim(string text, out Vector3 aim)
        {
            aim = Vector3.zero;
            if (string.IsNullOrEmpty(text)) return false;
            string[] p = text.Split(',');
            if (p.Length != 3) return false;
            float x, y, z;
            if (!float.TryParse(p[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out x)
                || !float.TryParse(p[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out y)
                || !float.TryParse(p[2].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out z)) return false;
            aim = new Vector3(x, y, z);
            return true;
        }

        /// <summary>
        /// Round PB1, pure: may she stand at this cell beside a piece whose (turned) aim is this offset from its cell's floor middle -
        /// not on the side facing away from the aim (the bag's post), where her swings would land on the stand. Beside it or in
        /// front of it is fine.
        /// </summary>
        public static bool AimSide(Vector3i at, Vector3i piece, Vector3 offset)
        {
            return (at.x - piece.x) * offset.x + (at.z - piece.z) * offset.z > -0.05f;
        }

        /// <summary>
        /// Round PB3, pure: is this cell in front of a piece's (turned) aim - the side the aim points to, across the punching bag
        /// from its post, where she squares up to the bag as a player does. A flank (a dot of 0) and the post's side are not.
        /// </summary>
        public static bool AimFront(Vector3i at, Vector3i piece, Vector3 offset)
        {
            return (at.x - piece.x) * offset.x + (at.z - piece.z) * offset.z > 0.05f;
        }

        /// <summary>
        /// Round PB3, pure: her standing cell at a piece - PickStand's nearest free cell (open), in steps. A piece with no aim: every
        /// side at once, as before. A piece with a TrainAim (offset: its aim, turned): the front on the piece's own floor (AimFront,
        /// StandDy 0), then a flank on that floor (AimSide), then the front or a flank a block lower, then any side (the post's).
        /// </summary>
        public static bool PickAtPiece(List<Vector3i> foot, Func<Vector3i, int> cell, Func<Vector3i, bool> open, bool aimed, Vector3i piece, Vector3 offset,
                                       Vector3 from, out Vector3i feet)
        {
            if (!aimed) return PickStand(foot, cell, open, from, out feet);
            Func<Vector3i, bool> ok = v => open == null || open(v);
            Func<Vector3i, bool> level = v => { bool unknown; return ScRange.StandDy(v, cell, out unknown) == 0; };
            return PickStand(foot, cell, v => ok(v) && AimFront(v, piece, offset) && level(v), from, out feet)
                || PickStand(foot, cell, v => ok(v) && AimSide(v, piece, offset) && level(v), from, out feet)
                || PickStand(foot, cell, v => ok(v) && AimSide(v, piece, offset), from, out feet)
                || PickStand(foot, cell, ok, from, out feet);
        }

        /// <summary>
        /// Round PB3 review: another resident's gym spot (a session whose spot is known), by column and a block up or down - two
        /// trainees never share a cell (two bags facing across one cell both have it as their front). Round FX10 (review): a
        /// cleaner's spot too (HoldsStand), so a cleaner and a trainee never share one either (ScRoute.Step can place each).
        /// </summary>
        public static bool StandTakenByOther(Vector3i v, Session self)
        {
            if (!ScRegistry.Ready) return false;
            foreach (Member m in ScRegistry.Members.Values)
            {
                Session o = m.Train;
                if (o == null || o == self || !HoldsStand(o.Kind) || !o.StandKnown) continue;
                if (Mathf.FloorToInt(o.Stand.x) == v.x && Mathf.FloorToInt(o.Stand.z) == v.z && Math.Abs(Mathf.FloorToInt(o.Stand.y) - v.y) <= 1) return true;
            }
            return false;
        }

        /// <summary>
        /// Round FX10 (review), the gym task with no spot from GymStand: no standable cell beside her piece at all (walled in,
        /// outside the home zone, or not readable now), so her no-stand clock runs (UaiTraining, as the latrine task's). False
        /// while a cell exists that only other residents' spots or the ones she left out keep from her: those she waits for
        /// (round PB3 review), and GymStand's own NoReach covers every one left out.
        /// </summary>
        public static bool NoRoomAtPiece(EntityAlive self, Session s)
        {
            if (self == null || s == null || self.world == null) return false;
            World w = self.world;
            Vector3i feet;
            return !PickStand(Footprint(w, s.At), v => ScRange.WorldCell(w, v), v => ScZone.Contains(v), self.position, out feet);
        }

        /// <summary>
        /// Round FX10 (review), pure: a session of this kind holds a spot of GymStand's (Session.Stand) - the gym's and the
        /// latrine job's. A range session never does: its spots are its bout's (ScRangePractice.SpotProblem checks those).
        /// </summary>
        public static bool HoldsStand(int kind) { return kind == KindGym || kind == KindLatrine; }

        /// <summary>Round PB1, pure: the point she faces - the piece's parent cell's floor middle plus its aim, turned as the block is.</summary>
        public static Vector3 AimPoint(Vector3i piece, Vector3 aim, Quaternion turn)
        {
            return new Vector3(piece.x + 0.5f, piece.y, piece.z + 0.5f) + turn * aim;
        }

        /// <summary>Round PB1 part 2 (ScBagSway): the world point a piece's TrainAim names - the bag's middle - or its cell's middle when it has none.</summary>
        public static Vector3 AimPointOf(World w, Vector3i p)
        {
            Vector3 aim;
            Quaternion turn;
            return AimOf(w, p, out aim, out turn) ? AimPoint(p, aim, turn) : new Vector3(p.x + 0.5f, p.y + 1f, p.z + 0.5f);
        }

        /// <summary>Round PB1: the piece at p's aim, turned as it stands (false: it has no TrainAim).</summary>
        private static bool AimOf(World w, Vector3i p, out Vector3 aim, out Quaternion turn)
        {
            aim = Vector3.zero;
            turn = Quaternion.identity;
            if (w == null) return false;
            BlockValue bv = w.GetBlock(p);
            Block bl = bv.Block;
            string text;
            if (bl == null || bl.shape == null || bv.ischild || bl.Properties == null || !bl.Properties.Values.TryGetValue(PropTrainAim, out text)
                || !ParseAim(text, out aim)) return false;
            turn = bl.shape.GetRotation(bv);
            return true;
        }

        /// <summary>The task: her standing point and the point she faces at her piece (worked out once a session; false: none now).</summary>
        public static bool GymStand(EntityAlive self, Session s, out Vector3 stand, out Vector3 face)
        {
            stand = face = Vector3.zero;
            if (self == null || s == null) return false;
            if (s.StandKnown) { stand = s.Stand; face = s.Face; return true; }
            // round PL1: a latrine job's spot is ScLatrine's - two rings of cells around it, the door's side first, a looser room
            // rule (grass models, a flat tire), a step up onto a gore pile; none left is NoReach at once
            if (s.Kind == KindLatrine) return ScLatrine.Stand(self, s, out stand, out face);
            World w = self.world;
            List<Vector3i> foot = Footprint(w, s.At);
            Vector3i feet;
            List<Vector3i> bad = s.BadStands;
            // round PB1: a piece with a TrainAim (the punching bag) is faced at that point, and her spot is on its side of the piece;
            // round PB3: the cell in front of it first (across the bag from its post), then a flank, the post's side only when every
            // other is taken or out of reach (PickAtPiece); round PB3 review: never another trainee's spot
            Vector3 aim;
            Quaternion turn;
            bool aimed = AimOf(w, s.At, out aim, out turn);
            Func<Vector3i, int> cell = v => ScRange.WorldCell(w, v);
            Func<Vector3i, bool> open = v => ScZone.Contains(v) && StandAllowed(v, bad) && !StandTakenByOther(v, s);
            if (!PickAtPiece(foot, cell, open, aimed, s.At, turn * aim, self.position, out feet))
            {
                // round AS1 review: every standable spot beside it was tried and not reached - the tick ends the session
                // (round PB3 review: spots other trainees stand on are not hers to try - all taken, she waits as with none)
                if (bad != null && bad.Count > 0 && PickStand(foot, cell, v => ScZone.Contains(v) && !StandTakenByOther(v, s), self.position, out feet)) s.NoReach = true;
                return false;
            }
            var mid = Vector3.zero;
            foreach (Vector3i c in foot) mid += new Vector3(c.x + 0.5f, c.y + 0.6f, c.z + 0.5f);
            mid /= foot.Count;
            if (aimed) mid = AimPoint(s.At, aim, turn);
            s.Stand = new Vector3(feet.x + 0.5f, feet.y, feet.z + 0.5f);
            s.Face = mid;
            s.StandKnown = true;
            s.StandAimed = aimed;
            s.SettleMissed = false;
            stand = s.Stand;
            face = s.Face;
            return true;
        }

        /// <summary>
        /// Round AS1 review, the task: her spot was not reached in StandRepickSeconds - it is left out and another picked. Round PB3
        /// review: lost - the StandApproachSeconds cap, not StandRepickSeconds without headway, said so (the log line says which).
        /// </summary>
        public static void GiveUpStand(Session s, string name, bool lost)
        {
            if (s == null || !s.StandKnown) return;
            var feet = new Vector3i(Mathf.FloorToInt(s.Stand.x), Mathf.FloorToInt(s.Stand.y), Mathf.FloorToInt(s.Stand.z));
            (s.BadStands ?? (s.BadStands = new List<Vector3i>())).Add(feet);
            s.StandKnown = false;
            s.StandFrom = -1f;
            s.ApproachFrom = -1f;
            ScLog.Out("training: " + name + " did not reach her spot " + feet + " at the " + s.Piece + " at " + s.At + " - "
                      + (lost ? "not there in " + StandApproachSeconds + " s" : "no headway for " + StandRepickSeconds + " s") + " - another spot");
        }

        /// <summary>
        /// Round PF1: her spot is left out for this session (BadStands) and another is picked - GiveUpStand's bookkeeping (the
        /// same steps) without its line (ScRoute logs its own). The feet cell left out.
        /// </summary>
        public static Vector3i DropStand(Session s)
        {
            var feet = new Vector3i(Mathf.FloorToInt(s.Stand.x), Mathf.FloorToInt(s.Stand.y), Mathf.FloorToInt(s.Stand.z));
            if (!s.StandKnown) return feet;
            (s.BadStands ?? (s.BadStands = new List<Vector3i>())).Add(feet);
            s.StandKnown = false;
            s.StandFrom = -1f;
            s.ApproachFrom = -1f;
            return feet;
        }

        /// <summary>
        /// Round PF1 review fix 6: an assigned string's spot (visit false) or its spot in front of the target (visit true) was
        /// given up for a route that stops short - that target is left out of her strings (RouteLeftOut: FreeTarget skips it) or
        /// of her visits (VisitLeftOut: StartVisit skips the visit) for the rest of her range session. Not an automatic bout's.
        /// </summary>
        public static void LeaveOut(ScRangePractice.Bout b, bool visit)
        {
            if (b == null || !b.Assigned || !ScRegistry.Ready) return;
            Session s = RangeOf(ScRegistry.GetMember(b.MemberId));
            if (s == null) return;
            List<Vector3i> list = visit ? (s.VisitLeftOut ?? (s.VisitLeftOut = new List<Vector3i>()))
                                        : (s.RouteLeftOut ?? (s.RouteLeftOut = new List<Vector3i>()));
            if (!list.Contains(b.Target)) list.Add(b.Target);
            ScLog.Out("training: " + b.Name + "'s " + (visit ? "visits to" : "strings at") + " the target at " + b.Target
                      + " are left out for the rest of her range session (her route there stops short)");
        }

        /// <summary>Round PF1 review fix 6: this target is left out of her strings this session.</summary>
        public static bool LeftOutFor(int memberId, Vector3i target)
        {
            Session s = ScRegistry.Ready ? RangeOf(ScRegistry.GetMember(memberId)) : null;
            return s != null && s.RouteLeftOut != null && s.RouteLeftOut.Contains(target);
        }

        /// <summary>Round PF1 review fix 6: this assigned string's visit to its target is left out this session.</summary>
        public static bool VisitLeftOutFor(ScRangePractice.Bout b)
        {
            if (b == null || !b.Assigned || !ScRegistry.Ready) return false;
            Session s = RangeOf(ScRegistry.GetMember(b.MemberId));
            return s != null && s.VisitLeftOut != null && s.VisitLeftOut.Contains(b.Target);
        }

        /// <summary>Pure, round PF1 review fix 6: there are targets and every one of them is left out.</summary>
        public static bool AllLeftOut(List<Vector3i> targets, List<Vector3i> leftOut)
        {
            if (targets == null || targets.Count == 0 || leftOut == null || leftOut.Count == 0) return false;
            foreach (Vector3i t in targets) if (!leftOut.Contains(t)) return false;
            return true;
        }

        /// <summary>
        /// Round PF1 review fix 6: every target of the range is left out of her strings (the session ends: reach).
        /// </summary>
        private static bool EveryTargetLeftOut(Community c, Session s)
        {
            if (s == null || s.RouteLeftOut == null || s.RouteLeftOut.Count == 0) return false;
            var all = new List<Vector3i>();
            foreach (FacPiece t in ScRangePractice.Targets(c)) all.Add(t.Pos);
            return AllLeftOut(all, s.RouteLeftOut);
        }

        /// <summary>
        /// Round PF1, the task's stand check while she waits to be placed (ScRoute.Step): null - her spot still passes GymStand's
        /// tests (in the zone, not left out, not another trainee's or (round FX10) cleaner's, not the piece's own cell, two cells
        /// of room over a floor); "" - a cell of it is not readable now; else why it is not hers any more.
        /// </summary>
        public static string StandProblem(EntityAlive self, Session s)
        {
            if (s != null && s.Kind == KindLatrine) return ScLatrine.StandProblem(self, s);     // round PL1: the latrine's rule
            if (self == null || s == null || !s.StandKnown) return "no spot";
            World w = self.world;
            if (w == null) return "";
            var feet = new Vector3i(Mathf.FloorToInt(s.Stand.x), Mathf.FloorToInt(s.Stand.y), Mathf.FloorToInt(s.Stand.z));
            if (!ScZone.Contains(feet)) return "outside the home zone";
            if (!StandAllowed(feet, s.BadStands)) return "left out";
            if (StandTakenByOther(feet, s)) return "another resident's spot";      // round FX10: a trainee's or a cleaner's
            if (Footprint(w, s.At).Contains(feet)) return "the piece's own cell";
            bool unknown;
            int dy = ScRange.StandDy(feet, v => ScRange.WorldCell(w, v), out unknown);
            if (dy == 0) return null;
            return unknown ? "" : "no room to stand there";
        }

        /// <summary>The task: she stands at her piece now (the tick accrues while this lasts).</summary>
        public static void AtPiece(Session s) { if (s != null) s.AtUntil = Time.time + AtPieceSeconds; }

        // ------------------------------------------------------------------ the tab: what Assign may do ----

        /// <summary>Anyone in this community training at the gym (kind KindGym) or the range (KindRange) - Assign then stays usable to stop them.</summary>
        public static bool AnyTraining(int kind)
        {
            if (!ScRegistry.Ready) return false;
            foreach (Member m in ScRegistry.Members.Values) if (m.Train != null && m.Train.Kind == kind) return true;
            return false;
        }

        /// <summary>Why the Gym's Assign cannot open now (a finished line), null when it can - a free piece, or someone to stop. A read.</summary>
        public static string WhyNotGym()
        {
            if (!ScRegistry.Ready || !ScRegistry.Community.HasHome) return Localization.Get("scNeedHome");
            if (AnyTraining(KindGym)) return null;
            if (ScGym.Level() <= 0) return Localization.Get("scTrainNoGym");
            if (ScMirror.Active) return null;      // round AS1 review: a client has no pieces (facpieces= is the server's) - the server checks and says why
            foreach (FacPiece f in GymPieces(ScRegistry.Community)) if (!PieceHeld(f.Pos, -1)) return null;
            return Localization.Get("scTrainNoPiece");
        }

        /// <summary>Why the Range's Assign cannot open now (a finished line), null when it can. A read.</summary>
        public static string WhyNotRange()
        {
            if (!ScRegistry.Ready || !ScRegistry.Community.HasHome) return Localization.Get("scNeedHome");
            if (AnyTraining(KindRange)) return null;
            if (!ScConfig.RangePractice) return Localization.Get("scPracticeOff");
            if (ScRange.Level() <= 0) return Localization.Get("scTrainNoRange");
            int have = ScRegistry.Community.Get(Resource.Ammo), need = CheapestBundles();       // round AR1: a bow session may cost less
            if (have < need) return string.Format(Localization.Get("scTrainNoAmmo"), need, have);
            if (ScMirror.Active) return null;      // round AS1 review: a client has no targets (facpieces= is the server's) - the server checks and says why
            if (FreeTarget(ScRegistry.Community, -1, Vector3i.zero, false) == null) return Localization.Get("scTrainNoTarget");
            return null;
        }

        /// <summary>Round AR1: the fewest bundles any range session takes (a firearm's RangeAssignBundles, a bow's RangeBowBundles) - the Assign opens with that many.</summary>
        public static int CheapestBundles() { return Math.Max(1, Math.Min(ScConfig.RangeAssignBundles, ScConfig.RangeBowBundles)); }

        /// <summary>The Gym's choices for her (the window's second step), in ChoiceOrder; empty when nothing is free for her.</summary>
        public static List<FacilityChoice> GymChoices(Member m)
        {
            var o = new List<FacilityChoice>();
            if (m == null || !ScRegistry.Ready) return o;
            Community c = ScRegistry.Community;
            bool f, k, b;
            if (ScMirror.Active)
            {
                // round AS1 review: a client has no pieces - the free ones from the mirrored per-kind counts (faclv=) less the other
                // trainees on that kind; the server checks the kind picked again (GymPick: scTrainNoPieceFor)
                FacState st = ScFacilityKinds.State(ScGym.Id);
                f = CanLearn(m, TrainFighting) && CountFree(ScGym.Slot(st.In, ScGym.SlotStrength), HeldBy(TrainFighting, m.Id));
                k = CanLearn(m, TrainCardio) && CountFree(ScGym.Slot(st.In, ScGym.SlotCardio), HeldBy(TrainCardio, m.Id));
                b = CanLearn(m, TrainBoth) && CountFree(ScGym.Slot(st.In, ScGym.SlotBag), HeldBy(TrainBoth, m.Id));
            }
            else
            {
                f = CanLearn(m, TrainFighting) && FreePieces(c, TrainFighting, m.Id, null).Count > 0;
                k = CanLearn(m, TrainCardio) && FreePieces(c, TrainCardio, m.Id, null).Count > 0;
                b = CanLearn(m, TrainBoth) && FreePieces(c, TrainBoth, m.Id, null).Count > 0;
            }
            SkillState sf = m.Skill(Skill.Fighting), sc = m.Skill(Skill.Cardio);
            foreach (int t in ChoiceOrder(sf.Level, sf.Xp, sc.Level, sc.Xp, f, k, b))
                o.Add(new FacilityChoice { Id = ChoiceId(t), Label = TrainsText(t) });
            return o;
        }

        /// <summary>Round AS1 review: the other members' gym sessions on this kind (a client's copy too).</summary>
        public static int HeldBy(int trains, int exceptMemberId)
        {
            int n = 0;
            if (!ScRegistry.Ready) return 0;
            foreach (Member o in ScRegistry.Members.Values)
            {
                Session g = GymOf(o);
                if (g != null && o.Id != exceptMemberId && g.Trains == trains) n++;
            }
            return n;
        }

        public static string ChoiceId(int trains) { return trains == TrainCardio ? "cardio" : trains == TrainBoth ? "both" : "fighting"; }

        public static int ChoiceTrains(string id)
        {
            switch (id ?? "")
            {
                case "fighting": return TrainFighting;
                case "cardio": return TrainCardio;
                case "both": return TrainBoth;
                default: return 0;
            }
        }

        /// <summary>The tab's PickState for both Assign buttons: 0 she trains (the pick stops her), 1 she does not (it starts).</summary>
        public static int PickState(Member m) { return Busy(m) ? 0 : 1; }

        // ------------------------------------------------------------------ start and stop (the server) ----

        /// <summary>
        /// Why this member cannot start a session now (a finished line; null: she can) - the refusals both kinds share: at home, not
        /// missing, loaded, not on watch or a shift, not down, hurt or sick, under the daily cap, no other order on her.
        /// </summary>
        public static string WhyNotMember(Member m, EntityAlive npc) { return WhyNotMember(m, npc, true); }

        /// <summary>Round LT1: WhyNotMember with the daily cap (capped) or without it (the latrine job is not training).</summary>
        public static string WhyNotMember(Member m, EntityAlive npc, bool capped)
        {
            string key;
            return WhyNotMember(m, npc, capped, out key);
        }

        /// <summary>Round FX10 (review): the refusal's localization key for "hurt or sick" (WhyNotMember's key out).</summary>
        public const string HurtKey = "scTrainHurt";

        /// <summary>
        /// Round FX10 (review): WhyNotMember, and key - the refusal's localization key (null: none), so a caller can put its own
        /// line in place of one by its key (ScLatrine.WhyNotCleaner: HurtKey), never by comparing localized text.
        /// </summary>
        public static string WhyNotMember(Member m, EntityAlive npc, bool capped, out string key)
        {
            key = null;
            if (m == null) return Refusal(key = "scInternal");
            if (m.Status != MemberStatus.Resident || ScMissing.IsMissing(m)) return Refusal(key = "scTrainNotHome", m.Name);
            if (ScWatch.OnWatch(m)) return Refusal(key = "scWatchBusy");
            if (ScWork.OnShift(m.Id)) return Refusal(key = "scWorkAlready");
            if (ScSafeArea.Holds(m)) return Refusal(key = "scSafeBusy");           // round SA1
            if (npc == null || npc.IsDead()) return Refusal(key = "scNotLoaded");
            if (ScDowned.RefuseVerb(m) || ScDowned.IsDown(npc)) return Refusal(key = "scDownedBusy");
            if (m.Injured || ScSickness.IsSick(m)) return Refusal(key = HurtKey, m.Name);
            if (capped && CapReached(m.Train, ScCommunity.Today, ScConfig.TrainSessionsPerDay))
                return Refusal(key = "scTrainCap", m.Name, ScConfig.TrainSessionsPerDay);
            if (npc.Buffs != null && (npc.Buffs.GetCustomVar("Leader") > 0f || ScDowned.IsReviving(npc.entityId)))
                return Refusal(key = "scTrainBusyNow", m.Name);
            if (ScConfig.RefusesForMood(m)) return Refusal(key = "scRefuseMood");
            return null;
        }

        /// <summary>Round FX10: a refusal's line - the key's text, formatted with args when there are any.</summary>
        private static string Refusal(string key, params object[] args)
        {
            string text = Localization.Get(key);
            return args.Length > 0 ? string.Format(text, args) : text;
        }

        /// <summary>The Gym's Assign on a member (facility.do): she trains (choice: fighting, cardio, both), or, training, she stops.</summary>
        public static bool GymPick(Member m, string choice, EntityPlayer player, out string message)
        {
            message = null;
            if (!ScCommunity.IsHost || !ScRegistry.Loaded) { message = Localization.Get("scHostOnly"); return false; }
            // round LT1: the Latrines row stops her
            if (LatrineOf(m) != null) { message = Localization.Get(ScLatrine.BusyKey); return false; }
            if (Busy(m)) return Stop(m, player, out message);
            try
            {
                EntityAlive npc = ScCommunity.FindNpc(m.Id);
                message = WhyNotMember(m, npc);
                if (message != null) return false;
                if (ScGym.Level() <= 0) { message = Localization.Get("scTrainNoGym"); return false; }
                int trains = ChoiceTrains(choice);
                if (trains == 0)
                {
                    List<FacilityChoice> ch = GymChoices(m);         // no choice sent: the only one there is (a window that skipped the step)
                    if (ch.Count == 0) { message = string.Format(Localization.Get(CanLearn(m, TrainBoth) ? "scTrainNoPieceFor" : "scTrainMaxed"), m.Name); return false; }
                    trains = ChoiceTrains(ch[0].Id);
                }
                if (!CanLearn(m, trains)) { message = string.Format(Localization.Get("scTrainMaxed"), m.Name); return false; }
                List<FacPiece> free = FreePieces(ScRegistry.Community, trains, m.Id, npc.position);
                if (free.Count == 0) { message = string.Format(Localization.Get("scTrainNoPieceFor"), m.Name); return false; }
                int day = ScCommunity.Today;
                Session s = m.Train ?? new Session();
                if (s.Day != day) { s.Day = day; s.Count = 0; }
                FacPiece piece = free[0];
                s.Kind = KindGym;
                s.Piece = ScFacilityKinds.Kind(piece.Kind) != null ? ScFacilityKinds.Kind(piece.Kind).Id : "";
                s.At = piece.Pos;
                s.Trains = trains;
                s.Elapsed = 0;
                s.Length = SessionMs(ScConfig.GymSessionMinutes);     // round FT2: real time
                s.Done = 0;
                s.Work = 0;
                ClearMemory(s);
                s.Count++;
                m.Train = s;
                sessionsStarted++;
                ScWork.EndFor(m, "assigned to the gym");            // a talk hold she had is let go (no order outlives the session's start)
                ScRegistry.SaveAtomic();
                message = string.Format(Localization.Get("scTrainGymStarted"), m.Name, TrainsText(trains), ScConfig.GymSessionMinutes);
                ScLog.Out("training: " + m.Name + " trains " + TrainsText(trains) + " at the gym on the " + s.Piece + " at " + s.At + " for " + ScConfig.GymSessionMinutes
                          + " real minutes (" + s.Length + " ms of play; " + ScGym.XpAt(ScGym.Level(), ScConfig.GymSessionXp) + " XP at level " + ScGym.Level()
                          + ")" + (player != null ? " - by " + player.EntityName : ""));
                return true;
            }
            catch (Exception e)
            {
                ScLog.Once("train-gym-start", e);
                message = Localization.Get("scInternal");
                return false;
            }
        }

        /// <summary>The Range's Assign on a member (facility.do): she takes the ammo to the range, or, training, she stops.</summary>
        public static bool RangePick(Member m, string choice, EntityPlayer player, out string message)
        {
            message = null;
            if (!ScCommunity.IsHost || !ScRegistry.Loaded) { message = Localization.Get("scHostOnly"); return false; }
            // round LT1: the Latrines row stops her
            if (LatrineOf(m) != null) { message = Localization.Get(ScLatrine.BusyKey); return false; }
            if (Busy(m)) return Stop(m, player, out message);
            try
            {
                EntityAlive npc = ScCommunity.FindNpc(m.Id);
                message = WhyNotMember(m, npc);
                if (message != null) return false;
                if (!ScConfig.RangePractice) { message = Localization.Get("scPracticeOff"); return false; }
                if (ScRange.Level() <= 0) { message = Localization.Get("scTrainNoRange"); return false; }
                if (!ScRangePractice.GuardInPlace()) { message = Localization.Get("scInternal"); return false; }
                if (m.Skill(Skill.Shooting).Level >= Member.MaxStars) { message = string.Format(Localization.Get("scTrainMaxed"), m.Name); return false; }
                ItemClass gun = ScAmmo.PairGun(npc);
                if (gun == null) { message = string.Format(Localization.Get("scTrainNoGun"), m.Name); return false; }
                PracticeKind kind = KindFor(gun);
                if (kind == null) { message = string.Format(Localization.Get("scTrainBow"), m.Name); return false; }
                if (kind.Id == BowId) return BowPick(m, npc, gun, player, out message);     // round AR1: a bow or crossbow session
                int have;
                ItemValue ammo = ScAmmoChoice.ResupplyAmmo(m, npc, gun, ScAmmo.RangedAction(gun), out have);
                if (ammo == null || ammo.IsEmpty() || ammo.ItemClass == null) { message = string.Format(Localization.Get("scTrainNoGun"), m.Name); return false; }
                Community c = ScRegistry.Community;
                int bundles = Math.Max(1, ScConfig.RangeAssignBundles);
                if (c.Get(Resource.Ammo) < bundles) { message = string.Format(Localization.Get("scTrainNoAmmo"), bundles, c.Get(Resource.Ammo)); return false; }
                FacPiece? target = FreeTarget(c, m.Id, Vector3i.zero, false);
                if (target == null) { message = Localization.Get("scTrainNoTarget"); return false; }
                long each = ScAmmo.MilliPerRound(ammo.ItemClass);
                long points = (long)bundles * Math.Max(1, ScConfig.PointsPerBundle[(int)Resource.Ammo]);
                int rounds = RoundsFor(points, each);
                if (rounds <= 0) { message = Localization.Get("scInternal"); return false; }
                long left = Leftover(points, each, rounds);
                c.Add(Resource.Ammo, -bundles);
                c.AmmoOpened += bundles;
                c.AmmoOpenPoints += (int)Math.Min(int.MaxValue, left);
                int day = ScCommunity.Today;
                Session s = m.Train ?? new Session();
                if (s.Day != day) { s.Day = day; s.Count = 0; }
                s.Kind = KindRange;
                s.Weapon = FirearmId;                                  // round AR1: a firearm session (no clock, no bow fields)
                s.Length = s.Done = 0;
                s.Paid = 0;
                s.Owed = 0;
                s.At = target.Value.Pos;
                s.Rounds = rounds;
                s.Handed = 0;
                s.Fired = 0;
                s.Ammo = ammo.ItemClass.GetItemName();
                s.Each = each;
                s.Level = Math.Max(1, ScRange.Level());
                s.LastHits = s.LastShots = s.Strings = 0;
                s.Elapsed = 0;                                         // round FT2: the stall's clock, real time
                ClearMemory(s);
                s.Count++;
                m.Train = s;
                sessionsStarted++;
                ScWork.EndFor(m, "assigned to the range");
                ScRangePractice.EndFor(npc.entityId, "assigned to the range");     // an automatic bout of hers gives way to the assignment
                ScRegistry.SaveAtomic();
                message = string.Format(Localization.Get("scTrainRangeStarted"), m.Name, rounds, bundles);
                ScLog.Out("training: " + m.Name + " takes " + bundles + " Ammo bundle(s) to the range: " + rounds + " " + s.Ammo + " at " + ScCategories.PointsText(each)
                          + " point(s) each (" + left + " point(s) left over to the open bundle, " + c.AmmoOpenPoints + " there now), target " + s.Atn() + ", range level " + s.Level
                          + (player != null ? " - by " + player.EntityName : ""));
                return true;
            }
            catch (Exception e)
            {
                ScLog.Once("train-range-start", e);
                message = Localization.Get("scInternal");
                return false;
            }
        }

        /// <summary>
        /// Round AR1, RangePick for a member with a bow or a crossbow (her community in scope, her refusals already passed): her ammo
        /// must be a plain arrow or bolt (her ammo choice, else the weapon's first type); RangeBowBundles whole bundles leave the
        /// stockpile at once (their points are Paid), and she trains for RangeBowSessionMinutes real minutes.
        /// </summary>
        private static bool BowPick(Member m, EntityAlive npc, ItemClass gun, EntityPlayer player, out string message)
        {
            message = null;
            int have;
            ItemValue ammo = ScAmmoChoice.ResupplyAmmo(m, npc, gun, ScAmmo.RangedAction(gun), out have);
            if (ammo == null || ammo.IsEmpty() || ammo.ItemClass == null) { message = string.Format(Localization.Get("scTrainBowNoAmmo"), m.Name); return false; }    // round AR1 review: a bow's own words
            if (!ScRangePractice.PlainArrow(ammo.ItemClass) || !ScRangePractice.LoadedPlain(npc, gun)) { message = string.Format(Localization.Get("scTrainBowAmmo"), m.Name); return false; }
            Community c = ScRegistry.Community;
            int bundles = Math.Max(1, ScConfig.RangeBowBundles);
            if (c.Get(Resource.Ammo) < bundles) { message = string.Format(Localization.Get("scTrainNoAmmo"), bundles, c.Get(Resource.Ammo)); return false; }
            FacPiece? target = FreeTarget(c, m.Id, Vector3i.zero, false);
            if (target == null) { message = Localization.Get("scTrainNoTarget"); return false; }
            long points = (long)bundles * Math.Max(1, ScConfig.PointsPerBundle[(int)Resource.Ammo]);
            c.Add(Resource.Ammo, -bundles);
            c.AmmoOpened += bundles;
            int day = ScCommunity.Today;
            Session s = m.Train ?? new Session();
            if (s.Day != day) { s.Day = day; s.Count = 0; }
            s.Kind = KindRange;
            s.Weapon = BowId;
            s.At = target.Value.Pos;
            s.Rounds = 0;
            s.Handed = 0;
            s.Fired = 0;
            s.Ammo = ammo.ItemClass.GetItemName();
            s.Each = ScAmmo.MilliPerRound(ammo.ItemClass);
            s.Level = Math.Max(1, ScRange.Level());
            s.LastHits = s.LastShots = s.Strings = 0;
            s.Elapsed = 0;
            s.Length = SessionMs(ScConfig.RangeBowSessionMinutes);     // round FT2: real time
            s.Done = 0;
            s.Work = 0;
            s.Paid = points;
            s.Owed = s.Spent = s.Taken = 0;
            ScRangePractice.TakeTaken(ScRegistry.CurrentId, m.Id);      // round AR1 review: an earlier session's pickups are not this one's
            ClearMemory(s);
            s.Count++;
            m.Train = s;
            sessionsStarted++;
            ScWork.EndFor(m, "assigned to the range");
            ScRangePractice.EndFor(npc.entityId, "assigned to the range");     // an automatic bout of hers gives way to the assignment
            ScRegistry.SaveAtomic();
            message = string.Format(Localization.Get("scTrainBowStarted"), m.Name, gun.GetLocalizedItemName(), ScConfig.RangeBowSessionMinutes, bundles);
            ScLog.Out("training: " + m.Name + " takes " + bundles + " Ammo bundle(s) (" + points + " point(s)) to the range with a " + gun.GetItemName() + " for " + ScConfig.RangeBowSessionMinutes
                      + " real minutes (" + s.Length + " ms of play): strings of " + Math.Max(1, ScConfig.RangeAssignStringArrows) + " " + s.Ammo + ", target " + s.Atn()
                      + ", range level " + s.Level + (player != null ? " - by " + player.EntityName : ""));
            return true;
        }

        /// <summary>
        /// A free target with a lane for her: prefer (when not zero) first, then the list's order; held by another's session or a
        /// live bout = taken. Round PF1 review fix 6: for her strings (liveBoutsTaken), a target her route could not reach this
        /// session (RouteLeftOut) is skipped.
        /// </summary>
        public static FacPiece? FreeTarget(Community c, int memberId, Vector3i prefer, bool liveBoutsTaken)
        {
            List<FacPiece> targets = ScRangePractice.Targets(c);
            FacPiece? first = null;
            foreach (FacPiece t in targets)
            {
                if (TargetHeld(t.Pos, memberId)) continue;
                if (liveBoutsTaken && ScRangePractice.TargetTaken(t.Pos, memberId)) continue;
                if (liveBoutsTaken && LeftOutFor(memberId, t.Pos)) continue;
                if (t.Pos == prefer) return t;
                if (first == null) first = t;
            }
            return first;
        }

        /// <summary>Stop (the tab's Assign on one who trains; the console): the session ends now, paid for what was done, the credit refunded.</summary>
        public static bool Stop(Member m, EntityPlayer player, out string message)
        {
            message = null;
            if (!Busy(m)) { message = Localization.Get("scActionChanged"); return false; }
            Session ls = LatrineOf(m);
            bool latrine = ls != null;
            // round PL1: stopped before she cleaned at all, the Water comes back (ScLatrine.FinishJob gives it, RefundDue says so)
            int water = latrine ? ls.Water : 0;
            bool back = latrine && ScLatrine.RefundDue(false, ls.Done, water);
            string paid = Finish(m, "stopped" + (player != null ? " by " + player.EntityName : ""), true, false);
            // round LT1: nothing back (round PL1: unless she never started)
            if (latrine)
            {
                message = back ? string.Format(Localization.Get("scLatStoppedBack"), m.Name, water) : string.Format(Localization.Get("scLatStopped"), m.Name);
                return true;
            }
            sessionsStopped++;
            message = string.Format(Localization.Get("scTrainStopped"), m.Name, paid.Length > 0 ? paid : Localization.Get("scTrainNothingYet"));
            return true;
        }

        /// <summary>
        /// Server, her community in scope: the session ends - a live string of hers ends first (its rounds are counted), then the XP for
        /// what was done (pay) and the credit not handed out back to the open bundle. Her day and count stay. The XP text ("" none).
        /// tell: the community hears it (an end of its own, not the player's Stop).
        /// </summary>
        public static string Finish(Member m, string why, bool pay, bool tell)
        {
            Session s = m != null ? m.Train : null;
            if (s == null || s.Kind == KindNone) return "";
            string paid = "";
            int shownF = 0, shownC = 0, shownS = 0;
            try
            {
                EntityAlive npc = ScCommunity.FindNpc(m.Id);
                if (s.Kind == KindRange && npc != null) ScRangePractice.EndFor(npc.entityId, "the range session ended (" + why + ")");
                if (s.Kind == KindGym && npc != null && s.ClipUntil >= 0f) EndOwnClip(npc, s);     // round AS1 review: our clip, if still on
                // round LT1: the latrine job's own end and tell
                if (s.Kind == KindLatrine) ScLatrine.FinishJob(m, s, npc, why, tell);
                else if (s.Kind == KindGym)
                {
                    float xp = GymXp(s);
                    int whole = PaidWhole(xp), f, c;          // round AS1 review: rounded down - a stop and a new start never pay a part twice
                    SplitGym(whole, s.Trains, out f, out c);
                    if (pay && whole > 0)
                    {
                        Member trainer;
                        float mult = ScGym.TrainerMult(out trainer);
                        ScGym.Grant(m, f, c, mult);
                        shownF = f > 0 ? ScGym.Shown(f, mult) : 0;
                        shownC = c > 0 ? ScGym.Shown(c, mult) : 0;
                        paid = ScGym.XpText(shownF, shownC);
                    }
                    ScLog.Out("training: " + m.Name + "'s gym session ended (" + why + ") after " + s.Done + " of " + s.Length + " ms (real): " + xp.ToString("0.##", CultureInfo.InvariantCulture)
                              + " XP earned" + (pay && whole > 0 ? " - paid +" + f + " Fighting +" + c + " Cardio before multipliers" : pay ? " - nothing to pay" : " - not paid"));
                }
                else if (s.IsBow) paid = FinishBow(m, s, why, pay, out shownS);   // round AR1: XP and the refund by the time trained
                else if (s.Kind == KindRange)
                {
                    int xp = RangeXp(ScGym.XpAt(s.Level, ScConfig.RangeAssignXp), s.Fired, s.Rounds);
                    if (pay && xp > 0)
                    {
                        Member instructor;
                        float mult = ScRange.InstructorMult(out instructor);
                        if (ScSkills.AddXp(m, Skill.Shooting, ScGym.XpFor(xp, mult, ScTraitEffects.RangeXpMult(m)))) ScGym.Stamp(m);
                        shownS = ScGym.Shown(xp, mult);
                        paid = string.Format(Localization.Get("scTrainXpShooting"), shownS);
                    }
                    long back = Refund(s.Each, s.Rounds, s.Handed);
                    int wholeBack = 0;
                    long restBack = 0;
                    if (back > 0)
                    {
                        // round AS1 review: whole bundles never used go back to the stockpile closed and come off today's "ammo used"
                        // (RangePick booked them opened); the rest goes to the open bundle
                        Community c = ScRegistry.Community;
                        SplitRefund(back, ScConfig.PointsPerBundle[(int)Resource.Ammo], out wholeBack, out restBack);
                        if (wholeBack > 0)
                        {
                            c.Add(Resource.Ammo, wholeBack);
                            if (s.Day == ScCommunity.Today) c.AmmoOpened = Math.Max(0, c.AmmoOpened - wholeBack);
                        }
                        c.AmmoOpenPoints += (int)Math.Min(int.MaxValue, restBack);
                        roundsRefunded += s.Rounds - s.Handed;
                    }
                    ScLog.Out("training: " + m.Name + "'s range session ended (" + why + "): " + s.Fired + " of " + s.Rounds + " rounds fired in " + s.Strings + " string(s), " + s.Handed
                              + " handed out" + (back > 0 ? ", " + back + " point(s) back (" + wholeBack + " bundle(s) to the stockpile, " + restBack + " to the open bundle)" : "")
                              + (pay && xp > 0 ? " - paid " + xp + " Shooting XP before multipliers" : pay ? " - nothing to pay" : " - not paid"));
                }
            }
            catch (Exception e)
            {
                ScLog.Once("train-finish", e);
            }
            int n;
            string key = WhyKey(why);
            int kind = s.Kind;
            if (kind != KindLatrine)                                 // round LT1: the latrine job keeps its own counts (ScLatrine)
            {
                endWhys.TryGetValue(key, out n);
                endWhys[key] = n + 1;
                if (why == "done") sessionsDone++;
                else if (!why.StartsWith("stopped", StringComparison.Ordinal)) sessionsEnded++;
                // round vo13: her end line, if due (a latrine job's: ScLatrine.FinishJob's VoiceEnd, round INT10)
                ScActivityVoice.SessionEnded(m.Id, kind == KindGym ? ScActivityVoice.Gym : ScActivityVoice.Range, why);
            }
            s.Kind = KindNone;
            ClearMemory(s);
            // round PF1 review fix 5: her wait, hook and once-only notes go (a latrine job's too)
            ScRoute.Forget(m.Id);
            if (tell && m != null && kind != KindLatrine)
            {
                try
                {
                    // round MP4's pattern: the keys go as LocArg and the figures as numbers, so each player reads it in their own language
                    // (round AS1 review: the XP was a text in the server's language)
                    bool done = why == "done";
                    var args = new List<object> { m.Name };
                    if (!done) args.Add(ScCommunity.LocArg("scTrainWhy_" + key));
                    if (shownS > 0) args.Add(shownS);
                    else { if (shownF > 0) args.Add(shownF); if (shownC > 0) args.Add(shownC); }
                    ScPlayers.TellCommunityKey(TellKey(done, shownF, shownC, shownS), "", args.ToArray());
                }
                catch (Exception e)
                {
                    ScLog.Once("train-tell", e);
                }
            }
            ScRegistry.SaveAtomic();
            return paid;
        }

        /// <summary>
        /// Round AR1, Finish for a bow session (her string already ended): BowXp for the time trained (pay; the instructor and Gun Nut
        /// apply), the unused share of what it took back (BowRefund; as the AS1 review's firearm refund, whole bundles to the stockpile
        /// closed, the rest to the open bundle), and her arrows left in the world despawned (no item drop). Round AR1 review: the
        /// arrows out and not back are taken back out of her bag, and the worth of those she no longer has comes off the refund
        /// (BowBack); the XP, the arrows and the refund each in their own try. The XP text ("" none); shown: the Shooting XP the
        /// tell shows (0 none).
        /// </summary>
        private static string FinishBow(Member m, Session s, string why, bool pay, out int shown)
        {
            string paid = "";
            shown = 0;
            int xp = 0;
            try
            {
                xp = BowXp(ScGym.XpAt(s.Level, ScConfig.RangeAssignXp), s.Done, s.Length);
                if (pay && xp > 0)
                {
                    Member instructor;
                    float mult = ScRange.InstructorMult(out instructor);
                    if (ScSkills.AddXp(m, Skill.Shooting, ScGym.XpFor(xp, mult, ScTraitEffects.RangeXpMult(m)))) ScGym.Stamp(m);
                    shown = ScGym.Shown(xp, mult);
                    paid = string.Format(Localization.Get("scTrainXpShooting"), shown);
                }
            }
            catch (Exception e)
            {
                ScLog.Once("train-finish-bow-xp", e);             // round AR1 review: the arrows and the refund still go on
            }
            int gone = 0;
            try
            {
                gone = ScRangePractice.DespawnArrows(ScRegistry.CurrentId, m.Id);     // notes her arrows a player picked up, too
            }
            catch (Exception e)
            {
                ScLog.Once("train-finish-bow-arrows", e);
            }
            long refund = 0, back = 0, restBack = 0;
            int wholeBack = 0, outNow = 0, took = 0, notBack = 0;
            try
            {
                // round AR1 review: the arrows out and not back (BowOut) come back out of her bag; the ones she no longer has (fired in
                // a fight, on her string, picked up by a player, her body not loaded) cost the refund their worth (BowBack)
                s.Taken += ScRangePractice.TakeTaken(ScRegistry.CurrentId, m.Id);
                outNow = BowOut(s.Handed, s.Spent, s.Taken);
                try
                {
                    EntityAlive npc = outNow > 0 ? ScCommunity.FindNpc(m.Id) : null;
                    if (npc != null)
                    {
                        took = Math.Min(outNow, ScAmmo.TakeRounds(npc, ItemClass.GetItem(s.Ammo, true), outNow));
                        if (took > 0) { ScAmmo.Record(m, npc); arrowsBack += took; }
                    }
                }
                catch (Exception e)
                {
                    took = 0;                                                       // merged build review: a failed take-back charges the arrows,
                    ScLog.Once("train-finish-bow-takeback", e);                     // never the whole refund
                }
                notBack = Math.Max(0, outNow - took);
                refund = BowRefund(s.Paid, s.Done, s.Length);
                back = BowBack(refund, s.Each, notBack);
                arrowsNotBack += notBack;
                pointsCharged += refund - back;
                if (back > 0)
                {
                    Community c = ScRegistry.Community;
                    SplitRefund(back, ScConfig.PointsPerBundle[(int)Resource.Ammo], out wholeBack, out restBack);
                    if (wholeBack > 0)
                    {
                        c.Add(Resource.Ammo, wholeBack);
                        if (s.Day == ScCommunity.Today) c.AmmoOpened = Math.Max(0, c.AmmoOpened - wholeBack);
                    }
                    c.AmmoOpenPoints += (int)Math.Min(int.MaxValue, restBack);
                    pointsRefunded += back;
                }
            }
            catch (Exception e)
            {
                ScLog.Once("train-finish-bow-refund", e);
            }
            ScLog.Out("training: " + m.Name + "'s bow session ended (" + why + ") after " + s.Done + " of " + s.Length + " ms (real): " + s.Fired + " arrow(s) fired in " + s.Strings + " string(s), "
                      + s.Handed + " handed out, " + s.Spent + " lost, " + s.Taken + " picked up by a player, " + outNow + " out: " + took + " taken back, " + notBack + " not back, "
                      + gone + " left lying despawned"
                      + (refund > 0 ? ", " + back + " point(s) of " + s.Paid + " back (" + refund + " unused less " + (refund - back) + " for the arrows not back; " + wholeBack
                                      + " bundle(s) to the stockpile, " + restBack + " to the open bundle)" : "")
                      + (pay && xp > 0 ? " - paid " + xp + " Shooting XP before multipliers" : pay ? " - nothing to pay" : " - not paid"));
            return paid;
        }

        /// <summary>The reason's word for the counts and the tell's key (scTrainWhy_&lt;word&gt;).</summary>
        public static string WhyKey(string why)
        {
            if (string.IsNullOrEmpty(why)) return "other";
            foreach (string k in new[] { "done", "stopped", "hurt", "sick", "down", "away", "gone", "gun", "maxed", "time", "ammo", "left", "reach" })
                if (why.StartsWith(k, StringComparison.Ordinal)) return k;
            return "other";
        }

        /// <summary>Death or leaving (ScCommunity.RecordDeath, Leave; her community in scope): the session goes, its credit refunded, nothing paid.</summary>
        public static void OnGone(Member m, string why)
        {
            if (m != null && m.Train != null) m.Train.Back = "";      // round PB1 part 2: no body to give it back to
            if (!Busy(m)) return;
            Finish(m, "left: " + why, false, false);
        }

        /// <summary>
        /// Round AS1 review: a record dropped by the ticker (an entity id reused, the missing-days purge; before RemoveMember): OnGone
        /// in her own community's scope (ScRegistry.Use(m)), so her credit not handed out goes back.
        /// </summary>
        public static void OnRecordDropped(Member m, string why)
        {
            if (!Busy(m)) return;
            try
            {
                using (ScRegistry.Use(m)) OnGone(m, why);
            }
            catch (Exception e)
            {
                ScLog.Once("train-record-dropped", e);
            }
        }

        internal static void ClearMemory(Session s)
        {
            s.AtUntil = -1f;
            s.RetryAt = 0f;
            s.NextClip = 0f;
            s.NextSwing = -1f;
            s.StandKnown = false;
            s.Arrived = false;
            s.WearItem = null;
            s.ClipUntil = -1f;
            s.StandFrom = -1f;
            s.BadStands = null;
            s.NoReach = false;
            s.ApproachFrom = -1f;
            s.SettleUntil = -1f;
            s.StandAimed = false;
            s.SettleMissed = false;
            s.DangerNext = -1f;
            s.Pending = 0;
            s.RouteLeftOut = null;                  // round PF1 review fix 6
            s.VisitLeftOut = null;
            s.TriedSpots = null;                    // round LT1
            s.ClipName = null;
            s.HeadwayGiveUps = 0;                   // round PL1
            s.NoReachWhy = null;
            s.StandWhere = null;
        }

        // ------------------------------------------------------------------ the tick (the server, 1 Hz, each community in scope) ----

        /// <summary>A danger pauses a session: a fight on her, an enemy near, a base attack.</summary>
        public static bool Paused(EntityAlive npc)
        {
            if (ScBaseAttack.Open) return true;
            return npc != null && (ScRangePractice.InFight(npc) || ScRangePractice.EnemyNear(npc));
        }

        /// <summary>Why a session ends now for reasons both kinds share (null: it goes on).</summary>
        public static string CommonEnd(Member m, EntityAlive npc)
        {
            if (m.Status != MemberStatus.Resident || ScMissing.IsMissing(m)) return "away from home";
            if (ScSafeArea.Holds(m)) return "the safe area order";                 // round SA1
            if (m.Injured) return "hurt";
            if (ScSickness.IsSick(m)) return "sick";
            if (ScDowned.RefuseVerb(m) || (npc != null && ScDowned.IsDown(npc))) return "down";
            return null;
        }

        /// <summary>
        /// Round FT2: each community's real clock for its sessions (ScRealClock: Time.unscaledTime, nothing while the game is
        /// paused, at most 5 s a step; a community with nobody online is not ticked, so its sessions wait) - one per community.
        /// </summary>
        private static readonly ScHomeState<ScRealClock> clocks = new ScHomeState<ScRealClock>();

        /// <summary>
        /// Round FT2: this tick's real ms of play for the community in scope (Tick sets it first; ScLatrine.TickJob reads it).
        /// </summary>
        internal static ulong StepMs { get; private set; }

        public static void Tick(World w)
        {
            if (w == null || !ScCommunity.IsHost || !ScRegistry.Loaded) return;
            try
            {
                // round FT2: every tick, so a step is never stale
                StepMs = StepToMs(clocks.Current.Step(Time.unscaledTime, ScRealClock.GamePaused()));
                ScActivityVoice.TickEnded();         // round vo13: the end lines of sessions that ended, said or dropped
                List<Member> busy = null;
                foreach (Member m in ScRegistry.Members.Values) if (Busy(m)) (busy ?? (busy = new List<Member>())).Add(m);
                if (busy == null) return;
                float now = Time.time;
                foreach (Member m in busy)
                {
                    try        // round AS1 review: one member's failure never starves the others
                    {
                        Session s = m.Train;
                        EntityAlive npc = ScCommunity.FindNpc(m.Id);
                        if (npc != null && npc.IsDead()) npc = null;
                        string end = CommonEnd(m, npc);
                        if (end != null) { Finish(m, end, true, true); continue; }
                        if (s.Kind == KindGym) TickGym(w, m, s, npc);
                        else if (s.Kind == KindRange) TickRange(w, m, s, npc, now);
                        else if (s.Kind == KindLatrine) ScLatrine.TickJob(w, m, s, npc);       // round LT1
                    }
                    catch (Exception e)
                    {
                        ScLog.Once("train-tick-member", e);
                    }
                }
            }
            catch (Exception e)
            {
                ScLog.Once("train-tick", e);
            }
        }

        private static void TickGym(World w, Member m, Session s, EntityAlive npc)
        {
            int lv = ScGym.Level();
            if (lv <= 0) { Finish(m, "gone: the gym no longer works", true, true); return; }
            bool stands = false;
            foreach (FacPiece f in GymPieces(ScRegistry.Community)) if (f.Pos == s.At && TrainsOf(f.Kind) == s.Trains) { stands = true; break; }
            if (!stands) { Finish(m, "gone: her piece no longer counts", true, true); return; }
            if (s.NoReach) { Finish(m, "reach: no spot beside her piece she can get to", true, true); return; }     // round AS1 review
            if (!CanLearn(m, s.Trains)) { Finish(m, "maxed", true, true); return; }
            bool working = npc != null && Time.time <= s.AtUntil && !Paused(npc);
            ulong before = s.Done, was = s.Elapsed;
            ScActivityVoice.Tick(npc, m.Id, ScActivityVoice.Gym, working, before > 0);    // round vo13: her start and during lines
            Accrue(s, StepMs, working, ScGym.XpAt(lv, ScConfig.GymSessionXp));          // round FT2: real time
            if (s.Done >= s.Length) { Finish(m, "done", true, true); return; }
            if (PastDeadline(s)) { Finish(m, "time: not finished in " + GymDeadlineFactor + " times its length", true, true); return; }
            // each minute trained (or waited): saved, and the clients' copy follows
            if (SaveDue(s, before, was)) ScRegistry.SaveAtomic();
        }

        private static void TickRange(World w, Member m, Session s, EntityAlive npc, float now)
        {
            if (s.IsBow) { TickBow(w, m, s, npc, now); return; }      // round AR1: a bow or crossbow session runs on its clock
            ScRangePractice.Bout live = npc != null ? ScRangePractice.BoutOf(npc.entityId) : null;
            RangeVoice(m, s, npc, live);                             // round vo13
            // round FT2: the stall's clock (Elapsed), real time - during a string too, as world time ran. FT2 review: not saved
            // on its own (a string's end saves; a crash loses at most the stall clock since then, which is harmless)
            Accrue(s, StepMs, false, 0);
            if (live != null && live.Assigned) return;               // a string is on (its end comes back through OnStringEnd)
            if (live != null) ScRangePractice.EndFor(npc.entityId, "assigned to the range");
            if (s.Fired >= s.Rounds) { Finish(m, "done", true, true); return; }
            if (!ScConfig.RangePractice || ScRange.Level() <= 0) { Finish(m, "gone: the range no longer works", true, true); return; }
            if (m.Skill(Skill.Shooting).Level >= Member.MaxStars) { Finish(m, "maxed", true, true); return; }
            if (Stalled(s, SessionMs(ScConfig.GymSessionMinutes))) { Finish(m, "time: no string fired for too long", true, true); return; }
            if (npc == null || now < s.RetryAt) return;              // not loaded: she waits
            ItemClass gun = ScAmmo.PairGun(npc);
            PracticeKind k = KindFor(gun);
            if (k == null || k.Id == BowId) { Finish(m, "gun: no weapon for the range in her hands now", true, true); return; }   // round AR1: a bow is its own session
            int have;
            ItemValue ammo = ScAmmoChoice.ResupplyAmmo(m, npc, gun, ScAmmo.RangedAction(gun), out have);
            if (ammo == null || ammo.IsEmpty() || ammo.ItemClass == null || ammo.ItemClass.GetItemName() != s.Ammo) { Finish(m, "gun: her gun or ammo changed", true, true); return; }
            if (have < 0) have = ScAmmo.Rounds(npc, gun);
            if (Paused(npc))
            {
                // round AS1 review: the ordinary resupply skips her while credit is left, so in danger her credit tops her up as it
                // would (rounds she fires in a fight are not training: only a string's practice rounds count as fired)
                GiveRounds(m, s, npc, ammo, DangerHandOut(have, ScConfig.XnpcResupplyBelow, ScConfig.XnpcResupplyAmmo, s.Rounds, s.Handed), "in danger");
                s.RetryAt = now + PausedRetrySeconds;
                return;
            }
            int size = StringSize(k.StringRounds(), s.Rounds, s.Fired);
            have += GiveRounds(m, s, npc, ammo, HandOut(size, ScConfig.XnpcResupplyBelow, have, s.Rounds, s.Handed), "for her next string");
            if (have <= 0)
            {
                if (s.Handed >= s.Rounds) { Finish(m, "ammo: every round handed out and none left", true, true); return; }
                s.RetryAt = now + RetrySeconds;                       // no room in her bag: tried again
                return;
            }
            string no = ScRangePractice.WhyNotShooter(m, npc, true);
            if (no != null) { s.RetryAt = now + RetrySeconds; ScLog.Verbose("training: no string for " + m.Name + " now: " + no); return; }
            FacPiece? t = FreeTarget(ScRegistry.Community, m.Id, s.At, true);
            if (t == null && EveryTargetLeftOut(ScRegistry.Community, s))
            {
                // round PF1 review fix 6: every target's spot was given up this session
                Finish(m, "reach: no target whose spot she can walk to (her route stops short)", true, true);
                return;
            }
            if (t == null) { s.RetryAt = now + RetrySeconds; return; }
            string why;
            if (!ScRangePractice.BeginAssigned(w, m, npc, t.Value, k, size, out why))
            {
                s.RetryAt = now + RetrySeconds;
                ScLog.Verbose("training: no string for " + m.Name + " at " + t.Value.Pos + ": " + why);
                return;
            }
            if (s.At != t.Value.Pos) { s.At = t.Value.Pos; ScRegistry.SaveAtomic(); }
        }

        /// <summary>
        /// Round vo13: a range session's activity lines - her start line as she first stands at her spot on a string of hers (the
        /// session's first: none fired yet), and the moments the task marked (a string's score, a reload, her arrows).
        /// </summary>
        private static void RangeVoice(Member m, Session s, EntityAlive npc, ScRangePractice.Bout live)
        {
            bool atSpot = live != null && live.Assigned && live.Phase == ScRangePractice.PhaseFire;
            ScActivityVoice.Tick(npc, m.Id, ScActivityVoice.Range, atSpot, s.Strings > 0);
        }

        /// <summary>
        /// Her rounds from the credit (counted in Handed), recorded as the resupply records its own (round AS1 review: a body that
        /// unloads before the next tick keeps them); saved. The rounds added. Round AR1: a bow session's arrows pay off what she is
        /// owed first; round AR1 review: never more than its BowCredit.
        /// </summary>
        private static int GiveRounds(Member m, Session s, EntityAlive npc, ItemValue ammo, int count, string what)
        {
            if (s.IsBow) count = Math.Min(count, BowCredit(s.Paid, s.Each, s.Handed, s.Spent, s.Taken));   // round AR1 review: never past what it paid
            int added = count > 0 ? ScAmmo.AddRounds(npc, ammo, count) : 0;
            if (added <= 0) return 0;
            s.Handed += added;
            if (s.IsBow) { s.Owed = Math.Max(0, s.Owed - added); arrowsHanded += added; }
            ScAmmo.Record(m, npc);
            ScLog.Out("training: " + m.Name + " is handed " + added + " " + s.Ammo + " " + what + " (" + s.Handed + (s.IsBow ? " handed out this session)" : " of " + s.Rounds + " handed out)"));
            ScRegistry.SaveAtomic();
            return added;
        }

        /// <summary>
        /// Round AR1: one tick of a bow session. Its clock (Accrue, as the gym's) runs while a string of hers is on and she is not
        /// paused; a string on runs to its end (past the clock too). Between strings: done at Length; the range, her Shooting, the
        /// stall rule and her weapon and ammo as a firearm session's; paused, the danger top-up (BowDangerHandOut); else the free
        /// hand-out (BowGive: the arrows lost, or up to a string's worth) and the next string (BeginAssigned with BowStringSize arrows).
        /// Round AR1 review: the string's ticks wait in Pending for its end (OnStringEnd); the hand-out comes only once nothing is in
        /// her way (WhyNotVisitor) and a lane is free, never past BowCredit; her arrows a player picked up are booked (Taken).
        /// </summary>
        private static void TickBow(World w, Member m, Session s, EntityAlive npc, float now)
        {
            s.Taken += ScRangePractice.TakeTaken(ScRegistry.CurrentId, m.Id);      // round AR1 review: her arrows a player picked up
            ScRangePractice.Bout live = npc != null ? ScRangePractice.BoutOf(npc.entityId) : null;
            if (live != null && !live.Assigned) { ScRangePractice.EndFor(npc.entityId, "assigned to the range"); live = null; }
            RangeVoice(m, s, npc, live);                             // round vo13
            // round AR1 review: a string's time waits for its end - OnStringEnd books it by the arrows it fired (BowStringTime), so a
            // string that fires nothing trains nothing and the stall rule still ends a session of them. Round FT2: real time; the
            // stall's clock (Elapsed) runs as world time ran, a string's time too, and a string that fired starts it again. FT2
            // review: saved when a string ends (Done changes there) and at shutdown, not for the stall's clock alone
            ulong got = Accrue(s, StepMs, live != null && !Paused(npc), 0);
            s.Done -= got;
            s.Pending = Math.Min(s.Length - s.Done, s.Pending + got);
            if (live != null) return;                                // a string is on (its end comes back through OnStringEnd)
            s.Pending = 0;
            if (s.Done >= s.Length) { Finish(m, "done", true, true); return; }
            if (!ScConfig.RangePractice || ScRange.Level() <= 0) { Finish(m, "gone: the range no longer works", true, true); return; }
            if (m.Skill(Skill.Shooting).Level >= Member.MaxStars) { Finish(m, "maxed", true, true); return; }
            // round FT2: the bow's own session length (it read GymSessionMinutes before)
            if (Stalled(s, SessionMs(ScConfig.RangeBowSessionMinutes))) { Finish(m, "time: no string fired for too long", true, true); return; }
            if (npc == null || now < s.RetryAt) return;              // not loaded: she waits
            ItemClass gun = ScAmmo.PairGun(npc);
            PracticeKind k = KindFor(gun);
            if (k == null || k.Id != BowId) { Finish(m, "gun: no bow or crossbow in her hands now", true, true); return; }
            int have;
            ItemValue ammo = ScAmmoChoice.ResupplyAmmo(m, npc, gun, ScAmmo.RangedAction(gun), out have);
            if (ammo == null || ammo.IsEmpty() || ammo.ItemClass == null || ammo.ItemClass.GetItemName() != s.Ammo) { Finish(m, "gun: her gun or ammo changed", true, true); return; }
            if (have < 0) have = ScRangePractice.ArrowsOf(npc, gun, ammo.type);
            if (Paused(npc))
            {
                // the AS1 review's danger top-up, for a bow: the ordinary resupply skips her (HasCredit), so her session hands her
                // arrows as it would - XnpcResupplyArrows once she holds fewer than XnpcResupplyBelow, at most once a
                // XnpcResupplyCooldown (round AR1 review: never past its BowCredit, and the ones not back come off its refund);
                // arrows she fires in a fight are not training
                if (DangerDue(s.DangerNext, now))
                {
                    int given = GiveRounds(m, s, npc, ammo, BowDangerHandOut(have, ScConfig.XnpcResupplyBelow, ScConfig.XnpcResupplyArrows, s.Owed), "in danger");
                    if (given > 0) s.DangerNext = now + Math.Max(0f, ScConfig.XnpcResupplyCooldown);
                }
                s.RetryAt = now + PausedRetrySeconds;
                return;
            }
            // a flaming or exploding arrow on her string (she reloaded one in a fight, or was handed her bow so): no practice with it
            if (!ScRangePractice.LoadedPlain(npc, gun)) { Finish(m, "gun: her bow is loaded with an arrow that is not plain", true, true); return; }
            // round AR1 review: arrows go to her only when a string can start - nothing in her way and a free lane first
            string no = ScRangePractice.WhyNotVisitor(m, npc);
            if (no != null) { s.RetryAt = now + RetrySeconds; ScLog.Verbose("training: no string for " + m.Name + " now: " + no); return; }
            FacPiece? t = FreeTarget(ScRegistry.Community, m.Id, s.At, true);
            if (t == null && EveryTargetLeftOut(ScRegistry.Community, s))
            {
                // round PF1 review fix 6: every target's spot was given up this session
                Finish(m, "reach: no target whose spot she can walk to (her route stops short)", true, true);
                return;
            }
            if (t == null) { s.RetryAt = now + RetrySeconds; return; }
            have += GiveRounds(m, s, npc, ammo, BowGive(k.StringRounds(), have, s.Owed), "for her next string");
            int size = BowStringSize(k.StringRounds(), have);
            if (size <= 0)
            {
                if (BowCredit(s.Paid, s.Each, s.Handed, s.Spent, s.Taken) <= 0) { Finish(m, "ammo: the session's arrows are used up", true, true); return; }
                s.RetryAt = now + RetrySeconds;                       // no room in her bag: tried again
                return;
            }
            no = ScRangePractice.WhyNotShooter(m, npc, true, k);
            if (no != null) { s.RetryAt = now + RetrySeconds; ScLog.Verbose("training: no string for " + m.Name + " now: " + no); return; }
            string why;
            if (!ScRangePractice.BeginAssigned(w, m, npc, t.Value, k, size, out why))
            {
                s.RetryAt = now + RetrySeconds;
                ScLog.Verbose("training: no string for " + m.Name + " at " + t.Value.Pos + ": " + why);
                return;
            }
            if (s.At != t.Value.Pos) { s.At = t.Value.Pos; ScRegistry.SaveAtomic(); }
        }

        /// <summary>
        /// ScRangePractice.End, an assigned bout (her string) over, the bout's community in scope: its practice rounds count as fired
        /// (never past the rounds bought), its score is kept, the next string waits a moment. End saves when it fired.
        /// Round AR1: a bow string's arrows not collected at the target are owed to her (Lost), replaced before the next string.
        /// Round AR1 review: they are Spent too, and the string's time (Pending) is booked by the arrows it fired.
        /// </summary>
        public static void OnStringEnd(ScRangePractice.Bout b, string why)
        {
            if (b == null) return;
            Member m = ScRegistry.GetMember(b.MemberId);
            Session s = RangeOf(m);
            if (s == null) return;
            int shots = Math.Max(0, b.Shots);
            s.Fired = s.IsBow ? s.Fired + shots : Math.Min(s.Rounds, s.Fired + shots);
            if (s.IsBow) BookBowString(s, shots, b.Collected, b.StringRounds);
            if (shots > 0)
            {
                s.LastShots = shots;
                s.LastHits = Math.Min(Math.Max(0, b.Hits), shots);
                s.Strings++;
                stringsFired++;
                s.Elapsed = 0;                                       // round FT2: the stall's clock starts again
            }
            s.RetryAt = Time.time + NextWait(why);      // round AS1 review: "string done (the visit ran long)" too
            ScLog.Out("training: " + m.Name + "'s string ended (" + why + "): " + s.LastHits + " of " + shots + " on target (score "
                      + Score(b.Hits, shots).ToString("0.00", CultureInfo.InvariantCulture) + "), "
                      + (s.IsBow ? s.Fired + " arrow(s) fired, " + b.Collected + " collected, " + s.Owed + " owed" : s.Fired + " of " + s.Rounds + " fired"));
        }

        /// <summary>
        /// Round AR1 review, pure: a bow string's end on its session - the arrows it lost (fired, not collected) are owed to her and
        /// spent by the session (BowOut), and its time (Pending) is booked by the arrows it fired (BowStringTime: none for a string
        /// that fired nothing), never past the session's length.
        /// </summary>
        public static void BookBowString(Session s, int shots, int collected, int size)
        {
            if (s == null) return;
            int lost = Lost(shots, collected);
            s.Owed += lost;
            s.Spent += lost;
            s.Done = Math.Min(s.Length, s.Done + BowStringTime(s.Pending, shots, size));
            s.Pending = 0;
        }

        // ------------------------------------------------------------------ the gym task's side (UAITaskGymSessionSC) ----

        /// <summary>The task, at a bench, a bar or a treadmill: a warm-up or a stretch clip each ClipEverySeconds (no clip: she just stands).</summary>
        public static void GymClip(EntityAlive self, Session s)
        {
            if (s == null || Time.time < s.NextClip) return;
            s.NextClip = Time.time + ClipEverySeconds;
            float secs;
            string why;
            string id = GymClips[s.ClipTurn++ % GymClips.Length];
            if (PlayClip(self, id, out secs, out why))
            {
                clipsPlayed++;
                // round AS1 review: the clip's busy action takes the task over while it plays - she is still at her piece
                float now = Time.time;
                s.ClipUntil = now + Math.Max(0f, secs);
                s.AtUntil = ClipMark(s.AtUntil, now, secs);
            }
            else { clipsFailed++; ScLog.Verbose("training: no " + id + " clip for " + self.EntityName + ": " + why); }
        }

        /// <summary>
        /// The task, at a bag: one swing (EntityAlive.Attack(false) / Attack(true), SCore's pair) each SwingSeconds - only with a melee
        /// weapon or bare hands in her hand, and nobody else within SwingClearMeters of the bag. Round PB1 part 2: a resident holding
        /// her gun gets her pair's melee weapon for the session once she stands at the bag (ScArms.GymDraw, from the hand rule) -
        /// bare hands when her pair has none - and her pair's gun back at its end (ScArms.GymBack: not when her hand changed in between,
        /// her pair has no gun now, or the equip refused it 3 times); until the swap she
        /// does not swing (the session pays the same). The bag takes no damage from her (BlockScPunchingBag), the
        /// weapon no wear (put back after each swing), and each swing sways the bag (ScBagSway.TraineeSwing).
        /// </summary>
        public static void GymSwing(EntityAlive self, Session s)
        {
            if (s == null || Time.time < s.NextSwing) return;
            s.NextSwing = Time.time + SwingSeconds;
            ItemValue held = self.inventory != null ? self.inventory.holdingItemItemValue : null;
            ItemClass ic = held != null && !held.IsEmpty() ? held.ItemClass : self.inventory != null ? self.inventory.holdingItem : null;
            if (!Melee(ic)) return;
            if (self.IsHoldingItemInUse(0)) return;
            try
            {
                var box = new Bounds(s.Face, Vector3.one * SwingClearMeters * 2f);
                List<Entity> near = self.world.GetEntitiesInBounds(self, box, true);
                if (near != null) foreach (Entity e in near) if (e is EntityAlive && e != self) return;
            }
            catch (Exception e)
            {
                ScLog.Once("train-swing-near", e);
                return;
            }
            KeepWear(self, s);
            self.Attack(false);
            self.Attack(true);
            swings++;
            KeepWear(self, s);
            ScBagSway.TraineeSwing(self, s.At);
        }

        /// <summary>A melee weapon or bare hands: its first action a melee one, not ranged.</summary>
        public static bool Melee(ItemClass ic)
        {
            if (ic == null || ic.Actions == null || ic.Actions.Length == 0 || ic.Actions[0] == null) return false;
            ItemAction a = ic.Actions[0];
            return !(a is ItemActionRanged) && (a is ItemActionDynamicMelee || a is ItemActionMelee);
        }

        /// <summary>The bag's swings wear nothing: the held item's UseTimes goes back to its mark (ScRangePractice.KeepWear's rule).</summary>
        private static void KeepWear(EntityAlive self, Session s)
        {
            ItemValue held = self.inventory != null ? self.inventory.holdingItemItemValue : null;
            if (held == null || held.IsEmpty()) { s.WearItem = null; return; }
            if (!ReferenceEquals(held, s.WearItem)) { s.WearItem = held; s.WearMark = held.UseTimes; return; }
            if (held.UseTimes > s.WearMark) held.UseTimes = s.WearMark;
            else s.WearMark = held.UseTimes;
        }

        /// <summary>BlockScPunchingBag: is this entity a member training at the bag at this position (its parent)?</summary>
        public static bool TrainsAtBag(int entityId, Vector3i parent)
        {
            Session s = GymOf(entityId);
            return s != null && s.Trains == TrainBoth && s.At == parent;
        }

        // ------------------------------------------------------------------ listed clips (0-XNPCCore, by reflection) ----

        private static bool clipBound, clipOk;
        private static Type avatarType;
        private static MethodInfo clipStart, clipEnd;
        private static PropertyInfo clipProbing;

        /// <summary>
        /// 0-XNPCCore's AvatarSdcsNpcController.SdcsStartListedClip(string clipId, bool secondsGiven, float seconds, out row, out clip,
        /// out float playSeconds, bool ordered) and IsAnimProbing, bound by name and shape once; logged once when missing (no clip
        /// then: she looks on for a few seconds instead).
        /// </summary>
        public static bool BindClips()
        {
            if (clipBound) return clipOk;
            clipBound = true;
            try
            {
                avatarType = ScTypes.Find("AvatarSdcsNpcController");
                if (avatarType != null)
                {
                    foreach (MethodInfo mi in avatarType.GetMethods(BindingFlags.Public | BindingFlags.Instance))
                    {
                        if (mi.Name != "SdcsStartListedClip" || mi.ReturnType != typeof(string)) continue;
                        ParameterInfo[] ps = mi.GetParameters();
                        if (ps.Length == 7 && ps[0].ParameterType == typeof(string) && ps[1].ParameterType == typeof(bool) && ps[2].ParameterType == typeof(float)
                            && ps[3].IsOut && ps[4].IsOut && ps[5].IsOut && ps[5].ParameterType == typeof(float).MakeByRefType() && ps[6].ParameterType == typeof(bool))
                        {
                            clipStart = mi;
                            break;
                        }
                    }
                    clipProbing = avatarType.GetProperty("IsAnimProbing", BindingFlags.Public | BindingFlags.Instance);
                    // round AS1 review: ends the clip on her now, if its profile lets an order end it (null: not offered - the clip runs out)
                    MethodInfo end = avatarType.GetMethod("SdcsEndClipOnOrder", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
                    clipEnd = end != null && end.ReturnType == typeof(bool) ? end : null;
                }
                clipOk = clipStart != null;
            }
            catch (Exception e)
            {
                ScLog.Once("train-clip-bind", e);
                clipOk = false;
            }
            if (clipOk) ScLog.Out("training: 0-XNPCCore's listed clips bound (AvatarSdcsNpcController.SdcsStartListedClip) - warm-ups, stretches and the range's emotes play");
            else ScLog.Warn("training: 0-XNPCCore's AvatarSdcsNpcController.SdcsStartListedClip(string, bool, float, out row, out clip, out float, bool) was not found - no warm-up, stretch or range emote plays (she looks on a few seconds instead)");
            return clipOk;
        }

        /// <summary>
        /// One of 0-XNPCCore's listed clips on her body (its own length). False (why) when it cannot play: not bound, not an SDCS body,
        /// a clip already on, its own refusal. Round AR1: forSeconds 0 or more plays it that long (PlayClipFor).
        /// </summary>
        public static bool PlayClip(EntityAlive npc, string clipId, out float seconds, out string why, float forSeconds = -1f)
        {
            seconds = 0f;
            why = null;
            bool secondsGiven = forSeconds >= 0f;
            if (!BindClips()) { why = "the clip API is not bound"; return false; }
            try
            {
                object ac = npc != null && npc.emodel != null ? npc.emodel.avatarController : null;
                if (ac == null || !avatarType.IsInstanceOfType(ac)) { why = "not a 0-XNPCCore body"; return false; }
                if (clipProbing != null && clipProbing.GetValue(ac, null) is bool on && on) { why = "a clip is playing"; return false; }
                object[] args = { clipId, secondsGiven, secondsGiven ? forSeconds : 0f, null, null, 0f, false };
                string err = clipStart.Invoke(ac, args) as string;
                if (err != null) { why = err; return false; }
                seconds = args[5] is float f ? f : 0f;
                return true;
            }
            catch (Exception e)
            {
                ScLog.Once("train-clip-play", e);
                why = e.GetType().Name;
                return false;
            }
        }

        /// <summary>Round AS1 review: a session's end with our own clip still on her - 0-XNPCCore's SdcsEndClipOnOrder, when it has one.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void EndOwnClip(EntityAlive npc, Session s)
        {
            try
            {
                if (!ClipHolds(s.ClipUntil, Time.time) || !BindClips() || clipEnd == null) return;
                object ac = npc.emodel != null ? npc.emodel.avatarController : null;
                if (ac != null && avatarType.IsInstanceOfType(ac)) clipEnd.Invoke(ac, null);
            }
            catch (Exception e)
            {
                ScLog.Once("train-clip-end", e);
            }
        }

        /// <summary>Round AR1: PlayClip for a given time (a looping clip, as the gather clips are: it plays that long, within the clip's own cap).</summary>
        public static bool PlayClipFor(EntityAlive npc, string clipId, float forSeconds, out float seconds, out string why)
        {
            return PlayClip(npc, clipId, out seconds, out why, Math.Max(0f, forSeconds));
        }

        /// <summary>The visit's emote for a string (by its score); false when none played. seconds: how long it plays.</summary>
        public static bool PlayEmote(EntityAlive self, int hits, int shots, double roll, out string clip, out float seconds)
        {
            clip = PickEmote(Band(Score(hits, shots), ScConfig.RangeScoreGood, ScConfig.RangeScoreOk), roll);
            string why;
            bool ok = PlayClip(self, clip, out seconds, out why);
            if (ok) clipsPlayed++;
            else { clipsFailed++; ScLog.Verbose("training: no " + clip + " emote for " + (self != null ? self.EntityName : "?") + ": " + why); }
            return ok;
        }

        // ------------------------------------------------------------------ what the window shows (any caller, a client's copy too) ----

        /// <summary>
        /// The member's status for a session: "Training Fighting (9 min left)" / "At the range (232 rounds left, last string: 24 of 30
        /// on target)"; brief (the list row): "Training (9 min)" / "At the range (232 left)". Null without a session.
        /// </summary>
        public static string StatusText(Member m, bool brief)
        {
            Session s = m != null ? m.Train : null;
            if (s == null || s.Kind == KindNone) return null;
            if (s.Kind == KindLatrine)                               // round LT1: "Cleaning the latrines (3 min left)"
            {
                int left = MinutesLeft(s);
                return string.Format(Localization.Get(brief ? "scStLatCleanBrief" : "scStLatClean"), left);
            }
            if (s.Kind == KindGym)
            {
                int left = MinutesLeft(s);
                return brief ? string.Format(Localization.Get("scStTrainGymBrief"), left) : string.Format(Localization.Get("scStTrainGym"), TrainsText(s.Trains), left);
            }
            if (s.IsBow)                                             // round AR1: a bow session's minutes left
            {
                int mins = MinutesLeft(s);
                if (brief) return string.Format(Localization.Get("scStTrainBowBrief"), mins);
                return s.LastShots > 0 ? string.Format(Localization.Get("scStTrainBowLast"), mins, s.LastHits, s.LastShots)
                                       : string.Format(Localization.Get("scStTrainBow"), mins);
            }
            int roundsLeft = Math.Max(0, s.Rounds - s.Fired);
            if (brief) return string.Format(Localization.Get("scStTrainRangeBrief"), roundsLeft);
            return s.LastShots > 0 ? string.Format(Localization.Get("scStTrainRangeLast"), roundsLeft, s.LastHits, s.LastShots)
                                   : string.Format(Localization.Get("scStTrainRange"), roundsLeft);
        }

        /// <summary>The Gym's or the Range's About line: who trains there now ("" nobody).</summary>
        public static string NowLine(int kind)
        {
            if (!ScRegistry.Ready) return "";
            var parts = new List<string>();
            foreach (Member m in ScRegistry.Members.Values)
            {
                Session s = m.Train;
                if (s == null || s.Kind != kind) continue;
                if (kind == KindGym) parts.Add(string.Format(Localization.Get("scUiFacTrainEntryGym"), m.Name, TrainsText(s.Trains), MinutesLeft(s)));
                else if (s.IsBow && s.LastShots > 0) parts.Add(string.Format(Localization.Get("scUiFacTrainEntryBowLast"), m.Name, MinutesLeft(s), s.LastHits, s.LastShots));
                // round AR1
                else if (s.IsBow) parts.Add(string.Format(Localization.Get("scUiFacTrainEntryBow"), m.Name, MinutesLeft(s)));
                else if (s.LastShots > 0) parts.Add(string.Format(Localization.Get("scUiFacTrainEntryRangeLast"), m.Name, s.Fired, s.Rounds, s.LastHits, s.LastShots));
                else parts.Add(string.Format(Localization.Get("scUiFacTrainEntryRange"), m.Name, s.Fired, s.Rounds));
            }
            if (parts.Count == 0) return "";
            return string.Format(Localization.Get(kind == KindGym ? "scUiFacTrainNowGym" : "scUiFacTrainNowRange"), string.Join(", ", parts.ToArray()));
        }

        // ------------------------------------------------------------------ console ----

        /// <summary>sc facility's training line.</summary>
        public static string ConsoleLine()
        {
            var ends = new StringBuilder();
            foreach (KeyValuePair<string, int> kv in endWhys) ends.Append(ends.Length > 0 ? ", " : "").Append(kv.Key).Append(' ').Append(kv.Value);
            return "training: this session " + sessionsStarted + " started, " + sessionsDone + " done, " + sessionsStopped + " stopped, " + sessionsEnded + " ended early, "
                   + stringsFired + " string(s), " + roundsRefunded + " round(s) refunded, bow sessions " + arrowsHanded + " arrow(s) handed out, " + arrowsBack + " taken back at the end, "
                   + arrowsNotBack + " not back (" + pointsCharged + " point(s) off the refunds) and " + pointsRefunded + " point(s) refunded, clips " + clipsPlayed + " played / " + clipsFailed + " not, " + swings + " swing(s)"
                   + ", the bag's melee weapon (or bare hands) taken " + bagDraws + " time(s), the gun back " + bagBacks + " (given up " + bagBacksDropped + "); clips "
                   + (clipBound ? (clipOk ? "bound" : "NOT BOUND") : "not tried yet") + (ends.Length > 0 ? "; ends: " + ends : "");
        }

        /// <summary>sc facility train [stop [&lt;member&gt;]]: the sessions now; stop one or all.</summary>
        public static void ConsoleCmd(List<string> p, Func<string, Member> find, Action<string> output)
        {
            if (!ScCommunity.IsHost || !ScRegistry.Loaded) { output("[SC] training runs on the host, with a community loaded"); return; }
            string a = p.Count > 2 ? p[2].ToLowerInvariant() : "";
            if (a == "stop")
            {
                Member sm = p.Count > 3 ? find(p[3]) : null;
                if (p.Count > 3 && sm == null) { output("[SC] usage: sc facility train [stop [<id|name>]]"); return; }
                var stop = new List<Member>();
                foreach (Member m in ScRegistry.Members.Values) if (Busy(m) && (sm == null || m.Id == sm.Id)) stop.Add(m);
                foreach (Member m in stop) { string msg; Stop(m, null, out msg); output("[SC] " + msg); }
                output("[SC] " + stop.Count + " session(s) stopped");
                return;
            }
            if (a.Length > 0) { output("[SC] usage: sc facility train [stop [<id|name>]]"); return; }
            output("[SC] " + ConsoleLine());
            output("[SC] gym assign: " + (WhyNotGym() ?? "ready") + "; range assign: " + (WhyNotRange() ?? "ready") + "; daily cap " + (ScConfig.TrainSessionsPerDay > 0 ? ScConfig.TrainSessionsPerDay.ToString(CultureInfo.InvariantCulture) : "none"));
            output("[SC] " + ScBagSway.Report());              // round PB1 part 2: this machine's counts (the host's)
            foreach (Member m in ScRegistry.Members.Values)
            {
                Session s = m.Train;
                if (s != null && s.Back.Length > 0 && (s.Kind == KindNone || BagAt(m) == null))     // round PB1 part 2
                    output("[SC]   " + m.Name + ": " + s.Back + " to give back after the bag's melee swap");
                if (s == null || s.Kind == KindNone) continue;
                EntityAlive npc = ScCommunity.FindNpc(m.Id);
                if (s.Kind == KindLatrine)                            // round LT1
                    output("[SC]   " + m.Name + ": " + ScLatrine.JobLine(m, s, npc));
                else if (s.Kind == KindGym)
                    output("[SC]   " + m.Name + ": gym, " + TrainsText(s.Trains) + " on the " + s.Piece + " at " + s.At + ", " + s.Done + "/" + s.Length + " ms (" + MinutesLeft(s) + " min left; "
                           + s.Elapsed / 1000UL + " of " + (ulong)GymDeadlineFactor * s.Length / 1000UL + " s to its deadline), "
                           + GymXp(s).ToString("0.##", CultureInfo.InvariantCulture) + " XP so far, " + (Time.time <= s.AtUntil ? "at the piece" : "not at the piece")
                           + (npc != null && Paused(npc) ? ", PAUSED (danger)" : "") + "; train=" + s.Encode());
                else if (s.IsBow)                                     // round AR1
                    output("[SC]   " + m.Name + ": bow, target " + s.Atn() + ", " + s.Done + "/" + s.Length + " ms (" + MinutesLeft(s) + " min left; " + s.Pending + " on the string now; "
                           + s.Elapsed / 1000UL + " s since her last string), "
                           + s.Fired + " arrow(s) fired, " + s.Handed + " handed out, " + s.Spent + " lost, " + s.Taken + " picked up by a player, " + BowOut(s.Handed, s.Spent, s.Taken)
                           + " out (" + BowCredit(s.Paid, s.Each, s.Handed, s.Spent, s.Taken) + " more can be handed), " + s.Owed + " owed, " + s.Strings + " string(s), last " + s.LastHits
                           + "/" + s.LastShots + ", " + s.Ammo + ", " + s.Paid + " point(s) paid (" + BowRefund(s.Paid, s.Done, s.Length) + " unused now, less the worth of the arrows out she no longer has), "
                           + BowXp(ScGym.XpAt(s.Level, ScConfig.RangeAssignXp), s.Done, s.Length) + " XP so far, "
                           + ScRangePractice.ArrowCount(m.Id) + " arrow(s) of hers out; string live: " + (npc != null && ScRangePractice.BoutOf(npc.entityId) != null ? "yes" : "no")
                           + (npc != null && Paused(npc) ? ", PAUSED (danger)" : "") + "; train=" + s.Encode());
                else
                    output("[SC]   " + m.Name + ": range, target " + s.Atn() + ", " + s.Fired + "/" + s.Rounds + " fired, " + s.Handed + " handed out, " + s.Strings + " string(s) ("
                           + s.Elapsed / 1000UL + " s since the last), last "
                           + s.LastHits + "/" + s.LastShots + ", " + s.Ammo + " at " + ScCategories.PointsText(s.Each) + "; string live: "
                           + (npc != null && ScRangePractice.BoutOf(npc.entityId) != null ? "yes" : "no") + "; train=" + s.Encode());
            }
        }

        /// <summary>A position for the log ("any" for zero).</summary>
        internal static string Atn(this Session s) { return s.At == Vector3i.zero ? "any" : s.At.ToString(); }
    }
}
