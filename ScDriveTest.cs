using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round RD1, phase 0 (the resident driving study's spike): "sc drivetest &lt;id|name&gt; [meters]" seats an online resident of
    /// this console's community at the wheel of a 4+ wheel ground vehicle near her and sends her N meters (200 unless given)
    /// along its nose, with no leader, through 0-XNPCCore 3.5.00's public SdcsDriveOrders.DriveTo - then watches what happens
    /// and logs it. It proves (or disproves) in game what the study could only read in code: no ejection before the start,
    /// she gets out by herself on arrival, the trip survives with no leader, and what 0-XNPCCore's 90 m avatar rule does to it
    /// (risk 7). Host or server only (0-XNPCCore drives on the server). One test at a time; "sc drivetest stop" ends it.
    ///
    /// The start, in one call (the study's recipe, 1.2; its risk 2 - a second between the seat and the trip and NPCCore's ride
    /// tick puts her out): the vehicle (a lent one of this community's within SearchMeters, else the nearest one that
    /// qualifies), the Driver role (ScResidentDrive.GiveRole: synced, held), her seat 0 (NPCCore's SdcsVehicleRide.SeatIn by
    /// name; vanilla's StartAttachToEntity without it), ArrivalCount noted, then DriveTo. A refusal puts her out and takes the role
    /// off with NPCCore's own words (say, sayKey) in the log.
    ///
    /// The watch (Tick, ScTicker's world steps, once a second): the trip's state as it changes; a pre-trip service (NPCCore has
    /// her out of the seat to refuel or repair, then back in: never called a fault); the arrival (ArrivalCount up); her getting
    /// out (by herself, after an arrival or as a fault); the vehicle gone; her body gone; and - risk 7 - an arrival she is still
    /// seated after (NPCCore's hold, DriveHoldReleaseSeconds, and ArrivalGraceSeconds more): logged, and SC puts her out itself
    /// (ExitNow by name). A trip gone with no arrival while she still sits there FaultGraceSeconds is put out the same way.
    /// Every event line carries the nearest player's distance, whether her model is visible (EntityNPC.VisiblityCheck hides
    /// beyond 90 m) and whether her AvatarSdcsNpcController (whose once-a-second pass runs NPCCore's ride tick) is enabled, and
    /// her UAI action and task. A progress line every ProgressSeconds; TimeoutSeconds in all. At the end the role comes off
    /// (ScResidentDrive.ReleaseRole) and ScTicker's resident rules take her back to her post.
    ///
    /// A world shutdown mid-drive ends the watch (Reset) but leaves the role in the save on purpose: the next session's load
    /// sweep (ScResidentDrive.Sweep) is what takes it off, so TESTING.md's quit-mid-drive step tests it.
    /// </summary>
    public static class ScDriveTest
    {
        /// <summary>The farthest a vehicle may stand from her (the study's "near her").</summary>
        public const float SearchMeters = 30f;
        public const float DefaultMeters = 200f;
        public const float MinMeters = 20f, MaxMeters = 1000f;
        /// <summary>After NPCCore's arrival hold, this much more before an arrival still seated counts as risk 7.</summary>
        public const float ArrivalGraceSeconds = 6f;
        /// <summary>No trip, no service and no arrival while she still sits at the wheel this long: a fault NPCCore did not end.</summary>
        public const float FaultGraceSeconds = 5f;
        public const float ProgressSeconds = 10f;
        public const float TimeoutSeconds = 600f;
        private const int KeptLines = 24;

        private sealed class Watch
        {
            public int MemberId, Community, NpcId, VehicleId;
            public string Name = "", Car = "";
            public Vector3 Goal;
            public int ArrivalsBefore;
            public float StartedAt, ArrivedAt = -1f, StillSince = -1f, NextProgress;
            public bool WasSeated, Arrived, ServiceSeen;
            public string LastTrip;
            public float FarthestFromPlayer;
        }

        private static Watch watch;
        private static readonly List<string> recent = new List<string>();
        private static int runs, arrivals, faults;

        /// <summary>Round RD2: this body is the running drive test's (ScRunCars leaves its role to the test).</summary>
        internal static bool Watching(int npcId)
        {
            return watch != null && watch.NpcId == npcId;
        }

        /// <summary>World start and shutdown (ScResidentDrive.Reset): the watch ends with the world (the role stays in the save: the sweep's).</summary>
        internal static void Reset()
        {
            if (watch != null) ScLog.Out("[drivetest] the world is shutting down with " + watch.Name + "'s drive test running - her Driver role stays in the save for the load sweep (round RD1)");
            watch = null;
            recent.Clear();
        }

        // ------------------------------------------------------------------ the console ----

        /// <summary>sc drivetest [&lt;id|name&gt; [meters] | stop]. player: who typed it (null on a server's own console).</summary>
        public static void ConsoleCmd(List<string> p, Action<string> output, EntityPlayer player)
        {
            ScConfig.EnsureParsed();
            if (!ScCommunity.IsHost || !ScRegistry.Loaded) { output("[SC] sc drivetest runs on the host or the server only (0-XNPCCore drives there)"); return; }
            if (p.Count < 2) { Status(output); return; }
            if (p[1].Equals("stop", StringComparison.OrdinalIgnoreCase)) { Stop(output); return; }
            float meters = DefaultMeters;
            if (p.Count > 2 && !float.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out meters))
            {
                output("[SC] usage: sc drivetest <member id|name> [meters] | stop - meters is a number (" + MinMeters + " to " + MaxMeters + ", default " + DefaultMeters + ")");
                return;
            }
            meters = Mathf.Clamp(meters, MinMeters, MaxMeters);
            Start(p[1], meters, output, player);
        }

        private static void Status(Action<string> output)
        {
            output("[SC] drive test (round RD1, phase 0): " + ScResidentDrive.BindReport() + "; " + ScResidentDrive.RoleReport()
                   + "; tests " + runs + ", arrivals " + arrivals + ", faults " + faults
                   + (ScConfig.ResidentDrivers ? "" : "; ResidentDrivers is off (lending and runs are off - this console test still runs)"));
            if (watch == null) output("[SC] no drive test running - sc drivetest <member id|name> [meters] starts one, sc drivetest stop ends it");
            else
            {
                World w = ScCommunity.World;
                EntityAlive npc = w != null ? w.GetEntity(watch.NpcId) as EntityAlive : null;
                EntityVehicle v = w != null ? w.GetEntity(watch.VehicleId) as EntityVehicle : null;
                output("[SC] running: " + Line("now", npc, v));
            }
            for (int i = 0; i < recent.Count; i++) output("[SC] " + recent[i]);
        }

        private static void Stop(Action<string> output)
        {
            if (watch == null) { output("[SC] no drive test is running"); return; }
            World w = ScCommunity.World;
            EntityAlive npc = w != null ? w.GetEntity(watch.NpcId) as EntityAlive : null;
            bool stopped = ScResidentDrive.StopTrip(watch.VehicleId, "sc drivetest stop");
            if (npc != null && npc.AttachedToEntity != null) ScResidentDrive.Exit(npc, "sc-drivetest-stop");
            string name = watch.Name;
            Finish(npc, w != null ? w.GetEntity(watch.VehicleId) as EntityVehicle : null, "STOPPED from the console" + (stopped ? "" : " (Stop not bound: she was only put out)"));
            output("[SC] " + name + "'s drive test stopped; her Driver role is off");
        }

        private static void Start(string key, float meters, Action<string> output, EntityPlayer player)
        {
            if (watch != null) { output("[SC] " + watch.Name + "'s drive test is still running - sc drivetest stop first"); return; }
            if (!ScResidentDrive.CanDrive) { output("[SC] refused: " + ScResidentDrive.BindReport() + " - see the log's ScLog errors"); return; }
            Member m = FindMember(key);
            if (m == null) { output("[SC] no member '" + key + "' in " + ScCommunities.OrNone(ScRegistry.CurrentId).Label + " - sc drivetest <member id|name> [meters]"); return; }
            if (m.Status != MemberStatus.Resident) { output("[SC] refused: " + m.Name + " is " + m.Status + " - the drive test takes a resident at home"); return; }
            EntityAlive npc = ScCommunity.FindNpc(m.Id);
            if (npc == null || npc.IsDead()) { output("[SC] refused: " + m.Name + " is not loaded (stand near her)"); return; }
            string why = WhyNotHer(m, npc);
            if (why != null) { output("[SC] refused: " + m.Name + " " + why); return; }

            var notes = new List<string>();
            bool lent;
            int cid = ScRegistry.CurrentId;
            EntityVehicle v = PickVehicle(npc, cid, notes, out lent);
            if (v == null)
            {
                output("[SC] refused: no 4+ wheel ground vehicle with a free driver's seat within " + SearchMeters + " m of " + m.Name
                       + (notes.Count > 0 ? " (" + string.Join("; ", notes.ToArray()) + ")" : " (none near)"));
                return;
            }
            string car = CarName(v);
            output("[SC] picked " + car + " (entity " + v.entityId + "), " + Meters(Vector3.Distance(v.position, npc.position)) + " m from " + m.Name + ": "
                   + (lent ? "lent to this community" : "not lent - the nearest one that qualifies") + (notes.Count > 1 ? " (near: " + string.Join("; ", notes.ToArray()) + ")" : ""));
            Warnings(v, output);

            Vector3 fwd = v.transform != null ? v.transform.forward : Vector3.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 goal = v.position + fwd * meters;

            // the recipe's one tick: the role, the seat, the count, the trip - nothing between them gives NPCCore's ride tick a turn
            int before = ScResidentDrive.Arrivals(v.entityId);
            string how = "?", say = null, sayKey = null;
            bool ok;
            try
            {
                ScResidentDrive.GiveRole(npc, "sc drivetest");
                bool seated = ScResidentDrive.Seat(npc, v, 0, out how) && npc.AttachedToEntity == v && v.FindAttachSlot(npc) == 0;
                if (!seated)
                {
                    if (npc.AttachedToEntity != null) ScResidentDrive.Exit(npc, "sc-drivetest-seat");
                    ScResidentDrive.ReleaseRole(npc.entityId, npc, "drive test refused: not seated (round RD1)");
                    output("[SC] refused: " + m.Name + " could not be seated in " + car + "'s driver's seat (" + how + ")");
                    return;
                }
                ok = ScResidentDrive.DriveTo(npc, goal, out say, out sayKey);
            }
            catch (Exception e)
            {
                // a throw between the role and the trip must not leave her held (ScDrivers.Keep and the ticker would keep off her all
                // session): out of the car, the role off, the error logged
                ScLog.Once("rd1-drivetest-start", e);
                try { if (npc.AttachedToEntity != null) ScResidentDrive.Exit(npc, "sc-drivetest-error"); } catch (Exception) { }
                ScResidentDrive.ReleaseRole(npc.entityId, npc, "drive test failed to start: " + e.GetType().Name + " (round RD1)");
                output("[SC] the drive test failed to start (" + e.GetType().Name + ": " + e.Message + ") - she is out of the car and her Driver role is off; see the log");
                return;
            }
            runs++;
            if (!ok)
            {
                ScResidentDrive.Exit(npc, "sc-drivetest-refused");
                ScResidentDrive.ReleaseRole(npc.entityId, npc, "drive test refused (round RD1)");
                string line = "[drivetest] REFUSED by 0-XNPCCore: \"" + (say ?? "") + "\" (" + (sayKey ?? "no key") + ") - " + m.Name + " in " + car;
                Keep(line);
                ScLog.Out(line);
                output("[SC] " + line);
                return;
            }
            watch = new Watch
            {
                MemberId = m.Id,
                Community = cid,
                NpcId = npc.entityId,
                VehicleId = v.entityId,
                Name = m.Name,
                Car = car,
                Goal = goal,
                ArrivalsBefore = before,
                StartedAt = Time.unscaledTime,
                NextProgress = Time.unscaledTime + ProgressSeconds,
                WasSeated = true
            };
            recent.Clear();
            Event("STARTED: \"" + (say ?? "") + "\" - seated by " + how + ", " + Meters(meters) + " m to " + Pos(goal) + ", ArrivalCount " + before
                  + (ScResidentDrive.Servicing(npc.entityId) ? ", servicing the car first" : "") + (player != null ? ", started by " + player.PlayerDisplayName : ""), npc, v);
            output("[SC] " + m.Name + " drives " + car + " " + Meters(meters) + " m to " + Pos(goal) + " - the log's [drivetest] lines follow her; sc drivetest shows them, sc drivetest stop ends it");
            output("[SC] " + WalkHomeNote);         // round RD2 (the phase 0 finding)
        }

        /// <summary>Why this resident may not take the test now (null: she may). Her shift, talk, watch, a downed body, a seat already.</summary>
        private static string WhyNotHer(Member m, EntityAlive npc)
        {
            if (Avatar(npc) == null) return "has no 0-XNPCCore avatar (AvatarSdcsNpcController): NPCCore only seats and drives its own bodies";
            if (npc.AttachedToEntity != null) return "is already seated in " + CarName(npc.AttachedToEntity as EntityVehicle);
            if (ScDowned.IsDown(npc)) return "is down";
            if (ScWork.InTalk(m.Id)) return "is in a talk";
            if (npc.Buffs != null && npc.Buffs.GetCustomVar("Owner") > 0f) return "is on a work shift or held for a talk (her Owner link is set)";
            if (EntityUtilities.GetLeaderOrOwner(npc.entityId) != null) return "has a leader or an owner";
            if (ScWatch.OnWatch(m)) return "is on watch (sc watch to send her back first)";
            return null;
        }

        /// <summary>
        /// The vehicle: a lent one of this community's within SearchMeters (ScVehicleLend's stamp), else the nearest one that
        /// qualifies (ScResidentDrive.KindOf Ground, not dead, the driver's seat free). notes: each one near and why it does or not.
        /// </summary>
        private static EntityVehicle PickVehicle(EntityAlive npc, int community, List<string> notes, out bool lent)
        {
            lent = false;
            VehicleManager vm = VehicleManager.Instance;
            List<EntityVehicle> list = vm != null ? vm.vehiclesActive : null;
            if (list == null) return null;
            float max = SearchMeters * SearchMeters, bestSq = max, bestLentSq = max;
            EntityVehicle best = null, bestLent = null;
            for (int i = 0; i < list.Count; i++)
            {
                EntityVehicle v = list[i];
                if (v == null || v.IsDead() || v.vehicle == null) continue;
                float sq = (v.position - npc.position).sqrMagnitude;
                if (sq > max) continue;
                int stampCid;
                string guid;
                bool stamped = ScVehicleLend.TryStamp(v, out stampCid, out guid);
                bool ours = stamped && stampCid == community;
                string why = null;
                switch (ScResidentDrive.KindOf(v))
                {
                    case ScResidentDrive.Kind.Gyro: why = "the gyrocopter is left out"; break;
                    // round N35p: NPCCore's public 3.5.00 flies some aircraft (SdcsDriveRunner.KindOf's Air); runs leave them all out
                    case ScResidentDrive.Kind.OtherAircraft: why = "an aircraft (runs leave aircraft out)"; break;
                    case ScResidentDrive.Kind.Bike: why = "fewer than 4 wheels (a bike needs a player aboard)"; break;
                }
                if (why == null && v.GetAttached(0) != null) why = "someone sits in the driver's seat";
                notes.Add(CarName(v) + " " + Meters(Mathf.Sqrt(sq)) + " m: " + (why ?? "qualifies") + (ours ? ", lent here" : stamped ? ", lent to community " + stampCid : ""));
                if (why != null) continue;
                if (ours && sq <= bestLentSq) { bestLent = v; bestLentSq = sq; }
                if (sq <= bestSq) { best = v; bestSq = sq; }
            }
            if (bestLent != null) { lent = true; return bestLent; }
            return best;
        }

        /// <summary>What NPCCore will do about the car's state before it drives (its pre-trip service, Settings.xml's Drive block).</summary>
        private static void Warnings(EntityVehicle v, Action<string> output)
        {
            try
            {
                Vehicle veh = v.vehicle;
                float fuel = veh.GetFuelPercent();
                if (veh.GetFuelLevel() <= 0f && EntityVehicle.VehicleFuelUsageModifier != 0f)
                    output("[SC] note: the tank is empty - NPCCore will not start the engine unless she carries gas cans to refuel it first");
                // round N35p: Settings.xml's ServiceFuelBelowPercent and ServiceHealthBelowPercent, read from 0-XNPCCore (50 each
                // in its public 3.5.00; the fuel one 30 before it)
                else if (fuel < ScResidentDrive.ServiceFuelBelow()) output("[SC] note: fuel " + Pct(fuel) + " - with gas cans in her bag NPCCore refuels it before the trip (she gets out, then back in)");
                float hp = veh.GetHealthPercent();
                if (hp < ScResidentDrive.ServiceHealthBelow()) output("[SC] note: health " + Pct(hp) + " - with repair kits in her bag NPCCore repairs it before the trip");
            }
            catch (Exception e)
            {
                ScLog.Once("rd1-drivetest-warnings", e);
            }
        }

        // ------------------------------------------------------------------ the watch ----

        /// <summary>
        /// ScTicker, once a second on the host (its world steps, before the online check): the running test's events. A throw
        /// ends the test (her out of the car, the role off) rather than leaving her held for the rest of the session.
        /// </summary>
        public static void Tick(World w)
        {
            if (watch == null || w == null) return;
            try
            {
                Step(w);
            }
            catch (Exception e)
            {
                ScLog.Once("rd1-drivetest-step", e);
                Watch t = watch;
                if (t == null) return;
                EntityAlive npc = w.GetEntity(t.NpcId) as EntityAlive;
                try { ScResidentDrive.StopTrip(t.VehicleId, "sc drivetest error"); } catch (Exception) { }
                try { if (npc != null && npc.AttachedToEntity != null) ScResidentDrive.Exit(npc, "sc-drivetest-error"); } catch (Exception) { }
                Finish(npc, w.GetEntity(t.VehicleId) as EntityVehicle, "ERROR in the watch (" + e.GetType().Name + ") - stopped");
            }
        }

        private static void Step(World w)
        {
            Watch t = watch;
            float now = Time.unscaledTime;
            EntityAlive npc = w.GetEntity(t.NpcId) as EntityAlive;
            EntityVehicle v = w.GetEntity(t.VehicleId) as EntityVehicle;
            if (npc == null || npc.IsDead())
            {
                Event(npc == null ? "her body is gone from the world (unloaded?)" : "SHE DIED", npc, v);
                Finish(npc, v, npc == null ? "her body is gone (the role comes off when she loads: ScDrivers.Keep)" : "she died");
                return;
            }
            bool seated = v != null && npc.AttachedToEntity == v;
            int count = ScResidentDrive.Arrivals(t.VehicleId);
            bool driving = ScDrivers.Driving(npc);
            bool servicing = ScResidentDrive.Servicing(npc.entityId);
            string trip = ScResidentDrive.TripState(t.VehicleId);
            NoteNearest(npc);

            if (!string.Equals(trip, t.LastTrip, StringComparison.Ordinal))
            {
                t.LastTrip = trip;
                Event("trip state: " + (trip ?? "none"), npc, v);
            }
            if (servicing && !t.ServiceSeen)
            {
                t.ServiceSeen = true;
                Event("servicing the car before the trip (NPCCore: gas cans or repair kits in her bag) - not a fault", npc, v);
            }
            if (!t.Arrived && count > t.ArrivalsBefore)
            {
                t.Arrived = true;
                t.ArrivedAt = now;
                arrivals++;
                Event("ARRIVED: ArrivalCount " + t.ArrivalsBefore + " -> " + count, npc, v);
            }
            if (v == null || v.IsDead())
            {
                Event(v == null ? "the vehicle is gone (unloaded or removed)" : "the vehicle is destroyed", npc, v);
                if (!t.Arrived) faults++;
                Finish(npc, v, t.Arrived ? "arrived, then the car went" : "the car is gone");
                return;
            }
            if (t.WasSeated && !seated)
            {
                t.WasSeated = false;
                if (servicing)
                {
                    Event("out of the seat for the service", npc, v);
                }
                else if (t.Arrived)
                {
                    Event("she GOT OUT BY HERSELF " + Secs(now - t.ArrivedAt) + " s after the arrival", npc, v);
                    Finish(npc, v, "ARRIVED, out by herself");
                    return;
                }
                else
                {
                    faults++;
                    Event("FAULT: she got out (by herself) and the ArrivalCount did not go up (" + count + ")", npc, v);
                    Finish(npc, v, "FAULT (out without an arrival)");
                    return;
                }
            }
            else if (!t.WasSeated && seated)
            {
                t.WasSeated = true;
                t.StillSince = -1f;
                Event("seated again (seat " + v.FindAttachSlot(npc) + ")" + (t.ServiceSeen ? " after the service" : ""), npc, v);
            }

            if (seated && t.Arrived)
            {
                // risk 7: NPCCore's ride tick (the avatar's once-a-second pass) should have let her out after its hold
                float limit = ScResidentDrive.HoldReleaseSeconds + ArrivalGraceSeconds;
                if (now - t.ArrivedAt > limit)
                {
                    Event("RISK 7: arrived " + Secs(now - t.ArrivedAt) + " s ago (hold " + Secs(ScResidentDrive.HoldReleaseSeconds) + " s) and STILL SEATED - she did not get out by herself; SC puts her out (ExitNow)", npc, v);
                    ScResidentDrive.Exit(npc, "sc-drivetest-arrived");
                    Finish(npc, v, "ARRIVED, put out by SC (risk 7's fallback)");
                    return;
                }
            }
            else if (!t.Arrived && !driving && !servicing)
            {
                // no trip, no service, no arrival: NPCCore ended the trip as a fault - seated she should be out within a second
                if (t.StillSince < 0f) t.StillSince = now;
                else if (now - t.StillSince > FaultGraceSeconds)
                {
                    faults++;
                    if (seated)
                    {
                        Event("FAULT: the trip ended without an arrival and she is STILL SEATED after " + Secs(now - t.StillSince) + " s - SC puts her out (ExitNow)", npc, v);
                        ScResidentDrive.Exit(npc, "sc-drivetest-fault");
                    }
                    else Event("FAULT: out of the car with no trip, no service and no arrival for " + Secs(now - t.StillSince) + " s", npc, v);
                    Finish(npc, v, "FAULT (the trip ended without an arrival)");
                    return;
                }
            }
            else t.StillSince = -1f;

            if (now - t.StartedAt > TimeoutSeconds)
            {
                faults++;
                Event("TIMED OUT after " + Secs(TimeoutSeconds) + " s - the trip is stopped and she is put out", npc, v);
                ScResidentDrive.StopTrip(t.VehicleId, "sc drivetest timeout");
                if (npc.AttachedToEntity != null) ScResidentDrive.Exit(npc, "sc-drivetest-timeout");
                Finish(npc, v, "TIMED OUT");
                return;
            }
            if (now >= t.NextProgress)
            {
                t.NextProgress = now + ProgressSeconds;
                Event("progress", npc, v);
            }
        }

        /// <summary>
        /// Round RD2 (the phase 0 run, 2026-12-09): the car stays where the test ended and she walks home from there. Should the
        /// player leave first, her chunk can unload with her in it - her body waits in that chunk's save (ScMissing no longer
        /// counts her missing for it).
        /// </summary>
        private const string WalkHomeNote = "the car stays at the goal and they walk home; if you leave before they are back, their chunk can unload with them in it - they are not counted missing for up to two in-game days; their body waits there until that area loads again";

        /// <summary>The test is over: the role comes off (ScResidentDrive.ReleaseRole), the summary line, the watch goes.</summary>
        private static void Finish(EntityAlive npc, EntityVehicle v, string outcome)
        {
            Watch t = watch;
            if (t == null) return;
            watch = null;
            ScResidentDrive.ReleaseRole(t.NpcId, npc, "drive test over: " + outcome + " (round RD1)");
            int count = ScResidentDrive.Arrivals(t.VehicleId);
            string line = "[drivetest] OVER - " + outcome + ": " + t.Name + " in " + t.Car + ", " + Secs(Time.unscaledTime - t.StartedAt) + " s, ArrivalCount "
                          + t.ArrivalsBefore + " -> " + count + ", farthest from the nearest player " + Meters(t.FarthestFromPlayer) + " m"
                          + (t.ServiceSeen ? ", serviced first" : "") + (npc != null ? ", now " + (npc.AttachedToEntity != null ? "still seated" : "out of the car") + " at " + Pos(npc.position) : "")
                          + " - " + WalkHomeNote;           // round RD2 (the phase 0 finding)
            Keep(line);
            ScLog.Out(line);
        }

        /// <summary>One event: logged with her and the car's state (the study's what-to-log list) and kept for "sc drivetest".</summary>
        private static void Event(string what, EntityAlive npc, EntityVehicle v)
        {
            string line = Line(what, npc, v);
            Keep(line);
            ScLog.Out(line);
        }

        private static void Keep(string line)
        {
            recent.Add(DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + " " + line);
            while (recent.Count > KeptLines) recent.RemoveAt(0);
        }

        /// <summary>The event line: her spot and the goal, the nearest player, her seat, the trip, the count, visibility, her avatar, her UAI, the car.</summary>
        private static string Line(string what, EntityAlive npc, EntityVehicle v)
        {
            Watch t = watch;
            var sb = new StringBuilder("[drivetest] ").Append(what);
            try
            {
                if (t == null) return sb.ToString();
                sb.Append(" | ").Append(t.Name);
                if (npc == null) return sb.Append(" (no body)").ToString();
                sb.Append(" at ").Append(Pos(npc.position)).Append(", ").Append(Meters(Flat(npc.position, t.Goal))).Append(" m from the goal");
                EntityPlayer p = ScPlayers.Nearest(npc.position);
                sb.Append("; nearest player ").Append(p != null ? (p.PlayerDisplayName ?? "?") + " " + Meters(Vector3.Distance(p.position, npc.position)) + " m" : "none");
                bool seated = v != null && npc.AttachedToEntity == v;
                sb.Append("; ").Append(seated ? "seat " + v.FindAttachSlot(npc) : npc.AttachedToEntity != null ? "in another vehicle" : "out of the car");
                sb.Append("; trip ").Append(ScResidentDrive.TripState(t.VehicleId) ?? "none").Append(", driving ").Append(ScDrivers.Driving(npc) ? "T" : "F");
                sb.Append("; arrivals ").Append(ScResidentDrive.Arrivals(t.VehicleId));
                sb.Append("; visible ").Append(npc.emodel != null ? (npc.emodel.visible ? "T" : "F") : "?");
                AvatarSdcsNpcController ac = Avatar(npc);
                sb.Append(", avatar ").Append(ac == null ? "none" : ac.isActiveAndEnabled ? "enabled" : "DISABLED");
                UAI.Context ctx = npc.utilityAIContext;
                if (ctx != null)
                    sb.Append("; uai ").Append(ctx.ActionData.Action != null ? ctx.ActionData.Action.Name : "-").Append('/')
                      .Append(ctx.ActionData.CurrentTask != null ? ctx.ActionData.CurrentTask.GetType().Name : "-");
                if (v != null && v.vehicle != null)
                    sb.Append("; car at ").Append(Pos(v.position)).Append(", ").Append(v.vehicle.CurrentForwardVelocity.ToString("0.0", CultureInfo.InvariantCulture))
                      .Append(" m/s, fuel ").Append(Pct(v.vehicle.GetFuelPercent())).Append(", health ").Append(Pct(v.vehicle.GetHealthPercent()));
            }
            catch (Exception e)
            {
                ScLog.Once("rd1-drivetest-line", e);
            }
            return sb.ToString();
        }

        /// <summary>The farthest she has been from the nearest player during this test (the 90 m question).</summary>
        private static void NoteNearest(EntityAlive npc)
        {
            EntityPlayer p = ScPlayers.Nearest(npc.position);
            if (p == null || watch == null) return;
            float d = Vector3.Distance(p.position, npc.position);
            if (d > watch.FarthestFromPlayer) watch.FarthestFromPlayer = d;
        }

        // ------------------------------------------------------------------ helpers ----

        /// <summary>Her 0-XNPCCore avatar (the model's avatar controller, as SC reads it elsewhere), null when she has none.</summary>
        internal static AvatarSdcsNpcController Avatar(EntityAlive npc)
        {
            return npc != null && npc.emodel != null ? npc.emodel.avatarController as AvatarSdcsNpcController : null;
        }

        private static Member FindMember(string key)
        {
            int id;
            if (int.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out id))
            {
                Member byId = ScRegistry.GetMember(id);                 // any community's: only the console's own (its scope) counts
                return byId != null && byId.CommunityId == ScRegistry.CurrentId ? byId : null;
            }
            foreach (Member m in ScRegistry.Members.Values)
                if (m.Name != null && m.Name.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0) return m;
            return null;
        }

        internal static string CarName(EntityVehicle v)
        {
            if (v == null) return "?";
            try { return v.LocalizedEntityName; }           // Entity's: the class name localized ("4x4 Truck")
            catch (Exception) { return v.GetType().Name; }
        }

        private static float Flat(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private static string Pos(Vector3 v)
        {
            return Mathf.RoundToInt(v.x).ToString(CultureInfo.InvariantCulture) + "," + Mathf.RoundToInt(v.y).ToString(CultureInfo.InvariantCulture)
                   + "," + Mathf.RoundToInt(v.z).ToString(CultureInfo.InvariantCulture);
        }

        private static string Meters(float m) { return Mathf.RoundToInt(m).ToString(CultureInfo.InvariantCulture); }

        private static string Secs(float s) { return s.ToString("0.0", CultureInfo.InvariantCulture); }

        private static string Pct(float f) { return Mathf.RoundToInt(f * 100f).ToString(CultureInfo.InvariantCulture) + "%"; }
    }
}
