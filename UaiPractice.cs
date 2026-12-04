#if SC_V34
using System.Collections.Generic;
using SurvivorCommunity;
using UnityEngine;

// Round FA3b (2026-12-02; FACILITIES_PLAN.md section 2g's Practice row, decisions 36-38): SCResident's ScRangePractice action
// (Config/utilityai.xml) - the consideration only READS ScRangePractice, whose 1 Hz tick starts and ends the bouts; the task walks
// the body to its spot and fires. Task objects are shared singletons (one per <task> element): per-entity state by entityId.
namespace UAI
{
    /// <summary>ScPracticing: 1 while she has a live target practice bout (walking to her spot or at it). A pure read.</summary>
    public class UAIConsiderationScPracticing : UAIConsiderationBase
    {
        public override float GetScore(Context _context, object target)
        {
            return ScRangePractice.Practicing(_context.Self.entityId) ? 1f : 0f;
        }
    }

    /// <summary>
    /// RangePracticeSC: a walk to her spot in the target's lane (straight across open ground, else the route; a walk with no path
    /// asks again every 2 s), then SCore's own position-target path at the target's middle - SetLookPosition, RotateTo - with the
    /// aim pose stamped (ScAim.StampHeld, as ScDefendHold does), and one trigger pull (EntityAlive.Attack(false) / Attack(true),
    /// SCore's pair) each RangeShotSeconds while she holds her firearm, no fight is on her, the gun is not busy (a reload, its
    /// delay, a burst still firing), she is turned to the target and her look ray is on it, the line is clear and no enemy is near
    /// (ScRangePractice.ShotHold). Shoved off her spot she walks back to it.
    /// Stops when the bout is gone; what ends a bout is ScRangePractice's (its tick, or the reason this task leaves on it). Stopped
    /// with the bout at its spot (another action takes her), she leaves the fire phase right there (ScRangePractice.LeaveFire: the
    /// re-check's minor B - practice's burst stops, her rounds are counted, the gun's wear put back, the guard's scope gone). The
    /// look is released and the move stopped as ScGather's does; Guard and the roam take her back to her post after.
    /// Round AS1: an assigned string (ScTraining's range session) fired, she walks to her target, looks at it and plays an emote by
    /// the string's score (ScRangePractice.StartVisit, VisitStep); the bout then ends and the next string starts from a new spot.
    /// Round AR1: a bow string aims at LookPoint (the target raised for the arrow's drop); a bow's pull draws it (Attack(false)) and
    /// DrawUpdate lets it go after RangeBowDrawSeconds (Attack(true)) once she is still on the target, or lets it down. At the target
    /// her visit first collects her arrows (ScRangePractice.CollectStep, through the bow kind's AtTarget).
    /// Round PF1: a bout's route to her spot (an assigned string's or, since the review, an automatic bout's) or a string's
    /// route to her target that stops short (ScRoute) is never walked - she stands still (the walk's or the visit's clock held)
    /// and is put on the spot once nobody is looking; seen for TrainingPlaceWaitSeconds (or with TrainingPlaceUnseen off) the
    /// bout ends, and an assigned string's target (or its visit) is left out for the rest of her session (ScTraining.LeaveOut).
    /// </summary>
    public class UAITaskRangePracticeSC : UAITaskBase
    {
        /// <summary>The walk to the spot's straight line (ScStraightWalk's owner name).</summary>
        private const string PracticeLine = "practice";
        /// <summary>Farther than this from her spot while firing (a shove), she walks back to it.</summary>
        private const float DriftMeters = 2f;
        private readonly Dictionary<int, float> retryAt = new Dictionary<int, float>();
        /// <summary>
        /// Round PF1: ScRoute.Step's check of her spot and of the spot at her target while she waits (state: her bout).
        /// </summary>
        private static readonly System.Func<EntityAlive, object, string> WalkCheck =
            (e, o) => ScRangePractice.SpotProblem(e, (ScRangePractice.Bout)o, ((ScRangePractice.Bout)o).Stand);
        private static readonly System.Func<EntityAlive, object, string> VisitCheck =
            (e, o) => ScRangePractice.SpotProblem(e, (ScRangePractice.Bout)o, ((ScRangePractice.Bout)o).VisitStand);

        public override void Start(Context _context)
        {
            base.Start(_context);
            EntityAlive self = _context.Self;
            ScRangePractice.Bout b = ScRangePractice.BoutOf(self.entityId);
            if (b == null || b.EndWhy != null) { ScRangePractice.EndNow(b); Stop(_context); return; }
            ScRangePractice.NoteTask(b);
            retryAt.Remove(self.entityId);
            if (b.Phase == ScRangePractice.PhaseVisit)                 // round AS1: on her way to the target, or at it
            {
                if (b.VisitArrived >= 0f && Near(self, b.VisitStand, DriftMeters)) { ScCommunity.DropPath(self); return; }
                if (b.EmoteAt < 0f) b.VisitArrived = -1f;
                Go(self, b.VisitStand);
                return;
            }
            if (b.Phase == ScRangePractice.PhaseFire && Near(self, b.Stand, DriftMeters)) { ScCommunity.DropPath(self); return; }
            if (b.Phase == ScRangePractice.PhaseFire) ScRangePractice.LeaveFire(self, b, Time.time);   // the fix round: off her spot, a running burst stops
            b.Phase = ScRangePractice.PhaseWalk;
            if (Near(self, b.Stand, ScRangePractice.ArriveMeters))
            {
                ScCommunity.DropPath(self);
                ScRangePractice.Arrive(self, b);
                if (b.EndWhy != null) { ScRangePractice.EndNow(b); Stop(_context); }
                return;
            }
            Go(self, b);
        }

        public override void Update(Context _context)
        {
            EntityAlive self = _context.Self;
            ScRangePractice.Bout b = ScRangePractice.BoutOf(self.entityId);
            if (b == null || b.EndWhy != null) { ScRangePractice.EndNow(b); Stop(_context); return; }
            ScRangePractice.NoteTask(b);
            if (b.Phase == ScRangePractice.PhaseVisit) { Visit(_context, self, b); return; }
            if (b.Phase == ScRangePractice.PhaseWalk)
            {
                if (Near(self, b.Stand, ScRangePractice.ArriveMeters))
                {
                    ScCommunity.DropPath(self);
                    ScRangePractice.Arrive(self, b);
                    if (b.EndWhy != null) { ScRangePractice.EndNow(b); Stop(_context); }
                    return;
                }
                // round PF1: a route that stops short of her spot is never walked - she waits (the walk's clock held) and is
                // put on it once nobody is looking (ScRoute.Step); given up, the bout ends (review: an automatic bout's too; an
                // assigned string's target is left out for the session). Placed, she faces where she will aim (LookPoint: a
                // bow's raised for the arrow's drop; only its yaw counts here).
                int step = ScRoute.Step(self, b.Stand, ScRangePractice.LookPoint(b), "her range spot", WalkCheck, b);
                if (step == ScRoute.StepWait) { b.WalkFrom = Time.time; return; }
                if (step == ScRoute.StepPlaced)
                {
                    ScRangePractice.Arrive(self, b);
                    if (b.EndWhy != null) { ScRangePractice.EndNow(b); Stop(_context); }
                    return;
                }
                if (step == ScRoute.StepGiveUp)
                {
                    ScTraining.LeaveOut(b, false);
                    b.EndWhy = "could not reach the spot (her route stops short)";
                    ScRangePractice.EndNow(b);
                    Stop(_context);
                    return;
                }
                if (ScStraightWalk.Tick(self, PracticeLine, b.Stand)) { self.SetLookPosition(b.Stand); return; }
                ScRoute.Watch(self, b.Stand);    // round PF1: a straight walk handed to the route just now
                float t;
                if (self.getNavigator().noPathAndNotPlanningOne() && (!retryAt.TryGetValue(self.entityId, out t) || Time.time >= t)) Go(self, b);
                self.SetLookPosition(b.Stand);
                return;
            }
            // round FA3b's fix round: a fight on her ends the bout first (its rounds are hers, unguarded); shoved off her spot she
            // leaves the guard's scope, and a running burst stops (LeaveFire); each update counts the rounds, puts back the gun's
            // wear and stops a burst that reached the bout's rounds (FireUpdate)
            if (ScRangePractice.FightOn(self, b)) { ScRangePractice.EndNow(b); Stop(_context); return; }
            if (!Near(self, b.Stand, DriftMeters)) { ScRangePractice.LeaveFire(self, b, Time.time); Go(self, b); return; }
            if (self.moveHelper != null && self.moveHelper.IsActive) self.moveHelper.Stop();
            Vector3 look = ScRangePractice.LookPoint(b);              // round AR1: a bow's aim point allows for the arrow's drop
            self.SetLookPosition(look);
            self.RotateTo(look.x, look.y, look.z, 30f, 30f);
            ScAim.StampHeld(self);
            ScRangePractice.FireUpdate(self, b);
            if (b.Assigned && b.Shots >= ScRangePractice.Limit(b))     // round AS1: her string is fired - to the target
            {
                ScRangePractice.StartVisit(self, b);
                if (b.EndWhy != null) { ScRangePractice.EndNow(b); Stop(_context); return; }
                Go(self, b.VisitStand);
                return;
            }
            if (ScRangePractice.DrawUpdate(self, b))                  // round AR1: a drawn bow - held, then let go (or let down)
            {
                if (b.EndWhy != null) { ScRangePractice.EndNow(b); Stop(_context); }
                return;
            }
            if (Time.time < b.NextShot) return;
            if (ScRangePractice.ShotHold(self, b) != null)
            {
                if (b.EndWhy != null) { ScRangePractice.EndNow(b); Stop(_context); }
                return;
            }
            ScRangePractice.Fire(self, b);
        }

        /// <summary>
        /// Round AS1: her visit to the target - the walk there (straight, else the route), then at it the look at the target and the
        /// emote (ScRangePractice.VisitStep) until the string ends. Shoved off before her emote she walks back and looks afresh.
        /// </summary>
        private void Visit(Context _context, EntityAlive self, ScRangePractice.Bout b)
        {
            if (b.VisitArrived < 0f)
            {
                // round PF1: the same for the walk to her target - waiting holds the visit's clock; given up, the string is done
                int step = ScRoute.Step(self, b.VisitStand, b.Aim, "her target", VisitCheck, b);
                if (step == ScRoute.StepWait) { b.VisitFrom = Time.time; return; }
                if (step == ScRoute.StepGiveUp)
                {
                    ScTraining.LeaveOut(b, true);        // review fix 6: no more visits to this target this session
                    b.EndWhy = "string done (her route to the target stops short)";
                    ScRangePractice.EndNow(b);
                    Stop(_context);
                    return;
                }
                if (step != ScRoute.StepPlaced && !Near(self, b.VisitStand, ScRangePractice.ArriveMeters))
                {
                    if (ScStraightWalk.Tick(self, PracticeLine, b.VisitStand)) { self.SetLookPosition(b.VisitStand); return; }
                    ScRoute.Watch(self, b.VisitStand);
                    float t;
                    if (self.getNavigator().noPathAndNotPlanningOne() && (!retryAt.TryGetValue(self.entityId, out t) || Time.time >= t)) Go(self, b.VisitStand);
                    self.SetLookPosition(b.VisitStand);
                    return;
                }
                ScCommunity.DropPath(self);
                ScRangePractice.VisitArrive(b);
            }
            else if (b.EmoteAt < 0f && !Near(self, b.VisitStand, DriftMeters))
            {
                b.VisitArrived = -1f;
                Go(self, b.VisitStand);
                return;
            }
            if (self.moveHelper != null && self.moveHelper.IsActive) self.moveHelper.Stop();
            self.SetLookPosition(b.Aim);
            self.RotateTo(b.Aim.x, b.Aim.y, b.Aim.z, 30f, 30f);
            ScRangePractice.VisitStep(self, b);
            if (b.EndWhy != null) { ScRangePractice.EndNow(b); Stop(_context); }
        }

        /// <summary>The walk to her spot.</summary>
        private void Go(EntityAlive self, ScRangePractice.Bout b) { Go(self, b.Stand); }

        /// <summary>
        /// A walk to spot: straight across open ground, else the route. Round PF1: the route gets ScRoute's short-route test.
        /// </summary>
        private void Go(EntityAlive self, Vector3 spot)
        {
            retryAt[self.entityId] = Time.time + 2f;
            self.moveHelper.CanBreakBlocks = false;
            if (ScStraightWalk.TryGo(self, spot, self.GetMoveSpeed(), PracticeLine)) return;
            self.FindPath(spot, self.GetMoveSpeed(), false, null);
            ScRoute.Watch(self, spot);
        }

        private static bool Near(EntityAlive self, Vector3 spot, float meters)
        {
            Vector3 d = self.position - spot;
            return d.x * d.x + d.z * d.z <= meters * meters && Mathf.Abs(d.y) < 1.6f;
        }

        public override void Stop(Context _context)
        {
            EntityAlive self = _context.Self;
            try
            {
                ScRangePractice.Bout b = ScRangePractice.BoutOf(self.entityId);
                if (b != null && b.Phase == ScRangePractice.PhaseFire) ScRangePractice.LeaveFire(self, b, Time.time);
            }
            catch (System.Exception e)
            {
                ScLog.Once("practice-stop", e);
            }
            retryAt.Remove(self.entityId);
            ScRoute.Forget(self);                     // round PF1: a wait at a short route ends with the task
            ScStraightWalk.End(self);
            self.getNavigator().clearPath();
            if (self.moveHelper != null) { self.moveHelper.Stop(); self.moveHelper.CanBreakBlocks = true; }
            if (!self.IsDead()) self.SetLookPosition(Vector3.zero);
            base.Stop(_context);
        }
    }
}
#endif
