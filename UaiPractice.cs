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
    /// </summary>
    public class UAITaskRangePracticeSC : UAITaskBase
    {
        /// <summary>The walk to the spot's straight line (ScStraightWalk's owner name).</summary>
        private const string PracticeLine = "practice";
        /// <summary>Farther than this from her spot while firing (a shove), she walks back to it.</summary>
        private const float DriftMeters = 2f;
        private readonly Dictionary<int, float> retryAt = new Dictionary<int, float>();

        public override void Start(Context _context)
        {
            base.Start(_context);
            EntityAlive self = _context.Self;
            ScRangePractice.Bout b = ScRangePractice.BoutOf(self.entityId);
            if (b == null || b.EndWhy != null) { ScRangePractice.EndNow(b); Stop(_context); return; }
            ScRangePractice.NoteTask(b);
            retryAt.Remove(self.entityId);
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
            if (b.Phase == ScRangePractice.PhaseWalk)
            {
                if (Near(self, b.Stand, ScRangePractice.ArriveMeters))
                {
                    ScCommunity.DropPath(self);
                    ScRangePractice.Arrive(self, b);
                    if (b.EndWhy != null) { ScRangePractice.EndNow(b); Stop(_context); }
                    return;
                }
                if (ScStraightWalk.Tick(self, PracticeLine, b.Stand)) { self.SetLookPosition(b.Stand); return; }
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
            self.SetLookPosition(b.Aim);
            self.RotateTo(b.Aim.x, b.Aim.y, b.Aim.z, 30f, 30f);
            ScAim.StampHeld(self);
            ScRangePractice.FireUpdate(self, b);
            if (Time.time < b.NextShot) return;
            if (ScRangePractice.ShotHold(self, b) != null)
            {
                if (b.EndWhy != null) { ScRangePractice.EndNow(b); Stop(_context); }
                return;
            }
            ScRangePractice.Fire(self, b);
        }

        private void Go(EntityAlive self, ScRangePractice.Bout b)
        {
            retryAt[self.entityId] = Time.time + 2f;
            self.moveHelper.CanBreakBlocks = false;
            if (!ScStraightWalk.TryGo(self, b.Stand, self.GetMoveSpeed(), PracticeLine)) self.FindPath(b.Stand, self.GetMoveSpeed(), false, null);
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
            ScStraightWalk.End(self);
            self.getNavigator().clearPath();
            if (self.moveHelper != null) { self.moveHelper.Stop(); self.moveHelper.CanBreakBlocks = true; }
            if (!self.IsDead()) self.SetLookPosition(Vector3.zero);
            base.Stop(_context);
        }
    }
}
#endif
