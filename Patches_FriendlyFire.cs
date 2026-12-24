using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FF1: the hooks behind ScFriendlyFire (a friendly NPC's warnings, and the cut in a player's damage until they are used
    /// up). How a hit travels in game 3.5, and which hook stands where:
    ///
    ///   the host's own hit, a blast   DamageEntity (SCore's refusals, the game's) -> damageEntityLocal [Patch_OwnHit] works it out ->
    ///                                 ProcessDamageResponseLocal -> what damageEntityLocal returned goes to the other players
    ///   a joined player's hit         the same on their machine, on their copy of the body [Patch_OwnHit marks it, Patch_Local keeps
    ///                                 the copy quiet]; what damageEntityLocal returned goes to the server -> ProcessDamageResponse
    ///                                 [Patch_SentHit] -> ProcessDamageResponseLocal, and on to every player but the hitter
    ///
    /// Patch_Local is also the server's last gate, for a hit that came neither way. Beside the damage: EntityBuffs.AddBuff
    /// [Patch_Buff], MinEventActionModifyCVar [Patch_BleedCount], MinEventActionRagdoll [Patch_ItemRagdoll] and
    /// EModelBase.DoRagdoll [Patch_Ragdoll], with EntityVehicle.OnCollisionForward [Patch_Bump] to say whose vehicle ordered it.
    /// With Close Quarters installed, its list of whom a shove reaches [Patch_Shove].
    /// EntityAlive's own two methods are patched where they are declared and leave everyone but SCore's two NPC classes at the
    /// first test.
    /// </summary>
    public static class Patches_FriendlyFire
    {
        private static readonly Type[] Response = { typeof(DamageResponse) };

        /// <summary>EntityAlive.damageEntityLocal(DamageSource, int, bool, float): neither of SCore's NPC classes has its own.</summary>
        internal static MethodBase OwnHitTarget()
        {
            return AccessTools.DeclaredMethod(typeof(EntityAlive), "damageEntityLocal", new[] { typeof(DamageSource), typeof(int), typeof(bool), typeof(float) });
        }

        /// <summary>ProcessDamageResponse(DamageResponse), as each of SCore's NPC classes declares it.</summary>
        internal static List<MethodBase> SentHitTargets() { return ScNpc.Declared("ProcessDamageResponse", Response); }

        /// <summary>ProcessDamageResponseLocal(DamageResponse), as each of SCore's NPC classes declares it.</summary>
        internal static List<MethodBase> LocalTargets() { return ScNpc.Declared("ProcessDamageResponseLocal", Response); }

        /// <summary>EModelBase.DoRagdoll's last overload, which the others end in.</summary>
        internal static MethodBase RagdollTarget()
        {
            return AccessTools.DeclaredMethod(typeof(EModelBase), "DoRagdoll",
                                              new[] { typeof(EModelBase.RagdollMode), typeof(float), typeof(EnumBodyPartHit), typeof(Vector3), typeof(Vector3), typeof(bool) });
        }

        internal static MethodBase ItemRagdollTarget()
        {
            return AccessTools.DeclaredMethod(typeof(MinEventActionRagdoll), "Execute", new[] { typeof(MinEventParams) });
        }

        /// <summary>Round EV2: EntityVehicle's own damageEntityLocal: a hit on a vehicle, worked out where it was dealt.</summary>
        internal static MethodBase VehicleHitTarget()
        {
            return AccessTools.DeclaredMethod(typeof(EntityVehicle), "damageEntityLocal", new[] { typeof(DamageSource), typeof(int), typeof(bool), typeof(float) });
        }

        /// <summary>EntityVehicle's own OnCollisionForward: every vehicle's.</summary>
        internal static MethodBase BumpTarget()
        {
            return AccessTools.DeclaredMethod(typeof(EntityVehicle), "OnCollisionForward", new[] { typeof(Transform), typeof(Collision), typeof(bool) });
        }

        internal static MethodBase BleedCountTarget()
        {
            return AccessTools.DeclaredMethod(typeof(MinEventActionModifyCVar), "Execute", new[] { typeof(MinEventParams) });
        }

        /// <summary>Close Quarters' shove, or null without that mod.</summary>
        internal static Type ShoveType { get { return ScTypes.Find("MeleeProto.Patch_Shove"); } }

        /// <summary>Its ScanTargets(EntityPlayerLocal, out Vector3): whom a shove reaches, on the shover's machine. Null when it is another shape.</summary>
        internal static MethodBase ShoveTarget()
        {
            Type t = ShoveType;
            MethodInfo m = t != null ? AccessTools.DeclaredMethod(t, "ScanTargets", new[] { typeof(EntityPlayerLocal), typeof(Vector3).MakeByRefType() }) : null;
            return m != null && m.ReturnType == typeof(List<(EntityAlive za, float dist, Vector3 dir)>) ? m : null;
        }

        private static bool Found(bool there, string what, string without)
        {
            if (!there) ScLog.Err(what + " not found (a game update?) - " + without);
            return there;
        }

        [HarmonyPatch]
        public static class Patch_OwnHit
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                return Found(OwnHitTarget() != null, "EntityAlive.damageEntityLocal(DamageSource, int, bool, float)", "the other players see the host's hits on friendly NPCs land whole");
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return OwnHitTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(EntityAlive __instance, DamageSource _damageSource, int _strength, ref DamageResponse __result, out bool __state)
            {
                __state = false;
                if (!ScNpc.IsFramework(__instance)) return true;
                try
                {
                    return !ScFriendlyFire.OnOwnHit(__instance, _damageSource, _strength, ref __result, out __state);
                }
                catch (Exception e)
                {
                    ScLog.Once("ff-own-hit", e);
                    return true;
                }
            }

            [HarmonyFinalizer]
            public static void Finalizer(bool __state)
            {
                if (__state) ScFriendlyFire.EndOwnHit();
            }
        }

        [HarmonyPatch]
        public static class Patch_SentHit
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Found(SentHitTargets().Count > 0, "ProcessDamageResponse of SCore's NPC classes", "a joined player's hit on a friendly NPC is judged a step later"); }

            [HarmonyTargetMethods]
            public static IEnumerable<MethodBase> TargetMethods() { return SentHitTargets(); }

            [HarmonyPrefix]
            public static bool Prefix(EntityAlive __instance, DamageResponse _dmResponse, out bool __state)
            {
                __state = false;
                try
                {
                    return !ScFriendlyFire.OnSentHit(__instance, _dmResponse, out __state);
                }
                catch (Exception e)
                {
                    ScLog.Once("ff-sent-hit", e);
                    return true;
                }
            }

            [HarmonyPostfix]
            public static void Postfix(EntityAlive __instance, DamageResponse _dmResponse, bool __state)
            {
                if (!__state) return;
                try { ScFriendlyFire.Echo(__instance, _dmResponse); }
                catch (Exception e) { ScLog.Once("ff-echo", e); }
            }
        }

        [HarmonyPatch]
        public static class Patch_Local
        {
            /// <summary>What Leave needs, and whether Enter ran.</summary>
            public struct State
            {
                public bool In;
                public EntityAlive Was;
            }

            [HarmonyPrepare]
            public static bool Prepare() { return Found(LocalTargets().Count > 0, "ProcessDamageResponseLocal of SCore's NPC classes", "a joined player's screen shows their hits on friendly NPCs land whole"); }

            [HarmonyTargetMethods]
            public static IEnumerable<MethodBase> TargetMethods() { return LocalTargets(); }

            [HarmonyPrefix]
            public static bool Prefix(EntityAlive __instance, ref DamageResponse _dmResponse, out State __state)
            {
                __state = default(State);
                try
                {
                    if (ScFriendlyFire.BeforeLocal(__instance, ref _dmResponse)) return false;
                    __state.Was = ScFriendlyFire.Enter(__instance);
                    __state.In = true;
                }
                catch (Exception e)
                {
                    ScLog.Once("ff-local", e);
                }
                return true;
            }

            [HarmonyFinalizer]
            public static void Finalizer(State __state)
            {
                if (__state.In) ScFriendlyFire.Leave(__state.Was);
            }
        }

        /// <summary>Who has been in a fight (ScFriendlyFire.NoteFight): every landed hit on the server - SCore's NPCs, players and zombies all end in this one.</summary>
        [HarmonyPatch(typeof(EntityAlive), nameof(EntityAlive.ProcessDamageResponseLocal))]
        public static class Patch_Fought
        {
            [HarmonyPostfix]
            public static void Postfix(EntityAlive __instance, DamageResponse _dmResponse)
            {
                try { ScFriendlyFire.NoteFight(__instance, _dmResponse.Source); }
                catch (Exception e) { ScLog.Once("ff-fought", e); }
            }
        }

        /// <summary>The overload every AddBuff ends in (ScMedic.NoFreeHealTarget).</summary>
        [HarmonyPatch]
        public static class Patch_Buff
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Found(ScMedic.NoFreeHealTarget() != null, "EntityBuffs.AddBuff(string, Vector3i, ...)", "a player's hit can leave a friendly NPC bleeding or stunned"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return ScMedic.NoFreeHealTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(EntityBuffs __instance, string _name, int _instigatorId, bool _fromElectrical, ref EntityBuffs.BuffStatus __result)
            {
                try
                {
                    if (_instigatorId < 0 || __instance == null || !ScFriendlyFire.RefuseBuff(__instance.parent, _name, _instigatorId, _fromElectrical)) return true;
                    __result = EntityBuffs.BuffStatus.FailedFriendlyFire;
                    return false;
                }
                catch (Exception e)
                {
                    ScLog.Once("ff-buff", e);
                    return true;
                }
            }
        }

        [HarmonyPatch]
        public static class Patch_Ragdoll
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Found(RagdollTarget() != null, "EModelBase.DoRagdoll(RagdollMode, float, ...)", "a vehicle's bump can knock a friendly NPC down"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return RagdollTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(EModelBase __instance, bool isRemote)
            {
                try { return __instance == null || !ScFriendlyFire.RefuseRagdoll(__instance.entity as EntityAlive, isRemote); }
                catch (Exception e)
                {
                    ScLog.Once("ff-ragdoll", e);
                    return true;
                }
            }
        }

        [HarmonyPatch]
        public static class Patch_ItemRagdoll
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Found(ItemRagdollTarget() != null, "MinEventActionRagdoll.Execute(MinEventParams)", "a stun baton can knock a friendly NPC down"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return ItemRagdollTarget(); }

            [HarmonyPrefix]
            public static void Prefix(MinEventActionRagdoll __instance, MinEventParams _params)
            {
                try { if (_params != null) ScFriendlyFire.SpareFromRagdoll(_params.Self, __instance.targets); }
                catch (Exception e) { ScLog.Once("ff-item-ragdoll", e); }
            }
        }

        /// <summary>Which vehicle orders a knockdown (ScFriendlyFire.RefuseRagdoll).</summary>
        [HarmonyPatch]
        public static class Patch_Bump
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Found(BumpTarget() != null, "EntityVehicle.OnCollisionForward(Transform, Collision, bool)", "a fast vehicle's light touch can knock a friendly NPC down"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return BumpTarget(); }

            [HarmonyPrefix]
            public static void Prefix(EntityVehicle __instance, out EntityVehicle __state) { __state = ScFriendlyFire.Bump(__instance); }

            [HarmonyFinalizer]
            public static void Finalizer(EntityVehicle __state) { ScFriendlyFire.Bump(__state); }
        }

        /// <summary>Round EV2: somebody sells a player's own truck, and shoots at what comes near: the truck takes nothing from it (ScEvents.Spares).</summary>
        [HarmonyPatch]
        public static class Patch_SoldVehicle
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Found(VehicleHitTarget() != null, "EntityVehicle.damageEntityLocal(DamageSource, int, bool, float)", "a stray shot of somebody in a random event can hurt the vehicle they stand at"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return VehicleHitTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(EntityVehicle __instance, DamageSource _damageSource, ref DamageResponse __result)
            {
                try { if (!ScEvents.Spares(__instance, _damageSource)) return true; }
                catch (Exception e) { ScLog.Once("event-vehicle-hit", e); return true; }
                __result.Source = _damageSource;       // a hit of strength 0, for the other players too; not run at all, as one broken down can blow up at any hit (ApplyDamage)
                return false;
            }
        }

        [HarmonyPatch]
        public static class Patch_BleedCount
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Found(BleedCountTarget() != null, "MinEventActionModifyCVar.Execute(MinEventParams)", "a hit that is cut still adds to a friendly NPC's next bleeding"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return BleedCountTarget(); }

            [HarmonyPrefix]
            public static void Prefix(MinEventActionModifyCVar __instance, MinEventParams _params)
            {
                try { if (_params != null) ScFriendlyFire.SpareFromCVar(_params.Self, __instance.cvarName, __instance.targets); }
                catch (Exception e) { ScLog.Once("ff-bleed-count", e); }
            }
        }

        /// <summary>Close Quarters, when it is installed.</summary>
        [HarmonyPatch]
        public static class Patch_Shove
        {
            [HarmonyPrepare]
            public static bool Prepare() { return ShoveType != null && Found(ShoveTarget() != null, "Close Quarters' ScanTargets(EntityPlayerLocal, out Vector3)", "its shove can knock a friendly NPC down"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return ShoveTarget(); }

            [HarmonyPostfix]
            public static void Postfix(EntityPlayerLocal __0, List<(EntityAlive za, float dist, Vector3 dir)> __result)
            {
                try { ScFriendlyFire.SpareFromShove(__0, __result); }
                catch (Exception e) { ScLog.Once("ff-shove", e); }
            }
        }
    }
}
