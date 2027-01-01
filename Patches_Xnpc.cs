using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace SurvivorCommunity
{
    /// <summary>
    /// Every patch on a 0-XNPCCore type (NPCSdcsCharacters.dll), for the classes SC drives on XNPC's body (ScXnpc): the
    /// survivor classes the community owns and, since M10, SC's raider classes - plus the ones on SCore and vanilla
    /// classes that only these bodies need (X8-X13). The numbering is the migration design's (section 1.2).
    ///
    ///   X1  EModelSdcsNpc.createModel        prefix   the body is built from SC's look, not XNPC's preset archetype;
    ///                                                 (round MP1) a client's copy from the server's look (ScLooks.ForEntity)
    ///   X1b MinEventActionSdcsApplyLook      prefix   XNPC's look applier never reaches one of ours (belt and braces);
    ///                                                 (3.4, round R1) a bandit raider goes through to X1c
    ///   X1c SdcsLookApplier.Apply            prefix   (3.4 build, round R1; ScBandits.Patch_GearOnly) a bandit raider gets the
    ///                                                 applier's gear-only half: 0-XNPCCore's weapon roll, ammo and hand
    ///   X2  EModelSdcsNpc.GenerateMeshes     postfix  eyes re-rooted on the head after every build (and hit colliders)
    ///   X3  AvatarSdcsNpcController.SdcsLevelTick                    prefix   no XNPC kill levels on members and stand-ins (D8)
    ///                                                                         nor on raiders (M10-D3); postfix: no regen
    ///   X4  AvatarSdcsNpcController.SdcsWearTick                     prefix   no no-wear buff: work tools wear; (round WW1)
    ///                                                                         weapons and armor are kept as they are instead
    ///   X5  AvatarSdcsNpcController.SdcsFailoverTick / SdcsCloseRangeTick / SdcsTryWorldEntryRearm
    ///                                                                prefix   XNPC never swaps the hand during a medical use;
    ///                                                                         overwhelmed keeps the gun up close (ScArms);
    ///                                                                         melee-lead raiders keep melee (M10-D1);
    ///                                                                         (round tm1) team strength: ScTeam's
    ///                                                                         verdict; (round k4) the posture
    ///                                                                         (ScPosture) and the one hand rule
    ///   X6  AvatarSdcsNpcController.SdcsChooseMeleeFallback          prefix   XNPC's melee choice is the pair's melee weapon
    ///   X7  AvatarSdcsNpcController.Update   postfix  SC's aim pose, written after XNPC's whole frame (and its carry pose kept)
    ///   X8  EntityAliveSDXV4.SetModelLayer   prefix   our bodies' own colliders are lifted out of their own attack ray
    ///   X9  EntityTrader.AllowActivationCommand      postfix  no talk prompt (and nothing on E) on a raider; no "Trade"
    ///                                                         on an NPC body that has no trader (it locked the game)
    ///   X10 AutoTurretFireController / MiniTurretFireController / MotionSensorController.shouldIgnoreTarget
    ///                                                postfix  player turrets shoot raiders as enemies, motion sensors
    ///                                                         trip on them (RaiderTurretsAsEnemies)
    ///   X11 EntityAliveSDXV4.HandleNavObject         prefix   a raider gets its class's map markers (clear-sleeper dots)
    ///   X12 EntityAliveSDXV4.UpdateWeapon(ItemValue, bool)   prefix + finalizer   the loose rounds in a gun SCore's swap
    ///                                                         writes over go back to the bag (M11)
    ///   X13 EntityAliveSDXV4.Write / Read                     postfixes  the gun in the hand, its rounds and its seated
    ///                                                         magazine are saved and loaded with the body (M11 review F1)
    ///   X14 QuestJournal.GetNextCompletedQuest       postfix  no quest turn-in window on an NPC body that has no trader
    ///                                                         (Talk crashed into it and left the camera zoomed)
    ///   X15 AvatarSdcsNpcController.SdcsSelfHealScan          prefix   (3.4 build) XNPC's self-heal never spends our
    ///                                                                  bodies' medical items (ScMedic heals them)
    ///   X16 AvatarSdcsNpcController.SdcsEquipByName           prefix + finalizer   (3.4 build) X12 steps aside inside
    ///                                                                  XNPC's own swaps, which keep the rounds themselves;
    ///                                                                  AnyWeapon's equip of a handed weapon joins the pair
    ///   X17 SdcsCustomLook.ApplyCharacter                     prefix   (3.4 build) a creator face only on a fresh body,
    ///                                                                  SC's way; never over a look SC stores (D4); (round
    ///                                                                  MP1) never on a client's copy (the server's look)
    ///   X18 AvatarSdcsNpcController.SdcsAimTick               prefix   (3.4 build, 0-XNPCCore 3.4.02) no level-based aim
    ///                                                                  spread on our bodies: SC's Shooting stars aim them
    ///   X19 AvatarSdcsNpcController.SdcsBanditAimTick         prefix   (3.4 build, 0-XNPCCore 3.4.02) XNPC's bandit spread
    ///                                                                  never widens SC's raiders (they carry the bandit tag)
    ///   X20 AvatarSdcsNpcController.SdcsAmmoRestockTick       prefix   (3.4 build, 0-XNPCCore 3.4.02) no ammo from the
    ///                                                                  player's chests for members: SC's stockpile only
    ///   X21 AvatarSdcsNpcController.SdcsLeadershipTick        postfix  (3.4 build, 0-XNPCCore 3.4.02) the player's Charismatic
    ///                                                                  Nature on members who are not hires (residents,
    ///                                                                  guards, stand-ins), as 0-XNPCCore gives it to a hire
    ///   X22 AvatarSdcsNpcController.SdcsBanditLineOnNewTarget prefix   (3.4 build, 0-XNPCCore 3.4.03) no bandit target line
    ///                                                                  from SC's raiders: they taunt in their own voice
    ///   X23 AvatarSdcsNpcController.SdcsPostRead              postfix  (3.4 build, 0-XNPCCore 3.4.03) a band's raider is never
    ///                                                                  a "posted" bandit (its Guard is a walk point)
    ///   X24 UAI.UAIConsiderationSdcsLineOfFire.GetScore       postfix  (3.4 build, 0-XNPCCore 3.4.03) the Shooting-star engage
    ///                                                                  cap on 0-XNPCCore's new shot gate (round sh)
    ///   X25 Inventory.SetStackAt                              prefix + postfix  (3.4 build, round lr1) the magazine Locked &amp;
    ///                                                                  Loaded gives back when a gun is put away is marked, and
    ///                                                                  goes back in, seated, when the gun is drawn (ScMags; X16's
    ///                                                                  finalizer does it after an 0-XNPCCore equip)
    ///   X26 AvatarSdcsNpcController.SdcsMagStageForWrite / SdcsMagHandOffForUnload
    ///                                                       prefix   (3.4 build, round nc1, 0-XNPCCore 3.4.06 final) X13
    ///                                                                  alone saves the held gun's rounds of SC's bodies:
    ///                                                                  0-XNPCCore's new save-time and unload copies into its
    ///                                                                  magazine table are skipped (one owner again)
    ///   X27 UAI.UAIConsiderationSdcsNoLineOfFire.GetScore     postfix  (3.4 build, round nc4, 0-XNPCCore 3.4.07) X24's cap on
    ///                                                                  the gun walks' exit (MarkApproach, AssistApproach): a
    ///                                                                  follower walks on to where her stars let her shoot
    ///   X28 SdcsBanditAim.TryAim                              prefix   (round N35, 0-XNPCCore 3.5.00) no bandit aim roll on SC's
    ///                                                                  bodies while ShootingSkill is on (their stars aim them)
    ///   X29 SdcsLookApplier.WriteFlatResistIfUndressed        prefix   (round N35) no flat tier armor resist on SC's bodies
    ///                                                                  (ScBandits.Patch_GearOnly clears its gear-only write)
    ///   X30 SdcsMeleeFootwork.Consider / SdcsTwoOnOneRoll.OnHit  prefix  (round N35) no melee footwork for a member on watch,
    ///                                                                  in HOLD or in SHELTER
    ///   X31 UAI.UAITaskReviveHideSdcs.Start / Update          postfix  (round N35) a revived member hides inside the base at
    ///                                                                  home, and holds her post on watch
    ///   (round N35, ScNpcNeeds) AvatarSdcsNpcController.SdcsNeedsRestockTick: no needs restock from the base for SC's people
    ///   (round wg2, ScGunRounds) AvatarSdcsNpcController.GunBurstPlanFor / GunBurstShouldSkipPress postfix: an EFTX
    ///                                                                  gun in a full-auto fire mode is planned as
    ///                                                                  automatic, pressed no faster than its Delay
    ///                                                                  (with the vanilla hooks there: shots, reloads,
    ///                                                                  orphan reloads, the release)
    ///   (3.4 build) X7 also builds an adopted creator face and stands aside while the hand is holstered (D8)
    ///
    /// Every target is DECLARED on the type named (CLAUDE.md pattern #4: a base-class match would patch every player body),
    /// bound by name with a Prepare that turns the patch off when the method is gone, and listed in ModApi's
    /// ExpectedTargets, so a renamed private method shows up as a MISSING PATCH line instead of silence. The patch
    /// methods take XNPC's objects as their vanilla base types (EModelSDCS, AvatarSDCSController, MinEventActionBase), so
    /// nothing here but the target lookups names a type from XNPC's DLL. Every patch counts its hits (sc xnpc): a private
    /// method Mono inlined into its caller would never run its prefix, and only a counter shows that.
    /// </summary>
    public static class Patches_Xnpc
    {
        /// <summary>Hits per patch, for sc xnpc. Main thread only.</summary>
        private static readonly Dictionary<string, int> hits = new Dictionary<string, int>();
        /// <summary>X7 runs every frame for every body: a plain counter instead of a dictionary write.</summary>
        private static int updateHits;
        /// <summary>X9 runs every frame while a raider is looked at (once per command): a plain counter too.</summary>
        private static int talkRefused;
        /// <summary>X9's trade half: the frames a body with no trader was refused its "Trade" command.</summary>
        private static int tradeRefused;
        /// <summary>Round 28: "trade" refused on a member or a stand-in (any state, any trader id).</summary>
        private static int memberTradeRefused;
        /// <summary>X14: the times a finished quest was kept back from a body with no trader (once per Talk).</summary>
        private static int turnInHidden;
        /// <summary>X10 runs every frame a turret looks at a raider: a plain counter of the times it was made a target.</summary>
        private static int turretTargets;
        /// <summary>The same for a motion sensor's scan.</summary>
        private static int sensorTargets;
#if SC_V34
        /// <summary>3.4 (D8): X7 frames SC's pose writers stood aside for a holstered hand (Voice Control's chat holster).</summary>
        private static int holsterYields;
        /// <summary>3.4 X1: X20 runs every frame for every body: the frames a member's base restock was skipped.</summary>
        private static int restockSkips;
        /// <summary>
        /// Round nc1 (X26): 0-XNPCCore's save-time stage of the held gun skipped on one of SC's bodies. Interlocked: an entity
        /// write can run on the chunk-save thread (as X13's own counters, ScAmmo.gunsSaved).
        /// </summary>
        private static int magStageSkips;
#endif

        public static void Reset()
        {
            hits.Clear();
            updateHits = 0;
            talkRefused = 0;
            tradeRefused = 0;
            memberTradeRefused = 0;
            turnInHidden = 0;
            ScNpc.PendingSkips = 0;
            turretTargets = 0;
            sensorTargets = 0;
#if SC_V34
            holsterYields = 0;
            restockSkips = 0;
            System.Threading.Interlocked.Exchange(ref magStageSkips, 0);
#endif
            Patch_ModelLayer.Reset();
        }

        internal static void Count(string what)
        {
            int n;
            hits.TryGetValue(what, out n);
            hits[what] = n + 1;
        }

        /// <summary>Round md1 (sc meds): the counters whose key starts with prefix, "key=n" sorted, or "none yet".</summary>
        internal static string ReportPrefix(string prefix)
        {
            var keys = new List<string>();
            foreach (string k in hits.Keys) if (k.StartsWith(prefix, StringComparison.Ordinal)) keys.Add(k);
            if (keys.Count == 0) return "none yet";
            keys.Sort(StringComparer.Ordinal);
            var parts = new List<string>();
            foreach (string k in keys) parts.Add(k + "=" + hits[k]);
            return string.Join(" ", parts.ToArray());
        }

        public static string Report()
        {
            var keys = new List<string>(hits.Keys);
            keys.Sort(StringComparer.Ordinal);
            var parts = new List<string>();
            foreach (string k in keys) parts.Add(k + "=" + hits[k]);
            parts.Add("x7-update=" + updateHits);
            parts.Add("x9-raider-talk-refused=" + talkRefused);
            parts.Add("x9-no-trader-trade-refused=" + tradeRefused);
            parts.Add("x9-member-trade-refused=" + memberTradeRefused);
            parts.Add("x14-no-trader-turnin-hidden=" + turnInHidden);
            parts.Add("pending-body-skips=" + ScNpc.PendingSkips);
            parts.Add("x10-turret-raider-target=" + turretTargets);
            parts.Add("x10-sensor-raider-target=" + sensorTargets);
#if SC_V34
            parts.Add("x7-holster-yield-frames=" + holsterYields);
            parts.Add("x20-member-base-restock-skipped-frames=" + restockSkips);
            parts.Add("x26-write-stage-skipped=" + System.Threading.Interlocked.CompareExchange(ref magStageSkips, 0, 0));
            parts.Add("x30-footwork-held-frames=" + footworkHeld);                 // round N35
#endif
            return string.Join(", ", parts.ToArray());
        }

        // ------------------------------------------------------------------ targets ----

        private static readonly Type[] NoArgs = new Type[0];

        public static MethodBase CreateModelTarget()
        {
            return AccessTools.DeclaredMethod(typeof(EModelSdcsNpc), "createModel", new[] { typeof(World), typeof(EntityClass) });
        }

        public static MethodBase GenerateMeshesTarget()
        {
            return AccessTools.DeclaredMethod(typeof(EModelSdcsNpc), "GenerateMeshes", NoArgs);
        }

        public static MethodBase ApplyLookTarget()
        {
            return AccessTools.DeclaredMethod(typeof(MinEventActionSdcsApplyLook), "Execute", new[] { typeof(MinEventParams) });
        }

        public static MethodBase LevelTickTarget()
        {
            return AccessTools.DeclaredMethod(typeof(AvatarSdcsNpcController), "SdcsLevelTick", NoArgs);
        }

        public static MethodBase WearTickTarget()
        {
            return AccessTools.DeclaredMethod(typeof(AvatarSdcsNpcController), "SdcsWearTick", new[] { typeof(EntityBuffs) });
        }

        public static MethodBase FailoverTarget()
        {
            return AccessTools.DeclaredMethod(typeof(AvatarSdcsNpcController), "SdcsFailoverTick", NoArgs);
        }

        public static MethodBase CloseRangeTarget()
        {
            return AccessTools.DeclaredMethod(typeof(AvatarSdcsNpcController), "SdcsCloseRangeTick", NoArgs);
        }

        public static MethodBase RearmTarget()
        {
            return AccessTools.DeclaredMethod(typeof(AvatarSdcsNpcController), "SdcsTryWorldEntryRearm", new[] { typeof(ItemValue) });
        }

        /// <summary>
        /// SdcsChooseMeleeFallback(EntityAlive entity, bool preferThrust) since 0-XNPCCore 3.4.03 (X2), (EntityAlive entity)
        /// before it. The new shape first.
        /// </summary>
        private static Func<EntityAlive, string> carriedThrust;
        private static bool carriedThrustBound;

        /// <summary>
        /// X2 (review finding 1): 0-XNPCCore 3.4.03's private static SdcsCarriedThrustWeapon(EntityAlive) - the carried thrust
        /// weapon its preferThrust call answers first, or null. known is false when the method is not there (then X6 leaves
        /// the preferThrust call to 0-XNPCCore, as before this fix).
        /// </summary>
        internal static string CarriedThrust(EntityAlive e, out bool known)
        {
            if (!carriedThrustBound)
            {
                carriedThrustBound = true;
                try
                {
                    MethodInfo m = AccessTools.DeclaredMethod(typeof(AvatarSdcsNpcController), "SdcsCarriedThrustWeapon", new[] { typeof(EntityAlive) });
                    if (m != null && m.IsStatic && m.ReturnType == typeof(string))
                        carriedThrust = (Func<EntityAlive, string>)Delegate.CreateDelegate(typeof(Func<EntityAlive, string>), m);
                }
                catch (Exception ex) { ScLog.Once("xnpc-carriedthrust-bind", ex); }
            }
            known = carriedThrust != null;
            return known ? carriedThrust(e) : null;
        }

        public static MethodBase MeleeFallbackTarget()
        {
            return AccessTools.DeclaredMethod(typeof(AvatarSdcsNpcController), "SdcsChooseMeleeFallback", new[] { typeof(EntityAlive), typeof(bool) })
                ?? AccessTools.DeclaredMethod(typeof(AvatarSdcsNpcController), "SdcsChooseMeleeFallback", new[] { typeof(EntityAlive) });
        }

        public static MethodBase UpdateTarget()
        {
            return AccessTools.DeclaredMethod(typeof(AvatarSdcsNpcController), "Update", NoArgs);
        }

        /// <summary>X9: vanilla's virtual on EntityTrader; EntityAliveSDXV4 does not override it (SCore 3.2.36).</summary>
        public static MethodBase TalkPromptTarget()
        {
            return AccessTools.DeclaredMethod(typeof(EntityTrader), "AllowActivationCommand", new[] { typeof(ReadOnlySpan<char>), typeof(EntityPlayerLocal) });
        }

        /// <summary>X10: the powered auto turret's target filter (vanilla; public in the shipped 3.2 assembly).</summary>
        public static MethodBase AutoTurretTarget()
        {
            return AccessTools.DeclaredMethod(typeof(AutoTurretFireController), "shouldIgnoreTarget", new[] { typeof(Entity) });
        }

        /// <summary>X10: the junk turret's and junk sledge's (EntityTurret's) target filter (vanilla).</summary>
        public static MethodBase MiniTurretTarget()
        {
            return AccessTools.DeclaredMethod(typeof(MiniTurretFireController), "shouldIgnoreTarget", new[] { typeof(Entity) });
        }

        /// <summary>X10: the motion sensor's target filter (vanilla; public in the shipped 3.2 assembly; no mod patches it).</summary>
        public static MethodBase MotionSensorTarget()
        {
            return AccessTools.DeclaredMethod(typeof(MotionSensorController), "shouldIgnoreTarget", new[] { typeof(Entity) });
        }

        /// <summary>X11: SCore's override of vanilla's Entity.HandleNavObject (SCore 3.2.36).</summary>
        public static MethodBase NavObjectTarget()
        {
            return AccessTools.DeclaredMethod(typeof(EntityAliveSDXV4), "HandleNavObject", NoArgs);
        }

        /// <summary>X12: SCore's weapon swap, the overload every other one ends in (SCore 3.2.36; no other mod patches it).</summary>
        public static MethodBase UpdateWeaponTarget()
        {
            return AccessTools.DeclaredMethod(typeof(EntityAliveSDXV4), "UpdateWeapon", new[] { typeof(ItemValue), typeof(bool) });
        }

#if SC_V34
        /// <summary>
        /// X13: SCore's V4 save, 3.4's Write(PooledBinaryWriter _bw, StreamModeWrite _eStreamMode) (ScMedic's mid-use prefix is
        /// on it too). The BinaryWriter/bool overload is gone, so the 3.2 lookup found nothing and X13 was silently off.
        /// </summary>
        public static MethodBase WriteTarget()
        {
            return AccessTools.DeclaredMethod(typeof(EntityAliveSDXV4), "Write", new[] { typeof(PooledBinaryWriter), typeof(StreamModeWrite) });
        }

        /// <summary>X13: SCore's V4 load, 3.4's Read(byte _version, PooledBinaryReader _br, StreamModeRead _eStreamMode).</summary>
        public static MethodBase ReadTarget()
        {
            return AccessTools.DeclaredMethod(typeof(EntityAliveSDXV4), "Read", new[] { typeof(byte), typeof(PooledBinaryReader), typeof(StreamModeRead) });
        }
#else
        /// <summary>X13: SCore's V4 save (Write(BinaryWriter _bw, bool bNetworkWrite); ScMedic's mid-use prefix is on it too).</summary>
        public static MethodBase WriteTarget()
        {
            return AccessTools.DeclaredMethod(typeof(EntityAliveSDXV4), "Write", new[] { typeof(System.IO.BinaryWriter), typeof(bool) });
        }

        /// <summary>X13: SCore's V4 load (Read(byte _version, BinaryReader _br)).</summary>
        public static MethodBase ReadTarget()
        {
            return AccessTools.DeclaredMethod(typeof(EntityAliveSDXV4), "Read", new[] { typeof(byte), typeof(System.IO.BinaryReader) });
        }
#endif

        /// <summary>X14: vanilla's lookup of the next quest an NPC can take back (EntityTrader.OnLockedLocal and the turn-in window).</summary>
        public static MethodBase TurnInTarget()
        {
            return AccessTools.DeclaredMethod(typeof(QuestJournal), "GetNextCompletedQuest", new[] { typeof(Quest), typeof(int) });
        }

        /// <summary>SCore's Harmony id (SphereIICoreInit): X10 runs after its turret postfixes, which decide an EntityNPC alone.</summary>
        private const string SCoreHarmonyId = "Harmony.SphereIICoreInit";

        /// <summary>
        /// Resolves a vanilla or SCore target for a Prepare like Bound, but fail-loud (an error line, not a warning): these
        /// are not 0-XNPCCore's private methods but public game and SCore API, so a miss means a game or SCore update.
        /// </summary>
        private static bool BoundLoud(Func<MethodBase> target, string label, string effect)
        {
            try
            {
                if (target() != null) return true;
                ScLog.Err(label + " not found (game or SCore update?) - " + effect);
            }
            catch (Exception e)
            {
                ScLog.Once("xnpc-bind-" + label, e);
            }
            return false;
        }

        /// <summary>
        /// Resolves a target for a Prepare. The lookup runs in its own method so that a missing NPCSdcsCharacters.dll (the
        /// type cannot load) surfaces here as a caught exception and an inert patch, never as a throw inside PatchAll,
        /// which would silently drop every patch class after this one (CLAUDE.md pattern #5).
        /// </summary>
        private static bool Bound(Func<MethodBase> target, string label)
        {
            try
            {
                if (target() != null) return true;
                ScLog.Warn("0-XNPCCore method " + label + " not found - that SurvivorCommunity patch is off (0-XNPCCore update?)");
                return false;
            }
            catch (Exception e)
            {
                ScLog.Once("xnpc-bind-" + label, e);
                return false;
            }
        }

        // ------------------------------------------------------------------ X1: looks ----

        /// <summary>
        /// X1. Builds one of our bodies from SC's look. EModelSdcsNpc.Init loads the class's preset archetype ("Clark",
        /// "Anne") and then calls createModel, the single place the model is built (its first GenerateMeshes); after it,
        /// Init subscribes the equipment's OnChanged and creates the avatar controller. So swapping the archetype and
        /// staging the armor here, in front of createModel, gives a first build that already wears SC's face and clothes,
        /// and the raw slot writes trigger no rebuild. Every later rebuild (XNPC's SwitchModelAndView prefix, its
        /// equipment handler, ScLooks) builds from the same archetype field, which is ours from here on.
        ///
        /// The look comes from ScLooks.ForEntity: a pending spawn look, else the registry's (member or prospect), else
        /// this session's, else a fresh roll (a raider's clothes from RaiderGearSets). Its sex follows the class: the rig, the
        /// animator, the voice and the ragdoll ("player_" + Sex + "Ragdoll") are the class's, so a record that disagrees is
        /// corrected the way ScLooks.Apply corrects one on a live body.
        /// Round MP1: this runs on every machine. On a client (the body's copy is isEntityRemote) ForEntity gives the look
        /// the server sent for it - usually before the body - and otherwise a placeholder while it asks the server; the
        /// copy is rebuilt when the server's look comes (ScLooks, "one look on every machine").
        /// </summary>
        [HarmonyPatch]
        public static class Patch_CreateModel
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bound(CreateModelTarget, "EModelSdcsNpc.createModel"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return CreateModelTarget(); }

            [HarmonyPrefix]
            public static void Prefix(EModelSDCS __instance, EntityClass _ec)
            {
                try
                {
                    Entity e = __instance != null ? __instance.entity : null;
                    if (e == null || e is EntityPlayer || !(e is EntityAliveSDXV4) || !ScXnpc.IsManagedClass(e.entityClass)) return;
                    Count("x1-look");
                    Look look = ScLooks.ForEntity(e);
                    // the class's IsMale, read the way EntityAlive.CopyPropertiesFromEntityClass reads it (male when absent)
                    bool male = look.Male;
                    if (_ec != null && _ec.Properties != null) { male = true; _ec.Properties.ParseBool(EntityClass.PropIsMale, ref male); }
                    if (look.Male != male)
                    {
                        look.Male = male;
                        look.Validated = false;
                        ScLooks.Validate(look);
                    }
                    __instance.archetype = ScLooks.BuildArchetype(look);     // round 32 review L2: the fallback on the copy only
                    ScLooks.StageGear(e as EntityAlive, look);
                    // Feet on the ground. These classes use the player's entity prefab (Prefab "Player"), whose Model
                    // transform sits at y -0.08 to cancel the player's CharacterController skin; an NPC moves with block
                    // collision and stands right on the block top, so the body sank 8 cm (measured 2026-10-01: a V4
                    // body's lowest foot bone 34.92 on ground 35.00; the player's 35.01; SC's raider, on an NPC prefab,
                    // 35.00). Nothing else ever moves this transform.
                    if (__instance.modelTransformParent != null)
                    {
                        UnityEngine.Vector3 lp = __instance.modelTransformParent.localPosition;
#if SC_V34
                        // 3.4: 0-XNPCCore puts its feet on the ground itself now - createModel seats the rig at
                        // (0, SdcsModelYOffset, 0) under this parent (0.08 by default, its Settings.xml), against the same
                        // -0.08 of the player prefab. XnpcModelY keeps its meaning (0 = feet on the ground), so the parent
                        // goes to XnpcModelY minus that lift: -0.08 with both defaults; at 3.2's 0 the bodies floated 8 cm.
                        float wantY = ScConfig.XnpcModelY - XnpcRigLift();
                        if (UnityEngine.Mathf.Abs(lp.y - wantY) > 0.0005f)
                            __instance.modelTransformParent.localPosition = new UnityEngine.Vector3(lp.x, wantY, lp.z);
#else
                        if (UnityEngine.Mathf.Abs(lp.y - ScConfig.XnpcModelY) > 0.0005f)
                            __instance.modelTransformParent.localPosition = new UnityEngine.Vector3(lp.x, ScConfig.XnpcModelY, lp.z);
#endif
                    }
                    ScLog.Verbose("xnpc body for " + (_ec != null ? _ec.entityClassName : "?") + " id " + e.entityId + ": " + ScLooks.Describe(look));
                    ScDress.Begin(__instance, e);        // round NB1: last - the skeleton now, the rest once its files are loaded
                }
                catch (Exception ex)
                {
                    // XNPC's preset archetype is still in place: the body builds with XNPC's look rather than not at all
                    ScLog.Once("xnpc-createmodel", ex);
                }
            }
#if SC_V34

            /// <summary>The rig lift 0-XNPCCore 3.4 applies in createModel, read once; NaN until read.</summary>
            private static float rigLift = float.NaN;

            /// <summary>
            /// 3.4: AvatarSdcsNpcController.SdcsModelYOffset - an internal static property of 0-XNPCCore (its Settings.xml's
            /// SdcsModelYOffset, clamped), read by reflection the first time a body is built; 0.08 (its default) when it
            /// cannot be read, with a log line.
            /// </summary>
            internal static float XnpcRigLift()
            {
                if (!float.IsNaN(rigLift)) return rigLift;
                rigLift = 0.08f;
                try
                {
                    PropertyInfo p = AccessTools.Property(typeof(AvatarSdcsNpcController), "SdcsModelYOffset");
                    object v = p != null && p.GetGetMethod(true) != null && p.GetGetMethod(true).IsStatic ? p.GetValue(null, null) : null;
                    if (v is float f) rigLift = f;
                    else ScLog.Warn("0-XNPCCore's SdcsModelYOffset not found - the bodies' feet assume its default lift of 0.08 m");
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-riglift", ex);
                }
                return rigLift;
            }
#endif
        }

        /// <summary>
        /// X1b. Keeps XNPC's look applier off our bodies. Its only trigger is the class effect group "SDCS Look"
        /// (onSelfFirstSpawn, which fires on every world entry), and Config/entityclasses.xml removes that group from the
        /// managed classes; if anything ever puts it back, the applier would swap the archetype back to a preset, rewrite
        /// FirstName and dress the body in a full-protection set. The action is dropped for our bodies here and counted:
        /// "x1b-applier-blocked" should stay 0, and a count means the XML op stopped matching.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_ApplyLook
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bound(ApplyLookTarget, "MinEventActionSdcsApplyLook.Execute"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return ApplyLookTarget(); }

            [HarmonyPrefix]
            public static void Prefix(MinEventActionTargetedBase __instance)
            {
                try
                {
                    if (__instance == null || __instance.targets == null) return;
                    // the list is rebuilt by CanExecute before every Execute, so trimming it here touches nothing else
#if SC_V34
                    // round R1: a bandit raider goes through - X1c (ScBandits.Patch_GearOnly) gives it the applier's gear-only half
                    int removed = __instance.targets.RemoveAll(t => ScXnpc.IsBody(t) && !ScXnpc.IsBanditRaider(t));
#else
                    int removed = __instance.targets.RemoveAll(t => ScXnpc.IsBody(t));
#endif
                    for (int i = 0; i < removed; i++) Count("x1b-applier-blocked");
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-applylook", ex);
                }
            }
        }

        /// <summary>
        /// X2. The eyes after every build of one of our bodies. XNPC's mesh build makes fresh, untagged eye renderers, and
        /// the base EModelBase.SwitchModelAndView its own SwitchModelAndView prefix then runs re-roots every untagged
        /// renderer onto the pelvis, which slides the eyes out of the face; Patches_Sdcs.FixEyeRenderers tags them and
        /// roots them at the head. The hit colliders of the new build are put back on the hittable layer too
        /// (Patches_Sdcs.FixColliderLayers) while XnpcBodyColliderLayers is on.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_GenerateMeshes
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bound(GenerateMeshesTarget, "EModelSdcsNpc.GenerateMeshes"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return GenerateMeshesTarget(); }

            /// <summary>Round NB1: a body whose clothes are still to come gets its skeleton only (ScDress).</summary>
            [HarmonyPrefix]
            public static bool Prefix(EModelSdcsNpc __instance, ref UnityEngine.Transform __result)
            {
                if (!ScDress.IsBare(__instance)) return true;
                UnityEngine.Transform rig = ScDress.BareRig(__instance);
                if (rig == null) return true;
                __result = rig;
                return false;
            }

            [HarmonyPostfix]
            public static void Postfix(EModelSDCS __instance)
            {
                try
                {
                    if (!ScXnpc.IsBodyModel(__instance)) return;
                    Count("x2-eyes");
                    Patches_Sdcs.FixEyeRenderers(__instance);
                    if (ScConfig.XnpcBodyColliderLayers) Patches_Sdcs.FixColliderLayers(__instance.entity as EntityAlive);
                    ScDress.AfterBuild(__instance);      // round NB1: the controller's "body" and the culling's renderers are the new ones
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-generatemeshes", ex);
                }
            }
        }

        // ------------------------------------------------------------------ X3: kill levels ----

        /// <summary>
        /// X3. No XNPC kill levels on a community member or stand-in (decision D8: they grow through SC's skills only;
        /// strangers keep XNPC's levels). XNPC's level tick runs at 1 Hz for every body and is the only writer of the level
        /// cvars, the level bonus buff (health, damage, spread and a 0.2 HP/s regeneration) and - once the NPC has a leader
        /// - a Progression that XNPC's kill-XP handler then feeds. For ours it is replaced by StripLevels, so whatever an
        /// earlier tick or the time before joining left is taken off too. Skipping it also skips the wear tick it starts
        /// with (X4's job is then StripLevels' no-wear removal and, round WW1, KeepGear; a member of another class gets
        /// 0-XNPCCore's own wear tick). A member who leaves loses the community cvars, and the tick
        /// resumes with a day-based level. The method is ~90 lines: Mono does not inline it, and the counter proves it.
        ///
        /// Raiders (M10-D3, "raiders won't persist"): no kill levels either while RaiderXnpcLevels is off (the default) -
        /// the same strip. With it on, XNPC's tick runs and the postfix zeroes the levels' regeneration cvar (the bonus buff
        /// reads it live) unless RaiderLevelRegen, since a raider heals by its items only (ScMedic).
        /// </summary>
        [HarmonyPatch]
        public static class Patch_LevelTick
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bound(LevelTickTarget, "AvatarSdcsNpcController.SdcsLevelTick"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return LevelTickTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(AvatarSDCSController __instance)
            {
                try
                {
                    // any community body this controller drives, not only the six managed classes: D8 is about members,
                    // and a hired XNPC companion of another player-body class may have joined (D9)
                    EntityAlive e = __instance != null ? __instance.entity : null;
                    if (e == null || !ScXnpc.HasXnpcLevels(e)) return true;
                    bool community = ScXnpc.IsCommunity(e);
#if SC_V34
                    // round R1: a bandit raider never takes XNPC's day levels, whatever RaiderXnpcLevels says (that key is
                    // for the old raiders)
                    if (!community && !(ScXnpc.IsRaider(e) && (!ScConfig.RaiderXnpcLevels || ScXnpc.IsBanditRaider(e)))) return true;
#else
                    if (!community && !(ScXnpc.IsRaider(e) && !ScConfig.RaiderXnpcLevels)) return true;
#endif
                    ScXnpc.StripLevels(e);
                    KeepGear(e);
                    if (!ScXnpc.IsBody(e)) OwnWearTick(__instance, e);
                    Count(community ? "x3-levels-off" : "x3-raider-levels-off");
                    return false;
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-leveltick", ex);
                    return true;
                }
            }

            /// <summary>A raider that keeps XNPC's levels (RaiderXnpcLevels) loses their regeneration (RaiderLevelRegen off).</summary>
            [HarmonyPostfix]
            public static void Postfix(AvatarSDCSController __instance)
            {
                try
                {
                    if (!ScConfig.RaiderXnpcLevels || ScConfig.RaiderLevelRegen) return;
                    EntityAlive e = __instance != null ? __instance.entity : null;
                    if (e == null || e.Buffs == null || !ScXnpc.IsRaider(e) || ScXnpc.IsCommunity(e)) return;
                    if (e.Buffs.GetCustomVar(ScXnpc.LevelRegenCvar) == 0f) return;
                    e.Buffs.SetCustomVar(ScXnpc.LevelRegenCvar, 0f);
                    Count("x3-raider-regen-off");
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-leveltick-post", ex);
                }
            }
        }

        // ------------------------------------------------------------------ X4: wear ----

        /// <summary>
        /// X4. No no-wear buff on our bodies (decision D2, until round WW1: SC's protection on worn vanilla armor that wears down).
        /// XNPC's wear tick runs at 1 Hz from its level tick and adds SdcsNoWear to every body while its NoWear setting is
        /// on; for ours the buff is taken off instead and the tick skipped. The method is ~15 lines with branches, too big
        /// for Mono to inline, and the counter proves the hook runs.
        /// Round WW1: without the buff their weapons wore out too, and a gun or bow fired often enough broke for good. Nobody can repair
        /// their gear for them, so weapons and armor don't wear (KeepGear); only the tools they work with still do (a trait's wear=).
        /// </summary>
        [HarmonyPatch]
        public static class Patch_WearTick
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bound(WearTickTarget, "AvatarSdcsNpcController.SdcsWearTick"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return WearTickTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(AvatarSDCSController __instance, EntityBuffs buffs)
            {
                try
                {
                    if (__instance == null || !ScXnpc.IsBody(__instance.entity)) return true;
                    if (buffs != null && buffs.HasBuff(ScXnpc.NoWearBuff)) buffs.RemoveBuff(ScXnpc.NoWearBuff);
                    KeepGear(__instance.entity);
                    Count("x4-wear");
                    return false;
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-weartick", ex);
                    return true;
                }
            }
        }

        /// <summary>Round WW1, once a second: weapons as new, armor as new or as it was handed over (SC's own bodies: nobody else is dressed by SC).</summary>
        private static void KeepGear(EntityAlive e)
        {
            if (ScLoadout.KeepWeaponsNew(e) > 0) Count("x4-weapons-as-new");
            if (ScXnpc.IsBody(e) && ScLooks.KeepArmorWear(e) > 0) Count("x4-armor-kept");
        }

        private static Action<AvatarSdcsNpcController, EntityBuffs> wearTick;

        /// <summary>Round WW1: 0-XNPCCore's wear tick for a member who isn't a body of SC's (X3 skips the level tick it is part of): its no-wear buff, by its own setting.</summary>
        private static void OwnWearTick(AvatarSDCSController ctrl, EntityAlive e)
        {
            var c = ctrl as AvatarSdcsNpcController;
            if (c == null || e.Buffs == null) return;
            if (wearTick == null)
            {
                MethodBase m = WearTickTarget();
                if (m == null) return;                     // told at start (Patch_WearTick's Bound)
                wearTick = AccessTools.MethodDelegate<Action<AvatarSdcsNpcController, EntityBuffs>>((MethodInfo)m);
            }
            wearTick(c, e.Buffs);
        }

        // ------------------------------------------------------------------ X5: hands off during a use ----

        /// <summary>
        /// X5. XNPC never swaps what one of our bodies holds while it is using a medical item (ScMedic). XNPC's weapon state
        /// machine would otherwise take the bandage out of the hand mid-use: its dry-gun failover restores the remembered
        /// gun as soon as there is reserve ammo and the held item is not dry-capable (a bandage is not), its close-range
        /// swap's exit restores the remembered weapon, and the world-entry re-arm swaps to the best loaded gun. All three
        /// are skipped for the 1-3 s a use lasts; ScMedic puts the weapon back itself when the use ends.
        /// The close-range tick also carries the overwhelmed rule (migration M7.5, ScArms.CloseRange) and, before it, the
        /// melee-lead raiders' switch to their gun for a target out of reach (M10-D1, ScArms.RaiderLead); the re-arm is held
        /// off for a melee-lead raider (ScArms.WorldEntryRearm). One prefix, so the medical-use skip always comes first and
        /// the order of the rules never depends on how Harmony chains prefixes.
        /// Round k4 (the SC-vs-NPCCore combat analysis): the close-range tick runs RaiderLead -> the team recount
        /// (ScTeam.Recount) -> the retreat (ScRetreat.Update) -> the posture (ScPosture.Update) - none of them swaps - and then
        /// the one hand rule (ScArms.Hand: the posture's weapon, one change per TeamSwapHoldSeconds; strangers, enclave people
        /// and raiders keep the overwhelmed rule, ScArms.CloseRange). It replaced round tm1's MeleeFirst, round n08's GunFirst
        /// and round tm2's ReachTick.
        /// Round k2b: while she backs off to heal (ScHealBackOff.Walking) the close-range tick stops after the posture - no SC
        /// swap and no 0-XNPCCore swap (x5-heal-backoff-no-swap).
        /// </summary>
        [HarmonyPatch]
        public static class Patch_NoSwapWhileUsing
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                return Bound(FailoverTarget, "AvatarSdcsNpcController.SdcsFailoverTick")
                       | Bound(CloseRangeTarget, "AvatarSdcsNpcController.SdcsCloseRangeTick")
                       | Bound(RearmTarget, "AvatarSdcsNpcController.SdcsTryWorldEntryRearm");
            }

            [HarmonyTargetMethods]
            public static IEnumerable<MethodBase> TargetMethods()
            {
                var list = new List<MethodBase>();
                foreach (MethodBase m in new[] { FailoverTarget(), CloseRangeTarget(), RearmTarget() })
                    if (m != null) list.Add(m);
                return list;
            }

            [HarmonyPrefix]
            public static bool Prefix(AvatarSDCSController __instance, MethodBase __originalMethod)
            {
                try
                {
                    EntityAlive e = __instance != null ? __instance.entity : null;
                    if (e == null) return true;
                    if (ScMedic.IsUsing(e.entityId) && ScXnpc.IsBody(e))
                    {
                        Count("x5-" + (__originalMethod != null ? __originalMethod.Name : "?"));
                        return false;
                    }
                    string name = __originalMethod != null ? __originalMethod.Name : null;
                    // a melee-lead raider keeps the melee weapon it spawns with (M10-D1)
#if SC_V34
                    if (name == "SdcsTryWorldEntryRearm")
                    {
                        if (ScXnpc.IsBody(e)) SyncLastHeld(e);
                        return ScArms.WorldEntryRearm(e);
                    }
#else
                    if (name == "SdcsTryWorldEntryRearm") return ScArms.WorldEntryRearm(e);
#endif
                    if (name == "SdcsCloseRangeTick")
                    {
                        // a melee-lead raider takes its gun for a target out of reach (then this round is done)
                        if (ScArms.RaiderLead(__instance, e)) return false;
                        // round tm1: a member's team verdict (F against T), recounted once a second, staggered - the only writer;
                        // everything after it and the UAI considerations only read it
                        // round MP6 (fix H-M1): 0-XNPCCore calls this from the avatar controller's own Update, not from
                        // UAIBase.Update, so part G's UAI scope is not open here: read her own community's home zone, attack
                        // area and shelter cache (nothing with one community, none for a stranger)
                        using (ScGates.ScopeOf(e))
                        {
                            ScTeam.Recount(e);
                            // round rt1: a hurt member's (or a coward's) retreat - shelter inside or KITE with the gun (k5); the only
                            // writer of the retreat states (the posture, the UAI considerations and the hand rule below only read them)
                            // round SA1 fix (review M1): 0-XNPCCore calls this only while SdcsAnimBusy is under 0.5, so
                            // it never reaches a patient lying in bed (her loop holds it): ScPatients gets her up for
                            // the safe area order
                            ScRetreat.Update(e);
                            // round k4: her one posture (MELEE, KITE, HOLD, SHELTER, INVESTIGATE) from the verdict, the retreat, her
                            // target and her hand - the only writer; the hand rule below and UAIConsiderationScPosture only read it
                            ScPosture.Update(__instance, e);
                        }
                        // round k2b: while she backs off to heal (ScHealBackOff) no weapon swap - not SC's hand rule, not
                        // 0-XNPCCore's 3 m swap: the medical item takes her hand next, and a swap would only cost time
                        if (ScHealBackOff.Walking(e))
                        {
                            Count("x5-heal-backoff-no-swap");
                            return false;
                        }
                        // round k4: the one hand rule - the posture's weapon, one change per TeamSwapHoldSeconds (members); the
                        // overwhelmed rule as before for strangers, enclave people and raiders (it replaced MeleeFirst, GunFirst,
                        // tm2's reach tick and the members' part of CloseRange)
                        return ScArms.Hand(__instance, e);
                    }
                    return true;
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-noswap", ex);
                    return true;
                }
            }
#if SC_V34

            /// <summary>
            /// 3.4 (the risk list's item 20). 0-XNPCCore 3.4's world-entry re-arm first re-equips the weapon its SdcsLastHeld
            /// cvar names - the last one ITS equip handled - whenever that is carried and not in hand. SC puts the hand of
            /// one of our bodies together itself when it comes into the world (X13's saved gun with its rounds and
            /// magazine, ScLoadout's pair, ScMedic's FixLoadedHand), through SCore's swaps that never stamp that cvar, so a
            /// stale one (a melee weapon from a close-range swap before the save, a weapon handed over since) swapped
            /// X13's gun out again. The cvar is set to what SC put in the hand just before the re-arm runs: XNPC's
            /// last-held step finds it in hand and stands aside, and its usual rule (a melee weapon in hand, a usable gun
            /// carried: draw the gun) still runs. Only a weapon (a hold type of its own), never bare hands.
            /// </summary>
            private static void SyncLastHeld(EntityAlive e)
            {
                ItemValue held = e.inventory != null ? e.inventory.holdingItemItemValue : null;
                ItemClass ic = held != null && !held.IsEmpty() ? held.ItemClass : null;
                if (ic == null || ic.HoldType == null || ic.HoldType.Value == 0 || e.Buffs == null) return;
                // Never a torch: 0-XNPCCore 3.4.05 added the same guard to its own stamper. Stamping
                // one makes its world-entry step treat the torch as her weapon, stand aside, and then
                // re-arm the hand SC had just rebuilt - which is exactly what X5 exists to prevent.
                if (ScXnpc.IsLightTool(ic)) return;
                // round nc1 (the audit, item 7): 0-XNPCCore 3.4.06 final's world-entry step reads SdcsLastRanged instead when her
                // weapon preference is ranged (WeaponPreferenceRules.LastHeldCVarFor, 2 - the weapon toggle, or SC's gun order now
                // that it writes the preference, ScArms.NoteOrderKind), and its own stamper writes that cvar for a ranged-tagged
                // weapon only (SdcsStampLastHeld). A stale one there swapped X13's gun out just as a stale SdcsLastHeld did, so a
                // ranged weapon in her hand is stamped there too, by the same test (the "ranged" tag)
                if (ic.HasAnyTags(RangedTag) && (int)e.Buffs.GetCustomVar(LastRangedCvar) != ic.Id)
                {
                    e.Buffs.SetCustomVar(LastRangedCvar, ic.Id);
                    Count("x5-lastranged-synced");
                }
                if ((int)e.Buffs.GetCustomVar("SdcsLastHeld") == ic.Id) return;
                e.Buffs.SetCustomVar("SdcsLastHeld", ic.Id);
                Count("x5-lastheld-synced");
            }

            /// <summary>Round nc1: 0-XNPCCore's last ranged weapon (WeaponPreferenceRules.LastRangedCVar) and its ranged test's tag.</summary>
            private const string LastRangedCvar = "SdcsLastRanged";
            private static readonly FastTags<TagGroup.Global> RangedTag = FastTags<TagGroup.Global>.Parse("ranged");
#endif
        }

        // ------------------------------------------------------------------ X6: the melee weapon ----

        /// <summary>
        /// X6. The melee weapon XNPC reaches for is the pair's (migration M7, decision D4). XNPC's close-range swap and its
        /// dry-gun failover both ask SdcsChooseMeleeFallback: with an Owner (a follower) it returns the last melee weapon
        /// the NPC held (the SdcsLastMelee cvar, which a voice "use X" can leave on anything), otherwise the first melee
        /// item on itemsOnEnterGame - the pair's melee weapon, since ScLoadout writes that list. For one of our bodies the
        /// answer is always the pair's melee weapon while SCore's FindWeapon still accepts it; when it does not (or the
        /// body has no pair yet) XNPC's own choice runs. The method has loops and is far too big to be inlined, and the
        /// counters show it runs.
        /// X2: 0-XNPCCore 3.4.03 added preferThrust, true when a swing is blocked (bars, a narrow opening): XNPC then reaches
        /// for a carried thrust weapon (spear, knife, knuckles) that can stab through. When the body carries one, that call is
        /// XNPC's (its first answer is that weapon). When it carries none, XNPC would fall through to the last melee weapon,
        /// the kit's first or bare hands (Fable review X2, finding 1), so the pair's melee weapon is answered as for any call.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_MeleeFallback
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bound(MeleeFallbackTarget, "AvatarSdcsNpcController.SdcsChooseMeleeFallback"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return MeleeFallbackTarget(); }

            /// <summary>
            /// __0 is the entity argument (bound by position: the controller also has an "entity" field). __args[1] is
            /// preferThrust on 0-XNPCCore 3.4.03; the older shape has one argument.
            /// </summary>
            [HarmonyPrefix]
            public static bool Prefix(EntityAlive __0, object[] __args, ref string __result)
            {
                try
                {
                    if (__0 == null || !ScXnpc.IsBody(__0)) return true;
                    if (__args != null && __args.Length > 1 && __args[1] is bool thrust && thrust)
                    {
                        bool known;
                        string carried = CarriedThrust(__0, out known);
                        if (!known || carried != null) { Count("x6-thrust-xnpc"); return true; }
                        Count("x6-thrust-none-pair");
                    }
                    string melee = ScLoadout.XnpcMelee(__0);
                    if (melee == null) { Count("x6-xnpc-choice"); return true; }
                    Count("x6-pair-melee");
                    __result = melee;
                    return false;
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-meleefallback", ex);
                    return true;
                }
            }
        }

        // ------------------------------------------------------------------ X7: aim pose ----

        /// <summary>
        /// X7. SC's visible aiming (decision D12) on our bodies. XNPC's controller overrides Update, drives locomotion,
        /// carry and the look pitch itself (round nc4: since 0-XNPCCore 3.4.07 also IsAiming, by its own aim-down-sights rule,
        /// SdcsAdsFrame); ScAim.Drive runs after the whole of it, so the aim pose is the last thing written in the frame. Before it, ScAim.KeepCarry (the M11 fix 2) repairs the carry pose XNPC
        /// writes only on a change - on every machine, as XNPC's own write; Drive itself acts only on the owner's. Before
        /// both, ScRelax lowers or raises the arms and hides or shows the weapon of a body out of danger. Then, in
        /// its own try, Patches_Sdcs.GetUp holds IsMoving off while a knocked-down body plays its get-up clip (and traces it).
        /// </summary>
        [HarmonyPatch]
        public static class Patch_Update
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bound(UpdateTarget, "AvatarSdcsNpcController.Update"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return UpdateTarget(); }

            [HarmonyPostfix]
            public static void Postfix(AvatarSDCSController __instance)
            {
                try
                {
                    if (__instance == null || __instance.anim == null) return;
                    EntityAlive e = __instance.entity;
                    if (!ScXnpc.IsBody(e)) return;
                    updateHits++;
#if SC_V34
                    // 3.4 (X17): a creator face a fresh body took at spawn is built now, a frame later, as XNPC builds its own
                    ScLooks.ApplyPendingFace(e);
                    // round nc4 (Q7): a physical runner of this machine's player's community shows 0-XNPCCore's hire arrow
                    ScHireArrows.Frame(e);
                    // round FV1: a resident of this machine's player's community shows SC's own arrow (ResidentMapArrows)
                    ScResidentArrows.Frame(e);
                    // 3.4 (decision D8): while the hand is holstered - Voice Control's chat holster (a dialog, trade or inventory
                    // window open on this NPC, or its chat pause) or 0-XNPCCore's own stow, both Hand.SelectHoldingMode(Bare) -
                    // SC's pose writers stand aside: no relax verdict applied, no carry pose re-asserted (KeepCarry would
                    // write over a holster's), no aim. The aim pose already up is dropped once. When XNPC draws again
                    // (the window closed and its grace ran out, or a target), they carry on from where they were.
                    Hand hand = e.Hand;
                    if (hand != null && hand.IsHolstered)
                    {
                        holsterYields++;
                        if (!e.isEntityRemote && __instance.anim.GetBool(AvatarController.isAimingHash)) __instance._setBool(AvatarController.isAimingHash, false);
                    }
                    else
                    {
                        try
                        {
                            ScRelax.Tick(__instance, e);
                        }
                        catch (Exception ex)
                        {
                            ScLog.Once("xnpc-relax", ex);
                        }
                        ScAim.KeepCarry(__instance, e);
                        ScAim.Drive(__instance, e);
                    }
#else
                    try
                    {
                        ScRelax.Tick(__instance, e);
                    }
                    catch (Exception ex)
                    {
                        ScLog.Once("xnpc-relax", ex);
                    }
                    ScAim.KeepCarry(__instance, e);
                    ScAim.Drive(__instance, e);
#endif
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-update", ex);
                }
                try
                {
                    EntityAlive e = __instance != null && __instance.anim != null ? __instance.entity : null;
                    if (ScXnpc.IsBody(e)) Patches_Sdcs.GetUp.Tick(__instance, e);
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-getup", ex);
                }
            }
        }

        // ------------------------------------------------------------------ X8: no self-hits ----

        /// <summary>
        /// X8. Our bodies must not hit themselves. A melee swing (ItemActionDynamic.GetExecuteActionTarget) and a gun's shot
        /// hide the attacker from their own ray with SetModelLayer(2) and put it back afterwards, but EntityAliveSDXV4
        /// overrides SetModelLayer with an empty body. 0-XNPCCore's own survivors get away with it because their hit
        /// colliders stay on the no-collision layer; ours are on layer 0 so they can be hit at all (FixColliderLayers),
        /// so the ray met the attacker's own arm or hand first: a bat seen landing on a zombie did no damage (reported
        /// 2026-10-01). On SetModelLayer(2) the body's layer-0 colliders - and only those, never the renderers vanilla's
        /// version would flatten too - go to layer 2; the next SetModelLayer call (the restore) puts exactly those back.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_ModelLayer
        {
            private static readonly Dictionary<int, List<UnityEngine.Collider>> lifted = new Dictionary<int, List<UnityEngine.Collider>>();

            public static void Reset() { lifted.Clear(); }

            public static MethodBase Target()
            {
                return AccessTools.DeclaredMethod(typeof(EntityAliveSDXV4), "SetModelLayer", new[] { typeof(int), typeof(bool), typeof(string[]) });
            }

            [HarmonyPrepare]
            public static bool Prepare() { return Target() != null; }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return Target(); }

            [HarmonyPrefix]
            public static void Prefix(EntityAliveSDXV4 __instance, int _layerId)
            {
                try
                {
                    if (__instance == null || !ScXnpc.IsBody(__instance) || __instance.emodel == null) return;
                    int id = __instance.entityId;
                    List<UnityEngine.Collider> list;
                    if (_layerId == 2)
                    {
                        if (lifted.ContainsKey(id)) return;
                        UnityEngine.Transform mt = __instance.emodel.GetModelTransform();
                        if (mt == null) return;
                        list = new List<UnityEngine.Collider>();
                        foreach (UnityEngine.Collider c in mt.GetComponentsInChildren<UnityEngine.Collider>(true))
                        {
                            if (c == null || c.gameObject.layer != 0) continue;
                            c.gameObject.layer = 2;
                            list.Add(c);
                        }
                        lifted[id] = list;
                        Count("x8-self-hit-guard");
                    }
                    else if (lifted.TryGetValue(id, out list))
                    {
                        foreach (UnityEngine.Collider c in list) if (c != null && c.gameObject.layer == 2) c.gameObject.layer = 0;
                        lifted.Remove(id);
                    }
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-modellayer", ex);
                }
            }
        }

        // ------------------------------------------------------------------ X9: no talk prompt on raiders ----

        /// <summary>
        /// X9. A raider offers nothing to talk about (M10; the user's call, brought forward from round 3): looking at one
        /// showed "Press E to talk to Dregs the Raider", and E opened the radial to SCore's "sworn enemy" tooltip.
        /// Vanilla shows an entity's prompt and opens its radial whenever one of its activation commands is allowed
        /// (PlayerMoveController's focus check calls Entity.HasEnabledActivationCommands, which asks AllowActivationCommand
        /// for every command InitLocalActivationCommands registered; XUiC_Radial asks the same method). A raider is an
        /// EntityTrader - EntityAliveSDXV4 derives from it - and EntityTrader registers talk, trade and remove and allows
        /// talk and trade for anything alive with an NPCInfo (remove with the debug menu on). SCore's V4 only hides
        /// GetActivationCommands behind a "new" method that returns nothing for an enemy, and vanilla never calls that one
        /// (the vanilla method is not virtual), nor does V4 override AllowActivationCommand, InitLocalActivationCommands or
        /// GetActivationText (SCore 3.2.36, decompiled). So every command is refused here for a raider body: no prompt, no
        /// radial, nothing on E. Survivors, members, traders and 0-XNPCCore's own NPCs are untouched (IsRaider: a raider
        /// class on our body). A dead raider was already refused by vanilla (its loot is a dropped backpack). E2: a body of an
        /// enclave turned hostile is refused the same way (ScEnclavePeople.IsHostileBody, a synced cvar: clients agree).
        ///
        /// The trade half (2026-10-03, the user's T1: "Trade" on a member's radial made the UI vanish and left the player
        /// unable to do anything until a reload). Every SCore V4 body offers vanilla's "trade" while it is alive, but
        /// 0-XNPCCore's bodies carry NPCID npcSdcsTest, whose npc_info has no trader_id: NPCInfo.TraderID stays -1 and so
        /// does TraderData.TraderID (EntityTrader.PostInit copies it only when it is above 0). Choosing Trade runs V4's
        /// OnEntityActivated -> the lock on channel 0 -> EntityTrader.OnLockedLocal, which zooms the camera in (OverrideFOV
        /// 30) and asks for the channel 1 lock; the server's OnLockedServer then calls TraderManager.TraderInventoryRequested,
        /// whose first line is TraderInfo.traderInfoList[TraderID] - [-1] on a 256-entry array throws, after the lock was
        /// already taken and before any window opened or the zoom was undone (the throw is inside LockRequestServer's
        /// finally, so the lock response never comes either). So "trade" is refused for every SCore NPC body - an
        /// EntityAliveSDXV4, or the older EntityAliveSDX that 0-XNPCCore's legacy templates still use, which inherits the
        /// same AllowActivationCommand and lock path - whose TraderData names no existing trader (HasTrader): SC's
        /// survivors and members, a 0-XNPCCore companion that joined (D9) and XNPC's own NPCs, all of which can only hit
        /// that throw. An NPC with a real trader_id keeps it. "talk" is untouched, so the prompt, the radial's Talk and
        /// SC's recruit/member dialogs stay. (Voice Control's trade orders open SCore's inventory, not this path.)
        /// E3: the leader of an enclave that is not hostile names a real trader now (ScEnclaveDeals: their body's TraderData
        /// gets their kind's trader_info), so "trade" passes for them; a hostile enclave's leader never gets one, and its
        /// bodies are refused every command above anyway (the hostile cvar).
        /// 3.4 (decision D4): 0-XNPCCore 3.4's npc_info names its stock trader (trader_id 64, TradeStockRules.SdcsTraderId;
        /// EntityTrader.PostInit copies it into every body's TraderData), so HasTrader is true and "trade" passes on the
        /// survivor bodies of strangers: XNPC's per-NPC stock trade, selling what the NPC's inventory window holds. Raiders and
        /// hostile bodies are still refused every command; an enclave leader's own trader (200-205) replaces 64 when they are
        /// dressed, after PostInit, and nothing writes 64 back; turn-ins stay hidden at 64 (X14). While such a trade is open SC's
        /// own writes to that window wait (ScAmmo.IsWindowOpen): XNPC writes the whole window back after every purchase.
        /// Round 28 (the Trade bug, findings_x3): D4's note assumed XNPC hides the trade on our members - it does only on a body
        /// with the Leader or Owner cvar (SdcsHiredTradeHidePatch), and SC strips both from a resident at home, a runner and a
        /// stand-in, so "Trade" showed on them and sold the member's pack. Now "trade" is refused for every community member
        /// (any state) and stand-in (ScXnpc.IsCommunity), whatever its trader id - the radial hides it and its activation is
        /// refused (the radial asks again before it acts); the spoken trade has its own member line (Patches_VoiceControl).
        /// Round MIL6: and on every GRANITE soldier (ScMilitary.IsGraniteBody) - the hired-body rule hid it on the Overwatch and the
        /// stranded soldier only while they followed somebody, and a patrol on the road follows nobody.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_NoTalkToRaiders
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                try
                {
                    if (TalkPromptTarget() != null) return true;
                    ScLog.Err("EntityTrader.AllowActivationCommand(ReadOnlySpan<char>, EntityPlayerLocal) not found (game update?) - raiders show the talk prompt again, and Trade on a member locks the game");
                }
                catch (Exception e)
                {
                    ScLog.Once("xnpc-bind-talkprompt", e);
                }
                return false;
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return TalkPromptTarget(); }

            [HarmonyPostfix]
            public static void Postfix(EntityTrader __instance, ReadOnlySpan<char> _commandName, EntityPlayerLocal _playerFocusing, ref bool __result)
            {
                try
                {
                    if (!__result) return;
                    if (__instance is EntityAliveSDXV4)
                    {
                        // a raider, or a body of an enclave turned hostile (E2: the synced cvar - nothing to say, a client too). Round
                        // MP6 (part relations): turned hostile to this player's community (each community its own cvar)
                        // round EV1: or one of an event's people who has nothing to say in it
                        if (ScXnpc.IsRaider(__instance) || ScEnclavePeople.IsHostileBodyTo(__instance, _playerFocusing) || ScEvents.IsMute(__instance))
                        {
                            __result = false;
                            talkRefused++;
                            return;
                        }
                    }
                    else if (!(__instance is EntityAliveSDX)) return;
                    // a survivor this player hit holds a grudge (ScTrust): nothing to say, nothing on the radial
                    if (ScTrust.IsHostileTo(__instance, _playerFocusing))
                    {
                        __result = false;
                        talkRefused++;
                        return;
                    }
                    if (__instance.CommandIs(_commandName, EntityTrader.CommandTrade))
                    {
                        // round 28: never on one of the community or a stand-in, in any state (the trade would sell her pack)
                        // round MIL6: nor on one of GRANITE's soldiers, hired or not (a patrol on the road, an Overwatch soldier walking off)
                        // round EV1: nor on an event's person
                        if (ScXnpc.IsCommunity(__instance) || ScMilitary.IsGraniteBody(__instance) || ScEvents.IsEventBody(__instance))
                        {
                            __result = false;
                            memberTradeRefused++;
                        }
                        else if (!HasTrader(__instance))
                        {
                            __result = false;
                            tradeRefused++;
                        }
                    }
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-talkprompt", ex);
                }
            }

            /// <summary>Does this NPC's TraderData name a trader that exists, i.e. would vanilla's trade lock find one? (X14 too)</summary>
            internal static bool HasTrader(EntityTrader npc)
            {
                TraderData data = npc.TraderData;
                TraderInfo[] list = TraderInfo.traderInfoList;
                if (data == null || list == null) return false;
                int id = data.TraderID;
                return id >= 0 && id < list.Length && list[id] != null;
            }
        }

        // ------------------------------------------------------------------ X10: turrets shoot raiders ----

        /// <summary>
        /// X10. Player turrets treat a raider as the enemy it is (RaiderTurretsAsEnemies, M10-D8). The old raiders were
        /// EntityEnemy, so the powered auto turret shot them under "target zombies" and the junk turret under "target
        /// enemies". A raider on this body is an EntityNPC - an EntityTrader even - which vanilla's auto turret shoots only
        /// with "target strangers" on and its junk turret never; SCore's postfixes on both filters then decide every
        /// EntityNPC alone: "target strangers" on and the turret's owner its enemy (Harmony\MiniTurret\shouldIgnoreTarget.cs).
        /// These postfixes run after SCore's (Priority.Last, after its Harmony id) and only ever turn "ignore" into "shoot",
        /// for a raider body (IsRaider: SC's raider class on XNPC's body - never a member, a trader or one of 0-XNPCCore's
        /// own NPCs), a survivor hostile to a player (ScTrust.IsHostileToAny) or a body of an enclave turned hostile (E2,
        /// ScEnclavePeople.HostileNow: once a threat's grace is over on the host; a client goes by the synced cvar), that
        /// is alive, with the turret's zombie
        /// or enemy switch on, inside the field of view
        /// vanilla tests first, and - the junk turret's filter ends with it - within its reach and line of fire
        /// (canHitEntity). SCore's strangers rule stays, so either switch lets the turret fire; with the key off only
        /// SCore's rule is left. Pure and stateless: the same answer on the server and on a client.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_AutoTurretRaiders
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                return BoundLoud(AutoTurretTarget, "AutoTurretFireController.shouldIgnoreTarget(Entity)", "the auto turret shoots raiders only with 'target strangers' on");
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return AutoTurretTarget(); }

            [HarmonyPostfix]
            [HarmonyPriority(Priority.Last)]
            [HarmonyAfter(SCoreHarmonyId)]
            public static void Postfix(AutoTurretFireController __instance, Entity _target, ref bool __result)
            {
                try
                {
                    // round MP6 (part relations): a body of an enclave turned hostile to the turret owner's community
                    TileEntityPoweredRangedTrap te = __instance != null ? __instance.TileEntity : null;
                    if (!__result || !ScConfig.RaiderTurretsAsEnemies || !(_target is EntityAliveSDXV4) || ScEvents.IsHolding(_target)
                        || !(ScXnpc.IsRaider(_target) || ScTrust.IsHostileToAny(_target) || ScEnclavePeople.HostileNowFor(_target, ScRelations.OwnerCid(te != null ? te.GetOwner() : null)))) return;
                    if (te == null || !te.TargetZombies || !_target.IsAlive() || __instance.Cone == null) return;
                    // vanilla's own first test, unchanged: a positive dot product with the cone's forward is out of view
                    if (UnityEngine.Vector3.Dot(_target.position - te.ToWorldPos().ToVector3(), __instance.Cone.forward) > 0f) return;
                    __result = false;
                    turretTargets++;
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-autoturret", ex);
                }
            }
        }

        /// <summary>
        /// X10 for the junk turret and the junk sledge (EntityTurret; JunkSledgeFireController inherits this filter): their
        /// "target enemies" switch, as for the old EntityEnemy raiders.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_MiniTurretRaiders
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                return BoundLoud(MiniTurretTarget, "MiniTurretFireController.shouldIgnoreTarget(Entity)", "the junk turret shoots raiders only with 'target strangers' on");
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return MiniTurretTarget(); }

            [HarmonyPostfix]
            [HarmonyPriority(Priority.Last)]
            [HarmonyAfter(SCoreHarmonyId)]
            public static void Postfix(MiniTurretFireController __instance, Entity _target, ref bool __result)
            {
                try
                {
                    // round MP6 (part relations): a body of an enclave turned hostile to the turret owner's community
                    EntityTurret turret = __instance != null ? __instance.entityTurret : null;
                    if (!__result || !ScConfig.RaiderTurretsAsEnemies || !(_target is EntityAliveSDXV4) || ScEvents.IsHolding(_target)
                        || !(ScXnpc.IsRaider(_target) || ScTrust.IsHostileToAny(_target) || ScEnclavePeople.HostileNowFor(_target, ScRelations.OwnerCid(turret != null ? turret.OwnerID : null)))) return;
                    if (turret == null || !turret.TargetEnemies || !_target.IsAlive() || _target.entityId == turret.entityId) return;
                    // vanilla's field of view (the cone's forward, else the controller's)...
                    UnityEngine.Vector3 forward = __instance.Cone != null ? __instance.Cone.forward : __instance.transform.forward;
                    if (UnityEngine.Vector3.Dot(_target.position - turret.position, forward) > 0f) return;
                    // ...and the reach and line-of-fire test its filter ends with
                    float yaw = 0f, pitch = 0f;
                    UnityEngine.Vector3 aim;
                    if (!__instance.canHitEntity(_target, ref yaw, ref pitch, out aim)) return;
                    __result = false;
                    turretTargets++;
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-miniturret", ex);
                }
            }
        }

        /// <summary>
        /// X10 for the motion sensor (M10 round 3 review, F4): a sensor with "target zombies" on trips on a live raider, as
        /// it did on the old EntityEnemy raiders; vanilla trips on an EntityNPC only with "target strangers" on. No mod
        /// patches this filter (SCore included); the same ordering attributes keep this postfix last should one appear.
        /// Vanilla's own tests are kept: alive and inside the cone's field of view (its first test); the scan that calls
        /// the filter then tracks and ray-tests the target itself (MotionSensorController.hasTarget).
        /// </summary>
        [HarmonyPatch]
        public static class Patch_MotionSensorRaiders
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                return BoundLoud(MotionSensorTarget, "MotionSensorController.shouldIgnoreTarget(Entity)", "motion sensors trip on raiders only with 'target strangers' on");
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return MotionSensorTarget(); }

            [HarmonyPostfix]
            [HarmonyPriority(Priority.Last)]
            [HarmonyAfter(SCoreHarmonyId)]
            public static void Postfix(MotionSensorController __instance, Entity _target, ref bool __result)
            {
                try
                {
                    // round MP6 (part relations): a body of an enclave turned hostile to the sensor owner's community
                    TileEntityPoweredTrigger te = __instance != null ? __instance.TileEntity : null;
                    if (!__result || !ScConfig.RaiderTurretsAsEnemies || !(_target is EntityAliveSDXV4) || ScEvents.IsHolding(_target)
                        || !(ScXnpc.IsRaider(_target) || ScTrust.IsHostileToAny(_target) || ScEnclavePeople.HostileNowFor(_target, ScRelations.OwnerCid(te != null ? te.GetOwner() : null)))) return;
                    if (te == null || !te.TargetZombies || !_target.IsAlive() || __instance.Cone == null) return;
                    if (UnityEngine.Vector3.Dot(_target.position - te.ToWorldPos().ToVector3(), __instance.Cone.forward) > 0f) return;
                    __result = false;
                    sensorTargets++;
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-motionsensor", ex);
                }
            }
        }

        // ------------------------------------------------------------------ X11: map markers on raiders ----

        /// <summary>
        /// X11. A raider gets its class's map markers like any other enemy: the red clear-sleeper dot during a clear quest
        /// (and the twitch-spawn markers), from the class's NavObject - "twitch_spawn,twitch_spawn_other,clear_sleeper", the
        /// old raiders' value (Config/entityclasses.xml, written by Tools/gen_arsenal.py). Vanilla's Entity.HandleNavObject,
        /// run from PostInit, registers the class's NavObject for every entity; SCore's EntityAliveSDXV4 overrides it to
        /// register one only while the local player is the NPC's leader (its companion marker) and to drop it otherwise, so
        /// an enemy never had one. For a raider body this prefix does vanilla's registration instead and skips SCore's;
        /// every other NPC - survivors, members, companions - keeps SCore's. The marker is a local UI object, made on
        /// every machine that builds the entity (IsRaider needs no registry); V4's SetDead and vanilla's entity removal
        /// unregister it. Each marker class decides when it shows: clear_sleeper only for a sleeper inside the bounds of
        /// the local player's active quest (NavObject.IsValidEntity), so a wild raider shows nothing, as a wild zombie.
        /// A raider that already has its marker keeps it (only PostInit calls this today; SCore's leader component would
        /// call it again for an NPC with a local leader, which a raider never has).
        /// </summary>
        [HarmonyPatch]
        public static class Patch_RaiderNavObject
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                return BoundLoud(NavObjectTarget, "EntityAliveSDXV4.HandleNavObject()", "raiders get no clear-sleeper markers");
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return NavObjectTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(EntityAliveSDXV4 __instance)
            {
                try
                {
                    if (__instance == null || !ScXnpc.IsRaider(__instance)) return true;
                    // once only: vanilla's RegisterNavObject finds an existing marker by its first class name, not the
                    // whole list, so a second call would add a second marker that nothing ever unregisters
                    if (__instance.NavObject != null) return false;
                    EntityClass ec;
                    string nav = EntityClass.list.TryGetValue(__instance.entityClass, out ec) && ec != null ? ec.NavObject : null;
                    if (!string.IsNullOrEmpty(nav))
                    {
                        __instance.NavObject = NavObjectManager.Instance.RegisterNavObject(nav, __instance);
                        Count("x11-raider-navobject");
                    }
                    return false;
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-navobject", ex);
                    return true;
                }
            }
        }

        // ------------------------------------------------------------------ X12: a gun put away keeps its rounds ----

        /// <summary>
        /// X12 (M11, the user's decision 6). SCore's weapon swap writes the new hand item over slot 0
        /// (Inventory.SetItem(0, item, 1)), and the gun that was there went with whatever it had loaded: a magazine's worth of
        /// loose rounds per melee bout, or a nocked arrow. Every swap of SC's bodies ends here - 0-XNPCCore's close-melee
        /// swap and dry failover (UpdateWeapon(string)), its restore and world-entry re-arm, ScArms' lead and overwhelmed
        /// swaps, ScLoadout.Arm and SCore's own load-time re-equip. The prefix notes slot 0's own ItemValue when it is a
        /// ranged weapon with rounds in it; the finalizer, if the slot holds a different ItemValue afterwards (the gun was
        /// written over) that is not a loaded copy of the same gun (which carries the rounds over), gives those rounds back
        /// to the bag as loose rounds of the gun's selected ammo and empties that ItemValue in place (ScAmmo.ReturnLoose).
        ///
        /// Never twice: a gun Locked &amp; Loaded manages is handled before this sees it - L&amp;L's own Inventory.SetItem prefix
        /// runs inside this call, gives the seated magazine back and empties the very same ItemValue in place, so it holds
        /// nothing by the finalizer (and L&amp;L leaves an unflagged loose-round gun alone). Re-equipping never brings rounds
        /// back either: every re-equip builds a fresh gun with Meta 0 (UpdateWeapon(string) and ItemClass.GetItem; ScLoadout's
        /// copy from the item list, whose entries SCore made with new ItemValues and Inventory.SetItem clones). A finalizer,
        /// not a postfix, because the model refresh after the write could throw, and the gun is gone either way. SC's bodies
        /// only, on the host (the bag is the server's).
        /// </summary>
        [HarmonyPatch]
        public static class Patch_SwapKeepsRounds
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                return BoundLoud(UpdateWeaponTarget, "EntityAliveSDXV4.UpdateWeapon(ItemValue, bool)", "the rounds in a gun SCore's weapon swap puts away are lost again");
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return UpdateWeaponTarget(); }

#if SC_V34
            /// <summary>
            /// 3.4: the gun slot 0 held - its own ItemValue (L&amp;L empties that very one in place: Meta 0, the type kept) and a
            /// copy taken here. A grid slot that is EMPTIED is now cleared in place too (ItemStack.Clear resets the slot's own
            /// ItemValue to type 0), which would leave nothing to give back; then the copy speaks for the gun.
            /// </summary>
            public sealed class HeldGun
            {
                public ItemValue Live;
                public ItemValue Copy;
            }

            [HarmonyPrefix]
            public static void Prefix(EntityAlive __instance, out HeldGun __state)
            {
                __state = null;
                try
                {
                    if (__instance == null || __instance.inventory == null || !ScCommunity.IsHost || !ScXnpc.IsBody(__instance)) return;
                    // 3.4: 0-XNPCCore's own swaps (SdcsEquipByName, X16) keep the held gun's rounds themselves - in its bag
                    // copy or its magazine table - and load them back on the next equip: returning them here as well made
                    // them twice
                    if (InXnpcEquip) { Count("x12-skip-xnpc-equip"); return; }
                    if (__instance.inventory.Length <= 0) return;      // 3.4: GetItemCount() is gone (Length: the toolbelt's slots)
                    ItemStack slot = __instance.inventory.GetItem(0);
                    ItemValue gun = slot != null ? slot.itemValue : null;
                    if (gun == null || gun.IsEmpty() || gun.Meta <= 0 || ScAmmo.RangedAction(gun.ItemClass) == null) return;
                    __state = new HeldGun { Live = gun, Copy = gun.Clone() };
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-swap-rounds-pre", ex);
                }
            }

            [HarmonyFinalizer]
            public static void Finalizer(EntityAlive __instance, HeldGun __state)
            {
                if (__state == null) return;
                try
                {
                    ItemStack slot = __instance.inventory.GetItem(0);
                    ItemValue now = slot != null ? slot.itemValue : null;
                    bool cleared = __state.Live.type == 0;                       // emptied in place: the copy is the gun
                    if (!cleared && ReferenceEquals(now, __state.Live)) return;  // not written over: the gun is still there
                    ItemValue gun = cleared ? __state.Copy : __state.Live;
                    // the same gun written back still loaded (a copy of it) carries its rounds over: not a swap (L&L's rule too)
                    if (now != null && now.type == gun.type && now.Meta > 0) return;
                    Count(cleared ? "x12-swap-cleared-gun" : "x12-swap-loaded-gun");
                    int n = ScAmmo.ReturnLoose(__instance, gun, "weapon swap", true);
                    if (n > 0) ScAmmo.NoteSwapReturn(n);
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-swap-rounds", ex);
                }
            }
#else
            [HarmonyPrefix]
            public static void Prefix(EntityAlive __instance, out ItemValue __state)
            {
                __state = null;
                try
                {
                    if (__instance == null || __instance.inventory == null || !ScCommunity.IsHost || !ScXnpc.IsBody(__instance)) return;
                    if (__instance.inventory.GetItemCount() <= 0) return;
                    ItemStack slot = __instance.inventory.GetItem(0);
                    ItemValue gun = slot != null ? slot.itemValue : null;
                    if (gun == null || gun.IsEmpty() || gun.Meta <= 0 || ScAmmo.RangedAction(gun.ItemClass) == null) return;
                    __state = gun;
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-swap-rounds-pre", ex);
                }
            }

            [HarmonyFinalizer]
            public static void Finalizer(EntityAlive __instance, ItemValue __state)
            {
                if (__state == null) return;
                try
                {
                    ItemStack slot = __instance.inventory.GetItem(0);
                    ItemValue now = slot != null ? slot.itemValue : null;
                    if (ReferenceEquals(now, __state)) return;                                   // not written over: the gun is still there
                    // the same gun written back still loaded (a copy of it) carries its rounds over: not a swap (L&L's rule too)
                    if (now != null && now.type == __state.type && now.Meta > 0) return;
                    Count("x12-swap-loaded-gun");
                    int n = ScAmmo.ReturnLoose(__instance, __state, "weapon swap", true);
                    if (n > 0) ScAmmo.NoteSwapReturn(n);
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-swap-rounds", ex);
                }
            }
#endif
        }

        // ------------------------------------------------------------------ X13: the held gun survives a save ----

        /// <summary>
        /// X13 (M11, the review's F1), the save half. SCore's V4 Write saves the held item's name only, and vanilla keeps the
        /// rest of a non-player's hand nowhere (EntityCreationData writes holdingItem for players only), so every load - a
        /// chunk coming back as well as a game - re-equipped an empty gun: the loaded rounds and, with Locked &amp; Loaded,
        /// the seated magazine were gone. The postfix appends the held gun (ScAmmo.WriteHeldGun) after SCore's section, which
        /// is length-framed (SdxEntityPersistence: magic, count, each component's length), so SCore's Read stops before it
        /// and an SC without X13, or SCore alone, never reads it; vanilla stores the whole entity record behind one ushort
        /// length, so the next entity is never misaligned. Not gated on bNetworkWrite: chunk saves and unloads build their
        /// EntityCreationData with the default true (Chunk.cs), the same as a spawn sent to a client.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_SaveHeldGun
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
#if SC_V34
                // round nc1 (X26): noted, so 0-XNPCCore's own copies of the held gun stand aside only while X13 saves it
                return saveHeldBound = BoundLoud(WriteTarget, "EntityAliveSDXV4.Write(PooledBinaryWriter, StreamModeWrite)", "the gun in an NPC's hand loses its rounds and its magazine whenever it is saved and loaded");
#else
                return BoundLoud(WriteTarget, "EntityAliveSDXV4.Write(BinaryWriter, bool)", "the gun in an NPC's hand loses its rounds and its magazine whenever it is saved and loaded");
#endif
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return WriteTarget(); }

            [HarmonyPostfix]
#if SC_V34
            // 3.4: every stream mode, as on 3.2 (chunk saves and unloads write entities as ToClient there, Chunk.cs)
            public static void Postfix(EntityAlive __instance, PooledBinaryWriter _bw)
#else
            public static void Postfix(EntityAlive __instance, System.IO.BinaryWriter _bw)
#endif
            {
                try { ScAmmo.WriteHeldGun(__instance, _bw); }
                catch (Exception ex) { ScLog.Once("xnpc-save-held-gun", ex); }
            }
        }

        /// <summary>
        /// X13, the load half: right where SCore's V4 Read stopped, the held gun X13 saved is read back (ScAmmo.KeepHeldGun)
        /// for this body's PostInit (ScLoadout.AfterPostInit -&gt; ScAmmo.RestoreHeldGun). A save from before X13, SCore's data
        /// alone or a network read without it: the next bytes are not the marker, nothing is read. A client keeps nothing
        /// (host only). Counted (x13-held-gun-read) so an inlined or skipped Read would show.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_LoadHeldGun
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
#if SC_V34
                // round nc1 (X26): noted with the save half's (HeldGunSaved)
                return loadHeldBound = BoundLoud(ReadTarget, "EntityAliveSDXV4.Read(byte, PooledBinaryReader, StreamModeRead)", "the gun in an NPC's hand loses its rounds and its magazine whenever it is saved and loaded");
#else
                return BoundLoud(ReadTarget, "EntityAliveSDXV4.Read(byte, BinaryReader)", "the gun in an NPC's hand loses its rounds and its magazine whenever it is saved and loaded");
#endif
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return ReadTarget(); }

            [HarmonyPostfix]
#if SC_V34
            public static void Postfix(EntityAlive __instance, PooledBinaryReader _br)
#else
            public static void Postfix(EntityAlive __instance, System.IO.BinaryReader _br)
#endif
            {
                try
                {
                    Count("x13-held-gun-read");
                    ScAmmo.KeepHeldGun(__instance, _br);
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-load-held-gun", ex);
                }
            }
        }

        // ------------------------------------------------------------------ X14: no turn-in at a body with no trader ----

        /// <summary>
        /// X14 (2026-10-11, the user: "talking to any survivor when I have a challenge reward waiting to be claimed at the
        /// trader pulls up the challenge reward claim window ... Camera breaks and unable to move normally"). Talk on an
        /// SCore V4 body takes vanilla's trader lock on channel 0 (V4's OnEntityActivated), so EntityTrader.OnLockedLocal
        /// runs for it as for a trader: it asks QuestJournal.GetNextCompletedQuest(null, entityId) first, and that returns
        /// any quest ReadyForTurnIn that does not have to go back to its own giver (!ReturnToQuestGiver or QuestGiverID -1:
        /// the trader-tier challenges and every "any trader" quest) - so a survivor opened the quest turn-in window instead
        /// of the dialog. TransitionToNextWindow sets OverrideFOV 30 and keeps the lock, then XUiC_QuestTurnInWindowGroup
        /// opens the backpack, whose item info binds pricelabel -&gt; XUiM_Trader.GetSellPrice -&gt; traderData.TraderInfo, which
        /// is null for a TraderID of -1 (the X9 note: 0-XNPCCore's npc_info has no trader_id), and throws (at once, or on
        /// the first priced reward hovered) before the close state can undo the zoom or the lock. SC's own favour quests
        /// are AutoComplete and never wait for a turn-in, and SC's bodies offer no quest list (SdcsNPC has no quest_entry;
        /// 0-XNPCCore's jobs dialog, which hands out turn-in quests, is on its trader_id NPCs), so for an EntityAliveSDXV4 /
        /// EntityAliveSDX with no trader (HasTrader, as X9) the lookup finds none: Talk opens the dialog, and the reward
        /// stays for a real trader. An NPC with a real trader_id, a vanilla trader and every other caller are untouched.
        /// E3: an enclave's leader trades now (HasTrader is true for them), but vanilla's turn-ins stay with vanilla's traders:
        /// one of an enclave's people (%sc_enc, synced) is never offered them.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_NoTurnInWithoutTrader
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                return BoundLoud(TurnInTarget, "QuestJournal.GetNextCompletedQuest(Quest, int)", "talking to a survivor with a quest or challenge reward to claim opens the turn-in window, which locks the camera");
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return TurnInTarget(); }

            [HarmonyPostfix]
            public static void Postfix(int entityId, ref Quest __result)
            {
                try
                {
                    if (__result == null) return;
                    World w = GameManager.Instance != null ? GameManager.Instance.World : null;
                    EntityTrader npc = w != null ? w.GetEntity(entityId) as EntityTrader : null;
                    if (npc == null || !(npc is EntityAliveSDXV4 || npc is EntityAliveSDX)) return;
#if SC_V34
                    // 3.4: 0-XNPCCore's survivors name a trader now - its per-NPC stock trade (trader_id 64 on npcSdcsTest), which
                    // HasTrader finds - but that trade takes no quest back: still no turn-in at them (X9's trade gating is
                    // unchanged)
                    if (Patch_NoTalkToRaiders.HasTrader(npc) && !IsXnpcStockTrader(npc) && !ScEnclavePeople.IsEnclaveNpc(npc)) return;
#else
                    if (Patch_NoTalkToRaiders.HasTrader(npc) && !ScEnclavePeople.IsEnclaveNpc(npc)) return;
#endif
                    __result = null;
                    turnInHidden++;
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-turnin", ex);
                }
            }
#if SC_V34

            /// <summary>
            /// 3.4: the NPC's trader is 0-XNPCCore's stock trader (TradeStockRules.SdcsTraderId, 64 - XNPC's own test,
            /// TradeStockRules.IsOurTrader). The const is compiled in, so nothing here calls into XNPC's DLL.
            /// </summary>
            internal static bool IsXnpcStockTrader(EntityTrader npc)
            {
                return npc != null && npc.TraderData != null && npc.TraderData.TraderID == TradeStockRules.SdcsTraderId;
            }
#endif
        }
#if SC_V34

        // ------------------------------------------------------------------ X15: no XNPC self-heal on our bodies (3.4) ----

        /// <summary>X15: 0-XNPCCore 3.4's self-heal scan (private, 1 Hz from the controller's Update).</summary>
        public static MethodBase SelfHealScanTarget()
        {
            return AccessTools.DeclaredMethod(typeof(AvatarSdcsNpcController), "SdcsSelfHealScan", NoArgs);
        }

        /// <summary>
        /// X15 (3.4). 0-XNPCCore 3.4 heals its NPCs in C#: SdcsSelfHealScan picks a bandage or a kit below its health
        /// threshold or on a bleed, SPENDS it out of the NPC's stores (EntityUtilities.DecItemFromAnyStore) and only then
        /// adds SdcsIsHealing - which ScMedic.Patch_NoFreeHeal refuses on our bodies. So every scan cost one of the medical
        /// items SC stocked and gave no heal. Our bodies heal through ScMedic only (decision D2: SC's medic treats them,
        /// bleeding included in Stage 2), so the scan is skipped for them; XNPC's own NPCs keep it. The method is ~50 lines
        /// with branches (not inlined); the counter shows it runs.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_NoXnpcSelfHeal
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bound(SelfHealScanTarget, "AvatarSdcsNpcController.SdcsSelfHealScan"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return SelfHealScanTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(AvatarSDCSController __instance)
            {
                try
                {
                    if (__instance == null || !ScXnpc.IsBody(__instance.entity)) return true;
                    Count("x15-selfheal-skipped");
                    return false;
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-selfheal", ex);
                    return true;
                }
            }
        }

        // ------------------------------------------------------------------ X16: XNPC's own swaps keep their rounds (3.4) ----

        /// <summary>X16: 0-XNPCCore 3.4's public equip, which every one of its weapon swaps ends in.</summary>
        public static MethodBase EquipByNameTarget()
        {
            return AccessTools.DeclaredMethod(typeof(AvatarSdcsNpcController), "SdcsEquipByName", new[] { typeof(string), typeof(string) });
        }

        /// <summary>
        /// Depth of SdcsEquipByName calls on this thread (X16): X12 steps aside while it is above 0. ThreadStatic and a
        /// counter, not a flag, so a nested equip (none today) cannot clear it early.
        /// </summary>
        [ThreadStatic] private static int xnpcEquipDepth;

        /// <summary>Inside one of 0-XNPCCore's own weapon swaps (X16).</summary>
        internal static bool InXnpcEquip { get { return xnpcEquipDepth > 0; } }

        /// <summary>
        /// X16 (3.4, decision D7). Every weapon swap 0-XNPCCore 3.4 makes - close-range melee and back, the dry failover and
        /// its restore, the world-entry re-arm, AnyWeapon, a voice "use X" - ends in SdcsEquipByName, which first saves the
        /// held gun's rounds (SdcsMagSaveHeld: into the gun's copy in the NPC's stores, or a per-NPC magazine table) and puts
        /// them back on the next equip of that gun. Inside it, SCore's UpdateWeapon writes the new hand item - and X12, on
        /// that UpdateWeapon, gave the same rounds back to the bag as loose ammo as well. So X12 is skipped inside this call
        /// (a depth counter the prefix raises and the finalizer lowers, on a throw too); it still covers SCore's own swaps,
        /// ScArms and ScLoadout.Arm, which keep no rounds anywhere.
        ///
        /// Stage 2 (the risk list's item 19): 0-XNPCCore 3.4's AnyWeapon equips a weapon newly handed to a follower through its
        /// inventory window (site "any-weapon-equip") and remembers it as the weapon to come back to - beside SC's pair, which
        /// still named the old one, so SC's own re-arms (a load, the close-range hand-back, the medic) put the old one back
        /// and the handed one stayed in the window. After such an equip the finalizer hands it to ScArms.OnSwap, as Voice
        /// Control's "use X" does: a member keeps it in their pair, the replaced one comes back to the leader. Outside the
        /// equip's depth, so X12 covers OnSwap's own swaps as always; strangers, prospects and XNPC's own sites are untouched.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_XnpcEquipScope
        {
            /// <summary>The site AnyWeapon passes (AvatarSdcsNpcController.SdcsAnyWeaponSettledChange, 0-XNPCCore 3.4.01).</summary>
            private const string AnyWeaponSite = "any-weapon-equip";

            [HarmonyPrepare]
            public static bool Prepare() { return Bound(EquipByNameTarget, "AvatarSdcsNpcController.SdcsEquipByName(string, string)"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return EquipByNameTarget(); }

            [HarmonyPrefix]
            public static void Prefix(string itemName, out bool __state)
            {
                // an empty name (bare hands) returns before XNPC saves the held gun's rounds (SdcsMagSaveHeld): X12 keeps them
                __state = !string.IsNullOrEmpty(itemName);
                if (__state) xnpcEquipDepth++;
            }

            [HarmonyFinalizer]
            public static void Finalizer(bool __state, Exception __exception, AvatarSDCSController __instance, string itemName, string site, bool __result)
            {
                if (__state && xnpcEquipDepth > 0) xnpcEquipDepth--;
                // round lr1 (X25): the gun this equip drew gets back the magazine it was put away with - here, after 0-XNPCCore's
                // own load from its table (SdcsMagBareLoad), which X25 waited for; the outermost equip only, after a throw too
                // (the hand slot may have been written)
                if (__state && xnpcEquipDepth == 0)
                {
                    try
                    {
                        EntityAlive de = __instance != null ? __instance.entity : null;
                        if (de != null && ScXnpc.IsBody(de) && ScCommunity.IsHost) ScMags.ReseatOnDraw(de, "0-XNPCCore's equip, " + site);
                    }
                    catch (Exception ex) { ScLog.Once("xnpc-reseat-equip", ex); }
                }
                if (__exception != null || !__result || string.IsNullOrEmpty(itemName)) return;
                try
                {
                    EntityAlive e = __instance != null ? __instance.entity : null;
                    if (e == null || !ScXnpc.IsBody(e) || !ScCommunity.IsHost) return;
                    // Round n08: every 0-XNPCCore equip rebuilds an SC survivor's gun from its NAME (SCore's
                    // UpdateWeapon = ItemClass.GetItem), with no mods - put her canonical attachments back on it.
                    ScLoadout.ModsAfterEquip(e);
                    if (site != AnyWeaponSite) return;
                    Count("x16-anyweapon-equip");
                    ScArms.OnSwap(e, itemName, EntityUtilities.GetLeaderOrOwner(e.entityId) as EntityPlayer, ScArms.RouteAnyWeapon);   // round IN3 (review m3): the route constant
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-anyweapon", ex);
                }
            }
        }

        // ------------------------------------------------------------------ X18: one owner for a magazine gun's rounds ----

        /// <summary>X18: 0-XNPCCore's bank of the held gun's rounds (AvatarSdcsNpcController.SdcsMagSaveHeld, private instance).</summary>
        public static MethodBase MagSaveHeldTarget()
        {
            return AccessTools.DeclaredMethod(typeof(AvatarSdcsNpcController), "SdcsMagSaveHeld",
                                              new[] { typeof(EntityAlive), typeof(ItemStack[]) });
        }

        /// <summary>
        /// X18: the magazine duplication. Measured in a real save - a T1 survivor carrying EIGHT magPistol9mm
        /// (15, 2, 0, 10, 10, 6, 4, 2) where her tier gives her two.
        ///
        /// Three pieces of code claim the same rounds, and two of them run inside the SAME call:
        ///  1. 0-XNPCCore banks the held gun's Meta as a NUMBER (SdcsMagSaveHeld -> the per-NPC magazine table
        ///     SdcsMagRounds_&lt;type&gt;, because SC's survivors keep no gun copy in their window). It does not clear the
        ///     gun's Meta and does not touch Locked &amp; Loaded's seated flag.
        ///  2. Immediately after, still inside SdcsEquipByName, SCore's UpdateWeapon writes the hand slot, and Locked &amp;
        ///     Loaded's Inventory.SetItem patch takes the very same rounds as an OBJECT - ReturnSeated gives a real
        ///     magazine back to the bag and zeroes the gun.
        ///     The rounds now exist twice: a magazine in the bag, and a number in the table.
        ///  3. On the next equip of that gun 0-XNPCCore re-injects the number into a fresh gun (Meta &gt; 0, no seated
        ///     flag), and Locked &amp; Loaded's EnsureMagazineSeated then stamps that phantom as a genuine magazine.
        /// Net: ONE EXTRA MAGAZINE per gun-to-anything-to-gun change - which includes every world load, because the
        /// world-entry re-arm goes through the same equip with force=true.
        ///
        /// SC is not one of the three writers (X12 already stands aside inside an 0-XNPCCore equip, X16), but SC is what
        /// makes it permanent: ScMags.Record treats Meta &gt; 0 as a seated magazine, so each phantom is written into the
        /// member's record and materialized again on her next body.
        ///
        /// The fix is to give the rounds ONE owner. When Locked &amp; Loaded manages this gun for this NPC it owns them
        /// end to end - its ReturnSeated banks the real magazine on the way out and its reload takes one from the bag on
        /// the way in - so 0-XNPCCore's own bank is skipped and any entry already in the table is dropped, which is what
        /// stops a stale number being re-injected later. Without L&amp;L (ScMags inactive) nothing changes: 0-XNPCCore keeps
        /// owning the rounds exactly as before.
        ///
        /// Not a 3.4.05 regression - the save that proves it is from 3.4.04 - but 3.4.05 made it worse twice over: its new
        /// "keep table ... the hand's 0 never loaded them" branch removed the accidental self-heal that used to wipe a
        /// stale entry, and MagazineOnEquip caps at the VANILLA magazine size, so an extended magazine leaves a residue in
        /// the table that now never clears.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_XnpcMagSaveHeld
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                return BoundLoud(MagSaveHeldTarget, "AvatarSdcsNpcController.SdcsMagSaveHeld(EntityAlive, ItemStack[])",
                                 "a magazine gun's rounds are banked twice and a magazine is minted on every weapon change");
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return MagSaveHeldTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(EntityAlive entity)
            {
                try
                {
                    if (entity == null || entity.Buffs == null || !ScCommunity.IsHost || !ScXnpc.IsBody(entity)) return true;
                    if (!ScMags.Active) return true;                       // no Locked & Loaded: 0-XNPCCore owns the rounds
                    ItemValue held = entity.inventory != null ? entity.inventory.holdingItemItemValue : null;
                    if (held == null || held.IsEmpty() || !ScMags.Carries(entity, held)) return true;

                    // Carries is not enough to stand aside on. It is also true when she merely has a magazine in her BAG,
                    // while Locked & Loaded's own swap patch banks the rounds only for a gun whose magazine it has
                    // SEATED. For a gun holding a bare unflagged Meta - which is exactly what a legacy phantom from
                    // 0-XNPCCore's table looks like after it is re-injected - nobody would bank: 0-XNPCCore is skipped
                    // here, L&L declines, and X12 is already standing aside inside this equip (X16). SCore then writes
                    // the slot and those rounds are gone. So let 0-XNPCCore keep them.
                    if (held.Meta > 0 && !ScMags.Seated(held)) { Count("x18-unseated-keep-xnpc"); return true; }

                    // Locked & Loaded owns these rounds. Drop anything already banked for this gun so it can never be
                    // re-injected as a phantom, and let its own ReturnSeated do the banking.
                    ClearMagTable(entity, held.type);
                    Count("x18-skip-xnpc-magbank");
                    return false;
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-magbank", ex);
                    return true;                                           // never cost 0-XNPCCore its own bank on a fault
                }
            }
        }

        /// <summary>
        /// Drops 0-XNPCCore's banked rounds for one weapon type. Also used once per body at load (ScLoadout.AfterPostInit):
        /// a survivor saved before X18 still carries a primed table entry, which would leak one more magazine on her next
        /// weapon change.
        /// </summary>
        public static void ClearMagTable(EntityAlive entity, int weaponType)
        {
            if (entity == null || entity.Buffs == null) return;
            try
            {
                string rounds = NPCSdcsCharacters.Pure.GivenWeaponRules.TableRoundsCVar(weaponType);
                string ammo = NPCSdcsCharacters.Pure.GivenWeaponRules.TableAmmoCVar(weaponType);
                if (entity.Buffs.HasCustomVar(rounds)) entity.Buffs.RemoveCustomVar(rounds);
                if (entity.Buffs.HasCustomVar(ammo)) entity.Buffs.RemoveCustomVar(ammo);
            }
            catch (Exception ex) { ScLog.Once("xnpc-magtable-clear", ex); }
        }

        /// <summary>
        /// Round lr1: does 0-XNPCCore hold banked rounds for this weapon type (its magazine table, SdcsMagRounds_&lt;type&gt; -
        /// an entry of 0 counts: its next equip or hand draw writes it into the gun)? Unknown answers true, so the seat on the
        /// draw stands aside rather than seat a magazine that table could then be written over.
        /// </summary>
        public static bool HasMagTable(EntityAlive entity, int weaponType)
        {
            if (entity == null || entity.Buffs == null) return false;
            try { return entity.Buffs.HasCustomVar(NPCSdcsCharacters.Pure.GivenWeaponRules.TableRoundsCVar(weaponType)); }
            catch (Exception ex)
            {
                ScLog.Once("xnpc-magtable-has", ex);
                return true;
            }
        }

#if SC_V34
        // ------------------------------------------------------------------ X26: X13 alone saves the held gun (round nc1) ----

        /// <summary>Round nc1 (X26): X13's two halves were bound (their Prepares), so X13 saves and restores the held gun of SC's bodies.</summary>
        private static bool saveHeldBound, loadHeldBound;

        /// <summary>X13 saves the gun in the hand of SC's bodies, its rounds and its seated magazine, and puts it back at the load.</summary>
        internal static bool HeldGunSaved { get { return saveHeldBound && loadHeldBound; } }

        /// <summary>X26: 0-XNPCCore 3.4.06 final's save-time stage of the held gun (AvatarSdcsNpcController, internal, no arguments).</summary>
        public static MethodBase MagStageForWriteTarget()
        {
            return AccessTools.DeclaredMethod(typeof(AvatarSdcsNpcController), "SdcsMagStageForWrite", NoArgs);
        }

        /// <summary>X26: 0-XNPCCore 3.4.06 final's unload hand-off of the held gun (AvatarSdcsNpcController, internal, no arguments).</summary>
        public static MethodBase MagHandOffTarget()
        {
            return AccessTools.DeclaredMethod(typeof(AvatarSdcsNpcController), "SdcsMagHandOffForUnload", NoArgs);
        }

        /// <summary>
        /// X26 (round nc1; the audit's finding A, 2026-11-21: "the held gun's rounds have two owners again"). 0-XNPCCore 3.4.06 final
        /// added two writers of its magazine table (SdcsMagRounds_&lt;type&gt;) for the gun in the hand, and both run for every SC body:
        ///  - a prefix + finalizer on EntityAliveSDXV4.Write (SdcsMagWritePatch): SdcsMagStageForWrite puts the held gun's Meta into
        ///    the table just for the write - so it is in the SAVED cvars - and the finalizer puts the live table back;
        ///  - a prefix on World.unloadEntity (SdcsEntityRemovedPatch): SdcsMagHandOffForUnload writes the same entry at the unload
        ///    and never removes it; the chunk save that follows writes it with the body.
        /// X13 already saves that gun with its rounds (ScAmmo.WriteHeldGun) and puts it back in AfterPostInit (RestoreHeldGun), before
        /// 0-XNPCCore's first Update, so its world-entry load (SdcsTryWorldEntryLoadHeldMag) finds a loaded gun and skips - and the
        /// entry stays. After every save and load, or chunk unload and reload, the same rounds were in the gun AND in the table:
        /// the member panel's take-away gave the gun with N rounds and ReleaseXnpcTable N loose rounds more; after a dry swap the
        /// table's "keep" branch gave N phantom rounds on the next draw; with Locked &amp; Loaded the next 0-XNPCCore draw made an
        /// extra magazine that ScMags.Record kept for good (X18's bug again); and while the entry existed X25 skipped its reseat
        /// (ScMags.HasMagTable), so the gun reloaded on every draw (the Cara bug).
        /// So for SC's bodies on the host, while X13 is bound (HeldGunSaved), both methods are skipped: X13 is the one owner of the
        /// held gun's rounds across a save and an unload. The stage returns its default (Staged false), so 0-XNPCCore's finalizer
        /// restores nothing. Every other NPC keeps 0-XNPCCore's behavior. The stage can run on the chunk-save thread (an entity
        /// write): the test is ScXnpc.IsBody's reference and type checks and ScCommunity.IsHost (both thread-safe, see
        /// ScAmmo.WriteHeldGun), the counter is Interlocked, and a fault lets 0-XNPCCore's own code run.
        /// RestoreHeldGun drops an entry a save made since the update left (ClearStaleMagTable).
        /// </summary>
        [HarmonyPatch]
        public static class Patch_XnpcMagHeldCopies
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                return Bound(MagStageForWriteTarget, "AvatarSdcsNpcController.SdcsMagStageForWrite")
                       | Bound(MagHandOffTarget, "AvatarSdcsNpcController.SdcsMagHandOffForUnload");
            }

            [HarmonyTargetMethods]
            public static IEnumerable<MethodBase> TargetMethods()
            {
                var list = new List<MethodBase>();
                foreach (MethodBase m in new[] { MagStageForWriteTarget(), MagHandOffTarget() })
                    if (m != null) list.Add(m);
                return list;
            }

            /// <summary>__originalMethod tells the two apart; __args never (the stage returns a struct: skipped, its default stands).</summary>
            [HarmonyPrefix]
            public static bool Prefix(AvatarSDCSController __instance, MethodBase __originalMethod)
            {
                try
                {
                    EntityAlive e = (object)__instance != null ? __instance.entity : null;
                    if ((object)e == null || !HeldGunSaved || !ScCommunity.IsHost || !ScXnpc.IsBody(e)) return true;
                    if (__originalMethod != null && __originalMethod.Name == "SdcsMagStageForWrite")
                        System.Threading.Interlocked.Increment(ref magStageSkips);   // possibly off the main thread: no Count
                    else if (ThreadManager.IsMainThread()) Count("x26-unload-handoff-skipped");
                    return false;
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-mag-held-copies", ex);
                    return true;                                           // a fault: 0-XNPCCore's own copy, as before
                }
            }
        }

        /// <summary>
        /// Round nc1 (X26, ScAmmo.RestoreHeldGun): a save made with 0-XNPCCore 3.4.06 final before X26 carries its staged copy of the
        /// held gun's rounds in the magazine table. When the entry for the restored gun's type holds exactly the gun's own rounds
        /// it is that copy, and it goes (the rounds are in the gun - or, on the loose fallback, in her bag). A different count is
        /// left alone (rounds 0-XNPCCore banked itself). Main thread. True when one was dropped.
        /// </summary>
        internal static bool ClearStaleMagTable(EntityAlive entity, int weaponType, int rounds)
        {
            if (entity == null || entity.Buffs == null || rounds <= 0) return false;
            try
            {
                string rc = NPCSdcsCharacters.Pure.GivenWeaponRules.TableRoundsCVar(weaponType);
                if (!entity.Buffs.HasCustomVar(rc) || UnityEngine.Mathf.RoundToInt(entity.Buffs.GetCustomVar(rc)) != rounds) return false;
                ClearMagTable(entity, weaponType);
                Count("x26-stale-table-cleared");
                return true;
            }
            catch (Exception ex)
            {
                ScLog.Once("xnpc-magtable-stale", ex);
                return false;
            }
        }
#endif

        // ------------------------------------------------------------------ X25: a gun put away keeps its magazine (round lr1) ----

        /// <summary>X25: vanilla 3.4's toolbelt write - SetItem in both forms, the indexer and a slot being cleared all end in it.</summary>
        public static MethodBase SetStackAtTarget()
        {
            return AccessTools.DeclaredMethod(typeof(Inventory), "SetStackAt", new[] { typeof(int), typeof(ItemStack) });
        }

        /// <summary>
        /// X25 (round lr1; the user, 2026-11-15: "members have to reload their gun every time they bring it out. It killed a
        /// member called Cara"). Every weapon swap of SC's bodies writes the new item over the hand slot through this method:
        /// SCore's UpdateWeapon (0-XNPCCore's own equips, ScArms' GunFirst / MeleeFirst / R2 / overwhelmed swaps, ScLoadout.Arm,
        /// SCore's load re-equip) and ScMedic's hand. Locked &amp; Loaded's NpcGunPatches prefixes it too: for a gun with a
        /// SEATED magazine it gives that magazine back to the bag and empties the gun in place (NpcMagazines.ReturnSeated), and
        /// since X18 0-XNPCCore banks nothing for that gun - so every draw built the gun fresh from its name, EMPTY, and
        /// 0-XNPCCore's preload asked for a full reload. Cara's log, 2026-11-15 20:51: "weapon swap: ... IZYgunT4BattleRifleSCARH
        /// gave back its magIGPSCARHDrum holding 60" for a bandage, then on the draw "is cornered and reloading" (R2), melee,
        /// the gun again, reloading again - she died 16 s later.
        ///
        /// The prefix runs AHEAD of Locked &amp; Loaded's (Priority.First, HarmonyBefore its id) and reads the gun's seated
        /// magazine (ScMags.Snapshot); the postfix, if L&amp;L gave it back, marks that very magazine in her stores with the
        /// gun's name (ScMags.AfterPutAway) - and when this write put a gun into her hand slot, empty, the magazine marked for it
        /// goes back in, seated (ScMags.ReseatOnDraw). Inside one of 0-XNPCCore's equips the draw waits for X16's finalizer, after
        /// 0-XNPCCore's own load from its magazine table. A slot being cleared is no swap (L&amp;L leaves it too). SC's bodies on
        /// the host only; every other inventory (players, zombies, vehicles, XNPC's own NPCs) costs a type test.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_PutAwayMagazine
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                return BoundLoud(SetStackAtTarget, "Inventory.SetStackAt(int, ItemStack)",
                                 "a member's gun comes out empty after every weapon swap and reloads (round lr1)");
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return SetStackAtTarget(); }

            [HarmonyPrefix]
            [HarmonyPriority(Priority.First)]
            [HarmonyBefore(ScMags.HarmonyId)]
            public static void Prefix(Inventory __instance, int _idx, ItemStack _stack, out ScMags.PutAway __state)
            {
                __state = null;
                try
                {
                    EntityAlive e = __instance != null ? __instance.entity : null;
                    if (!(e is EntityAliveSDXV4) || e.isEntityRemote || ScMags.Seating) return;
                    // a slot being cleared, or nothing new: L&L gives nothing back either
                    if (_stack == null || _stack.count <= 0 || _stack.itemValue == null || _stack.itemValue.IsEmpty()) return;
                    if (_idx < 0 || _idx >= __instance.Length || !ThreadManager.IsMainThread() || !ScXnpc.IsBody(e) || !ScCommunity.IsHost) return;
                    ItemStack old = __instance.GetItem(_idx);
                    ItemValue gun = old != null ? old.itemValue : null;
                    if (gun == null || gun.IsEmpty() || ReferenceEquals(gun, _stack.itemValue)) return;
                    __state = ScMags.Snapshot(gun);
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-putaway-pre", ex);
                }
            }

            [HarmonyPostfix]
            public static void Postfix(Inventory __instance, int _idx, ScMags.PutAway __state)
            {
                try
                {
                    EntityAlive e = __instance != null ? __instance.entity : null;
                    if (!(e is EntityAliveSDXV4) || e.isEntityRemote || ScMags.Seating) return;
                    if (__state != null) ScMags.AfterPutAway(e, __state);
                    // the draw: a write into her hand slot, outside 0-XNPCCore's equip (X16's finalizer does those)
                    if (_idx != __instance.holdingItemIdx || InXnpcEquip || !ThreadManager.IsMainThread() || !ScXnpc.IsBody(e) || !ScCommunity.IsHost) return;
                    ScMags.ReseatOnDraw(e, null);
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-putaway", ex);
                }
            }
        }

        // ------------------------------------------------------------------ X17: creator faces only on fresh bodies (3.4) ----

        /// <summary>X17: 0-XNPCCore 3.4's custom-character apply (SdcsCustomLook, internal static; one overload).</summary>
        public static MethodBase ApplyCharacterTarget()
        {
            Type t = typeof(AvatarSdcsNpcController).Assembly.GetType("SdcsCustomLook", false);
            return t != null ? AccessTools.DeclaredMethod(t, "ApplyCharacter", new[] { typeof(EntityAlive), typeof(NPCSdcsCharacters.Pure.CustomCharacterRules.CustomCharacter) }) : null;
        }

        /// <summary>X17: SdcsCustomLook.BuildArchetype(Picks, EntityClass), the archetype a character's picks make (null: not bound).</summary>
        private static MethodInfo buildArchetype;
        private static bool buildArchetypeBound;

        private static Archetype BuildCustomArchetype(NPCSdcsCharacters.Pure.CustomLookRules.Picks picks, EntityClass ec)
        {
            if (!buildArchetypeBound)
            {
                buildArchetypeBound = true;
                Type t = typeof(AvatarSdcsNpcController).Assembly.GetType("SdcsCustomLook", false);
                buildArchetype = t != null ? AccessTools.DeclaredMethod(t, "BuildArchetype", new[] { typeof(NPCSdcsCharacters.Pure.CustomLookRules.Picks), typeof(EntityClass) }) : null;
                if (buildArchetype == null || buildArchetype.ReturnType != typeof(Archetype))
                {
                    buildArchetype = null;
                    ScLog.Warn("0-XNPCCore's SdcsCustomLook.BuildArchetype not found - no creator faces on the community's survivors (0-XNPCCore update?)");
                }
            }
            return buildArchetype != null ? buildArchetype.Invoke(null, new object[] { picks, ec }) as Archetype : null;
        }

        /// <summary>
        /// X17 (3.4, decision D4). 0-XNPCCore 3.4 turns a share of new survivors (Settings SdcsCustomCharacterChance, 10%) into
        /// a character an online player made in the character creator: SdcsCustomSpawnWorldPatches, a host postfix on
        /// World.SpawnEntityInWorld, calls ApplyCharacter for every class with a look pool and names - SC's six survivor
        /// classes among them - which force-writes its SdcsCustom* cvars, renames the body (FirstName) and queues XNPC's whole
        /// look applier for the next frame: the archetype, an armour set over SC's clothes, a rolled weapon (what X1b keeps
        /// off our bodies). For our bodies it runs here instead, SC's way:
        ///  - a fresh body (ScLooks.CustomFaceRefusal: a survivor whose look was just rolled, with no record of SC's, not the
        ///    community's, not an enclave's) takes the character's face through ScLooks.AdoptFace - SC's clothes kept, the
        ///    face its look from now on, so a later recruit stores and restores the face it was seen with - and the
        ///    character's name, as XNPC would give it (round 30: with streamer names on, not when it took a list name or was
        ///    read from a save - it keeps its own);
        ///  - every other body - a member, a prospect, a recruit or stand-in spawned wearing a stored look, an enclave person,
        ///    a raider - is refused outright: no face, no name, no cvars.
        ///  - round MP1: a client's copy too (0-XNPCCore calls this on the server only, but its sdcscustom console command
        ///    can reach a client's copy). The server's creator face reaches clients with the server's look (NetPackageScLook).
        /// XNPC's applier never runs on one of ours and none of its custom cvars is written (XNPC's own classes keep the whole
        /// feature). Counted per outcome.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_CustomFace
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bound(ApplyCharacterTarget, "SdcsCustomLook.ApplyCharacter"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return ApplyCharacterTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(EntityAlive npc, NPCSdcsCharacters.Pure.CustomCharacterRules.CustomCharacter c)
            {
                try
                {
                    if (npc == null || !ScXnpc.IsBody(npc)) return true;
                    string why = ScLooks.CustomFaceRefusal(npc);
                    if (why != null)
                    {
                        Count("x17-creator-face-refused");
                        ScLog.Verbose("creator face '" + c.Name + "' refused for " + ScCommunity.DisplayName(npc) + " (id " + npc.entityId + "): " + why);
                        return false;
                    }
                    Archetype a = BuildCustomArchetype(c.Picks, EntityClass.list[npc.entityClass]);
                    if (a == null || !ScLooks.AdoptFace(npc, a))
                    {
                        Count("x17-creator-face-failed");
                        return false;
                    }
                    EntityAliveSDXV4 v4 = npc as EntityAliveSDXV4;
                    // round 30: with streamer names on, a body that took a list name (ScStreamerNames, given in
                    // World.SpawnEntityInWorld's prefix, before 0-XNPCCore's postfix calls this) or was read from a save (a list
                    // name of an earlier session lives in its save; review M1) keeps its name - the creator's face, its own name
                    if (ScStreamerNames.KeepsName(npc)) Count("x17-creator-name-kept-streamer-name");
                    // round nc4 (Q8): the creator's name only when nobody around has it (0-XNPCCore's own rule); taken, the body
                    // keeps its own, already free name (ScUniqueNames, from the spawn prefix)
                    else if (v4 != null && !string.IsNullOrEmpty(c.Name) && ScUniqueNames.CreatorNameTaken(npc, c.Name)) Count("x17-creator-name-taken-kept-own");
                    else if (v4 != null && !string.IsNullOrEmpty(c.Name)) v4.FirstName = c.Name;
                    Count("x17-creator-face-taken");
                    ScLog.Verbose("creator face '" + c.Name + "' taken by stranger id " + npc.entityId + " (SC's clothes kept)");
                    return false;
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-creatorface", ex);
                    return false;       // never XNPC's applier on one of ours
                }
            }
        }

        // ------------------------------------------------------------------ X18/X19: SC's stars alone aim our bodies (3.4.02) ----

        /// <summary>XNPC's aim spread cvar (0-XNPCCore 3.4.02): npcSdcsBase's SdcsNpcAccuracy adds it to the hip spread (perc_add).</summary>
        public const string AimSpreadCvar = "SdcsAimSpread";
        /// <summary>XNPC's bandit spread cvar (3.4.02): npcSdcsBase's SdcsBanditAim adds it to the hip spread (perc_add).</summary>
        public const string BanditSpreadCvar = "SdcsBanditSpread";
        /// <summary>
        /// Round nc4: XNPC's aimed spread cvar (0-XNPCCore 3.4.07): npcSdcsBase adds it to SpreadMultiplierAiming (perc_add), which
        /// counts while the game's aiming flag is on - SC's bodies' since SurvivorAds (ScAim, the user's decision Q1).
        /// </summary>
        public const string AimSpreadAdsCvar = "SdcsAimSpreadAds";

        /// <summary>X18: 0-XNPCCore 3.4.02's aim tick (private, 1 Hz from the controller's Update, after SdcsLevelTick).</summary>
        public static MethodBase AimTickTarget()
        {
            return AccessTools.DeclaredMethod(typeof(AvatarSdcsNpcController), "SdcsAimTick", NoArgs);
        }

        /// <summary>X19: 0-XNPCCore 3.4.02's bandit aim tick (private, from SdcsBanditTick, before the bandit player-damage write).</summary>
        public static MethodBase BanditAimTickTarget()
        {
            return AccessTools.DeclaredMethod(typeof(AvatarSdcsNpcController), "SdcsBanditAimTick", NoArgs);
        }

        /// <summary>
        /// Holds a hip-spread cvar on one of our bodies at the given value: 0 = the cvar is taken off (an unset cvar reads 0),
        /// else written when it differs. True when something changed. Server / owner side, as XNPC's own ticks.
        /// </summary>
        private static bool HoldCvar(EntityBuffs b, string cvar, float value)
        {
            if (b == null) return false;
            if (value == 0f)
            {
                if (!b.HasCustomVar(cvar)) return false;
                b.RemoveCustomVar(cvar);
                return true;
            }
            if (b.HasCustomVar(cvar) && b.GetCustomVar(cvar) == value) return false;
            b.SetCustomVar(cvar, value);
            return true;
        }

        /// <summary>
        /// X18 (3.4, 0-XNPCCore 3.4.02; the user's call: SC's NPCs keep SC's Shooting-star accuracy only). 3.4.02 made its NPCs
        /// shoot like players: npcSdcsBase's SdcsNpcAccuracy now sets the player's stance bases (hip spread multiplier 1) plus
        /// SpreadMultiplierHip perc_add @SdcsAimSpread, which SdcsAimTick writes once a second from the held gun and the NPC's
        /// level: the gun's aimed spread x NpcLevelRules.AimErrorFactor (3 at level 1 down to 1 at the top level, Settings.xml
        /// Progression AimErrorAtLevel1 / AtMaxLevel) minus its hip spread. SC takes the level cvar off its members and raiders
        /// (D8, RaiderXnpcLevels), so every one of them shot at level 1's spread, under SC's own aim error (ScShooting). Before
        /// 3.4.02 the gun's spread on these bodies was small and SC's stars decided alone.
        ///
        /// For our bodies (ScXnpc.IsBody: SC's survivor classes, strangers included, and SC's raiders) the tick is skipped and
        /// SdcsAimSpread held at ScConfig.XnpcAimSpread instead: -1 by default, which zeroes the hip multiplier, so the gun adds
        /// no spread of its own and the Shooting stars alone place the shot (round nc4: 0-XNPCCore 3.4.07's aimed spread,
        /// SdcsAimSpreadAds, is held the same - with SurvivorAds the game's aiming flag follows 0-XNPCCore's ADS decision, so
        /// the aimed spread counts at range and the hip one close in); 0 leaves the cvar off, which is a player's hip-fire spread
        /// with that gun (wider than level 1's for most guns: an AK 2.8 degrees against level 1's 1.85). Every other XNPC NPC
        /// keeps XNPC's tick. The method is ~450 bytes of IL (not inlined); the counter shows it runs.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_NoXnpcAimTick
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bound(AimTickTarget, "AvatarSdcsNpcController.SdcsAimTick"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return AimTickTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(AvatarSDCSController __instance)
            {
                try
                {
                    EntityAlive e = __instance != null ? __instance.entity : null;
                    if (e == null || !ScXnpc.IsBody(e)) return true;
                    // Fable review X1 (MEDIUM): only while the stars aim them (ScShooting.Applies is gated on ShootingSkill);
                    // with the skill off a held -1 would leave these bodies with no spread at all, so XNPC's own tick decides
                    if (!ScConfig.ShootingSkill) { Count("x18-aim-tick-xnpc-skill-off"); return true; }
                    Count("x18-aim-tick-skipped");
                    if (HoldCvar(e.Buffs, AimSpreadCvar, ScConfig.XnpcAimSpread)) Count("x18-aim-spread-held");
                    // round nc4 (Q1): the aimed spread too - with SurvivorAds the game's aiming flag is on at range, and the stars
                    // alone still place the shot
                    if (HoldCvar(e.Buffs, AimSpreadAdsCvar, ScConfig.XnpcAimSpread)) Count("x18-aim-spread-ads-held");
                    return false;
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-aimtick", ex);
                    return true;
                }
            }
        }

        /// <summary>
        /// X19 (3.4, 0-XNPCCore 3.4.02). XNPC's bandit tick runs for every class tagged bandit (IsBanditClass), SC's raiders
        /// among them (RAIDER_TAGS in Tools/gen_arsenal.py), and its SdcsBanditAimTick writes SdcsBanditSpread once per body from
        /// Settings.xml Bandits SpreadByTier and the class's SdcsArmorTier: an extra hip spread (perc_add) for bandits. On our
        /// bodies it is skipped and the cvar kept off, so that setting never widens SC's raiders (their stars aim them, X18).
        /// Only the aim half: SdcsBanditTick's player-damage write (SdcsPlayerDamage) still runs, after this call, for SC's
        /// raiders too (the user's call: NPCCore's damage setting stays). XNPC's own bandits keep both. ~150 bytes of IL.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_NoXnpcBanditAim
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bound(BanditAimTickTarget, "AvatarSdcsNpcController.SdcsBanditAimTick"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return BanditAimTickTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(AvatarSDCSController __instance)
            {
                try
                {
                    EntityAlive e = __instance != null ? __instance.entity : null;
                    if (e == null || !ScXnpc.IsBody(e)) return true;
                    if (!ScConfig.ShootingSkill) { Count("x19-bandit-aim-xnpc-skill-off"); return true; }   // as X18
                    Count("x19-bandit-aim-skipped");
                    if (HoldCvar(e.Buffs, BanditSpreadCvar, 0f)) Count("x19-bandit-spread-removed");
                    return false;
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-banditaim", ex);
                    return true;
                }
            }
        }

        // ------------------------------------------------------------------ X20: members' ammo comes from SC's stockpile (3.4.02) ----

        /// <summary>X20: 0-XNPCCore 3.4.02's base ammo restock (private, every frame from the controller's Update, self-throttled).</summary>
        public static MethodBase RestockTickTarget()
        {
            return AccessTools.DeclaredMethod(typeof(AvatarSdcsNpcController), "SdcsAmmoRestockTick", NoArgs);
        }

        /// <summary>
        /// X20 (3.4, 0-XNPCCore 3.4.02; the user's call: block it for members). 0-XNPCCore's new restock tops a survivor with an
        /// Owner (its OwnedByCvar: the Owner cvar, which SCore and ScNpc.SetLeaderAndOwner write on a member who follows the player)
        /// up to Settings.xml Ammo/RestockTarget (120) rounds for her gun from the player's broadcast containers in the claims and
        /// unlocked chests within 15 m (SdcsAmmoRestockTake, its only caller this tick). Community members and outpost stand-ins
        /// (ScXnpc.IsCommunity, the member test the billing hooks use) are resupplied by SC alone, from the community's
        /// stockpile at home or at an outpost (ScAmmo), so the tick is skipped for them; everyone else - strangers, XNPC's own
        /// hires, an enclave's enlisted people - keeps it. The tick runs on every frame (it throttles itself to
        /// Ammo/CheckSeconds), so the counter is a plain one. ~340 bytes of IL: not inlined.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_NoMemberBaseRestock
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bound(RestockTickTarget, "AvatarSdcsNpcController.SdcsAmmoRestockTick"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return RestockTickTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(AvatarSDCSController __instance)
            {
                try
                {
                    EntityAlive e = __instance != null ? __instance.entity : null;
                    if (e == null || !ScXnpc.IsCommunity(e)) return true;
                    restockSkips++;
                    return false;
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-restock", ex);
                    return true;
                }
            }
        }

        // ------------------------------------------------------------------ X21: Charismatic Nature on every member (3.4.02) ----

        /// <summary>X21: 0-XNPCCore 3.4.02's leadership tick (private, 1 Hz from the controller's Update, owner side, alive).</summary>
        public static MethodBase LeadershipTickTarget()
        {
            return AccessTools.DeclaredMethod(typeof(AvatarSdcsNpcController), "SdcsLeadershipTick", NoArgs);
        }

        /// <summary>The buff and cvars 0-XNPCCore's leadership tick writes (SdcsNpcLeadership in its buffs.xml reads the cvars live).</summary>
        public const string LeadBuff = "SdcsNpcLeadership", LeadRegenCvar = "SdcsLeadRegen", LeadDamageCvar = "SdcsLeadDamage", LeadResistCvar = "SdcsLeadResist";
        /// <summary>X21's mark on a body whose leadership values SC wrote (so they are taken off again when it stops being ours).</summary>
        public const string LeadMarkCvar = "sc_leadres";

        /// <summary>0-XNPCCore's own Settings.xml Leadership values (its private static getters: read once, clamped, defaulted).</summary>
        private static Func<float> leadRegenPerSecond, leadDamageBonus, leadDamageResist;

        private static Func<float> SettingGetter(string name)
        {
            MethodInfo m = AccessTools.DeclaredMethod(typeof(AvatarSdcsNpcController), name, NoArgs);
            return m != null && m.IsStatic && m.ReturnType == typeof(float) ? (Func<float>)Delegate.CreateDelegate(typeof(Func<float>), m) : null;
        }

        private static bool BindLeadershipSettings()
        {
            try
            {
                leadRegenPerSecond = SettingGetter("get_LeadershipRegenPerSecond");
                leadDamageBonus = SettingGetter("get_LeadershipDamageBonus");
                leadDamageResist = SettingGetter("get_LeadershipDamageResist");
                if (leadRegenPerSecond != null && leadDamageBonus != null && leadDamageResist != null) return true;
                ScLog.Warn("0-XNPCCore's Leadership settings getters not found - no Charismatic Nature on residents (0-XNPCCore update?)");
            }
            catch (Exception e)
            {
                ScLog.Once("xnpc-bind-leadership", e);
            }
            return false;
        }

        /// <summary>0-XNPCCore's rank for a leader: LeadershipRules.Rank over his perkCharismaticNature calculated level (0: none in the world).</summary>
        private static int LeadRank(EntityPlayer leader)
        {
            float level = 0f;
            if (leader != null && leader.Progression != null)
            {
                ProgressionValue pv = leader.Progression.GetProgressionValue(NPCSdcsCharacters.Pure.LeadershipRules.PerkName);
                level = pv != null ? pv.GetCalculatedLevel(leader) : 0f;
            }
            return NPCSdcsCharacters.Pure.LeadershipRules.Rank(leader != null, level);
        }

        /// <summary>Sets a cvar when it differs (0-XNPCCore writes them only when the rank changes); true when it wrote.</summary>
        private static bool SetIfDifferent(EntityBuffs b, string cvar, float value)
        {
            if (b.GetCustomVar(cvar) == value) return false;
            b.SetCustomVar(cvar, value);
            return true;
        }

        /// <summary>
        /// X21 (3.4, 0-XNPCCore 3.4.02; the user's call: Charismatic Nature applies to every community member). 0-XNPCCore's
        /// SdcsLeadershipTick gives the perk to a hire only: OwnedByCvar (the Owner cvar) and a leader in the world
        /// (EntityUtilities.GetLeaderOrOwner as an EntityPlayer), whose perkCharismaticNature calculated level makes the rank
        /// (LeadershipRules.Rank: 0 with no leader, else the level, at most 5); on a change of rank it writes SdcsLeadRegen
        /// (rank 1+, Settings.xml Leadership RegenPerSecond), SdcsLeadDamage (rank 2+, DamageBonus), SdcsLeadResist (rank 3+,
        /// DamageResist) and adds the SdcsNpcLeadership buff that reads them, unless the rank is 0 and the buff is not there.
        /// SC's residents, Watch guards and stand-ins have no Owner (ScCommunity.Station detaches them), so they got nothing.
        ///
        /// This postfix does the same for a member or stand-in (ScXnpc.IsCommunity) with no Owner, with the community's player
        /// (ScCommunity.LocalPlayer: none while no player is in the world, rank 0) as the leader, and 0-XNPCCore's own rules
        /// (LeadershipRules) and settings (its getters) - so the values are exactly a hire's. A member with an Owner (following)
        /// is left to 0-XNPCCore. It runs right after 0-XNPCCore's tick, which writes zeros once when a follower becomes a
        /// resident (its rank goes to 0) and then nothing while its rank stays 0, so the values written here stand; when the
        /// member follows again 0-XNPCCore's tick sees its rank change and writes its own. Values are written only when they
        /// differ. A body this wrote for that is no longer a member (and has no Owner) gets the zeros 0-XNPCCore's own tick
        /// would have left, since that tick no longer writes for it. Non-members are never touched.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_MemberLeadership
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bound(LeadershipTickTarget, "AvatarSdcsNpcController.SdcsLeadershipTick") && BindLeadershipSettings(); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return LeadershipTickTarget(); }

            /// <summary>
            /// C1 (review #3): a resident on a work shift has the Owner cvar only for 0-XNPCCore's crafting (ScWork.ShiftOwned, a
            /// reload's leftover link too): 0-XNPCCore's tick is skipped for her, so its own rank (sdcsLeadRank) stays the resident's
            /// 0 and writes nothing when the link comes and goes, and the postfix below keeps the resident's values throughout.
            /// </summary>
            [HarmonyPrefix]
            public static bool Prefix(AvatarSDCSController __instance)
            {
                try
                {
                    EntityAlive e = __instance != null ? __instance.entity : null;
                    if (!ScWork.ShiftOwned(e)) return true;
                    Count("x21-shift-npccore-tick-skipped");
                    return false;
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-leadership-pre", ex);
                    return true;
                }
            }

            [HarmonyPostfix]
            public static void Postfix(AvatarSDCSController __instance)
            {
                try
                {
                    EntityAlive e = __instance != null ? __instance.entity : null;
                    EntityBuffs b = e != null ? e.Buffs : null;
                    if (b == null) return;
                    // 0-XNPCCore's OwnedByCvar: a hire, its own path - but not a resident's work-shift link (C1, ScWork.ShiftOwned)
                    bool owned = b.GetCustomVar("Owner") > 0f && !ScWork.ShiftOwned(e);
                    if (owned || !ScXnpc.IsCommunity(e))
                    {
                        if (!b.HasCustomVar(LeadMarkCvar)) return;
                        b.RemoveCustomVar(LeadMarkCvar);
                        // following again: 0-XNPCCore's tick (just run) wrote the hire's values when its rank came back above 0
                        // (it was 0 the whole time it saw a resident); at rank 0 it wrote nothing, so ours are taken off.
                        // Left the community (no Owner): the zeros 0-XNPCCore's tick leaves on a body without a leader.
                        if (owned && LeadRank(EntityUtilities.GetLeaderOrOwner(e.entityId) as EntityPlayer) > 0) return;
                        if (SetIfDifferent(b, LeadRegenCvar, 0f) | SetIfDifferent(b, LeadDamageCvar, 0f) | SetIfDifferent(b, LeadResistCvar, 0f))
                            Count("x21-leadership-cleared");
                        return;
                    }
                    int rank = LeadRank(ScCommunity.LocalPlayer);
                    bool hasBuff = b.HasBuff(LeadBuff);
                    if (rank == 0 && !hasBuff) return;           // as 0-XNPCCore: nothing on, nothing to take off
                    b.SetCustomVar(LeadMarkCvar, 1f);
                    bool wrote = SetIfDifferent(b, LeadRegenCvar, NPCSdcsCharacters.Pure.LeadershipRules.Regen(rank, leadRegenPerSecond()));
                    wrote |= SetIfDifferent(b, LeadDamageCvar, NPCSdcsCharacters.Pure.LeadershipRules.Damage(rank, leadDamageBonus()));
                    wrote |= SetIfDifferent(b, LeadResistCvar, NPCSdcsCharacters.Pure.LeadershipRules.Resist(rank, leadDamageResist()));
                    if (!hasBuff)
                    {
                        b.AddBuff(LeadBuff, -1, true, false, -1f);
                        wrote = true;
                    }
                    if (wrote)
                    {
                        Count("x21-resident-leadership-set");
                        ScLog.Verbose(ScCommunity.DisplayName(e) + ": Charismatic Nature rank " + rank + " (as a resident member)");
                    }
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-leadership", ex);
                }
            }
        }

        // ------------------------------------------------------------------ X22: the bandit target line (3.4.03) ----

        /// <summary>
        /// X22: 0-XNPCCore 3.4.03's SdcsBanditLineOnNewTarget(EntityAlive target), internal: a bandit that locks onto a person
        /// says a line (say-line "bandit.target": Voice Control speaks a combat line from the NPC's personality in a TTS voice,
        /// with a caption), at most once a minute per bandit and once in 10 s per group. Not in 3.4.02.
        /// </summary>
        public static MethodBase BanditLineTarget()
        {
            return AccessTools.DeclaredMethod(typeof(AvatarSdcsNpcController), "SdcsBanditLineOnNewTarget", new[] { typeof(EntityAlive) });
        }

        /// <summary>
        /// X22. SC's raiders carry the bandit tag, so 3.4.03 gave them its target line too - in a Voice Control TTS voice, on
        /// top of SC's own taunt for the same moment (Patches_Voices.Patch_TauntTarget, in the raider's recorded SC voice). One
        /// of SC's raiders says nothing here while RaiderTaunts is on; with it off (or with no Voice Control), 0-XNPCCore's line
        /// is theirs again. 0-XNPCCore's own bandits are untouched.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_BanditLine
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bound(BanditLineTarget, "AvatarSdcsNpcController.SdcsBanditLineOnNewTarget"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return BanditLineTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(AvatarSDCSController __instance)
            {
                try
                {
                    EntityAlive e = __instance != null ? __instance.entity : null;
                    if (e == null || !ScConfig.RaiderTaunts || !ScXnpc.IsRaider(e)) return true;
                    Count("x22-bandit-line-sc-taunts");
                    return false;
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-banditline", ex);
                    return true;
                }
            }
        }

        // ------------------------------------------------------------------ X23: a band is never posted (3.4.03) ----

        /// <summary>
        /// X23: 0-XNPCCore 3.4.03's SdcsPostRead(), private, the one place a body's "posted" state is worked out (refreshed
        /// every 0.5 s through SdcsPostedNow; every posted rule reads it: SdcsNotPosted, SdcsHuntsTarget, PostReturn,
        /// PatrollingBandit, the cover leash). Not in 3.4.02.
        /// </summary>
        public static MethodBase PostReadTarget()
        {
            return AccessTools.DeclaredMethod(typeof(AvatarSdcsNpcController), "SdcsPostRead", NoArgs);
        }

        /// <summary>
        /// X23. 3.4.03 treats any bandit-tagged body on the Guard or Stay order with a guard position as a posted sentry: no
        /// approach, back-off, listen or seek, and PostReturn (weight 4) walks it back within 1.5 m of the post. A band's
        /// raider holds Guard at the leader's next walk point (ScBands, re-given every 15 s, a fight included), so an engaged
        /// band stood still and never attacked. For a band body the state is cleared after 0-XNPCCore works it out: it fights
        /// as in 3.4.02. A den's or raider enclave's raiders keep the posted rules (the user's call, 2026-11-09: they hold
        /// their spots; SC's home defence still takes them to an intruder inside).
        /// </summary>
        [HarmonyPatch]
        public static class Patch_BandNotPosted
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                return Bound(PostReadTarget, "AvatarSdcsNpcController.SdcsPostRead")
                       && AccessTools.Field(typeof(AvatarSdcsNpcController), "sdcsPostState") != null
                       && AccessTools.Field(typeof(AvatarSdcsNpcController), "sdcsPostPatrols") != null;
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return PostReadTarget(); }

            [HarmonyPostfix]
            public static void Postfix(AvatarSDCSController __instance, ref int ___sdcsPostState, ref bool ___sdcsPostPatrols)
            {
                try
                {
                    if (___sdcsPostState != 1) return;
                    EntityAlive e = __instance != null ? __instance.entity : null;
                    if (e == null || !ScBands.IsBandNpc(e)) return;
                    ___sdcsPostState = 0;
                    ___sdcsPostPatrols = false;
                    Count("x23-band-not-posted");
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-bandpost", ex);
                }
            }
        }

        // ------------------------------------------------------------------ X24: the Shooting cap on the new shot gate (3.4.03) ----

        /// <summary>
        /// X24: 0-XNPCCore 3.4.03's UAI.UAIConsiderationSdcsLineOfFire.GetScore(Context, object), by name (the type is not in
        /// 3.4.02). 3.4.03's RangedMeleeAttack in SdcsNpcRangedAdvanced and SdcsBanditCombat gates on it (and SdcsSeesShot)
        /// instead of SCore's InWeaponRange; its range is the held gun's full range.
        /// </summary>
        public static MethodBase LineOfFireTarget()
        {
            Type t = ScTypes.Find("UAI.UAIConsiderationSdcsLineOfFire");
            if (t == null) return null;
            MethodInfo m = AccessTools.DeclaredMethod(t, "GetScore", new[] { typeof(UAI.Context), typeof(object) });
            return m != null && m.ReturnType == typeof(float) ? m : null;
        }

        /// <summary>
        /// X24. Round sh's engage cap (ScShooting.RangedCap: how far a shooter's Shooting stars let it open fire) lives in
        /// ScMelee's postfix on SCore's InWeaponRange, which 3.4.03 took off the shot's path: every SC body fired out to its
        /// gun's full range. The same rule here, for the held gun (action 0): over the cap it scores 0, unless the target is
        /// shooting at it (ScShooting.ReturnsFire, answered out to the gun's range). Counted with round sh's counters.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_LineOfFireCap
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                if (LineOfFireTarget() != null) return true;
                ScLog.Warn("0-XNPCCore UAIConsiderationSdcsLineOfFire.GetScore not found - the Shooting engage cap stays on SCore's InWeaponRange only (0-XNPCCore before 3.4.03?)");
                return false;
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return LineOfFireTarget(); }

            [HarmonyPostfix]
            public static void Postfix(UAI.Context _context, object _target, ref float __result)
            {
                try
                {
                    if (__result <= 0f) return;
                    EntityAlive self = _context != null ? _context.Self : null;
                    if (self == null || self.isEntityRemote || !ScXnpc.IsBody(self)) return;
                    float cap = ScShooting.RangedCap(self, 0);
                    if (cap < 0f) return;
                    EntityAlive t = UAI.UAIUtils.ConvertToEntityAlive(_target);
                    if (t == null || self.GetDistance(t) <= cap) return;
                    if (ScShooting.ReturnsFire(self, t)) { ScShooting.CountReturnFire(); return; }
                    __result = 0f;
                    ScShooting.CountCapped();
                    Count("x24-line-of-fire-capped");
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-lineoffire", ex);
                }
            }
        }

        // ------------------------------------------------------------------ X27: the same cap on the gun walks (3.4.07) ----

        /// <summary>
        /// X27 (round nc4): 0-XNPCCore 3.4.07's UAI.UAIConsiderationSdcsNoLineOfFire.GetScore(Context, object), by name - the exit
        /// of its new gun walks (MarkApproach, AssistApproach in SdcsNpcRangedAdvanced): 1 while her gun cannot reach the enemy
        /// with a clear line, the exact complement of the shot's gate (UAIConsiderationSdcsLineOfFire) at the gun's FULL range.
        /// </summary>
        public static MethodBase NoLineOfFireTarget()
        {
            Type t = ScTypes.Find("UAI.UAIConsiderationSdcsNoLineOfFire");
            if (t == null) return null;
            MethodInfo m = AccessTools.DeclaredMethod(t, "GetScore", new[] { typeof(UAI.Context), typeof(object) });
            return m != null && m.ReturnType == typeof(float) ? m : null;
        }

        /// <summary>
        /// X27. X24 caps the shot at the Shooting-star engage range (ScShooting.RangedCap), but the walk's exit was the gun's full
        /// range: a 2-star follower with a hunting rifle walked to rifle range, stopped, and stood without firing. Here the exit
        /// keeps the walk going (1) beyond the same cap, unless the target is shooting at her (ScShooting.ReturnsFire: X24 lets
        /// that shot through at the gun's range), so she closes to a range she will shoot from. The twin of X24, counted.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_NoLineOfFireCap
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                if (NoLineOfFireTarget() != null) return true;
                ScLog.Warn("0-XNPCCore UAIConsiderationSdcsNoLineOfFire.GetScore not found - its gun walks stop at the gun's full range, past SC's Shooting cap (0-XNPCCore before 3.4.07?)");
                return false;
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return NoLineOfFireTarget(); }

            [HarmonyPostfix]
            public static void Postfix(UAI.Context _context, object _target, ref float __result)
            {
                try
                {
                    if (__result > 0f) return;                       // no line yet: she walks anyway
                    EntityAlive self = _context != null ? _context.Self : null;
                    if (self == null || self.isEntityRemote || !ScXnpc.IsBody(self)) return;
                    float cap = ScShooting.RangedCap(self, 0);
                    if (cap < 0f) return;
                    EntityAlive t = UAI.UAIUtils.ConvertToEntityAlive(_target);
                    if (t == null || self.GetDistance(t) <= cap) return;
                    if (ScShooting.ReturnsFire(self, t)) return;    // X24 lets that shot through: no need to close in
                    __result = 1f;
                    Count("x27-gun-walk-past-cap");
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-nolineoffire", ex);
                }
            }
        }

        // ------------------------------------------------------------------ X28-X31: round N35 (0-XNPCCore 3.5.00) ----

        /// <summary>X28: 0-XNPCCore 3.5.00's bandit aim roll (SdcsBanditAim, internal static bool TryAim(EntityAlive self, EntityAlive
        /// target, ClearPointRules.BodyPoint resolved, int shotIdx, out Vector3 aim)).</summary>
        public static MethodBase BanditTryAimTarget()
        {
            // round N35 fix (the first 3.5 start-up: MISSING PATCH): matched on its whole shape. ScTypes.DeclaredLeading took only
            // trailing parameters that are optional or out, and BodyPoint and shotIdx are neither, so it never found TryAim
            Type t = typeof(AvatarSdcsNpcController).Assembly.GetType("SdcsBanditAim");
            if (t == null) return null;
            MethodInfo found = null;
            foreach (MethodInfo m in t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                if (m.Name != "TryAim" || m.ReturnType != typeof(bool)) continue;
                ParameterInfo[] ps = m.GetParameters();
                if (ps.Length != 5 || ps[0].ParameterType != typeof(EntityAlive) || ps[1].ParameterType != typeof(EntityAlive)
                    || ps[2].ParameterType.Name != "BodyPoint" || ps[3].ParameterType != typeof(int)
                    || ps[4].ParameterType != typeof(UnityEngine.Vector3).MakeByRefType())
                    continue;
                if (found != null) return null;     // two would fit: refuse to guess
                found = m;
            }
            return found;
        }

        /// <summary>
        /// X28 (round N35, P2; the feature audit's K4, the NPCCore audit's B; the user's decision Q4: the roll off for SC's
        /// raiders). 0-XNPCCore 3.5.00's chest aim (SdcsChestAimPatch, on ItemActionRanged's shot) asks SdcsBanditAim.TryAim for
        /// every bandit class shooting at a player: a per-range-band hit roll (Settings.xml Bandits HitChances) that sends a
        /// miss wide and a hit to a weighted body part. SC's raiders are bandit classes, and their Shooting stars aim them
        /// (ScShooting), so while ShootingSkill is on the roll answers "no aim" for SC's bodies (as X19 keeps its spread off):
        /// 0-XNPCCore's own chest aim then runs as for anyone else. Its aim delay (K3) and the tier damage (K5) stay.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_NoBanditAimRoll
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bound(BanditTryAimTarget, "SdcsBanditAim.TryAim"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return BanditTryAimTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(EntityAlive __0, ref UnityEngine.Vector3 __4, ref bool __result)
            {
                try
                {
                    if (!ScConfig.ShootingSkill || __0 == null || !ScXnpc.IsBody(__0)) return true;
                    __4 = UnityEngine.Vector3.zero;
                    __result = false;
                    Count("x28-bandit-aim-roll-skipped");
                    return false;
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-bandit-tryaim", ex);
                    return true;
                }
            }
        }

        /// <summary>0-XNPCCore's armor tier resist cvar (SdcsLookApplier: a flat PhysicalDamageResist for a body that cannot dress).</summary>
        public const string ArmorResistCvar = "SdcsArmorResist";

        /// <summary>X29: 0-XNPCCore 3.5.00's world-entry flat resist (SdcsLookApplier, internal static void WriteFlatResistIfUndressed(EntityAlive)).</summary>
        public static MethodBase FlatResistTarget()
        {
            Type t = typeof(AvatarSdcsNpcController).Assembly.GetType("SdcsLookApplier");
            return t != null ? AccessTools.DeclaredMethod(t, "WriteFlatResistIfUndressed", new[] { typeof(EntityAlive) }) : null;
        }

        /// <summary>
        /// Takes 0-XNPCCore's flat armor resist off one of SC's bodies (host or owner: the cvar is written synced, as 0-XNPCCore
        /// writes it). True when one was there.
        /// </summary>
        internal static bool ClearArmorResist(EntityAlive e)
        {
            if (e == null || e.Buffs == null || e.isEntityRemote || e.Buffs.GetCustomVar(ArmorResistCvar) == 0f) return false;
            e.Buffs.SetCustomVar(ArmorResistCvar, 0f, true, CVarOperation.set, true);
            Count("x29-armor-resist-cleared");
            return true;
        }

        /// <summary>
        /// X29 (round N35, P3; the feature audit's C5, the NPCCore audit's C; the user's decision Q5: no flat armor bonus on SC's
        /// raiders). 0-XNPCCore 3.5.00 gives a body that cannot dress a flat PhysicalDamageResist by its class's SdcsArmorTier
        /// (Settings.xml ArmorResistByTier), written to SdcsArmorResist at world entry (here) and by its gear-only look apply,
        /// which SC's raiders get (ScBandits.Patch_GearOnly, whose After takes the cvar off again). On SC's bodies the world-entry
        /// write is skipped and a value already there is cleared; their armor is what they wear.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_NoFlatArmorResist
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bound(FlatResistTarget, "SdcsLookApplier.WriteFlatResistIfUndressed"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return FlatResistTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(EntityAlive __0)
            {
                try
                {
                    if (__0 == null || !ScXnpc.IsBody(__0)) return true;
                    Count("x29-flat-resist-skipped");
                    ClearArmorResist(__0);
                    return false;
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-flat-resist", ex);
                    return true;
                }
            }
        }

        /// <summary>X30: 0-XNPCCore 3.5.00's footwork start (SdcsMeleeFootwork.Consider) and two-on-one roll (SdcsTwoOnOneRoll.OnHit),
        /// both internal static void (AvatarSdcsNpcController).</summary>
        public static MethodBase FootworkConsiderTarget()
        {
            Type t = typeof(AvatarSdcsNpcController).Assembly.GetType("SdcsMeleeFootwork");
            return t != null ? AccessTools.DeclaredMethod(t, "Consider", new[] { typeof(AvatarSdcsNpcController) }) : null;
        }

        public static MethodBase TwoOnOneRollTarget()
        {
            Type t = typeof(AvatarSdcsNpcController).Assembly.GetType("SdcsTwoOnOneRoll");
            return t != null ? AccessTools.DeclaredMethod(t, "OnHit", new[] { typeof(AvatarSdcsNpcController) }) : null;
        }

        /// <summary>
        /// Round N35 (P4, Q8): a member who holds her ground - on watch, HOLD (a Stay order or the post) or SHELTER (ScPosture) - makes
        /// none of 0-XNPCCore's melee footwork. A pure read; false for anyone who is not a member.
        /// </summary>
        internal static bool HoldsGround(EntityAlive e)
        {
            if (e == null || !ScRegistry.Loaded) return false;
            Member m = ScRegistry.GetMember(e.entityId);
            if (m == null) return false;
            if (ScWatch.OnWatch(m)) return true;
            ScPosture.View v;
            return ScPosture.Of(e, out v) && (v.P == Posture.Hold || v.P == Posture.Shelter);
        }

        /// <summary>
        /// X30 (round N35, P4; the feature audit's C1, the NPCCore audit's D; the user's decision Q8). 0-XNPCCore 3.5.00's melee
        /// footwork (Settings.xml Footwork: a side step at an enemy's wind-up or after her own swing, and the two-on-one roll out
        /// from between two enemies in reach when hit) moves a hired survivor off her spot in a melee fight. A member on watch, in
        /// HOLD or in SHELTER holds her spot (ScPosture: no back-off, no approach), so neither starts for her; every other member,
        /// hire and bandit keeps 0-XNPCCore's footwork. A step already running ends on its own.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_NoFootworkHolding
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                return Bound(FootworkConsiderTarget, "SdcsMeleeFootwork.Consider") | Bound(TwoOnOneRollTarget, "SdcsTwoOnOneRoll.OnHit");
            }

            [HarmonyTargetMethods]
            public static IEnumerable<MethodBase> TargetMethods()
            {
                var list = new List<MethodBase>();
                foreach (MethodBase m in new[] { FootworkConsiderTarget(), TwoOnOneRollTarget() })
                    if (m != null) list.Add(m);
                return list;
            }

            [HarmonyPrefix]
            public static bool Prefix(AvatarSdcsNpcController __0, MethodBase __originalMethod)
            {
                try
                {
                    EntityAlive e = __0 != null ? __0.entity : null;
                    if (e == null || e.isEntityRemote || !HoldsGround(e)) return true;
                    // Consider runs every frame (a plain counter); OnHit once per hit
                    if (__originalMethod != null && __originalMethod.Name == "OnHit") Count("x30-two-on-one-roll-held");
                    else footworkHeld++;
                    return false;
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-footwork", ex);
                    return true;
                }
            }
        }

        /// <summary>X30's frames held (Consider runs every frame for every body in a melee fight): the report's x30-footwork-held-frames.</summary>
        private static int footworkHeld;

        // X31: the revive hide's spot (UAI.UAITaskReviveHideSdcs, public; its Record is SdcsReviveHide's internal nested class)
        private static Type reviveHideType, reviveRecordType;
        private static MethodInfo reviveGet, reviveHoldHere;
        private static FieldInfo recPicked, recInPlace, recArrived, recSpot;
        private static readonly HashSet<int> reviveHeld = new HashSet<int>();

        public static MethodBase ReviveHideStartTarget()
        {
            return AccessTools.DeclaredMethod(typeof(UAI.UAITaskReviveHideSdcs), "Start", new[] { typeof(UAI.Context) });
        }

        public static MethodBase ReviveHideUpdateTarget()
        {
            return AccessTools.DeclaredMethod(typeof(UAI.UAITaskReviveHideSdcs), "Update", new[] { typeof(UAI.Context) });
        }

        /// <summary>X31's reflection: SdcsReviveHide.Get, its Record's four fields and the task's own HoldHere. False when one is missing.</summary>
        private static bool BindReviveHide()
        {
            if (reviveHoldHere != null) return true;
            Assembly a = typeof(AvatarSdcsNpcController).Assembly;
            reviveHideType = a.GetType("SdcsReviveHide");
            reviveRecordType = reviveHideType != null ? reviveHideType.GetNestedType("Record", BindingFlags.Public | BindingFlags.NonPublic) : null;
            if (reviveRecordType == null) return false;
            reviveGet = AccessTools.DeclaredMethod(reviveHideType, "Get", new[] { typeof(EntityAlive) });
            recPicked = AccessTools.Field(reviveRecordType, "Picked");
            recInPlace = AccessTools.Field(reviveRecordType, "InPlace");
            recArrived = AccessTools.Field(reviveRecordType, "Arrived");
            recSpot = AccessTools.Field(reviveRecordType, "Spot");
            MethodInfo hold = AccessTools.DeclaredMethod(typeof(UAI.UAITaskReviveHideSdcs), "HoldHere", new[] { typeof(EntityAlive), reviveRecordType, typeof(string) });
            if (reviveGet == null || recPicked == null || recInPlace == null || recArrived == null || recSpot == null || hold == null) return false;
            reviveHoldHere = hold;
            return true;
        }

        /// <summary>
        /// X31 (round N35, P4; the feature audit's C4, the NPCCore audit's D; the user's decision Q9). 0-XNPCCore 3.5.00's revive
        /// hide (UAITaskReviveHideSdcs, ReviveHideSdcs at 6.5): a survivor just back up walks to the nearest cover hidden from
        /// every threat within its cover area and crouches there until she has healed. For a member:
        ///   - on watch: she holds her post - the spot is her own position (the task's own "no spot, holding" way: crouched,
        ///     facing the threat);
        ///   - at home (round hl1's AtHome: the home zone + ResidentRoamZoneMargin, or the defended area in a base attack): a
        ///     spot outside that is refused the same way - she crouches where she is rather than leave the base.
        /// The task's own walk then arrives at once. Its path to the refused spot is taken back (the path finder's queue, her
        /// navigator), and while she holds such a spot any path that lands late is cleared each update. Everyone else, and a
        /// member away from home, keeps 0-XNPCCore's spot. Postfixes on the task's Start and Update (Pick runs inside them).
        /// </summary>
        [HarmonyPatch]
        public static class Patch_ReviveHideAtHome
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                if (!(Bound(ReviveHideStartTarget, "UAITaskReviveHideSdcs.Start") & Bound(ReviveHideUpdateTarget, "UAITaskReviveHideSdcs.Update"))) return false;
                try
                {
                    if (BindReviveHide()) return true;
                    ScLog.Err("0-XNPCCore's revive hide (SdcsReviveHide.Get, its Record's Picked / InPlace / Arrived / Spot or"
                              + " UAITaskReviveHideSdcs.HoldHere) not found - SurvivorCommunity's round N35 X31 is off: a revived member may"
                              + " hide outside the base or leave her post (0-XNPCCore update?)");
                }
                catch (Exception e) { ScLog.Once("xnpc-revivehide-bind", e); }
                return false;
            }

            [HarmonyTargetMethods]
            public static IEnumerable<MethodBase> TargetMethods()
            {
                return new[] { ReviveHideStartTarget(), ReviveHideUpdateTarget() };
            }

            [HarmonyPostfix]
            public static void Postfix(UAI.Context _context)
            {
                try
                {
                    EntityAlive self = _context != null ? _context.Self : null;
                    if (self == null || self.isEntityRemote || !ScRegistry.Loaded) return;
                    Member m = ScRegistry.GetMember(self.entityId);
                    if (m == null) return;
                    object rec = reviveGet.Invoke(null, new object[] { self });
                    if (rec == null) { reviveHeld.Remove(self.entityId); return; }
                    bool picked = (bool)recPicked.GetValue(rec);
                    bool inPlace = (bool)recInPlace.GetValue(rec);
                    if (picked && inPlace && reviveHeld.Contains(self.entityId))
                    {
                        // a path that landed after the refusal: cleared, she stays
                        if ((bool)recArrived.GetValue(rec) && self.navigator != null && !self.navigator.noPathAndNotPlanningOne())
                        {
                            GamePath.PathFinderThread.Instance?.RemovePathsFor(self.entityId);
                            if (self.navigator.HasPath())
                            {
                                self.navigator.clearPath();
                                if (self.moveHelper != null) self.moveHelper.Stop();
                                Count("x31-revive-hide-late-path-cleared");
                            }
                        }
                        return;
                    }
                    if (!picked || inPlace) { reviveHeld.Remove(self.entityId); return; }
                    string why = null;
                    if (ScWatch.OnWatch(m)) why = "on watch: holds her post";
                    else if (UAI.UAIConsiderationScNotHomeMember.AtHome(self.position)
                             && !UAI.UAIConsiderationScNotHomeMember.AtHome((UnityEngine.Vector3)recSpot.GetValue(rec)))
                        why = "at home: the hide spot is outside the base";
                    if (why == null) return;
                    GamePath.PathFinderThread.Instance?.RemovePathsFor(self.entityId);
                    if (self.navigator != null) self.navigator.clearPath();
                    reviveHoldHere.Invoke(null, new object[] { self, rec, "SC " + why });
                    reviveHeld.Add(self.entityId);
                    Count(ScWatch.OnWatch(m) ? "x31-revive-hide-held-at-post" : "x31-revive-hide-held-in-base");
                    ScLog.Verbose(ScCommunity.DisplayName(self) + " revive hide: " + why + " - she crouches where she is (round N35)");
                }
                catch (Exception ex)
                {
                    ScLog.Once("xnpc-revivehide", ex);
                }
            }
        }
#endif
    }
}
