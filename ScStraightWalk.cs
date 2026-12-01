using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round nc4 (the user's decision Q5): SC's own walks go straight across open ground, as 0-XNPCCore 3.4.07's own walks do.
    ///  - Which walks: the residents' and enclave people's roam (UAITaskWanderHomeSC), the walk to the campfire (UAITaskGatherSC),
    ///    the walk back to the post or home spot (SCore's Guard, for SC's homes only: Patch_GuardWalkBack), and a physical
    ///    runner's legs (UAITaskTravelSC). Fights keep their routes: retreat, back-off, heal back-off, the revive, the step
    ///    clear, the investigate walk and the chases are untouched, as 0-XNPCCore keeps its own fights on routes.
    ///  - The line: 0-XNPCCore's own public check (SdcsGroundProbe.LineClear: a standable floor every meter, a step of at most
    ///    MaxStep, a body's room at knee and chest height, no hazard, vehicle or trader keep-out box), within LineMeters and
    ///    with at most MaxRise between her feet and the spot (0-XNPCCore's defaults for its own walks, the line 30 m instead of
    ///    20: a runner's steps are 25 m apart). A line through one of her base's remembered gaps (round nv1) counts as blocked
    ///    (Patch_LineClearGaps - for 0-XNPCCore's own straight walks and Voice Control's follow too, audit K).
    ///  - The walk: the move target set directly (no route), checked again every CheckSeconds - still clear: the target
    ///    set again (SCore stops a human whose move fails twice); blocked: the route asked for as before. No StallGain meters
    ///    closer in StallSeconds: the route as well, and that spot is not tried straight again for RefuseSeconds.
    ///  - StraightWalks (default true) switches it off: every walk asks for its route as before.
    /// Host only (the AI runs there). Per body, keyed by entity id, owned by the walk that started it (a walk only ticks its
    /// own line; a stale one is dropped). Main thread.
    /// </summary>
    public static class ScStraightWalk
    {
        /// <summary>The longest straight line (meters, flat). 0-XNPCCore's own walks use 20.</summary>
        public const float LineMeters = 30f;
        /// <summary>The highest step between two samples (0-XNPCCore's PointWalkLineMaxStepMetres default).</summary>
        public const float MaxStep = 1f;
        /// <summary>The most the spot may lie above or below her feet (0-XNPCCore's PointWalkLineMaxRiseMetres default).</summary>
        public const float MaxRise = 1.5f;
        /// <summary>How often the line is checked again on the way (0-XNPCCore's PointWalkLineCheckSeconds default).</summary>
        public const float CheckSeconds = 0.25f;
        /// <summary>A straight walk that gets no StallGain meters closer in this long falls back to the route.</summary>
        public const float StallSeconds = 4f;
        public const float StallGain = 0.75f;
        /// <summary>After a stall, the same spot (within RefuseRadius) is not tried straight again for this long.</summary>
        public const float RefuseSeconds = 30f;
        private const float RefuseRadius = 1f;

        private sealed class Line
        {
            public string Owner;
            public Vector3 Spot;
            public float Speed;
            public float ArriveMeters;
            public float CheckAt;
            public float BestDist;
            public float GainAt;
            /// <summary>The nc4 review (m4): when its walk last ticked it - a line not ticked for StaleSeconds is dropped.</summary>
            public float TickAt;
        }

        private struct Refusal
        {
            public Vector3 Spot;
            public float Until;
        }

        private static readonly Dictionary<int, Line> lines = new Dictionary<int, Line>();
        private static readonly Dictionary<int, Refusal> refused = new Dictionary<int, Refusal>();
        private static Func<EntityAlive, Vector3, float, float, bool> lineClear;
        private static bool bound;
        private static readonly Dictionary<string, int> started = new Dictionary<string, int>();
        private static int routed, blocked, stalls, arrivals, gapLines, waterLines, staleLines;
        /// <summary>
        /// The nc4 review (m4): a line its walk has not ticked for this long belongs to a walk something else interrupted (a fight
        /// took over SCore's Guard, which has no Stop of its own to end it): dropped at the next tick, never counted as a stall.
        /// </summary>
        public const float StaleSeconds = 1f;

        /// <summary>Per world (ScConfig.Reset): the lines and the counters go.</summary>
        public static void Reset()
        {
            lines.Clear();
            refused.Clear();
            started.Clear();
            routed = blocked = stalls = arrivals = gapLines = waterLines = staleLines = 0;
        }

        /// <summary>sc xnpc: the counters.</summary>
        public static string Report()
        {
            var parts = new List<string>();
            foreach (KeyValuePair<string, int> kv in started) parts.Add(kv.Key + " " + kv.Value);
            return "straight walks (round nc4, Q5): " + (!ScConfig.StraightWalks ? "OFF (StraightWalks false)" : Bind() ? "on" : "unavailable (0-XNPCCore before 3.4.07)")
                   + ", started " + (parts.Count > 0 ? string.Join(", ", parts.ToArray()) : "none") + "; walking now " + lines.Count
                   + ", arrived " + arrivals + ", line blocked " + blocked + ", stalled " + stalls + " (routes asked " + routed + ")"
                   + "; lines refused across a remembered gap " + gapLines + ", through water " + waterLines + "; interrupted lines dropped " + staleLines;
        }

        /// <summary>0-XNPCCore 3.4.07's SdcsGroundProbe.LineClear(EntityAlive, Vector3, float, float), public static bool.</summary>
        public static MethodInfo LineClearTarget()
        {
            Type t = typeof(AvatarSdcsNpcController).Assembly.GetType("SdcsGroundProbe", false);
            MethodInfo m = t != null ? t.GetMethod("LineClear", BindingFlags.Public | BindingFlags.Static, null,
                                                   new[] { typeof(EntityAlive), typeof(Vector3), typeof(float), typeof(float) }, null) : null;
            return m != null && m.ReturnType == typeof(bool) ? m : null;
        }

        private static bool Bind()
        {
            if (bound) return lineClear != null;
            bound = true;
            try
            {
                MethodInfo m = LineClearTarget();
                if (m != null) lineClear = (Func<EntityAlive, Vector3, float, float, bool>)Delegate.CreateDelegate(typeof(Func<EntityAlive, Vector3, float, float, bool>), m);
                else ScLog.Warn("straight walks (round nc4): 0-XNPCCore's SdcsGroundProbe.LineClear not found (0-XNPCCore before 3.4.07?) - SC's walks ask for routes as before");
            }
            catch (Exception ex)
            {
                ScLog.Once("straight-bind", ex);
                lineClear = null;
            }
            return lineClear != null;
        }

        /// <summary>
        /// Is the straight line from where she stands to this spot open ground (0-XNPCCore's check, SC's rise and length) and dry
        /// (WetOnLine: 0-XNPCCore's check has no water test - a runner's leg past a pond would wade or swim in)?
        /// </summary>
        public static bool Clear(EntityAlive self, Vector3 to)
        {
            if (self == null || !Bind()) return false;
            Vector3 p = self.position;
            if (Mathf.Abs(to.y - p.y) > MaxRise) return false;
            float dx = to.x - p.x, dz = to.z - p.z;
            if (dx * dx + dz * dz > LineMeters * LineMeters) return false;
            try
            {
                if (!lineClear(self, to, LineMeters, MaxStep)) return false;
                if (!WetOnLine(self.world, p, to)) return true;
                waterLines++;
                return false;
            }
            catch (Exception ex)
            {
                ScLog.Once("straight-line", ex);
                return false;
            }
        }

        /// <summary>The cells below the line's height a water sample looks down through to the floor (the nc4 re-check).</summary>
        private const int WaterScanDepth = 4;

        /// <summary>
        /// The nc4 review (m6): water on the line - a sample every half meter (and both ends), from the cell at her feet's height
        /// (the height carried along the line) down to the first cell that blocks movement, at most WaterScanDepth cells below
        /// (the re-check: a pond in a hollow two or more cells under a line between its banks). Water in any of those cells, the
        /// floor's own included: she would wade or swim. World.IsWater reads the chunk's water data; an unloaded chunk reads dry,
        /// and 0-XNPCCore's check has refused a line into one already.
        /// </summary>
        private static bool WetOnLine(World w, Vector3 a, Vector3 b)
        {
            if (w == null) return false;
            float len = Mathf.Sqrt(FlatSq(a, b));
            int steps = Mathf.Max(1, Mathf.CeilToInt(len / 0.5f));
            for (int s = 0; s <= steps; s++)
            {
                Vector3 q = Vector3.Lerp(a, b, (float)s / steps);
                int x = Mathf.FloorToInt(q.x), y = Mathf.FloorToInt(q.y + 0.05f), z = Mathf.FloorToInt(q.z);
                for (int k = 0; k <= WaterScanDepth; k++)
                {
                    if (w.IsWater(x, y - k, z)) return true;
                    Block bl = w.GetBlock(new Vector3i(x, y - k, z)).Block;
                    if (bl != null && bl.IsCollideMovement) break;      // the floor: nothing below it is on her way
                }
            }
            return false;
        }

        /// <summary>
        /// A walk's start: straight to the spot when StraightWalks is on and the line is clear - the route and any pending route
        /// request dropped, the move target set at this speed - and true; false (nothing changed): the caller asks for its route.
        /// owner: the walk's name (its counter, and only that walk ticks the line). arriveMeters: 0 - the caller decides arrival;
        /// more - Tick ends the walk itself there (flat meters, within MaxRise up or down).
        /// </summary>
        public static bool TryGo(EntityAlive self, Vector3 spot, float speed, string owner, float arriveMeters = 0f)
        {
            if (self == null) return false;
            int id = self.entityId;
            lines.Remove(id);
            if (!ScConfig.StraightWalks || self.moveHelper == null || self.IsDead()) return false;
            Refusal r;
            if (refused.TryGetValue(id, out r))
            {
                if (Time.time < r.Until && FlatSq(r.Spot, spot) <= RefuseRadius * RefuseRadius) return false;
                if (Time.time >= r.Until) refused.Remove(id);
            }
            if (!Clear(self, spot)) return false;
            try
            {
                if (GamePath.PathFinderThread.Instance != null) GamePath.PathFinderThread.Instance.RemovePathsFor(id);
                if (self.getNavigator() != null) self.getNavigator().clearPath();
                self.moveHelper.SetMoveTo(spot, false, speed);
            }
            catch (Exception ex)
            {
                ScLog.Once("straight-go", ex);
                return false;
            }
            float now = Time.time;
            lines[id] = new Line
            {
                Owner = owner, Spot = spot, Speed = speed, ArriveMeters = arriveMeters,
                CheckAt = now + CheckSeconds, BestDist = Mathf.Sqrt(FlatSq(self.position, spot)), GainAt = now, TickAt = now
            };
            int n;
            started.TryGetValue(owner, out n);
            started[owner] = n + 1;
            if (lines.Count > 256) DropStale();
            return true;
        }

        /// <summary>
        /// The walk's tick, from its owner's Update: true while she walks straight to this spot (the caller skips its route
        /// tests - she has no route); false when there is no such walk - none started, another walk's (dropped), another spot
        /// (dropped), arrived (ArriveMeters), or handed over to the route just now (blocked or stalled; the route is asked for
        /// here, so the caller's own "no route" test sees one being planned).
        /// </summary>
        public static bool Tick(EntityAlive self, string owner, Vector3 spot)
        {
            if (self == null) return false;
            int id = self.entityId;
            Line l;
            if (!lines.TryGetValue(id, out l)) return false;
            if (l.Owner != owner || FlatSq(l.Spot, spot) > 0.25f || Mathf.Abs(l.Spot.y - spot.y) > 0.5f || !ScConfig.StraightWalks
                || self.IsDead() || self.moveHelper == null)
            {
                lines.Remove(id);
                return false;
            }
            float now = Time.time;
            if (now - l.TickAt > StaleSeconds)
            {
                // the nc4 review (m4): its walk was interrupted (a fight, another action) - not a stall, no refusal: the walk starts afresh
                lines.Remove(id);
                staleLines++;
                return false;
            }
            l.TickAt = now;
            float dist = Mathf.Sqrt(FlatSq(self.position, l.Spot));
            if (l.ArriveMeters > 0f && dist <= l.ArriveMeters && Mathf.Abs(l.Spot.y - self.position.y) <= MaxRise)
            {
                lines.Remove(id);
                arrivals++;
                self.moveHelper.Stop();
                return false;
            }
            if (dist < l.BestDist - StallGain)
            {
                l.BestDist = dist;
                l.GainAt = now;
            }
            else if (now - l.GainAt >= StallSeconds)
            {
                lines.Remove(id);
                stalls++;
                refused[id] = new Refusal { Spot = l.Spot, Until = now + RefuseSeconds };
                Route(self, l);
                return false;
            }
            if (now >= l.CheckAt)
            {
                l.CheckAt = now + CheckSeconds;
                if (!Clear(self, l.Spot))
                {
                    lines.Remove(id);
                    blocked++;
                    Route(self, l);
                    return false;
                }
                // still clear: the move target again - SCore's human patch stops the mover after two failed moves
                GamePath.PathNavigate nav = self.getNavigator();
                if (nav != null && nav.HasPath()) nav.clearPath();
                self.moveHelper.SetMoveTo(l.Spot, false, l.Speed);
            }
            return true;
        }

        /// <summary>Is she walking straight now (for any walk)? For the runners' stuck rule, which reads "no route" as stuck.</summary>
        public static bool Walking(EntityAlive self)
        {
            return self != null && lines.ContainsKey(self.entityId);
        }

        /// <summary>The walk is over (arrived, stopped, handed to another task): her straight line goes. The mover is the caller's.</summary>
        public static void End(EntityAlive self)
        {
            if (self != null) lines.Remove(self.entityId);
        }

        private static void Route(EntityAlive self, Line l)
        {
            routed++;
            try
            {
                self.FindPath(l.Spot, l.Speed, false, null);
            }
            catch (Exception ex)
            {
                ScLog.Once("straight-route", ex);
            }
        }

        /// <summary>Lines of bodies that are gone (unloaded or dead), when the table has grown: the owner's Stop never came.</summary>
        private static void DropStale()
        {
            World w = ScCommunity.World;
            if (w == null) return;
            foreach (int id in new List<int>(lines.Keys))
            {
                EntityAlive e = w.GetEntity(id) as EntityAlive;
                if (e == null || e.IsDead()) lines.Remove(id);
            }
        }

        private static float FlatSq(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return dx * dx + dz * dz;
        }

        // ------------------------------------------------------------------ the patches ----

        /// <summary>
        /// Round nc4 (audit K, Q5): 0-XNPCCore's straight-line check refuses a line through one of her base's remembered gaps
        /// (round nv1, ScStuck.LineCrossesGap) - the route planner already refuses those cells (Patch_PlannerGrid), a straight
        /// walk has no route. For SC's people (members, enclave people) in 0-XNPCCore's own straight walks, Voice Control's
        /// follow and SC's walks above. Only true turns false.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_LineClearGaps
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                if (LineClearTarget() != null) return true;
                ScLog.Warn("0-XNPCCore's SdcsGroundProbe.LineClear not found (0-XNPCCore before 3.4.07?) - no straight lines to keep off the remembered gaps");
                return false;
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return LineClearTarget(); }

            /// <summary>__0 her, __1 the line's end.</summary>
            [HarmonyPostfix]
            public static void Postfix(EntityAlive __0, Vector3 __1, ref bool __result)
            {
                if (!__result) return;
                try
                {
                    Vector3i cell;
                    if (!ScStuck.LineCrossesGap(__0, __1, out cell)) return;
                    __result = false;
                    gapLines++;
                }
                catch (Exception ex)
                {
                    ScLog.Once("straight-gap", ex);
                }
            }
        }

        /// <summary>
        /// Round nc4 (Q5): the walk back to the post (SCResident's ScReturn, an enclave's ScEncReturn, the packs' Guard between
        /// roams - SCore's Guard, or 0-XNPCCore's GuardSdcs off a patrol, which runs it) goes straight on open ground for SC's
        /// homes: a resident (not on a work shift or talk hold) or an enclave person. Where Guard would ask for its route (on
        /// the ground, no route, standing off the post's cell), the straight walk goes first, at Guard's own speed; while she
        /// walks it Guard's own tick waits (its route test would ask for a route every tick); at the post (within ArriveMeters)
        /// Guard takes over again and turns her (or asks the last step). Anyone else's Guard is untouched.
        /// </summary>
        [HarmonyPatch(typeof(UAI.UAITaskGuard), nameof(UAI.UAITaskGuard.Update))]
        public static class Patch_GuardWalkBack
        {
            private const string Owner = "walk-back";
            private const float ArriveMeters = 0.35f, NearMeters = 1f;

            [HarmonyPrefix]
            public static bool Prefix(UAI.Context _context)
            {
                try
                {
                    if (!ScConfig.StraightWalks || _context == null) return true;
                    EntityAlive self = _context.Self;
                    IEntityOrderReceiverSDX orders = self as IEntityOrderReceiverSDX;
                    if (orders == null || !HomeBody(self)) return true;
                    Vector3 guard = orders.GuardPosition;
                    if (Tick(self, Owner, guard))
                    {
                        self.SetLookPosition(guard);
                        return false;
                    }
                    if (!self.onGround || self.getNavigator() == null || !self.getNavigator().noPathAndNotPlanningOne()) return true;
                    if (EntityUtilities.CenterPosition(orders.Position) == EntityUtilities.CenterPosition(guard)) return true;
                    // the last meter stays Guard's (a post over a surface below its cell top: HoldPostSC takes over there)
                    if (FlatSq(self.position, guard) <= NearMeters * NearMeters) return true;
                    return !TryGo(self, guard, self.GetMoveSpeedPanic(), Owner, ArriveMeters);
                }
                catch (Exception ex)
                {
                    ScLog.Once("straight-guard", ex);
                    return true;
                }
            }

            /// <summary>One of SC's homes: a resident off a work shift and talk hold, or an enclave person (UAI.ScHome's two).</summary>
            private static bool HomeBody(EntityAlive self)
            {
                UAI.ScHome h;
                if (!UAI.ScHome.Of(self, out h)) return false;
                if (h.IsEnclave) return true;
                return h.Member != null && h.Member.Status == MemberStatus.Resident && !ScWork.OnShift(self.entityId);
            }
        }
    }
}
