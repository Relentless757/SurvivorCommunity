using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round LC3: the wire tool works on a land claim. The tool's code asks for a BlockPowered (or a power source) at the cell the player
    /// looks at and for that cell's tile entity; a claim is a composite block of six cells whose power connection sits in one of them
    /// (ScClaimPower). So:
    ///  - while the tool's update runs, a look at any cell of a claim is a look at the connection's cell (Aim, put back in a finalizer), so
    ///    the wire it starts, ends and tells the server about names that cell;
    ///  - its four "the powered block here" lookups (two of the connecting action, one of the disconnecting, one of the server's message)
    ///    answer with the claim's connection;
    ///  - its label (the watts, yellow with power) and its crosshair show on a claim as on any powered block.
    /// And the claim says "Press E to use" to the community's other players too, not only to the player who placed it: the radio is theirs.
    /// Everything after that is the game's own: the power graph, the wires, the messages, the saves.
    /// </summary>
    public static class Patches_ClaimPower
    {
        private const string Label = "claim-wire";

        // ------------------------------------------------------------------ the tool's update ----

        [HarmonyPatch(typeof(ItemActionConnectPower), "OnHoldingUpdate")]
        public static class Patch_Connect_Update
        {
            [HarmonyPrefix]
            public static void Prefix(ItemActionData _actionData, out Vector3i __state)
            {
                __state = ScClaimPower.None;
                try { __state = ScClaimPower.Aim(_actionData); }
                catch (Exception e) { ScLog.Once(Label, e); }
            }

            /// <summary>The label: the original took it away (a claim is no BlockPowered).</summary>
            [HarmonyPostfix]
            public static void Postfix(ItemActionData _actionData, Vector3i __state)
            {
                if (__state == ScClaimPower.None) return;
                try
                {
                    var d = _actionData as ItemActionConnectPower.ConnectPowerData;
                    if (d == null || d.playerUI == null || !d.isFriendly || !InReach(_actionData)) return;
                    Vector3i claim;
                    if (!ScClaimPower.ClaimAt(_actionData.invData.world, __state, out claim)) return;
                    TileEntityPoweredBlock te = ScClaimPower.At(_actionData.invData.world, claim);
                    if (te == null) return;
                    d.playerUI.nguiWindowManager.SetLabel(EnumNGUIWindow.PowerInfo, te.PowerUsed + "W", te.IsPowered ? Color.yellow : Color.grey);
                }
                catch (Exception e) { ScLog.Once(Label, e); }
            }

            [HarmonyFinalizer]
            public static void Finalizer(ItemActionData _actionData, Vector3i __state)
            {
                ScClaimPower.AimBack(_actionData, __state);
            }
        }

        [HarmonyPatch(typeof(ItemActionDisconnectPower), "OnHoldingUpdate")]
        public static class Patch_Disconnect_Update
        {
            [HarmonyPrefix]
            public static void Prefix(ItemActionData _actionData, out Vector3i __state)
            {
                __state = ScClaimPower.None;
                try { __state = ScClaimPower.Aim(_actionData); }
                catch (Exception e) { ScLog.Once(Label, e); }
            }

            [HarmonyFinalizer]
            public static void Finalizer(ItemActionData _actionData, Vector3i __state)
            {
                ScClaimPower.AimBack(_actionData, __state);
            }
        }

        [HarmonyPatch(typeof(ItemActionConnectPower), "GetCrosshairType")]
        public static class Patch_Connect_Crosshair
        {
            [HarmonyPostfix]
            public static void Postfix(ItemActionData _actionData, ref ItemClass.EnumCrosshairType __result)
            {
                try
                {
                    if (__result != ItemClass.EnumCrosshairType.Plus || !InReach(_actionData)) return;
                    var d = _actionData as ItemActionConnectPower.ConnectPowerData;
                    Vector3i claim;
                    if (d != null && d.isFriendly && ScClaimPower.ClaimAt(_actionData.invData.world, ScClaimPower.HitOf(_actionData).hit.blockPos, out claim))
                        __result = ItemClass.EnumCrosshairType.PowerItem;
                }
                catch (Exception e) { ScLog.Once(Label, e); }
            }
        }

        private static bool InReach(ItemActionData data)
        {
            WorldRayHitInfo hit = ScClaimPower.HitOf(data);
            return hit != null && hit.bHitValid && hit.hit.distanceSq <= Constants.cDigAndBuildDistance * Constants.cDigAndBuildDistance;
        }

        // ------------------------------------------------------------------ "the powered block here" ----

        /// <summary>The connecting action's lookup of the block looked at: the wire's start or end.</summary>
        [HarmonyPatch(typeof(ItemActionConnectPower), "GetPoweredBlock", new[] { typeof(ItemInventoryData) })]
        public static class Patch_Connect_Looked
        {
            [HarmonyPrefix]
            public static bool Prefix(ItemInventoryData data, ref TileEntityPowered __result)
            {
                try
                {
                    EntityPlayerLocal p = data.holdingEntity as EntityPlayerLocal;
                    Vector3i claim;
                    if (p == null || p.HitInfo == null || !ScClaimPower.ClaimAt(data.world, p.HitInfo.hit.blockPos, out claim)) return true;
                    __result = ScClaimPower.ForTool(claim, p);
                    return false;
                }
                catch (Exception e) { ScLog.Once(Label, e); return true; }
            }
        }

        /// <summary>The connecting action's lookup by position: the wire's start, once its end is clicked.</summary>
        [HarmonyPatch(typeof(ItemActionConnectPower), "GetPoweredBlock", new[] { typeof(Vector3i) })]
        public static class Patch_Connect_Start
        {
            [HarmonyPrefix]
            public static bool Prefix(Vector3i tileEntityPos, ref TileEntityPowered __result)
            {
                try
                {
                    World w = GameManager.Instance.World;
                    Vector3i claim;
                    if (!ScClaimPower.ClaimAt(w, tileEntityPos, out claim)) return true;
                    __result = ScClaimPower.Ensure(w, claim);
                    return false;
                }
                catch (Exception e) { ScLog.Once(Label, e); return true; }
            }
        }

        [HarmonyPatch(typeof(ItemActionDisconnectPower), "GetPoweredBlock", new[] { typeof(ItemInventoryData) })]
        public static class Patch_Disconnect_Looked
        {
            [HarmonyPrefix]
            public static bool Prefix(ItemInventoryData data, ref IPowered __result)
            {
                try
                {
                    EntityPlayerLocal p = data.holdingEntity as EntityPlayerLocal;
                    Vector3i claim;
                    if (p == null || p.HitInfo == null || !ScClaimPower.ClaimAt(data.world, p.HitInfo.hit.blockPos, out claim)) return true;
                    __result = ScClaimPower.Ensure(GameManager.Instance.World, claim);
                    return false;
                }
                catch (Exception e) { ScLog.Once(Label, e); return true; }
            }
        }

        /// <summary>
        /// The server got a joined player's wire (NetPackageWireActions): the game makes a missing tile entity from a BlockPowered and
        /// throws for any other block, so the claim's connection has to stand by then.
        /// </summary>
        [HarmonyPatch(typeof(NetPackageWireActions), "GetPoweredTileEntity")]
        public static class Patch_Net_Wire
        {
            [HarmonyPrefix]
            public static bool Prefix(World _world, Vector3i tileEntityPosition, ref TileEntityPowered __result)
            {
                try
                {
                    Vector3i claim;
                    if (!ScClaimPower.ClaimAt(_world, tileEntityPosition, out claim)) return true;
                    TileEntityPowered te = ScClaimPower.Ensure(_world, claim);
                    if (te == null) return true;
                    __result = te;
                    return false;
                }
                catch (Exception e) { ScLog.Once(Label, e); return true; }
            }
        }

        /// <summary>The wire in another player's hand (NetPackageWireToolActions): the same, before the message draws it.</summary>
        [HarmonyPatch(typeof(NetPackageWireToolActions), "ProcessPackage")]
        public static class Patch_Net_Tool
        {
            [HarmonyPrefix]
            public static void Prefix(World _world, Vector3i ___tileEntityPosition)
            {
                try
                {
                    Vector3i claim;
                    if (_world != null && ScClaimPower.ClaimAt(_world, ___tileEntityPosition, out claim)) ScClaimPower.Ensure(_world, claim);
                }
                catch (Exception e) { ScLog.Once(Label, e); }
            }
        }

        // ------------------------------------------------------------------ "Press E to use" for the community's other players ----

        /// <summary>The game adds the hint for the claim's owner alone.</summary>
        [HarmonyPatch(typeof(TEFeatureLandClaim), "GetActivationText")]
        public static class Patch_Claim_Hint
        {
            [HarmonyPostfix]
            public static void Postfix(TEFeatureLandClaim __instance, EntityAlive _entityFocusing, ref string __result)
            {
                try
                {
                    if (__result == null || __instance.Parent.LocalPlayerIsOwner || !(ScCommunity.IsHost || ScRegistry.Ready)) return;
                    using (ScGates.ScopeOfPlayer(_entityFocusing as EntityPlayer))
                        if (!ScClaimPower.IsStation(__instance.ToWorldPos())) return;
                    __result += "\n" + Localization.Get("useWorkstation");
                }
                catch (Exception e) { ScLog.Once("claim-hint", e); }
            }
        }

        // ------------------------------------------------------------------ the start-up log's list (ModApi.ExpectedTargets) ----

        internal static MethodBase Hint() { return AccessTools.DeclaredMethod(typeof(TEFeatureLandClaim), "GetActivationText"); }

        internal static MethodBase ConnectUpdate() { return AccessTools.DeclaredMethod(typeof(ItemActionConnectPower), "OnHoldingUpdate"); }
        internal static MethodBase DisconnectUpdate() { return AccessTools.DeclaredMethod(typeof(ItemActionDisconnectPower), "OnHoldingUpdate"); }
        internal static MethodBase Crosshair() { return AccessTools.DeclaredMethod(typeof(ItemActionConnectPower), "GetCrosshairType"); }
        internal static MethodBase ConnectLooked() { return AccessTools.DeclaredMethod(typeof(ItemActionConnectPower), "GetPoweredBlock", new[] { typeof(ItemInventoryData) }); }
        internal static MethodBase ConnectStart() { return AccessTools.DeclaredMethod(typeof(ItemActionConnectPower), "GetPoweredBlock", new[] { typeof(Vector3i) }); }
        internal static MethodBase DisconnectLooked() { return AccessTools.DeclaredMethod(typeof(ItemActionDisconnectPower), "GetPoweredBlock", new[] { typeof(ItemInventoryData) }); }
        internal static MethodBase NetWire() { return AccessTools.DeclaredMethod(typeof(NetPackageWireActions), "GetPoweredTileEntity"); }
        internal static MethodBase NetTool() { return AccessTools.DeclaredMethod(typeof(NetPackageWireToolActions), "ProcessPackage"); }
    }
}
