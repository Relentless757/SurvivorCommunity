using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round RD1 (2026-12-09; the resident driving study, its twelve recommendations approved by the user): what SC's own drives
    /// share - phase 0's drive test (ScDriveTest) and (round RD2) phase 2's vehicle supply runs (ScRunCars).
    ///
    /// The Driver role on a resident. 0-XNPCCore 3.5.00 drives a vehicle with no leader only for an NPC whose SdcsDriverRole is
    /// set (a trip whose driver has no role ends the moment her leader is gone, and its ride tick puts a seated NPC without the
    /// role out of the car). Residents never get the role from a player (ScDrivers, round N35: P7 refuses it at Voice Control's
    /// MutateDriver, and Keep takes a role a resident may not have off every ticker pass). SC writes the cvar itself, for one
    /// drive only, and two things must not fight it:
    ///   - ScDrivers.Keep would take it off the next second (a resident is never Allows'). Keep asks Holds first: a role SC
    ///     gave for a drive still running is left alone. Its own AtTheWheel test would not be enough - NPCCore's pre-trip service
    ///     (gas cans or repair kits in her bag and a car under Settings.xml's ServiceFuelBelowPercent of fuel - 50% since the
    ///     public 3.5.00, 30% before it - or ServiceHealthBelowPercent, 50%, of health) has her OUT of the seat, still on the
    ///     trip, and a role taken then ends the trip.
    ///   - ScTicker's resident rules (re-station: Station detaches her from the seat; the post self-heal; the watchdog's
    ///     teleport after 90 s away from her post; the shift tick) skip a resident Holds names (ScTicker.Relink).
    /// The role comes off when the drive ends (ScDriveTest.Finish, through ScDrivers.ClearRole, which syncs the 0 to clients
    /// first). A world shutdown mid-drive does NOT take it off: the save keeps it, and the load sweep below is what clears it.
    ///
    /// The load sweep (the study's risk 3: a crash or a quit mid-drive leaves the role on a resident, and NPCCore then treats her
    /// as a Driver whenever she sits in a car). Once per body per session, at the first ticker pass that sees her loaded, a
    /// member's role that SC did not give this session comes off - unless she is a follower (Following, PendingStation: P7's
    /// own role, kept or taken by ScDrivers.Keep) or ScDrivers.Allows her (MemberDrivers on and following, belt and braces).
    /// Enlisted enclave people are no members, so the sweep never sees them. Round RD2 (phase 2): nor a runner at the wheel of a
    /// run's car - a role SC holds for a drive running now (Holds; given this session anyway). A runner's snapshot never carries
    /// the role (ScRunCars takes it off before every capture), so a body re-created from one has none to sweep.
    ///
    /// 0-XNPCCore is bound by name (Bind, once, every member with its exact signature against NPCCore 3.5.00's
    /// NPCSdcsCharacters.dll), each miss an ScLog.Err naming it: the public ones too (SdcsDriveOrders.DriveTo, ArrivalCount,
    /// AtTheWheel), so an NPCCore update that renames one turns the drive test off with a line instead of a
    /// MissingMethodException that would take ScTicker's or the console's whole method with it. Round N35p (NPCCore's public
    /// 3.5.00): the vehicle kind is SdcsDriveRunner.KindOf's, NPCCore's own answer - DriveRules.Kind, bound until then, took
    /// four parameters in the pre-release and six in the public build (its Gyro kind renamed Air), and its bind missed.
    /// </summary>
    public static class ScResidentDrive
    {
        // ------------------------------------------------------------------ the role ----

        /// <summary>Bodies SC gave the Driver role to this session (never swept: SC's own, whatever the drive's end did).</summary>
        private static readonly HashSet<int> given = new HashSet<int>();
        /// <summary>Bodies whose role a drive still holds (ScDrivers.Keep and ScTicker's resident rules leave them alone).</summary>
        private static readonly HashSet<int> held = new HashSet<int>();
        /// <summary>Bodies the load sweep has looked at this session (once each).</summary>
        private static readonly HashSet<int> swept = new HashSet<int>();
        private static int sweptOff;

        /// <summary>A drive of SC's holds her Driver role: ScDrivers.Keep, the re-station and the watchdog keep off her.</summary>
        public static bool Holds(int entityId)
        {
            return held.Count > 0 && held.Contains(entityId);
        }

        /// <summary>Gives her the Driver role for one of SC's drives (host; synced to clients as SC's gating cvars are) and holds it.</summary>
        internal static void GiveRole(EntityAlive npc, string why)
        {
            if (npc == null || npc.Buffs == null) return;
            given.Add(npc.entityId);
            held.Add(npc.entityId);
            ScCommunity.SetSynced(npc, ScRideWatch.DriverRoleCvar, 1f);
            ScLog.Out(ScCommunity.DisplayName(npc) + " is a Driver for " + why + " (round RD1)");
        }

        /// <summary>The drive is over: the hold goes and the role comes off (ScDrivers.ClearRole: a 0 to clients, then removed). npc may be null (unloaded).</summary>
        internal static void ReleaseRole(int entityId, EntityAlive npc, string why)
        {
            held.Remove(entityId);
            if (npc != null) ScDrivers.ClearRole(npc, why);
        }

        /// <summary>
        /// ScTicker.Relink, before ScDrivers.Keep, for every loaded member: the load sweep (see the file's top). Once per body per
        /// session; a body SC gave the role this session, a follower and one ScDrivers.Allows are left alone.
        /// </summary>
        public static void Sweep(Member m, EntityAlive npc)
        {
            try
            {
                if (m == null || npc == null || npc.Buffs == null || !swept.Add(npc.entityId)) return;
                if (npc.Buffs.GetCustomVar(ScRideWatch.DriverRoleCvar) < 0.5f) return;
                if (given.Contains(npc.entityId) || Holds(npc.entityId)) return;      // round RD2: a run's drive holds it too
                if (m.Status == MemberStatus.Following || m.Status == MemberStatus.PendingStation) return;
                if (ScDrivers.Allows(npc, null)) return;
                bool seated = npc.AttachedToEntity is EntityVehicle;
                sweptOff++;
                ScDrivers.ClearRole(npc, "left over from an earlier session, " + m.Status + (seated ? ", seated in a vehicle" : "") + " (round RD1 load sweep)");
            }
            catch (Exception e)
            {
                ScLog.Once("rd1-sweep", e);
            }
        }

        /// <summary>World start and shutdown: the session's bookkeeping goes (a role in the save is the next session's sweep's).</summary>
        public static void Reset()
        {
            given.Clear();
            held.Clear();
            swept.Clear();
            sweptOff = 0;
            ScDriveTest.Reset();
        }

        /// <summary>The report line's part (sc drivetest).</summary>
        internal static string RoleReport()
        {
            return "roles given this session " + given.Count + ", held now " + held.Count + ", leftover roles swept " + sweptOff;
        }

        // ------------------------------------------------------------------ which vehicles ----

        /// <summary>What a vehicle is to a drive with no player aboard: NPCCore's own answer (SdcsDriveRunner.KindOf), else the vanilla wheel count.</summary>
        public enum Kind
        {
            /// <summary>4+ wheels on the ground: she can drive it alone (the 4x4, modded cars).</summary>
            Ground,
            /// <summary>The gyrocopter: NPCCore can fly it, SC leaves it out (the user's decision 3).</summary>
            Gyro,
            /// <summary>Every other aircraft (the helicopter, the blimp, a modded one NPCCore flies or not): SC leaves them out.</summary>
            OtherAircraft,
            /// <summary>Fewer than 4 wheels: a bike needs a player aboard.</summary>
            Bike
        }

        /// <summary>
        /// The vehicle's kind for a drive with no player aboard. Round N35p: NPCCore's own answer, the one its SdcsDriveRunner.Start
        /// asks - SdcsDriveRunner.KindOf(veh, out why): DriveRules.DriveKind None, Ground or Air, from the wheels, its aircraft
        /// test (SdcsAircraftModel.IsAircraft: a gyrocopter, helicopter or blimp entity), the aircraft's style, the helicopter
        /// switch and a player aboard. Mapped by the kind's name: Air is Gyro for the gyrocopter, else OtherAircraft; None is
        /// Gyro or OtherAircraft for an aircraft (one NPCCore will not fly) and for 4+ wheels (only an aircraft is None with that
        /// many), else Bike; Ground is Ground - but Bike with fewer than 4 wheels, which NPCCore calls Ground only with a player
        /// aboard (SC asks for a drive with nobody aboard: a run's car carries none). Without the bind: the same test on
        /// vanilla's types and the wheel count.
        /// </summary>
        public static Kind KindOf(EntityVehicle v)
        {
            int wheels = v != null && v.wheels != null ? v.wheels.Length : 0;
            Bind();
            if (kindRule != null && v != null)
            {
                try
                {
                    object[] args = { v, null };
                    object k = kindRule.Invoke(null, args);
                    string name = k != null ? Enum.GetName(k.GetType(), k) : null;
                    switch (name)
                    {
                        case "Ground": return wheels >= 4 ? Kind.Ground : Kind.Bike;
                        case "Air": return v is EntityVGyroCopter ? Kind.Gyro : Kind.OtherAircraft;
                        case "None":
                            if (v is EntityVGyroCopter) return Kind.Gyro;
                            return wheels >= 4 || v is EntityVHelicopter || v is EntityVBlimp ? Kind.OtherAircraft : Kind.Bike;
                    }
                    ScLog.OnceOut("rd1-kind-name", "0-XNPCCore's SdcsDriveRunner.KindOf answered '" + (name ?? "null") + "', a kind SurvivorCommunity's round N35p does not know - vehicles are judged by vanilla's types and wheel count (0-XNPCCore update?)");
                }
                catch (Exception e)
                {
                    ScLog.Once("rd1-kind", e);
                }
            }
            if (v is EntityVGyroCopter) return Kind.Gyro;
            if (v is EntityVHelicopter || v is EntityVBlimp) return Kind.OtherAircraft;
            return wheels >= 4 ? Kind.Ground : Kind.Bike;
        }

        // ------------------------------------------------------------------ 0-XNPCCore, by name ----

        private delegate bool DriveToFn(EntityAlive hire, Vector3 destination, out string say, out string sayKey);
        private delegate bool TripInfoFn(int vehicleId, out int driverId, out Vector3 destination, out string state);

        private static bool bound;
        private static DriveToFn driveTo;
        private static Func<int, int> arrivalCount;
        private static Func<EntityAlive, bool> atTheWheel;
        private static Func<EntityAlive, EntityVehicle, int, bool> seatIn;
        private static Action<EntityAlive, string> exitNow;
        private static Func<int, bool> servicePilot;
        private static Action<int, string> stopTrip;
        private static TripInfoFn tripInfo;
        private static Func<float> holdRelease;
        private static MethodInfo kindRule;
        private static Func<float> serviceFuel, serviceHealth;

        /// <summary>
        /// Round N35p (the review's nit): 0-XNPCCore's pre-trip service thresholds as fractions of a full tank and of full
        /// health - Settings.xml's Drive ServiceFuelBelowPercent and ServiceHealthBelowPercent (0-100; 50 and 50 in the public
        /// 3.5.00, the fuel one 30 before it), read through AvatarSdcsNpcController's internal getters. sc drivetest's notes
        /// use them; 0.5 when a getter is not bound or answers outside 0-100.
        /// </summary>
        public static float ServiceFuelBelow()
        {
            Bind();
            return Fraction(serviceFuel);
        }

        /// <summary>See ServiceFuelBelow.</summary>
        public static float ServiceHealthBelow()
        {
            Bind();
            return Fraction(serviceHealth);
        }

        private static float Fraction(Func<float> percent)
        {
            try
            {
                if (percent != null)
                {
                    float p = percent();
                    if (p >= 0f && p <= 100f) return p / 100f;
                }
            }
            catch (Exception e)
            {
                ScLog.Once("rd1-service-threshold", e);
            }
            return 0.5f;
        }

        /// <summary>A static float property getter of AvatarSdcsNpcController, or null.</summary>
        private static Func<float> FloatGetter(string name)
        {
            MethodInfo g = AccessTools.DeclaredPropertyGetter(typeof(AvatarSdcsNpcController), name);
            return g != null && g.IsStatic && g.ReturnType == typeof(float) ? (Func<float>)Delegate.CreateDelegate(typeof(Func<float>), g, false) : null;
        }
        private static readonly List<string> missing = new List<string>();

        /// <summary>
        /// Binds every 0-XNPCCore member SC's drives use, once (verified against NPCCore 3.5.00's NPCSdcsCharacters.dll):
        ///   public  static bool  NPCSdcsCharacters.SdcsDriveOrders.DriveTo(EntityAlive, Vector3, out string, out string)
        ///   public  static int   NPCSdcsCharacters.SdcsDriveOrders.ArrivalCount(int)
        ///   public  static bool  NPCSdcsCharacters.SdcsDriveOrders.AtTheWheel(EntityAlive)
        ///   internal static bool SdcsVehicleRide.SeatIn(EntityAlive, EntityVehicle, int)            (the global namespace)
        ///   internal static void SdcsVehicleRide.ExitNow(EntityAlive, string)
        ///   internal static bool NPCSdcsCharacters.SdcsDriveRunner.ServicePilot(int)
        ///   internal static void NPCSdcsCharacters.SdcsDriveRunner.Stop(int, string)
        ///   internal static bool NPCSdcsCharacters.SdcsDriveRunner.TryTripInfo(int, out int, out Vector3, out string)
        ///   internal static float AvatarSdcsNpcController.DriveHoldReleaseSeconds { get; }
        ///   internal static DriveRules.DriveKind NPCSdcsCharacters.SdcsDriveRunner.KindOf(EntityVehicle, out string)   (round N35p:
        ///            NPCCore's public 3.5.00; an enum return, read by its name)
        ///   internal static float AvatarSdcsNpcController.DriveServiceFuelBelowPercent / DriveServiceHealthBelowPercent { get; }
        ///            (round N35p; optional: sc drivetest's notes, 50% without them, never a miss)
        /// SdcsDriveRunner.IsDriving is ScDrivers.Driving's (round N35). Each one missing is an ScLog.Err with what it costs.
        /// </summary>
        private static void Bind()
        {
            if (bound) return;
            bound = true;
            try
            {
                Assembly a = typeof(AvatarSdcsNpcController).Assembly;
                Type orders = a.GetType("NPCSdcsCharacters.SdcsDriveOrders", false);
                Type runner = a.GetType("NPCSdcsCharacters.SdcsDriveRunner", false);
                Type ride = a.GetType("SdcsVehicleRide", false);
                Type outStr = typeof(string).MakeByRefType();

                driveTo = Make<DriveToFn>(orders, "DriveTo", new[] { typeof(EntityAlive), typeof(Vector3), outStr, outStr }, typeof(bool),
                                          "the drive test cannot start a trip");
                arrivalCount = Make<Func<int, int>>(orders, "ArrivalCount", new[] { typeof(int) }, typeof(int),
                                                    "the drive test cannot tell an arrival from a fault");
                atTheWheel = Make<Func<EntityAlive, bool>>(orders, "AtTheWheel", new[] { typeof(EntityAlive) }, typeof(bool),
                                                           "the drive test checks the driver's seat itself");
                seatIn = Make<Func<EntityAlive, EntityVehicle, int, bool>>(ride, "SeatIn", new[] { typeof(EntityAlive), typeof(EntityVehicle), typeof(int) },
                                                                           typeof(bool), "she is seated with vanilla's StartAttachToEntity (no NPCCore seat pose set-up)");
                exitNow = Make<Action<EntityAlive, string>>(ride, "ExitNow", new[] { typeof(EntityAlive), typeof(string) }, typeof(void),
                                                            "she is put out with vanilla's SendDetach");
                servicePilot = Make<Func<int, bool>>(runner, "ServicePilot", new[] { typeof(int) }, typeof(bool),
                                                     "a pre-trip service (out of the seat to refuel) reads as a fault");
                stopTrip = Make<Action<int, string>>(runner, "Stop", new[] { typeof(int), typeof(string) }, typeof(void),
                                                     "sc drivetest stop only puts her out (the trip ends when she is)");
                tripInfo = Make<TripInfoFn>(runner, "TryTripInfo", new[] { typeof(int), typeof(int).MakeByRefType(), typeof(Vector3).MakeByRefType(), outStr },
                                            typeof(bool), "the drive test logs no trip state");
                MethodInfo g = AccessTools.DeclaredPropertyGetter(typeof(AvatarSdcsNpcController), "DriveHoldReleaseSeconds");
                if (g != null && g.IsStatic && g.ReturnType == typeof(float)) holdRelease = (Func<float>)Delegate.CreateDelegate(typeof(Func<float>), g, false);
                if (holdRelease == null) Miss("AvatarSdcsNpcController.DriveHoldReleaseSeconds", "the arrival hold is taken as 15 s");
                // round N35p: NPCCore's own vehicle kind (its public 3.5.00 changed DriveRules.Kind's parameters, so that bind missed)
                MethodInfo k = runner != null ? AccessTools.DeclaredMethod(runner, "KindOf", new[] { typeof(EntityVehicle), outStr }) : null;
                if (k != null && k.IsStatic && k.ReturnType.IsEnum && Enum.IsDefined(k.ReturnType, "Ground")) kindRule = k;
                else Miss("NPCSdcsCharacters.SdcsDriveRunner.KindOf(EntityVehicle, out string)", "vehicles are judged by vanilla's types and wheel count");
                // round N35p (the review's nit): the pre-trip service thresholds, for sc drivetest's notes only - not counted
                // as missing (ServiceFuelBelow / ServiceHealthBelow fall back to 50%)
                serviceFuel = FloatGetter("DriveServiceFuelBelowPercent");
                serviceHealth = FloatGetter("DriveServiceHealthBelowPercent");
                if (missing.Count == 0) ScLog.Out("round RD1: every 0-XNPCCore drive member bound (DriveTo, ArrivalCount, AtTheWheel, SeatIn, ExitNow, ServicePilot, Stop, TryTripInfo, DriveHoldReleaseSeconds, SdcsDriveRunner.KindOf)");
            }
            catch (Exception e)
            {
                ScLog.Once("rd1-bind", e);
            }
        }

        /// <summary>One static method by name and exact parameters, as a delegate; a miss is logged loudly (ScLog.Err) with what it costs.</summary>
        private static T Make<T>(Type t, string name, Type[] args, Type ret, string cost) where T : class
        {
            string label = (t != null ? t.FullName : "?") + "." + name;
            try
            {
                MethodInfo m = t != null ? AccessTools.DeclaredMethod(t, name, args) : null;
                if (m != null && m.IsStatic && m.ReturnType == ret)
                {
                    T d = Delegate.CreateDelegate(typeof(T), m, false) as T;
                    if (d != null) return d;
                }
            }
            catch (Exception e)
            {
                ScLog.Once("rd1-bind-" + name, e);
            }
            Miss(label, cost);
            return null;
        }

        private static void Miss(string what, string cost)
        {
            missing.Add(what);
            ScLog.Err("0-XNPCCore member " + what + " not found - SurvivorCommunity's round RD1: " + cost + " (0-XNPCCore update?)");
        }

        /// <summary>The bind's report (sc drivetest): "all bound" or the members missing.</summary>
        internal static string BindReport()
        {
            Bind();
            return missing.Count == 0 ? "0-XNPCCore drive members all bound" : "0-XNPCCore members MISSING: " + string.Join(", ", missing.ToArray());
        }

        /// <summary>The members a drive cannot start without (DriveTo, ArrivalCount).</summary>
        internal static bool CanDrive { get { Bind(); return driveTo != null && arrivalCount != null; } }

        internal static bool DriveTo(EntityAlive npc, Vector3 goal, out string say, out string sayKey)
        {
            Bind();
            say = sayKey = null;
            if (driveTo == null) { say = "SdcsDriveOrders.DriveTo is not bound"; return false; }
            return driveTo(npc, goal, out say, out sayKey);
        }

        /// <summary>The vehicle's arrival count (NPCCore: up one when a trip ends "arrived" or "landed"), -1 unbound.</summary>
        internal static int Arrivals(int vehicleId)
        {
            Bind();
            return arrivalCount != null ? arrivalCount(vehicleId) : -1;
        }

        /// <summary>She sits in a vehicle's seat 0 (NPCCore's test; vanilla's FindAttachSlot without the bind).</summary>
        internal static bool AtTheWheel(EntityAlive npc)
        {
            Bind();
            if (atTheWheel != null) return atTheWheel(npc);
            EntityVehicle v = npc != null ? npc.AttachedToEntity as EntityVehicle : null;
            return v != null && v.FindAttachSlot(npc) == 0;
        }

        /// <summary>Seats her in the slot: NPCCore's SeatIn (its seat physics and pose), else vanilla's StartAttachToEntity. "how" names which.</summary>
        internal static bool Seat(EntityAlive npc, EntityVehicle v, int slot, out string how)
        {
            Bind();
            if (seatIn != null)
            {
                how = "SdcsVehicleRide.SeatIn";
                return seatIn(npc, v, slot);
            }
            how = "vanilla StartAttachToEntity (SeatIn not bound)";
            npc.StartAttachToEntity(v, slot);
            return npc.AttachedToEntity == v;
        }

        /// <summary>Puts her out: NPCCore's ExitNow (its input restore and bookkeeping), else vanilla's SendDetach.</summary>
        internal static void Exit(EntityAlive npc, string reason)
        {
            Bind();
            if (npc == null || npc.AttachedToEntity == null) return;
            if (exitNow != null) exitNow(npc, reason);
            else npc.SendDetach();
        }

        /// <summary>She is out of the seat for NPCCore's pre-trip service (refuel or repair, then back in).</summary>
        internal static bool Servicing(int entityId)
        {
            Bind();
            return servicePilot != null && servicePilot(entityId);
        }

        /// <summary>Ends the vehicle's trip (NPCCore's Stop); false unbound.</summary>
        internal static bool StopTrip(int vehicleId, string why)
        {
            Bind();
            if (stopTrip == null) return false;
            stopTrip(vehicleId, why);
            return true;
        }

        /// <summary>The vehicle's running trip: "driving", "holding the brake" or a flight phase; null with none (or unbound).</summary>
        internal static string TripState(int vehicleId)
        {
            Bind();
            if (tripInfo == null) return null;
            int driver;
            Vector3 dest;
            string state;
            return tripInfo(vehicleId, out driver, out dest, out state) ? state : null;
        }

        /// <summary>NPCCore's hold after an arrival before she is let out (Settings.xml's Drive block; 15 s unbound).</summary>
        internal static float HoldReleaseSeconds
        {
            get
            {
                Bind();
                try { return holdRelease != null ? holdRelease() : 15f; }
                catch (Exception e) { ScLog.Once("rd1-hold-release", e); return 15f; }
            }
        }
    }
}
