using System;
using System.Reflection;
using HarmonyLib;

namespace SurvivorCommunity
{
    /// <summary>
    /// V2: the vanilla and SCore hooks behind the raider taunts (ScTaunts; the voice research report). The hit and
    /// the death ride SC's existing postfixes (Patches_Trust.Patch_DamageResponse, Patches_Npc.Patch_SetDead). All four
    /// here are listed in ModApi's expected targets, each class off by Prepare (with an error line) when its target is gone.
    ///  - EntityAlive.SetAttackTarget(EntityAlive, int) (3.4 EntityAlive.cs:5978, public, not virtual; SCore's V4 hides it
    ///    with a "new" method that calls it, and every UAI task calls it on an EntityAlive): a prefix keeps the old
    ///    attackTarget (public field, :709), a postfix sees whether it changed. Called for every entity's every target
    ///    refresh, so the postfix returns on a plain reference compare when nothing changed, and on a type test for
    ///    everything but an EntityAliveSDXV4. Never GetAttackTarget (AggressiveInlining, :5958).
    ///  - EntityAlive.AwardKill(EntityAlive killer) (:5403, virtual; the victim's own call from OnEntityDeath when not
    ///    remote, :5451; players don't override it, EntityTrader's and SCore's overrides call base): the local player's death.
    ///  - EntityAlive.PlayGiveUpSound() (:5482, virtual, no override in vanilla or SCore): SCore's MoveToInvestigate gives up.
    ///  - SCore's UAI.UAITaskMoveToInvestigate.Start(Context _context) (SC's ScRaiderInvestigate, Config/utilityai.xml).
    /// Round RV1, five more (each in the expected targets; a missing one logs an error and leaves its moment off):
    ///  - 0-XNPCCore's UAI.UAITaskSlotFlankSdcs.Start(Context) (flank) and UAI.UAITaskTakeCoverSdcs.Start(Context) (cover);
    ///  - EntityAlive.ProcessDamageResponseLocal(DamageResponse) (stagger: a prefix and a Priority.Last postfix, after
    ///    0-XNPCCore's own stagger postfix there; the RV1 follow-up's - RV1 wrapped that postfix, SdcsBanditStaggerPatch.Postfix);
    ///  - 0-XNPCCore's SdcsBagTruce.BanditTick(EntityAlive, float) (truce: where a leave starts; TryGetLeaveStart is the query);
    ///  - EntityAlive.OnReloadStart() (reload). allydown and hurt need no hook of their own (ScTaunts.OnDied, the tick).
    /// </summary>
    public static class Patches_Voices
    {
        public static MethodBase SetAttackTargetTarget()
        {
            return AccessTools.DeclaredMethod(typeof(EntityAlive), "SetAttackTarget", new[] { typeof(EntityAlive), typeof(int) });
        }

        public static MethodBase AwardKillTarget()
        {
            return AccessTools.DeclaredMethod(typeof(EntityAlive), "AwardKill", new[] { typeof(EntityAlive) });
        }

        public static MethodBase GiveUpTarget()
        {
            return AccessTools.DeclaredMethod(typeof(EntityAlive), "PlayGiveUpSound", Type.EmptyTypes);
        }

        public static MethodBase InvestigateTarget()
        {
            return AccessTools.DeclaredMethod(typeof(UAI.UAITaskMoveToInvestigate), "Start", new[] { typeof(UAI.Context) });
        }

        private static bool Found(MethodBase m, string label)
        {
            if (m != null) return true;
            ScLog.Err(label + " not found (game or SCore update?) - that raider taunt is off");
            return false;
        }

        /// <summary>Spot (a raider takes a living player as its target).</summary>
        [HarmonyPatch]
        public static class Patch_TauntTarget
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Found(SetAttackTargetTarget(), "EntityAlive.SetAttackTarget(EntityAlive, int)"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return SetAttackTargetTarget(); }

            [HarmonyPrefix]
            public static void Prefix(EntityAlive __instance, out EntityAlive __state)
            {
                __state = __instance != null ? __instance.attackTarget : null;
            }

            [HarmonyPostfix]
            public static void Postfix(EntityAlive __instance, EntityAlive __state)
            {
                // hot: the same target refreshed is the common case - one reference compare, no Unity null test
                if ((object)__instance == null || (object)__state == (object)__instance.attackTarget) return;
                if (!(__instance is EntityAliveSDXV4) || !ScTaunts.Any) return;      // round MILVO: the soldiers' spot too
                try { ScTaunts.OnTargetChanged(__instance, __state, __instance.attackTarget); }
                catch (Exception e) { ScLog.Once("voice-taunt-target", e); }
            }
        }

        /// <summary>
        /// Killed: the local player's own death names its killer. Round MP4: on the host (or in single player) only - on a client
        /// its own player's death runs here too, but the server says every taunt (ScTaunts.Fire): a remote player's killer taunts
        /// from the server as it lets go of them (ScTaunts.OnTargetChanged), and the line reaches that client.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_TauntKill
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Found(AwardKillTarget(), "EntityAlive.AwardKill(EntityAlive)"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return AwardKillTarget(); }

            [HarmonyPostfix]
            public static void Postfix(EntityAlive __instance, EntityAlive killer)
            {
                if (!(killer is EntityAliveSDXV4)) return;
                // round MILVO: anything but a player killed by one of GRANITE's soldiers - their targetdown (the server: AwardKill runs
                // where the dead one is owned, the server for every zombie and NPC)
                if (!(__instance is EntityPlayer))
                {
                    if (!ScConfig.SoldierCallouts) return;
                    try { ScTaunts.OnSoldierKill(killer, __instance); }
                    catch (Exception e) { ScLog.Once("voice-soldier-kill", e); }
                    return;
                }
                if (!(__instance is EntityPlayerLocal) || !ScConfig.RaiderTaunts) return;
                try { ScTaunts.OnKilledPlayer(killer, (EntityPlayer)__instance); }
                catch (Exception e) { ScLog.Once("voice-taunt-kill", e); }
            }
        }

        /// <summary>Lost: SCore's investigation gave up.</summary>
        [HarmonyPatch]
        public static class Patch_TauntGiveUp
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Found(GiveUpTarget(), "EntityAlive.PlayGiveUpSound()"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return GiveUpTarget(); }

            [HarmonyPostfix]
            public static void Postfix(EntityAlive __instance)
            {
                if (!(__instance is EntityAliveSDXV4) || !ScConfig.RaiderTaunts) return;
                try { ScTaunts.OnGaveUp(__instance); }
                catch (Exception e) { ScLog.Once("voice-taunt-giveup", e); }
            }
        }

        /// <summary>Search: SCore's MoveToInvestigate starts (SC's ScRaiderInvestigate).</summary>
        [HarmonyPatch]
        public static class Patch_TauntInvestigate
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Found(InvestigateTarget(), "UAI.UAITaskMoveToInvestigate.Start(Context)"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return InvestigateTarget(); }

            [HarmonyPostfix]
            public static void Postfix(UAI.Context _context)
            {
                EntityAlive self = _context != null ? _context.Self : null;
                if (!(self is EntityAliveSDXV4) || !ScConfig.RaiderTaunts) return;
                try { ScTaunts.OnInvestigate(self); }
                catch (Exception e) { ScLog.Once("voice-taunt-investigate", e); }
            }
        }

        // ------------------------------------------------------------------ round RV1: the new taunt moments ----
        //
        // 0-XNPCCore's (NPCSdcsCharacters.dll, its public 3.5.00 build) types are found by name in its assembly, so a renamed or
        // missing one is a null target here - an error line and that moment off (Prepare), a MISSING PATCH line from ModApi's
        // verification - never a throw inside PatchAll. The reload's target is the game's own.

        /// <summary>Round RV1: a type of 0-XNPCCore's by its full name, or null (never throws).</summary>
        private static Type XnpcType(string name)
        {
            try { return typeof(AvatarSdcsNpcController).Assembly.GetType(name, false); }
            catch (Exception) { return null; }
        }

        /// <summary>
        /// Round RV1: a target lookup for a Prepare, fail-loud: an error line when it is missing (or the lookup threw), and the
        /// moment is off. effect: what stays off.
        /// </summary>
        private static bool FoundLoud(Func<MethodBase> target, string label, string effect)
        {
            try
            {
                if (target() != null) return true;
                ScLog.Err(label + " not found (0-XNPCCore or game update?) - " + effect);
            }
            catch (Exception e)
            {
                ScLog.Err(label + " could not be bound (" + e.GetType().Name + ": " + e.Message + ") - " + effect);
            }
            return false;
        }

        /// <summary>Round RV1: 0-XNPCCore's UAI.UAITaskSlotFlankSdcs.Start(Context) (public override): the flank move starting.</summary>
        public static MethodBase FlankTarget()
        {
            Type t = XnpcType("UAI.UAITaskSlotFlankSdcs");
            return t != null ? AccessTools.DeclaredMethod(t, "Start", new[] { typeof(UAI.Context) }) : null;
        }

        /// <summary>Round RV1: 0-XNPCCore's UAI.UAITaskTakeCoverSdcs.Start(Context) (public override): the take-cover move starting.</summary>
        public static MethodBase CoverTarget()
        {
            Type t = XnpcType("UAI.UAITaskTakeCoverSdcs");
            return t != null ? AccessTools.DeclaredMethod(t, "Start", new[] { typeof(UAI.Context) }) : null;
        }

        /// <summary>
        /// Round RV1 follow-up: vanilla EntityAlive.ProcessDamageResponseLocal(DamageResponse) (public virtual; SCore's NPCs'
        /// override calls it), where a hit's stun lands - vanilla's own (a response that stuns: SetStun Kneel or Prone in its
        /// body) and 0-XNPCCore's bandit stagger: SdcsBanditStaggerPatch, its own Harmony postfix on this method (no priority
        /// of its own: Priority.Normal), the only place it puts a bandit on a knee (SetStun Kneel) or flat
        /// (SdcsDownProbe.ApplyKnockdown: SetStun Prone), both at once inside that postfix, and only from no stun at all. The
        /// method is already in the expected targets (ScTeam, ScPanelHurt and ScInfluenceKills patch it too). Round RV1 had
        /// hooked 0-XNPCCore's private postfix itself.
        /// </summary>
        public static MethodBase StaggerTarget()
        {
            return AccessTools.DeclaredMethod(typeof(EntityAlive), "ProcessDamageResponseLocal", new[] { typeof(DamageResponse) });
        }

        /// <summary>Round RV1: 0-XNPCCore's SdcsBagTruce.BanditTick(EntityAlive bandit, float now) (internal static), where a truce's leave starts.</summary>
        public static MethodBase TruceTarget()
        {
            Type t = XnpcType("SdcsBagTruce");
            return t != null ? AccessTools.DeclaredMethod(t, "BanditTick", new[] { typeof(EntityAlive), typeof(float) }) : null;
        }

        /// <summary>
        /// Round N352: 0-XNPCCore 3.5.02's UAI.UAITaskInvestigateNoiseSdcs.Start(Context) (public override): a bandit going to
        /// a noise it heard (its BanditListen action: a player's or an enemy survivor's gunfire, HearGunfire) - not SCore's
        /// MoveToInvestigate, so the search taunt had no moment there.
        /// </summary>
        public static MethodBase ListenTarget()
        {
            Type t = XnpcType("UAI.UAITaskInvestigateNoiseSdcs");
            return t != null ? AccessTools.DeclaredMethod(t, "Start", new[] { typeof(UAI.Context) }) : null;
        }

        /// <summary>
        /// Round N352: its private GiveUp(Context, EntityAlive self, string why) - "stalled" (no way there) or "searched" (the
        /// search time over): the noise given up, which never reaches SCore's PlayGiveUpSound.
        /// </summary>
        public static MethodBase ListenGiveUpTarget()
        {
            Type t = XnpcType("UAI.UAITaskInvestigateNoiseSdcs");
            return t != null ? AccessTools.DeclaredMethod(t, "GiveUp", new[] { typeof(UAI.Context), typeof(EntityAlive), typeof(string) }) : null;
        }

        /// <summary>
        /// Round RV1: EntityAlive.OnReloadStart() (public virtual; no override in vanilla, SCore or 0-XNPCCore): every gun's
        /// reload start - ItemActionRanged, ItemActionLauncher and ItemActionCatapult.ReloadGun call it on the owner (for a
        /// raider the server) - 0-XNPCCore's requestReload reaches it through GameManager.ItemReloadServer.
        /// </summary>
        public static MethodBase ReloadTarget()
        {
            return AccessTools.DeclaredMethod(typeof(EntityAlive), "OnReloadStart", Type.EmptyTypes);
        }

        /// <summary>Flank (round RV1): 0-XNPCCore's flank move is under way on a raider (Start left it Executing: every way it gives up calls Stop).</summary>
        [HarmonyPatch]
        public static class Patch_TauntFlank
        {
            [HarmonyPrepare]
            public static bool Prepare() { return FoundLoud(FlankTarget, "UAI.UAITaskSlotFlankSdcs.Start(Context)", "the raiders' flank taunt is off"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return FlankTarget(); }

            [HarmonyPostfix]
            public static void Postfix(UAI.Context _context)
            {
                EntityAlive self = _context != null ? _context.Self : null;
                if (!(self is EntityAliveSDXV4) || !ScTaunts.Any || !_context.ActionData.Executing) return;   // round MILVO: the soldiers' too
                try { ScTaunts.OnFlank(self); }
                catch (Exception e) { ScLog.Once("voice-taunt-flank", e); }
            }
        }

        /// <summary>
        /// Search (round N352): 0-XNPCCore 3.5.02's noise investigation is under way on a raider (Start left it Executing: a
        /// Start with no target or no remembered noise stops at once and says nothing). SCore's MoveToInvestigate keeps its own
        /// hook (Patch_TauntInvestigate).
        /// </summary>
        [HarmonyPatch]
        public static class Patch_TauntListen
        {
            [HarmonyPrepare]
            public static bool Prepare() { return FoundLoud(ListenTarget, "UAI.UAITaskInvestigateNoiseSdcs.Start(Context)", "the raiders' search taunt on a heard noise is off"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return ListenTarget(); }

            [HarmonyPostfix]
            public static void Postfix(UAI.Context _context)
            {
                EntityAlive self = _context != null ? _context.Self : null;
                if (!(self is EntityAliveSDXV4) || !ScConfig.RaiderTaunts || !_context.ActionData.Executing) return;
                try { ScTaunts.OnInvestigate(self); }
                catch (Exception e) { ScLog.Once("voice-taunt-listen", e); }
            }
        }

        /// <summary>
        /// Lost (round N352): 0-XNPCCore 3.5.02's noise investigation gave up (stalled or searched). SCore's PlayGiveUpSound keeps
        /// its own hook (Patch_TauntGiveUp). Self is read from the context (GiveUp's own self is the context's Self).
        /// </summary>
        [HarmonyPatch]
        public static class Patch_TauntListenGiveUp
        {
            [HarmonyPrepare]
            public static bool Prepare() { return FoundLoud(ListenGiveUpTarget, "UAI.UAITaskInvestigateNoiseSdcs.GiveUp(Context, EntityAlive, string)", "the raiders' lost taunt after a heard noise is off"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return ListenGiveUpTarget(); }

            [HarmonyPostfix]
            public static void Postfix(UAI.Context _context)
            {
                EntityAlive self = _context != null ? _context.Self : null;
                if (!(self is EntityAliveSDXV4) || !ScConfig.RaiderTaunts) return;
                try { ScTaunts.OnGaveUp(self); }
                catch (Exception e) { ScLog.Once("voice-taunt-listen-giveup", e); }
            }
        }

        /// <summary>
        /// Cover (round RV1): 0-XNPCCore's take-cover move starts on a raider - after Start it holds a cover state (its private
        /// static s_states: a spot claimed, its own cell's cover, or shelter) it did not hold before. A Start that only resumes
        /// the state it holds, a pick put off to a later frame, a charge for want of cover or a Stop say nothing. The state is
        /// read through IDictionary.Contains (its value type is private); a field that is gone turns the moment off.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_TauntCover
        {
            private static System.Collections.IDictionary coverStates;

            [HarmonyPrepare]
            public static bool Prepare()
            {
                if (!FoundLoud(CoverTarget, "UAI.UAITaskTakeCoverSdcs.Start(Context)", "the raiders' cover taunt is off")) return false;
                try
                {
                    FieldInfo f = AccessTools.DeclaredField(XnpcType("UAI.UAITaskTakeCoverSdcs"), "s_states");
                    coverStates = f != null && f.IsStatic ? f.GetValue(null) as System.Collections.IDictionary : null;
                }
                catch (Exception) { coverStates = null; }
                if (coverStates != null) return true;
                ScLog.Err("UAI.UAITaskTakeCoverSdcs.s_states (its cover states) not found (0-XNPCCore update?) - the raiders' cover taunt is off");
                return false;
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return CoverTarget(); }

            [HarmonyPrefix]
            public static void Prefix(UAI.Context _context, out bool __state)
            {
                __state = false;
                try
                {
                    EntityAlive self = _context != null ? _context.Self : null;
                    __state = self is EntityAliveSDXV4 && coverStates.Contains(self.entityId);
                }
                catch (Exception e) { ScLog.Once("voice-taunt-cover-pre", e); }
            }

            [HarmonyPostfix]
            public static void Postfix(UAI.Context _context, bool __state)
            {
                EntityAlive self = _context != null ? _context.Self : null;
                if (__state || !(self is EntityAliveSDXV4) || !ScTaunts.Any) return;      // round MILVO: the soldiers' too
                try { if (coverStates.Contains(self.entityId)) ScTaunts.OnCover(self); }
                catch (Exception e) { ScLog.Once("voice-taunt-cover", e); }
            }
        }

        /// <summary>
        /// Stagger (round RV1; follow-up: SC's own hook): a raider's stun (vanilla's BodyDamage.CurrentStun) read before the hit
        /// is processed (a prefix, the last to run) and after it (a postfix at Priority.Last, so after 0-XNPCCore's stagger
        /// postfix): from no stun to a knee (Kneel) or flat (Prone) is a stagger - 0-XNPCCore's, or vanilla's own knockdown.
        /// Nothing of 0-XNPCCore's is patched for it any more (round RV1 wrapped its private SdcsBanditStaggerPatch.Postfix).
        /// </summary>
        [HarmonyPatch]
        public static class Patch_TauntStagger
        {
            [HarmonyPrepare]
            public static bool Prepare() { return FoundLoud(StaggerTarget, "EntityAlive.ProcessDamageResponseLocal(DamageResponse)", "the raiders' stagger taunt is off"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return StaggerTarget(); }

            [HarmonyPrefix]
            [HarmonyPriority(Priority.Last)]
            public static void Prefix(EntityAlive __instance, out EnumEntityStunType __state)
            {
                __state = EnumEntityStunType.None;
                try { if (ScTaunts.Any && __instance is EntityAliveSDXV4) __state = __instance.bodyDamage.CurrentStun; }   // round MILVO: the soldiers' too
                catch (Exception e) { ScLog.Once("voice-taunt-stagger-pre", e); }
            }

            [HarmonyPostfix]
            [HarmonyPriority(Priority.Last)]
            public static void Postfix(EntityAlive __instance, EnumEntityStunType __state)
            {
                if (__state != EnumEntityStunType.None || !(__instance is EntityAliveSDXV4) || !ScTaunts.Any) return;
                try
                {
                    EnumEntityStunType now = __instance.bodyDamage.CurrentStun;
                    if (now == EnumEntityStunType.Kneel || now == EnumEntityStunType.Prone) ScTaunts.OnStaggered(__instance);
                }
                catch (Exception e) { ScLog.Once("voice-taunt-stagger", e); }
            }
        }

        /// <summary>
        /// Truce (round RV1): after 0-XNPCCore's SdcsBagTruce.BanditTick (once a second for each bandit, on the server), the leave
        /// it holds for this raider - SdcsBagTruce.TryGetLeaveStart(int, out float), internal static, a query - names when it
        /// started; ScTaunts.OnLeave tells a new one by that time.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_TauntTruce
        {
            private delegate bool LeaveStartFn(int banditId, out float startedAt);
            private static LeaveStartFn leaveStart;

            [HarmonyPrepare]
            public static bool Prepare()
            {
                if (!FoundLoud(TruceTarget, "SdcsBagTruce.BanditTick(EntityAlive, float)", "the raiders' truce taunt is off")) return false;
                try
                {
                    MethodInfo m = AccessTools.DeclaredMethod(XnpcType("SdcsBagTruce"), "TryGetLeaveStart", new[] { typeof(int), typeof(float).MakeByRefType() });
                    leaveStart = m != null && m.ReturnType == typeof(bool) ? Delegate.CreateDelegate(typeof(LeaveStartFn), m, false) as LeaveStartFn : null;
                }
                catch (Exception) { leaveStart = null; }
                if (leaveStart != null) return true;
                ScLog.Err("SdcsBagTruce.TryGetLeaveStart(int, out float) not found (0-XNPCCore update?) - the raiders' truce taunt is off");
                return false;
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return TruceTarget(); }

            [HarmonyPostfix]
            public static void Postfix(EntityAlive __0)
            {
                if (!(__0 is EntityAliveSDXV4) || !ScConfig.RaiderTaunts) return;
                try
                {
                    float started;
                    if (leaveStart(__0.entityId, out started)) ScTaunts.OnLeave(__0, started);
                }
                catch (Exception e) { ScLog.Once("voice-taunt-truce", e); }
            }
        }

        /// <summary>Reload (round RV1): a gun's reload starts on its owner (EntityAlive.OnReloadStart; once per reload, so not hot).</summary>
        [HarmonyPatch]
        public static class Patch_TauntReload
        {
            [HarmonyPrepare]
            public static bool Prepare() { return FoundLoud(ReloadTarget, "EntityAlive.OnReloadStart()", "the raiders' reload taunt is off"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return ReloadTarget(); }

            [HarmonyPostfix]
            public static void Postfix(EntityAlive __instance)
            {
                if (!(__instance is EntityAliveSDXV4) || !ScTaunts.Any) return;      // round MILVO: the soldiers' too
                try { ScTaunts.OnReload(__instance); }
                catch (Exception e) { ScLog.Once("voice-taunt-reload", e); }
            }
        }
    }
}
