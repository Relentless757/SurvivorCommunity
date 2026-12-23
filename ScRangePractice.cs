using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FA3b (2026-12-02; FACILITIES_PLAN.md section 2g's Practice row, revision 2; decisions 36-38; BOUNDS_POWER_RANGE_RESEARCH.md
    /// section C, option a): live target practice at the Range.
    ///  - A BOUT: by day, a free resident at home with a firearm (her pair gun: finite ammo, not a bow, crossbow or launcher) and
    ///    RangeBoutMinRounds rounds walks to a spot in a target's lane - a standable lane cell RangeDistBase + RangeDistPerStar x her
    ///    Shooting stars out at most (from RangeStandMin, up to the lane's end; a random one of those, the lane's own nearest spot when
    ///    none is in her reach) - checks the line with a Voxel.Raycast from her eye to the target (a block in it ends the bout; a
    ///    person in it holds her fire), and fires up to RangeBoutRounds rounds at it, one each RangeShotSeconds at most, through
    ///    SCore's own position-target path (SetLookPosition, RotateTo, EntityAlive.Attack(false) / Attack(true): the vanilla
    ///    UseHoldingItem -> ItemActionRanged.ExecuteAction every NPC gun fires through). Her Shooting stars' aim error scatters the
    ///    shots (ScShooting.Aim, with the distance to the target: AimDistance). Real rounds from her bag (ScAmmo tops her up at
    ///    home); real gunfire, which the dead hear. The UAI action is SCResident's ScRangePractice (Config/utilityai.xml, 3.77:
    ///    under every fight, flee, travel and the leash, under RoutineWalk 3.8, over small talk, the campfire and the roam); the
    ///    task is UAI.UAITaskRangePracticeSC (UaiPractice.cs).
    ///  - GUARDS: practice shots do no block damage (Patch_PracticeHit, on ItemActionAttack.Hit). The guard's scope is the BOUT,
    ///    not one call (the fix round's MAJOR 1: a burst gun fires its 2nd..Nth round from ItemActionRanged.OnHoldingUpdate on
    ///    later frames): every hit from her firearm while her bout is at its spot (PhaseFire) and she is in no fight (no live
    ///    attack or revenge target: InFight) - a hit on a block or the terrain runs with vanilla's own BlockDamagePercent /
    ///    TerrainDamagePercent at 0 (no damage, the impact effect and sound kept), and a hit on any entity that is not an enemy
    ///    (Enemy: a zombie, a hostile animal, a raider, or an NPC SCore's IsEnemy names her enemy - a hostile survivor) is
    ///    skipped - a player, a member, a trader, a pet, a vehicle, a drone or a turret takes nothing. The burst her own pull
    ///    started is marked as practice's (the re-check's minor A: MarkBurst, OwnBurst): its rounds stay guarded even when a fight
    ///    starts mid-burst, and the first of them with a fight on stops it (StopMidRound) - the fight's first pull starts a clean
    ///    burst of its own, never guarded. A fight ends the bout; a bout that ends or leaves its spot (shoved, or another action
    ///    taking her: the task's Stop, the re-check's minor B) stops practice's burst whatever is on her (StopOwnBurst), so no
    ///    practice round flies unguarded. Every other hit in the game, hers in a fight included, is untouched. If Harmony shows
    ///    the guard is not on Hit, no bout starts (GuardInPlace).
    ///    No bout starts while an enemy is near (SCore's IsEnemyNearby at 15 m, a live foe within 30 m), and one ends at once
    ///    when one comes: the action's EnemyNotNear 15, the task's own test before every shot, and the 1 Hz tick. One shooter
    ///    per target. By day only.
    ///  - ROUNDS: counted as fired - the drops of the gun's magazine - so a burst gun's rounds count once each; the next pull
    ///    waits for a running burst to finish, and a stale finished burst is cleared first (no dud pull). Real rounds are spent
    ///    (decision 36); the gun's wear is not (KeepWear puts back the UseTimes practice added, on the very gun she held).
    ///  - HAND: a bout that drew her gun over her pair's melee weapon (ScArms.PracticeDraw) leaves a swap back (NoteBack) for
    ///    ScArms to make once she is free of fights, whatever ended the bout.
    ///  - WHO: automatic daily slots - RangeAutoBouts a day for each target with a lane in the range, RangeAutoGapSeconds apart, the
    ///    lowest Shooting first among the residents who can practice and have not fired a bout today; a slot is used when its bout
    ///    starts, fired or not (a bout that cannot fire never loops all day) - plus the Range row's Target practice (once a day,
    ///    facday=practice:D), which starts a bout now at each free target for the lowest-Shooting ones, on top of the slots. A
    ///    member whose bout ended unfired today goes after everyone else (UnfiredLast), for the slots and Target practice alike,
    ///    so one member cannot burn them all. The day's count of automatic bouts and the unfired marks live in memory (a reload
    ///    mid-day can start a few more).
    ///  - XP (decision 38): a bout that fired at least one round notes the day (ScRange.NoteBout: facday=bout.&lt;member id&gt;:D,
    ///    saved, sent to clients with the rest of facday=), and the next rollover pays the Range's Shooting XP once (ScRange.Daily).
    ///  - BOWS (round AR1, 2026-12-03; decisions 97-99): an assigned string of a bow or crossbow session (ScTraining, BowPractice)
    ///    runs on the same bout. A bow is drawn (Attack(false)), held RangeBowDrawSeconds and let go (Attack(true): DrawUpdate); a
    ///    crossbow fires on the press, as SCore's pair does. Her look point is raised by the arrow's drop over the distance
    ///    (DropMeters, from the velocity and gravity vanilla's ProjectileMoveScript.Fire works out for her bow and arrow), and
    ///    her Shooting stars scatter it as any launcher shot (ScShooting.AimLauncher, with AimDistance). Each arrow that leaves
    ///    her bow on a practice pull is registered (Register: the projectiles that left ItemActionDataLauncher.projectileTs on
    ///    that pull); the guard covers a registered arrow until it lands - after the string has ended too - by the hit point
    ///    (ArrowLanding: her registered arrow in flight there). At the target after the string she collects her arrows lying
    ///    within RangeBowCollectMeters of it into her bag (CollectStep: a gather clip) and the rest of hers despawn, with no item
    ///    dropped (Despawn: ProjectileID -1 first, so ProjectileMoveScript.OnDestroy drops nothing); the tick despawns any she
    ///    left (ArrowKeepSeconds), and the session's end and the world's shutdown despawn the rest.
    ///    Multiplayer: no packet is added. A client simulates the arrow's flight from NetPackageItemActionEffects; with the shooter
    ///    remote there, it dies at its first impact (ProjectileMoveScript.checkCollision: no Hit, no sticky arrow, SetState Dead),
    ///    so a client never sees a stuck practice arrow; the stuck ones exist only on the server, where they are collected or
    ///    despawned.
    /// Host only (the AI and the shot run there); the shots reach every client through vanilla's ItemActionEffectsServer
    /// (NetPackageItemActionEffects), the impacts through SpawnParticleEffectServer. Main thread. Bouts are per session: a world
    /// load starts with none.
    /// </summary>
    public static class ScRangePractice
    {
        /// <summary>A member's bout day in Community.FacDays (facday=bout.&lt;id&gt;:D).</summary>
        public const string BoutPrefix = "bout.";
        public const int PhaseWalk = 0, PhaseFire = 1;
        /// <summary>Round AS1: an assigned bout's string is fired - she walks up to her target, looks at it and plays an emote by its score.</summary>
        public const int PhaseVisit = 2;
        /// <summary>Round AS1: the visit's walk and look have this long (past RangeWalkSeconds) before the string just ends.</summary>
        public const float VisitExtraSeconds = 20f;
        /// <summary>She is at her spot within this many meters (flat).</summary>
        public const float ArriveMeters = 0.9f;
        /// <summary>A bout whose task has not run for this long (another action took her) ends.</summary>
        public const float TaskLostSeconds = 6f;
        /// <summary>She fires only while turned to the target within this many degrees.</summary>
        public const float FaceDegrees = 12f;
        /// <summary>SCore's IsEnemyNearby distance (EnemyNotNear 15 on the action, ScSocial's own test).</summary>
        public const float EnemyNearMeters = 15f;
        /// <summary>A live foe within this range (ScCommunity.LiveFoe, ScSocial's FightRange) ends a bout too.</summary>
        public const float FoeMeters = 30f;
        /// <summary>SCore's CurrentOrder cvar for Stay (ScOrders): a resident told to stay does not walk off to practice.</summary>
        private const int OrderStay = 2;
        /// <summary>A swap back to her melee weapon waits this long for her to be free of fights, then is dropped (she keeps the gun).</summary>
        public const float BackSeconds = 300f;
        /// <summary>A burst still marked running this long after her pull is stopped (a body whose OnHoldingUpdate never fires it).</summary>
        public const float BurstWaitSeconds = 3f;
        /// <summary>Round AR1: a bow string's time at the spot is at least this many seconds an arrow (a draw and a reload each).</summary>
        public const float BowSecondsPerArrow = 8f;
        /// <summary>Round AR1: the guard covers a registered arrow in flight this long after its release (vanilla's arrows live 14 s).</summary>
        public const float ArrowCoverSeconds = 20f;
        /// <summary>
        /// Round AR1: an arrow of hers still lying this long after its release despawns (vanilla's own stuck arrows go at 180 s) - at
        /// least; a longer string keeps its arrows until its visit can be over (KeepSeconds).
        /// </summary>
        public const float ArrowKeepSeconds = 150f;
        /// <summary>Round AR1: a hit is her arrow's landing when the arrow is within one physics step of it plus this slack (meters).</summary>
        public const float LandingSlack = 1.5f;
        /// <summary>Round AR1: the longest a drawn bow waits for a clear shot after its draw before the draw is let down.</summary>
        public const float DrawWaitSeconds = 4f;
        /// <summary>Round AR1: the gather clips at the target (0-XNPCCore's listed clips, looping: played GatherSeconds).</summary>
        public static readonly string[] GatherClips = { "gather1", "gather2", "gather3" };
        public const float GatherSeconds = 3f;

        /// <summary>One bout: her body and record, the target, her spot and the aim point, what she fired, the clocks.</summary>
        public sealed class Bout
        {
            public int Entity, MemberId, Cid;
            public string Name = "";
            public Vector3i Target, Feet;
            public int Dist, Lane, Stars;
            public bool Back, FromTab;
            /// <summary>Where she stands (the spot cell's floor center) and what she aims at (the target's middle).</summary>
            public Vector3 Stand, Aim;
            public int Phase = PhaseWalk;
            public int Shots, LastMeta = -1, GunType = -1;
            public float Started, ArrivedAt = -1f, LastTask = -1f, NextShot, LastPull = -1f;
            /// <summary>
            /// The final-delta nits 1 and 2: when she last left her spot (LeaveFire; -1 never) - the walk's limit counts from there,
            /// not from the bout's start - and her first arrival (Arrive; -1 not yet) - the bout's time at the spot counts from
            /// there, however often she leaves and comes back (ArrivedAt, the latest, times her draw and a leftover burst).
            /// </summary>
            public float WalkFrom = -1f, FirstArrivedAt = -1f;
            /// <summary>KeepWear: the gun (this very ItemValue) and its UseTimes when practice first saw it in her hand.</summary>
            public ItemValue WearGun;
            public float WearMark;
            /// <summary>ScArms.PracticeDraw drew her gun for this bout (DrawnType), over her pair's melee weapon (BackToMelee).</summary>
            public bool Drew, BackToMelee;
            public int DrawnType = -1;
            /// <summary>
            /// The re-check's minor A: the burst her own pull started (Fire: MarkBurst) - the gun's data and action, its key (the
            /// magazine plus the burst's count: the same on each of its rounds, KeyOf) and the latest a round of it can fire
            /// (BurstUntil). Its rounds are practice's, a fight on or not. BurstStopped: the guard stopped it in the middle of a round
            /// (StopMidRound) - that round's other rays (BurstStopShot, BurstStopMeta) are still guarded.
            /// </summary>
            public ItemActionRanged.ItemActionDataRanged Burst;
            public ItemActionRanged BurstAction;
            public int BurstKey, BurstStopMeta;
            public float BurstUntil, BurstStopShot;
            public bool BurstStopped;
            /// <summary>Set by the task (a blocked line, no gun drawn, an enemy): the tick ends the bout with it.</summary>
            public string EndWhy;
            public string Origin = "";
            /// <summary>
            /// Round AS1: a string of an assigned range session (ScTraining) - its rounds (StringRounds, in place of RangeBoutRounds), its
            /// weapon kind, the hits on her target so far (Patch_PracticeHit: once a round, HitFrame and HitMeta), and the visit after it
            /// (PhaseVisit: where she stands at the target, since when, when she got there, when her emote ends).
            /// </summary>
            public bool Assigned;
            public int StringRounds;
            public PracticeKind Kind;
            public int Hits, HitFrame = -1, HitMeta = int.MinValue;
            public Vector3 VisitStand;
            public float VisitFrom = -1f, VisitArrived = -1f, EmoteAt = -1f, EmoteUntil = -1f;
            /// <summary>
            /// Round AR1: a bow string - the draw held since DrawAt (-1: none) with the bow's loaded projectiles before it (DrawBefore),
            /// the arrows collected at the target (Collected) and the gathering's end (CollectUntil, -1 not started), and her look point
            /// raised by the arrow's drop (LookAt, when LookKnown).
            /// </summary>
            public float DrawAt = -1f, CollectUntil = -1f;
            public List<Transform> DrawBefore;
            public int Collected;
            public Vector3 LookAt;
            public bool LookKnown;
        }

        /// <summary>Round AS1: the rounds this bout fires - an assigned string's own count, else RangeBoutRounds.</summary>
        public static int Limit(Bout b) { return b != null && b.Assigned ? Math.Max(1, b.StringRounds) : Math.Max(1, ScConfig.RangeBoutRounds); }

        /// <summary>Round AS1: its time at the spot - RangeBoutSeconds, scaled up for an assigned string's rounds.</summary>
        public static int BoutSeconds(Bout b)
        {
            if (b == null || !b.Assigned) return ScConfig.RangeBoutSeconds;
            int secs = (int)Math.Max(ScConfig.RangeBoutSeconds, Math.Ceiling(ScConfig.RangeBoutSeconds * (double)Limit(b) / Math.Max(1, ScConfig.RangeBoutRounds)));
            // round AR1: a bow string's arrows each take a draw and a reload - BowSecondsPerArrow each at least
            if (IsBowBout(b)) secs = (int)Math.Max(secs, Math.Ceiling(Limit(b) * BowSecondsPerArrow));
            return secs;
        }

        /// <summary>Round AR1: a bout of a bow or crossbow string.</summary>
        public static bool IsBowBout(Bout b) { return b != null && b.Kind != null && b.Kind.Id == ScTraining.BowId; }

        /// <summary>Round AS1: she has a live assigned bout (a string of her range session, its visit included).</summary>
        public static bool AssignedBout(int entityId)
        {
            Bout b;
            return bouts.Count > 0 && bouts.TryGetValue(entityId, out b) && b.Assigned;
        }

        private static readonly Dictionary<int, Bout> bouts = new Dictionary<int, Bout>();
        private static readonly Dictionary<int, float> nextAuto = new Dictionary<int, float>();
        private static readonly Dictionary<int, int> autoDay = new Dictionary<int, int>(), autoUsed = new Dictionary<int, int>();
        private static readonly System.Random rnd = new System.Random();
        /// <summary>Unfired bouts today: (community, member) -> (day, count). UnfiredLast puts them after everyone else.</summary>
        private static readonly Dictionary<long, int> unfiredDay = new Dictionary<long, int>(), unfiredCount = new Dictionary<long, int>();
        /// <summary>A swap back to her melee weapon after a bout (entity -> the drawn gun's type, until when). ScArms makes it.</summary>
        private sealed class Back { public int GunType; public float Until; }
        private static readonly Dictionary<int, Back> backs = new Dictionary<int, Back>();
        private static float savedBlock = 1f, savedTerrain = 1f;

        /// <summary>
        /// Round AR1: one practice arrow or bolt she let go (Register) - its shooter, her record and community, the projectile, the
        /// string it was fired in (its hit counts there, once: Counted) and when it left.
        /// </summary>
        public sealed class Arrow
        {
            public int Owner, MemberId, Cid;
            public ProjectileMoveScript Pms;
            public Bout Bout;
            public float Fired;
            public bool Counted;
        }
        /// <summary>Round AR1: the practice arrows in the world now (server, every community).</summary>
        private static readonly List<Arrow> arrows = new List<Arrow>();
        private static int draws, drawsLetDown, arrowsRegistered, arrowsGuarded, arrowsCollected, arrowsDespawned, arrowHits, arrowsTaken;
        /// <summary>
        /// Round AR1 review: her arrows a player picked up (vanilla's TryCollect), by community and member, until her session's tick or
        /// its end books them (TakeTaken: they count as handed out and not back).
        /// </summary>
        private static readonly Dictionary<long, int> taken = new Dictionary<long, int>();
        /// <summary>The no-damage guard found its target (Patch_PracticeHit.Prepare): without it no bout starts.</summary>
        private static bool guardReady;
        /// <summary>GuardInPlace looked at Harmony's patch info on Hit once (guardApplied: SC's prefix and finalizer are on it).</summary>
        private static bool guardChecked, guardApplied;
        private static int started, firedBouts, unfiredBouts, rounds, guardedBlockHits, skippedEntityHits, heldForLine, blockedLines, heldForAim,
                           pulls, staleBursts, stoppedBursts, swapsBack, backsDropped, fightRounds;
        /// <summary>Round AS1: visits to the target after a string (skipped: no spot to stand), and rounds counted on target.</summary>
        private static int visits, visitsSkipped, hitsOnTarget;
        private static float wearUndone;
        private static readonly Dictionary<string, int> endWhys = new Dictionary<string, int>();

        public static void Reset()
        {
            bouts.Clear();
            nextAuto.Clear();
            autoDay.Clear();
            autoUsed.Clear();
            unfiredDay.Clear();
            unfiredCount.Clear();
            backs.Clear();
            endWhys.Clear();
            started = firedBouts = unfiredBouts = rounds = guardedBlockHits = skippedEntityHits = heldForLine = blockedLines = heldForAim = 0;
            pulls = staleBursts = stoppedBursts = swapsBack = backsDropped = fightRounds = 0;
            visits = visitsSkipped = hitsOnTarget = 0;
            arrows.Clear();                                        // round AR1: a new world starts with none of them
            taken.Clear();
            draws = drawsLetDown = arrowsRegistered = arrowsGuarded = arrowsCollected = arrowsDespawned = arrowHits = arrowsTaken = 0;
            wearUndone = 0f;
        }

        // ------------------------------------------------------------------ reads (any caller) ----

        /// <summary>She has a live bout (walking to her spot or at it). The action's consideration, ScSocial and ScArms read it.</summary>
        public static bool Practicing(int entityId) { return bouts.Count > 0 && bouts.ContainsKey(entityId); }

        /// <summary>She stands at her spot firing (ScRelax keeps her gun up).</summary>
        public static bool AtSpot(int entityId)
        {
            Bout b;
            return bouts.Count > 0 && bouts.TryGetValue(entityId, out b) && b.Phase == PhaseFire;
        }

        public static Bout BoutOf(int entityId)
        {
            Bout b;
            return bouts.Count > 0 && bouts.TryGetValue(entityId, out b) ? b : null;
        }

        public static int LiveCount { get { return bouts.Count; } }

        /// <summary>ScShooting.Aim: the distance to the target for a practice round (Guard: one the guard covers), else -1 (its in-range angle).</summary>
        public static float AimDistance(EntityAlive e)
        {
            Bout b;
            if (e == null || bouts.Count == 0 || !bouts.TryGetValue(e.entityId, out b) || Guard(b, InFight(e)) == GuardNone) return -1f;
            return Vector3.Distance(Eye(e), b.Aim);
        }

        /// <summary>Guard's answers: not practice's; the bout's scope; her own burst; her own burst with a fight on (stop it); the rest of a round the guard stopped.</summary>
        public const int GuardNone = 0, GuardScope = 1, GuardOwn = 2, GuardOwnStop = 3, GuardStopped = 4;
        /// <summary>Round AR1: the guard's answer for one of her registered practice arrows landing (ArrowLanding), whatever her bout does now.</summary>
        public const int GuardArrow = 5;

        /// <summary>
        /// The guard's decision for a round of hers (pure: no world, no clock). Her own burst (OwnBurst) is practice's, a fight on or
        /// not - with a fight on it is to be stopped (GuardOwnStop); the rest of a round the guard stopped (StoppedRound) is still
        /// covered; otherwise the bout's scope: at its spot (PhaseFire) with no fight on her, every round is practice's, a burst's
        /// later frames included. Anything else is not (GuardNone): her rounds in a fight are the fight's.
        /// </summary>
        public static int Guard(Bout b, bool fight)
        {
            if (b == null) return GuardNone;
            if (OwnBurst(b)) return fight ? GuardOwnStop : GuardOwn;
            if (StoppedRound(b)) return GuardStopped;
            return b.Phase == PhaseFire && !fight ? GuardScope : GuardNone;
        }

        /// <summary>
        /// Pure: the burst her own pull started is still firing - the marked gun data's burst running, its key unchanged (KeyOf: a
        /// burst started later, the fight's, has another) and its time not past (BurstUntil). A gun with infinite ammo (never one of
        /// SC's: her rounds come from her bag) is marked, but its magazine does not drop, so its key changes with its 2nd round:
        /// from there it is not hers, and only the bout's scope covers it.
        /// </summary>
        public static bool OwnBurst(Bout b)
        {
            int key;
            ItemActionRanged.ItemActionDataRanged d = b != null ? b.Burst : null;
            return d != null && BurstRunning(d) && KeyOf(d, out key) && key == b.BurstKey && d.m_LastShotTime <= b.BurstUntil;
        }

        /// <summary>Pure: a hit from the very round the guard stopped her burst in (StopMidRound) - its other rays (a shotgun's pellets).</summary>
        public static bool StoppedRound(Bout b)
        {
            int meta;
            ItemActionRanged.ItemActionDataRanged d = b != null && b.BurstStopped ? b.Burst : null;
            return d != null && !d.burstShotStarted && d.m_LastShotTime == b.BurstStopShot && MetaOf(d, out meta) && meta == b.BurstStopMeta;
        }

        /// <summary>
        /// Pure: a burst's key - the gun's magazine (Meta) plus the burst's count (curBurstCount). Each round takes one from the
        /// first and adds one to the second (vanilla's TryExecuteAction: curBurstCount++ and ConsumeAmmo before fireShot), so every
        /// round of one burst has the same key, and a burst started after it has a lower one (the rounds fired in between).
        /// </summary>
        public static bool KeyOf(ItemActionRanged.ItemActionDataRanged d, out int key)
        {
            int meta;
            key = 0;
            if (!MetaOf(d, out meta)) return false;
            key = meta + d.curBurstCount;
            return true;
        }

        private static bool MetaOf(ItemActionRanged.ItemActionDataRanged d, out int meta)
        {
            meta = 0;
            ItemStack s = d != null && d.invData != null ? d.invData.stack : null;
            if (s == null || s.itemValue == null) return false;
            meta = s.itemValue.Meta;
            return true;
        }

        /// <summary>A fight on her: a live attack target or a live revenge target. Her shots are then her own, never guarded.</summary>
        public static bool InFight(EntityAlive e)
        {
            if (e == null) return false;
            EntityAlive t = e.GetAttackTarget();
            if (t != null && !t.IsDead()) return true;
            t = e.GetRevengeTarget();
            return t != null && !t.IsDead();
        }

        /// <summary>The shooter by id, in the world now (null: none, or offline - InFight(null) is no fight, so the guard holds).</summary>
        private static EntityAlive Attacker(int id)
        {
            World w = GameManager.Instance != null ? GameManager.Instance.World : null;
            return w != null ? w.GetEntity(id) as EntityAlive : null;
        }

        /// <summary>
        /// What a practice round may hit (pure): a zombie or a hostile animal (vanilla's EntityEnemy: zombies, zombie dogs, wolves,
        /// snakes, vultures, vanilla bandits) or one of SC's raiders. Anything else - a player, a member, a stranger, a trader, a pet
        /// or other animal, a vehicle, a drone, a turret, an item - is not.
        /// </summary>
        public static bool Enemy(Entity hit)
        {
            return hit is EntityEnemy || ScXnpc.IsRaider(hit);
        }

        /// <summary>
        /// What her practice round may hit: Enemy, or an NPC that SCore's IsEnemy names her enemy (the re-check's suggestion: a
        /// hostile survivor - an enclave turned hostile, a drifter band against the community; SC's GetFactionRelationship postfix
        /// decides). Never a player (not an EntityNPC) or a drone. IsEnemy is SCore's stateless faction test, the one SC's own
        /// server-side code (ScBackOff, ScArms) and SCore's UAI target filters already call on a dedicated server. An error in
        /// it is no enemy (logged once).
        /// </summary>
        public static bool Enemy(EntityAlive attacker, Entity hit)
        {
            if (Enemy(hit)) return true;
            if (attacker == null || !(hit is EntityNPC) || hit is EntityDrone) return false;
            try
            {
                return SideEnemy(attacker, hit);
            }
            catch (Exception e)
            {
                ScLog.Once("practice-enemy", e);
                return false;
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static bool SideEnemy(EntityAlive attacker, Entity hit)
        {
            return EntityTargetingUtilities.IsEnemy(attacker, hit);
        }

        /// <summary>Pure: how far apart two directions are in pitch (their angles above the flat), in degrees.</summary>
        public static float PitchOff(Vector3 look, Vector3 want)
        {
            float a = Mathf.Atan2(look.y, Mathf.Sqrt(look.x * look.x + look.z * look.z)) * Mathf.Rad2Deg;
            float b = Mathf.Atan2(want.y, Mathf.Sqrt(want.x * want.x + want.z * want.z)) * Mathf.Rad2Deg;
            return Mathf.Abs(a - b);
        }

        /// <summary>
        /// Pure: the order after the unfired marks - the members with fewer bouts that ended unfired today first, Lowest's order
        /// kept within each (a stable sort). unfired: a member id's unfired bouts today.
        /// </summary>
        public static List<Member> UnfiredLast(List<Member> ordered, Func<int, int> unfired)
        {
            var o = new List<Member>();
            if (ordered == null) return o;
            var keyed = new List<KeyValuePair<int, Member>>();
            foreach (Member m in ordered) keyed.Add(new KeyValuePair<int, Member>(unfired != null ? unfired(m.Id) : 0, m));
            int max = 0;
            foreach (KeyValuePair<int, Member> kv in keyed) max = Math.Max(max, kv.Key);
            for (int n = 0; n <= max; n++)
                foreach (KeyValuePair<int, Member> kv in keyed) if (kv.Key == n) o.Add(kv.Value);
            return o;
        }

        private static long Key(int cid, int memberId) { return ((long)cid << 32) | (uint)memberId; }

        /// <summary>This member's bouts that ended unfired on that day (this community).</summary>
        public static int UnfiredOn(int cid, int memberId, int day)
        {
            int d, n;
            long k = Key(cid, memberId);
            return unfiredDay.TryGetValue(k, out d) && d == day && unfiredCount.TryGetValue(k, out n) ? n : 0;
        }

        /// <summary>Notes a bout that ended unfired (End).</summary>
        public static void NoteUnfired(int cid, int memberId, int day)
        {
            long k = Key(cid, memberId);
            int d;
            if (!unfiredDay.TryGetValue(k, out d) || d != day) { unfiredDay[k] = day; unfiredCount[k] = 0; }
            unfiredCount[k] = unfiredCount[k] + 1;
        }

        /// <summary>A firearm she may practice with: finite ammo on Actions[0] (ScAmmo.RangedAction), and no bow, crossbow or launcher.</summary>
        public static bool Firearm(ItemClass ic)
        {
            ItemActionRanged r = ScAmmo.RangedAction(ic);
            return r != null && !(r is ItemActionLauncher);
        }

        private static bool tagsMade;
        private static FastTags<TagGroup.Global> bowTags, boomTags;

        /// <summary>
        /// Round AR1: a bow or crossbow she may practice with (BowPractice) - a launcher (ItemActionLauncher; a bow's is its
        /// ItemActionCatapult) with finite ammo on Actions[0] (ScAmmo.RangedAction), tagged bow or crossbow and not an explosives
        /// launcher (launcher, perkDemolitionsExpert: ScLoadout's sets), that takes at least one plain arrow or bolt (PlainArrow).
        /// Never a firearm, a rocket launcher or the nailgun.
        /// </summary>
        public static bool Bow(ItemClass ic)
        {
            ItemActionLauncher r = ScAmmo.RangedAction(ic) as ItemActionLauncher;
            if (r == null) return false;
            if (!tagsMade)
            {
                bowTags = FastTags<TagGroup.Global>.Parse("bow,crossbow");
                boomTags = FastTags<TagGroup.Global>.Parse("launcher,perkDemolitionsExpert");
                tagsMade = true;
            }
            if (!ic.HasAnyTags(bowTags) || ic.HasAnyTags(boomTags)) return false;
            foreach (string name in r.MagazineItemNames) if (PlainArrow(ItemClass.GetItemClass(name, true))) return true;
            return false;
        }

        /// <summary>
        /// Round AR1: a plain arrow or bolt - it sticks where it lands (IsSticky, so it can be collected) and does not explode (its
        /// projectile action's explosion has no particle). Flaming and exploding ones are not; neither is anything that is no projectile.
        /// </summary>
        public static bool PlainArrow(ItemClass ammo)
        {
            if (ammo == null || !ammo.IsSticky) return false;
            ItemActionProjectile p = ProjectileAction(ammo);
            return p != null && p.Explosion.ParticleIndex <= 0;
        }

        /// <summary>Round AR1: an ammo item's projectile action (vanilla's launcher takes Actions[0] when it is one, else Actions[1]).</summary>
        public static ItemActionProjectile ProjectileAction(ItemClass ammo)
        {
            if (ammo == null || ammo.Actions == null) return null;
            for (int i = 0; i < ammo.Actions.Length && i < 2; i++) if (ammo.Actions[i] is ItemActionProjectile p) return p;
            return null;
        }

        /// <summary>
        /// Round AR1: the weapon her bout practices with - a firearm, or the weapon her assigned string's kind takes (a bow string's
        /// bow or crossbow). An automatic bout (no kind) takes firearms only, as before.
        /// </summary>
        public static bool PracticeWeapon(Bout b, ItemClass ic)
        {
            if (Firearm(ic)) return true;
            return b != null && b.Kind != null && ic != null && b.Kind.Fits(ic);
        }

        /// <summary>Round AR1: ScArms - this weapon is the one her live bout practices with (PracticeWeapon); a firearm with no bout.</summary>
        public static bool PracticeFits(int entityId, ItemClass ic) { return PracticeWeapon(BoutOf(entityId), ic); }

        /// <summary>Round AR1: her arrows or bolts of one type - in her stores, plus the one on her bow's string when it is that type.</summary>
        public static int ArrowsOf(EntityAlive e, ItemClass gun, int ammoType)
        {
            if (e == null || gun == null) return 0;
            int n = ScAmmo.InStores(e, ammoType);
            ItemValue held = e.inventory != null ? e.inventory.holdingItemItemValue : null;
            ItemActionRanged r = ScAmmo.RangedAction(gun);
            if (held != null && !held.IsEmpty() && held.type == gun.Id && r != null && held.Meta > 0)
            {
                int i = held.SelectedAmmoTypeIndex;
                ItemValue loaded = i >= 0 && i < r.MagazineItemNames.Length ? ItemClass.GetItem(r.MagazineItemNames[i], true) : null;
                if (loaded != null && loaded.type == ammoType) n += held.Meta;
            }
            return n;
        }

        // ------------------------------------------------------------------ pure rules ----

        /// <summary>The farthest spot for her stars: RangeDistBase + RangeDistPerStar x stars (1-7), never past the lane.</summary>
        public static int MaxDistance(int lane, int stars, int distBase, int perStar)
        {
            int s = Math.Max(1, Math.Min(Member.MaxStars, stars));
            return Math.Max(0, Math.Min(lane, distBase + perStar * s));
        }

        /// <summary>
        /// Her spot's distance (pure): standAt(k) says whether lane step k has a spot to stand on (1 yes, 0 no, -1 not known). A random
        /// standable step from max(standMin, distBase) to MaxDistance (roll in [0, 1)); with none, the nearest standable step at
        /// standMin or more in the lane; 0 with none at all.
        /// </summary>
        public static int PickDistance(int lane, int standMin, int stars, int distBase, int perStar, Func<int, int> standAt, double roll)
        {
            if (lane <= 0 || standAt == null) return 0;
            int lo = Math.Max(Math.Max(1, standMin), distBase), hi = MaxDistance(lane, stars, distBase, perStar);
            var ok = new List<int>();
            for (int k = lo; k <= hi; k++) if (standAt(k) > 0) ok.Add(k);
            if (ok.Count > 0) return ok[Math.Max(0, Math.Min(ok.Count - 1, (int)(roll * ok.Count)))];
            for (int k = Math.Max(1, standMin); k <= lane; k++) if (standAt(k) > 0) return k;
            return 0;
        }

        /// <summary>
        /// Pure: who practices - the members in pool who can still learn Shooting, the lowest Shooting level first, then the least
        /// Shooting XP, then the lowest id; at most n.
        /// </summary>
        public static List<Member> Lowest(IEnumerable<Member> pool, int n)
        {
            var o = new List<Member>();
            if (pool == null || n <= 0) return o;
            foreach (Member m in pool)
                if (m != null && m.Skill(Skill.Shooting).Level < Member.MaxStars) o.Add(m);
            o.Sort((a, b) =>
            {
                SkillState sa = a.Skill(Skill.Shooting), sb = b.Skill(Skill.Shooting);
                int s = sa.Level.CompareTo(sb.Level);
                if (s != 0) return s;
                s = sa.Xp.CompareTo(sb.Xp);
                return s != 0 ? s : a.Id.CompareTo(b.Id);
            });
            if (o.Count > n) o.RemoveRange(n, o.Count - n);
            return o;
        }

        /// <summary>The automatic bouts a day: RangeAutoBouts for each target with a lane in the range.</summary>
        public static int AutoCap(int targets, int perTarget) { return Math.Max(0, targets) * Math.Max(0, perTarget); }

        /// <summary>
        /// Pure: is a bout over by its own count and clocks - its rounds fired, the walk too long (from the bout's start, or from
        /// when she last left her spot: WalkFrom), its time at the spot up (from her first arrival: FirstArrivedAt), its task not
        /// run for TaskLostSeconds (another action took her)? The reason, or null.
        /// </summary>
        public static string Expired(Bout b, float now, int boutRounds, int walkSeconds, int boutSeconds)
        {
            if (b == null) return "gone";
            if (b.EndWhy != null) return b.EndWhy;
            // round AS1: an assigned string's end is its visit (the task starts it at its rounds); the visit has its own clock
            if (b.Phase == PhaseVisit)
            {
                if (b.VisitFrom >= 0f && now - b.VisitFrom > walkSeconds + VisitExtraSeconds) return "string done (the visit ran long)";
                // round AS1 review: her emote's busy action holds the task while it plays - counted from the emote's end
                return now - Math.Max(Math.Max(b.Started, b.LastTask), b.EmoteUntil) > TaskLostSeconds ? "another action took her" : null;
            }
            if (!b.Assigned && b.Shots >= Math.Max(1, boutRounds)) return "done";
            if (b.Phase == PhaseWalk && now - Math.Max(b.Started, b.WalkFrom) > walkSeconds) return "could not reach the spot in " + walkSeconds + " s";
            float arrived = b.FirstArrivedAt >= 0f ? b.FirstArrivedAt : (b.Phase == PhaseFire ? b.ArrivedAt : -1f);
            if (arrived >= 0f && now - arrived > boutSeconds) return "time";
            if (now - Math.Max(b.Started, b.LastTask) > TaskLostSeconds) return "another action took her";
            return null;
        }

        /// <summary>The residents with a bout noted for this day (facday=bout.&lt;id&gt;:day). A read (a client: its copy).</summary>
        public static int FiredOn(Community c, int day)
        {
            int n = 0;
            if (c == null) return 0;
            foreach (KeyValuePair<string, int> kv in c.FacDays)
                if (kv.Value == day && kv.Key.StartsWith(BoutPrefix, StringComparison.Ordinal)) n++;
            return n;
        }

        // ------------------------------------------------------------------ the range's targets and spots ----

        /// <summary>
        /// The targets that count in the range's site now (a lane, in the site's area: round BX1, set by hand, else within its radius
        /// and span of the anchor). The area picks the targets only: their lanes and the shooters' spots may reach past it.
        /// </summary>
        public static List<FacPiece> Targets(Community c)
        {
            var o = new List<FacPiece>();
            if (c == null) return o;
            FacState s = ScFacilityKinds.State(ScRange.Id);
            if (s == null || !s.HasSite || s.Allowed <= 0) return o;
            foreach (FacPiece f in ScFacilityKinds.AllPieces(c))
            {
                if (f.Kind != ScRange.TargetKind || !ScRange.Counts(f.Rot, f.Aux, ScConfig.RangeLaneMin, ScConfig.RangeStandMin)) continue;
                if (!s.Box.Contains(f.X, f.Y, f.Z)) continue;                  // round BX1: the target's cell in the area
                o.Add(f);
            }
            o.Sort((a, b) => a.X != b.X ? a.X.CompareTo(b.X) : a.Z != b.Z ? a.Z.CompareTo(b.Z) : a.Y.CompareTo(b.Y));
            return o;
        }

        /// <summary>
        /// A target is taken: another's live bout is at it, or (round AS1) another member's range session holds it between her strings.
        /// exceptMemberId: her own (-1: nobody's).
        /// </summary>
        private static bool TargetBusy(Vector3i t, int exceptMemberId)
        {
            return TargetTaken(t, exceptMemberId) || ScTraining.TargetHeld(t, exceptMemberId);
        }

        /// <summary>Round AS1: a live bout of anyone but exceptMemberId is at this target.</summary>
        public static bool TargetTaken(Vector3i t, int exceptMemberId)
        {
            foreach (Bout b in bouts.Values) if (b.Target == t && b.MemberId != exceptMemberId) return true;
            return false;
        }

        /// <summary>
        /// Server: her spot in a target's lane for her stars - the distance (PickDistance), the standing cell's feet height
        /// (ScRange.StandDy) and the aim point. False when no spot can be read now (a chunk not loaded, the lane changed since the scan).
        /// </summary>
        public static bool Spot(World w, FacPiece t, int stars, out Vector3i feet, out int dist, out Vector3 aim)
        {
            feet = Vector3i.zero;
            dist = 0;
            aim = Vector3.zero;
            if (w == null) return false;
            Vector3i f = ScRange.Facing(t.Rot);
            if (f == Vector3i.zero) return false;
            if (ScRange.BackOf(t.Aux)) f = new Vector3i(-f.x, 0, -f.z);
            int lane = ScRange.LaneOf(t.Aux);
            Vector3i p = t.Pos;
            Func<Vector3i, int> cell = v => ScRange.WorldCell(w, v);
            // a spot inside the home zone only: outside it she is no longer "at home" for the free test, and the bout would end there
            Func<int, int> standAt = k =>
            {
                var at = new Vector3i(p.x + f.x * k, p.y, p.z + f.z * k);
                return ScZone.Contains(at) ? ScRange.StandAt(at, cell) : 0;
            };
            dist = PickDistance(lane, ScConfig.RangeStandMin, stars, ScConfig.RangeDistBase, ScConfig.RangeDistPerStar, standAt, rnd.NextDouble());
            if (dist <= 0) return false;
            var at = new Vector3i(p.x + f.x * dist, p.y, p.z + f.z * dist);
            bool unknown;
            int dy = ScRange.StandDy(at, cell, out unknown);
            if (dy == int.MinValue) return false;
            feet = new Vector3i(at.x, at.y + dy, at.z);
            aim = AimPoint(w, p);
            return true;
        }

        /// <summary>The target's middle: its cell's center, 0.65 m up for a one-block target, 1.1 m for a two-block poster.</summary>
        public static Vector3 AimPoint(World w, Vector3i p)
        {
            Block bl = w != null ? w.GetBlock(p).Block : null;
            bool tall = bl != null && bl.isMultiBlock && bl.multiBlockPos != null && bl.multiBlockPos.dim.y >= 2;
            return new Vector3(p.x + 0.5f, p.y + (tall ? 1.1f : 0.65f), p.z + 0.5f);
        }

        private static Vector3 Eye(EntityAlive e) { return e.position + new Vector3(0f, e.GetEyeHeight(), 0f); }

        // ------------------------------------------------------------------ who can practice ----

        /// <summary>
        /// Server: why this member cannot practice now (null: she can) - at home, free (ScSocial's tests: not on watch or a shift,
        /// in the zone, no fight, no enemy in sight, not asleep, not talking, ...), not in small talk or at the fire, no job tool in
        /// hand, Shooting below its top, a firearm with RangeBoutMinRounds rounds, and not past her leash at the target.
        /// practiceOk: her own bout does not count against her (a live bout's own check). Round AR1: kind - an assigned string's
        /// weapon kind (null: a firearm, as an automatic bout); her pair's ranged weapon must be one that kind takes (a bow string:
        /// a bow or a crossbow), with a round or arrow at least.
        /// </summary>
        public static string WhyNotShooter(Member m, EntityAlive npc, bool practiceOk, PracticeKind kind = null)
        {
            if (m == null) return "not a member";
            if (!ScGym.AtHome(m)) return "not at home";
            if (npc == null || npc.IsDead()) return "no body here";
            if (m.Skill(Skill.Shooting).Level >= Member.MaxStars) return "nothing left to learn";
            string why = ScSocial.MemberWhy(m, npc, practiceOk);
            if (why != null) return why;
            if (Mathf.RoundToInt(npc.Buffs.GetCustomVar("CurrentOrder")) == OrderStay) return "told to stay";   // as ScRetreat's and ScHealBackOff's
            if (InFight(npc)) return "a fight on her (an attack or revenge target)";        // the guard's own test: a bout could not fire
            if (ScSocial.Holds(npc) || ScSocial.Gathering(npc)) return "in small talk or at the fire";
            if (UAI.UAITaskHarvestSdcs.HoldsJobTool(npc.entityId)) return "on a job";
            ItemClass gun = ScAmmo.PairGun(npc);
            if (kind != null && kind.Id != ScTraining.FirearmId) { if (gun == null || !kind.Fits(gun)) return "no " + kind.Id + " for her " + kind.Id + " session"; }
            else if (!Firearm(gun)) return "no firearm (a bow, a crossbow or a launcher does not practice)";
            int have = ScAmmo.Rounds(npc, gun);
            if (have < Math.Max(1, practiceOk ? 1 : ScConfig.RangeBoutMinRounds)) return "too few rounds (" + have + ")";
            return null;
        }

        /// <summary>Round AS1: why she cannot go on with her visit to the target (null: she can) - WhyNotShooter without the gun and its rounds.</summary>
        public static string WhyNotVisitor(Member m, EntityAlive npc)
        {
            if (m == null) return "not a member";
            if (!ScGym.AtHome(m)) return "not at home";
            if (npc == null || npc.IsDead()) return "no body here";
            string why = ScSocial.MemberWhy(m, npc, true);
            if (why != null) return why;
            if (Mathf.RoundToInt(npc.Buffs.GetCustomVar("CurrentOrder")) == OrderStay) return "told to stay";
            return InFight(npc) ? "a fight on her (an attack or revenge target)" : null;
        }

        /// <summary>Server: the members who can practice now and have not fired a bout today, the lowest Shooting first.</summary>
        public static List<Member> Candidates(int day, List<string> why)
        {
            var pool = new List<Member>();
            if (!ScRegistry.Loaded) return pool;
            Community c = ScRegistry.Community;
            foreach (Member m in ScRegistry.Members.Values)
            {
                if (Practicing(m.Id)) continue;
                if (ScRange.FiredOn(c, m, day)) { if (why != null) why.Add(m.Name + ": fired a bout today"); continue; }
                string no = WhyNotShooter(m, ScCommunity.FindNpc(m.Id), false);
                if (no != null) { if (why != null) why.Add(m.Name + ": " + no); continue; }
                pool.Add(m);
            }
            int cid = ScRegistry.CurrentId;
            return UnfiredLast(Lowest(pool, pool.Count), id => UnfiredOn(cid, id, day));     // the fix round's minor 3: an unfired bout today goes last
        }

        // ------------------------------------------------------------------ bouts ----

        /// <summary>
        /// Server, the member's community in scope: a bout for her at that target now. Fails (why) when the target is taken, no spot
        /// can be read, or the spot is past her leash.
        /// </summary>
        public static bool Begin(World w, Member m, EntityAlive npc, FacPiece t, string origin, bool fromTab, out string why)
        {
            return Begin(w, m, npc, t, origin, fromTab, null, 0, out why);
        }

        /// <summary>
        /// Round AS1: a string of her assigned range session (ScTraining's tick, the member's community in scope) - a bout of size
        /// rounds of that weapon kind at her target, not counted against the day's automatic slots; every other rule of Begin holds.
        /// </summary>
        public static bool BeginAssigned(World w, Member m, EntityAlive npc, FacPiece t, PracticeKind kind, int size, out string why)
        {
            if (kind == null || size <= 0) { why = "no weapon kind or no rounds"; return false; }
            return Begin(w, m, npc, t, "assigned", true, kind, size, out why);
        }

        private static bool Begin(World w, Member m, EntityAlive npc, FacPiece t, string origin, bool fromTab, PracticeKind kind, int size, out string why)
        {
            why = null;
            if (!GuardInPlace()) { why = "the no-damage guard is not on ItemActionAttack.Hit (see the log)"; return false; }
            if (npc == null) { why = "no body loaded"; return false; }
            if (TargetBusy(t.Pos, m.Id)) { why = "the target is taken"; return false; }
            int stars = m.Stars(Skill.Shooting);
            Vector3i feet;
            int dist;
            Vector3 aim;
            if (!Spot(w, t, stars, out feet, out dist, out aim)) { why = "no spot to stand in its lane can be read now"; return false; }
            var stand = new Vector3(feet.x + 0.5f, feet.y, feet.z + 0.5f);
            if (UAI.UAIConsiderationScFarFromPost.PastLeash(npc, stand)) { why = "the spot is past her leash"; return false; }
            float now = Time.time;
            var b = new Bout
            {
                Entity = npc.entityId, MemberId = m.Id, Cid = ScRegistry.CurrentId, Name = m.Name, Target = t.Pos, Feet = feet, Dist = dist,
                Lane = ScRange.LaneOf(t.Aux), Stars = stars, Back = ScRange.BackOf(t.Aux), FromTab = fromTab, Stand = stand, Aim = aim,
                Started = now, LastTask = now, NextShot = 0f, Origin = origin ?? "",
                Assigned = kind != null, StringRounds = kind != null ? size : 0, Kind = kind,
            };
            Back back;
            if (backs.TryGetValue(b.Entity, out back))           // a swap back not made yet: this bout takes it over
            {
                backs.Remove(b.Entity);
                b.Drew = true;
                b.BackToMelee = true;
                b.DrawnType = back.GunType;
            }
            bouts[b.Entity] = b;
            started++;
            if (!fromTab) CountAuto(b.Cid, ScCommunity.Today);     // the slot is used now, whatever the bout fires
            ScLog.Out("practice: " + m.Name + " walks to the target at " + t.Pos + " (" + origin + (b.Assigned ? ", a string of " + size + " " + kind.Id + " round(s)" : "") + "): lane " + b.Lane + (b.Back ? " behind" : "")
                      + ", her spot " + dist + " block(s) out (Shooting " + stars + ", up to " + MaxDistance(b.Lane, stars, ScConfig.RangeDistBase, ScConfig.RangeDistPerStar) + ")");
            return true;
        }

        /// <summary>
        /// Server, the bout's community in scope: the bout is over, whatever ended it. Practice's own burst stops, a fight on or
        /// not (StopOwnBurst: no round of it leaves after the bout); at her spot (PhaseFire: the task still had her) any other
        /// burst stops too when no fight is on (a fight's burst is the fight's), her last rounds are counted and the gun's
        /// practice wear undone (KeepWear) - a bout already off its spot did that when it left (LeaveFire), and her gun is
        /// another action's since. A bout that drew her gun over her melee weapon leaves the swap back (NoteBack). A bout that
        /// fired notes the day for the Range's XP; one that did not is marked unfired for the day (UnfiredLast).
        /// </summary>
        public static void End(Bout b, string why)
        {
            if (b == null || !bouts.Remove(b.Entity)) return;
            int n;
            endWhys.TryGetValue(why ?? "?", out n);
            endWhys[why ?? "?"] = n + 1;
            try
            {
                StopOwnBurst(b);                                   // the re-check's minor A: practice's burst, whatever is on her
                World w = GameManager.Instance != null ? GameManager.Instance.World : null;
                EntityAlive npc = w != null ? w.GetEntity(b.Entity) as EntityAlive : null;
                bool alive = npc != null && !npc.IsDead();
                if (alive && b.Phase == PhaseFire)
                {
                    CancelDraw(npc, b);                            // round AR1: a drawn bow is let down, no arrow leaves
                    if (!InFight(npc)) StopBurst(npc);
                    CountShots(npc, b);
                    KeepWear(npc, b);
                }
                if (alive && b.Drew && b.BackToMelee) NoteBack(b.Entity, b.DrawnType, Time.time);
            }
            catch (Exception e)
            {
                ScLog.Once("practice-end-hand", e);
            }
            if (b.Assigned)
            {
                try { ScTraining.OnStringEnd(b, why); }                   // round AS1: the string's rounds and score to her session
                catch (Exception e) { ScLog.Once("practice-end-string", e); }
            }
            if (b.Shots <= 0)
            {
                unfiredBouts++;
                if (!b.Assigned) NoteUnfired(b.Cid, b.MemberId, ScCommunity.Today);     // round AS1: a string is no automatic turn
                ScLog.Out("practice: " + b.Name + "'s bout ended before a shot (" + why + ") - she goes after the others today");
                return;
            }
            firedBouts++;
            rounds += b.Shots;
            Member m = ScRegistry.GetMember(b.Entity);
            int day = ScCommunity.Today;
            if (m != null && m.Id == b.MemberId)
            {
                ScRange.NoteBout(ScRegistry.Community, m, day);
                ScRegistry.SaveAtomic();
            }
            ScLog.Out("practice: " + b.Name + " fired " + b.Shots + " round(s) at " + b.Dist + " block(s) (" + why + ")"
                      + (m != null ? " - the range's Shooting XP at the next rollover (day " + day + ")" : " - no member record now, nothing noted"));
        }

        /// <summary>The task found a reason (b.EndWhy: a blocked line, no gun drawn, an enemy near): the bout ends now, in its community's scope.</summary>
        public static void EndNow(Bout b)
        {
            if (b == null || !bouts.ContainsKey(b.Entity)) return;
            try
            {
                using (ScRegistry.Use(b.Cid)) End(b, b.EndWhy ?? "ended");
            }
            catch (Exception e)
            {
                ScLog.Once("practice-end-now", e);
                bouts.Remove(b.Entity);
            }
        }

        /// <summary>Round AS1: her live bout (if any) ends now with this reason, in its community's scope.</summary>
        public static void EndFor(int entityId, string why)
        {
            Bout b = BoutOf(entityId);
            if (b == null) return;
            if (b.EndWhy == null) b.EndWhy = why;
            EndNow(b);
        }

        private static void CountAuto(int cid, int day)
        {
            int d;
            if (!autoDay.TryGetValue(cid, out d) || d != day) { autoDay[cid] = day; autoUsed[cid] = 0; }
            autoUsed[cid] = autoUsed[cid] + 1;
        }

        private static int AutoUsed(int cid, int day)
        {
            int d, n;
            return autoDay.TryGetValue(cid, out d) && d == day && autoUsed.TryGetValue(cid, out n) ? n : 0;
        }

        /// <summary>A live bout's reason to end now (null: it goes on). Server, the bout's community in scope.</summary>
        private static string EndWhy(World w, Bout b, float now)
        {
            // the final-delta nit 1: the task's reason and the rounds first, then the world's reasons (a fight, an enemy, a talk...),
            // and only then the bout's own clocks (Expired), so an interruption is logged and counted as what it was
            if (b.EndWhy != null) return b.EndWhy;
            if (!b.Assigned && b.Shots >= Limit(b)) return "done";         // round AS1: a string's end is its visit
            if (!ScConfig.RangePractice) return "target practice is switched off";
            if (!b.Assigned && !w.IsDaytime()) return "night fell";         // round AS1: assigned sessions train at night too
            EntityAlive npc = w.GetEntity(b.Entity) as EntityAlive;
            if (npc == null || npc.IsDead()) return "her body is gone";
            Member m = ScRegistry.GetMember(b.Entity);
            if (m == null || m.Id != b.MemberId) return "not a member any more";
            if (InFight(npc)) return "a fight started";
            if (EnemyNear(npc)) return "an enemy came near";
            // round AS1: on her visit to the target the gun and its rounds no longer matter (the string's last round may be her last;
            // round AR1: from that last round on - a bow string's last arrow is her last until the hand-out - not only from the visit)
            bool fired = b.Phase == PhaseVisit || (b.Assigned && b.Shots >= Limit(b));
            string why = fired ? WhyNotVisitor(m, npc) : WhyNotShooter(m, npc, true, b.Assigned ? b.Kind : null);
            if (why != null) return why;
            bool target = false;
            foreach (FacPiece t in Targets(ScRegistry.Community)) if (t.Pos == b.Target) { target = true; break; }
            if (!target) return "the target no longer counts (gone, turned or its lane blocked)";
            if (b.Assigned && !ScTraining.Busy(m)) return "her range session ended";
            return Expired(b, now, Limit(b), ScConfig.RangeWalkSeconds, BoutSeconds(b));
        }

        /// <summary>An enemy near her: SCore's IsEnemyNearby at EnemyNearMeters (what EnemyNotNear asks), or a live foe within FoeMeters.</summary>
        public static bool EnemyNear(EntityAlive npc)
        {
            if (npc == null) return false;
            if (ScCommunity.LiveFoe(npc, FoeMeters) != null) return true;
            try { return UAI.SCoreUtils.IsEnemyNearby(npc, EnemyNearMeters); }
            catch (Exception e) { ScLog.Once("practice-enemy-near", e); return false; }
        }

        /// <summary>
        /// Server, 1 Hz, each community in its own scope (ScTicker, after ScSocial): the live bouts' ends, then at most one new
        /// automatic bout - by day, with the range working and a target free, RangeAutoGapSeconds after the last, while the day's
        /// automatic bouts are below AutoCap - for the lowest-Shooting resident who can practice and has not fired today.
        /// </summary>
        public static void Tick(World w)
        {
            if (w == null || !ScCommunity.IsHost || !ScRegistry.Loaded) return;
            try
            {
                int cid = ScRegistry.CurrentId;
                float now = Time.time;
                PruneBacks(now);                                   // the re-check's nit D: a swap back nobody asked for again (she died, unloaded)
                SweepArrows(now);                                  // round AR1: arrows gone, and ones left lying past ArrowKeepSeconds
                if (bouts.Count > 0)
                {
                    var mine = new List<Bout>();
                    foreach (Bout b in bouts.Values) if (b.Cid == cid) mine.Add(b);
                    foreach (Bout b in mine)
                    {
                        string why = EndWhy(w, b, now);
                        if (why != null) End(b, why);
                    }
                }
                if (!ScConfig.RangePractice || ScConfig.RangeAutoBouts <= 0 || !w.IsDaytime() || !ScRegistry.Community.HasHome) return;
                float next;
                if (!nextAuto.TryGetValue(cid, out next)) { nextAuto[cid] = now + Mathf.Min(30f, ScConfig.RangeAutoGapSeconds); return; }   // not right at load
                if (now < next || ScRange.Level() <= 0) return;
                List<FacPiece> targets = Targets(ScRegistry.Community);
                int day = ScCommunity.Today;
                if (targets.Count == 0 || AutoUsed(cid, day) >= AutoCap(targets.Count, ScConfig.RangeAutoBouts)) return;
                var free = new List<FacPiece>();
                foreach (FacPiece t in targets) if (!TargetBusy(t.Pos, -1)) free.Add(t);
                if (free.Count == 0) return;
                List<Member> who = Candidates(day, null);
                nextAuto[cid] = now + Mathf.Max(5f, ScConfig.RangeAutoGapSeconds * 0.25f);     // nobody now: look again soon
                foreach (Member m in who)
                {
                    EntityAlive npc = ScCommunity.FindNpc(m.Id);
                    foreach (FacPiece t in free)
                    {
                        string why;
                        if (Begin(w, m, npc, t, "automatic", false, out why)) { nextAuto[cid] = now + ScConfig.RangeAutoGapSeconds; return; }
                        ScLog.Verbose("practice: no automatic bout for " + m.Name + " at " + t.Pos + ": " + why);
                    }
                }
            }
            catch (Exception e)
            {
                ScLog.Once("practice-tick", e);
            }
        }

        // ------------------------------------------------------------------ the tab's Target practice ----

        /// <summary>Why Target practice cannot be called now, as a finished line; null = it can. A read (a client asks its copy).</summary>
        public static string WhyNotTargetPractice()
        {
            if (!ScRegistry.Ready || !ScRegistry.Community.HasHome) return Localization.Get("scNeedHome");
            if (!ScConfig.RangePractice) return Localization.Get("scPracticeOff");
            Community c = ScRegistry.Community;
            if (ScFacDay.UsedOn(c, ScRange.PracticeDay, ScCommunity.Today)) return Localization.Get("scPracticeDoneToday");
            if (ScRange.Level() <= 0) return Localization.Get("scPracticeNeedsRange");
            World w = ScCommunity.World;
            if (w != null && !w.IsDaytime()) return Localization.Get("scPracticeNight");
            return null;
        }

        /// <summary>
        /// The tab's Target practice (the server, for the player who pressed; facility.do): a bout now at each free target for the
        /// lowest-Shooting residents who can practice and have not fired today; today's mark only when one started.
        /// </summary>
        public static bool TargetPractice(EntityPlayer player, out string message)
        {
            message = null;
            if (!ScCommunity.IsHost || !ScRegistry.Loaded) { message = Localization.Get("scHostOnly"); return false; }
            message = WhyNotTargetPractice();
            if (message != null) return false;
            try
            {
                World w = ScCommunity.World;
                Community c = ScRegistry.Community;
                int day = ScCommunity.Today;
                var free = new List<FacPiece>();
                foreach (FacPiece t in Targets(c)) if (!TargetBusy(t.Pos, -1)) free.Add(t);
                if (free.Count == 0) { message = Localization.Get("scPracticeNoTarget"); return false; }
                List<Member> who = Candidates(day, null);
                var names = new List<string>();
                string origin = "target practice" + (player != null ? " by " + player.EntityName : "");
                foreach (FacPiece t in free)                       // each free target: the lowest Shooting who can take it
                {
                    for (int i = 0; i < who.Count; i++)
                    {
                        string why;
                        if (!Begin(w, who[i], ScCommunity.FindNpc(who[i].Id), t, origin, true, out why)) continue;
                        names.Add(who[i].Name);
                        who.RemoveAt(i);
                        break;
                    }
                    if (who.Count == 0) break;
                }
                if (names.Count == 0) { message = string.Format(Localization.Get("scPracticeNobody"), ScConfig.RangeBoutMinRounds); return false; }
                ScFacDay.Mark(c, ScRange.PracticeDay, day);
                ScRegistry.SaveAtomic();
                message = string.Format(Localization.Get("scPracticeStarted"), string.Join(", ", names.ToArray()));
                return true;
            }
            catch (Exception e)
            {
                ScLog.Once("practice-tab", e);
                message = Localization.Get("scInternal");
                return false;
            }
        }

        // ------------------------------------------------------------------ the task's side (UAITaskRangePracticeSC) ----

        /// <summary>The task ran for her this update.</summary>
        public static void NoteTask(Bout b) { if (b != null) b.LastTask = Time.time; }

        /// <summary>
        /// The task: she reached her spot. The line from her eye to the target is checked (Line); a block in it ends the bout. She
        /// turns and waits for her gun from here.
        /// </summary>
        public static void Arrive(EntityAlive self, Bout b)
        {
            if (b == null || b.Phase == PhaseFire) return;
            b.Phase = PhaseFire;
            b.ArrivedAt = Time.time;
            if (b.FirstArrivedAt < 0f) b.FirstArrivedAt = b.ArrivedAt;      // the final-delta nit 2: the bout's time runs from here
            b.NextShot = Time.time + 0.6f;                  // a moment to turn first
            bool person;
            if (!Line(self, b, out person)) { blockedLines++; b.EndWhy = "the line to the target is blocked"; }
        }

        /// <summary>
        /// The eye-line test (vanilla's bullet ray: Voxel.Raycast with fireShot's layer mask and hit mask 8, her own colliders out of
        /// it as fireShot does): clear when nothing is hit short of the target, or the hit is the target's own cells or within a meter
        /// of the aim point. person: a player or an NPC stands in the line (she holds her fire; the line is not blocked).
        /// </summary>
        public static bool Line(EntityAlive self, Bout b, out bool person)
        {
            person = false;
            World w = self != null ? self.world : null;
            if (w == null || b == null) return false;
            Vector3 eye = Eye(self), to = b.Aim - eye;
            float dist = to.magnitude;
            if (dist < 0.5f) return true;
            int layer = self.GetModelLayer();
            self.SetModelLayer(2);
            try
            {
                if (!Voxel.Raycast(w, new Ray(eye, to / dist), dist, -538751005, 8, 0f)) return true;
                WorldRayHitInfo hit = Voxel.voxelRayHitInfo;
                if (hit == null || hit.tag == null) return true;
                if (hit.tag.StartsWith("E_")) { person = true; return true; }
                if (!GameUtils.IsBlockOrTerrain(hit.tag)) return true;
                Vector3i bp = hit.hit.blockPos;
                if (bp.x == b.Target.x && bp.z == b.Target.z && bp.y >= b.Target.y && bp.y <= b.Target.y + 1) return true;
                if ((hit.hit.pos - b.Aim).sqrMagnitude <= 1f) return true;
                return false;
            }
            finally
            {
                self.SetModelLayer(layer);
            }
        }

        /// <summary>
        /// The task, at her spot, before a shot: why she holds her fire now (null: fire) - not her firearm in hand (ScArms draws it;
        /// past RangeDrawSeconds the bout ends), a fight on her (ends the bout), a burst still running, the bout's rounds fired
        /// (ends it), the gun busy (a reload, its delay), not yet turned to the target (her body's yaw) or her look ray not on it
        /// (its pitch), someone in the line (a blocked line ends the bout), an enemy near (ends the bout).
        /// </summary>
        public static string ShotHold(EntityAlive self, Bout b)
        {
            ItemValue held = self.inventory != null ? self.inventory.holdingItemItemValue : null;
            ItemClass hc = held != null && !held.IsEmpty() ? held.ItemClass : null;
            if (!PracticeWeapon(b, hc))                        // round AR1: a bow string's bow or crossbow too
            {
                if (Time.time - b.ArrivedAt > ScConfig.RangeDrawSeconds) b.EndWhy = "no " + (IsBowBout(b) ? "bow" : "firearm") + " in her hand after " + ScConfig.RangeDrawSeconds + " s";
                return "drawing";
            }
            if (b.GunType != held.type) { b.GunType = held.type; b.LastMeta = held.Meta; }
            if (IsBowBout(b))
            {
                // round AR1: only a plain arrow on a practice string (her bow switched to a flaming or exploding one: the string ends)
                if (held.Meta > 0 && !PlainArrow(LoadedAmmo(held))) { b.EndWhy = "her bow is loaded with an arrow that is not plain (fire or explosive)"; return "not a plain arrow"; }
                BowLook(self, b, held);
            }
            if (FightOn(self, b)) return "a fight";
            if (BurstRunning(self))
            {
                // the wait runs from her last pull - or from her arrival, for a burst left from before her first pull (the re-check's nit C)
                float since = b.LastPull >= 0f ? b.LastPull : b.ArrivedAt;
                if (Time.time - since <= BurstWaitSeconds) return "the burst is running";
                StopBurst(self);                               // never finished: stopped, so it cannot hold her fire for the rest of the bout
            }
            if (b.Shots >= Limit(b)) { if (!b.Assigned) b.EndWhy = "done"; return "done"; }     // round AS1: a string goes on to its visit
            if (self.Hand != null && self.Hand.IsSwitching || self.IsHoldingItemInUse(0)) return "the gun is busy";      // round NB1: its data may be the last weapon's during a switch
            string aim = AimHold(self, b);
            if (aim != null) return aim;
            if (EnemyNear(self)) { b.EndWhy = "an enemy came near"; return "an enemy"; }
            bool person;
            if (!Line(self, b, out person)) { blockedLines++; b.EndWhy = "the line to the target is blocked"; return "blocked"; }
            if (person) { heldForLine++; return "someone in the line"; }
            return null;
        }

        /// <summary>
        /// Her turn and her look ray (null: on it) - her body's yaw toward the target, and the ray fireShot fires along (SCore's: from
        /// the head to the look position) on her look point (LookPoint: round AR1's raised one for a bow).
        /// </summary>
        private static string AimHold(EntityAlive self, Bout b)
        {
            Vector3 at = LookPoint(b);
            float yaw = Mathf.Atan2(at.x - self.position.x, at.z - self.position.z) * Mathf.Rad2Deg;
            if (Mathf.Abs(Mathf.DeltaAngle(self.rotation.y, yaw)) > FaceDegrees) return "turning";
            Ray look = self.GetLookRay();
            if (PitchOff(look.direction, at - look.origin) > FaceDegrees) { heldForAim++; return "aiming"; }
            return null;
        }

        /// <summary>Round AR1: where she looks at her spot - the target's middle, raised by her arrow's drop on a bow string (LookAt).</summary>
        public static Vector3 LookPoint(Bout b) { return b == null ? Vector3.zero : b.LookKnown ? b.LookAt : b.Aim; }

        /// <summary>
        /// Round AR1, pure: how far an arrow drops over a distance - half the gravity times the flight time squared (time: distance /
        /// speed; vanilla's projectile falls from its first step, FlyTime 0), at most half the distance. 0 for no speed or no gravity.
        /// </summary>
        public static float DropMeters(float distance, float speed, float gravity)
        {
            if (distance <= 0f || speed <= 0.1f || gravity >= 0f) return 0f;
            float t = distance / speed;
            return Mathf.Min(0.5f * -gravity * t * t, distance * 0.5f);
        }

        /// <summary>
        /// Round AR1: the arrow on her bow's string is fit for the range - none (Meta 0: the next reload decides; a string ends on a
        /// loaded one that is not plain, ShotHold) or a plain one. Her bow in her hands, else the first of it on her belt; not found: true.
        /// </summary>
        public static bool LoadedPlain(EntityAlive e, ItemClass gun)
        {
            if (e == null || e.inventory == null || gun == null) return true;
            ItemValue iv = e.inventory.holdingItemItemValue;
            if (iv == null || iv.IsEmpty() || iv.type != gun.Id)
            {
                iv = null;
                for (int i = 0; i < e.inventory.SlotCount && iv == null; i++)
                {
                    ItemStack st = e.inventory.GetItem(i);
                    if (st != null && !st.IsEmpty() && st.itemValue != null && st.itemValue.type == gun.Id) iv = st.itemValue;
                }
            }
            return iv == null || iv.Meta <= 0 || PlainArrow(LoadedAmmo(iv));
        }

        /// <summary>Round AR1: the ammo on a launcher's string now (its selected type), or null.</summary>
        public static ItemClass LoadedAmmo(ItemValue held)
        {
            ItemActionRanged r = held != null && !held.IsEmpty() ? ScAmmo.RangedAction(held.ItemClass) : null;
            if (r == null) return null;
            int i = held.SelectedAmmoTypeIndex;
            return i >= 0 && i < r.MagazineItemNames.Length ? ItemClass.GetItemClass(r.MagazineItemNames[i], true) : null;
        }

        /// <summary>
        /// Round AR1: her look point on a bow string (LookAt) - the target's middle raised by DropMeters over the distance from her
        /// eye, with the speed and gravity vanilla's ProjectileMoveScript.Fire gives her arrow (the same EffectManager calls, on the
        /// bow she holds and its loaded arrow's projectile action).
        /// </summary>
        private static void BowLook(EntityAlive self, Bout b, ItemValue held)
        {
            ItemActionProjectile p = ProjectileAction(LoadedAmmo(held));
            if (p == null) { b.LookKnown = false; return; }
            try
            {
                float v = EffectManager.GetValue(PassiveEffects.ProjectileVelocity, held, p.Velocity, self);
                float g = EffectManager.GetValue(PassiveEffects.ProjectileGravity, held, p.Gravity, self);
                b.LookAt = b.Aim + Vector3.up * DropMeters(Vector3.Distance(Eye(self), b.Aim), v, g);
                b.LookKnown = true;
            }
            catch (Exception e)
            {
                ScLog.Once("practice-bow-look", e);
                b.LookKnown = false;
            }
        }

        /// <summary>
        /// The task: one trigger pull - EntityAlive.Attack(false) then Attack(true), SCore's own pair. The guard covers it by the
        /// bout (Guard), so a burst gun's later rounds (ItemActionRanged.OnHoldingUpdate, on later frames) are covered too. A
        /// stale finished burst is cleared first, so the pull is never a dud. A burst the pull started is marked as practice's
        /// (MarkBurst: its rounds stay guarded if a fight starts mid-burst). The rounds it used are counted from the magazine and
        /// the gun's wear put back.
        /// </summary>
        public static void Fire(EntityAlive self, Bout b)
        {
            if (IsBowBout(b)) { FireBow(self, b); return; }        // round AR1: a draw and a release, the arrow registered
            b.NextShot = Time.time + Mathf.Max(0.3f, ScConfig.RangeShotSeconds);
            ForgetBurst(b);
            ClearStaleBurst(self);
            b.LastPull = Time.time;
            self.Attack(false);
            self.Attack(true);
            pulls++;
            MarkBurst(self, b);
            CountShots(self, b);
            KeepWear(self, b);
        }

        /// <summary>
        /// Round AR1, the task: a bow string's shot. A bow (ItemActionCatapult) is drawn - Attack(false) - and, with RangeBowDrawSeconds
        /// above 0 and the draw on (m_bActivated: not reloading, not within its Delay), let go later by DrawUpdate; a crossbow (a
        /// plain ItemActionLauncher) fires on the press, so it gets SCore's pair at once. An empty bow or crossbow is reloaded as in
        /// a fight: 0-XNPCCore reloads an empty held launcher within a second (its ready preload, whatever AutoReload says - a
        /// crossbow's is false), and a bow's pull on an empty string asks vanilla too. The arrows that leave on the pull are
        /// registered (Register).
        /// </summary>
        public static void FireBow(EntityAlive self, Bout b)
        {
            float now = Time.time;
            b.NextShot = now + Mathf.Max(0.3f, ScConfig.RangeShotSeconds);
            ItemActionRanged a;
            var d = RangedData(self, out a) as ItemActionLauncher.ItemActionDataLauncher;
            List<Transform> before = d != null ? new List<Transform>(d.projectileTs) : null;
            b.LastPull = now;
            self.Attack(false);
            pulls++;
            var cd = d as ItemActionCatapult.ItemActionDataCatapult;
            if (cd != null && cd.m_bActivated && DrawSeconds() > 0f)
            {
                b.DrawAt = now;
                b.DrawBefore = before;
                draws++;
                return;
            }
            before = Union(before, d);                          // round AR1 review: and the ones on it now (a press may load one)
            self.Attack(true);
            AfterArrow(self, b, d, before);
        }

        /// <summary>Round AR1 review: the projectiles of a snapshot and the ones on the launcher now (a pull registers any of them that left).</summary>
        private static List<Transform> Union(List<Transform> before, ItemActionLauncher.ItemActionDataLauncher d)
        {
            if (d == null || d.projectileTs == null) return before;
            var o = before != null ? new List<Transform>(before) : new List<Transform>();
            foreach (Transform t in d.projectileTs) if (t != null && !o.Contains(t)) o.Add(t);
            return o;
        }

        /// <summary>Round AR1: how long a bow is held drawn (RangeBowDrawSeconds, 0 to 3).</summary>
        public static float DrawSeconds() { return Mathf.Clamp(ScConfig.RangeBowDrawSeconds, 0f, 3f); }

        /// <summary>
        /// Round AR1, the task, each update at her spot while her bow is drawn (true: the draw holds the update - it waits, lets go
        /// or is let down here). The draw gone (a swap, a reload: m_bActivated off) frees the update; held DrawSeconds, it lets go
        /// (Attack(true)) once she is on her look point with a clear line - an enemy near or a blocked line ends the bout (the draw
        /// let down); a draw still waiting DrawWaitSeconds past its time is let down, and the next pull draws again.
        /// </summary>
        public static bool DrawUpdate(EntityAlive self, Bout b)
        {
            if (b == null || b.DrawAt < 0f) return false;
            ItemActionRanged a;
            var d = RangedData(self, out a) as ItemActionCatapult.ItemActionDataCatapult;
            if (d == null || !d.m_bActivated)
            {
                // round AR1 review: the draw ended on its own - an arrow that left meanwhile is hers all the same
                if (d != null && b.DrawBefore != null) { Register(self, b, d, b.DrawBefore); CountShots(self, b); }
                b.DrawAt = -1f;
                b.DrawBefore = null;
                return false;
            }
            b.DrawBefore = Union(b.DrawBefore, d);                 // merged build review: an arrow loaded during the draw is hers if it lets go by itself
            float now = Time.time, held = now - b.DrawAt;
            if (held < DrawSeconds()) return true;
            string hold = AimHold(self, b);
            if (hold == null && EnemyNear(self)) { b.EndWhy = "an enemy came near"; hold = "an enemy"; }
            bool person = false;
            if (hold == null && !Line(self, b, out person)) { blockedLines++; b.EndWhy = "the line to the target is blocked"; hold = "blocked"; }
            if (hold == null && person) { heldForLine++; hold = "someone in the line"; }
            if (hold != null)
            {
                if (b.EndWhy != null || held > DrawSeconds() + DrawWaitSeconds) CancelDraw(self, b);
                return true;
            }
            List<Transform> before = Union(b.DrawBefore, d);      // round AR1 review: and the ones on the string now
            b.DrawAt = -1f;
            b.DrawBefore = null;
            self.Attack(true);
            AfterArrow(self, b, d, before);
            b.NextShot = now + Mathf.Max(0.3f, ScConfig.RangeShotSeconds);
            return true;
        }

        /// <summary>Round AR1: a drawn bow is let down - vanilla's ItemActionCatapult.CancelAction (no arrow leaves); the draw mark goes.</summary>
        public static void CancelDraw(EntityAlive self, Bout b)
        {
            if (b == null || b.DrawAt < 0f) return;
            b.DrawAt = -1f;
            b.DrawBefore = null;
            try
            {
                ItemActionRanged a;
                var d = RangedData(self, out a) as ItemActionCatapult.ItemActionDataCatapult;
                if (d != null && d.m_bActivated && a is ItemActionCatapult cat) { cat.CancelAction(d); drawsLetDown++; }
            }
            catch (Exception e)
            {
                ScLog.Once("practice-bow-cancel", e);
            }
        }

        /// <summary>Round AR1: after a bow's release (or a crossbow's pull) - its arrows registered, the arrow counted from the magazine, the wear put back.</summary>
        private static void AfterArrow(EntityAlive self, Bout b, ItemActionLauncher.ItemActionDataLauncher d, List<Transform> before)
        {
            Register(self, b, d, before);
            CountShots(self, b);
            KeepWear(self, b);
        }

        /// <summary>
        /// Round AR1: the arrows her pull let go - the projectiles that were on her bow before it (before) and have left its list
        /// (ItemActionLauncher.ItemActionEffects fires them and takes them out, on the same call) and fly (State.Active) - are hers
        /// to guard, collect and despawn.
        /// </summary>
        private static void Register(EntityAlive self, Bout b, ItemActionLauncher.ItemActionDataLauncher d, List<Transform> before)
        {
            if (self == null || b == null || d == null || before == null) return;
            float now = Time.time;
            foreach (Transform t in before)
            {
                if (t == null || d.projectileTs.Contains(t)) continue;
                ProjectileMoveScript pms = t.GetComponent<ProjectileMoveScript>();
                if (pms == null || pms.state != ProjectileMoveScript.State.Active) continue;
                arrows.Add(new Arrow { Owner = self.entityId, MemberId = b.MemberId, Cid = b.Cid, Pms = pms, Bout = b, Fired = now });
                arrowsRegistered++;
            }
        }

        /// <summary>The rounds fired since the last look: the drops of the gun's magazine (Meta); a reload raises it and only resets the mark.</summary>
        public static void CountShots(EntityAlive self, Bout b)
        {
            ItemValue held = self.inventory != null ? self.inventory.holdingItemItemValue : null;
            if (held == null || held.IsEmpty() || held.type != b.GunType) return;
            int meta = held.Meta;
            if (b.LastMeta >= 0 && meta < b.LastMeta) b.Shots += b.LastMeta - meta;
            // round vo13: a firearm reloaded during an assigned string (a bow's every arrow is a reload: not that)
            else if (b.LastMeta >= 0 && meta > b.LastMeta && b.Assigned && !IsBowBout(b)) ScActivityVoice.Mark(b.MemberId, ScActivityVoice.Reload);
            b.LastMeta = meta;
        }

        /// <summary>
        /// The task, each update at her spot (before anything else): a fight on her ends the bout now, and practice's own burst
        /// stops (the re-check's minor A: the fight's first pull starts a clean burst, its own and unguarded). True when it did
        /// (b.EndWhy set).
        /// </summary>
        public static bool FightOn(EntityAlive self, Bout b)
        {
            if (!InFight(self)) return false;
            StopOwnBurst(b);
            b.EndWhy = "a fight started";
            return true;
        }

        /// <summary>
        /// The task, each update at her spot, after FightOn: practice's burst mark goes once that burst is over (it never covers
        /// another), the rounds fired since the last look are counted, the gun's wear put back, and a burst that reached the
        /// bout's rounds stopped.
        /// </summary>
        public static void FireUpdate(EntityAlive self, Bout b)
        {
            if (b.Burst != null && !OwnBurst(b)) ForgetBurst(b);
            CountShots(self, b);
            KeepWear(self, b);
            if (b.Shots >= Limit(b)) StopBurst(self);
        }

        /// <summary>
        /// The task: she leaves her spot - shoved off it (she walks back), or another action takes her (the task's Stop, the
        /// re-check's minor B) - so the bout leaves the guard's scope right here: practice's own burst stops whatever is on her,
        /// any other burst too when no fight is on, her rounds so far are counted and the gun's practice wear put back (every
        /// round up to now was practice's: UAI stops this task before another action's first pull). The walk back's limit counts
        /// from now (WalkFrom: the final-delta nit 1), so a short interruption late in a bout resumes rather than timing out.
        /// </summary>
        public static void LeaveFire(EntityAlive self, Bout b, float now)
        {
            if (b == null) return;
            CancelDraw(self, b);                                   // round AR1: a drawn bow is let down
            StopOwnBurst(b);
            if (!InFight(self)) StopBurst(self);
            CountShots(self, b);
            KeepWear(self, b);
            b.Phase = PhaseWalk;
            b.WalkFrom = now;
        }

        /// <summary>
        /// Round AS1, the task: an assigned string's rounds are fired - she leaves her spot as LeaveFire does (practice's burst stops,
        /// her rounds are counted, the gun's wear put back) and walks to her target: a standable cell in her own lane about a meter
        /// and a half in front of its face (VisitSpot). No such cell: the string just ends.
        /// </summary>
        public static void StartVisit(EntityAlive self, Bout b)
        {
            if (b == null || b.Phase == PhaseVisit) return;
            CancelDraw(self, b);                                   // round AR1 (none should be on: a string's last arrow is let go first)
            StopOwnBurst(b);
            if (!InFight(self)) StopBurst(self);
            CountShots(self, b);
            KeepWear(self, b);
            b.Phase = PhaseVisit;
            b.VisitFrom = Time.time;
            b.VisitArrived = b.EmoteAt = b.EmoteUntil = -1f;
            // round PF1 review fix 6: her route to this target's visit spot stopped short this session - the string just ends
            if (ScTraining.VisitLeftOutFor(b)) { b.EndWhy = "string done"; visitsSkipped++; return; }
            World w = self != null ? self.world : null;
            FacPiece t = default(FacPiece);
            bool found = false;
            if (ScRegistry.Ready) foreach (FacPiece f in Targets(ScRegistry.Community)) if (f.Pos == b.Target) { t = f; found = true; break; }
            Vector3 stand;
            if (w == null || !found || !VisitSpot(t.Pos, t.Rot, t.Aux, v => ScRange.WorldCell(w, v), ScZone.Contains, out stand))
            {
                b.EndWhy = "string done";
                visitsSkipped++;
                return;
            }
            b.VisitStand = stand;
            visits++;
        }

        /// <summary>
        /// Round AS1 (pure): where she stands to look at a target after a string - in its lane (the side it is shot from), the
        /// second cell out, a quarter meter toward the target (about 1.25 m from its face), else the first cell out; a cell she can
        /// stand in (ScRange.StandDy) inside the home zone. False for none (or a target with no lane).
        /// </summary>
        public static bool VisitSpot(Vector3i target, int rot, int aux, Func<Vector3i, int> cell, Func<Vector3i, bool> inZone, out Vector3 stand)
        {
            stand = Vector3.zero;
            Vector3i f = ScRange.Facing(rot);
            if (f == Vector3i.zero || cell == null) return false;
            if (ScRange.BackOf(aux)) f = new Vector3i(-f.x, 0, -f.z);
            foreach (int k in new[] { 2, 1 })
            {
                var at = new Vector3i(target.x + f.x * k, target.y, target.z + f.z * k);
                if (inZone != null && !inZone(at)) continue;
                bool unknown;
                int dy = ScRange.StandDy(at, cell, out unknown);
                if (dy == int.MinValue) continue;
                float pull = k == 2 ? 0.25f : 0f;
                stand = new Vector3(at.x + 0.5f - f.x * pull, at.y + dy, at.z + 0.5f - f.z * pull);
                return true;
            }
            return false;
        }

        /// <summary>
        /// Round PF1, the task's spot check while she waits to be placed (ScRoute.Step) on a bout's spot (an assigned string's
        /// or an automatic bout's) or a string's visit spot: null - still standable (two cells of room over a floor) inside the
        /// home zone and nobody else's (another live bout's spot or visit spot in that column); "" - a cell of it is not readable
        /// now; else why it is not hers any more.
        /// </summary>
        public static string SpotProblem(EntityAlive self, Bout b, Vector3 spot)
        {
            if (self == null || b == null) return "no bout";
            World w = self.world;
            if (w == null) return "";
            var feet = new Vector3i(Mathf.FloorToInt(spot.x), Mathf.FloorToInt(spot.y), Mathf.FloorToInt(spot.z));
            if (!ScZone.Contains(feet)) return "outside the home zone";
            foreach (Bout o in bouts.Values)
            {
                if (o == b || o.EndWhy != null) continue;
                if (SameColumn(o.Stand, feet) || (o.Phase == PhaseVisit && SameColumn(o.VisitStand, feet)))
                    return "another resident's spot";
            }
            bool unknown;
            int dy = ScRange.StandDy(feet, v => ScRange.WorldCell(w, v), out unknown);
            if (dy == 0) return null;
            return unknown ? "" : "no room to stand there";
        }

        private static bool SameColumn(Vector3 p, Vector3i c)
        {
            return Mathf.FloorToInt(p.x) == c.x && Mathf.FloorToInt(p.z) == c.z && Math.Abs(Mathf.FloorToInt(p.y) - c.y) <= 1;
        }

        /// <summary>Round AS1, the task: she reached the spot in front of her target.</summary>
        public static void VisitArrive(Bout b)
        {
            if (b == null || b.Phase != PhaseVisit || b.VisitArrived >= 0f) return;
            b.VisitArrived = Time.time;
        }

        /// <summary>
        /// Round AS1, the task, each update at the target: she looks at it for its kind's LookSeconds (and while the kind's own step
        /// there runs: PracticeKind.AtTarget), then plays an emote by the string's score (ScTraining.PlayEmote: hits on her target /
        /// rounds fired), holds it (EmoteHoldSeconds at most) and the string ends ("string done": the next starts from a new spot).
        /// </summary>
        public static void VisitStep(EntityAlive self, Bout b)
        {
            if (b == null || b.Phase != PhaseVisit || b.VisitArrived < 0f || b.EndWhy != null) return;
            float now = Time.time, since = now - b.VisitArrived;
            if (b.EmoteAt < 0f)
            {
                PracticeKind k = b.Kind;
                if (since < (k != null ? k.LookSeconds : 3f)) return;
                if (k != null && k.AtTarget(self, b, since)) return;
                string clip;
                float secs;
                bool played = ScTraining.PlayEmote(self, b.Hits, b.Shots, rnd.NextDouble(), out clip, out secs);
                // round vo13: her line on it, by the same band as the emote
                if (b.Assigned)
                    ScActivityVoice.Mark(b.MemberId, ScActivityVoice.BandPhase(ScTraining.Band(ScTraining.Score(b.Hits, b.Shots), ScConfig.RangeScoreGood, ScConfig.RangeScoreOk)));
                b.EmoteAt = now;
                b.EmoteUntil = now + (played ? Mathf.Min(Mathf.Max(0f, secs), ScTraining.EmoteHoldSeconds) + 0.5f : 0f);
                return;
            }
            if (now >= b.EmoteUntil) b.EndWhy = "string done";
        }

        /// <summary>
        /// Round AS1, the guard (pure but for the counts): a round of her assigned string that hit a block is on her target when its
        /// kind says so (PracticeKind.CountsHit: the target's own cells or its multi-block parent) - once a round, a shotgun's pellets
        /// and a penetrating round's later blocks included (one round: one frame and one magazine count). True when it counted.
        /// </summary>
        public static bool CountHit(Bout b, int frame, int meta, Vector3i hitBlock, Vector3i hitParent)
        {
            if (b == null || !b.Assigned || b.Phase != PhaseFire) return false;
            if (b.HitFrame == frame && b.HitMeta == meta) return false;     // this round already counted
            PracticeKind k = b.Kind;
            bool on = k != null ? k.CountsHit(hitBlock, hitParent, b.Target) : ScTraining.OnTarget(hitBlock, b.Target) || hitParent == b.Target;
            if (!on) return false;
            b.HitFrame = frame;
            b.HitMeta = meta;
            b.Hits++;
            return true;
        }

        /// <summary>
        /// Round AS1, the guard: a block hit of her assigned string, counted on her target when it is (CountHit; the frame and the
        /// magazine count make it once a round). Its own method, so the guard's Prefix reads no engine clock of its own.
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void NoteHit(Bout b, WorldRayHitInfo hitInfo, ItemValue gun)
        {
            try { if (CountHit(b, Time.frameCount, gun != null ? gun.Meta : 0, hitInfo.hit.blockPos, HitParent(hitInfo))) hitsOnTarget++; }
            catch (Exception e) { ScLog.Once("practice-hit-count", e); }
        }

        // ------------------------------------------------------------------ round AR1: her arrows (server) ----

        /// <summary>Round AR1, pure: the guard covers a registered arrow while it flies (State.Active), for ArrowCoverSeconds after its release at most.</summary>
        public static bool ArrowCovers(bool flying, float fired, float now) { return flying && now - fired <= ArrowCoverSeconds; }

        /// <summary>
        /// Round AR1, pure: a hit is this arrow's landing - the arrow (where it is now: it moved there in the physics step that hit)
        /// is within that step's travel (its speed x the step) plus LandingSlack of the hit point.
        /// </summary>
        public static bool LandingCovered(Vector3 hit, Vector3 arrowAt, float speed, float step)
        {
            float r = Math.Max(0f, speed) * Math.Max(0f, step) + LandingSlack;
            return (arrowAt - hit).sqrMagnitude <= r * r;
        }

        /// <summary>Round AR1, pure: an arrow lying this close to the target's middle is collected (meters: RangeBowCollectMeters).</summary>
        public static bool Collects(Vector3 arrowAt, Vector3 targetMiddle, float meters)
        {
            return meters > 0f && (arrowAt - targetMiddle).sqrMagnitude <= meters * meters;
        }

        /// <summary>Round AR1: an arrow's world position (its transform's, plus the floating origin's offset).</summary>
        private static Vector3 WorldPos(ProjectileMoveScript p) { return p.transform.position + Origin.position; }

        /// <summary>
        /// Round AR1, the guard (its own method, so the Prefix reads no engine clock): the registered arrow of this shooter whose
        /// landing this hit is (ArrowCovers, LandingCovered; the nearest), or null.
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static Arrow ArrowLanding(int attackerId, WorldRayHitInfo hitInfo)
        {
            if (hitInfo == null) return null;
            try
            {
                float now = Time.time, step = Time.fixedDeltaTime, best = float.MaxValue;
                Vector3 at = hitInfo.hit.pos;
                Arrow found = null;
                foreach (Arrow a in arrows)
                {
                    if (a.Owner != attackerId || a.Pms == null) continue;
                    if (!ArrowCovers(a.Pms.state == ProjectileMoveScript.State.Active, a.Fired, now)) continue;
                    Vector3 p = WorldPos(a.Pms);
                    if (!LandingCovered(at, p, a.Pms.velocity.magnitude, step)) continue;
                    float d = (p - at).sqrMagnitude;
                    if (d < best) { best = d; found = a; }
                }
                return found;
            }
            catch (Exception e)
            {
                ScLog.Once("practice-arrow-landing", e);
                return null;
            }
        }

        /// <summary>
        /// Round AR1, the guard: her registered arrow landed on a block - counted once for its own string, on the target when its kind
        /// says so (CountArrowHit), whatever that string does now (the last arrow lands while she walks to the target).
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void NoteArrowHit(Arrow a, WorldRayHitInfo hitInfo)
        {
            try { if (CountArrowHit(a, hitInfo.hit.blockPos, HitParent(hitInfo))) { hitsOnTarget++; arrowHits++; } }
            catch (Exception e) { ScLog.Once("practice-arrow-hit", e); }
        }

        /// <summary>Round AR1, pure: an arrow's first block hit counts for its string - on her target (its kind's CountsHit) adds a hit. True when it did.</summary>
        public static bool CountArrowHit(Arrow a, Vector3i hitBlock, Vector3i hitParent)
        {
            if (a == null || a.Counted) return false;
            a.Counted = true;
            Bout b = a.Bout;
            if (b == null || !b.Assigned) return false;
            PracticeKind k = b.Kind;
            bool on = k != null ? k.CountsHit(hitBlock, hitParent, b.Target) : ScTraining.OnTarget(hitBlock, b.Target) || hitParent == b.Target;
            if (!on) return false;
            b.Hits++;
            return true;
        }

        /// <summary>
        /// Round AR1, BowPractice.AtTarget: at the target after a bow string (true while it holds the look). The first update gathers:
        /// her arrows lying within RangeBowCollectMeters of the target's middle go back into her bag (by type), the rest of hers
        /// despawn (no item dropped), and a gather clip plays GatherSeconds (none to collect: a moment's look). Later updates wait
        /// for it to end.
        /// </summary>
        public static bool CollectStep(EntityAlive self, Bout b)
        {
            if (self == null || b == null) return false;
            float now = Time.time;
            if (b.CollectUntil >= 0f) return now < b.CollectUntil;
            int got = Collect(self, b);
            b.Collected += got;
            // round vo13: her line as she gathers them
            if (got > 0 && b.Assigned) ScActivityVoice.Mark(b.MemberId, ScActivityVoice.Arrows);
            float secs = 0f;
            string why;
            bool played = got > 0 && ScTraining.PlayClipFor(self, GatherClips[rnd.Next(GatherClips.Length)], GatherSeconds, out secs, out why);
            b.CollectUntil = now + (got <= 0 ? 0.5f : played ? Mathf.Min(Mathf.Max(1f, secs), GatherSeconds + 1f) : 1.5f);
            return true;
        }

        /// <summary>
        /// Round AR1: her arrows of this community - this string's ones stuck within RangeBowCollectMeters of her target's middle
        /// back into her bag (never more than the string fired and has not collected yet), the others despawned (an earlier string's
        /// left lying: booked lost at its end and replaced already); one still flying is left (the tick or the session's end takes
        /// it). How many went into her bag. Round AR1 review: one a player picked up is noted (NoteTaken).
        /// </summary>
        private static int Collect(EntityAlive self, Bout b)
        {
            var byType = new Dictionary<int, int>();
            var keep = new List<Arrow>();
            float now = Time.time;
            int room = Math.Max(0, b.Shots - b.Collected), bagged = 0;
            foreach (Arrow a in arrows)
            {
                if (a.Owner != self.entityId || a.Cid != b.Cid) { keep.Add(a); continue; }
                ProjectileMoveScript p = a.Pms;
                if (p == null) { if (PickedUp(p)) NoteTaken(a); continue; }      // gone already (broken on impact, vanilla's own time, picked up)
                if (ArrowCovers(p.state == ProjectileMoveScript.State.Active, a.Fired, now)) { keep.Add(a); continue; }
                // merged build review: picked up by a player this frame (vanilla's Destroy is deferred, so it is still here, Sticky
                // with no id) - the player's now, never bagged for her too
                if (p.state == ProjectileMoveScript.State.Sticky && p.ProjectileID == -1) { NoteTaken(a); continue; }
                if (a.Bout == b && bagged < room && p.state == ProjectileMoveScript.State.Sticky && p.itemValueProjectile != null
                    && Collects(WorldPos(p), b.Aim, ScConfig.RangeBowCollectMeters))
                {
                    int n;
                    byType.TryGetValue(p.itemValueProjectile.type, out n);
                    byType[p.itemValueProjectile.type] = n + 1;
                    bagged++;
                }
                Despawn(a);
            }
            arrows.Clear();
            arrows.AddRange(keep);
            int got = 0;
            foreach (KeyValuePair<int, int> kv in byType)
            {
                ItemValue iv = new ItemValue(kv.Key);
                int added = iv.ItemClass != null ? ScAmmo.AddRounds(self, iv, kv.Value) : 0;
                got += added;
                if (added < kv.Value) ScLog.Verbose("practice: " + b.Name + " has no room for " + (kv.Value - added) + " collected " + (iv.ItemClass != null ? iv.ItemClass.GetItemName() : "arrow(s)"));
            }
            arrowsCollected += got;
            return got;
        }

        /// <summary>
        /// Round AR1: an arrow of hers leaves the world with no item dropped - its ProjectileID set to -1 first (vanilla's OnDestroy
        /// drops a stuck arrow only with an id), then out of ProjectileManager (which destroys it) or destroyed outright. True for a
        /// live one (flying or stuck; round AR1 review: only those count as despawned - a broken one is only cleared away).
        /// </summary>
        private static bool Despawn(Arrow a)
        {
            ProjectileMoveScript p = a != null ? a.Pms : null;
            if (p == null) return false;
            try
            {
                bool live = Live(p.state);
                int id = p.ProjectileID;
                p.ProjectileID = -1;
                if (id == -1 || !ProjectileManager.RemoveProjectile(id)) UnityEngine.Object.Destroy(p.gameObject);
                if (live) arrowsDespawned++;
                return live;
            }
            catch (Exception e)
            {
                ScLog.Once("practice-arrow-despawn", e);
                return false;
            }
        }

        /// <summary>Round AR1 review, pure: an arrow in this state is still in the world as one - flying or stuck (not broken, not gone).</summary>
        public static bool Live(ProjectileMoveScript.State st)
        {
            return st != ProjectileMoveScript.State.Dead && st != ProjectileMoveScript.State.Destroyed && st != ProjectileMoveScript.State.StickyDestroyed;
        }

        /// <summary>
        /// Round AR1 review: an arrow of hers a player picked up - destroyed (Unity's null) while stuck with no ProjectileID: vanilla's
        /// TryCollect (the host's or a single player's; a client's copy of her arrow never sticks) puts it in the player's bag, sets
        /// the id to -1 and destroys it. Her own despawns set the id too but drop the arrow from the list at once; vanilla's own
        /// time (StickyDestroyed) and an unloaded chunk (the id kept) are not pickups.
        /// </summary>
        public static bool PickedUp(ProjectileMoveScript p)
        {
            return !ReferenceEquals(p, null) && p == null && p.state == ProjectileMoveScript.State.Sticky && p.ProjectileID == -1;
        }

        /// <summary>Round AR1 review: an arrow of hers was picked up - booked for her session (TakeTaken).</summary>
        private static void NoteTaken(Arrow a)
        {
            if (a == null) return;
            long key = TakenKey(a.Cid, a.MemberId);
            int n;
            taken.TryGetValue(key, out n);
            taken[key] = n + 1;
            arrowsTaken++;
        }

        private static long TakenKey(int cid, int memberId) { return ((long)cid << 32) | (uint)memberId; }

        /// <summary>
        /// Round AR1 review, ScTraining (her bow session's tick and end): her arrows players picked up since the last call, for this
        /// community's member - they count against her session as arrows handed out and not back.
        /// </summary>
        public static int TakeTaken(int cid, int memberId)
        {
            long key = TakenKey(cid, memberId);
            int n;
            if (!taken.TryGetValue(key, out n)) return 0;
            taken.Remove(key);
            return Math.Max(0, n);
        }

        /// <summary>
        /// Round AR1, ScTraining.FinishBow: her arrows (this community's member) still in the world despawn. How many (live ones only;
        /// round AR1 review: one a player picked up is noted).
        /// </summary>
        public static int DespawnArrows(int cid, int memberId)
        {
            int n = 0;
            for (int i = arrows.Count - 1; i >= 0; i--)
            {
                Arrow a = arrows[i];
                if (a.Cid != cid || a.MemberId != memberId) continue;
                if (PickedUp(a.Pms)) NoteTaken(a);
                else if (a.Pms != null && Despawn(a)) n++;            // gone already: only off the list
                arrows.RemoveAt(i);
            }
            return n;
        }

        /// <summary>Round AR1, the world shutting down (before its save): every practice arrow despawns, so none drops as an item on the way out.</summary>
        public static void DespawnAllArrows()
        {
            foreach (Arrow a in arrows) Despawn(a);
            arrows.Clear();
        }

        /// <summary>Round AR1: the practice arrows of a member out in the world now (sc facility train).</summary>
        public static int ArrowCount(int memberId)
        {
            int n = 0;
            foreach (Arrow a in arrows) if (a.MemberId == memberId && a.Pms != null) n++;
            return n;
        }

        /// <summary>
        /// Round AR1, the tick: arrows gone (broken on impact, picked up by a player, vanilla's own time) leave the list, and ones of
        /// hers left lying past KeepSeconds despawn. Round AR1 review: one a player picked up is noted (NoteTaken).
        /// </summary>
        public static void SweepArrows(float now)
        {
            if (arrows.Count == 0) return;
            for (int i = arrows.Count - 1; i >= 0; i--)
            {
                Arrow a = arrows[i];
                ProjectileMoveScript p = a.Pms;
                bool gone = p == null || !Live(p.state);
                if (!gone && now - a.Fired <= KeepSeconds(a)) continue;
                if (PickedUp(p)) NoteTaken(a);
                else if (!gone) Despawn(a);
                arrows.RemoveAt(i);
            }
        }

        /// <summary>
        /// Round AR1 review, pure: how long an arrow of hers may lie - ArrowKeepSeconds, or for a longer string (BoutSeconds scales with
        /// its arrows) its time at the spot, the walk and the visit's extra time, so her visit always finds it.
        /// </summary>
        public static float KeepSeconds(Arrow a)
        {
            float bout = a != null && a.Bout != null ? BoutSeconds(a.Bout) + Math.Max(0, ScConfig.RangeWalkSeconds) + VisitExtraSeconds : 0f;
            return Math.Max(ArrowKeepSeconds, bout);
        }

        /// <summary>The block hit and its multi-block parent (itself for a plain block).</summary>
        private static Vector3i HitParent(WorldRayHitInfo hitInfo)
        {
            Vector3i pos = hitInfo.hit.blockPos;
            BlockValue bv = hitInfo.hit.blockValue;
            Block bl = bv.Block;
            if (bl != null && bl.isMultiBlock && bv.ischild && bl.multiBlockPos != null) return bl.multiBlockPos.GetParentPos(pos, bv);
            return pos;
        }

        private static ItemActionRanged.ItemActionDataRanged RangedData(EntityAlive e, out ItemActionRanged action)
        {
            action = null;
            Inventory inv = e != null ? e.inventory : null;
            if (inv == null || inv.holdingItem == null || inv.holdingItem.Actions == null || inv.holdingItem.Actions.Length == 0) return null;
            action = inv.holdingItem.Actions[0] as ItemActionRanged;
            ItemInventoryData d = inv.holdingItemData;
            if (action == null || d == null || d.actionData == null || d.actionData.Count == 0) return null;
            return d.actionData[0] as ItemActionRanged.ItemActionDataRanged;
        }

        /// <summary>Her gun's burst is still firing (vanilla's burst machine: started, not finished): the next pull waits.</summary>
        public static bool BurstRunning(EntityAlive e)
        {
            ItemActionRanged a;
            return BurstRunning(RangedData(e, out a));
        }

        /// <summary>Pure: a burst started and not finished (ItemActionRanged.OnHoldingUpdate fires its next round on a later frame).</summary>
        public static bool BurstRunning(ItemActionRanged.ItemActionDataRanged d)
        {
            return d != null && d.burstShotStarted && !d.burstShotFinished;
        }

        /// <summary>
        /// A burst still firing is stopped - vanilla's own ResetBurstShot, what its release does when a burst is over - so no round
        /// leaves after the bout's scope. OnHoldingUpdate then turns the firing state off itself.
        /// </summary>
        public static void StopBurst(EntityAlive e)
        {
            ItemActionRanged a;
            ItemActionRanged.ItemActionDataRanged d = RangedData(e, out a);
            if (StopBurst(a, d)) stoppedBursts++;
        }

        /// <summary>StopBurst on the gun's action and its data (no world, no clock). True when a running burst was stopped.</summary>
        public static bool StopBurst(ItemActionRanged a, ItemActionRanged.ItemActionDataRanged d)
        {
            if (a == null || !BurstRunning(d)) return false;
            a.ResetBurstShot(d);
            return true;
        }

        /// <summary>A burst left marked finished (a release that never reset it) would make the next press a dud: cleared first.</summary>
        private static void ClearStaleBurst(EntityAlive e)
        {
            ItemActionRanged a;
            ItemActionRanged.ItemActionDataRanged d = RangedData(e, out a);
            if (ClearStaleBurst(a, d)) staleBursts++;
        }

        /// <summary>ClearStaleBurst on the gun's action and its data (no world, no clock). True when it cleared one.</summary>
        public static bool ClearStaleBurst(ItemActionRanged a, ItemActionRanged.ItemActionDataRanged d)
        {
            if (a == null || d == null || !d.burstShotFinished) return false;
            a.ResetBurstShot(d);
            return true;
        }

        /// <summary>Fire, right after her pull: a burst it started (still running: a burst gun's 2nd..Nth round to come) is practice's.</summary>
        private static void MarkBurst(EntityAlive self, Bout b)
        {
            ItemActionRanged a;
            ItemActionRanged.ItemActionDataRanged d = RangedData(self, out a);
            if (a == null || !BurstRunning(d)) return;
            MarkBurst(b, a, d, a.GetBurstCount(d));
        }

        /// <summary>
        /// MarkBurst on the gun's action and its data (pure: no world, no clock - the burst's own m_LastShotTime, its first round's
        /// time). True when marked: a running burst with a key (KeyOf); its rounds can fire until BurstSpan after the first.
        /// </summary>
        public static bool MarkBurst(Bout b, ItemActionRanged a, ItemActionRanged.ItemActionDataRanged d, int burstCount)
        {
            int key;
            if (b == null || a == null || !BurstRunning(d) || !KeyOf(d, out key)) return false;
            b.Burst = d;
            b.BurstAction = a;
            b.BurstKey = key;
            b.BurstUntil = d.m_LastShotTime + BurstSpan(burstCount, d.Delay);
            b.BurstStopped = false;
            return true;
        }

        /// <summary>
        /// Pure: how long after its first round a burst of this many rounds can still fire one - vanilla fires each next round on
        /// the first frame its Delay (60 / RoundsPerMinute) has passed, so a tenth of a second for each and half a second on top.
        /// </summary>
        public static float BurstSpan(int burstCount, float delay)
        {
            return Math.Max(0, burstCount - 1) * (Math.Max(0.05f, delay) + 0.1f) + 0.5f;
        }

        /// <summary>The mark goes: the burst is over (finished, stopped, or another's round was seen).</summary>
        public static void ForgetBurst(Bout b)
        {
            if (b == null) return;
            b.Burst = null;
            b.BurstAction = null;
            b.BurstStopped = false;
        }

        /// <summary>
        /// Practice's own burst stops, whatever is on her (FightOn, LeaveFire, End: pure, no world, no clock), and the mark goes.
        /// True when a running burst was stopped.
        /// </summary>
        public static bool StopOwnBurst(Bout b)
        {
            if (b == null || b.Burst == null) return false;
            bool stopped = OwnBurst(b) && StopBurst(b.BurstAction, b.Burst);
            if (stopped) stoppedBursts++;
            ForgetBurst(b);
            return stopped;
        }

        /// <summary>
        /// The guard, on a round of her own burst with a fight on (GuardOwnStop; pure): that round stays guarded, and the burst
        /// stops - vanilla's ResetBurstShot inside its TryExecuteAction is safe, the burst's end test after fireShot then finds it
        /// not started. The round is remembered (its time and magazine) so its other rays stay guarded (StoppedRound).
        /// </summary>
        public static bool StopMidRound(Bout b)
        {
            int meta;
            if (b == null || b.Burst == null || !MetaOf(b.Burst, out meta)) return false;
            b.BurstStopped = true;
            b.BurstStopShot = b.Burst.m_LastShotTime;
            b.BurstStopMeta = meta;
            bool stopped = StopBurst(b.BurstAction, b.Burst);
            if (stopped) stoppedBursts++;
            return stopped;
        }

        /// <summary>
        /// Practice does not wear the gun (the fix round's minor 4; SC has no repair for its people's guns): the UseTimes vanilla
        /// added for each round (ItemActionRanged's DegradationPerUse) goes back to what it was when practice first saw this very
        /// gun - the same ItemValue object - in her hand. Another gun in her hand (a swap, a gun handed over) is marked afresh and
        /// the old one is never touched again; a lower value (a repair) becomes the new mark. Ammo stays spent (decision 36).
        /// </summary>
        public static void KeepWear(EntityAlive self, Bout b)
        {
            KeepWear(self != null && self.inventory != null ? self.inventory.holdingItemItemValue : null, b);
        }

        /// <summary>KeepWear on the item in her hand (pure: no world, no clock).</summary>
        public static void KeepWear(ItemValue held, Bout b)
        {
            if (b == null) return;
            if (held == null || held.IsEmpty() || !PracticeWeapon(b, held.ItemClass)) { b.WearGun = null; return; }     // round AR1: a bow string's bow too
            if (!ReferenceEquals(held, b.WearGun)) { b.WearGun = held; b.WearMark = held.UseTimes; return; }
            float now = held.UseTimes;
            if (now > b.WearMark)
            {
                wearUndone += now - b.WearMark;
                held.UseTimes = b.WearMark;
            }
            else if (now < b.WearMark) b.WearMark = now;
        }

        // ------------------------------------------------------------------ her hand after a bout (ScArms) ----

        /// <summary>
        /// ScArms.PracticeDraw drew her gun (of gunType) for her bout; heldMelee: she held her pair's melee weapon before. The
        /// first draw of a bout says what she held before it.
        /// </summary>
        public static void NoteDraw(int entityId, bool heldMelee, int gunType)
        {
            Bout b = BoutOf(entityId);
            if (b == null) return;
            if (!b.Drew) { b.Drew = true; b.BackToMelee = heldMelee; }
            b.DrawnType = gunType;
        }

        /// <summary>End: her melee weapon goes back in her hand once she is free (ScArms), for BackSeconds at most.</summary>
        public static void NoteBack(int entityId, int gunType, float now)
        {
            backs[entityId] = new Back { GunType = gunType, Until = now + BackSeconds };
        }

        /// <summary>ScArms: a swap back is waiting for her (not past BackSeconds; an old one is dropped here). gunType: the drawn gun.</summary>
        public static bool BackPending(int entityId, float now, out int gunType)
        {
            gunType = -1;
            Back k;
            if (backs.Count == 0 || !backs.TryGetValue(entityId, out k)) return false;
            if (now > k.Until) { DropBack(entityId, "not free for " + BackSeconds.ToString("0") + " s: she keeps the gun"); return false; }
            gunType = k.GunType;
            return true;
        }

        /// <summary>ScArms: the swap back is made (why null) or given up (why: her hand changed, she went on watch, ...).</summary>
        public static void DropBack(int entityId, string why)
        {
            if (!backs.Remove(entityId)) return;
            if (why == null) swapsBack++;
            else
            {
                backsDropped++;
                ScLog.Verbose("practice: no swap back for " + entityId + ": " + why);
            }
        }

        /// <summary>
        /// The tick (pure but for the log): swaps back past BackSeconds that nobody asked for again - she died or unloaded, so
        /// BackPending never ran for her - are dropped (the re-check's nit D). How many.
        /// </summary>
        public static int PruneBacks(float now)
        {
            if (backs.Count == 0) return 0;
            List<int> old = null;
            foreach (KeyValuePair<int, Back> kv in backs)
                if (now > kv.Value.Until) (old ?? (old = new List<int>())).Add(kv.Key);
            if (old == null) return 0;
            foreach (int id in old) DropBack(id, "not asked for in " + BackSeconds.ToString("0") + " s (died or unloaded)");
            return old.Count;
        }

        /// <summary>
        /// The guard is really on Hit (the fix round's nit): Prepare found Hit, and Harmony's patch info on it shows SC's Prefix and
        /// Finalizer. Looked at once; without it no bout starts this session (logged once) - no practice round may fly unguarded.
        /// </summary>
        public static bool GuardInPlace()
        {
            if (!guardReady) return false;
            if (guardChecked) return guardApplied;
            guardChecked = true;
            try
            {
                HarmonyLib.Patches info = HarmonyLib.Harmony.GetPatchInfo(HitTarget());
                guardApplied = info != null && Ours(info.Prefixes, "Prefix") && Ours(info.Finalizers, "Finalizer");
            }
            catch (Exception e)
            {
                ScLog.Once("practice-guard-check", e);
                guardApplied = false;
            }
            if (!guardApplied) ScLog.Err("practice: the no-damage guard is not on ItemActionAttack.Hit (Harmony shows no SC prefix and finalizer there) - live target practice is off this session, its shots would damage blocks");
            return guardApplied;
        }

        private static bool Ours(IEnumerable<HarmonyLib.Patch> ps, string name)
        {
            if (ps == null) return false;
            foreach (HarmonyLib.Patch p in ps)
                if (p != null && p.PatchMethod != null && p.PatchMethod.DeclaringType == typeof(Patch_PracticeHit) && p.PatchMethod.Name == name) return true;
            return false;
        }

        // ------------------------------------------------------------------ the no-damage guard ----

        /// <summary>The guard's target: ItemActionAttack.Hit (static; every hitscan shot, melee swing, projectile and trap lands through it).</summary>
        public static MethodBase HitTarget()
        {
            return AccessTools.DeclaredMethod(typeof(ItemActionAttack), "Hit");
        }

        /// <summary>
        /// Practice shots do no block damage, and hit nothing but enemies. On a round the guard covers (Guard: her bout at its
        /// spot with no fight on her - every frame of a burst included - or a round of her own burst, a fight on or not), from her
        /// firearm: a block or terrain hit runs with vanilla's BlockDamagePercent and TerrainDamagePercent at 0 for that one call
        /// (no damage; the impact effect and sound stay; the cached per-block damage is invalidated after it, so her next real
        /// shot recomputes it); a hit on any entity that is not an Enemy (a zombie, a hostile animal, a raider, a hostile
        /// survivor) is skipped. A round of her own burst with a fight on stops that burst (StopMidRound). Everything else passes
        /// untouched. Round AR1: a bow string's bow or crossbow is her practice weapon too (PracticeWeapon), and one of her registered
        /// practice arrows landing (ArrowLanding) is guarded the same way whatever her bout does by then - the string over, the bout
        /// ended, a fight started - and its first block hit counts for its own string (NoteArrowHit).
        /// </summary>
        [HarmonyPatch]
        public static class Patch_PracticeHit
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                if (HitTarget() != null) { guardReady = true; return true; }
                ScLog.Err("ItemActionAttack.Hit not found (game update?) - no practice bout starts: its shots would damage the targets");
                guardReady = false;
                return false;
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return HitTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(WorldRayHitInfo hitInfo, int _attackerEntityId, ItemValue damagingItemValue, ref bool __state)
            {
                __state = false;
                Bout b = null;
                if ((bouts.Count == 0 || !bouts.TryGetValue(_attackerEntityId, out b)) && arrows.Count == 0) return true;
                try
                {
                    // round AR1: one of her registered practice arrows landing is practice's, whatever her bout does now (or none)
                    Arrow arrow = arrows.Count > 0 ? ArrowLanding(_attackerEntityId, hitInfo) : null;
                    if (arrow == null && b == null) return true;
                    if (hitInfo == null || hitInfo.tag == null || damagingItemValue == null) return true;
                    if (arrow == null && !PracticeWeapon(b, damagingItemValue.ItemClass)) return true;     // round AR1: a bow string's bow too
                    EntityAlive me = Attacker(_attackerEntityId);
                    bool fight = InFight(me);
                    int g = arrow != null ? GuardArrow : Guard(b, fight);
                    if (g == GuardArrow) arrowsGuarded++;
                    if (g == GuardScope || g == GuardNone) ForgetBurst(b);     // not a round of her marked burst: that burst is over
                    if (g == GuardNone) return true;
                    if (g == GuardOwnStop) StopMidRound(b);                    // the re-check's minor A: a fight came mid-burst
                    if (g == GuardOwnStop) fightRounds++;                     // once per round (the final-delta nit 3): its other rays are GuardStopped
                    if (GameUtils.IsBlockOrTerrain(hitInfo.tag))
                    {
                        savedBlock = ItemActionAttack.BlockDamagePercent;
                        savedTerrain = ItemActionAttack.TerrainDamagePercent;
                        ItemActionAttack.BlockDamagePercent = 0f;
                        ItemActionAttack.TerrainDamagePercent = 0f;
                        __state = true;
                        guardedBlockHits++;
                        if (arrow != null) NoteArrowHit(arrow, hitInfo);                                // round AR1: once an arrow, for its string
                        else if (b.Assigned && b.Phase == PhaseFire) NoteHit(b, hitInfo, damagingItemValue);     // round AS1: the string's score
                        return true;
                    }
                    if (hitInfo.tag.StartsWith("E_"))
                    {
                        // the fix round's minor 2: only an enemy takes a practice round - a vehicle, drone, turret, trader, pet or
                        // anyone else (scattered, or through a penetrating round) takes nothing; an entity not found takes nothing
                        Entity hit = null;
                        try { hit = ItemActionAttack.FindHitEntity(hitInfo); }
                        catch (Exception e) { ScLog.Once("practice-hit-entity", e); }       // not found: it takes nothing
                        if (!Enemy(me, hit))
                        {
                            skippedEntityHits++;
                            return false;
                        }
                    }
                }
                catch (Exception e)
                {
                    ScLog.Once("practice-hit", e);
                }
                return true;
            }

            [HarmonyFinalizer]
            public static void Finalizer(bool __state, ItemActionAttack.AttackHitInfo _attackDetails)
            {
                if (!__state) return;
                ItemActionAttack.BlockDamagePercent = savedBlock;
                ItemActionAttack.TerrainDamagePercent = savedTerrain;
                if (_attackDetails != null) _attackDetails.hardnessScale = -1f;      // its cached damage per hit (0 now) is worked out again next hit
            }
        }

        // ------------------------------------------------------------------ console ----

        /// <summary>sc facility's practice line (under the Range's).</summary>
        public static string ConsoleLine()
        {
            Community c = ScRegistry.Ready ? ScRegistry.Community : null;
            int day = ScCommunity.Today, cid = ScRegistry.Ready ? ScRegistry.CurrentId : 0;
            int targets = c != null ? Targets(c).Count : 0;
            var ends = new StringBuilder();
            foreach (KeyValuePair<string, int> kv in endWhys) ends.Append(ends.Length > 0 ? ", " : "").Append(kv.Key).Append(' ').Append(kv.Value);
            return "practice: " + (ScConfig.RangePractice ? "on" : "off") + "; " + bouts.Count + " live bout(s); today " + FiredOn(c, day) + " fired, automatic "
                   + AutoUsed(cid, day) + " of " + AutoCap(targets, ScConfig.RangeAutoBouts) + " (" + targets + " target(s)), Target practice "
                   + (c != null && ScFacDay.UsedOn(c, ScRange.PracticeDay, day) ? "called" : "not called") + "; this session " + started + " started, " + firedBouts + " fired ("
                   + rounds + " rounds), " + unfiredBouts + " unfired, " + pulls + " pulls, block hits guarded " + guardedBlockHits + ", non-enemy hits skipped " + skippedEntityHits
                   + ", held for someone in the line " + heldForLine + ", held for her aim " + heldForAim + ", lines blocked " + blockedLines
                   + ", bursts stopped " + stoppedBursts + ", stale bursts cleared " + staleBursts + ", own-burst rounds guarded in a fight " + fightRounds + ", wear undone " + wearUndone.ToString("0.##", CultureInfo.InvariantCulture)
                   + " uses, swaps back " + swapsBack + " (dropped " + backsDropped + ", waiting " + backs.Count + "), assigned strings' visits " + visits + " (no spot " + visitsSkipped
                   + "), rounds on target " + hitsOnTarget + "; bow strings: draws " + draws + " (let down " + drawsLetDown + "), arrows registered " + arrowsRegistered
                   + ", landings guarded " + arrowsGuarded + " (" + arrowHits + " on target), collected " + arrowsCollected + ", despawned " + arrowsDespawned + ", picked up by a player " + arrowsTaken + ", out now " + arrows.Count
                   + (guardChecked && !guardApplied ? "; THE GUARD IS NOT ON HIT: no bouts" : "")
                   + (ends.Length > 0 ? "; ends: " + ends : "");
        }

        /// <summary>
        /// sc facility practice [&lt;member&gt; | stop [&lt;member&gt;] | reset]: the state, the live bouts and who would practice next; a bout now
        /// for one member at a free target (her free test and the slots skipped, not the target or her spot); end bouts; clear today's
        /// Target practice.
        /// </summary>
        public static void ConsoleCmd(List<string> p, Func<string, Member> find, Action<string> output)
        {
            if (!ScCommunity.IsHost || !ScRegistry.Loaded) { output("[SC] target practice runs on the host, with a community loaded"); return; }
            World w = ScCommunity.World;
            Community c = ScRegistry.Community;
            string a = p.Count > 2 ? p[2].ToLowerInvariant() : "";
            if (a == "reset")
            {
                c.FacDays.Remove(ScRange.PracticeDay);
                ScRegistry.SaveAtomic();
                output("[SC] today's Target practice cleared");
                return;
            }
            if (a == "stop")
            {
                Member sm = p.Count > 3 ? find(p[3]) : null;
                var stop = new List<Bout>();
                foreach (Bout b in bouts.Values) if (sm == null || b.MemberId == sm.Id) stop.Add(b);
                foreach (Bout b in stop) { b.EndWhy = "stopped from the console"; EndNow(b); }      // each in its own community's scope
                output("[SC] " + stop.Count + " bout(s) stopped");
                return;
            }
            if (a.Length > 0)
            {
                Member m = find(p[2]);
                if (m == null) { output("[SC] usage: sc facility practice [<id|name> | stop [<id|name>] | reset]"); return; }
                EntityAlive npc = ScCommunity.FindNpc(m.Id);
                if (npc == null) { output("[SC] " + m.Name + ": no body loaded"); return; }
                if (Practicing(npc.entityId)) { output("[SC] " + m.Name + " is practicing already"); return; }
                string no = WhyNotShooter(m, npc, false);
                FacPiece free = default(FacPiece);
                bool any = false;
                foreach (FacPiece t in Targets(c)) if (!TargetBusy(t.Pos, -1)) { free = t; any = true; break; }
                if (!any) { output("[SC] no free target with a lane in a working range"); return; }
                string why;
                bool ok = Begin(w, m, npc, free, "console", true, out why);
                output("[SC] " + m.Name + ": " + (ok ? "a bout at " + free.Pos : "no bout - " + why) + (no != null ? " (note: " + no + ")" : ""));
                return;
            }
            output("[SC] " + ScRange.ConsoleLine());
            output("[SC] " + ConsoleLine());
            foreach (Bout b in bouts.Values)
                output("[SC]   " + b.Name + " (" + b.Origin + "): target " + b.Target + ", spot " + b.Feet + " " + b.Dist + " out, " + (b.Phase == PhaseWalk ? "walking" : b.Phase == PhaseVisit ? "at the target after her string" : "at the spot")
                       + ", " + b.Shots + "/" + Limit(b) + " rounds" + (b.Assigned ? " (" + b.Hits + " on target)" : "") + ", " + (Time.time - b.Started).ToString("0", CultureInfo.InvariantCulture) + " s");
            var why2 = new List<string>();
            List<Member> next = Candidates(ScCommunity.Today, why2);
            var names = new List<string>();
            int ucid = ScRegistry.CurrentId, uday = ScCommunity.Today;
            foreach (Member m in next)
            {
                int un = UnfiredOn(ucid, m.Id, uday);
                names.Add(m.Name + " (Shooting " + m.Skill(Skill.Shooting).Level + (un > 0 ? ", " + un + " unfired today: last" : "") + ")");
            }
            output("[SC] would practice next: " + (names.Count > 0 ? string.Join(", ", names.ToArray()) : "nobody") + "; Target practice: " + (WhyNotTargetPractice() ?? "ready"));
            foreach (string s in why2) output("[SC]   " + s);
        }
    }
}
