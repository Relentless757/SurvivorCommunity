using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round RC1 (2026-12-04, the user's decision 1, "Route A"): a loaded runner clears her site POI with 0-XNPCCore's own
    /// "Clear this building" run (SdcsPoiClearOrder.Write), as her own anchor. 0-XNPCCore's run is a follower's order: it
    /// needs the Leader cvar (HiredByCvar) and a leader body (LeaderEntity) at a few call sites, and a runner has neither
    /// (ScRunners.ApplyTravelOrder strips them). SC re-points exactly those calls inside their callers, the way round U2 did
    /// for the downed state (Patches_Downed): one transpiler, four targets, each call swapped for SC's own static method of
    /// the same signature (stack-neutral, no local slots), every one checked by count against the IL of 0-XNPCCore 3.4.08:
    ///   SdcsPoiClearOrder.Tick                          HiredByCvar x1 (IL_0028), LeaderEntity x1 (IL_0064)   both swapped
    ///   UAITaskPoiClearSdcs.Update                      LeaderEntity x1 (IL_0067)                             swapped
    ///   UAIConsiderationSdcsStealthTarget.GateResult    HiredByCvar x1 (IL_000a), LeaderEntity x2              HiredByCvar only
    ///   UAITaskStealthKillSdcs.UpdateBackoff            LeaderEntity x1 (IL_0006)                             swapped
    /// What each does for her: Tick ends any run whose NPC is not hired ("no longer hired") and leashes it to the leader;
    /// Update freezes the run while the leader is null (and plans from the leader's position: GetPOIAtPosition); GateResult
    /// refuses every quiet kill to an NPC that is not hired (so a room's sleepers are never taken); UpdateBackoff backs off to
    /// the leader. Two of the five are neutral for a runner (Tick's leash is skipped with no leader; UpdateBackoff gives the
    /// stalk up at once either way) - kept as the user decided, so a later 0-XNPCCore that uses the leader there differently
    /// still sees her as her own anchor.
    ///
    /// The swapped calls answer 0-XNPCCore's own first (bound once as delegates): every NPC that is not a clearing runner gets
    /// exactly 0-XNPCCore's answer. Only a runner ScSiteClear has marked as clearing (ScSiteClear.Anchors, a dictionary read)
    /// counts as hired and as her own leader. Fail-loud: a target or a callee that is not there, or a call found a different
    /// number of times than above, logs ONE error and Route A stays off for the session (Active false: every swapped call then
    /// answers exactly what 0-XNPCCore's own would); runners then use Route B (0-XNPCCore's loot-here mode, no patch needed).
    /// Settle (from InitMod, after the patching) decides Active once and logs it.
    /// </summary>
    public static class Patches_SiteClear
    {
        private const string Feature = "site clear (round RC1)";

        private static bool bound, bindOk;
        private static string bindWhy = "";
        private static MethodInfo mHired, mLeader;
        private static MethodInfo mTick, mUpdate, mGate, mBackoff;
        private static MethodInfo hHired, hLeader;
        private static Func<EntityAlive, bool> origHired;
        private static Func<int, Entity> origLeader;

        private static readonly Dictionary<MethodBase, string> found = new Dictionary<MethodBase, string>();
        private static readonly Dictionary<MethodBase, bool> swapped = new Dictionary<MethodBase, bool>();
        private static bool settled;

        /// <summary>All four targets swapped as expected: Route A is possible. False: runners loot only (Route B).</summary>
        public static bool Active { get; private set; }

        /// <summary>For sc runners and sc run &lt;name&gt; why: the patch state in one line.</summary>
        public static string State { get; private set; } = "not patched yet";

        /// <summary>Counters: a swapped call that answered "hired" or "her own leader" for a clearing runner.</summary>
        internal static int HiredAnswers, LeaderAnswers;

        // ------------------------------------------------------------------ binding ----

        internal static bool Bind()
        {
            if (bound) return bindOk;
            bound = true;
            try { bindOk = BindCore(); }
            catch (Exception e)
            {
                bindOk = false;
                bindWhy = "0-XNPCCore has no building clear (" + e.GetType().Name + ": " + e.Message + ") - 3.4.07 or later is needed";
            }
            return bindOk;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool BindCore()
        {
            const BindingFlags S = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            const BindingFlags I = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            Type rel = typeof(SdcsNpcRelation), order = typeof(SdcsPoiClearOrder);
            Assembly x = order.Assembly;
            Type task = x.GetType("UAI.UAITaskPoiClearSdcs", false), gate = x.GetType("UAI.UAIConsiderationSdcsStealthTarget", false);
            Type kill = x.GetType("UAI.UAITaskStealthKillSdcs", false);
            mHired = rel.GetMethod("HiredByCvar", S, null, new[] { typeof(EntityAlive) }, null);
            mLeader = rel.GetMethod("LeaderEntity", S, null, new[] { typeof(int) }, null);
            mTick = order.GetMethod("Tick", S, null, new[] { typeof(EntityAlive) }, null);
            if (task != null) mUpdate = task.GetMethod("Update", I, null, new[] { typeof(UAI.Context) }, null);
            if (gate != null) mGate = gate.GetMethod("GateResult", S, null, new[] { typeof(EntityAlive), typeof(EntityAlive), typeof(bool) }, null);
            if (kill != null)
            {
                // its third parameter is the task's private Stalk class: found by name and shape
                foreach (MethodInfo mi in kill.GetMethods(I))
                {
                    if (mi.Name != "UpdateBackoff") continue;
                    ParameterInfo[] ps = mi.GetParameters();
                    if (ps.Length == 3 && ps[0].ParameterType == typeof(UAI.Context) && ps[1].ParameterType == typeof(EntityAlive) && ps[2].ParameterType.Name == "Stalk")
                        mBackoff = mi;
                }
            }
            hHired = typeof(Patches_SiteClear).GetMethod(nameof(HiredOrClearing), S, null, new[] { typeof(EntityAlive) }, null);
            hLeader = typeof(Patches_SiteClear).GetMethod(nameof(LeaderOrSelf), S, null, new[] { typeof(int) }, null);
            var missing = new List<string>();
            if (mHired == null || mHired.ReturnType != typeof(bool)) missing.Add("SdcsNpcRelation.HiredByCvar(EntityAlive)");
            if (mLeader == null || mLeader.ReturnType != typeof(Entity)) missing.Add("SdcsNpcRelation.LeaderEntity(int)");
            if (mTick == null) missing.Add("SdcsPoiClearOrder.Tick(EntityAlive)");
            if (mUpdate == null) missing.Add("UAITaskPoiClearSdcs.Update(Context)");
            if (mGate == null || mGate.ReturnType != typeof(int)) missing.Add("UAIConsiderationSdcsStealthTarget.GateResult(EntityAlive, EntityAlive, bool)");
            if (mBackoff == null) missing.Add("UAITaskStealthKillSdcs.UpdateBackoff(Context, EntityAlive, Stalk)");
            if (hHired == null || hLeader == null) missing.Add("SC's own hook methods");
            if (missing.Count > 0)
            {
                bindWhy = "0-XNPCCore's building clear changed shape - not found: " + string.Join(", ", missing.ToArray());
                return false;
            }
            origHired = (Func<EntityAlive, bool>)Delegate.CreateDelegate(typeof(Func<EntityAlive, bool>), mHired);
            origLeader = (Func<int, Entity>)Delegate.CreateDelegate(typeof(Func<int, Entity>), mLeader);
            return true;
        }

        /// <summary>
        /// The four targets for ModApi's patch verification (only when they all exist: a missing one is Settle's one error).
        /// </summary>
        public static List<KeyValuePair<string, MethodBase>> Targets()
        {
            var list = new List<KeyValuePair<string, MethodBase>>();
            if (!Bind()) return list;
            list.Add(new KeyValuePair<string, MethodBase>("SdcsPoiClearOrder::Tick", mTick));
            list.Add(new KeyValuePair<string, MethodBase>("UAITaskPoiClearSdcs::Update", mUpdate));
            list.Add(new KeyValuePair<string, MethodBase>("UAIConsiderationSdcsStealthTarget::GateResult", mGate));
            list.Add(new KeyValuePair<string, MethodBase>("UAITaskStealthKillSdcs::UpdateBackoff", mBackoff));
            return list;
        }

        /// <summary>
        /// From InitMod, once the patch classes ran: Active only when all four targets were swapped exactly as expected.
        /// </summary>
        public static void Settle()
        {
            if (settled) return;
            settled = true;
            try
            {
                if (!Bind())
                {
                    Active = false;
                    State = "OFF - " + bindWhy;
                    ScLog.Err(Feature + ": " + bindWhy + " - Route A (a full clear) is off: loaded runners loot their site only (Route B)");
                    return;
                }
                var bad = new List<string>();
                foreach (var t in Targets())
                {
                    bool ok;
                    string what;
                    swapped.TryGetValue(t.Value, out ok);
                    found.TryGetValue(t.Value, out what);
                    if (!ok) bad.Add(t.Key + " (" + (what ?? "the transpiler never ran") + ")");
                }
                if (bad.Count > 0)
                {
                    Active = false;
                    State = "OFF - not as expected: " + string.Join("; ", bad.ToArray());
                    ScLog.Err(Feature + ": 0-XNPCCore's building clear is not what SC expects - " + string.Join("; ", bad.ToArray())
                              + " - Route A (a full clear) is OFF for this session: loaded runners loot their site only (Route B). "
                              + "0-XNPCCore update? Check Patches_SiteClear.Expected against the new build.");
                    return;
                }
                Active = true;
                State = "ON - 4 of 4 targets swapped (Tick, Update, GateResult, UpdateBackoff)";
                ScLog.Out(Feature + ": 0-XNPCCore's building clear patched - " + State);
            }
            catch (Exception e)
            {
                Active = false;
                State = "OFF - settle failed: " + e.Message;
                ScLog.Err(Feature + ": checking the patches failed (" + e.Message + ") - Route A is OFF");
            }
        }

        // ------------------------------------------------------------------ the transpiler ----

        [HarmonyPatch]
        public static class Patch_SiteClearCalls
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                // the reason is logged once, by Settle
                try { return Bind(); }
                catch (Exception) { return false; }
            }

            [HarmonyTargetMethods]
            public static IEnumerable<MethodBase> TargetMethods()
            {
                var list = new List<MethodBase>();
                if (!Bind()) return list;
                list.Add(mTick);
                list.Add(mUpdate);
                list.Add(mGate);
                list.Add(mBackoff);
                return list;
            }

            [HarmonyTranspiler]
            public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
            {
                var list = new List<CodeInstruction>(instructions);
                try
                {
                    int hired, leader;
                    bool swapHired, swapLeader;
                    Expected(original, out hired, out leader, out swapHired, out swapLeader);
                    int nHired = 0, nLeader = 0;
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (list[i].Calls(mHired)) nHired++;
                        else if (list[i].Calls(mLeader)) nLeader++;
                    }
                    string what = "HiredByCvar x" + nHired + ", LeaderEntity x" + nLeader;
                    if (original != null) found[original] = what;
                    if (hired < 0 || nHired != hired || nLeader != leader)
                    {
                        if (original != null) swapped[original] = false;
                        return new List<CodeInstruction>(instructions);   // untouched: 0-XNPCCore's own code runs
                    }
                    for (int i = 0; i < list.Count; i++)
                    {
                        // the operand only: labels and exception blocks stay on the instruction; same signature, same stack
                        if (swapHired && list[i].Calls(mHired)) { list[i].opcode = OpCodes.Call; list[i].operand = hHired; }
                        else if (swapLeader && list[i].Calls(mLeader)) { list[i].opcode = OpCodes.Call; list[i].operand = hLeader; }
                    }
                    swapped[original] = true;
                    return list;
                }
                catch (Exception e)
                {
                    if (original != null) { swapped[original] = false; found[original] = "the transpiler failed: " + e.Message; }
                    return new List<CodeInstruction>(instructions);
                }
            }
        }

        /// <summary>
        /// What each target holds in 0-XNPCCore 3.4.08's IL (round RC1's dump of NPCSdcsCharacters.dll) and which calls are
        /// swapped. GateResult's two LeaderEntity calls (the cover-hunt leash and the leader's mark) stay 0-XNPCCore's.
        /// </summary>
        private static void Expected(MethodBase m, out int hired, out int leader, out bool swapHired, out bool swapLeader)
        {
            hired = -1; leader = 0; swapHired = false; swapLeader = false;
            if (m == null) return;
            if (m == (MethodBase)mTick) { hired = 1; leader = 1; swapHired = true; swapLeader = true; return; }
            if (m == (MethodBase)mUpdate) { hired = 0; leader = 1; swapLeader = true; return; }
            if (m == (MethodBase)mGate) { hired = 1; leader = 2; swapHired = true; return; }
            if (m == (MethodBase)mBackoff) { hired = 0; leader = 1; swapLeader = true; }
        }

        // ------------------------------------------------------------------ the swapped-in calls ----

        /// <summary>
        /// In place of SdcsNpcRelation.HiredByCvar (Tick's "no longer hired" end; GateResult's first gate): 0-XNPCCore's own
        /// answer, and when that is no, yes for a runner ScSiteClear has clearing her site (one dictionary read).
        /// </summary>
        public static bool HiredOrClearing(EntityAlive npc)
        {
            if (origHired(npc)) return true;
            if (!Active || npc == null) return false;
            if (!ScSiteClear.IsAnchor(npc.entityId)) return false;
            HiredAnswers++;
            return true;
        }

        /// <summary>
        /// In place of SdcsNpcRelation.LeaderEntity (Tick's leash, Update's leader, UpdateBackoff's leader): 0-XNPCCore's own
        /// answer, and when that is null, the clearing runner herself - her own anchor (the plan is built round her position).
        /// </summary>
        public static Entity LeaderOrSelf(int entityId)
        {
            Entity e = origLeader(entityId);
            if (e != null || !Active) return e;
            EntityAlive self = ScSiteClear.Anchor(entityId);
            if (self != null) LeaderAnswers++;
            return self;
        }
    }
}
