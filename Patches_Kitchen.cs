using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round KS1 (2026-12-02; KITCHEN_STOVE_RESEARCH.md sections 1-7): the patches the working stoves, the appliance plug and the
    /// Kitchen need, on vanilla and on 0-XNPCCore (NPCSdcsCharacters.dll, its internal types found by name in SdcsCraft's
    /// assembly; member signatures only).
    ///
    ///   K1 TileEntityWorkstation.UpdateTick(World)              prefix   an SC electric stove with no powered plug touching it: no time
    ///                                                                    passes for its queue (lastTickTime now) and no heat
    ///                                                           postfix  the server: a gas SC stove with nothing left to cook, closed and
    ///                                                                    idle StoveGasOutSeconds, goes out (StoveGasOutWhenDone)
    ///   K2 TileEntityWorkstation.UpdateLightState(World, BlockValue) prefix  SC stoves: lit (meta 15) only while cooking - gas: burning
    ///                                                                    with an item queued; power: plugged with an item queued. The
    ///                                                                    server writes it; a client's copy never does
    ///   K3 XUiM_Recipes.GetRecipeCraftTime(XUi, Recipe)          postfix  the player at an open SC stove: time x (1 - the Kitchen's
    ///                                                                    percent at the stove's level, meta2)
    ///   K4 Block.OnBlockEntityTransformAfterActivated(...)       postfix  a vanilla fridge model: its hum only while a powered plug
    ///                                                                    touches it (FridgeHumNeedsPower)
    ///   K5 Block / BlockCompositeTileEntity activation commands           "Repair into a working stove" on vanilla stoves, gas ranges
    ///                                                                    and wall ovens (decision 68; ScStoveRepair)
    ///   K6 SdcsStations.AreaOf(World, Vector3i)                  postfix  an SC stove is a "campfire" to members
    ///   K7 SdcsStations.InReach(...) (both overloads)            postfix  SC stoves listed as campfires; an unpowered electric one dropped
    ///   K8 SdcsStationCraft.QueueIn(npc, order, te, post)        prefix/postfix  her new queue items: time x (1 - Kitchen part at an
    ///                                                                    SC stove - cook part for food)
    ///   K9 UAITaskCraftSdcs.BeginItem(context, self, order)      postfix  backpack cooking: the cook's part on order.Seconds
    ///   K10 SdcsStationCraft.AddFuel(npc, order, te, post, craftLeft, burnLeft) prefix/finalizer  at a gas SC stove 0-XNPCCore's
    ///                                                                    station fuel list is the stove's own (gas cans) for the call
    /// Every 0-XNPCCore lookup is in its own method so a missing type is a caught exception and an inert patch (Prepare false).
    /// `sc craft` shows the hit counters (Report).
    /// </summary>
    public static class Patches_Kitchen
    {
        private static readonly Dictionary<string, int> hits = new Dictionary<string, int>();

        internal static void Count(string what)
        {
            int n;
            hits.TryGetValue(what, out n);
            hits[what] = n + 1;
        }

        public static string Report()
        {
            var keys = new List<string>(hits.Keys);
            keys.Sort(StringComparer.Ordinal);
            var parts = new List<string>();
            foreach (string k in keys) parts.Add(k + "=" + hits[k]);
            return parts.Count > 0 ? string.Join(", ", parts.ToArray()) : "none yet";
        }

        public static void Reset()
        {
            hits.Clear();
            humTable = null;
        }

        private static bool IsServer
        {
            get
            {
                ConnectionManager cm = SingletonMonoBehaviour<ConnectionManager>.Instance;
                return cm != null && cm.IsServer;
            }
        }

        private static BlockScStove StoveAt(World world, Vector3i pos, out BlockValue bv)
        {
            bv = world != null ? world.GetBlock(pos) : BlockValue.Air;
            return bv.ischild ? null : bv.Block as BlockScStove;
        }

        // ------------------------------------------------------------------ targets ----

        public static MethodBase TickTarget() { return AccessTools.DeclaredMethod(typeof(TileEntityWorkstation), "UpdateTick", new[] { typeof(World) }); }

        public static MethodBase LightTarget() { return AccessTools.DeclaredMethod(typeof(TileEntityWorkstation), "UpdateLightState", new[] { typeof(World), typeof(BlockValue) }); }

        public static MethodBase CraftTimeTarget() { return AccessTools.DeclaredMethod(typeof(XUiM_Recipes), "GetRecipeCraftTime", new[] { typeof(XUi), typeof(Recipe) }); }

        public static MethodBase ModelTarget()
        {
            return AccessTools.DeclaredMethod(typeof(Block), "OnBlockEntityTransformAfterActivated", new[] { typeof(WorldBase), typeof(Vector3i), typeof(BlockValue), typeof(BlockEntityData) });
        }

        public static MethodBase CompositeCommandsTarget()
        {
            return AccessTools.DeclaredMethod(typeof(BlockCompositeTileEntity), "GetBlockActivationCommands", new[] { typeof(WorldBase), typeof(BlockValue), typeof(Vector3i), typeof(EntityAlive) });
        }

        public static MethodBase CompositeActivatedTarget()
        {
            return AccessTools.DeclaredMethod(typeof(BlockCompositeTileEntity), "OnBlockActivated", new[] { typeof(string), typeof(WorldBase), typeof(Vector3i), typeof(BlockValue), typeof(EntityPlayerLocal) });
        }

        private static Assembly NpcAsm { get { return typeof(SdcsCraft).Assembly; } }

        private static Type T(string name) { return NpcAsm.GetType(name, false); }

        public static MethodBase AreaOfTarget()
        {
            Type t = T("SdcsStations");
            return t != null ? AccessTools.DeclaredMethod(t, "AreaOf", new[] { typeof(World), typeof(Vector3i) }) : null;
        }

        public static MethodBase InReachTarget()
        {
            Type t = T("SdcsStations");
            return t != null ? AccessTools.DeclaredMethod(t, "InReach", new[] { typeof(World), typeof(Vector3), typeof(PersistentPlayerData), typeof(HashSet<string>) }) : null;
        }

        public static MethodBase InReachSkipsTarget()
        {
            Type t = T("SdcsStations"), skips = T("NPCSdcsCharacters.Pure.StationSkips");
            return t != null && skips != null ? AccessTools.DeclaredMethod(t, "InReach", new[] { typeof(World), typeof(Vector3), typeof(PersistentPlayerData), typeof(HashSet<string>), skips }) : null;
        }

        public static MethodBase QueueInTarget()
        {
            Type t = T("SdcsStationCraft"), order = T("SdcsCraftJob+Order");
            return t != null && order != null ? AccessTools.DeclaredMethod(t, "QueueIn", new[] { typeof(EntityAlive), order, typeof(TileEntityWorkstation), typeof(Vector3) }) : null;
        }

        public static MethodBase AddFuelTarget()
        {
            Type t = T("SdcsStationCraft"), order = T("SdcsCraftJob+Order");
            return t != null && order != null
                ? AccessTools.DeclaredMethod(t, "AddFuel", new[] { typeof(EntityAlive), order, typeof(TileEntityWorkstation), typeof(Vector3), typeof(float), typeof(float) })
                : null;
        }

        public static MethodBase BeginItemTarget()
        {
            Type t = T("UAI.UAITaskCraftSdcs"), order = T("SdcsCraftJob+Order");
            return t != null && order != null ? AccessTools.DeclaredMethod(t, "BeginItem", new[] { typeof(UAI.Context), typeof(EntityAlive), order }) : null;
        }

        /// <summary>A Prepare's lookup (Patches_Craft's pattern): a missing target is one warning and an inert patch.</summary>
        private static bool Bound(Func<MethodBase> target, string label)
        {
            try
            {
                if (target() != null) return true;
                ScLog.Warn("kitchen: " + label + " not found - that SurvivorCommunity patch is off (0-XNPCCore or game update?)");
            }
            catch (Exception e)
            {
                ScLog.Once("kitchen-bind-" + label, e);
            }
            return false;
        }

        // ------------------------------------------------------------------ K1, K2: power, the gas going out, the lit state ----

        private sealed class IdleSince { public float At = -1f; }
        private static readonly ConditionalWeakTable<TileEntityWorkstation, IdleSince> idle = new ConditionalWeakTable<TileEntityWorkstation, IdleSince>();

        /// <summary>K1.</summary>
        [HarmonyPatch]
        public static class Patch_StoveTick
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bound(TickTarget, "TileEntityWorkstation.UpdateTick(World)"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return TickTarget(); }

            [HarmonyPrefix]
            public static void Prefix(TileEntityWorkstation __instance, World world, out bool __state)
            {
                __state = false;
                try
                {
                    if (world == null) return;
                    BlockValue bv;
                    Vector3i pos = __instance.ToWorldPos();
                    BlockScStove st = StoveAt(world, pos, out bv);
                    if (st == null) return;
                    __state = st.UsesGas;
                    if (st.UsesGas || ScKitchen.IsPlugged(world, pos, bv)) return;
                    // no power: the time since the last tick is dropped (the queue waits, nothing banks), and no heat is made
                    __instance.lastTickTime = GameTimer.Instance.ticks;
                    if (__instance.heapMapUpdateTime <= world.worldTime)
                    {
                        // TileEntity.emitHeatMapEvent skips while worldTime < heapMapUpdateTime (a pending delay is kept as it is)
                        __instance.heapMapLastTime = world.worldTime;
                        __instance.heapMapUpdateTime = world.worldTime + 1UL;
                    }
                    if (__instance.hasRecipeInQueue()) Count("k1-unpowered-wait");
                }
                catch (Exception e)
                {
                    ScLog.Once("kitchen-tick", e);
                }
            }

            [HarmonyPostfix]
            public static void Postfix(TileEntityWorkstation __instance, bool __state)
            {
                if (!__state || !ScConfig.StoveGasOutWhenDone) return;
                try
                {
                    if (!IsServer) return;
                    IdleSince s = idle.GetOrCreateValue(__instance);
                    LockManager lm = LockManager.Instance;
                    bool open = __instance.bUserAccessing || (lm != null && lm.IsLockedServer(__instance));
                    if (!__instance.IsBurning || __instance.hasRecipeInQueue() || open)
                    {
                        s.At = -1f;
                        return;
                    }
                    float now = Time.time;
                    if (s.At < 0f) { s.At = now; return; }
                    if (now - s.At < ScConfig.StoveGasOutSeconds) return;
                    s.At = -1f;
                    __instance.IsBurning = false;
                    Count("k1-gas-out");
                }
                catch (Exception e)
                {
                    ScLog.Once("kitchen-gas-out", e);
                }
            }
        }

        /// <summary>K2.</summary>
        [HarmonyPatch]
        public static class Patch_StoveLit
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bound(LightTarget, "TileEntityWorkstation.UpdateLightState(World, BlockValue)"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return LightTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(TileEntityWorkstation __instance, World world, BlockValue blockValue)
            {
                try
                {
                    BlockScStove st = blockValue.ischild ? null : blockValue.Block as BlockScStove;
                    if (st == null) return true;
                    if (!IsServer || world == null) return false;              // the server's tick decides; a client's open window never writes
                    Vector3i pos = __instance.ToWorldPos();
                    bool queued = __instance.hasRecipeInQueue();
                    bool lit = queued && (st.UsesGas ? __instance.IsBurning : ScKitchen.IsPlugged(world, pos, blockValue));
                    byte meta = (byte)(lit ? 15 : 0);
                    if (blockValue.meta != meta)
                    {
                        blockValue.meta = meta;
                        world.SetBlockRPC(pos, blockValue);
                        Count(lit ? "k2-lit" : "k2-out");
                    }
                    return false;
                }
                catch (Exception e)
                {
                    ScLog.Once("kitchen-lit", e);
                    return true;
                }
            }
        }

        // ------------------------------------------------------------------ K3: the player's craft time at a stove ----

        /// <summary>K3. The open stove window (XUiC_ScStovePanel) names the stove; its meta2 is the Kitchen level it cooks at.</summary>
        [HarmonyPatch]
        public static class Patch_PlayerCraftTime
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bound(CraftTimeTarget, "XUiM_Recipes.GetRecipeCraftTime(XUi, Recipe)"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return CraftTimeTarget(); }

            [HarmonyPostfix]
            public static void Postfix(ref float __result)
            {
                try
                {
                    if (__result <= 0f) return;
                    int pct = XUiC_ScStovePanel.OpenKitchenPercent();
                    if (pct <= 0) return;
                    __result *= ScKitchen.Factor(pct, 0f, ScConfig.CookSpeedMaxCut);
                    Count("k3-player-faster");
                }
                catch (Exception e)
                {
                    ScLog.Once("kitchen-player-time", e);
                }
            }
        }

        // ------------------------------------------------------------------ K4: the fridge hum ----

        private static bool[] humTable;
        private static readonly ScLookSpec HumSpec = new ScLookSpec { MuteModelAudio = true };

        /// <summary>Is this block type a fridge whose hum follows the plug (FridgeHumBlocks prefixes; never a helper)? One table per block list.</summary>
        public static bool IsHum(int type)
        {
            Block[] list = Block.list;
            if (list == null || type <= 0 || type >= list.Length) return false;
            bool[] t = humTable;
            if (t == null || t.Length != list.Length)
            {
                t = new bool[list.Length];
                for (int i = 1; i < list.Length; i++)
                {
                    Block b = list[i];
                    if (b == null) continue;
                    string name;
                    try { name = b.GetBlockName(); } catch (Exception) { continue; }
                    t[i] = IsHumName(name);
                }
                humTable = t;
            }
            return t[type];
        }

        /// <summary>Pure but for the settings: a FridgeHumBlocks prefix, never a name with Helper in it.</summary>
        public static bool IsHumName(string name)
        {
            if (string.IsNullOrEmpty(name) || name.IndexOf("Helper", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            foreach (string p in ScConfig.FridgeHumBlocks)
                if (p.Length > 0 && name.StartsWith(p, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>The fridge model at parent hums when a powered plug touches it (any machine that renders).</summary>
        internal static void ShowHum(WorldBase world, Vector3i parent, BlockValue bv, Transform model)
        {
            if (model == null) return;
            bool on = !ScConfig.FridgeHumNeedsPower || ScKitchen.IsPlugged(world, parent, bv);
            ScPoweredLook look = model.GetComponent<ScPoweredLook>();
            if (look == null)
            {
                if (on) return;                                       // humming as the prefab made it: nothing to add
                look = model.gameObject.AddComponent<ScPoweredLook>();
            }
            look.Show(HumSpec, on);
        }

        /// <summary>A plug changed or went (BlockScAppliancePlug, a frame later): every fridge it touches shows its hum again.</summary>
        public static void RefreshHumAround(WorldBase world, Vector3i plug)
        {
            if (!ScConfig.FridgeHumNeedsPower || world == null || GameManager.IsDedicatedServer) return;
            var done = new HashSet<Vector3i>();
            foreach (Vector3i d in new[] { Vector3i.right, Vector3i.left, Vector3i.up, Vector3i.down, Vector3i.forward, Vector3i.back })
            {
                Vector3i n = plug + d;
                if (world.GetChunkFromWorldPos(n) == null) continue;
                BlockValue bv = world.GetBlock(n);
                if (bv.ischild && bv.Block != null && bv.Block.multiBlockPos != null)
                {
                    n = bv.Block.multiBlockPos.GetParentPos(n, bv);
                    bv = world.GetBlock(n);
                }
                if (bv.ischild || !IsHum(bv.type) || !done.Add(n)) continue;
                Chunk ch = world.GetChunkFromWorldPos(n) as Chunk;
                BlockEntityData bed = ch != null ? ch.GetBlockEntity(n) : null;
                if (bed != null && bed.bHasTransform && bed.transform != null) ShowHum(world, n, bv, bed.transform);
            }
        }

        /// <summary>K4. Every block model's activation runs Block's own method (the composite fridges call it as base).</summary>
        [HarmonyPatch]
        public static class Patch_FridgeHum
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bound(ModelTarget, "Block.OnBlockEntityTransformAfterActivated"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return ModelTarget(); }

            [HarmonyPostfix]
            public static void Postfix(WorldBase _world, Vector3i _blockPos, BlockValue _blockValue, BlockEntityData _ebcd)
            {
                try
                {
                    if (!ScConfig.FridgeHumNeedsPower || _blockValue.ischild || !IsHum(_blockValue.type) || GameManager.IsDedicatedServer) return;
                    if (_ebcd != null && _ebcd.transform != null) ShowHum(_world, _blockPos, _blockValue, _ebcd.transform);
                }
                catch (Exception e)
                {
                    ScLog.Once("kitchen-fridge-hum", e);
                }
            }
        }

        // ------------------------------------------------------------------ K5: the repair command (decision 68) ----

        /// <summary>K5a. A plain vanilla stove (gas ranges, the open electric stoves, the empty wall ovens) has the radial.</summary>
        [HarmonyPatch(typeof(Block), nameof(Block.HasBlockActivationCommands))]
        public static class Patch_RepairHas
        {
            [HarmonyPostfix]
            public static void Postfix(BlockValue _blockValue, ref bool __result)
            {
                try
                {
                    if (!__result && ScStoveRepair.IsRepairable(_blockValue)) __result = true;
                }
                catch (Exception e) { ScLog.Once("kitchen-repair-has", e); }
            }
        }

        /// <summary>K5b. Info and the repair on a plain stove (a tap runs the first: Info).</summary>
        [HarmonyPatch(typeof(Block), nameof(Block.GetBlockActivationCommands))]
        public static class Patch_RepairCommands
        {
            [HarmonyPostfix]
            public static void Postfix(WorldBase _world, BlockValue _blockValue, Vector3i _blockPos, EntityAlive _entityFocusing, ref BlockActivationCommand[] __result)
            {
                try
                {
                    if (!ScStoveRepair.IsRepairable(_blockValue)) return;
                    // ours first (the wells' rule): a tap runs the first entry, and Check is the harmless one
                    __result = ScFacilities.Append(ScStoveRepair.Commands(_world, _blockPos, _blockValue, _entityFocusing, true), __result);
                }
                catch (Exception e) { ScLog.Once("kitchen-repair-cmds", e); }
            }
        }

        /// <summary>K5c. A repair command picked on a plain stove.</summary>
        [HarmonyPatch(typeof(Block), nameof(Block.OnBlockActivated), new[] { typeof(string), typeof(WorldBase), typeof(Vector3i), typeof(BlockValue), typeof(EntityPlayerLocal) })]
        public static class Patch_RepairActivated
        {
            [HarmonyPrefix]
            public static bool Prefix(string _commandName, WorldBase _world, Vector3i _blockPos, BlockValue _blockValue, EntityPlayerLocal _player, ref bool __result)
            {
                try
                {
                    if (!ScStoveRepair.IsCommand(_commandName) || !ScStoveRepair.IsRepairable(_blockValue)) return true;
                    ScStoveRepair.Handle(_commandName, _world, _blockPos, _blockValue, _player);
                    __result = true;
                    return false;
                }
                catch (Exception e) { ScLog.Once("kitchen-repair-activated", e); return true; }
            }
        }

        /// <summary>K5d. A plain stove's prompt (vanilla has none for decor).</summary>
        [HarmonyPatch(typeof(Block), nameof(Block.GetActivationText))]
        public static class Patch_RepairText
        {
            [HarmonyPostfix]
            public static void Postfix(BlockValue _blockValue, ref string __result)
            {
                try
                {
                    if (__result != null || !ScStoveRepair.IsRepairable(_blockValue)) return;
                    __result = ScStoveRepair.PromptText(_blockValue);
                }
                catch (Exception e) { ScLog.Once("kitchen-repair-text", e); }
            }
        }

        /// <summary>K5e. A loot or storage stove (a composite): the repair behind its own Search and Take.</summary>
        [HarmonyPatch]
        public static class Patch_RepairCompositeCommands
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bound(CompositeCommandsTarget, "BlockCompositeTileEntity.GetBlockActivationCommands"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return CompositeCommandsTarget(); }

            [HarmonyPostfix]
            public static void Postfix(WorldBase __0, BlockValue __1, Vector3i __2, EntityAlive __3, ref BlockActivationCommand[] __result)
            {
                try
                {
                    BlockValue bv = __1;
                    Vector3i pos = ScFacilities.ParentOf(__0, __2, ref bv);
                    if (!ScStoveRepair.IsRepairable(bv)) return;
                    // a new array: the block keeps its own and hands it out on every call
                    __result = ScFacilities.Append(__result, ScStoveRepair.Commands(__0, pos, bv, __3, false));
                }
                catch (Exception e) { ScLog.Once("kitchen-repair-composite-cmds", e); }
            }
        }

        /// <summary>K5f. A repair command picked on a composite stove.</summary>
        [HarmonyPatch]
        public static class Patch_RepairCompositeActivated
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bound(CompositeActivatedTarget, "BlockCompositeTileEntity.OnBlockActivated(string)"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return CompositeActivatedTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(string __0, WorldBase __1, Vector3i __2, BlockValue __3, EntityPlayerLocal __4, ref bool __result)
            {
                try
                {
                    if (!ScStoveRepair.IsCommand(__0)) return true;
                    BlockValue bv = __3;
                    Vector3i pos = ScFacilities.ParentOf(__1, __2, ref bv);
                    if (!ScStoveRepair.IsRepairable(bv)) return true;
                    ScStoveRepair.Handle(__0, __1, pos, bv, __4);
                    __result = true;
                    return false;
                }
                catch (Exception e) { ScLog.Once("kitchen-repair-composite-activated", e); return true; }
            }
        }

        // ------------------------------------------------------------------ K6, K7: members find the stoves ----

        private static FieldInfo stationPos, stationArea;

        private static bool StationFields()
        {
            if (stationPos != null && stationArea != null) return true;
            Type st = T("SdcsStations+Station");
            if (st == null) return false;
            stationPos = st.GetField("Pos", BindingFlags.Public | BindingFlags.Instance);
            stationArea = st.GetField("Area", BindingFlags.Public | BindingFlags.Instance);
            return stationPos != null && stationArea != null;
        }

        /// <summary>The recipes' area an SC stove stands for (its CraftingAreaRecipes: campfire).</summary>
        public const string StoveArea = "campfire";

        /// <summary>K6.</summary>
        [HarmonyPatch]
        public static class Patch_AreaOf
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bound(AreaOfTarget, "SdcsStations.AreaOf(World, Vector3i)"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return AreaOfTarget(); }

            [HarmonyPostfix]
            public static void Postfix(World __0, Vector3i __1, ref string __result)
            {
                try
                {
                    BlockValue bv;
                    if (StoveAt(__0, __1, out bv) == null) return;
                    if (__result != StoveArea) Count("k6-stove-as-campfire");
                    __result = StoveArea;
                }
                catch (Exception e) { ScLog.Once("kitchen-areaof", e); }
            }
        }

        /// <summary>K7. Both overloads: every SC stove in the list reads as a campfire, and an electric one with no power goes.</summary>
        [HarmonyPatch]
        public static class Patch_InReach
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bound(InReachTarget, "SdcsStations.InReach(...)") && StationFields(); }

            [HarmonyTargetMethods]
            public static IEnumerable<MethodBase> TargetMethods()
            {
                MethodBase a = InReachTarget(), b = InReachSkipsTarget();
                if (a != null) yield return a;
                if (b != null) yield return b;
            }

            [HarmonyPostfix]
            public static void Postfix(World __0, object __result)
            {
                try
                {
                    IList list = __result as IList;
                    if (list == null || list.Count == 0 || __0 == null) return;
                    for (int i = list.Count - 1; i >= 0; i--)
                    {
                        object st = list[i];
                        if (st == null) continue;
                        Vector3i pos = (Vector3i)stationPos.GetValue(st);
                        BlockValue bv;
                        BlockScStove stove = StoveAt(__0, pos, out bv);
                        if (stove == null) continue;
                        if (stove.UsesPower && !ScKitchen.IsPlugged(__0, pos, bv))
                        {
                            list.RemoveAt(i);
                            Count("k7-unpowered-skipped");
                            continue;
                        }
                        if (!string.Equals(stationArea.GetValue(st) as string, StoveArea, StringComparison.Ordinal))
                        {
                            stationArea.SetValue(st, StoveArea);
                            list[i] = st;                               // the boxed copy back: Station is a struct
                        }
                        Count("k7-stove-listed");
                    }
                }
                catch (Exception e) { ScLog.Once("kitchen-inreach", e); }
            }
        }

        // ------------------------------------------------------------------ K8, K9: a member's cooking time ----

        private static FieldInfo orderRecipe, orderSeconds, orderAtStation;

        private static bool OrderFields()
        {
            if (orderRecipe != null && orderSeconds != null && orderAtStation != null) return true;
            Type o = T("SdcsCraftJob+Order");
            if (o == null) return false;
            orderRecipe = o.GetField("Recipe", BindingFlags.Public | BindingFlags.Instance);
            orderSeconds = o.GetField("Seconds", BindingFlags.Public | BindingFlags.Instance);
            orderAtStation = o.GetField("AtStation", BindingFlags.Public | BindingFlags.Instance);
            return orderRecipe != null && orderSeconds != null && orderAtStation != null;
        }

        /// <summary>One queue slot before QueueIn ran: what was there (an item afterwards that matches none of these is new).</summary>
        public struct QueueSnap
        {
            public Recipe Recipe;
            public int Starter;
            public float OneTime;
        }

        /// <summary>The time factor for a member's craft of a recipe at a station (the community in scope: hers).</summary>
        internal static float MemberFactor(Member m, string recipeName, BlockValue station)
        {
            int kitchen = ScKitchen.KitchenPercent(ScKitchen.LevelOf(station), ScConfig.KitchenSpeed);
            float cook = ScKitchen.CookPercentOf(m, recipeName);
            return ScKitchen.Factor(kitchen, cook, ScConfig.CookSpeedMaxCut);
        }

        /// <summary>
        /// Pure: which of the queue's items are new since the snapshot - hers (starter), with a recipe and a count, and matching no
        /// slot of the snapshot by recipe, starter and one-item time (so an item moved to another slot is not new).
        /// </summary>
        public static List<int> NewItems(IList<QueueSnap> before, IList<QueueSnap> after, IList<int> multipliers, int starter)
        {
            var o = new List<int>();
            var used = new bool[before != null ? before.Count : 0];
            for (int i = 0; i < after.Count; i++)
            {
                QueueSnap a = after[i];
                if (a.Recipe == null || a.Starter != starter || multipliers[i] <= 0) continue;
                bool old = false;
                for (int j = 0; j < used.Length; j++)
                {
                    if (used[j]) continue;
                    QueueSnap b = before[j];
                    if (ReferenceEquals(b.Recipe, a.Recipe) && b.Starter == a.Starter && Math.Abs(b.OneTime - a.OneTime) < 0.0001f) { used[j] = true; old = true; break; }
                }
                if (!old) o.Add(i);
            }
            return o;
        }

        private static List<QueueSnap> Snap(RecipeQueueItem[] q, List<int> mult)
        {
            var o = new List<QueueSnap>();
            if (q == null) return o;
            for (int i = 0; i < q.Length; i++)
            {
                RecipeQueueItem it = q[i];
                o.Add(it == null || it.Multiplier <= 0 ? new QueueSnap { Starter = -1 } : new QueueSnap { Recipe = it.Recipe, Starter = it.StartingEntityId, OneTime = it.OneItemCraftTime });
                if (mult != null) mult.Add(it != null ? it.Multiplier : 0);
            }
            return o;
        }

        /// <summary>K8.</summary>
        [HarmonyPatch]
        public static class Patch_QueueIn
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bound(QueueInTarget, "SdcsStationCraft.QueueIn(EntityAlive, Order, TileEntityWorkstation, Vector3)"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return QueueInTarget(); }

            [HarmonyPrefix]
            public static void Prefix(EntityAlive __0, TileEntityWorkstation __2, out List<QueueSnap> __state)
            {
                __state = null;
                try
                {
                    if (__0 == null || __2 == null || ScRegistry.GetMember(__0.entityId) == null) return;
                    __state = Snap(__2.Queue, null);
                }
                catch (Exception e) { ScLog.Once("kitchen-queuein-pre", e); }
            }

            [HarmonyPostfix]
            public static void Postfix(EntityAlive __0, TileEntityWorkstation __2, bool __result, List<QueueSnap> __state)
            {
                if (!__result || __state == null) return;
                try
                {
                    Member m = ScRegistry.GetMember(__0.entityId);
                    RecipeQueueItem[] q = __2.Queue;
                    if (m == null || q == null) return;
                    World w = GameManager.Instance != null ? GameManager.Instance.World : null;
                    BlockValue station = w != null ? w.GetBlock(__2.ToWorldPos()) : BlockValue.Air;
                    var mult = new List<int>();
                    List<QueueSnap> now = Snap(q, mult);
                    foreach (int i in NewItems(__state, now, mult, __0.entityId))
                    {
                        RecipeQueueItem it = q[i];
                        float f;
                        using (ScRegistry.Use(m)) f = MemberFactor(m, it.Recipe.GetName(), station);
                        if (f >= 0.9999f) continue;
                        if (it.OneItemCraftTime > 0f) it.OneItemCraftTime *= f;
                        if (it.CraftingTimeLeft > 0f) it.CraftingTimeLeft *= f;
                        Count(station.Block is BlockScStove ? "k8-member-at-stove" : "k8-cook-at-station");
                    }
                }
                catch (Exception e) { ScLog.Once("kitchen-queuein", e); }
            }
        }

        private sealed class Written { public float Seconds = -1f; }
        private static readonly ConditionalWeakTable<object, Written> written = new ConditionalWeakTable<object, Written>();

        /// <summary>K9. Backpack cooking: the cook's part on the item she starts (never twice on one item).</summary>
        [HarmonyPatch]
        public static class Patch_BeginItem
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bound(BeginItemTarget, "UAITaskCraftSdcs.BeginItem(Context, EntityAlive, Order)") && OrderFields(); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return BeginItemTarget(); }

            [HarmonyPostfix]
            public static void Postfix(EntityAlive __1, object __2, bool __result)
            {
                if (!__result || __1 == null || __2 == null) return;
                try
                {
                    if ((bool)orderAtStation.GetValue(__2)) return;             // at a station the queue keeps the time (K8)
                    Member m = ScRegistry.GetMember(__1.entityId);
                    Recipe r = orderRecipe.GetValue(__2) as Recipe;
                    if (m == null || r == null) return;
                    float secs = (float)orderSeconds.GetValue(__2);
                    Written w = written.GetOrCreateValue(__2);
                    if (secs <= 0f || Math.Abs(secs - w.Seconds) < 0.0001f) return;   // already this item's (scaled) time
                    float f;
                    using (ScRegistry.Use(m)) f = ScKitchen.Factor(0f, ScKitchen.CookPercentOf(m, r.GetName()), ScConfig.CookSpeedMaxCut);
                    if (f >= 0.9999f) return;
                    float scaled = secs * f;
                    orderSeconds.SetValue(__2, scaled);
                    w.Seconds = scaled;
                    Count("k9-cook-backpack");
                }
                catch (Exception e) { ScLog.Once("kitchen-beginitem", e); }
            }
        }

        // ------------------------------------------------------------------ K10: gas for a member's stove ----

        private static FieldInfo fuelList;

        private static List<string> FuelList()
        {
            if (fuelList == null) fuelList = AccessTools.Field(typeof(AvatarSdcsNpcController), "sdcsCraftStationFuel");
            return fuelList != null ? fuelList.GetValue(null) as List<string> : null;
        }

        /// <summary>K10. 0-XNPCCore fetches fuel (from her bag and the base's crates) by its station fuel list: the stove's own for this call.</summary>
        [HarmonyPatch]
        public static class Patch_AddFuel
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bound(AddFuelTarget, "SdcsStationCraft.AddFuel(...)"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return AddFuelTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(TileEntityWorkstation __2, ref int __result, out List<string> __state)
            {
                __state = null;
                try
                {
                    World w = GameManager.Instance != null ? GameManager.Instance.World : null;
                    BlockValue bv;
                    BlockScStove st = __2 != null && w != null ? StoveAt(w, __2.ToWorldPos(), out bv) : null;
                    if (st == null || !st.UsesGas) return true;
                    List<string> list = FuelList();
                    if (list == null)
                    {
                        // fail closed: never wood into a gas stove
                        __result = 0;
                        Count("k10-no-fuel-list");
                        return false;
                    }
                    __state = new List<string>(list);
                    list.Clear();
                    list.AddRange(st.Fuel);
                    Count("k10-gas-fuel");
                    return true;
                }
                catch (Exception e)
                {
                    ScLog.Once("kitchen-addfuel", e);
                    return true;
                }
            }

            [HarmonyFinalizer]
            public static void Finalizer(List<string> __state)
            {
                if (__state == null) return;
                try
                {
                    List<string> list = FuelList();
                    if (list == null) return;
                    list.Clear();
                    list.AddRange(__state);
                }
                catch (Exception e) { ScLog.Once("kitchen-addfuel-restore", e); }
            }
        }
    }
}
