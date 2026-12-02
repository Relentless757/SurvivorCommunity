using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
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
    ///   K1 TileEntityWorkstation.UpdateTick(World)              prefix   an SC electric stove with no powered plug touching it: vanilla's
    ///                                                                    tick is skipped - no time passes for its queue (lastTickTime
    ///                                                                    now), no heat, the light off, no packet every tick (review fix
    ///                                                                    minor 2: one on the change, the chunk saved at most once a
    ///                                                                    minute); while the power is not known yet (the plug's chunk not
    ///                                                                    loaded, the power graph not stepped since the load) nothing at
    ///                                                                    all, the time kept until it is known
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
    ///                                                                    (review fix M1: its getter makes the list on first use), and
    ///                                                                    the seconds she weighs are in cans of StoveGasSecondsPerCan
    ///   K11 UAITaskCraftSdcs.Update(context)                     prefix   review fix minor 3: a member whose station order is at an
    ///                                                                    SC electric stove that has had no power for GiveUpSeconds gives
    ///                                                                    it up (ScWork.DropJob: what it held goes back)
    ///   K12 TileEntityWorkstation.GetFuelTime(ItemStack),        postfix  an SC gas stove's own fuel burns StoveGasSecondsPerCan seconds a
    ///       getTotalFuelSeconds()                                         can (0: vanilla's FuelValue), so the window's burn time and
    ///                                                                    every fuel sum follow it; any other workstation is vanilla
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
            giveUp.Clear();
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

        public static MethodBase CraftUpdateTarget()
        {
            Type t = T("UAI.UAITaskCraftSdcs");
            return t != null ? AccessTools.DeclaredMethod(t, "Update", new[] { typeof(UAI.Context) }) : null;
        }

        public static MethodBase FuelTimeTarget() { return AccessTools.DeclaredMethod(typeof(TileEntityWorkstation), "GetFuelTime", new[] { typeof(ItemStack) }); }

        public static MethodBase TotalFuelTarget() { return AccessTools.DeclaredMethod(typeof(TileEntityWorkstation), "getTotalFuelSeconds", Type.EmptyTypes); }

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

        /// <summary>A Prepare's field lookup on 0-XNPCCore's types (review nit): a miss is one warning, like Bound's, and an inert patch.</summary>
        private static bool Fields(Func<bool> look, string label)
        {
            try
            {
                if (look()) return true;
                ScLog.Once("kitchen-fields-" + label, "kitchen: " + label + " not found - that SurvivorCommunity patch is off (0-XNPCCore update?)");
            }
            catch (Exception e)
            {
                ScLog.Once("kitchen-fields-" + label, e);
            }
            return false;
        }

        // ------------------------------------------------------------------ K1, K2: power, the gas going out, the lit state ----

        private sealed class IdleSince { public float At = -1f; }
        private static readonly ConditionalWeakTable<TileEntityWorkstation, IdleSince> idle = new ConditionalWeakTable<TileEntityWorkstation, IdleSince>();

        /// <summary>What K1 does with an electric stove's tick: vanilla's (powered), nothing (power not known yet) or wait (no power).</summary>
        public enum TickGate { Run, Hold, Wait }

        /// <summary>
        /// Pure (review fix minor 2): plugged is ScKitchen.Plugged (1 a powered plug touches it, 0 none, -1 a neighbor's chunk not
        /// loaded); powerTicked is false until the power graph has stepped since the load (until then every plug reads unpowered).
        /// Not known: Hold - the time since the last tick stays banked and is decided once it is known (used when powered, dropped
        /// when not). Known without power: Wait.
        /// </summary>
        public static TickGate GateFor(int plugged, bool powerTicked)
        {
            if (!powerTicked || plugged < 0) return TickGate.Hold;
            return plugged > 0 ? TickGate.Run : TickGate.Wait;
        }

        /// <summary>A stove waiting for power has its chunk marked for the save at most this often (no packet): the saved clock stays recent.</summary>
        public const float UnpoweredSaveSeconds = 60f;

        /// <summary>What a tick of a stove waiting for power saves: nothing, its state once (setModified: chunk and packet), or the chunk only.</summary>
        public enum WaitSave { None, Send, Mark }

        /// <summary>
        /// Pure (review fix minor 2 and the re-check's idle stove): wasRunning - it ran (powered) at its last tick in this session,
        /// so this is the change to no power: sent once, queue or not. Otherwise only a stove with a recipe queued saves: once as it
        /// starts waiting (its chunk just loaded, or the power just became known), then the chunk only, at most every
        /// <paramref name="every"/> seconds. An idle stove waiting for power saves nothing.
        /// </summary>
        public static WaitSave WaitSaveFor(bool wasRunning, bool firstWait, bool queued, float now, float savedAt, float every)
        {
            if (wasRunning) return WaitSave.Send;
            if (!queued) return WaitSave.None;
            if (firstWait) return WaitSave.Send;
            return now - savedAt >= every || now < savedAt ? WaitSave.Mark : WaitSave.None;
        }

        /// <summary>Seen: this stove's gate has been read at least once since its tile entity was made (a chunk load makes a new one).</summary>
        private sealed class PowerGate { public TickGate Last = TickGate.Run; public bool Seen; public float SavedAt = -1f; }
        private static readonly ConditionalWeakTable<TileEntityWorkstation, PowerGate> gates = new ConditionalWeakTable<TileEntityWorkstation, PowerGate>();

        /// <summary>K1.</summary>
        [HarmonyPatch]
        public static class Patch_StoveTick
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bound(TickTarget, "TileEntityWorkstation.UpdateTick(World)"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return TickTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(TileEntityWorkstation __instance, World world, out bool __state)
            {
                __state = false;
                try
                {
                    if (world == null) return true;
                    BlockValue bv;
                    Vector3i pos = __instance.ToWorldPos();
                    BlockScStove st = StoveAt(world, pos, out bv);
                    if (st == null) return true;
                    __state = st.UsesGas;
                    if (st.UsesGas) return true;
                    TickGate g = GateFor(ScKitchen.Plugged(world, pos, bv), ScFacilityKinds.PowerTicked());
                    PowerGate pg = gates.GetOrCreateValue(__instance);
                    TickGate was = pg.Last;
                    bool seen = pg.Seen;
                    pg.Last = g;
                    pg.Seen = true;
                    if (g == TickGate.Run) return true;                         // powered: vanilla's tick, with any time banked while unknown
                    if (g == TickGate.Hold)
                    {
                        // not known yet: nothing changes (the light, the queue, the clock) until it is
                        if (was != TickGate.Hold) Count("k1-power-unknown");
                        return false;
                    }
                    // no power: the time since the last tick is dropped (the queue waits, nothing banks), no heat, the light off, and
                    // vanilla's packet every tick with a recipe queued is not sent - once on the change, then the chunk is only marked
                    // (WaitSaveFor; an idle stove saves nothing after the change)
                    __instance.lastTickTime = GameTimer.Instance.ticks;
                    __instance.UpdateLightState(world, bv);
                    float now = Time.time;
                    bool queued = __instance.hasRecipeInQueue();
                    WaitSave save = WaitSaveFor(seen && was == TickGate.Run, was != TickGate.Wait, queued, now, pg.SavedAt, UnpoweredSaveSeconds);
                    if (save == WaitSave.Send)
                    {
                        __instance.setModified();
                        pg.SavedAt = now;
                    }
                    else if (save == WaitSave.Mark)
                    {
                        __instance.SetChunkModified();
                        pg.SavedAt = now;
                    }
                    if (queued) Count("k1-unpowered-wait");
                    return false;
                }
                catch (Exception e)
                {
                    ScLog.Once("kitchen-tick", e);
                    return true;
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
            public static bool Prepare() { return Bound(InReachTarget, "SdcsStations.InReach(...)") && Fields(StationFields, "SdcsStations+Station's Pos and Area"); }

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
            public static bool Prepare() { return Bound(BeginItemTarget, "UAITaskCraftSdcs.BeginItem(Context, EntityAlive, Order)") && Fields(OrderFields, "SdcsCraftJob+Order's Recipe, Seconds and AtStation"); }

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
        private static MethodInfo fuelGetter;

        /// <summary>0-XNPCCore's getter of its station fuel list (AvatarSdcsNpcController.CraftStationFuel, static), null when gone.</summary>
        public static MethodInfo FuelGetter()
        {
            if (fuelGetter == null) fuelGetter = AccessTools.PropertyGetter(typeof(AvatarSdcsNpcController), "CraftStationFuel");
            return fuelGetter;
        }

        /// <summary>0-XNPCCore's station fuel list field (made by the getter on first use), null when gone.</summary>
        public static FieldInfo FuelField()
        {
            if (fuelList == null) fuelList = AccessTools.Field(typeof(AvatarSdcsNpcController), "sdcsCraftStationFuel");
            return fuelList;
        }

        private static List<string> FuelList()
        {
            FieldInfo f = FuelField();
            MethodInfo g = FuelGetter();
            return ResolveFuelList(f != null ? (Func<object>)(() => f.GetValue(null)) : null,
                                   g != null && g.IsStatic ? (Func<object>)(() => g.Invoke(null, null)) : null);
        }

        /// <summary>
        /// Pure but for the two readers (review fix M1): the list AddFuel will read. The field is made lazily, only by its getter,
        /// whose one caller is AddFuel - so on the session's first call the field is still null and the getter is called here to
        /// make it. The getter must hand out the same list twice (it keeps it): a swap on a list it does not keep would never reach
        /// AddFuel, so that is a miss (null: fail closed) as much as a missing field and getter are.
        /// </summary>
        public static List<string> ResolveFuelList(Func<object> readField, Func<object> callGetter)
        {
            List<string> l = readField != null ? readField() as List<string> : null;
            if (l != null || callGetter == null) return l;
            List<string> made = callGetter() as List<string>;
            if (made == null) return null;
            return ReferenceEquals(callGetter() as List<string>, made) ? made : null;
        }

        /// <summary>
        /// Pure: the factor K10 puts on the seconds a member weighs at a gas stove (her crafting left, the stove's burn time left),
        /// so that 0-XNPCCore - which counts its fuel units at the item's own FuelValue (vanilla) seconds - asks for cans of
        /// StoveGasSecondsPerCan seconds: vanilla / setting (1 when either is not above 0).
        /// </summary>
        public static float FetchScale(float vanillaSeconds, int secondsPerCan)
        {
            return secondsPerCan > 0 && vanillaSeconds > 0f ? vanillaSeconds / secondsPerCan : 1f;
        }

        /// <summary>Pure: the cans a craft needs at StoveGasSecondsPerCan (the overfetch check's yardstick); -1 when the setting is 0.</summary>
        public static int CansNeeded(float craftLeft, float burnLeft, int secondsPerCan)
        {
            if (secondsPerCan <= 0) return -1;
            float s = craftLeft - burnLeft;
            return s <= 0f ? 0 : (int)Math.Ceiling(s / secondsPerCan - 0.0001f);
        }

        /// <summary>The stove's own fuel items in a tile entity's fuel slots (the overfetch check).</summary>
        private static int StoveFuelCount(TileEntityWorkstation te, BlockScStove st)
        {
            ItemStack[] fuel = te != null ? te.fuel : null;
            int n = 0;
            if (fuel == null) return 0;
            for (int i = 0; i < fuel.Length; i++)
                if (fuel[i] != null && !fuel[i].IsEmpty() && st.AllowsFuel(fuel[i].itemValue)) n += fuel[i].count;
            return n;
        }

        /// <summary>K10's state from the prefix to the finalizer.</summary>
        public sealed class FuelSwap
        {
            public List<string> Was;
            public BlockScStove Stove;
            public TileEntityWorkstation Te;
            public int Before, Needed = -1;
        }

        /// <summary>
        /// K10. 0-XNPCCore fetches fuel (from her bag and the base's crates) by its station fuel list: the stove's own for this call.
        /// The seconds she weighs are scaled (FetchScale), so she fetches cans of StoveGasSecondsPerCan; the finalizer counts what
        /// she put in and warns once when it is well above what was needed (0-XNPCCore not counting the way FetchScale expects).
        /// </summary>
        [HarmonyPatch]
        public static class Patch_AddFuel
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bound(AddFuelTarget, "SdcsStationCraft.AddFuel(...)"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return AddFuelTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(TileEntityWorkstation __2, ref float __4, ref float __5, ref int __result, out FuelSwap __state)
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
                    __state = new FuelSwap { Was = new List<string>(list), Stove = st, Te = __2, Before = StoveFuelCount(__2, st) };
                    list.Clear();
                    list.AddRange(st.Fuel);
                    Count("k10-gas-fuel");
                    int per = ScConfig.StoveGasSecondsPerCan;
                    if (per > 0)
                    {
                        ItemValue first = ItemClass.GetItem(st.FirstFuel, true);
                        float k = FetchScale(first != null && !first.IsEmpty() ? ItemClass.GetFuelValue(first) : 0f, per);
                        __state.Needed = CansNeeded(__4, __5, per);
                        if (Math.Abs(k - 1f) > 0.0001f)
                        {
                            __4 *= k;
                            __5 *= k;
                            Count("k10-gas-seconds-scaled");
                        }
                    }
                    return true;
                }
                catch (Exception e)
                {
                    ScLog.Once("kitchen-addfuel", e);
                    return true;
                }
            }

            [HarmonyFinalizer]
            public static void Finalizer(FuelSwap __state)
            {
                if (__state == null) return;
                try
                {
                    List<string> list = FuelList();
                    if (list != null)
                    {
                        list.Clear();
                        list.AddRange(__state.Was);
                    }
                    int added = StoveFuelCount(__state.Te, __state.Stove) - __state.Before;
                    if (added <= 0) return;
                    Count("k10-gas-cans-put-in");
                    if (__state.Needed >= 0 && added > __state.Needed + 1)
                    {
                        Count("k10-gas-overfetch");
                        ScLog.Once("kitchen-gas-overfetch", "kitchen: a member put " + added + " gas can(s) into a stove where about " + __state.Needed
                                   + " were needed at StoveGasSecondsPerCan " + ScConfig.StoveGasSecondsPerCan + " - 0-XNPCCore may count its fuel another way now");
                    }
                }
                catch (Exception e) { ScLog.Once("kitchen-addfuel-restore", e); }
            }
        }

        // ------------------------------------------------------------------ K11: giving up on a stove without power ----

        /// <summary>A member's station order at an SC electric stove with no power for this long (seconds, known unpowered) is given up.</summary>
        public const float GiveUpSeconds = 10f;

        /// <summary>How often K11 looks (seconds a member).</summary>
        public const float GiveUpCheckSeconds = 1f;

        /// <summary>
        /// Pure (review fix minor 3): one look at her station. power: 1 the order's station works as far as power goes (powered, a
        /// gas stove, not an SC stove, no station order), 0 an SC electric stove known to have no power, -1 not known (hold: the
        /// clock neither starts nor runs out). since: when the power was first seen gone (-1 not). True: give it up now.
        /// </summary>
        public static bool GiveUpStep(int power, ref float since, float now, float grace)
        {
            if (power > 0) { since = -1f; return false; }
            if (power < 0) return false;
            if (since < 0f || now < since) { since = now; return false; }
            return now - since >= grace;
        }

        private sealed class GiveUpClock { public float NextAt; public float Since = -1f; }
        private static readonly Dictionary<int, GiveUpClock> giveUp = new Dictionary<int, GiveUpClock>();

        /// <summary>
        /// Her station order's power, as GiveUpStep reads it (0-XNPCCore's order types used directly: a missing member is a caught
        /// exception). atStation: false when she has no station order (then only the order is read).
        /// </summary>
        private static int OrderPower(World world, EntityAlive self, out bool atStation)
        {
            SdcsCraftJob.Order o = SdcsCraftJob.Get(self.entityId);
            atStation = o != null && o.AtStation;
            if (!atStation) return 1;
            Vector3i p = o.Station;
            BlockValue bv = world.GetBlock(p);
            p = ScFacilities.ParentOf(world, p, ref bv);
            BlockScStove st = bv.ischild ? null : bv.Block as BlockScStove;
            if (st == null || !st.UsesPower) return 1;
            TickGate g = GateFor(ScKitchen.Plugged(world, p, bv), ScFacilityKinds.PowerTicked());
            return g == TickGate.Run ? 1 : g == TickGate.Wait ? 0 : -1;
        }

        /// <summary>K11. Before her crafting task's tick: a station order at a stove that lost its power is dropped, and the task's own lost-order path ends it.</summary>
        [HarmonyPatch]
        public static class Patch_GiveUpUnpowered
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bound(CraftUpdateTarget, "UAITaskCraftSdcs.Update(Context)"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return CraftUpdateTarget(); }

            [HarmonyPrefix]
            public static void Prefix(UAI.Context __0)
            {
                try
                {
                    EntityAlive self = __0 != null ? __0.Self : null;
                    if (self == null || !IsServer) return;
                    float now = Time.time;
                    GiveUpClock g;
                    if (giveUp.TryGetValue(self.entityId, out g) && now < g.NextAt) return;
                    World world = GameManager.Instance != null ? GameManager.Instance.World : null;
                    if (world == null) return;
                    bool atStation;
                    int power = OrderPower(world, self, out atStation);
                    if (!atStation)
                    {
                        giveUp.Remove(self.entityId);                   // no station order: nothing to look at until she has one
                        return;
                    }
                    // a station order: looked at once a second, powered or not (powered resets the clock: Since -1)
                    if (g == null) giveUp[self.entityId] = g = new GiveUpClock();
                    g.NextAt = now + GiveUpCheckSeconds;
                    if (!GiveUpStep(power, ref g.Since, now, GiveUpSeconds)) return;
                    giveUp.Remove(self.entityId);
                    ScWork.DropJob(self, "her stove has had no power for " + GiveUpSeconds.ToString(CultureInfo.InvariantCulture) + " s");
                    Count("k11-unpowered-gave-up");
                }
                catch (Exception e) { ScLog.Once("kitchen-giveup", e); }
            }
        }

        // ------------------------------------------------------------------ K12: how long a gas can burns in a stove ----

        /// <summary>
        /// Pure: how long one unit of a fuel burns in an SC gas stove - StoveGasSecondsPerCan for the stove's own fuel (0: the
        /// item's vanilla FuelValue), the vanilla value for anything else.
        /// </summary>
        public static float GasUnitSeconds(bool stoveFuel, float vanillaSeconds, int secondsPerCan)
        {
            return stoveFuel && secondsPerCan > 0 ? secondsPerCan : vanillaSeconds;
        }

        /// <summary>The SC gas stove a workstation tile entity belongs to (its own block, read from its chunk), null for any other.</summary>
        private static BlockScStove GasStoveOf(TileEntityWorkstation te)
        {
            if (te == null || te.chunk == null) return null;
            BlockValue bv = te.blockValue;
            BlockScStove st = bv.ischild ? null : bv.Block as BlockScStove;
            return st != null && st.UsesGas ? st : null;
        }

        /// <summary>K12a. The unit HandleFuel takes next: its seconds.</summary>
        [HarmonyPatch]
        public static class Patch_GasUnit
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bound(FuelTimeTarget, "TileEntityWorkstation.GetFuelTime(ItemStack)"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return FuelTimeTarget(); }

            [HarmonyPostfix]
            public static void Postfix(TileEntityWorkstation __instance, ItemStack __0, ref float __result)
            {
                try
                {
                    int per = ScConfig.StoveGasSecondsPerCan;
                    if (per <= 0 || __0 == null || __0.itemValue.type == 0) return;
                    BlockScStove st = GasStoveOf(__instance);
                    if (st == null) return;
                    __result = GasUnitSeconds(st.AllowsFuel(__0.itemValue), __result, per);
                }
                catch (Exception e) { ScLog.Once("kitchen-gas-unit", e); }
            }
        }

        /// <summary>K12b. The seconds the fuel slots hold (BurnTotalTimeLeft: the window's burn time, the tick's, 0-XNPCCore's).</summary>
        [HarmonyPatch]
        public static class Patch_GasTotal
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bound(TotalFuelTarget, "TileEntityWorkstation.getTotalFuelSeconds()"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return TotalFuelTarget(); }

            [HarmonyPostfix]
            public static void Postfix(TileEntityWorkstation __instance, ref float __result)
            {
                try
                {
                    int per = ScConfig.StoveGasSecondsPerCan;
                    if (per <= 0) return;
                    BlockScStove st = GasStoveOf(__instance);
                    ItemStack[] fuel = st != null ? __instance.fuel : null;
                    if (fuel == null) return;
                    float n = 0f;
                    for (int i = 0; i < fuel.Length; i++)
                    {
                        ItemStack s = fuel[i];
                        if (s == null || s.IsEmpty()) continue;
                        n += GasUnitSeconds(st.AllowsFuel(s.itemValue), ItemClass.GetFuelValue(s.itemValue), per) * s.count;
                    }
                    __result = n;
                }
                catch (Exception e) { ScLog.Once("kitchen-gas-total", e); }
            }
        }
    }
}
