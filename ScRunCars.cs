using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round RD2 (2026-12-09; the resident driving study's phase 2, "vehicle runs (core)", the user's decisions): a supply runner
    /// whose run gets a lent car drives it. Model B: the car is in the world while she is, and on paper with her while she is.
    ///
    /// The offer (ScRuns.Send, ScRuns.SendPhysicalTo): ResidentDrivers on, 0-XNPCCore's drive bound (ScResidentDrive.CanDrive),
    /// no blood moon, her body one of 0-XNPCCore's; a car in VehicleManager's active list stamped with her community
    /// (ScVehicleLend), its lender still its owner (a three-part stamp), a 4+ wheel ground vehicle (ScResidentDrive.KindOf),
    /// alive, at least MinHealth of its health, an engine, nobody in any seat, within PickRadius of her post and no other runner's.
    /// The nearest to her. A run with a car picks its site up to RunCarMaxDist away (ScRuns.PickDestination's max).
    ///
    /// Fuel: the round trip, RoadFactor x the straight line x FuelMargin, at the car's own burn (VPEngine: 1 / (fuelKmPerL x
    /// 1000) x EffectFuelUsePer units a meter at speed). The tank first, then whole stockpile Fuel units (one unit is
    /// PointsPerBundle[Fuel] packing points of gas cans; 25 cans make one vehicle unit, EntityVehicle.cFuelItemScale). Short
    /// (or a tank too small for it): no car - the site is picked again at the walking distance and she walks.
    ///
    /// Her legs (online; ScRunners.OnlineTick asks OnlineStep first and leaves the leg switch, the A* line and the watchdog
    /// while she goes to the car or drives):
    ///   ToCar - she walks to the car (ScRunners.LegGoal answers the car); in reach (BoardReach, BoardReachLate after
    ///           BoardLateSeconds) she boards in one tick: GiveRole, Seat 0, checked, DriveTo (the leg's goal, or the car's home
    ///           spot on the way back). Not in reach in BoardGiveUpSeconds, the car gone or taken, too damaged or too low on fuel
    ///           to set off from the site: she walks, the car stays (the owner told when it is away from home). Blood moon: at
    ///           home she walks; at the site she waits by the car until it is over.
    ///   Driving - 0-XNPCCore drives. Its arrival count up: she gets out by herself (or is put out after its hold + ExitGrace);
    ///           at the site the car is Parked, at home the link ends (the car is back). The car destroyed: a wreck (the owner
    ///           told). Out of the seat without an arrival and not servicing for FaultGrace, the trip over without one, no
    ///           StallMeters of progress in StallSeconds, or past the time the straight line allows: she is put out and walks,
    ///           the car stays where it stopped (the owner told). A leg change (a recall, hurt) re-issues the drive.
    ///   Parked - it waits by the site; leaving the site she walks back to it (ToCar).
    /// The capture (ScRunners.GoOffline; the chunk-unload capture's next second): out of the car first and the role off, then
    /// her snapshot, then the car's (Checkout): its EntityCreationData into RunCarSnap with the fuel for the rest of the route
    /// taken off first (RunCarPrepaid, RunCarPlanned), saved with the registry BEFORE the car leaves the world (removed as
    /// Despawned: VehicleManager drops it, it never goes to the unloaded list). A car too far from her, with someone in it,
    /// destroyed, or one she would have to set off in under MinHealth: no checkout - the link drops and it stays.
    /// On paper she moves at RunCarMps (ScRunners' clock asks Mps). Re-created (ScRunners.Materialize -> OnMaterialized): the
    /// car goes into VehicleManager's unloaded list on a clear spot beside her (CarSpot; vanilla spawns it once the colliders
    /// are in), the fuel settled when it appears (the part of the route she did not drive is given back, a shortfall burnt),
    /// and she boards again (round RD2b: from where she stands, ReachLate). Round RD2b (the user's decision): captured at the
    /// wheel (RunCarDrove) and caught up with on her way out or home, she comes back already driving - the car is put first
    /// (ScRunners.TryMaterialize -> HoldMaterialize), her body is made once VehicleManager has made the car, and she is seated
    /// and sent on in that same tick (AppearDriving); anything short of that: as above, beside it on foot.
    /// Round RD3 (2026-12-11, the user's report: a car caught up with on a forested hillside went home mid-run): a car never goes
    /// home for want of room while the run goes on. CarSpot looks on 16 bearings out to SpotNarrow (then SpotWide), ahead along
    /// the leg first, with the plants a car drives through as room (CarColumn, CarRoom), and logs a tally of why it found none.
    /// The ladder: HoldMaterialize holds her re-create while there is no spot near her (she drives on, on paper; looked for
    /// again every HoldRetrySeconds; a player within HoldCloseMeters of her for HoldCloseSeconds: she comes back on foot);
    /// OnMaterialized puts it beside her, else out to SpotWide, and she walks to it; no spot at all: it stays on paper with her
    /// (phase Out, as while she is offline) and OnlineStep looks near her again every OutRetrySeconds (BesideAgain).
    /// On the Back leg, a run that ended, a member who left or died: the car goes back to where it stood
    /// at home (CheckIn; a clear spot near it when taken). SC lets go of its copy only after a vehicle save that holds the car
    /// has finished (VehicleManager.saveThread done), so no crash can lose it.
    ///
    /// Crash dedupe (the study's 2.4): the stamp's guid. Once a session, before anything is placed, a car SC holds whose guid
    /// is in VehicleManager's active or unloaded list is the world's copy: SC's is dropped. Never a car into a chunk that is
    /// neither loaded nor in the region files (ChunkOk; the study's 2.3).
    ///
    /// Any fault walks her (the car where it stopped, her role off): the board refused, NPCCore unbound, an exception. Host /
    /// server only, main thread. The log's "[rd2]" lines follow every step; sc runners shows the state and the counters.
    /// </summary>
    public static class ScRunCars
    {
        // ------------------------------------------------------------------ the rules ----

        /// <summary>A lent car within this many meters of her post may be taken.</summary>
        public const float PickRadius = 80f;
        /// <summary>She boards within this many meters of the car, BoardReachLate after BoardLateSeconds (a car on a slope or a ledge).</summary>
        private const float BoardReach = 4f, BoardReachLate = 12f, BoardLateSeconds = 30f;
        /// <summary>Round RD2b: ToCar logs what she waits for when she has come no closer to the car for this long.</summary>
        private const float WaitNoteSeconds = 10f;
        /// <summary>Not in reach of the car in this long: she walks.</summary>
        private const float BoardGiveUpSeconds = 120f;
        /// <summary>The road's length over the straight line, for fuel (a car goes round more than a walker).</summary>
        public const float RoadFactor = 1.4f;
        /// <summary>The send's fuel margin over RoadFactor's estimate.</summary>
        private const float FuelMargin = 1.25f;
        /// <summary>No car sets off with less of its health (the user's decision: not under 50%).</summary>
        public const float MinHealth = 0.5f;
        /// <summary>A car farther than this from her at the capture, or at the start of the walk back to it, is not hers any more.</summary>
        private const float CheckoutReach = 150f;
        /// <summary>Out of the seat with no arrival (not servicing), or no trip and no arrival, for this long: a fault.</summary>
        private const float FaultGrace = 5f;
        /// <summary>No StallMeters of progress in StallSeconds while she drives: stuck.</summary>
        private const float StallSeconds = 90f, StallMeters = 5f;
        /// <summary>The drive's time limit: the straight line at MinDriveMps, plus TimeoutSlack seconds.</summary>
        private const float MinDriveMps = 2f, TimeoutSlack = 120f;
        /// <summary>Arrived and still seated this long after 0-XNPCCore's own hold: SC puts her out.</summary>
        private const float ExitGrace = 6f;
        /// <summary>A car put back beside her that has not appeared in this long: she walks (it stays in VehicleManager's list).</summary>
        private const float AppearSeconds = 30f;
        /// <summary>Gas cans in one stockpile Fuel unit when ammoGasCan has no packing value.</summary>
        private const float DefaultCansPerUnit = 200f;
        /// <summary>A car's snapshot larger than this is refused (its storage counts).</summary>
        private const int MaxSnapBytes = 2 * 1024 * 1024;

        // ------------------------------------------------------------------ session state ----

        /// <summary>One runner's car this session (never saved; kept per Member so a re-key keeps it).</summary>
        private sealed class Live
        {
            public int VehicleId = -1;
            public Vector3 CarPos;
            public float PhaseSince = -1f;
            public int ArrivalsBefore = -1;
            public Vector3 Goal;
            public RunLeg GoalLeg = RunLeg.None;
            public Vector3 ProgressPos;
            public float ProgressSince = -1f, DriveSince = -1f, DriveLimit, OutSince = -1f, StillSince = -1f, ArrivedAt = -1f;
            public bool Arrived, ServiceSeen;
            /// <summary>A copy SC put into VehicleManager's unloaded list, until a vehicle save that holds it has finished.</summary>
            public EntityCreationData Placed;
            public float PlacedAt = -1f;
            public ThreadManager.ThreadInfo SaveThread;
            public bool SaveStarted;
            /// <summary>Put back at home: the link goes with the confirm. False: beside her, she takes it on.</summary>
            public bool Home;
            /// <summary>The fuel settles once the car is back in the world (Placing -> found).</summary>
            public bool Settle;
            /// <summary>Review 7: the meters of the plan the drive on paper covered, fixed when the car was placed beside her.</summary>
            public float SettleDriven;
            /// <summary>Review 4: the placed copy was seen in the world (vanilla made it) - its going later is the world's business.</summary>
            public bool Appeared;
            /// <summary>Review 4: the placed copy left VehicleManager's lists without ever appearing - put back again; capped.</summary>
            public int Lost;
            /// <summary>The load's dedupe has looked at this member's snapshot.</summary>
            public bool Checked;
            public bool BloodMoonSaid;
            public float NextPlaceTry;
            /// <summary>Round RD2b: SC put the car beside her (CarSpot; round RD3: up to SpotWide away) - she boards at BoardReachLate from the first tick.</summary>
            public bool ReachLate;
            /// <summary>Round RD2b: ToCar's "no closer" line said for this phase; the nearest she came to the car, and when (-1: not yet).</summary>
            public bool WaitSaid;
            public float Nearest, NearestAt = -1f;
            /// <summary>Round RD2b: BeforeCapture's word on her seat, for the CHECKOUT line of the same frame (AtCaptureFrame).</summary>
            public string AtCapture;
            public int AtCaptureFrame = -1;
            /// <summary>
            /// Round RD2b: the car was put ahead of her re-create (HoldMaterialize) - her body waits for it (ArriveSince, at most
            /// ArriveWaitSeconds), then comes back at ArriveAt and is seated in the same tick (OnMaterialized). Only with Placing.
            /// </summary>
            public bool Arriving;
            public float ArriveSince = -1f;
            public Vector3 ArriveAt;
            /// <summary>Round RD2b: the last reason she could not come back driving (logged when it changes), and the next try after a failed one.</summary>
            public string ArriveWhy;
            public float NextArriveTry;
            /// <summary>Round RD2b: why a soft Board (AppearDriving) did not seat her, null when it did.</summary>
            public string SoftWhy;
            /// <summary>
            /// Round RD3: HoldMaterialize holds her re-create (no spot for the car near her yet; she stays on paper): since when, its
            /// last call (HoldGapSeconds without one: the hold starts over), the spots searched, the last search's tally, and since
            /// when a player has been within HoldCloseMeters of her (-1: nobody).
            /// </summary>
            public bool Holding;
            public float HoldSince = -1f, HoldLast = -1f, CloseSince = -1f;
            public int HoldTries;
            public string HoldWhy;
            /// <summary>Round RD3 (review N3): since when a player has been within HoldNearMeters of her paper position (-1: nobody).</summary>
            public float NearSince = -1f;
            /// <summary>Round RD3: online with the car on paper (BesideAgain) - the next look for a spot near her, and when its line was last said.</summary>
            public float NextBesideTry, BesideSaidAt = -1f;
            /// <summary>
            /// Round RD3 (review N9): BesideAgain's searches that found nothing in a row (each waits longer, up to BesideMaxWait),
            /// and where she was at the last one (moved BesideMoveMeters from it, the next search does not wait for that).
            /// </summary>
            public int BesideFails;
            public Vector3 BesideFrom;
            public float BesideLast = -1f;
            /// <summary>
            /// Round RD3 (review S3): since when searches for a spot beside her have refused spots only a player sees (-1: none
            /// lately) - after RunPopInMaxWait the view rule is dropped, as vanilla's pop-in rule is.
            /// </summary>
            public float SeenSince = -1f;
            /// <summary>
            /// Round RD3b (review N-b): when the last search beside her ran (SeenClock) - SeenSince expires after SeenGapSeconds
            /// without one, so a later encounter never starts with the view rule already given up.
            /// </summary>
            public float SeenLast = -1f;
        }

        private static readonly ConditionalWeakTable<Member, Live> lives = new ConditionalWeakTable<Member, Live>();
        private static readonly List<Member> scratch = new List<Member>();
        private static readonly List<string> recent = new List<string>();
        private static float nextTick;
        private static float cansPerUnit = -1f;
        private static int offers, drives, arrivals, faults, wrecks, checkouts, placed, saved, deduped, adopted, refused;

        private static Live L(Member m) { return lives.GetValue(m, k => new Live()); }

        /// <summary>World start and shutdown: the counters and the session's notes (the Live rows go with their Member objects).</summary>
        public static void Reset()
        {
            recent.Clear();
            nextTick = 0f;
            cansPerUnit = -1f;
            offers = drives = arrivals = faults = wrecks = checkouts = placed = saved = deduped = adopted = refused = 0;
            Unhook();
        }

        // ------------------------------------------------------------------ review 4: a placed car that leaves the world ----

        /// <summary>The world whose EntityUnloadedDelegates this listens to (Tick hooks it, Reset lets go).</summary>
        private static World hooked;

        private static void Hook(World w)
        {
            if (hooked == w) return;
            Unhook();
            w.EntityUnloadedDelegates += OnEntityUnloaded;          // fired BEFORE OnEntityUnload: the car and its stamp intact
            hooked = w;
        }

        private static void Unhook()
        {
            if (hooked != null) { try { hooked.EntityUnloadedDelegates -= OnEntityUnloaded; } catch (Exception) { } }
            hooked = null;
        }

        /// <summary>
        /// Any reason a car SC placed (and still holds a copy of) leaves the world - picked up, destroyed, its chunk unloaded: it was
        /// in the world, so it is the world's now (Appeared). Confirm then lets go of SC's copy instead of putting it back again.
        /// </summary>
        private static void OnEntityUnloaded(Entity e, EnumRemoveEntityReason reason)
        {
            try
            {
                EntityVehicle v = e as EntityVehicle;
                int c;
                string g;
                if (v == null || !ScCommunity.IsHost || !ScVehicleLend.TryStamp(v, out c, out g)) return;
                foreach (Member m in ScCommunities.AllMembers())
                {
                    Live l;
                    if (string.Equals(m.RunCar, g, StringComparison.Ordinal) && lives.TryGetValue(m, out l) && l.Placed != null) l.Appeared = true;
                }
            }
            catch (Exception ex)
            {
                ScLog.Once("rd2-vehicle-unload", ex);
            }
        }

        private static void Note(Member m, string line)
        {
            string s = "[rd2] " + (m != null ? m.Name + " [" + m.Id + "]: " : "") + line;
            ScLog.Out(s);
            recent.Add(DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + " " + s);
            while (recent.Count > 12) recent.RemoveAt(0);
        }

        // ------------------------------------------------------------------ the saved fields ----

        /// <summary>ScRegistry's runcar= value: phase:guid:x,y,z:yaw:prepaid:planned:drove (floats invariant; drove 1/0, round RD2b).</summary>
        internal static string WriteKey(Member m)
        {
            return ((int)m.RunCarPhase).ToString(CultureInfo.InvariantCulture) + ":" + (m.RunCar ?? "") + ":"
                   + F(m.RunCarHome.x) + "," + F(m.RunCarHome.y) + "," + F(m.RunCarHome.z) + ":" + F(m.RunCarYaw) + ":"
                   + F(m.RunCarPrepaid) + ":" + F(m.RunCarPlanned) + ":" + (m.RunCarDrove ? "1" : "0");
        }

        /// <summary>
        /// runcar= back (ScRegistry's member read): phase:guid:x,y,z:yaw:prepaid:planned:drove (WriteKey's seven fields; five, with
        /// no planned meters, read as 0; six, from before round RD2b, read drove as false). A value that does not parse leaves the
        /// fields as they were.
        /// </summary>
        internal static void ReadKey(Member m, string val)
        {
            if (m == null || string.IsNullOrEmpty(val)) return;
            string[] f = val.Split(':');
            int ph;
            if (f.Length < 5 || !int.TryParse(f[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out ph) || ph < 0 || ph > (int)RunCarPhase.Placing) return;
            string[] h = f[2].Split(',');
            float x, y, z, yaw, pre, plan = 0f;
            if (h.Length != 3 || !P(h[0], out x) || !P(h[1], out y) || !P(h[2], out z) || !P(f[3], out yaw) || !P(f[4], out pre)) return;
            if (f.Length > 5) P(f[5], out plan);
            m.RunCarPhase = (RunCarPhase)ph;
            m.RunCar = f[1];
            m.RunCarHome = new Vector3(x, y, z);
            m.RunCarYaw = yaw;
            m.RunCarPrepaid = Mathf.Max(0f, pre);
            m.RunCarPlanned = Mathf.Max(0f, plan);
            m.RunCarDrove = f.Length > 6 && f[6] == "1";
        }

        /// <summary>Review 7: carfuel= - guid:prepaid:driven (Member.RunCarFuelGuid ...).</summary>
        internal static string WriteFuelDue(Member m)
        {
            return (m.RunCarFuelGuid ?? "") + ":" + F(m.RunCarFuelPrepaid) + ":" + F(m.RunCarFuelDriven);
        }

        /// <summary>Review 7: carfuel= back; a value that does not parse leaves no settlement.</summary>
        internal static void ReadFuelDue(Member m, string val)
        {
            if (m == null || string.IsNullOrEmpty(val)) return;
            string[] f = val.Split(':');
            float pre, driven;
            if (f.Length != 3 || string.IsNullOrEmpty(f[0]) || !P(f[1], out pre) || !P(f[2], out driven)) return;
            m.RunCarFuelGuid = f[0];
            m.RunCarFuelPrepaid = Mathf.Max(0f, pre);
            m.RunCarFuelDriven = Mathf.Max(0f, driven);
        }

        private static string F(float v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }
        private static bool P(string s, out float v) { return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v); }

        /// <summary>The link and the car's fields back to none (the car itself is wherever it is).</summary>
        private static void ClearLink(Member m)
        {
            m.RunCar = "";
            m.RunCarPhase = RunCarPhase.None;
            m.RunCarSnap = "";
            m.RunCarHome = Vector3.zero;
            m.RunCarYaw = 0f;
            m.RunCarPrepaid = 0f;
            m.RunCarPlanned = 0f;
            m.RunCarDrove = false;
            Live l;
            if (lives.TryGetValue(m, out l))
            {
                l.VehicleId = -1;
                l.Placed = null;
                l.SaveThread = null;
                l.SaveStarted = false;
                l.Settle = false;
                l.Arriving = false;
            }
        }

        // ------------------------------------------------------------------ what the rest of SC asks ----

        /// <summary>A car goes with her (in the world or on paper): her pace is the car's.</summary>
        public static bool HasCar(Member m)
        {
            return m != null && !string.IsNullOrEmpty(m.RunCar) && m.RunCarPhase != RunCarPhase.None;
        }

        /// <summary>Her pace on paper (ScRunners' clock), straight-line meters per real second: RunCarMps with a car, else RunWalkMps.</summary>
        public static float Mps(Member m)
        {
            return HasCar(m) ? Mathf.Max(0.5f, ScConfig.RunCarMps) : Mathf.Max(0.1f, ScConfig.RunWalkMps);
        }

        /// <summary>ScRunners.LegGoal: while she walks to the car, the car.</summary>
        public static bool GoalOverride(Member m, out Vector3 goal)
        {
            goal = Vector3.zero;
            Live l;
            if (m == null || m.RunCarPhase != RunCarPhase.ToCar || !lives.TryGetValue(m, out l) || l.VehicleId < 0) return false;
            goal = l.CarPos;
            return true;
        }

        /// <summary>ScRunLoot.AtLeaveSite: the haul cap's multiplier (RunCarHaulMult with a car, else 1).</summary>
        public static float HaulMult(Member m)
        {
            return HasCar(m) ? Mathf.Max(1f, ScConfig.RunCarHaulMult) : 1f;
        }

        /// <summary>ScVehicleLend's panel: the name of the runner of community cid whose run has the car with this guid, "" for none.</summary>
        internal static string RunnerOf(int cid, string guid)
        {
            if (string.IsNullOrEmpty(guid)) return "";
            CommunityState cs = ScCommunities.ById(cid);
            if (cs == null) return "";
            foreach (Member m in cs.Members.Values)
                if (string.Equals(m.RunCar, guid, StringComparison.Ordinal) && m.RunCarPhase != RunCarPhase.None) return m.Name ?? "";
            return "";
        }

        /// <summary>ScVehicleLend's panel: the cars SC holds for community cid's runners that are in no vehicle list (on paper with her).</summary>
        internal static void AddCheckedOut(int cid, HashSet<string> seen, List<ScVehicleLend.LentCar> into)
        {
            CommunityState cs = ScCommunities.ById(cid);
            if (cs == null) return;
            World w = ScCommunity.World;
            ulong now = w != null ? w.worldTime : 0UL;
            foreach (Member m in cs.Members.Values)
            {
                if (string.IsNullOrEmpty(m.RunCarSnap) || string.IsNullOrEmpty(m.RunCar) || seen.Contains(m.RunCar)) continue;
                EntityCreationData ecd = ScRunners.Deserialize(m.RunCarSnap);
                if (ecd == null) continue;
                // round RD3 (review N1): a car on paper with a runner in the world is where her body is (was: its home spot)
                Vector3 at = m.RunCarHome;
                if (ScRunners.IsPhysical(m))
                {
                    if (m.Offline) at = ScRunners.VirtualPos(m, now);
                    else if (m.RunCarPhase != RunCarPhase.None)
                    {
                        EntityAlive body = ScCommunity.FindNpc(m.Id);
                        if (body != null) at = body.position;
                    }
                }
                into.Add(new ScVehicleLend.LentCar
                {
                    Class = EntityClass.GetEntityClassName(ecd.entityClass), Loaded = false,
                    X = Mathf.RoundToInt(at.x), Z = Mathf.RoundToInt(at.z), Runner = HasCar(m) ? m.Name ?? "" : ""
                });
            }
        }

        // ------------------------------------------------------------------ the offer ----

        /// <summary>A lent car a send may take, with its name for the lines.</summary>
        public sealed class Offer
        {
            internal EntityVehicle V;
            internal string Guid;
            internal string Name;
            /// <summary>Its entity class name: a localization key for the tells (ScCommunity.LocArg).</summary>
            internal string ClassName;
        }

        /// <summary>
        /// The lent car this runner would take now (see the file's top), or null with why in the log. For ScRuns.Send (before the
        /// site is picked) and SendPhysicalTo (a mining run).
        /// </summary>
        public static Offer Find(Member m, EntityAlive npc)
        {
            try
            {
                if (!ScConfig.ResidentDrivers || m == null || npc == null) return null;
                World w = ScCommunity.World;
                VehicleManager vm = VehicleManager.Instance;
                if (w == null || vm == null) return null;
                string why = null;
                if (!ScResidentDrive.CanDrive) why = "0-XNPCCore's drive is not bound (" + ScResidentDrive.BindReport() + ")";
                // review A: a car goes onto paper only through a registry write that lands - none can now, so no car at all
                else if (!ScRegistry.CanWriteNow) why = "the registry cannot be written now (blocked this session, no save directory, a save hold or shutting down)";
                else if (ScSiege.BloodMoonActive(w)) why = "a blood moon: no car leaves";
                else if (ScDriveTest.Avatar(npc) == null) why = "her body is not one of 0-XNPCCore's (it only seats and drives its own)";
                else if (npc.AttachedToEntity != null) why = "she sits in a vehicle already";
                var notes = new List<string>();
                Offer best = null;
                float bestSq = float.MaxValue;
                int lent = 0;
                if (why == null)
                {
                    Vector3 post = ScCommunity.PostCenter(m);
                    HashSet<string> taken = TakenGuids(m);
                    for (int i = 0; i < vm.vehiclesActive.Count; i++)
                    {
                        EntityVehicle v = vm.vehiclesActive[i];
                        int c;
                        string g, lender;
                        if (v == null || !ScVehicleLend.TryStamp(v, out c, out g, out lender) || c != m.CommunityId) continue;
                        lent++;
                        string no = Unfit(v, lender, g, post, taken);
                        if (no != null) { notes.Add(Name(v) + " (" + no + ")"); continue; }
                        float sq = (v.position - npc.position).sqrMagnitude;
                        if (sq < bestSq) { bestSq = sq; best = new Offer { V = v, Guid = g, Name = Name(v), ClassName = EntityClass.GetEntityClassName(v.entityClass) }; }
                    }
                    if (best == null) why = lent == 0 ? "no car lent to her community is loaded" : "none fits";
                }
                if (best == null)
                {
                    if (lent > 0 || why.IndexOf("no car lent", StringComparison.Ordinal) < 0)
                        Note(m, "no car for this run - " + why + (notes.Count > 0 ? ": " + string.Join("; ", notes.ToArray()) : "") + " - she walks");
                    return null;
                }
                offers++;
                return best;
            }
            catch (Exception e)
            {
                ScLog.Once("rd2-find", e);
                return null;
            }
        }

        /// <summary>A mining run (its spot picked at the walking distance): Find, and the fuel for dist; null: she walks.</summary>
        public static Offer FindFor(Member m, EntityAlive npc, float dist)
        {
            Offer o = Find(m, npc);
            return o != null && FuelFits(m, o, dist) ? o : null;
        }

        /// <summary>Why this lent car may not go on a run now (null: it may).</summary>
        private static string Unfit(EntityVehicle v, string lender, string guid, Vector3 post, HashSet<string> taken)
        {
            if (v.IsDead() || v.vehicle == null) return "destroyed";
            if (ScResidentDrive.KindOf(v) != ScResidentDrive.Kind.Ground) return "not a ground vehicle with 4 or more wheels";
            if (!ScVehicleLend.LenderOwns(v, lender)) return "it changed hands since it was lent";
            if (taken.Contains(guid)) return "another runner has it";
            float d = ScRunners.XZ(v.position, post);
            if (d > PickRadius) return Mathf.RoundToInt(d) + " m from her post, over " + PickRadius.ToString("0", CultureInfo.InvariantCulture);
            float hp = v.vehicle.GetHealthPercent();
            if (hp < MinHealth) return "health " + Pct(hp) + ", under " + Pct(MinHealth);
            if (!v.vehicle.HasEnginePart()) return "no engine";
            if (UsesFuel() && v.vehicle.GetMaxFuelLevel() <= 0f) return "no working fuel tank";
            for (int i = 0; i < v.GetAttachMaxCount(); i++) if (v.GetAttached(i) != null) return "someone sits in it";
            return null;
        }

        /// <summary>The guids every other runner's car link holds (any community: a guid is one car).</summary>
        private static HashSet<string> TakenGuids(Member except)
        {
            var s = new HashSet<string>(StringComparer.Ordinal);
            foreach (Member o in ScCommunities.AllMembers())
                if (!ReferenceEquals(o, except) && !string.IsNullOrEmpty(o.RunCar)) s.Add(o.RunCar);
            return s;
        }

        /// <summary>ScRuns.PickDestination's max for a send: RunCarMaxDist with a car on offer (never under RunMaxDist), else RunMaxDist.</summary>
        public static int MaxDist(Offer o)
        {
            return o != null ? Math.Max(ScConfig.RunMaxDist, ScConfig.RunCarMaxDist) : ScConfig.RunMaxDist;
        }

        // ------------------------------------------------------------------ fuel ----

        /// <summary>The server burns vehicle fuel at all (EntityVehicle.VehicleFuelUsageModifier over 0).</summary>
        private static bool UsesFuel() { return EntityVehicle.VehicleFuelUsageModifier > 0f; }

        /// <summary>
        /// Meters one vehicle fuel unit drives at speed (VPEngine.Update: dt x speed / (fuelKmPerL x 1000) x EffectFuelUsePer a
        /// second), float.MaxValue when the server burns none. An engine that names no fuelKmPerL counts as the 4x4's 0.1.
        /// </summary>
        internal static float MetersPerUnit(EntityVehicle v)
        {
            if (!UsesFuel() || v == null || v.vehicle == null) return float.MaxValue;
            float use = v.vehicle.EffectFuelUsePer > 0f ? v.vehicle.EffectFuelUsePer : EntityVehicle.VehicleFuelUsageModifier;
            VPEngine eng = v.vehicle.FindPart("engine") as VPEngine;
            float kmpl = eng != null && eng.fuelKmPerL > 0f ? eng.fuelKmPerL : 0.1f;
            return kmpl * 1000f / Mathf.Max(0.0001f, use);
        }

        /// <summary>Vehicle fuel units in one stockpile Fuel unit: its gas cans (PointsPerBundle[Fuel] points at ammoGasCan's value) / 25.</summary>
        internal static float UnitsPerStock()
        {
            if (cansPerUnit <= 0f)
            {
                cansPerUnit = DefaultCansPerUnit;
                try
                {
                    long each = ScCategories.MilliEach(ItemClass.GetItemClass("ammoGasCan", true));
                    if (each > 0) cansPerUnit = Mathf.Max(1f, ScConfig.PointsPerBundle[(int)Resource.Fuel] * (float)ScCategories.MilliPerPoint / each);
                }
                catch (Exception e) { ScLog.Once("rd2-cans", e); }
            }
            return cansPerUnit / EntityVehicle.cFuelItemScale;
        }

        /// <summary>
        /// The fuel a round trip of dist straight-line meters each way needs, and the stockpile units it takes beyond the tank
        /// (her community's scope). False with why: the tank cannot hold it, or tank plus stockpile fall short.
        /// </summary>
        private static bool FuelFor(Offer o, float dist, out int stock, out float need, out string why)
        {
            stock = 0;
            need = 0f;
            why = null;
            float mpu = MetersPerUnit(o.V);
            if (mpu == float.MaxValue) return true;
            need = 2f * dist * RoadFactor * FuelMargin / mpu;
            Vehicle veh = o.V.vehicle;
            float have = veh.GetFuelLevel(), max = veh.GetMaxFuelLevel();
            if (need > max) { why = "the trip needs " + F1(need) + " fuel and the tank holds " + F1(max); return false; }
            if (have >= need) return true;
            stock = Mathf.CeilToInt((need - have) / UnitsPerStock() - 1e-4f);
            int has = ScRegistry.Community.Get(Resource.Fuel);
            if (has < stock) { why = "the tank has " + F1(have) + " of " + F1(need) + " and the stockpile " + has + " Fuel of the " + stock + " it would take"; return false; }
            return true;
        }

        /// <summary>
        /// ScRuns.Send: the car's fuel covers a site dist meters away (no change made). False: she walks - the caller picks the
        /// site again at the walking distance.
        /// </summary>
        public static bool FuelFits(Member m, Offer o, float dist)
        {
            if (o == null || o.V == null) return false;
            int stock;
            float need;
            string why;
            using (ScRegistry.Use(m))
            {
                if (FuelFor(o, dist, out stock, out need, out why)) return true;
            }
            Note(m, "fuel short for " + Mathf.RoundToInt(dist) + " m out with " + o.Name + ": " + why + " - she walks");
            refused++;
            return false;
        }

        // ------------------------------------------------------------------ the send ----

        /// <summary>
        /// ScRuns.SendPhysicalTo, after her snapshot, before BeginLeg (which reads Mps): the car is hers for this run - the tank
        /// topped up from the stockpile, the link made, she walks to it. False (logged): she walks, nothing changed.
        /// </summary>
        internal static bool Take(Member m, EntityAlive npc, Offer o, float dist)
        {
            try
            {
                if (m == null || o == null || o.V == null || o.V.IsDead() || o.V.vehicle == null) return false;
                if (!ScRegistry.CanWriteNow) { Note(m, "the registry cannot be written now - no car for this run, she walks"); return false; }   // review A
                if (Unfit(o.V, Lender(o.V), o.Guid, ScCommunity.PostCenter(m), TakenGuids(m)) != null) return false;
                ApplyFuelDue(o.V, o.Guid);                                       // review 7: a refund still owed to this car, first
                int stock;
                float need;
                string why;
                Vehicle veh = o.V.vehicle;
                using (ScRegistry.Use(m))
                {
                    if (!FuelFor(o, dist, out stock, out need, out why)) { Note(m, "fuel short at the send: " + why + " - she walks"); refused++; return false; }
                    // review 11: never more stockpile units than the tank has room for (the last one may still fill it part way)
                    int room = Mathf.Max(0, Mathf.CeilToInt((veh.GetMaxFuelLevel() - veh.GetFuelLevel()) / UnitsPerStock() - 1e-4f));
                    if (stock > room) stock = room;
                    if (stock > 0)
                    {
                        float before = veh.GetFuelLevel();
                        ScRegistry.Community.Add(Resource.Fuel, -stock);
                        veh.AddFuel(Mathf.Min(stock * UnitsPerStock(), veh.GetMaxFuelLevel() - before));
                        o.V.SendSyncData(4);                   // the item stack (fuel, health): nobody sits in it (Unfit)
                        Note(m, "topped up " + o.Name + " from the stockpile: " + stock + " Fuel, " + F1(before) + " -> " + F1(veh.GetFuelLevel())
                                + " (the round trip needs about " + F1(need) + ")");
                    }
                }
                m.RunCar = o.Guid;
                m.RunCarPhase = RunCarPhase.ToCar;
                m.RunCarSnap = "";
                m.RunCarHome = o.V.position;
                m.RunCarYaw = o.V.rotation.y;
                m.RunCarPrepaid = 0f;
                m.RunCarPlanned = 0f;
                m.RunCarDrove = false;
                Live l = L(m);
                l.VehicleId = o.V.entityId;
                l.CarPos = o.V.position;
                SetPhase(m, l, RunCarPhase.ToCar, Time.unscaledTime);          // round RD2b: the per-phase flags reset too
                l.Placed = null;
                l.Checked = true;
                l.BloodMoonSaid = false;
                Note(m, "takes " + o.Name + " (entity " + o.V.entityId + ", " + Mathf.RoundToInt(Vector3.Distance(npc.position, o.V.position)) + " m from her, fuel "
                        + Pct(veh.GetFuelPercent()) + ", health " + Pct(veh.GetHealthPercent()) + ") for a site " + Mathf.RoundToInt(dist) + " m away - walking to it");
                return true;
            }
            catch (Exception e)
            {
                ScLog.Once("rd2-take", e);
                return false;
            }
        }

        /// <summary>
        /// Review 10: ScRuns.SendPhysicalTo threw after Take - the run is undone (ClearRun drops the link); the fuel the stockpile put
        /// in the tank stays there (the owner's), logged with what the tank holds now.
        /// </summary>
        internal static void NoteSendFailed(Member m, Offer o)
        {
            try
            {
                if (m == null || o == null || o.V == null || o.V.vehicle == null || !string.Equals(m.RunCar, o.Guid, StringComparison.Ordinal)) return;
                Note(m, "the send failed after she took " + o.Name + " - the run is undone; its tank keeps " + F1(o.V.vehicle.GetFuelLevel()) + " of "
                        + F1(o.V.vehicle.GetMaxFuelLevel()) + " fuel (a top-up from the stockpile stays in it)");
            }
            catch (Exception e)
            {
                ScLog.Once("rd2-send-failed", e);
            }
        }

        // ------------------------------------------------------------------ online: the legs ----

        /// <summary>
        /// ScRunners.OnlineTick, every second, after HurtCheck: the car's part. True: hold the leg switch (she walks to the car or
        /// drives); ScRunners also leaves the A* line, the watchdog and the periodic snapshot while she sits in a vehicle.
        /// </summary>
        public static bool OnlineStep(World w, EntityPlayer player, Member m, EntityAlive npc, ulong now, float t)
        {
            if (m == null || npc == null || string.IsNullOrEmpty(m.RunCar)) return false;
            try
            {
                Live l = L(m);
                switch (m.RunCarPhase)
                {
                    case RunCarPhase.ToCar: return ToCar(w, m, npc, l, t);
                    case RunCarPhase.Driving: return Driving(w, m, npc, l, t);
                    case RunCarPhase.Parked: Parked(m, npc, l, t); return m.RunCarPhase == RunCarPhase.ToCar;
                    case RunCarPhase.Placing: Placing(w, m, npc, l, t); return false;
                    case RunCarPhase.Out:
                        // online with the car still on paper (the re-create found no spot for it near her). Round RD3: it stays on
                        // paper with her while she walks, and a spot near her is looked for again (BesideAgain) - before, it went
                        // home here at once, mid-run
                        if (string.IsNullOrEmpty(m.RunCarSnap)) { Note(m, "a checked-out car with no snapshot - the link drops"); ClearLink(m); }
                        else if (l.Placed == null) BesideAgain(w, m, npc, l, t);
                        return false;
                }
            }
            catch (Exception e)
            {
                ScLog.Once("rd2-online-" + m.Id, e);
                // round RD3 (review S2): while SC holds the car's snapshot (on paper with her, or put out and not yet held by a
                // vehicle save) it is the car's only sure copy - a fault never drops the link then (Drop's ClearLink would empty
                // it): logged, the next look waits
                if (!string.IsNullOrEmpty(m.RunCarSnap))
                {
                    Live kept = L(m);
                    kept.NextBesideTry = t + BesideMaxWait;
                    if (kept.BesideSaidAt < 0f || t - kept.BesideSaidAt >= OutSaySeconds)
                    {
                        kept.BesideSaidAt = t;
                        Note(m, "an error (" + e.GetType().Name + ") with her car " + m.RunCarPhase + " - SC keeps its copy and the link, tried again later");
                    }
                    return false;
                }
                Fault(m, npc, Car(m), "an error (" + e.GetType().Name + ")", "scRunCarWhyFault");
            }
            return false;
        }

        /// <summary>She walks to the car; in reach she boards. See the file's top.</summary>
        private static bool ToCar(World w, Member m, EntityAlive npc, Live l, float t)
        {
            EntityVehicle v = Car(m);
            if (l.PhaseSince < 0f) l.PhaseSince = t;
            if (v == null) { Drop(m, npc, null, "the car is gone (taken, picked up or unloaded)", null); return false; }
            if (v.IsDead()) { Wreck(m, npc, v); return false; }
            l.CarPos = v.position;
            bool home = m.RunLeg == RunLeg.Outbound;
            if (m.RunLeg == RunLeg.AtSite) { SetPhase(m, l, RunCarPhase.Parked, t); return false; }
            if (m.RunLeg != RunLeg.Outbound && m.RunLeg != RunLeg.Inbound) { Drop(m, npc, v, "her run is past the drive (" + m.RunLeg + ")", null); return false; }
            float d = ScRunners.XZ(npc.position, v.position);
            // round RD3 (review N4): a car SC put out for her mid-run (ReachLate) is away from home on the way out too - its
            // owner is told when she leaves it (Drop tells only when it is away from home)
            string awayWhy = home && !l.ReachLate ? null : "scRunCarWhyFault";
            if (d > CheckoutReach) { Drop(m, npc, v, "the car is " + Mathf.RoundToInt(d) + " m from her (moved?)", awayWhy); return false; }
            Entity seat = v.GetAttached(0);
            if (seat != null && seat != npc) { Drop(m, npc, v, "someone else sits in the driver's seat", null); return false; }
            if (ScSiege.BloodMoonActive(w))
            {
                if (home) { Drop(m, npc, v, "a blood moon: no car leaves - she walks", null); return false; }
                if (!l.BloodMoonSaid) { l.BloodMoonSaid = true; Note(m, "waits by " + Name(v) + " at the site until the blood moon is over"); }
                l.PhaseSince = t;                                        // the give-up clock waits with her
                return true;
            }
            // round RD2b: a car SC put beside her (ReachLate) is in reach from the first tick - before, she had to walk the 6-12 m
            // to BoardReach, and a step planned toward the site while it was being put back could keep her away for the 30 s
            bool late = l.ReachLate || t - l.PhaseSince >= BoardLateSeconds;
            float reach = late ? BoardReachLate : BoardReach;
            if (d <= reach)
            {
                if (d > BoardReach)
                    Note(m, "gets in from " + Mathf.RoundToInt(d) + " m (" + (l.ReachLate ? "the car was put beside her" : "not within " + BoardReach.ToString("0", CultureInfo.InvariantCulture)
                            + " m after " + BoardLateSeconds.ToString("0", CultureInfo.InvariantCulture) + " s") + ")");
                Board(w, m, npc, v, l, t);
                return m.RunCarPhase == RunCarPhase.Driving;
            }
            // round RD2b: what she waits for, once a phase, when she has come no closer to the car (by a meter) for WaitNoteSeconds -
            // its own clock: the runners' watchdog restarts its progress clock while she fights
            if (l.NearestAt < 0f || d < l.Nearest - 1f) { l.Nearest = d; l.NearestAt = t; }
            if (!l.WaitSaid && t - l.NearestAt >= WaitNoteSeconds)
            {
                l.WaitSaid = true;
                Note(m, "no closer to " + Name(v) + " for " + Mathf.RoundToInt(t - l.NearestAt) + " s (" + Mathf.RoundToInt(d) + " m, reach "
                        + reach.ToString("0", CultureInfo.InvariantCulture) + " m, " + Mathf.RoundToInt(t - l.PhaseSince) + " s on the way to it): " + ScRunners.WalkState(m, npc));
            }
            if (t - l.PhaseSince > BoardGiveUpSeconds)
            {
                Drop(m, npc, v, "could not reach the car in " + BoardGiveUpSeconds.ToString("0", CultureInfo.InvariantCulture) + " s (" + Mathf.RoundToInt(d) + " m off"
                     + (l.ReachLate ? ", SC put it there for her" : "") + ")", awayWhy);
                return false;
            }
            return true;
        }

        /// <summary>
        /// The board, in one tick: the checks, the role, seat 0, the trip. Any refusal: she walks, the car stays. Round RD2b, soft
        /// (her body made this tick, AppearDriving): a seat or a trip refused leaves her in ToCar instead (SoftWhy says why) - the
        /// next tick's board decides as after any re-create.
        /// </summary>
        private static void Board(World w, Member m, EntityAlive npc, EntityVehicle v, Live l, float t, bool soft = false)
        {
            l.SoftWhy = null;
            bool fromSite = m.RunLeg == RunLeg.Inbound;
            string tellWhy = fromSite ? "scRunCarWhyFault" : null;
            float hp = v.vehicle.GetHealthPercent();
            if (hp < MinHealth) { Drop(m, npc, v, "the car's health is " + Pct(hp) + ", under " + Pct(MinHealth) + ": it does not set off", fromSite ? "scRunCarWhyDamaged" : null); return; }
            Vector3 goal = fromSite ? m.RunCarHome : ScRunners.C(m.LegTo);
            float dist = ScRunners.XZ(v.position, goal);
            if (fromSite && dist < 30f) { Home(m, npc, v, "the car is home already"); return; }
            if (fromSite)
            {
                float mpu = MetersPerUnit(v);
                float need = mpu == float.MaxValue ? 0f : dist * RoadFactor / mpu;
                if (need > v.vehicle.GetFuelLevel()) { Drop(m, npc, v, "fuel " + F1(v.vehicle.GetFuelLevel()) + ", the way home needs about " + F1(need), "scRunCarWhyFuel"); return; }
            }
            if (!ScConfig.ResidentDrivers) { Drop(m, npc, v, "ResidentDrivers is off (blocks.xml)", tellWhy); return; }
            if (!ScResidentDrive.CanDrive) { Drop(m, npc, v, "0-XNPCCore's drive is not bound (" + ScResidentDrive.BindReport() + ")", tellWhy); return; }
            int before = ScResidentDrive.Arrivals(v.entityId);
            string how = "?", say = null, sayKey = null;
            bool ok;
            try
            {
                ScResidentDrive.GiveRole(npc, "a supply run's car (round RD2)");
                bool seated = ScResidentDrive.Seat(npc, v, 0, out how) && npc.AttachedToEntity == v && v.FindAttachSlot(npc) == 0;
                if (!seated)
                {
                    if (npc.AttachedToEntity != null) ScResidentDrive.Exit(npc, "sc-run-seat");
                    ScResidentDrive.ReleaseRole(npc.entityId, npc, "run car: not seated (round RD2)");
                    if (soft) { l.SoftWhy = "could not be seated in the driver's seat at once (" + how + ")"; return; }
                    Drop(m, npc, v, "could not be seated in the driver's seat (" + how + ")", tellWhy);
                    return;
                }
                ok = ScResidentDrive.DriveTo(npc, goal, out say, out sayKey);
            }
            catch (Exception e)
            {
                ScLog.Once("rd2-board", e);
                try { if (npc.AttachedToEntity != null) ScResidentDrive.Exit(npc, "sc-run-error"); } catch (Exception) { }
                ScResidentDrive.ReleaseRole(npc.entityId, npc, "run car: the board failed (round RD2)");
                if (soft) { l.SoftWhy = "the board failed at once: " + e.GetType().Name; return; }
                Drop(m, npc, v, "the board failed: " + e.GetType().Name, tellWhy);
                return;
            }
            if (!ok)
            {
                ScResidentDrive.Exit(npc, "sc-run-refused");
                ScResidentDrive.ReleaseRole(npc.entityId, npc, "run car: the drive was refused (round RD2)");
                if (soft) { l.SoftWhy = "0-XNPCCore refused the drive at once: \"" + (say ?? "") + "\" (" + (sayKey ?? "no key") + ")"; return; }
                Drop(m, npc, v, "0-XNPCCore refused the drive: \"" + (say ?? "") + "\" (" + (sayKey ?? "no key") + ")", tellWhy);
                return;
            }
            if (npc.getNavigator() != null) npc.getNavigator().clearPath();
            l.VehicleId = v.entityId;
            l.Goal = goal;
            l.GoalLeg = m.RunLeg;
            l.ArrivalsBefore = before;
            l.Arrived = false;
            l.ServiceSeen = false;
            l.ArrivedAt = l.OutSince = l.StillSince = -1f;
            l.DriveSince = l.ProgressSince = t;
            l.ProgressPos = v.position;
            l.DriveLimit = dist / MinDriveMps + TimeoutSlack;
            SetPhase(m, l, RunCarPhase.Driving, t);
            drives++;
            ScRegistry.SaveAtomic();
            Note(m, "drives " + Name(v) + " " + Mathf.RoundToInt(dist) + " m to " + (fromSite ? "home" : m.RunDestName) + " " + World.worldToBlockPos(goal)
                    + " (\"" + (say ?? "") + "\", seated by " + how + ", ArrivalCount " + before + ", fuel " + Pct(v.vehicle.GetFuelPercent())
                    + ", health " + Pct(v.vehicle.GetHealthPercent()) + (ScResidentDrive.Servicing(npc.entityId) ? ", servicing it first" : "") + ")");
        }

        /// <summary>She drives: the arrival, the faults, a leg that changed under her. See the file's top.</summary>
        private static bool Driving(World w, Member m, EntityAlive npc, Live l, float t)
        {
            EntityVehicle v = Car(m);
            if (v == null) { Drop(m, npc, null, "the car is gone mid-drive", null); return false; }
            if (v.IsDead()) { Wreck(m, npc, v); return false; }
            l.CarPos = v.position;
            bool seated = npc.AttachedToEntity == v;
            int count = ScResidentDrive.Arrivals(v.entityId);
            bool servicing = ScResidentDrive.Servicing(npc.entityId);
            if (servicing && !l.ServiceSeen) { l.ServiceSeen = true; Note(m, "0-XNPCCore services " + Name(v) + " before the trip (gas cans or repair kits in her bag) - not a fault"); }
            if (!l.Arrived && l.ArrivalsBefore >= 0 && count > l.ArrivalsBefore)
            {
                l.Arrived = true;
                l.ArrivedAt = t;
                arrivals++;
                Note(m, "ARRIVED: ArrivalCount " + l.ArrivalsBefore + " -> " + count + ", " + Mathf.RoundToInt(ScRunners.XZ(v.position, l.Goal)) + " m from the goal after "
                        + Mathf.RoundToInt(t - l.DriveSince) + " s, fuel " + Pct(v.vehicle.GetFuelPercent()) + ", health " + Pct(v.vehicle.GetHealthPercent()));
            }
            if (l.Arrived)
            {
                if (!seated) { Arrived(m, npc, v, l, "got out by herself " + Mathf.RoundToInt(t - l.ArrivedAt) + " s after the arrival"); return false; }
                if (t - l.ArrivedAt > ScResidentDrive.HoldReleaseSeconds + ExitGrace)
                {
                    ScResidentDrive.Exit(npc, "sc-run-arrived");
                    Arrived(m, npc, v, l, "still seated " + Mathf.RoundToInt(t - l.ArrivedAt) + " s after the arrival - put out");
                    return false;
                }
                return true;
            }
            // the leg changed under her (a recall, hurt): the new goal
            if (m.RunLeg != l.GoalLeg && (m.RunLeg == RunLeg.Inbound || m.RunLeg == RunLeg.Outbound) && seated)
            {
                Vector3 goal = m.RunLeg == RunLeg.Inbound ? m.RunCarHome : ScRunners.C(m.LegTo);
                string say, sayKey;
                int before = count;
                if (!ScResidentDrive.DriveTo(npc, goal, out say, out sayKey))
                {
                    Fault(m, npc, v, "the new goal (" + m.RunLeg + ") was refused: \"" + (say ?? "") + "\"", "scRunCarWhyFault");
                    return false;
                }
                Note(m, "her leg changed to " + m.RunLeg + " - drives to " + World.worldToBlockPos(goal) + " instead (\"" + (say ?? "") + "\")");
                l.Goal = goal;
                l.GoalLeg = m.RunLeg;
                l.ArrivalsBefore = before;
                l.DriveSince = l.ProgressSince = t;
                l.ProgressPos = v.position;
                l.DriveLimit = ScRunners.XZ(v.position, goal) / MinDriveMps + TimeoutSlack;
                ScRegistry.SaveAtomic();
                return true;
            }
            if (!seated)
            {
                if (servicing) { l.OutSince = -1f; return true; }
                if (l.OutSince < 0f) l.OutSince = t;
                else if (t - l.OutSince > FaultGrace) { Fault(m, npc, v, "out of the seat with no arrival (ArrivalCount " + count + ")", "scRunCarWhyFault"); return false; }
                return true;
            }
            l.OutSince = -1f;
            if (!ScDrivers.Driving(npc) && !servicing)
            {
                if (l.StillSince < 0f) l.StillSince = t;
                else if (t - l.StillSince > FaultGrace) { Fault(m, npc, v, "the trip ended without an arrival", "scRunCarWhyStuck"); return false; }
            }
            else l.StillSince = -1f;
            if (ScRunners.XZ(v.position, l.ProgressPos) >= StallMeters) { l.ProgressPos = v.position; l.ProgressSince = t; }
            else if (!servicing && t - l.ProgressSince > StallSeconds)
            {
                Fault(m, npc, v, "no " + StallMeters.ToString("0", CultureInfo.InvariantCulture) + " m of progress in " + StallSeconds.ToString("0", CultureInfo.InvariantCulture) + " s", "scRunCarWhyStuck");
                return false;
            }
            if (t - l.DriveSince > l.DriveLimit)
            {
                Fault(m, npc, v, "the drive took over " + Mathf.RoundToInt(l.DriveLimit) + " s", "scRunCarWhyStuck");
                return false;
            }
            return true;
        }

        /// <summary>She is out after an arrival: the role off; at the site the car is Parked, at home the link ends.</summary>
        private static void Arrived(Member m, EntityAlive npc, EntityVehicle v, Live l, string how)
        {
            ScResidentDrive.ReleaseRole(npc.entityId, npc, "run car: arrived (round RD2)");
            if (l.GoalLeg == RunLeg.Inbound) { Home(m, npc, v, how); return; }
            SetPhase(m, l, RunCarPhase.Parked, Time.unscaledTime);
            ScRegistry.SaveAtomic();
            Note(m, how + " - " + Name(v) + " is parked by " + m.RunDestName + ", " + Mathf.RoundToInt(ScRunners.XZ(npc.position, ScRunners.C(m.LegTo))) + " m from the site's edge; she walks the rest");
        }

        /// <summary>The car is back near home: the link ends (it stays where it stopped).</summary>
        private static void Home(Member m, EntityAlive npc, EntityVehicle v, string how)
        {
            if (npc != null) ScResidentDrive.ReleaseRole(npc.entityId, npc, "run car: home (round RD2)");
            Note(m, how + " - " + Name(v) + " is back near home at " + World.worldToBlockPos(v.position) + " (fuel " + Pct(v.vehicle.GetFuelPercent())
                    + ", health " + Pct(v.vehicle.GetHealthPercent()) + "); she walks in");
            ClearLink(m);
            ScRegistry.SaveAtomic();
        }

        /// <summary>Parked by the site: leaving it she walks back to the car.</summary>
        private static void Parked(Member m, EntityAlive npc, Live l, float t)
        {
            if (m.RunLeg == RunLeg.Inbound)
            {
                EntityVehicle v = Car(m);
                if (v == null) { Drop(m, npc, null, "the parked car is gone (taken or picked up)", null); return; }
                SetPhase(m, l, RunCarPhase.ToCar, t);
                l.CarPos = v.position;
                l.BloodMoonSaid = false;
                ScRunners.FreshWalk(m, npc, t);                                          // round RD2b: no step left from the site's wander
                Note(m, "heads back to " + Name(v) + " (" + Mathf.RoundToInt(ScRunners.XZ(npc.position, v.position)) + " m) to drive home");
                return;
            }
            if (m.RunLeg == RunLeg.Back || m.RunLeg == RunLeg.None)
            {
                EntityVehicle v = Car(m);
                Drop(m, npc, v, "her run is past the drive (" + m.RunLeg + ") with the car parked", v != null && !NearHome(m, v.position) ? "scRunCarWhyFault" : null);
            }
        }

        /// <summary>Put back beside her: once it is in the world, the fuel settles and she takes it on.</summary>
        private static void Placing(World w, Member m, EntityAlive npc, Live l, float t)
        {
            EntityVehicle v = FindLive(m.RunCar);
            if (v == null)
            {
                if (l.PlacedAt >= 0f && t - l.PlacedAt > AppearSeconds)
                {
                    // round RD3 (review S1): put out beside her and not made (its chunk's colliders are not in: on a server they are
                    // built only around entities) - while her run goes on it comes back onto paper with her and is put near her again
                    // (BesideAgain); before, it stayed out there and the link dropped, the owner not told
                    if (!l.Home && (m.RunLeg == RunLeg.Outbound || m.RunLeg == RunLeg.AtSite || m.RunLeg == RunLeg.Inbound) && BackOnPaper(m, l, npc, t))
                        return;
                    Note(m, "the car put back beside her did not appear in " + AppearSeconds.ToString("0", CultureInfo.InvariantCulture)
                            + " s - it stays in VehicleManager's list (it appears when its chunk's colliders are in); she walks");
                    if (l.Placed != null)
                    {
                        if (l.Settle) OweFuel(m, l.SettleDriven);                                   // review 7
                        l.Home = true; l.Settle = false; m.RunCarPhase = RunCarPhase.None;          // the confirm still runs, then the link goes
                    }
                    else
                    {
                        if (l.Settle) OweFuel(m, l.SettleDriven);                                   // round RD2b (N2): a vehicle save holds it, still unsettled
                        ClearLink(m);
                    }
                    ScRegistry.SaveAtomic();
                }
                return;
            }
            l.VehicleId = v.entityId;
            l.CarPos = v.position;
            Settle(m, v, l);
            RunCarPhase next = m.RunLeg == RunLeg.AtSite ? RunCarPhase.Parked : m.RunLeg == RunLeg.Outbound || m.RunLeg == RunLeg.Inbound ? RunCarPhase.ToCar : RunCarPhase.None;
            if (next == RunCarPhase.None) { Drop(m, npc, v, "her run is past the drive (" + m.RunLeg + ")", null); return; }
            SetPhase(m, l, next, t);
            if (next == RunCarPhase.ToCar)
            {
                // round RD2b: SC put it near her (CarSpot; round RD3: up to SpotWide away) - in reach from BoardReachLate, and her walk
                // heads for it now (a step planned toward the site while it was being put back walked her away from it for the 30 s
                // of BoardLateSeconds)
                l.ReachLate = true;
                ScRunners.FreshWalk(m, npc, t);
            }
            ScRegistry.SaveAtomic();
            Note(m, Name(v) + " is back in the world beside her (entity " + v.entityId + ", " + Mathf.RoundToInt(ScRunners.XZ(npc.position, v.position)) + " m) - "
                    + (next == RunCarPhase.Parked ? "parked by the site" : "she gets in"));
        }

        /// <summary>
        /// Round RD3 (review S1), Placing's AppearSeconds over for a car put out beside her while her run goes on: back onto paper
        /// with her - SC's own copy taken back out of VehicleManager's list (Unplace), else the list's copy adopted however far
        /// she has walked (a vehicle save already holds it: Adopt), else, in no list and never seen, SC's snapshot kept
        /// (KeepLost). BesideAgain puts it near her again. False: none of them applies (the old way: the link drops).
        /// </summary>
        private static bool BackOnPaper(Member m, Live l, EntityAlive npc, float t)
        {
            string why = "the car put out beside her was not made in " + AppearSeconds.ToString("0", CultureInfo.InvariantCulture) + " s";
            if (Unplace(m, l)) Note(m, why + " (its spot's colliders not in?) - on paper with her again, put near her again when there is room");
            else if (FindUnloaded(m.RunCar) != null)
            {
                Adopt(m, l, npc != null ? npc.position : ScRunners.Where(m), why, true);
                if (m.RunCarPhase != RunCarPhase.Out) return true;                  // Adopt dropped the link (its line says why; the car stays in the list)
            }
            else if (!l.Appeared && !string.IsNullOrEmpty(m.RunCarSnap) && Car(m) == null) KeepLost(m, l, why);
            else return false;
            l.NextBesideTry = t + OutRetrySeconds;
            l.BesideFails = 0;
            ScRegistry.SaveAtomic();
            return true;
        }

        /// <summary>
        /// The fuel the drive on paper used, settled on the car in the world: the planned route at the checkout less what is left
        /// from here, at RoadFactor; what was prepaid over it is given back, a shortfall burnt.
        /// </summary>
        private static void Settle(Member m, EntityVehicle v, Live l)
        {
            if (!l.Settle || v == null || v.vehicle == null) return;
            l.Settle = false;
            SettleFuel(m, v, m.RunCarPrepaid, l.SettleDriven, "");     // review 7: the meters fixed at the placement
            m.RunCarPrepaid = 0f;
            m.RunCarPlanned = 0f;
        }

        /// <summary>Settle's arithmetic on a car in the world: the prepaid fuel less the cost of the meters driven on paper, clamped to the tank.</summary>
        private static void SettleFuel(Member m, EntityVehicle v, float prepaid, float driven, string what)
        {
            try
            {
                float mpu = MetersPerUnit(v);
                float cost = mpu == float.MaxValue ? 0f : driven * RoadFactor / mpu;
                float adjust = prepaid - cost;
                Vehicle veh = v.vehicle;
                float before = veh.GetFuelLevel();
                float after = Mathf.Clamp(before + adjust, 0f, veh.GetMaxFuelLevel());
                if (Mathf.Abs(after - before) > 0.01f)
                {
                    veh.SetFuelLevel(after);
                    v.SendSyncData(4);                                       // nobody sits in it (the callers check)
                }
                Note(m, "fuel settled on " + Name(v) + what + ": drove about " + Mathf.RoundToInt(driven) + " m on paper (" + F1(cost) + " fuel), prepaid " + F1(prepaid)
                        + " -> " + F1(before) + " to " + F1(after));
            }
            catch (Exception e)
            {
                ScLog.Once("rd2-settle", e);
            }
        }

        /// <summary>
        /// Review 7: the car goes back without her (at home, or beside her before it appeared) - the fuel settlement it is owed (the
        /// prepaid less what the drive on paper cost, as Settle) waits on her record until the car is next in the world.
        /// </summary>
        private static void OweFuel(Member m, float driven)
        {
            // nothing owed: nothing prepaid and nothing driven, or the whole plan driven on what was prepaid for it (a run home in full)
            bool none = string.IsNullOrEmpty(m.RunCar) || (m.RunCarPrepaid <= 0f && driven <= 0f)
                        || (m.RunCarPrepaid > 0f && driven >= m.RunCarPlanned - 1f);
            if (none) { m.RunCarPrepaid = 0f; m.RunCarPlanned = 0f; return; }
            if (string.Equals(m.RunCarFuelGuid, m.RunCar, StringComparison.Ordinal))
            {
                m.RunCarFuelPrepaid += m.RunCarPrepaid;
                m.RunCarFuelDriven += driven;
            }
            else
            {
                if (!string.IsNullOrEmpty(m.RunCarFuelGuid))
                    Note(m, "an older fuel settlement for another car (" + m.RunCarFuelGuid.Substring(0, Math.Min(8, m.RunCarFuelGuid.Length)) + ") is dropped");
                m.RunCarFuelGuid = m.RunCar;
                m.RunCarFuelPrepaid = m.RunCarPrepaid;
                m.RunCarFuelDriven = driven;
            }
            Note(m, "her car's fuel settles when it is next in the world: prepaid " + F1(m.RunCarFuelPrepaid) + ", about " + Mathf.RoundToInt(m.RunCarFuelDriven) + " m driven on paper");
            m.RunCarPrepaid = 0f;
            m.RunCarPlanned = 0f;
        }

        /// <summary>
        /// Review 7: a car in the world (Sweep, Take): every settlement owed to it applied, once nobody sits in it (the sync would
        /// reset a driver's own copy). True when none is owed any more.
        /// </summary>
        private static bool ApplyFuelDue(EntityVehicle v, string guid)
        {
            if (v == null || v.vehicle == null || v.IsDead() || string.IsNullOrEmpty(guid)) return false;
            for (int i = 0; i < v.GetAttachMaxCount(); i++) if (v.GetAttached(i) != null) return false;
            bool any = false;
            foreach (Member o in ScCommunities.AllMembers())
            {
                if (!string.Equals(o.RunCarFuelGuid, guid, StringComparison.Ordinal)) continue;
                SettleFuel(o, v, o.RunCarFuelPrepaid, o.RunCarFuelDriven, " (owed since it went back)");
                o.RunCarFuelGuid = "";
                o.RunCarFuelPrepaid = 0f;
                o.RunCarFuelDriven = 0f;
                any = true;
            }
            if (any) ScRegistry.SaveAtomic();
            return true;
        }

        // ------------------------------------------------------------------ faults ----

        /// <summary>A drive that went wrong: the trip stopped, her out of the car, her role off; she walks, the car stays (the owner told).</summary>
        private static void Fault(Member m, EntityAlive npc, EntityVehicle v, string why, string tellWhy)
        {
            faults++;
            try { if (v != null) ScResidentDrive.StopTrip(v.entityId, "SC run car fault"); } catch (Exception e) { ScLog.Once("rd2-fault-stop", e); }
            try { if (npc != null && npc.AttachedToEntity != null) ScResidentDrive.Exit(npc, "sc-run-fault"); } catch (Exception e) { ScLog.Once("rd2-fault-exit", e); }
            Drop(m, npc, v, "FAULT: " + why, tellWhy);
        }

        /// <summary>The car is destroyed: a wreck - she walks on, the owner is told.</summary>
        private static void Wreck(Member m, EntityAlive npc, EntityVehicle v)
        {
            wrecks++;
            try { ScResidentDrive.StopTrip(v.entityId, "SC run car wrecked"); } catch (Exception) { }
            try { if (npc != null && npc.AttachedToEntity != null) ScResidentDrive.Exit(npc, "sc-run-wreck"); } catch (Exception) { }
            if (npc != null) ScResidentDrive.ReleaseRole(npc.entityId, npc, "run car: wrecked (round RD2)");
            Note(m, "WRECK: " + Name(v) + " is destroyed at " + World.worldToBlockPos(v.position) + " - she walks on");
            Vector3 post = ScCommunity.PostCenter(m);
            TellOwner(m, v, Lender(v), "scRunCarWrecked", m.Name, ScCommunity.LocArg(EntityClass.GetEntityClassName(v.entityClass)),
                      Mathf.RoundToInt(ScRunners.XZ(v.position, post)), ScCommunity.LocArg(DirKey(v.position.x - post.x, v.position.z - post.z)));
            ClearLink(m);
            ScRegistry.SaveAtomic();
        }

        /// <summary>
        /// The link drops and she walks; the car stays where it is (never moved, never removed). tellWhy: the owner is told (a reason
        /// key) when the car is away from home. Her role comes off in every case.
        /// </summary>
        private static void Drop(Member m, EntityAlive npc, EntityVehicle v, string why, string tellWhy)
        {
            if (npc != null && (ScResidentDrive.Holds(npc.entityId) || npc.AttachedToEntity != null))
            {
                try { if (npc.AttachedToEntity != null) ScResidentDrive.Exit(npc, "sc-run-drop"); } catch (Exception e) { ScLog.Once("rd2-drop-exit", e); }
                ScResidentDrive.ReleaseRole(npc.entityId, npc, "run car: she walks (round RD2)");
            }
            Note(m, why + (v != null ? " - " + Name(v) + " stays at " + World.worldToBlockPos(v.position) : "") + "; she walks");
            if (tellWhy != null && v != null && !NearHome(m, v.position))
            {
                Vector3 post = ScCommunity.PostCenter(m);
                TellOwner(m, v, Lender(v), "scRunCarLeft", m.Name, ScCommunity.LocArg(EntityClass.GetEntityClassName(v.entityClass)),
                          Mathf.RoundToInt(ScRunners.XZ(v.position, post)), ScCommunity.LocArg(DirKey(v.position.x - post.x, v.position.z - post.z)), ScCommunity.LocArg(tellWhy));
            }
            ClearLink(m);
            if (npc != null) ScRunners.ReplanFrom(m, npc.position, ScCommunity.World != null ? ScCommunity.World.worldTime : 0UL);     // on foot from here
            ScRegistry.SaveAtomic();
        }

        /// <summary>The lent car's owner (the stamp's lender, else the car's owner), online: told; offline: logged.</summary>
        private static void TellOwner(Member m, EntityVehicle v, string lender, string key, params object[] args)
        {
            try
            {
                string id = !string.IsNullOrEmpty(lender) ? lender : v != null && v.vehicle != null && v.vehicle.OwnerId != null ? v.vehicle.OwnerId.CombinedString : null;
                if (string.IsNullOrEmpty(id)) { Note(m, "the car has no owner to tell"); return; }
                List<EntityPlayer> all = ScPlayers.All;
                for (int i = 0; i < all.Count; i++)
                {
                    PlatformUserIdentifierAbs u = ScVehicleLend.UserOf(all[i]);
                    if (u == null || !string.Equals(u.CombinedString, id, StringComparison.Ordinal)) continue;
                    ScCommunity.TellKey(all[i], key, "ui_denied", args);
                    Note(m, "told the owner " + (all[i].PlayerDisplayName ?? "") + " (" + key + ")");
                    return;
                }
                Note(m, "the owner is not online - not told (" + key + ")");
            }
            catch (Exception e)
            {
                ScLog.Once("rd2-tell-owner", e);
            }
        }

        private static string DirKey(float dx, float dz)
        {
            int sector = Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(dx, dz) * Mathf.Rad2Deg, 360f) / 45f) % 8;   // 0 = north (+z), 2 = east (+x)
            string[] keys = { "scDirN", "scDirNE", "scDirE", "scDirSE", "scDirS", "scDirSW", "scDirW", "scDirNW" };
            return keys[sector];
        }

        // ------------------------------------------------------------------ the capture: out of the car, onto paper ----

        /// <summary>
        /// ScRunners.GoOffline and the chunk-unload capture, BEFORE her snapshot: no trip, out of the seat, the Driver role off (a
        /// snapshot never carries it). No removals.
        /// </summary>
        public static void BeforeCapture(Member m, EntityAlive npc)
        {
            if (m == null || npc == null) return;
            try
            {
                Live l;
                if (m.RunCarPhase == RunCarPhase.Driving && lives.TryGetValue(m, out l))
                {
                    // round RD2b: where she was, for the CHECKOUT line - the distance there is measured after the exit below, which
                    // puts her clear of the car's colliders (0-XNPCCore's ExitNow), so 2-5 m is a normal reading for a seated driver
                    EntityVehicle car = Car(m);
                    bool inSeat = car != null && npc.AttachedToEntity == car;
                    l.AtCapture = inSeat ? "she was at the wheel until the capture put her out"
                                : "she was OUT of the seat" + (l.OutSince >= 0f ? " for " + Mathf.RoundToInt(Time.unscaledTime - l.OutSince) + " s" : "")
                                  + (npc.AttachedToEntity != null ? " (in another vehicle)" : "");
                    l.AtCaptureFrame = Time.frameCount;
                    if (l.VehicleId >= 0) ScResidentDrive.StopTrip(l.VehicleId, "SC run captured");
                }
                if (npc.AttachedToEntity != null) ScResidentDrive.Exit(npc, "sc-run-capture");
            }
            catch (Exception e)
            {
                ScLog.Once("rd2-before-capture", e);
            }
            if (ScResidentDrive.Holds(npc.entityId)) ScResidentDrive.ReleaseRole(npc.entityId, npc, "run car: captured (round RD2)");
        }

        /// <summary>
        /// ScRunners.GoOffline, after her snapshot, before ReplanFrom (her pace) and the registry save: the car goes onto paper with
        /// her (RunCarSnap, the fuel for the rest of the route prepaid) or the link drops. Returns the car's entity id to remove
        /// once the registry is saved (AfterCapture), -1 for none.
        /// </summary>
        public static int Checkout(Member m, Vector3 at, string why)
        {
            if (m == null || string.IsNullOrEmpty(m.RunCar)) return -1;
            try
            {
                Live l = L(m);
                l.SeenSince = -1f;                   // round RD3b (review N-b): she leaves the world - the next encounter starts with the view rule
                switch (m.RunCarPhase)
                {
                    case RunCarPhase.None:
                    case RunCarPhase.Out:
                        return -1;
                    case RunCarPhase.Placing:
                        if (Unplace(m, l)) return -1;
                        // review N3: SC's placed copy left VehicleManager's list without ever appearing (a failed create) and the car
                        // is in no list now - SC's snapshot is the only car: it stays on paper with her (as Confirm keeps it), never
                        // dropped with the link
                        if (!l.Appeared && !string.IsNullOrEmpty(m.RunCarSnap) && Car(m) == null && FindUnloaded(m.RunCar) == null)
                        {
                            KeepLost(m, l, "at the capture (" + why + ")");
                            return -1;
                        }
                        break;
                }
                EntityVehicle v = Car(m);
                if (!ScRegistry.CanWriteNow)
                {
                    // review A: only the registry would carry the car off the world, and no write can land now - it stays, she walks
                    string no = "no checkout at the capture (" + why + "): the registry cannot be written now";
                    if (v != null) Drop(m, null, v, no, "scRunCarWhyFault");
                    else { Note(m, no + " - the car stays where it is; she walks"); ClearLink(m); }
                    return -1;
                }
                if (v == null)
                {
                    // not in the world: in VehicleManager's unloaded list (its chunk went first) - adopted, or the link drops
                    Adopt(m, l, at, why);
                    return -1;
                }
                return CheckoutLive(m, l, v, at, why);
            }
            catch (Exception e)
            {
                ScLog.Once("rd2-checkout", e);
                Note(m, "the checkout failed (" + e.GetType().Name + ") - the car stays in the world, she walks");
                ClearLink(m);
                return -1;
            }
        }

        /// <summary>A live car onto paper (Checkout, the offline resolve). The entity id to remove after the save, -1 none.</summary>
        private static int CheckoutLive(Member m, Live l, EntityVehicle v, Vector3 at, string why)
        {
            string no = null, tellWhy = null;
            if (v.IsDead()) { Wreck(m, null, v); return -1; }
            if (l.Settle) Settle(m, v, l);                                         // put back beside her and out again before she took it on
            for (int i = 0; i < v.GetAttachMaxCount() && no == null; i++)
            {
                Entity a = v.GetAttached(i);
                if (a != null && a.entityId != m.Id) no = "someone sits in it";
            }
            float d = ScRunners.XZ(v.position, at);
            if (no == null && d > CheckoutReach) { no = Mathf.RoundToInt(d) + " m from her"; tellWhy = "scRunCarWhyFault"; }
            bool sets = m.RunCarPhase != RunCarPhase.Driving;      // she would set off in it on paper (from home or the site)
            if (no == null && sets && v.vehicle.GetHealthPercent() < MinHealth) { no = "health " + Pct(v.vehicle.GetHealthPercent()) + ": it does not set off"; tellWhy = "scRunCarWhyDamaged"; }
            float mpu = MetersPerUnit(v);
            float planned = Remaining(m, at);
            float need = mpu == float.MaxValue ? 0f : planned * RoadFactor / mpu;
            if (no == null && sets && m.RunLeg != RunLeg.Outbound && need > v.vehicle.GetFuelLevel() + 0.01f) { no = "fuel " + F1(v.vehicle.GetFuelLevel()) + " of the " + F1(need) + " the way home needs"; tellWhy = "scRunCarWhyFuel"; }
            if (no != null)
            {
                Drop(m, null, v, "no checkout at the capture (" + why + "): " + no, tellWhy);
                return -1;
            }
            float before = v.vehicle.GetFuelLevel();
            float paid = Mathf.Min(need, before);
            if (paid > 0f) v.vehicle.SetFuelLevel(before - paid);                 // the drive on paper, paid now (Settle gives back what she does not drive)
            string snap = PackCar(v, m.RunCar);
            if (snap == null)
            {
                if (paid > 0f) v.vehicle.SetFuelLevel(before);
                Drop(m, null, v, "the car's snapshot failed at the capture (" + why + ")", null);
                return -1;
            }
            m.RunCarSnap = snap;
            m.RunCarPrepaid = paid;
            m.RunCarPlanned = planned;
            if (m.RunCarPhase != RunCarPhase.Placing) m.RunCarDrove = m.RunCarPhase == RunCarPhase.Driving;   // round RD2b (Placing: as it was)
            l.Placed = null;
            l.Settle = false;
            string seat = l.AtCaptureFrame == Time.frameCount && l.AtCapture != null ? "; " + l.AtCapture : "";
            l.AtCapture = null;
            SetPhase(m, l, RunCarPhase.Out, Time.unscaledTime);
            checkouts++;
            Note(m, "CHECKOUT (" + why + "): " + Name(v) + " (entity " + v.entityId + ", " + Mathf.RoundToInt(d) + " m from her" + seat + ") goes onto paper with her - "
                    + snap.Length + " characters, fuel " + F1(before) + " - " + F1(paid) + " prepaid for about " + Mathf.RoundToInt(planned) + " m (" + m.RunLeg + ")");
            return v.entityId;
        }

        /// <summary>
        /// ScRunners.GoOffline (and Sweep's capture after an unload), after the registry save and her removal: the checked-out car
        /// leaves the world (Despawned: VehicleManager drops it, never to its unloaded list), and a vehicle save is asked for.
        /// Review A: saved false (ScRegistry.SaveAtomicChecked did not replace the file) - the checkout is undone instead: the car
        /// stays in the world with its prepaid fuel back, the link drops (the owner told when it is away from home), she walks.
        /// True: undone - the caller re-plans her leg on foot and saves again.
        /// </summary>
        public static bool AfterCapture(Member m, int carId, bool saved)
        {
            if (carId < 0) return false;
            try
            {
                World w = ScCommunity.World;
                EntityVehicle v = w != null ? w.GetEntity(carId) as EntityVehicle : null;
                if (!saved)
                {
                    if (m == null) return false;
                    float paid = m.RunCarPrepaid;
                    if (v != null && v.vehicle != null && paid > 0f)
                    {
                        v.vehicle.SetFuelLevel(Mathf.Min(v.vehicle.GetFuelLevel() + paid, v.vehicle.GetMaxFuelLevel()));
                        v.SendSyncData(4);
                    }
                    m.RunCarSnap = "";
                    Drop(m, null, v, "the registry save after the checkout did not land - the checkout is undone (" + F1(paid) + " prepaid fuel back)",
                         "scRunCarWhyFault");
                    return true;
                }
                if (v == null) return false;
                w.RemoveEntity(carId, EnumRemoveEntityReason.Despawned);
                VehicleManager vm = VehicleManager.Instance;
                if (vm != null && (vm.saveThread == null || vm.saveThread.HasTerminated())) vm.Save();
            }
            catch (Exception e)
            {
                ScLog.Once("rd2-after-capture", e);
            }
            return false;
        }

        /// <summary>A car SC put back beside her that has not appeared: taken back out of VehicleManager's list (SC still holds it). False: it is gone from the list.</summary>
        private static bool Unplace(Member m, Live l)
        {
            VehicleManager vm = VehicleManager.Instance;
            if (l.Placed == null || vm == null || string.IsNullOrEmpty(m.RunCarSnap) || !vm.vehiclesUnloaded.Remove(l.Placed)) return false;
            l.Placed = null;
            l.Settle = false;
            l.SaveThread = null;
            l.SaveStarted = false;
            SetPhase(m, l, RunCarPhase.Out, Time.unscaledTime);
            SaveVehiclesSoon(vm);                // review 9: a vehicle save that ran since the add may hold it - the next one drops it
            Waypoints(vm);                       // review 5
            Note(m, "the car put back beside her had not appeared - taken back onto paper with her");
            return true;
        }

        /// <summary>
        /// Review N3: SC's placed copy is in no vehicle list and never appeared (VehicleManager dropped it) - SC's snapshot is kept:
        /// onto paper with her (phase Out), put back again later (Confirm's rule: three tries a session). The caller saves.
        /// </summary>
        private static void KeepLost(Member m, Live l, string where)
        {
            l.Placed = null;
            l.SaveThread = null;
            l.SaveStarted = false;
            l.Settle = false;
            l.Lost++;
            SetPhase(m, l, RunCarPhase.Out, Time.unscaledTime);
            l.NextPlaceTry = l.Lost >= 3 ? float.MaxValue : 0f;
            Note(m, "the car put back beside her is in no vehicle list and never appeared (" + where + ") - SC keeps its copy, onto paper with her"
                    + (l.Lost >= 3 ? " (" + l.Lost + " times: no more tries this session)" : ""));
        }

        /// <summary>
        /// Her car is in VehicleManager's unloaded list (its chunk unloaded under it): adopted when it stands within CheckoutReach
        /// of her (its saved copy into RunCarSnap - the registry first, then out of the list; no fuel prepaid: its tank cannot be
        /// set unloaded, so the drive on paper is settled when it is back in the world), else the link drops. Round RD3 (review
        /// S1): keep - a car SC itself put out for her that was never made (BackOnPaper): adopted however far she is from it.
        /// </summary>
        private static void Adopt(Member m, Live l, Vector3 at, string why, bool keep = false)
        {
            VehicleManager vm = VehicleManager.Instance;
            EntityCreationData ecd = FindUnloaded(m.RunCar);
            if (vm == null || ecd == null) { Note(m, "the car is in no vehicle list (" + why + ") - the link drops, she walks"); ClearLink(m); return; }
            float d = ScRunners.XZ(ecd.pos, at);
            if (!keep && d > CheckoutReach) { Note(m, "the car is unloaded " + Mathf.RoundToInt(d) + " m from her (" + why + ") - it stays there, she walks"); ClearLink(m); return; }
            string snap = PackEcd(ecd, m.RunCar);
            if (snap == null) { Note(m, "the unloaded car's copy did not pack (" + why + ") - it stays, she walks"); ClearLink(m); return; }
            if (l.Settle) { OweFuel(m, l.SettleDriven); l.Settle = false; }          // review 7: put back beside her, never in the world since
            m.RunCarSnap = snap;
            m.RunCarPrepaid = 0f;
            m.RunCarPlanned = Remaining(m, at);
            if (m.RunCarPhase != RunCarPhase.Placing) m.RunCarDrove = m.RunCarPhase == RunCarPhase.Driving;   // round RD2b
            l.Placed = null;
            SetPhase(m, l, RunCarPhase.Out, Time.unscaledTime);
            if (!ScRegistry.SaveAtomicChecked())                                  // SC holds it before the list lets go (review A: only if it landed)
            {
                Note(m, "the registry save for the adopted car did not land (" + why + ") - it stays in VehicleManager's list, she walks");
                ClearLink(m);
                return;
            }
            vm.vehiclesUnloaded.Remove(ecd);
            if (vm.saveThread == null || vm.saveThread.HasTerminated()) vm.Save();
            Waypoints(vm);                                                       // review 5: the owner's map marker
            adopted++;
            Note(m, "ADOPTED the unloaded car (" + why + ", " + Mathf.RoundToInt(d) + " m from her) onto paper with her - its fuel settles when it is back in the world");
        }

        /// <summary>
        /// ScRunners.OnEntityUnloaded (her chunk went before the tick could capture her), BEFORE her snapshot: only the Driver role
        /// off. Nothing else in an unload delegate - vanilla detaches her itself right after it (Entity.OnEntityUnload), and the
        /// trip and the car are the next second's Tick's (Sweep: the trip stopped, the car onto paper with her or left).
        /// </summary>
        public static void AtUnload(Member m, EntityAlive npc)
        {
            if (m == null || npc == null) return;
            try
            {
                if (ScResidentDrive.Holds(npc.entityId)) ScResidentDrive.ReleaseRole(npc.entityId, npc, "run car: her chunk unloaded (round RD2)");
            }
            catch (Exception e)
            {
                ScLog.Once("rd2-at-unload", e);
            }
        }

        // ------------------------------------------------------------------ the re-create: back beside her ----

        /// <summary>
        /// ScRunners.Materialize, after her body is back, before the registry save: a car on paper goes beside her (on the Back
        /// leg back home). Round RD3: no spot within SpotNarrow, one out to SpotWide (she walks to it); none there either, it stays
        /// on paper with her and BesideAgain looks near her again - never home for want of room while the run goes on.
        /// </summary>
        public static void OnMaterialized(World w, Member m, EntityAlive e, Vector3 spot)
        {
            if (m == null) return;
            Live arriving;
            if (lives.TryGetValue(m, out arriving))
            {
                if (arriving.Arriving) { AppearDriving(w, m, e, arriving); return; }   // round RD2b: the car came first
                arriving.ArriveWhy = null;                                            // round RD2b: the next re-create logs its reason again
            }
            if (m.RunCarPhase != RunCarPhase.Out || string.IsNullOrEmpty(m.RunCarSnap)) return;
            try
            {
                Live l = L(m);
                if (m.RunLeg != RunLeg.Outbound && m.RunLeg != RunLeg.AtSite && m.RunLeg != RunLeg.Inbound)
                {
                    CheckIn(w, m, l, true, "she is back at the gate (" + m.RunLeg + ")");
                    return;
                }
                Vector3 goal = CarGoal(m);
                Vector3 pos;
                float t = Time.unscaledTime;
                l.BesideFails = 0;
                l.BesideFrom = spot;
                l.BesideLast = t;
                // round RD3 (review S1): her spot's colliders not in (a server builds them only around entities: near a remote
                // player the re-create does not wait for them) - a car put out there would not be made; it stays on paper with her
                // and BesideAgain puts it near her once her body has brought them
                if (!w.IsChunkAreaCollidersLoaded(spot))
                {
                    l.NextBesideTry = t + OutRetrySeconds;
                    l.BesideSaidAt = t;
                    Note(m, "the car waits on paper with her: the colliders around her re-create at " + XZs(spot) + " are not in yet - put near her once they are");
                    return;
                }
                // round RD3: beside her first, then wider (she walks to it); before, no spot within 12 m sent the car home mid-run
                string narrow = null;
                SpotUse use = BesideUse(l, t);
                bool found = CarSpot(w, spot, goal, SpotNarrow, out pos, 0f, use);
                if (!found)
                {
                    narrow = spotWhy;
                    found = CarSpot(w, spot, goal, SpotWide, out pos, SpotNarrow + SpotStep, use);
                }
                SeenClock(l, t, use);
                if (!found)
                {
                    l.NextBesideTry = t + OutRetrySeconds;
                    l.BesideFails = 1;
                    l.BesideSaidAt = t;
                    Note(m, "NO SPOT for the car near her re-create at " + XZs(spot) + ": " + narrow + "; " + spotWhy + " - it stays on paper with her while she walks"
                            + " on, looked for near her again (home only when her run ends)");
                    return;
                }
                string where = spotWhy + (use == SpotUse.BesideSeen ? ", a player may see it (the view rule given up)" : "");
                if (Place(w, m, l, pos, Yaw(goal, pos, m.RunCarYaw), false, "beside her at the re-create, " + where + (narrow != null ? ", none within "
                          + SpotNarrow.ToString("0", CultureInfo.InvariantCulture) + " m" : "")))
                    SetPhase(m, l, RunCarPhase.Placing, t);
                else if (!string.IsNullOrEmpty(m.RunCar))
                {
                    // round RD3: the chunk refused it (Place's line says why) - on paper with her, tried again near her
                    l.NextBesideTry = t + OutRetrySeconds;
                    l.BesideSaidAt = t;
                    Note(m, "the spot near her did not take the car - it stays on paper with her, looked for near her again");
                }
            }
            catch (Exception ex)
            {
                ScLog.Once("rd2-materialized", ex);
            }
        }

        /// <summary>
        /// Round RD3, OnlineStep with her car on paper while she is in the world (no spot for it near her re-create): a spot near
        /// her, out to SpotWide - found, the car is put there (Place's rules) and she walks to it (Placing, then ToCar, or Parked
        /// at the site). On the Back leg it goes home. Gone offline again, it rides on paper with her as before (Checkout leaves
        /// an Out car where it is). Never home for want of room while the run goes on. Review N9: a search that finds nothing
        /// waits longer each time (OutRetrySeconds, doubled up to BesideMaxWait), unless she has walked BesideMoveMeters from
        /// where the last one looked. Review S1: no search while the colliders around her are not in (a server builds them around
        /// her body). Review S2: a fault here only logs - the link and SC's copy of the car stay.
        /// </summary>
        private static void BesideAgain(World w, Member m, EntityAlive npc, Live l, float t)
        {
            if (t < l.NextPlaceTry) return;
            bool moved = l.BesideFails > 0 && t - l.BesideLast >= OutRetrySeconds && ScRunners.XZ(npc.position, l.BesideFrom) >= BesideMoveMeters;
            if (t < l.NextBesideTry && !moved) return;
            l.BesideLast = t;
            l.NextBesideTry = t + OutRetrySeconds;
            bool say = l.BesideSaidAt < 0f || t - l.BesideSaidAt >= OutSaySeconds;
            try
            {
                if (m.RunLeg != RunLeg.Outbound && m.RunLeg != RunLeg.AtSite && m.RunLeg != RunLeg.Inbound)
                {
                    CheckIn(w, m, l, true, "she is back at the gate (" + m.RunLeg + ") with her car still on paper");
                    return;
                }
                if (!w.IsChunkAreaCollidersLoaded(npc.position))
                {
                    if (say) { l.BesideSaidAt = t; Note(m, "her car waits on paper with her: the colliders around her at " + XZs(npc.position) + " are not in yet"); }
                    return;
                }
                Vector3 goal = CarGoal(m);
                Vector3 pos;
                SpotUse use = BesideUse(l, t);
                bool found = CarSpot(w, npc.position, goal, SpotWide, out pos, 0f, use);
                SeenClock(l, t, use);
                if (!found)
                {
                    l.BesideFails++;
                    l.BesideFrom = npc.position;
                    float wait = BesideWait(l.BesideFails);
                    l.NextBesideTry = t + wait;
                    if (say)
                    {
                        l.BesideSaidAt = t;
                        Note(m, "her car stays on paper with her: " + spotWhy + " - looked for again in " + wait.ToString("0", CultureInfo.InvariantCulture) + " s, or once she has walked "
                                + BesideMoveMeters.ToString("0", CultureInfo.InvariantCulture) + " m (" + l.BesideFails + " searches in a row found none)");
                    }
                    return;
                }
                l.BesideFails = 0;
                string where = spotWhy + (use == SpotUse.BesideSeen ? ", a player may see it (the view rule given up after "
                                          + ScConfig.RunPopInMaxWait.ToString("0", CultureInfo.InvariantCulture) + " s)" : "");
                if (Place(w, m, l, pos, Yaw(goal, pos, m.RunCarYaw), false, "near her again after it waited on paper, " + where))
                {
                    SetPhase(m, l, RunCarPhase.Placing, t);
                    ScRegistry.SaveAtomic();
                }
            }
            catch (Exception e)
            {
                ScLog.Once("rd3-beside-" + m.Id, e);
                l.NextBesideTry = t + BesideMaxWait;
            }
        }

        /// <summary>Round RD3 (review N9): BesideAgain's wait after 'fails' searches in a row found nothing - OutRetrySeconds, doubled each time, at most BesideMaxWait.</summary>
        private static float BesideWait(int fails)
        {
            float wait = OutRetrySeconds;
            for (int i = 1; i < fails && wait < BesideMaxWait; i++) wait *= 2f;
            return Mathf.Min(wait, BesideMaxWait);
        }

        /// <summary>
        /// Round RD3 (review S3): the rule for a search beside her - a spot a player sees is skipped, until searches have refused
        /// seen spots for RunPopInMaxWait (as vanilla's pop-in rule gives up). Clears the refusal count SeenClock reads.
        /// </summary>
        private static SpotUse BesideUse(Live l, float t)
        {
            spotViewRefusals = 0;
            // round RD3b (review N-b): no search for SeenGapSeconds - a new encounter (she went offline and came back, or her car
            // waited without one): the view clock starts over. SetPhase alone left it, and an Out car keeps its phase at Checkout
            if (l.SeenSince >= 0f && (l.SeenLast < 0f || t - l.SeenLast > SeenGapSeconds)) l.SeenSince = -1f;
            return l.SeenSince >= 0f && t - l.SeenSince >= ScConfig.RunPopInMaxWait ? SpotUse.BesideSeen : SpotUse.Beside;
        }

        /// <summary>
        /// Round RD3b (review N-b): longer than any wait between two searches of one encounter (BesideAgain's BesideMaxWait, the
        /// hold's HoldRetrySeconds, a retry's ArriveRetrySeconds), with HoldGapSeconds to spare.
        /// </summary>
        private const float SeenGapSeconds = ArriveRetrySeconds + HoldGapSeconds;

        /// <summary>Round RD3 (review S3): after the searches BesideUse began - spots refused for being seen start the view clock, none stop it (with the rule given up it runs on).</summary>
        private static void SeenClock(Live l, float t, SpotUse use)
        {
            l.SeenLast = t;                      // round RD3b (review N-b)
            if (use == SpotUse.BesideSeen) { }
            else if (spotViewRefusals > 0) { if (l.SeenSince < 0f) l.SeenSince = t; }
            else l.SeenSince = -1f;
            spotViewRefusals = 0;
        }

        // ------------------------------------------------------------------ round RD2b: back in the world already driving ----

        /// <summary>Round RD2b: how long her re-create waits for the car put ahead of it to be made (VehicleManager: normally the next frame).</summary>
        private const float ArriveWaitSeconds = 10f;
        /// <summary>Round RD2b: after a try that could not put the car ahead of her (no placement, not made in time), the next one waits this long.</summary>
        private const float ArriveRetrySeconds = 60f;
        /// <summary>Round RD3: no spot for the car near her paper position: her re-create is held and the spot looked for again this often.</summary>
        private const float HoldRetrySeconds = 2f;
        /// <summary>
        /// Round RD3: a player within HoldCloseMeters (flat) of her paper position for HoldCloseSeconds with still no spot: the hold
        /// ends and she comes back on foot (OnMaterialized's wider search). Further than HoldFarMeters: the clock starts over.
        /// </summary>
        private const float HoldCloseMeters = 24f, HoldFarMeters = 32f, HoldCloseSeconds = 15f;
        /// <summary>
        /// Round RD3 (review N3): a player within HoldNearMeters for HoldNearSeconds ends the hold too (one hovering just past
        /// HoldCloseMeters never started that clock); further than HoldNearFarMeters: this clock starts over.
        /// </summary>
        private const float HoldNearMeters = 50f, HoldNearFarMeters = 60f, HoldNearSeconds = 30f;
        /// <summary>
        /// Round RD3: HoldMaterialize not asked for this long (nobody in reach, her spot in a player's view, chunks not settled)
        /// with no player within HoldNearMeters: the hold starts over. Review N3: with one that near it goes on, its clocks kept.
        /// </summary>
        private const float HoldGapSeconds = 5f;
        /// <summary>Round RD3: the car put ahead of her, her body comes back this many meters from it (flat), on her side of it.</summary>
        private const float ArriveBeside = 5f;
        /// <summary>Round RD3: online with the car on paper, a spot near her is looked for this often; its line is said at most every OutSaySeconds.</summary>
        private const float OutRetrySeconds = 3f, OutSaySeconds = 30f;
        /// <summary>
        /// Round RD3 (review N9): BesideAgain's longest wait after searches in a row found nothing (and after a fault), and how far
        /// she walks from the last search's spot before the next one does not wait for it.
        /// </summary>
        private const float BesideMaxWait = 30f, BesideMoveMeters = 10f;

        /// <summary>
        /// Round RD2b (the user's decision, 2026-12-09), ScRunners.TryMaterialize just before her body is made: a runner whose car
        /// went onto paper while she was at the wheel (RunCarDrove), caught up with on her way out or home, comes back already
        /// driving - the car first (CarSpot beside the spot she comes back at, facing the leg's goal; Place's dedupe and chunk
        /// rules, Confirm), her body once VehicleManager has made it, seated and sent on in the same tick (OnMaterialized ->
        /// AppearDriving). True: wait (the car is not made yet; at most ArriveWaitSeconds). False: make her now - at 'at' (the spot
        /// the car was put beside), or the usual re-create when she cannot come back driving (the reason logged when it changes).
        /// Not at the site, not on a run ending on paper, not when she was on foot at the capture: as before.
        /// Round RD3: no spot for the car within SpotNarrow of her paper position - she is held (true): she stays on paper and
        /// drives on, the spot is looked for again every HoldRetrySeconds from where she is then. A player within HoldCloseMeters
        /// of her for HoldCloseSeconds with still no spot ends the hold, and so does one within HoldNearMeters for HoldNearSeconds
        /// (review N3): she comes back on foot (false), and OnMaterialized looks out to SpotWide for the car. Before, no spot sent
        /// her back on foot at once and the car home. Review S1: the colliders around her spot not in (a server builds them
        /// only around entities) - she comes back on foot, and the car follows on paper until her body has brought them. Review
        /// S3: the search skips a spot a player sees (BesideUse).
        /// </summary>
        public static bool HoldMaterialize(World w, Member m, ref Vector3 at, float t)
        {
            if (m == null || string.IsNullOrEmpty(m.RunCar)) return false;
            Live l = L(m);
            try
            {
                if (l.Arriving)
                {
                    if (m.RunCarPhase != RunCarPhase.Placing) { l.Arriving = false; return false; }
                    at = l.ArriveAt;
                    if (FindLive(m.RunCar) != null) return false;                    // made: she comes back beside it and is seated at once
                    if (t - l.ArriveSince <= ArriveWaitSeconds) return true;
                    l.Arriving = false;                                              // the placement stays (Placing): she gets in as after a re-create
                    l.NextArriveTry = t + ArriveRetrySeconds;
                    Note(m, "comes back on foot, not driving: the car put ahead of her was not made in " + ArriveWaitSeconds.ToString("0", CultureInfo.InvariantCulture)
                            + " s - it stays where it was put, she gets in as after a re-create");
                    return false;
                }
                if (m.RunCarPhase != RunCarPhase.Out || string.IsNullOrEmpty(m.RunCarSnap) || l.Placed != null
                    || (m.RunLeg != RunLeg.Outbound && m.RunLeg != RunLeg.Inbound))
                {
                    l.Holding = false;
                    return false;
                }
                // round RD3: the hold - how close a player is to her, and the bound on it. Not asked for a while (her spot in a
                // player's view, the chunks not settled, nobody in reach): it starts over - review N3: unless a player is within
                // HoldNearMeters, whose clocks go on (a player looking at her spot held the re-create up to RunPopInMaxWait, past
                // HoldGapSeconds, and the restart reset the 15 s)
                // round RD3b (review N-a): only across a gap of at most RunPopInMaxWait + HoldGapSeconds - HoldClose is not called in
                // a gap, so after a longer one the clocks are stale (a player who caught up 10 minutes later released her at once)
                float gap = l.Holding ? t - l.HoldLast : 0f;
                if (l.Holding && gap > HoldGapSeconds
                    && (gap > ScConfig.RunPopInMaxWait + HoldGapSeconds || ScRunners.NearestAnyPlayer(at) > HoldNearMeters)) l.Holding = false;
                if (l.Holding)
                {
                    l.HoldLast = t;
                    HoldClose(l, at, t);
                    bool close = l.CloseSince >= 0f && t - l.CloseSince >= HoldCloseSeconds;
                    if (close || (l.NearSince >= 0f && t - l.NearSince >= HoldNearSeconds))
                    {
                        l.Holding = false;
                        l.NextArriveTry = t + ArriveRetrySeconds;
                        l.ArriveWhy = null;
                        Note(m, "HOLD released after " + Mathf.RoundToInt(t - l.HoldSince) + " s (" + l.HoldTries + " searches): a player within "
                                + (close ? HoldCloseMeters : HoldNearMeters).ToString("0", CultureInfo.InvariantCulture) + " m of her for "
                                + Mathf.RoundToInt(t - (close ? l.CloseSince : l.NearSince)) + " s and still " + l.HoldWhy + " - she comes back on foot, the car is looked for out to "
                                + SpotWide.ToString("0", CultureInfo.InvariantCulture) + " m beside her");
                        return false;
                    }
                    if (t < l.NextArriveTry) return true;                            // on paper, driving on, until the next search
                }
                else if (t < l.NextArriveTry) return false;
                string no = ArriveNo(w, m, l);
                // round RD3 (review S1): near a remote player the re-create does not wait for colliders, and a car put out where
                // there are none is never made - she comes back on foot, the car follows on paper (OnMaterialized, BesideAgain)
                if (no == null && !w.IsChunkAreaCollidersLoaded(at)) no = "the colliders around her spot are not in yet (a server builds them only around entities)";
                if (no != null)
                {
                    if (l.Holding || !string.Equals(no, l.ArriveWhy, StringComparison.Ordinal))
                    {
                        l.ArriveWhy = no;
                        Note(m, (l.Holding ? "HOLD ends - " : "") + "comes back on foot, not driving: " + no);
                    }
                    l.Holding = false;
                    return false;
                }
                Vector3 goal = CarGoal(m);
                Vector3 pos;
                SpotUse use = BesideUse(l, t);
                bool found = CarSpot(w, at, goal, SpotNarrow, out pos, 0f, use);
                SeenClock(l, t, use);
                if (!found)
                {
                    // round RD3: no room near her yet - she stays on paper (driving on) and the next search is from where she is then
                    if (!l.Holding)
                    {
                        l.Holding = true;
                        l.HoldSince = t;
                        l.HoldTries = 0;
                        l.CloseSince = -1f;
                        l.NearSince = -1f;
                        HoldClose(l, at, t);
                        Note(m, "HOLD: her re-create waits, " + spotWhy + " - she stays on paper and drives on, looked for again every "
                                + HoldRetrySeconds.ToString("0", CultureInfo.InvariantCulture) + " s (a player within " + HoldCloseMeters.ToString("0", CultureInfo.InvariantCulture)
                                + " m of her for " + HoldCloseSeconds.ToString("0", CultureInfo.InvariantCulture) + " s, or within " + HoldNearMeters.ToString("0", CultureInfo.InvariantCulture)
                                + " m for " + HoldNearSeconds.ToString("0", CultureInfo.InvariantCulture) + " s: she comes back on foot)");
                    }
                    l.HoldLast = t;
                    l.HoldTries++;
                    l.HoldWhy = spotWhy;
                    l.NextArriveTry = t + HoldRetrySeconds;
                    return true;
                }
                string where = spotWhy + (use == SpotUse.BesideSeen ? ", a player may see it (the view rule given up)" : "");
                if (!Place(w, m, l, pos, Yaw(goal, pos, m.RunCarYaw), false, "ahead of her re-create: she comes back driving, " + where))
                {
                    l.Holding = false;
                    if (string.IsNullOrEmpty(m.RunCar)) return false;                // Place's dedupe dropped the link (its line says so)
                    no = "the car could not be put at " + World.worldToBlockPos(pos);
                    if (!string.Equals(no, l.ArriveWhy, StringComparison.Ordinal)) { l.ArriveWhy = no; Note(m, "comes back on foot, not driving: " + no); }
                    l.NextArriveTry = t + ArriveRetrySeconds;
                    return false;
                }
                if (l.Holding)
                    Note(m, "HOLD over after " + Mathf.RoundToInt(t - l.HoldSince) + " s (" + (l.HoldTries + 1) + " searches): a spot for the car " + where + " - she comes back driving");
                l.Holding = false;
                SetPhase(m, l, RunCarPhase.Placing, t);
                l.Arriving = true;
                l.ArriveSince = t;
                // round RD3: her body comes back ArriveBeside m from the car on her side of it (the car may be up to SpotNarrow from
                // her paper position now, was 6-12 m), so a board that does not seat her at once still leaves her within reach
                Vector3 back = at - pos;
                back.y = 0f;
                l.ArriveAt = back.sqrMagnitude > ArriveBeside * ArriveBeside ? pos + back.normalized * ArriveBeside : at;
                at = l.ArriveAt;
                l.ArriveWhy = null;
                ScRegistry.SaveAtomic();
                return true;
            }
            catch (Exception e)
            {
                ScLog.Once("rd2-hold-materialize", e);
                l.Arriving = false;                                                  // never a re-create held by a fault: she comes back
                l.Holding = false;
                l.NextArriveTry = t + ArriveRetrySeconds;
                return false;
            }
        }

        /// <summary>
        /// Round RD3: the hold's player clocks - CloseSince started when a player is within HoldCloseMeters of her, reset past
        /// HoldFarMeters; (review N3) NearSince within HoldNearMeters, reset past HoldNearFarMeters.
        /// </summary>
        private static void HoldClose(Live l, Vector3 at, float t)
        {
            float d = ScRunners.NearestAnyPlayer(at);
            if (d <= HoldCloseMeters) { if (l.CloseSince < 0f) l.CloseSince = t; }
            else if (d > HoldFarMeters) l.CloseSince = -1f;
            if (d <= HoldNearMeters) { if (l.NearSince < 0f) l.NearSince = t; }
            else if (d > HoldNearFarMeters) l.NearSince = -1f;
        }

        /// <summary>
        /// Round RD3 (review N5), ScRunners.Materialize: the car put ahead of her re-create (HoldMaterialize, Arriving) - her body
        /// comes back on no column near it. False: none (an ordinary re-create).
        /// </summary>
        internal static bool ArriveCar(Member m, out Vector3 car)
        {
            car = Vector3.zero;
            Live l;
            if (m == null || !lives.TryGetValue(m, out l) || !l.Arriving) return false;
            EntityVehicle v = FindLive(m.RunCar);
            if (v != null) { car = v.position; return true; }
            if (l.Placed == null) return false;
            car = l.Placed.pos;
            return true;
        }

        /// <summary>Round RD2b: why she cannot come back driving before the car is put out (null: she can). The car's own gates follow once it is made.</summary>
        private static string ArriveNo(World w, Member m, Live l)
        {
            if (!m.RunCarDrove) return "she was on foot when the car went onto paper with her";
            if (Time.unscaledTime < l.NextPlaceTry) return "her car's placement waits (an earlier one failed)";
            if (ScSiege.BloodMoonActive(w)) return "a blood moon";
            if (!ScConfig.ResidentDrivers) return "ResidentDrivers is off (blocks.xml)";
            if (!ScResidentDrive.CanDrive) return "0-XNPCCore's drive is not bound (" + ScResidentDrive.BindReport() + ")";
            if (!ScRegistry.CanWriteNow) return "the registry cannot be written now";
            return null;
        }

        /// <summary>
        /// Round RD2b, OnMaterialized for a re-create HoldMaterialize put the car ahead of: the car is settled (fuel) as at any
        /// re-create; then its gates (health, the driver's seat, fuel for the rest of the leg) and, in the same tick as her body,
        /// Board's role, seat 0, ArrivalCount and DriveTo. Anything short: she is beside it on foot and gets in on the next tick as
        /// after a re-create (ToCar from BoardReachLate) - Board's own checks decide there, as before.
        /// </summary>
        private static void AppearDriving(World w, Member m, EntityAlive e, Live l)
        {
            float t = Time.unscaledTime;
            l.Arriving = false;
            try
            {
                EntityVehicle v = FindLive(m.RunCar);
                if (v == null || m.RunCarPhase != RunCarPhase.Placing || e == null || (m.RunLeg != RunLeg.Outbound && m.RunLeg != RunLeg.Inbound))
                {
                    Note(m, "comes back on foot, not driving: " + (v == null ? "the car put ahead of her is not in the world now" : "her leg is " + m.RunLeg + " now")
                            + " - the car is taken on as after a re-create");
                    return;                                                          // Placing goes on as after a re-create (ToCar, Parked or the link's end)
                }
                l.VehicleId = v.entityId;
                l.CarPos = v.position;
                Settle(m, v, l);
                SetPhase(m, l, RunCarPhase.ToCar, t);
                l.ReachLate = true;                                                  // the fallback: in reach from beside it on the next tick
                string no = null;
                if (v.IsDead() || v.vehicle == null) no = "the car is wrecked";
                else if (v.vehicle.GetHealthPercent() < MinHealth) no = "the car's health is " + Pct(v.vehicle.GetHealthPercent()) + ", under " + Pct(MinHealth);
                else if (v.GetAttached(0) != null) no = "someone sits in the driver's seat";
                else
                {
                    Vector3 goal = m.RunLeg == RunLeg.Inbound ? m.RunCarHome : ScRunners.C(m.LegTo);
                    float mpu = MetersPerUnit(v);
                    float need = mpu == float.MaxValue ? 0f : ScRunners.XZ(v.position, goal) * RoadFactor / mpu;
                    if (need > v.vehicle.GetFuelLevel()) no = "fuel " + F1(v.vehicle.GetFuelLevel()) + ", the rest of the leg needs about " + F1(need);
                }
                if (no == null)
                {
                    Board(w, m, e, v, l, t, true);
                    if (m.RunCarPhase == RunCarPhase.Driving)
                    {
                        Note(m, "back in the world already driving " + Name(v) + " (" + Mathf.RoundToInt(ScRunners.NearestAnyPlayer(e.position)) + " m from the nearest player, "
                                + Mathf.RoundToInt(ScRunners.XZ(e.position, l.ArriveAt)) + " m from where she came back)");
                        return;
                    }
                    if (string.IsNullOrEmpty(m.RunCar)) return;                      // Board dropped the link (its line says why)
                    no = l.SoftWhy ?? "the board did not seat her";
                }
                ScRunners.FreshWalk(m, e, t);
                Note(m, "comes back on foot beside " + Name(v) + " (" + Mathf.RoundToInt(ScRunners.XZ(e.position, v.position)) + " m), not driving: " + no
                        + " - she gets in as after a re-create");
            }
            catch (Exception ex)
            {
                ScLog.Once("rd2-appear-driving", ex);
            }
        }

        /// <summary>
        /// A car on paper back where it stood at home (a clear spot near it when that is taken and the chunk is loaded). The link
        /// goes once a vehicle save holds it (Confirm). False: not now (the chunk is not ready) - the next Tick tries again.
        /// </summary>
        private static bool CheckIn(World w, Member m, Live l, bool home, string why)
        {
            if (string.IsNullOrEmpty(m.RunCarSnap)) { ClearLink(m); return true; }
            if (l.Placed != null)
            {
                if (l.Settle) { OweFuel(m, l.SettleDriven); l.Settle = false; }      // review 7: it may appear without her
                l.Home = true;
                l.Arriving = false;                                                // round RD2b: no longer for her re-create
                m.RunCarPhase = RunCarPhase.None;
                return true;
            }
            float t = Time.unscaledTime;
            if (t < l.NextPlaceTry) return false;
            l.NextPlaceTry = t + 15f;
            Vector3 pos = m.RunCarHome;
            float yaw = m.RunCarYaw;
            if (pos == Vector3.zero) pos = ScCommunity.PostCenter(m) + new Vector3(0f, 0.4f, 0f);
            if (Occupied(pos, 3f))
            {
                Vector3 near;
                if (w == null || w.GetChunkFromWorldPos(World.worldToBlockPos(pos)) == null || !CarSpot(w, pos, null, SpotNarrow, out near))
                {
                    Note(m, "her car's home spot " + World.worldToBlockPos(pos) + " is taken by another vehicle and no clear spot is loaded near it ("
                            + (w == null || w.GetChunkFromWorldPos(World.worldToBlockPos(pos)) == null ? "its chunk is not loaded" : spotWhy) + ") - tried again later");
                    return false;
                }
                pos = near;
            }
            float driven = Mathf.Max(0f, m.RunCarPlanned - Remaining(m, ScRunners.Where(m)));   // review 7: before Place (the leg as it is)
            if (!Place(w, m, l, pos, yaw, true, why)) return false;
            OweFuel(m, driven);                                                   // review 7: the undriven part back when it is next in the world
            m.RunCarPhase = RunCarPhase.None;                                     // she walks from here; the link goes with the confirm
            ScRegistry.SaveAtomic();
            return true;
        }

        /// <summary>
        /// SC's copy into VehicleManager's unloaded list at pos (vanilla spawns it once the chunk's colliders are in): the chunk
        /// loaded or in the region files (never elsewhere), the guid in no vehicle list (else the world's copy wins: dedupe).
        /// </summary>
        private static bool Place(World w, Member m, Live l, Vector3 pos, float yaw, bool home, string why)
        {
            VehicleManager vm = VehicleManager.Instance;
            if (vm == null || w == null) return false;
            if (InLists(m.RunCar))
            {
                deduped++;
                Note(m, "DEDUPE: a car with her car's stamp is already in VehicleManager's lists - SC's copy is dropped (" + why + ")");
                ClearLink(m);
                ScRegistry.SaveAtomic();
                return false;
            }
            string chunkWhy;
            if (!ChunkOk(w, pos, out chunkWhy)) { Note(m, "the car is not put at " + World.worldToBlockPos(pos) + ": " + chunkWhy + " (" + why + ") - tried again later"); return false; }
            EntityCreationData ecd = ScRunners.Deserialize(m.RunCarSnap);
            if (ecd == null || ecd.entityClass == 0 || !EntityClass.list.ContainsKey(ecd.entityClass))
            {
                ScLog.Once("rd2-bad-snap-" + m.RunCar, m.Name + ": [rd2] her car's snapshot does not read back (or its class is gone) - SC keeps it and tries no more this session");
                l.NextPlaceTry = float.MaxValue;
                return false;
            }
            ecd.pos = pos;
            ecd.rot = new Vector3(0f, yaw, 0f);
            // review 4 / N3: always a fresh id - the snapshot's may be held by a live vehicle now (a crash rewound the entity ids:
            // VehicleManager.Update would drop the copy as "already loaded") or be handed to another entity before the copy is made;
            // -1 lets EntityFactory give it a new one (as Update does itself for an id a non-vehicle holds). The owner's map marker
            // follows the new id (World's add refreshes it, Waypoints drops the old one)
            ecd.id = -1;
            vm.vehiclesUnloaded.Add(ecd);
            l.Placed = ecd;
            l.PlacedAt = Time.unscaledTime;
            l.SaveThread = null;
            l.SaveStarted = false;
            l.Home = home;
            l.Settle = !home;
            l.SettleDriven = home ? 0f : Mathf.Max(0f, m.RunCarPlanned - Remaining(m, pos));
            l.Appeared = false;
            Waypoints(vm);                                                       // review 5: the owner's map marker
            placed++;
            Note(m, "PLACED " + EntityClass.GetEntityClassName(ecd.entityClass) + " into VehicleManager's list at " + World.worldToBlockPos(pos) + " (" + why + (home ? ", back home" : "")
                    + ") - SC keeps its copy until a vehicle save holds it");
            return true;
        }

        /// <summary>Every Tick: a placement waits for a vehicle save that started after it to finish; then SC lets go of its copy.</summary>
        private static void Confirm(Member m, Live l)
        {
            VehicleManager vm = VehicleManager.Instance;
            if (vm == null) return;
            bool inUnloaded = vm.vehiclesUnloaded.Contains(l.Placed);
            if (!inUnloaded && FindLive(m.RunCar) != null) l.Appeared = true;
            if (!l.SaveStarted)
            {
                ThreadManager.ThreadInfo before = vm.saveThread;
                if (before != null && !before.HasTerminated()) return;            // one running started before the add: wait for it, then ours
                vm.Save();
                if (vm.saveThread != null && !ReferenceEquals(vm.saveThread, before)) { l.SaveThread = vm.saveThread; l.SaveStarted = true; }
                return;
            }
            if (l.SaveThread != null && !l.SaveThread.HasTerminated()) return;
            // review 4: the save is over (a save thread that threw counts as over too) - SC lets go only of a car the world has: in
            // the unloaded list, in the world, or seen in the world since the add (taken, picked up or unlent later: the world's).
            // In none of them, never seen (VehicleManager dropped it: a failed create, an id clash) - SC keeps its copy and puts it
            // back again (three tries a session).
            if (!inUnloaded && !l.Appeared && FindLive(m.RunCar) == null)
            {
                l.Placed = null;
                l.SaveThread = null;
                l.SaveStarted = false;
                l.Settle = false;
                l.Lost++;
                if (!l.Home) SetPhase(m, l, RunCarPhase.Out, Time.unscaledTime);      // beside her no more: onto paper, back home later
                if (l.Lost >= 3)
                {
                    l.NextPlaceTry = float.MaxValue;
                    ScLog.Warn(m.Name + ": [rd2] her car left VehicleManager's list " + l.Lost + " times without appearing - SC keeps its copy and tries no more this session");
                }
                else l.NextPlaceTry = 0f;
                Note(m, "the vehicle save is over but the car is in no vehicle list and never appeared - SC keeps its copy and puts it back again");
                ScRegistry.SaveAtomic();
                return;
            }
            saved++;
            bool home = l.Home;
            l.Placed = null;
            l.SaveThread = null;
            l.SaveStarted = false;
            m.RunCarSnap = "";
            if (home) { Note(m, "a vehicle save holds the car - SC's copy goes, the link ends"); ClearLink(m); }
            else Note(m, "a vehicle save holds the car - SC's copy goes");
            ScRegistry.SaveAtomic();
        }

        // ------------------------------------------------------------------ the second's sweep ----

        /// <summary>
        /// ScRunners.Tick (host, once a second at most): every member whose record holds a car link or a car - the load's dedupe,
        /// placements waiting for the vehicle save, a car on paper whose run ended (home), a live car whose runner went offline
        /// (onto paper with her, or left), a link with no run, and a Driver role a run no longer holds.
        /// </summary>
        public static void Tick(World w, float t)
        {
            if (w == null || !ScCommunity.IsHost || !ScRegistry.Loaded || t < nextTick) return;
            nextTick = t + 1f;
            Hook(w);                                                             // review 4
            if (VehicleManager.Instance == null) return;
            scratch.Clear();
            foreach (Member m in ScCommunities.AllMembers())
                if (!string.IsNullOrEmpty(m.RunCar) || !string.IsNullOrEmpty(m.RunCarSnap) || !string.IsNullOrEmpty(m.RunCarFuelGuid)) scratch.Add(m);
            foreach (Member m in scratch)
            {
                using (ScRegistry.Use(m))
                {
                    try { Sweep(w, m, t); }
                    catch (Exception e) { ScLog.Once("rd2-tick-" + m.Id, e); }
                }
            }
            scratch.Clear();
        }

        private static void Sweep(World w, Member m, float t)
        {
            if (!string.IsNullOrEmpty(m.RunCarFuelGuid)) ApplyFuelDue(FindLive(m.RunCarFuelGuid), m.RunCarFuelGuid);   // review 7
            Live l = L(m);
            if (!l.Checked)
            {
                l.Checked = true;
                if (!string.IsNullOrEmpty(m.RunCarSnap) && l.Placed == null && InLists(m.RunCar))
                {
                    deduped++;
                    Note(m, "DEDUPE at the load: her car's stamp is in VehicleManager's lists (a crash between the two saves) - SC's copy is dropped, the world's stays");
                    ClearLink(m);
                    ScRegistry.SaveAtomic();
                    return;
                }
            }
            if (l.Placed != null) Confirm(m, l);
            if (string.IsNullOrEmpty(m.RunCar) && string.IsNullOrEmpty(m.RunCarSnap)) return;
            bool onRun = m.Status == MemberStatus.OnRun && ScRunners.IsPhysical(m);
            if (!string.IsNullOrEmpty(m.RunCarSnap) && l.Placed == null)
            {
                // a car on paper: it rides with a runner on her way out or home, else it goes back home
                bool rides = onRun && m.Offline && m.RunCarPhase == RunCarPhase.Out && m.RunLeg != RunLeg.Back;
                if (!rides && !(onRun && !m.Offline && m.RunCarPhase == RunCarPhase.Out))
                    CheckIn(w, m, l, true, onRun ? "she is at the gate (" + m.RunLeg + ")" : "her run is over (" + m.Status + ")");
                return;
            }
            if (!onRun)
            {
                if (l.Placed == null && !string.IsNullOrEmpty(m.RunCar))
                {
                    EntityAlive body = ScCommunity.FindNpc(m.Id);
                    if (body != null && (body.AttachedToEntity != null || ScResidentDrive.Holds(body.entityId))) Drop(m, body, Car(m), "her run is over (" + m.Status + ")", null);
                    else { Note(m, "her run is over (" + m.Status + ") - the car link drops"); ClearLink(m); ScRegistry.SaveAtomic(); }
                }
                return;
            }
            // round RD2b: a car put ahead of a re-create that did not follow (nobody near any more, the spot in a player's view, her
            // body not made): she is no longer waited for - the capture below takes it back onto paper with her once SC let go of it
            if (l.Arriving && m.Offline && t - l.ArriveSince > ArriveWaitSeconds + 5f)
            {
                l.Arriving = false;
                l.NextArriveTry = t + ArriveRetrySeconds;
                Note(m, "her re-create did not follow the car put ahead of it in " + Mathf.RoundToInt(t - l.ArriveSince) + " s - the car goes back onto paper with her");
            }
            if (m.Offline && (m.RunCarPhase == RunCarPhase.ToCar || m.RunCarPhase == RunCarPhase.Driving || m.RunCarPhase == RunCarPhase.Parked
                              || (m.RunCarPhase == RunCarPhase.Placing && l.Placed == null && !l.Arriving)))
            {
                // her body left without GoOffline's checkout (a chunk unload, the watchdog's hand-off): the car follows her onto paper
                Vector3 at = ScRunners.VirtualPos(m, w.worldTime);
                EntityVehicle v = Car(m);
                if (v != null && m.RunCarPhase == RunCarPhase.Driving)
                {
                    try { ScResidentDrive.StopTrip(v.entityId, "SC runner unloaded"); } catch (Exception e) { ScLog.Once("rd2-unload-stop", e); }
                }
                int carId = Checkout(m, at, "after an unload");                 // review A: the same gate as GoOffline's
                ScRunners.ReplanFrom(m, at, w.worldTime);
                bool saved = ScRegistry.SaveAtomicChecked();
                if (AfterCapture(m, carId, saved))
                {
                    ScRunners.ReplanFrom(m, at, w.worldTime);                    // undone: on foot from there
                    ScRegistry.SaveAtomic();
                }
                return;
            }
            if (!m.Offline && m.RunCarPhase != RunCarPhase.Driving)
            {
                // a role a run no longer holds (belt and braces: every exit path releases it)
                EntityAlive body = ScCommunity.FindNpc(m.Id);
                if (body != null && ScResidentDrive.Holds(body.entityId) && !ScDriveTest.Watching(body.entityId))
                    ScResidentDrive.ReleaseRole(body.entityId, body, "run car: not driving (" + m.RunCarPhase + ", round RD2 backstop)");
            }
        }

        // ------------------------------------------------------------------ a run that ends, a member who goes ----

        /// <summary>
        /// ScRunners.ClearRun (any run's end: home, a failed send's undo, the deadline): a live link drops (her out of the car,
        /// her role off); a car on paper goes back home (the link goes once a vehicle save holds it).
        /// </summary>
        public static void OnRunCleared(Member m)
        {
            if (m == null || (string.IsNullOrEmpty(m.RunCar) && string.IsNullOrEmpty(m.RunCarSnap))) return;
            try
            {
                Live l = L(m);
                if (!string.IsNullOrEmpty(m.RunCarSnap))
                {
                    if (!CheckIn(ScCommunity.World, m, l, true, "the run ended")) m.RunCarPhase = RunCarPhase.None;   // Tick retries
                    return;
                }
                EntityAlive body = ScCommunity.FindNpc(m.Id);
                EntityVehicle v = Car(m);
                if (m.RunCarPhase == RunCarPhase.Driving && v != null) ScResidentDrive.StopTrip(v.entityId, "SC run ended");
                if (body != null && (body.AttachedToEntity != null || ScResidentDrive.Holds(body.entityId)))
                {
                    try { if (body.AttachedToEntity != null) ScResidentDrive.Exit(body, "sc-run-ended"); } catch (Exception e) { ScLog.Once("rd2-ended-exit", e); }
                    ScResidentDrive.ReleaseRole(body.entityId, body, "run car: the run ended (round RD2)");
                }
                Note(m, "her run ended - the car link drops" + (v != null ? " (" + Name(v) + " stays at " + World.worldToBlockPos(v.position) + ")" : ""));
                ClearLink(m);
            }
            catch (Exception e)
            {
                ScLog.Once("rd2-run-cleared", e);
            }
        }

        /// <summary>
        /// ScCommunity.Leave and RecordDeath, ScRegistry.RemoveMember - BEFORE her record goes: a car SC holds goes back home and
        /// a vehicle save that holds it is waited for (her record carries it no further); a live link drops. died: the owner is
        /// told where the car is (back at home, or where she left it away from home).
        /// </summary>
        public static void OnMemberGone(Member m, string why, bool died)
        {
            CarAtGone(m, why, died);
            // review 7: a fuel settlement her record still owes a car - now if the car is in the world, else it goes with her
            if (m == null || string.IsNullOrEmpty(m.RunCarFuelGuid)) return;
            try { ApplyFuelDue(FindLive(m.RunCarFuelGuid), m.RunCarFuelGuid); }
            catch (Exception e) { ScLog.Once("rd2-gone-fuel", e); }
            if (!string.IsNullOrEmpty(m.RunCarFuelGuid)) Note(m, "she " + why + " - the fuel settlement her car was owed goes with her record (the car is not in the world)");
            m.RunCarFuelGuid = "";
        }

        private static void CarAtGone(Member m, string why, bool died)
        {
            if (m == null || (string.IsNullOrEmpty(m.RunCar) && string.IsNullOrEmpty(m.RunCarSnap))) return;
            try
            {
                Live l = L(m);
                World w = ScCommunity.World;
                VehicleManager vm = VehicleManager.Instance;
                if (!string.IsNullOrEmpty(m.RunCarSnap))
                {
                    string cls, lender;
                    SnapInfo(m, out cls, out lender);
                    bool inList = l.Placed != null;
                    if (!inList)
                    {
                        l.NextPlaceTry = 0f;
                        inList = CheckIn(w, m, l, true, "she " + why) && l.Placed != null;
                        if (!inList && !string.IsNullOrEmpty(m.RunCarSnap)) inList = PlaceAnywhere(w, m, l, why) || PlaceForced(w, m, l, why);
                    }
                    if (!inList && string.IsNullOrEmpty(m.RunCarSnap)) { ClearLink(m); return; }       // the dedupe: the world has it
                    if (inList && vm != null)
                    {
                        // the vehicle save, now and waited for: once her record is gone nothing else carries the car
                        ThreadManager.ThreadInfo running = vm.saveThread;
                        if (running != null && !running.HasTerminated()) running.WaitForEnd();
                        vm.Save();
                        ThreadManager.ThreadInfo ours = vm.saveThread;
                        if (ours != null && !ReferenceEquals(ours, running))
                        {
                            ours.WaitForEnd();
                            saved++;
                            Note(m, "she " + why + " - her car is back in VehicleManager's list and a vehicle save holds it");
                        }
                        else ScLog.Warn(m.Name + ": [rd2] she " + why + " - her car is back in VehicleManager's list, but no vehicle save started now (the next periodic one holds it)");
                        if (died && cls != null) TellOwner(m, null, lender, "scRunCarBack", m.Name, ScCommunity.LocArg(cls));
                    }
                    else ScLog.Err(m.Name + ": [rd2] she " + why + " while SC held her car and it could not be put anywhere - the car is lost (please report)");
                    ClearLink(m);
                    return;
                }
                EntityAlive body = ScCommunity.FindNpc(m.Id);
                EntityVehicle v = Car(m);
                // review 6: as at a capture - the trip stopped, out of the seat, the role off (a dismissed member never drives on)
                if (body != null) BeforeCapture(m, body);
                else if (m.RunCarPhase == RunCarPhase.Driving && v != null) ScResidentDrive.StopTrip(v.entityId, "SC runner gone");
                if (body != null && ScResidentDrive.Holds(body.entityId)) ScResidentDrive.ReleaseRole(body.entityId, body, "run car: she " + why + " (round RD2)");
                Note(m, "she " + why + " - the car link drops" + (v != null ? " (" + Name(v) + " stays at " + World.worldToBlockPos(v.position) + ")" : ""));
                if (died && v != null && !v.IsDead() && !NearHome(m, v.position))
                {
                    Vector3 post = ScCommunity.PostCenter(m);
                    TellOwner(m, v, Lender(v), "scRunCarDied", m.Name, ScCommunity.LocArg(EntityClass.GetEntityClassName(v.entityClass)),
                              Mathf.RoundToInt(ScRunners.XZ(v.position, post)), ScCommunity.LocArg(DirKey(v.position.x - post.x, v.position.z - post.z)));
                }
                ClearLink(m);
            }
            catch (Exception e)
            {
                ScLog.Once("rd2-member-gone", e);
            }
        }

        /// <summary>The car SC holds: its entity class name and its stamp's lender (null / "" when the snapshot does not read).</summary>
        private static void SnapInfo(Member m, out string cls, out string lender)
        {
            cls = null;
            lender = "";
            EntityCreationData ecd = ScRunners.Deserialize(m.RunCarSnap);
            if (ecd == null) return;
            cls = EntityClass.GetEntityClassName(ecd.entityClass);
            int c;
            string g;
            ScVehicleLend.TryStamp(ecd, out c, out g, out lender);
        }

        /// <summary>
        /// OnMemberGone's very last resort: her car's home spot even with another vehicle on it (vanilla spawns the two side by
        /// side and the physics parts them) - never lost while its chunk is in the region files.
        /// </summary>
        private static bool PlaceForced(World w, Member m, Live l, string why)
        {
            Vector3 pos = m.RunCarHome != Vector3.zero ? m.RunCarHome : ScCommunity.PostCenter(m);
            l.NextPlaceTry = 0f;
            return Place(w, m, l, pos + new Vector3(0f, 1.5f, 0f), m.RunCarYaw, true, "she " + why + ", her home spot as it is");
        }

        /// <summary>
        /// ScRunners.OnRegistryLoaded, for every member, before her runner fields are set offline: a car SC holds rides on with a
        /// runner still out (Out; the first Tick's dedupe checks it against VehicleManager's lists) or goes back home (None: the Tick
        /// checks it in); a link with nothing behind it drops. A live phase is left for the Tick (the car is found in the world or
        /// VehicleManager's list near her, or left).
        /// </summary>
        public static void OnLoaded(Member m)
        {
            if (m == null || (string.IsNullOrEmpty(m.RunCar) && string.IsNullOrEmpty(m.RunCarSnap))) return;
            try
            {
                bool runner = m.Status == MemberStatus.OnRun && ScRunners.IsPhysical(m)
                              && (m.RunLeg == RunLeg.Outbound || m.RunLeg == RunLeg.AtSite || m.RunLeg == RunLeg.Inbound);
                RunCarPhase was = m.RunCarPhase;
                if (!string.IsNullOrEmpty(m.RunCarSnap))
                {
                    m.RunCarPhase = runner && was != RunCarPhase.None ? RunCarPhase.Out : RunCarPhase.None;
                    Note(m, "loaded with her car on paper (" + was + (m.RunCarPhase != was ? " -> " + m.RunCarPhase : "") + ", " + m.RunCarSnap.Length + " characters)"
                            + (m.RunCarPhase == RunCarPhase.None ? " - it goes back home" : ""));
                    return;
                }
                if (was == RunCarPhase.None || was == RunCarPhase.Out || was == RunCarPhase.Placing)
                {
                    Note(m, "loaded with a car link and no car to hold (" + was + ") - the link drops");
                    ClearLink(m);
                }
            }
            catch (Exception e)
            {
                ScLog.Once("rd2-loaded", e);
            }
        }

        /// <summary>OnMemberGone's last resort: a clear spot near any player (their chunks are loaded).</summary>
        private static bool PlaceAnywhere(World w, Member m, Live l, string why)
        {
            List<EntityPlayer> all = ScPlayers.All;
            for (int i = 0; i < all.Count; i++)
            {
                Vector3 pos;
                if (all[i] == null || !CarSpot(w, all[i].position, null, SpotNarrow, out pos)) continue;
                l.NextPlaceTry = 0f;
                if (Place(w, m, l, pos, m.RunCarYaw, true, "she " + why + ", home not ready - beside " + (all[i].PlayerDisplayName ?? "a player"))) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ the car itself ----

        /// <summary>Her car in the world: the cached entity id while its stamp still matches, else found by its guid.</summary>
        private static EntityVehicle Car(Member m)
        {
            if (m == null || string.IsNullOrEmpty(m.RunCar)) return null;
            Live l = L(m);
            World w = ScCommunity.World;
            int c;
            string g;
            if (w != null && l.VehicleId >= 0)
            {
                EntityVehicle v = w.GetEntity(l.VehicleId) as EntityVehicle;
                if (v != null && ScVehicleLend.TryStamp(v, out c, out g) && string.Equals(g, m.RunCar, StringComparison.Ordinal)) return v;
            }
            EntityVehicle found = FindLive(m.RunCar);
            l.VehicleId = found != null ? found.entityId : -1;
            return found;
        }

        /// <summary>Review 5: the owners' map markers after SC changed VehicleManager's lists (vanilla does it in RemoveTrackedVehicle).</summary>
        private static void Waypoints(VehicleManager vm)
        {
            try { if (vm != null && ScCommunity.World != null) vm.UpdateVehicleWaypoints(); }
            catch (Exception e) { ScLog.Once("rd2-waypoints", e); }
        }

        /// <summary>Review 9: a vehicle save now when none runs, else the next one soon (TriggerSave: within 10 s).</summary>
        private static void SaveVehiclesSoon(VehicleManager vm)
        {
            if (vm == null) return;
            if (vm.saveThread == null || vm.saveThread.HasTerminated()) vm.Save();
            else vm.TriggerSave();
        }

        /// <summary>
        /// Review 9: ScVehicleLend, a car that stops being lent (its stamp goes). A copy SC placed and still holds: the car is in the
        /// world now and the world's (Appeared), and a vehicle save is asked for at once, so SC lets go of its stamped copy as soon as
        /// possible (a crash before that could bring back a second, stamped car). Review N1: a fuel settlement still owed to this
        /// car (carfuel=) is applied now, the car being in the world - nothing finds it by this guid once the stamp goes; one that
        /// cannot be applied now (someone sits in it) is dropped.
        /// </summary>
        internal static void OnUnlent(EntityVehicle v, string guid)
        {
            if (string.IsNullOrEmpty(guid)) return;
            try
            {
                bool owed = false;
                foreach (Member o in ScCommunities.AllMembers()) if (string.Equals(o.RunCarFuelGuid, guid, StringComparison.Ordinal)) { owed = true; break; }
                if (owed && !ApplyFuelDue(v, guid))
                {
                    foreach (Member o in ScCommunities.AllMembers())
                    {
                        if (!string.Equals(o.RunCarFuelGuid, guid, StringComparison.Ordinal)) continue;
                        Note(o, "her old car stopped being lent with a fuel settlement still owed to it that cannot be applied now (someone sits in it) - it is dropped (prepaid "
                                + F1(o.RunCarFuelPrepaid) + ", about " + Mathf.RoundToInt(o.RunCarFuelDriven) + " m driven on paper)");
                        o.RunCarFuelGuid = "";
                        o.RunCarFuelPrepaid = 0f;
                        o.RunCarFuelDriven = 0f;
                    }
                    ScRegistry.SaveAtomic();
                }
                foreach (Member m in ScCommunities.AllMembers())
                {
                    if (!string.Equals(m.RunCar, guid, StringComparison.Ordinal)) continue;
                    Live l;
                    if (!lives.TryGetValue(m, out l) || l.Placed == null) continue;
                    l.Appeared = true;
                    SaveVehiclesSoon(VehicleManager.Instance);
                    Note(m, "her car stopped being lent while SC still held a copy - a vehicle save now, then SC lets go of it");
                }
            }
            catch (Exception e)
            {
                ScLog.Once("rd2-unlent", e);
            }
        }

        private static EntityVehicle FindLive(string guid)
        {
            VehicleManager vm = VehicleManager.Instance;
            if (vm == null || string.IsNullOrEmpty(guid)) return null;
            int c;
            string g;
            for (int i = 0; i < vm.vehiclesActive.Count; i++)
            {
                EntityVehicle v = vm.vehiclesActive[i];
                if (v != null && ScVehicleLend.TryStamp(v, out c, out g) && string.Equals(g, guid, StringComparison.Ordinal)) return v;
            }
            return null;
        }

        private static EntityCreationData FindUnloaded(string guid)
        {
            VehicleManager vm = VehicleManager.Instance;
            if (vm == null || string.IsNullOrEmpty(guid)) return null;
            int c;
            string g;
            for (int i = 0; i < vm.vehiclesUnloaded.Count; i++)
            {
                EntityCreationData e = vm.vehiclesUnloaded[i];
                if (e != null && ScVehicleLend.TryStamp(e, out c, out g) && string.Equals(g, guid, StringComparison.Ordinal)) return e;
            }
            return null;
        }

        /// <summary>A car with this stamp guid is in VehicleManager's active or unloaded list (the dedupe key).</summary>
        private static bool InLists(string guid)
        {
            return FindLive(guid) != null || FindUnloaded(guid) != null;
        }

        private static string Lender(EntityVehicle v)
        {
            int c;
            string g, lender;
            return ScVehicleLend.TryStamp(v, out c, out g, out lender) ? lender : "";
        }

        /// <summary>A live car's EntityCreationData (VehicleManager's own form: Persistency), packed and read back; null when it does not check.</summary>
        private static string PackCar(EntityVehicle v, string guid)
        {
            try
            {
                return PackEcd(new EntityCreationData(v, StreamModeWrite.Persistency), guid);
            }
            catch (Exception e)
            {
                ScLog.Once("rd2-pack-car", e);
                return null;
            }
        }

        /// <summary>An EntityCreationData packed (ScRunners.PackZ, "2:" gzip) and read back: the class, its data and the stamp's guid must match.</summary>
        private static string PackEcd(EntityCreationData ecd, string guid)
        {
            try
            {
                byte[] bytes;
                using (var ms = new MemoryStream())
                {
                    using (PooledBinaryWriter bw = MemoryPools.poolBinaryWriter.AllocSync(false))
                    {
                        bw.SetBaseStream(ms);
                        ecd.write(bw, StreamModeWrite.Persistency);
                        bw.Flush();
                    }
                    bytes = ms.ToArray();
                }
                if (bytes.Length <= 0 || bytes.Length > MaxSnapBytes) { ScLog.Warn("[rd2] a car's snapshot is " + bytes.Length + " bytes - refused"); return null; }
                string s = ScRunners.PackZ(bytes);
                EntityCreationData back = ScRunners.Deserialize(s);
                int c;
                string g;
                if (back == null || back.entityClass != ecd.entityClass || back.entityData == null || back.entityData.Length <= 0
                    || !ScVehicleLend.TryStamp(back, out c, out g) || !string.Equals(g, guid, StringComparison.Ordinal))
                {
                    ScLog.Warn("[rd2] a car's snapshot check failed (" + bytes.Length + " bytes)");
                    return null;
                }
                return s;
            }
            catch (Exception e)
            {
                ScLog.Once("rd2-pack-ecd", e);
                return null;
            }
        }

        /// <summary>
        /// A car may be put at pos: its chunk loaded, or in the region files (RegionFileManager.ContainsChunkSync: in memory, to be
        /// saved, or on disk) - a car in a chunk the world never saved is removed at the next load (CheckPersistentData).
        /// </summary>
        private static bool ChunkOk(World w, Vector3 pos, out string why)
        {
            why = null;
            int cx = World.toChunkXZ(Mathf.FloorToInt(pos.x)), cz = World.toChunkXZ(Mathf.FloorToInt(pos.z));
            if (w.GetChunkSync(cx, cz) != null) return true;
            ChunkProviderGenerateWorld gen = w.ChunkCache != null ? w.ChunkCache.ChunkProvider as ChunkProviderGenerateWorld : null;
            RegionFileManager rfm = gen != null ? gen.m_RegionFileManager : null;
            if (rfm == null) { why = "the chunk is not loaded and the region files cannot be asked"; return false; }
            if (rfm.ContainsChunkSync(WorldChunkCache.MakeChunkKey(cx, cz))) return true;
            why = "the chunk is neither loaded nor in the region files";
            return false;
        }

        /// <summary>Another vehicle (in the world or VehicleManager's unloaded list) within r meters of pos.</summary>
        private static bool Occupied(Vector3 pos, float r)
        {
            VehicleManager vm = VehicleManager.Instance;
            if (vm == null) return false;
            float r2 = r * r;
            for (int i = 0; i < vm.vehiclesActive.Count; i++)
                if (vm.vehiclesActive[i] != null && (vm.vehiclesActive[i].position - pos).sqrMagnitude < r2) return true;
            for (int i = 0; i < vm.vehiclesUnloaded.Count; i++)
                if (vm.vehiclesUnloaded[i] != null && (vm.vehiclesUnloaded[i].pos - pos).sqrMagnitude < r2) return true;
            return false;
        }

        // ------------------------------------------------------------------ round RD3: a spot for the car ----

        /// <summary>
        /// Round RD3: CarSpot's rings - SpotStep apart from SpotFirst, out to SpotNarrow (beside her, a check-in near home) or
        /// SpotWide (before a car stays on paper with her); SpotBearings bearings a ring (22.5 degrees apart).
        /// </summary>
        private const float SpotFirst = 6f, SpotStep = 3f, SpotNarrow = 30f, SpotWide = 60f;
        private const int SpotBearings = 16;
        /// <summary>Round RD3: a car is put no nearer to another vehicle (meters) or a player.</summary>
        private const float SpotVehicleClear = 6f, SpotPlayerClear = 3f;
        /// <summary>Round RD3: one search reads at most this many block columns (main thread); spots past it are not tried ("budget").</summary>
        private const int SpotColumnBudget = 4000;
        /// <summary>Round RD3: the per-search column cache, a square SpotGridHalf blocks each way round 'near' (SpotWide and the margin).</summary>
        private const int SpotGridHalf = 66, SpotGridSide = SpotGridHalf * 2 + 1;
        private static readonly int[] spotColStamp = new int[SpotGridSide * SpotGridSide];
        private static readonly int[] spotColVal = new int[SpotGridSide * SpotGridSide];
        private static int spotGen, spotCols;
        private static Chunk spotChunk;
        private static long spotChunkKey = long.MinValue;
        /// <summary>Round RD3: the last search for the log - on a failure its tally, on a success how far and which way the spot is.</summary>
        private static string spotWhy = "";
        /// <summary>Round RD3: CarColumn's answers under 0 (a stand height is 0 or more).</summary>
        private const int ColNoChunk = -1, ColNoGround = -2, ColBlocked = -3, ColRoofed = -4, ColWater = -5;
        /// <summary>Round RD3: the tally's slots, in the order its line lists them (review S3: in view; N4: the way to it not clear).</summary>
        private const int TSlope = 0, TBlocked = 1, TRoofed = 2, TWater = 3, TNoGround = 4, TNoChunk = 5, TVehicle = 6, TPlayer = 7, TColliders = 8, TView = 9, TWay = 10, TBudget = 11;
        private static readonly string[] tallyNames = { "slope", "blocked", "roofed", "water", "no ground", "no chunk", "vehicle near", "player near", "no colliders", "in view", "way not clear", "budget" };
        private static readonly int[] tally = new int[12];
        /// <summary>Round RD3 (review S3): spots refused for being in a player's view since BesideUse cleared it (SeenClock reads it).</summary>
        private static int spotViewRefusals;
        /// <summary>
        /// Round RD3 (review N4): past SpotNarrow, the way to a spot is read every WayStep blocks along the straight line; a rise
        /// or fall of more than WayRise blocks from one reading to the next, or water, and it is not clear.
        /// </summary>
        private const float WayStep = 2f;
        private const int WayRise = 2;

        /// <summary>Round RD3 (reviews S1, S3, N4): what a CarSpot search is for.</summary>
        private enum SpotUse
        {
            /// <summary>A check-in near home or beside a player: the spot's colliders only when near's are in (it may appear later).</summary>
            Home,
            /// <summary>Her car beside her in the world: the spot's colliders in, never a spot a player sees, past SpotNarrow a clear way first.</summary>
            Beside,
            /// <summary>Beside with the view rule given up (searches refused seen spots for RunPopInMaxWait).</summary>
            BesideSeen,
        }
        /// <summary>Round RD3: the footprint's 25 columns, the center first, then the corners (a slope shows there first), then the rest.</summary>
        private static readonly int[] footX, footZ;
        /// <summary>Round RD3: a column's stand heights, nearest the terrain's height first (t+1 is the cell on the terrain).</summary>
        private static readonly int[] colSteps = { 1, 0, 2, -1, -2, -3 };

        private struct SpotTry
        {
            public float R, Off;                                                 // the ring's radius; degrees off the bearing ahead (+ right)
        }

        private static SpotTry[] spotAhead, spotRound;

        static ScRunCars()
        {
            var cells = new List<int[]>();
            cells.Add(new[] { 0, 0 });
            cells.Add(new[] { -2, -2 }); cells.Add(new[] { 2, -2 }); cells.Add(new[] { -2, 2 }); cells.Add(new[] { 2, 2 });
            for (int dx = -2; dx <= 2; dx++)
                for (int dz = -2; dz <= 2; dz++)
                    if (!(dx == 0 && dz == 0) && !(Math.Abs(dx) == 2 && Math.Abs(dz) == 2)) cells.Add(new[] { dx, dz });
            footX = new int[cells.Count];
            footZ = new int[cells.Count];
            for (int i = 0; i < cells.Count; i++) { footX[i] = cells[i][0]; footZ[i] = cells[i][1]; }
        }

        /// <summary>
        /// Round RD3: the spots in the order they are tried, every ring out to SpotWide. Ahead (the search has a goal): by
        /// R x (1 + (1 - cos Off) / 2) - the nearest first, a spot behind her counting as twice as far as one ahead - then the
        /// nearer, then the smaller turn, right before left. Round (no goal): ring by ring, the smaller turn off north first.
        /// </summary>
        private static SpotTry[] SpotOrder(bool ahead)
        {
            SpotTry[] have = ahead ? spotAhead : spotRound;
            if (have != null) return have;
            var list = new List<SpotTry>();
            for (int ri = 0; SpotFirst + ri * SpotStep <= SpotWide + 0.01f; ri++)
            {
                for (int k = 0; k < SpotBearings; k++)
                {
                    int s = k <= SpotBearings / 2 ? k : k - SpotBearings;          // 0, 1 .. 8, -7 .. -1
                    list.Add(new SpotTry { R = SpotFirst + ri * SpotStep, Off = s * (360f / SpotBearings) });
                }
            }
            Comparison<SpotTry> byRing = (a, b) =>
            {
                int c = a.R.CompareTo(b.R);
                if (c == 0) c = Math.Abs(a.Off).CompareTo(Math.Abs(b.Off));
                return c != 0 ? c : b.Off.CompareTo(a.Off);
            };
            if (ahead) list.Sort((a, b) => { int c = SpotCost(a).CompareTo(SpotCost(b)); return c != 0 ? c : byRing(a, b); });
            else list.Sort(byRing);
            have = list.ToArray();
            if (ahead) spotAhead = have; else spotRound = have;
            return have;
        }

        private static float SpotCost(SpotTry s)
        {
            return s.R * (1f + 0.5f * (1f - Mathf.Cos(s.Off * Mathf.Deg2Rad)));
        }

        /// <summary>
        /// Round RD3 (was: 24 spots 6-12 m away on 8 bearings, every column of the footprint stood on by GroundSpot's rule - a
        /// grass tuft or a small rock was a floor a block up, so one on a slope failed the footprint): a spot for a car between
        /// rMin and rMax from 'near' on SpotBearings bearings a ring, ahead toward 'goal' first (SpotOrder; no goal: ring by ring).
        /// A 5x5 footprint whose columns (CarColumn: a solid floor, three cells a car drives through - grass, flowers, shrubs and
        /// small rocks count as room, trees, solid blocks and water never - and open sky) stand within a block of its center's,
        /// no tree, wall or rock it collides with one block round it (Hard), no vehicle within SpotVehicleClear, no player within
        /// SpotPlayerClear, and when the colliders are in round 'near', in round the spot too (else the car may not appear soon).
        /// Round RD3 for her car beside her (use Beside, BesideSeen): the spot's colliders always in (review S1: near a remote
        /// player 'near' may have none, and a car put where there are none is never made); (S3, Beside) no spot a player sees
        /// (ScRunners.PopInSeen, "in view"); (N4) past SpotNarrow a spot with a clear way to it (WayClear) before one without -
        /// the first without is kept and taken only when no spot with one is found ("way not clear").
        /// pos: 0.4 m over the footprint's highest floor (at most 2.4 m over its lowest: under a vehicle's fall damage). spotWhy
        /// says how far and which way, or on a failure the tally of why each spot was refused. Main thread; at most
        /// SpotColumnBudget columns a search, each read once (a per-search cache).
        /// </summary>
        private static bool CarSpot(World w, Vector3 near, Vector3? goal, float rMax, out Vector3 pos, float rMin = 0f, SpotUse use = SpotUse.Home)
        {
            pos = near;
            Array.Clear(tally, 0, tally.Length);
            if (w == null) { spotWhy = "no world"; return false; }
            if (++spotGen == int.MaxValue) { spotGen = 1; Array.Clear(spotColStamp, 0, spotColStamp.Length); }
            spotCols = 0;
            spotChunk = null;
            spotChunkKey = long.MinValue;
            int cx = Mathf.FloorToInt(near.x), cz = Mathf.FloorToInt(near.z);
            float baseYaw = 0f;                                                  // degrees clockwise from north (+z), x = sin
            bool ahead = false;
            if (goal.HasValue)
            {
                Vector3 d = goal.Value - near;
                d.y = 0f;
                if (d.sqrMagnitude > 1f) { baseYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; ahead = true; }
            }
            bool beside = use != SpotUse.Home;
            bool colliders = beside || w.IsChunkAreaCollidersLoaded(near);
            SpotTry[] order = SpotOrder(ahead);
            int tried = 0;
            bool hasLater = false;
            Vector3 later = near;
            int laterTried = 0;
            float laterOff = 0f;
            try
            {
                for (int i = 0; i < order.Length; i++)
                {
                    SpotTry s = order[i];
                    if (s.R > rMax + 0.01f || s.R < rMin - 0.01f) continue;
                    if (spotCols >= SpotColumnBudget) { tally[TBudget]++; continue; }
                    tried++;
                    float a = (baseYaw + s.Off) * Mathf.Deg2Rad;
                    int bx = Mathf.FloorToInt(near.x + Mathf.Sin(a) * s.R), bz = Mathf.FloorToInt(near.z + Mathf.Cos(a) * s.R);
                    int top;
                    int no = Footprint(w, cx, cz, bx, bz, out top);
                    if (no >= 0) { tally[no]++; continue; }
                    Vector3 p = new Vector3(bx + 0.5f, top + 0.4f, bz + 0.5f);
                    if (Occupied(p, SpotVehicleClear)) { tally[TVehicle]++; continue; }
                    if (PlayerWithin(p, SpotPlayerClear)) { tally[TPlayer]++; continue; }
                    if (colliders && !w.IsChunkAreaCollidersLoaded(p)) { tally[TColliders]++; continue; }
                    if (use == SpotUse.Beside && ScRunners.PopInSeen(p)) { tally[TView]++; spotViewRefusals++; continue; }
                    if (beside && s.R > SpotNarrow + 0.01f && !WayClear(w, near, p))
                    {
                        tally[TWay]++;
                        if (!hasLater) { hasLater = true; later = p; laterTried = tried; laterOff = s.Off; }
                        continue;
                    }
                    pos = p;
                    spotWhy = Mathf.RoundToInt(ScRunners.XZ(near, p)) + " m from her" + (ahead ? Way(s.Off) : "") + ", spot " + tried + " tried";
                    return true;
                }
            }
            finally
            {
                spotChunk = null;
            }
            if (hasLater)
            {
                pos = later;
                spotWhy = Mathf.RoundToInt(ScRunners.XZ(near, later)) + " m from her" + (ahead ? Way(laterOff) : "") + ", spot " + laterTried + " tried, its way not clear"
                          + " (a steep step or water on the straight line; no spot out to " + Mathf.RoundToInt(rMax) + " m had a clear one, " + tried + " tried)";
                return true;
            }
            var sb = new System.Text.StringBuilder();
            sb.Append("no spot for the car ").Append(rMin > 0f ? Mathf.RoundToInt(rMin) + "-" : "within ").Append(Mathf.RoundToInt(rMax)).Append(rMin > 0f ? " m from " : " m of ").Append(XZs(near))
              .Append(" (").Append(tried).Append(" spots");
            for (int k = 0; k < tally.Length; k++) if (tally[k] > 0) sb.Append(", ").Append(tallyNames[k]).Append(' ').Append(tally[k]);
            sb.Append(", ").Append(spotCols).Append(" columns read)");
            spotWhy = sb.ToString();
            return false;
        }

        /// <summary>Round RD3: which way a spot lies from the bearing ahead, for the log.</summary>
        private static string Way(float off)
        {
            int d = Mathf.RoundToInt(Mathf.Abs(off));
            return d == 0 ? ", straight ahead" : d >= 180 ? ", behind" : ", " + d + " degrees " + (off > 0f ? "right" : "left") + " of ahead";
        }

        /// <summary>
        /// Round RD3: the 5x5 footprint centered on (bx, bz): its highest floor (top), or the tally slot that refused it. Every
        /// column a car's stand (CarColumn) within a block of the center's; the ring one block round it free of anything Hard
        /// from the lowest floor to two cells over the highest.
        /// </summary>
        private static int Footprint(World w, int cx, int cz, int bx, int bz, out int top)
        {
            top = 0;
            int c = Col(w, cx, cz, bx, bz);
            if (c < 0) return ColTally(c);
            int lo = c, hi = c;
            for (int i = 1; i < footX.Length; i++)
            {
                int y = Col(w, cx, cz, bx + footX[i], bz + footZ[i]);
                if (y < 0) return ColTally(y);
                if (Math.Abs(y - c) > 1) return TSlope;
                if (y < lo) lo = y;
                if (y > hi) hi = y;
            }
            for (int dx = -3; dx <= 3; dx++)
            {
                for (int dz = -3; dz <= 3; dz++)
                {
                    if (Math.Abs(dx) != 3 && Math.Abs(dz) != 3) continue;
                    Chunk ch = SpotChunk(w, bx + dx, bz + dz);
                    if (ch == null) return TNoChunk;
                    int lx = World.toBlockXZ(bx + dx), lz = World.toBlockXZ(bz + dz);
                    for (int y = Math.Max(1, lo); y <= Math.Min(253, hi + 2); y++)
                        if (Hard(ch.GetBlock(lx, y, lz), y >= hi)) return TBlocked;          // review N6: from the wheels' level (hi) up
                }
            }
            top = hi;
            return -1;
        }

        private static int ColTally(int col)
        {
            switch (col)
            {
                case ColNoChunk: return TNoChunk;
                case ColBlocked: return TBlocked;
                case ColRoofed: return TRoofed;
                case ColWater: return TWater;
                default: return TNoGround;
            }
        }

        /// <summary>Round RD3: CarColumn through the per-search cache (columns outside its square are read each time).</summary>
        private static int Col(World w, int cx, int cz, int x, int z)
        {
            int gx = x - cx + SpotGridHalf, gz = z - cz + SpotGridHalf;
            int idx = -1;
            if (gx >= 0 && gx < SpotGridSide && gz >= 0 && gz < SpotGridSide)
            {
                idx = gx * SpotGridSide + gz;
                if (spotColStamp[idx] == spotGen) return spotColVal[idx];
            }
            spotCols++;
            int v = CarColumn(w, x, z);
            if (idx >= 0) { spotColStamp[idx] = spotGen; spotColVal[idx] = v; }
            return v;
        }

        /// <summary>
        /// Round RD3: the height a car stands at in one column (the cell over its floor), or why none (ColNoChunk ...): a floor of
        /// terrain or a solid block (ScCommunity.SolidFloor - never a plant, a model, a tree, a rock or water), the three cells
        /// over it room for a car (CarRoom, no water), and open sky over them (the chunk's heightmap, the highest block that is
        /// not air: never under a roof or a bridge). The heights nearest the chunk's terrain height first (colSteps). Reads the
        /// chunk's own arrays only.
        /// </summary>
        private static int CarColumn(World w, int x, int z)
        {
            Chunk ch = SpotChunk(w, x, z);
            if (ch == null) return ColNoChunk;
            int lx = World.toBlockXZ(x), lz = World.toBlockXZ(z);
            int t = ch.GetTerrainHeight(lx, lz);
            int sky = ch.GetHeight(lx, lz);
            int worst = ColNoGround;
            for (int i = 0; i < colSteps.Length; i++)
            {
                int y = t + colSteps[i];
                if (y < 2 || y > 250) continue;
                if (!ScCommunity.SolidFloor(ch.GetBlock(lx, y - 1, lz)) || ch.IsWater(lx, y - 1, lz)) continue;
                int bad = 0;
                for (int h = 0; h < 3 && bad == 0; h++)
                {
                    if (ch.IsWater(lx, y + h, lz)) bad = ColWater;
                    else if (!CarRoom(ch.GetBlock(lx, y + h, lz))) bad = ColBlocked;
                }
                if (bad == 0 && sky > y + 2) bad = ColRoofed;
                if (bad == 0) return y;
                if (worst == ColNoGround || bad == ColWater) worst = bad;
            }
            return worst;
        }

        /// <summary>
        /// Round RD3: a cell a car may be put into and drives through: air, or a plant or small decoration that does not stop
        /// movement - grass, flowers (the two-cell wild flowers too: a child cell reads as its parent), shrubs, bushes and the
        /// small rocks the biomes scatter (the grass and billboard plant shapes, Block.IsTerrainDecoration). Never a block that
        /// stops movement (a tree, a boulder, a wall), a tree's model, a container or other tile entity, a trap or water. In the
        /// user's pine forest (2026-12-11) most cells over the ground round the spot were tall and short grass.
        /// </summary>
        private static bool CarRoom(BlockValue b)
        {
            if (b.isair) return true;
            if (b.isWater) return false;
            Block bl = b.Block;
            if (bl == null || bl.shape == null || bl.IsCollideMovement || bl.HasTileEntity || bl is BlockModelTree || bl.shape is BlockShapeDistantDeco
                || bl is BlockDamage || bl is BlockMine) return false;
            return bl.shape is BlockShapeGrass || bl.shape is BlockShapeBillboardPlant || bl.IsTerrainDecoration;
        }

        /// <summary>
        /// Round RD3: a block beside the footprint the car's body may not be put against: a tree or a boulder (a multi-block,
        /// or its cells, that stops movement) at any height; at or over the level the car stands at (above: the cell over the
        /// footprint's highest floor and up - review N6: was only over it, so a curb or a sandbag on the ground by the footprint
        /// went unseen, and the corners of a car put diagonally reach there), anything else that stops movement but terrain (a
        /// wall, a fence, a stump, a curb). Plants and the small rocks never.
        /// </summary>
        private static bool Hard(BlockValue b, bool above)
        {
            if (b.isair) return false;
            Block bl = b.Block;
            if (bl == null || !bl.IsCollideMovement) return false;
            if (bl.isMultiBlock || b.ischild || bl is BlockModelTree || bl.shape is BlockShapeDistantDeco) return true;
            return above && (bl.shape == null || !bl.shape.IsTerrain());
        }

        /// <summary>
        /// Round RD3 (review N4): a walk from 'near' to p looks clear - the terrain along the straight line, read every WayStep
        /// blocks (Chunk.GetTerrainHeight), rises or falls at most WayRise blocks from one reading to the next and has no water on
        /// it. A hint only: a building, a fence or a rock on the way is not read (she walks around it).
        /// </summary>
        private static bool WayClear(World w, Vector3 near, Vector3 p)
        {
            float dx = p.x - near.x, dz = p.z - near.z;
            int n = Mathf.Max(1, Mathf.CeilToInt(Mathf.Sqrt(dx * dx + dz * dz) / WayStep));
            int last = int.MinValue;
            for (int i = 0; i <= n; i++)
            {
                float f = (float)i / n;
                int x = Mathf.FloorToInt(near.x + dx * f), z = Mathf.FloorToInt(near.z + dz * f);
                Chunk ch = SpotChunk(w, x, z);
                if (ch == null) return false;
                int lx = World.toBlockXZ(x), lz = World.toBlockXZ(z);
                int h = ch.GetTerrainHeight(lx, lz);
                if (h < 254 && ch.IsWater(lx, h + 1, lz)) return false;
                if (last != int.MinValue && Math.Abs(h - last) > WayRise) return false;
                last = h;
            }
            return true;
        }

        /// <summary>Round RD3: the loaded chunk holding block column (x, z), the last one kept for the search.</summary>
        private static Chunk SpotChunk(World w, int x, int z)
        {
            int ccx = World.toChunkXZ(x), ccz = World.toChunkXZ(z);
            long key = WorldChunkCache.MakeChunkKey(ccx, ccz);
            if (key == spotChunkKey) return spotChunk;
            spotChunk = w.GetChunkSync(ccx, ccz) as Chunk;
            spotChunkKey = key;
            return spotChunk;
        }

        private static bool PlayerWithin(Vector3 p, float r)
        {
            List<EntityPlayer> all = ScPlayers.All;
            for (int i = 0; i < all.Count; i++) if (all[i] != null && (all[i].position - p).sqrMagnitude < r * r) return true;
            return false;
        }

        /// <summary>Round RD3: where her car heads on this leg - the site on the way out, home after it.</summary>
        private static Vector3 CarGoal(Member m)
        {
            return m.RunLeg == RunLeg.Outbound ? ScRunners.C(m.LegTo) : m.RunCarHome;
        }

        /// <summary>The yaw that faces 'goal' from pos (flat), 'fallback' when they are one spot.</summary>
        private static float Yaw(Vector3 goal, Vector3 pos, float fallback)
        {
            Vector3 face = goal - pos;
            face.y = 0f;
            return face.sqrMagnitude > 0.01f ? Quaternion.LookRotation(face).eulerAngles.y : fallback;
        }

        /// <summary>Round RD3: a spot's block x and z for the log (a position on paper has no meaningful height: its y is a straight line between the leg's ends).</summary>
        private static string XZs(Vector3 p)
        {
            return Mathf.FloorToInt(p.x).ToString(CultureInfo.InvariantCulture) + ", " + Mathf.FloorToInt(p.z).ToString(CultureInfo.InvariantCulture);
        }

        // ------------------------------------------------------------------ the route ----

        /// <summary>The straight-line meters left to drive from 'at': out to the site and home (Outbound), home (AtSite, Inbound), none after.</summary>
        private static float Remaining(Member m, Vector3 at)
        {
            Vector3 home = m.RunCarHome != Vector3.zero ? m.RunCarHome : ScCommunity.PostCenter(m);
            switch (m.RunLeg)
            {
                case RunLeg.Outbound:
                {
                    Vector3 site = ScRunners.C(m.LegTo);
                    return ScRunners.XZ(at, site) + ScRunners.XZ(site, home);
                }
                case RunLeg.AtSite:
                case RunLeg.Inbound:
                    return ScRunners.XZ(at, home);
                default:
                    return 0f;
            }
        }

        private static bool NearHome(Member m, Vector3 pos)
        {
            return ScRunners.XZ(pos, ScCommunity.PostCenter(m)) <= PickRadius;
        }

        private static void SetPhase(Member m, Live l, RunCarPhase p, float t)
        {
            m.RunCarPhase = p;
            l.PhaseSince = t;
            l.ReachLate = false;                 // round RD2b: per phase
            l.WaitSaid = false;
            l.NearestAt = -1f;
            l.Arriving = false;
            l.Holding = false;                   // round RD3
            l.SeenSince = -1f;                   // round RD3 (review S3)
        }

        private static string Name(EntityVehicle v) { return ScDriveTest.CarName(v); }
        private static string Pct(float f) { return Mathf.RoundToInt(f * 100f) + "%"; }
        private static string F1(float f) { return f.ToString("0.#", CultureInfo.InvariantCulture); }

        // ------------------------------------------------------------------ sc runners ----

        /// <summary>sc runners' part for one member: the car's phase, which, where and what SC holds.</summary>
        public static string Describe(Member m)
        {
            if (m == null || (string.IsNullOrEmpty(m.RunCar) && string.IsNullOrEmpty(m.RunCarSnap))) return "";
            Live l;
            lives.TryGetValue(m, out l);
            EntityVehicle v = ScCommunity.IsHost ? FindLive(m.RunCar) : null;
            return ", car " + m.RunCarPhase + " (" + (m.RunCar.Length > 8 ? m.RunCar.Substring(0, 8) : m.RunCar) + ")"
                   + (v != null ? " " + Name(v) + " at " + World.worldToBlockPos(v.position) + ", fuel " + Pct(v.vehicle.GetFuelPercent()) + ", health " + Pct(v.vehicle.GetHealthPercent()) : "")
                   + (!string.IsNullOrEmpty(m.RunCarSnap) ? ", SC holds it (" + m.RunCarSnap.Length + " chars" + (m.RunCarPrepaid > 0f ? ", " + F1(m.RunCarPrepaid) + " fuel prepaid" : "") + ")" : "")
                   + (l != null && l.Placed != null ? ", placed, " + (l.SaveStarted ? "the vehicle save is running" : "waiting for a vehicle save") : "")
                   + ", home spot " + World.worldToBlockPos(m.RunCarHome) + ", pace " + Mps(m).ToString("0.#", CultureInfo.InvariantCulture) + " m/s";
        }

        /// <summary>sc runners' summary line: the switch, the settings and the session's counters, then the latest [rd2] lines.</summary>
        public static void Report(Action<string> output)
        {
            output("[SC] run cars (round RD2): " + (ScConfig.ResidentDrivers ? "on" : "OFF (ResidentDrivers)") + ", up to " + MaxDist(new Offer()) + " m, "
                   + ScConfig.RunCarMps.ToString("0.#", CultureInfo.InvariantCulture) + " m/s on paper, haul x" + ScConfig.RunCarHaulMult.ToString("0.##", CultureInfo.InvariantCulture)
                   + ", " + ScResidentDrive.BindReport() + "; this session: offered " + offers + ", fuel refusals " + refused + ", drives " + drives + ", arrivals " + arrivals
                   + ", faults " + faults + ", wrecks " + wrecks + ", checkouts " + checkouts + ", placed " + placed + ", saved " + saved + ", deduped " + deduped + ", adopted " + adopted);
            for (int i = 0; i < recent.Count; i++) output("[SC]   " + recent[i]);
        }

        // ------------------------------------------------------------------ round N35p: 0-XNPCCore's service line ----

        /// <summary>
        /// Round N35p (the user's decision Q1, 2026-12-10: silence it for runners). 0-XNPCCore's public 3.5.00 services a car on
        /// its own before a trip and after parking once its fuel is under Settings.xml's ServiceFuelBelowPercent (50; 30 in the
        /// pre-release), and when nobody aboard has gas cans or repair kits it says so once per stop
        /// (SdcsDriveRunner.NothingToUse: SdcsSayLine.Say(pilot, "drive.servicenone"), "I've got no gas cans or repair kits.").
        /// A run's tank is filled only to what the round trip needs (FuelFor), so on most short runs she would say it before
        /// she set off and again after parking. The narrowest hook: a prefix on 0-XNPCCore's one say-line seam (SdcsSayLine.Say,
        /// Patches_Craft.SayLineTarget - Patch_BookSay's target too) that drops exactly that line id for a body on one of SC's
        /// runs (her record OnRun with a leg: ScRunners.IsRun; or a run's car still hers: HasCar). 0-XNPCCore's service itself
        /// runs as before (she still refuels from cans she carries), and anyone else - a follower, an enlisted enclave person,
        /// a hired stranger - still says the line. Host / server (where 0-XNPCCore drives); a client has no registry and lets
        /// every line through.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_RunnerServiceLine
        {
            /// <summary>0-XNPCCore's SdcsDriveRunner.ServiceNoneLine.</summary>
            public const string LineId = "drive.servicenone";

            [HarmonyPrepare]
            public static bool Prepare()
            {
                try
                {
                    if (Patches_Craft.SayLineTarget() != null) return true;
                    ScLog.Err("SdcsSayLine.Say(EntityAlive, string) not found (0-XNPCCore update?) - SurvivorCommunity's round N35p: a runner on a supply run says 0-XNPCCore's \"no gas cans or repair kits\" line");
                }
                catch (Exception e)
                {
                    ScLog.Once("rd2-servicenone-bind", e);
                }
                return false;
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return Patches_Craft.SayLineTarget(); }

            /// <summary>__0 the speaker, __1 the line id (by position, as Patch_BookSay).</summary>
            [HarmonyPrefix]
            public static bool Prefix(EntityAlive __0, string __1)
            {
                try
                {
                    if (__0 == null || !string.Equals(__1, LineId, StringComparison.Ordinal) || !ScRegistry.Loaded) return true;
                    Member m = ScRegistry.GetMember(__0.entityId);
                    if (m == null || (!ScRunners.IsRun(m) && !HasCar(m))) return true;
                    // a log line, also among sc runners' latest [rd2] lines
                    Note(m, "0-XNPCCore's \"no gas cans or repair kits\" line silenced - a run's tank holds the trip's fuel (round N35p)");
                    return false;
                }
                catch (Exception e)
                {
                    ScLog.Once("rd2-servicenone", e);
                    return true;
                }
            }
        }
    }
}
