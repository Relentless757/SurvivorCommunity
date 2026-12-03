#if SC_V34
using System;
using System.Collections.Generic;
using System.Reflection;
using NPCSdcsCharacters.Pure;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FA2b (2026-12-02; FACILITIES_PLAN.md section 2c Patients, decision 30; BOUNDS_POWER_RANGE_RESEARCH.md B2 and B3): a
    /// patient's lying posture and the medic's bedside check, behind one adapter so the user's own clips swap in later: Lie, Rise,
    /// Lying, Clear, Check, Spot. Nothing else in SC touches the posture.
    ///
    /// Today the posture is 0-XNPCCore's own sleep posture (read in its 3.4.08 decompile), the one its residents sleep in at night:
    ///  - AvatarSdcsNpcController.SdcsSleepBegin(raised, bed, surface, lyingYaw, headYaw, loop, resume, step, floorSpot) and
    ///    SdcsSleepWake(cause) are internal, so they are bound here by reflection, with the bed's surface (SdcsSleep.BedSurface,
    ///    private), its cells (SdcsSleep.BedCells, internal) and three of its Routine settings. A member missing means NO posture
    ///    at all (Available false, one warning, ScPatients assigns nobody); the rest of the Infirmary works as before.
    ///  - The run is the controller's own: its frame plays lie_down_bed and a sleep loop (profile "emote" clips: they set
    ///    SdcsAnimBusy, so 0-XNPCCore's busy action holds her and SC's TryHeal waits; a patient heals first, ScPatients), wakes
    ///    her on a hostile within its WakeEnemyMetres / WakeHearMetres (4 m seen, 2 m unseen by default), on a talk (its
    ///    EntityTrader lock patch) and on death,
    ///    and ends when another clip interrupts it. Its noise wake (SdcsSleep.Hear) covers only the sleepers its own routine laid
    ///    down, so a patient is not woken by noise: SC gets her up itself for a fight (ScPatients).
    ///  - It reaches every machine by itself: the server writes SdcsSleepBed, SdcsSleepLoop, SdcsSleepSurfX/Y/Z and SdcsSleepYaw
    ///    with forceSendToClients, the clips go out in its NetPackageSdcsAnimClip, and a late joiner restores the loop from
    ///    SdcsSleepLoop (SleepLateJoin). No SC package or field.
    ///  - Those cvars are saved with the entity, and a body loaded again has no run behind them: Clear zeroes them through its own
    ///    SdcsSleepClear (ScPatients sweeps its members' bodies), so nobody is left lying after a load, a quit or a chunk reload.
    /// The check is the public AvatarSdcsNpcController.StartForcedBandage(true): its bandage motion with its display prop, nothing
    /// used up (0-XNPCCore has no item-free check clip). The public SleepRules members are called directly and checked here first.
    /// Server only (the controller refuses a remote body).
    /// </summary>
    public static class ScPatientPose
    {
        private static MethodInfo mBegin, mWake, mClear, mSurface, mCells, mCheck;
        private static PropertyInfo pSleeping, pYawOffset, pRaised, pStepOff;
        private static object causeOrder, causeThreat;
        private static bool bound;
        private static string missing = "not bound yet";
        private static int lies, rises, clears, refusals, checks;

        /// <summary>The posture can be used (every member bound). Binds once.</summary>
        public static bool Available { get { Bind(); return missing == null; } }

        /// <summary>What is missing ("" when nothing is).</summary>
        public static string Missing { get { Bind(); return missing ?? ""; } }

        /// <summary>The check clip can be played (bound on its own: without it a round is a stand and a look).</summary>
        public static bool CheckAvailable { get { Bind(); return mCheck != null; } }

        public static void Reset() { lies = rises = clears = refusals = checks = 0; }

        private static void Bind()
        {
            if (bound) return;
            bound = true;            // latched: one try a session, a missing 0-XNPCCore included (round FA2b fix)
            try
            {
                string why = BindReal();
                if (why != null)
                    ScLog.Warn("patients: 0-XNPCCore's sleep posture is not there (" + why + ") - nobody lies in an infirmary bed; the rest of the "
                               + "Infirmary works. Check the 0-XNPCCore version (3.4.08 was read).");
            }
            catch (Exception e)
            {
                ScLog.Once("patients-bind", e);
                Unbind("0-XNPCCore's types (" + e.GetType().Name + ")");
            }
        }

        /// <summary>
        /// Round FA2b fix (review nit): 0-XNPCCore's types are named only here (and in the NoInlining helpers that run once Available
        /// is true), so Bind itself compiles without it and a missing 0-XNPCCore is a fault caught inside Bind's try, latched.
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static string BindReal()
        {
            return BindFrom(typeof(AvatarSdcsNpcController), typeof(SdcsSleep), typeof(SleepRules));
        }

        private static void Unbind(string why)
        {
            mBegin = mWake = mClear = mSurface = mCells = mCheck = null;
            pSleeping = pYawOffset = pRaised = pStepOff = null;
            causeOrder = causeThreat = null;
            missing = why;
        }

        /// <summary>
        /// Binds the posture from these three types (the harness passes fakes): null when everything is there, else the missing
        /// members, with nothing bound (fail closed). The check clip is bound apart and never fails the rest.
        /// </summary>
        internal static string BindFrom(Type ctrl, Type sleep, Type rules)
        {
            const BindingFlags I = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            const BindingFlags S = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            var miss = new List<string>();
            Type cause = rules != null ? rules.GetNestedType("WakeCause", BindingFlags.Public | BindingFlags.NonPublic) : null;
            object order = null, threat = null;
            if (cause == null || !cause.IsEnum) miss.Add("SleepRules.WakeCause");
            else
            {
                try { order = Enum.Parse(cause, "Order"); threat = Enum.Parse(cause, "Threat"); }
                catch (Exception) { miss.Add("WakeCause.Order/Threat"); }
            }
            Type[] beginArgs = { typeof(bool), typeof(int), typeof(Vector3), typeof(float), typeof(float), typeof(int), typeof(bool), typeof(bool), typeof(Vector3) };
            MethodInfo begin = ctrl != null ? Exact(ctrl.GetMethod("SdcsSleepBegin", I, null, beginArgs, null), beginArgs) : null;
            if (begin == null || begin.IsStatic || begin.ReturnType != typeof(string)) { miss.Add("SdcsSleepBegin"); begin = null; }
            MethodInfo wake = ctrl != null && cause != null ? Exact(ctrl.GetMethod("SdcsSleepWake", I, null, new[] { cause }, null), new[] { cause }) : null;
            if (wake == null || wake.IsStatic) { miss.Add("SdcsSleepWake"); wake = null; }
            MethodInfo clear = ctrl != null ? Exact(ctrl.GetMethod("SdcsSleepClear", I, null, new[] { typeof(bool) }, null), new[] { typeof(bool) }) : null;
            if (clear == null || clear.IsStatic) { miss.Add("SdcsSleepClear"); clear = null; }
            PropertyInfo sleeping = ctrl != null ? ctrl.GetProperty("SdcsSleeping", I) : null;
            if (sleeping == null || sleeping.PropertyType != typeof(bool) || sleeping.GetGetMethod(true) == null || sleeping.GetGetMethod(true).IsStatic) { miss.Add("SdcsSleeping"); sleeping = null; }
            PropertyInfo yawOff = Float(ctrl, "RoutineBedYawOffset", miss), raised = Float(ctrl, "RoutineRaisedBedMetres", miss), stepOff = Float(ctrl, "RoutineBedStepOffMetres", miss);
            Type fref = typeof(float).MakeByRefType();
            Type[] surfaceArgs = { typeof(World), typeof(Vector3i), typeof(Vector3).MakeByRefType(), fref, fref, fref };
            MethodInfo surface = sleep != null ? Exact(sleep.GetMethod("BedSurface", S, null, surfaceArgs, null), surfaceArgs) : null;
            if (surface == null || !surface.IsStatic || surface.ReturnType != typeof(bool)) { miss.Add("SdcsSleep.BedSurface"); surface = null; }
            Type[] cellsArgs = { typeof(World), typeof(Vector3i), typeof(List<(int x, int z)>), typeof(bool).MakeByRefType() };
            MethodInfo cells = sleep != null ? Exact(sleep.GetMethod("BedCells", S, null, cellsArgs, null), cellsArgs) : null;
            if (cells == null || !cells.IsStatic || cells.ReturnType != typeof(bool)) { miss.Add("SdcsSleep.BedCells"); cells = null; }
            // the public SleepRules members called directly below: checked here, so a changed one fails closed instead of at the call
            Need(rules, "LyingYaw", typeof(float), miss, typeof(float), typeof(float), typeof(float));
            Need(rules, "IsRaised", typeof(bool), miss, typeof(float), typeof(float));
            Need(rules, "PickLoop", typeof(int), miss, typeof(bool), typeof(int), typeof(int));
            Need(rules, "StepsFirst", typeof(bool), miss, typeof(float), typeof(float), typeof(float), typeof(float));
            Type iref = typeof(int).MakeByRefType();
            Need(rules, "PickBedSpot", typeof(bool), miss, typeof(IList<(int x, int z)>), typeof(bool), typeof(int), typeof(float), typeof(float), typeof(Func<int, int, bool>), iref, iref);
            if (miss.Count > 0)
            {
                Unbind(string.Join(", ", miss.ToArray()));
                return missing;
            }
            mBegin = begin; mWake = wake; mClear = clear; mSurface = surface; mCells = cells;
            pSleeping = sleeping; pYawOffset = yawOff; pRaised = raised; pStepOff = stepOff;
            causeOrder = order; causeThreat = threat;
            MethodInfo check = Exact(ctrl.GetMethod("StartForcedBandage", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(bool) }, null), new[] { typeof(bool) });
            mCheck = check != null && check.ReturnType == typeof(bool) ? check : null;
            missing = null;
            return null;
        }

        private static PropertyInfo Float(Type t, string name, List<string> miss)
        {
            PropertyInfo p = t != null ? t.GetProperty(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic) : null;
            if (p != null && p.PropertyType == typeof(float) && p.GetGetMethod(true) != null) return p;
            miss.Add(name);
            return null;
        }

        private static void Need(Type t, string name, Type ret, List<string> miss, params Type[] args)
        {
            MethodInfo m = t != null ? Exact(t.GetMethod(name, BindingFlags.Static | BindingFlags.Public, null, args, null), args) : null;
            if (m == null || m.ReturnType != ret) miss.Add("SleepRules." + name);
        }

        /// <summary>
        /// m only when its parameters are exactly args: the default binder would also take a widened primitive or an enum's int, and a
        /// member whose shape changed must fail closed (the harness checks it).
        /// </summary>
        private static MethodInfo Exact(MethodInfo m, Type[] args)
        {
            if (m == null) return null;
            ParameterInfo[] ps = m.GetParameters();
            if (ps.Length != args.Length) return null;
            for (int i = 0; i < ps.Length; i++) if (ps[i].ParameterType != args[i]) return null;
            return m;
        }

        /// <summary>
        /// Her 0-XNPCCore controller as an object, null when she has none (a destroyed one too). Round FA2b fix: the callers hold
        /// no 0-XNPCCore type, so none fails to compile without it; this runs only once Available is true.
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static object Ctrl(EntityAlive npc)
        {
            if (npc == null) return null;
            AvatarSdcsNpcController c = npc.emodel != null ? npc.emodel.avatarController as AvatarSdcsNpcController : null;
            if (c == null) c = npc.GetComponent<AvatarSdcsNpcController>();
            return c == null ? null : c;
        }

        private static float StaticFloat(PropertyInfo p) { return (float)p.GetValue(null, null); }

        /// <summary>0-XNPCCore runs a sleep posture on her now (laid down, stepping to her spot, or getting up).</summary>
        public static bool Running(EntityAlive npc)
        {
            if (!Available || npc == null) return false;
            try
            {
                object c = Ctrl(npc);
                return c != null && (bool)pSleeping.GetValue(c, null);
            }
            catch (Exception e) { ScLog.Once("patients-running", e); return false; }
        }

        /// <summary>She shows lying (the run, or the saved cvars a load left behind).</summary>
        public static bool Lying(EntityAlive npc) { return Running(npc) || ScSleep.IsAsleep(npc); }

        /// <summary>
        /// The floor beside the bed she lies down from (0-XNPCCore's own rule, SleepRules.PickBedSpot: a standing cell along the
        /// bed's long side first, then its foot or head, nearest her), and the bed's cells. False with no free floor beside it.
        /// </summary>
        public static bool Spot(World w, Vector3i bed, Vector3 her, List<(int x, int z)> cells, out Vector3 spot)
        {
            spot = Vector3.zero;
            if (!Available || w == null || cells == null) return false;
            try
            {
                object[] a = { w, bed, cells, false };
                if (!(bool)mCells.Invoke(null, a)) return false;
                return PickSpot(w, bed, her, cells, (bool)a[3], out spot);
            }
            catch (Exception e) { ScLog.Once("patients-spot", e); return false; }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static bool PickSpot(World w, Vector3i bed, Vector3 her, List<(int x, int z)> cells, bool alongX, out Vector3 spot)
        {
            spot = Vector3.zero;
            int y = bed.y, sx, sz;
            if (!SleepRules.PickBedSpot(cells, alongX, 2, her.x, her.z, (x, z) => Standable(w, x, y, z), out sx, out sz)) return false;
            spot = new Vector3(sx + 0.5f, y, sz + 0.5f);
            return true;
        }

        /// <summary>A cell she can stand in: open there and above (no collider: air, a curtain, a rug), a floor under it.</summary>
        internal static bool Standable(World w, int x, int y, int z)
        {
            return Open(w.GetBlock(new Vector3i(x, y, z))) && Open(w.GetBlock(new Vector3i(x, y + 1, z))) && Floor(w.GetBlock(new Vector3i(x, y - 1, z)));
        }

        private static bool Open(BlockValue bv) { return bv.isair || bv.Block == null || !bv.Block.IsCollideMovement; }

        private static bool Floor(BlockValue bv) { return !bv.isair && bv.Block != null && bv.Block.IsCollideMovement; }

        /// <summary>
        /// Lays her on the bed from where she stands (a short step to spot first when she is more than 0-XNPCCore's BedStepOffMetres
        /// from it). Null when the posture started, else why not (0-XNPCCore's refusal: "another playback is running", ...).
        /// </summary>
        public static string Lie(EntityAlive npc, Vector3i bed, Vector3 spot)
        {
            if (!Available) return "no posture (" + missing + ")";
            if (npc == null || npc.IsDead() || npc.isEntityRemote || npc.world == null) return "not a live local body";
            try
            {
                object c = Ctrl(npc);
                if (c == null) return "no 0-XNPCCore controller";
                object[] a = { npc.world, bed, Vector3.zero, 0f, 0f, 0f };
                if (!(bool)mSurface.Invoke(null, a)) return "no bed surface at " + bed;
                string why = Begin(npc, c, bed, spot, (Vector3)a[2], (float)a[3], (float)a[4], (float)a[5]);
                if (why == null) lies++; else refusals++;
                return why;
            }
            catch (Exception e)
            {
                ScLog.Once("patients-lie", e);
                refusals++;
                return "fault (" + e.GetType().Name + ")";
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static string Begin(EntityAlive npc, object c, Vector3i bed, Vector3 spot, Vector3 surface, float top, float headYaw, float familyYaw)
        {
            float lyingYaw = SleepRules.LyingYaw(headYaw, familyYaw, StaticFloat(pYawOffset));
            bool raised = SleepRules.IsRaised(top, StaticFloat(pRaised));
            int loop = SleepRules.PickLoop(raised, npc.entityId, GameUtils.WorldTimeToDays(npc.world.worldTime));
            Vector3 d = spot - npc.position;
            bool step = SleepRules.StepsFirst(d.x, d.y, d.z, StaticFloat(pStepOff));
            // bed 1: "her bed" (2 would be a bedroll); resume false: a fresh lie-down, never a loop restored from a save
            return (string)mBegin.Invoke(c, new object[] { raised, 1, surface, lyingYaw, headYaw, loop, false, step, spot });
        }

        /// <summary>
        /// Gets her up: 0-XNPCCore's wake (threat: at once, as for a hostile; else as for an order) while its run holds her, else the
        /// cvars a load left (Clear). False when she showed no posture.
        /// </summary>
        public static bool Rise(EntityAlive npc, bool threat)
        {
            if (!Available || npc == null) return false;
            try
            {
                object c = Ctrl(npc);
                if (c == null) return false;
                if ((bool)pSleeping.GetValue(c, null))
                {
                    mWake.Invoke(c, new[] { threat ? causeThreat : causeOrder });
                    rises++;
                    return true;
                }
                return Clear(npc);
            }
            catch (Exception e) { ScLog.Once("patients-rise", e); return false; }
        }

        /// <summary>
        /// A lying posture with no run behind it (the saved SdcsSleepBed / SdcsSleepLoop of a body loaded again) zeroed through
        /// 0-XNPCCore's own SdcsSleepClear, so every machine shows her standing. False when there was none.
        /// </summary>
        public static bool Clear(EntityAlive npc)
        {
            if (!Available || npc == null || npc.isEntityRemote || !ScSleep.IsAsleep(npc)) return false;
            try
            {
                object c = Ctrl(npc);
                if (c == null || (bool)pSleeping.GetValue(c, null)) return false;
                mClear.Invoke(c, new object[] { false });
                clears++;
                return true;
            }
            catch (Exception e) { ScLog.Once("patients-clear", e); return false; }
        }

        /// <summary>The medic's bedside check: 0-XNPCCore's public bandage motion, nothing used up. False when it did not start.</summary>
        public static bool Check(EntityAlive medic)
        {
            if (!CheckAvailable || medic == null || medic.isEntityRemote) return false;
            try
            {
                object c = Ctrl(medic);
                bool ok = c != null && (bool)mCheck.Invoke(c, new object[] { true });
                if (ok) checks++;
                return ok;
            }
            catch (Exception e) { ScLog.Once("patients-check", e); return false; }
        }

        /// <summary>sc facility infirmary patients: the binding and the counts.</summary>
        public static string ConsoleLine()
        {
            return "posture: " + (Available ? "0-XNPCCore's sleep posture bound" : "MISSING (" + missing + ")") + ", check clip " + (CheckAvailable ? "bound" : "missing (a look only)")
                   + "; this session " + lies + " lie-down(s), " + rises + " rise(s), " + clears + " left-over posture(s) cleared, " + refusals + " refusal(s), " + checks + " check(s)";
        }
    }
}
#endif
