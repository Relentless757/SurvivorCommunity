#if SC_V34
using System.Collections.Generic;
using SurvivorCommunity;
using UnityEngine;

// Round AS1 (2026-12-02; ASSIGN_GYM_RANGE_RESEARCH.md, decisions 83-91): SCResident's ScGymSession action and the range
// action's hours (Config/utilityai.xml). The considerations only READ ScTraining and ScRangePractice, whose 1 Hz ticks start and
// end the sessions and strings; the task walks the body to her gym piece and keeps her there. Task objects are shared
// singletons (one per <task> element): per-entity state by entityId.
namespace UAI
{
    /// <summary>ScGymTraining: 1 while she has a gym session (ScTraining.GymOf). A pure read.</summary>
    public class UAIConsiderationScGymTraining : UAIConsiderationBase
    {
        public override float GetScore(Context _context, object target)
        {
            return ScTraining.GymOf(_context.Self.entityId) != null ? 1f : 0f;
        }
    }

    /// <summary>
    /// ScPracticeHours: 1 by day, or at any hour for a string of an assigned range session (ScRangePractice.AssignedBout) - the
    /// range action's hours in place of ScIsDaytime. Automatic bouts and Target practice still start only by day.
    /// </summary>
    public class UAIConsiderationScPracticeHours : UAIConsiderationBase
    {
        public override float GetScore(Context _context, object target)
        {
            World w = GameManager.Instance != null ? GameManager.Instance.World : null;
            if (w != null && w.IsDaytime()) return 1f;
            return ScRangePractice.AssignedBout(_context.Self.entityId) ? 1f : 0f;
        }
    }

    /// <summary>
    /// GymSessionSC: a walk to a standable cell beside her piece (ScTraining.GymStand: the side nearest to her, at a punching bag
    /// the cell in front of the bag first (round PB3); straight across open
    /// ground, else the route; a walk with no path asks again every 2 s), then she stays there facing it, marked at her piece each
    /// update (ScTraining.AtPiece: the tick accrues her session while the mark lasts) - at a punching bag a swing each
    /// SwingSeconds (ScTraining.GymSwing), at a bench, a bar or a treadmill a warm-up or a stretch clip each ClipEverySeconds
    /// (ScTraining.GymClip). Shoved more than DriftMeters off her spot she walks back. No spot to stand: she waits near the piece
    /// (no accrual) and the spot is looked for again. The look is released and the move stopped on Stop.
    /// Round AS1 review: a spot not reached in ScTraining.StandRepickSeconds is left out and another picked (none left: the tick
    /// ends the session); our own clip's busy action stopping the task keeps her mark and her arrival (ScTraining.ClipHolds).
    /// Round PB3 review: that count runs only while she makes no headway (ScTraining.Progressed starts it again), with
    /// StandApproachSeconds as the cap on one spot (ApproachDue), counted from when she came within StandApproachMeters of it; at a
    /// punching bag, once there, a short step onto her spot's middle (SettleMeters, at most SettleSeconds; a step that ends short
    /// is not tried again at that spot) so she stands square to the bag.
    /// Round PF1: a route to her spot that stops short (ScRoute: its real end a meter or more off) is never walked - she stands
    /// still and is put on her spot facing the piece once nobody is looking; seen for TrainingPlaceWaitSeconds (or with
    /// TrainingPlaceUnseen off) the spot is left out and another picked, as above.
    /// Round FX10 (review): no standable cell beside her piece at all (ScTraining.NoRoomAtPiece) for
    /// ScTraining.StandRepickSeconds - she can't reach it: NoReach, and the tick ends the session ("reach"), as the latrine
    /// task's no-stand rule. Cells that only other residents' spots keep from her are waited for (round PB3 review).
    /// </summary>
    public class UAITaskGymSessionSC : UAITaskBase
    {
        private const string GymLine = "gym";
        /// <summary>Farther than this from her spot (a shove), she walks back to it.</summary>
        private const float DriftMeters = 2f;
        private const float ArriveMeters = 0.9f;
        private readonly Dictionary<int, float> retryAt = new Dictionary<int, float>();
        /// <summary>Round FX10 (review): since when no standable cell beside her piece was found (by entityId; for this session
        /// and piece, so it outlives the task's own stops and starts), UaiLatrine's NoStand rule.</summary>
        private readonly Dictionary<int, NoStand> noStand = new Dictionary<int, NoStand>();

        private sealed class NoStand
        {
            public ScTraining.Session S;
            public Vector3i At;
            public float Since;
        }

        /// <summary>Round PF1: ScRoute.Step's check of her spot while she waits (state: her session).</summary>
        private static readonly System.Func<EntityAlive, object, string> StandCheck =
            (e, o) => ScTraining.StandProblem(e, (ScTraining.Session)o);

        public override void Start(Context _context)
        {
            base.Start(_context);
            EntityAlive self = _context.Self;
            ScTraining.Session s = ScTraining.GymOf(self.entityId);
            if (s == null) { Stop(_context); return; }
            retryAt.Remove(self.entityId);
            Vector3 stand, face;
            if (!ScTraining.GymStand(self, s, out stand, out face)) { s.Arrived = false; return; }
            if (Near(self, stand, s.Arrived ? DriftMeters : ArriveMeters))
            {
                ScCommunity.DropPath(self);
                if (!s.Arrived) Arrive(s);
                return;
            }
            s.Arrived = false;
            GoStand(self, s, stand);
        }

        /// <summary>She counts as at her spot: the walk's clocks end; at a piece with a TrainAim her last step onto it begins (round PB3 review).</summary>
        private static void Arrive(ScTraining.Session s)
        {
            s.Arrived = true;
            s.StandFrom = -1f;
            s.ApproachFrom = -1f;
            s.SettleUntil = s.StandAimed && !s.SettleMissed ? Time.time + ScTraining.SettleSeconds : -1f;
            s.SettleMoveAt = 0f;
        }

        public override void Update(Context _context)
        {
            EntityAlive self = _context.Self;
            ScTraining.Session s = ScTraining.GymOf(self.entityId);
            if (s == null) { Stop(_context); return; }
            Vector3 stand, face;
            if (!ScTraining.GymStand(self, s, out stand, out face))
            {
                // no standable cell beside the piece now (a chunk not ready, the piece walled in): toward the piece, the spot looked for again
                // (round PF1 review fix 3: a route ending under the piece or far off is dropped, not walked). Round FX10
                // (review): none at all for StandRepickSeconds and she can't reach it - NoReach, and the tick ends the
                // session (the latrine task's rule); a cell kept only by other residents' spots she waits for
                if (!ScTraining.NoRoomAtPiece(self, s)) noStand.Remove(self.entityId);
                else
                {
                    NoStand ns;
                    if (!noStand.TryGetValue(self.entityId, out ns) || ns.S != s || ns.At != s.At)
                        noStand[self.entityId] = ns = new NoStand { S = s, At = s.At, Since = Time.time };
                    if (Time.time - ns.Since >= ScTraining.StandRepickSeconds && !s.NoReach)
                    {
                        s.NoReach = true;
                        noStand.Remove(self.entityId);
                        ScLog.Out("training: " + self.EntityName + " found nowhere to stand at her piece at " + s.At + " for "
                                  + ScTraining.StandRepickSeconds + " s - the session ends");
                        return;
                    }
                }
                float t;
                if (!retryAt.TryGetValue(self.entityId, out t) || Time.time >= t)
                    Go(self, new Vector3(s.At.x + 0.5f, s.At.y, s.At.z + 0.5f), false, true);
                return;
            }
            noStand.Remove(self.entityId);
            if (!s.Arrived)
            {
                if (Near(self, stand, ArriveMeters))
                {
                    ScCommunity.DropPath(self);
                    Arrive(s);
                }
                else
                {
                    // round PF1: a route that stops short of her spot is never walked - she waits and is put on her spot once
                    // nobody is looking (ScRoute.Step); seen for TrainingPlaceWaitSeconds, the spot is given up as below
                    int step = ScRoute.Step(self, stand, face, "her spot", StandCheck, s);
                    if (step == ScRoute.StepWait) return;
                    if (step == ScRoute.StepPlaced) { Arrive(s); return; }
                    if (step == ScRoute.StepGiveUp)
                    {
                        ScStraightWalk.End(self);
                        ScTraining.DropStand(s);
                        if (ScTraining.GymStand(self, s, out stand, out face)) GoStand(self, s, stand);
                        return;
                    }
                    // round PB3 review: the count runs while she makes no headway - moving starts it again (a long walk is not stuck)
                    if (s.StandFrom >= 0f && ScTraining.Progressed(s.StandFromPos, self.position)) { s.StandFrom = Time.time; s.StandFromPos = self.position; }
                    // round PB3 re-check: the cap's clock starts once she is near her spot, so a walk across a big base does not use it up
                    if (s.ApproachFrom < 0f && ScTraining.ApproachNear(self.position, stand)) s.ApproachFrom = Time.time;
                    bool lost = ScTraining.ApproachDue(s.ApproachFrom, Time.time, s.Arrived);
                    if (lost || ScTraining.RepickDue(s.StandFrom, Time.time, s.Arrived))
                    {
                        // round AS1 review: this spot is not reached - another (none left: NoReach, and the tick ends the session)
                        ScStraightWalk.End(self);
                        self.getNavigator().clearPath();
                        ScTraining.GiveUpStand(s, self.EntityName, lost);
                        if (ScTraining.GymStand(self, s, out stand, out face)) GoStand(self, s, stand);
                        return;
                    }
                    if (ScStraightWalk.Tick(self, GymLine, stand)) { self.SetLookPosition(stand); return; }
                    // round PF1: a straight walk handed to the route just now - that request too
                    ScRoute.Watch(self, stand);
                    float t;
                    if (self.getNavigator().noPathAndNotPlanningOne() && (!retryAt.TryGetValue(self.entityId, out t) || Time.time >= t)) GoStand(self, s, stand);
                    self.SetLookPosition(stand);
                    return;
                }
            }
            else if (!Near(self, stand, DriftMeters))
            {
                s.Arrived = false;
                GoStand(self, s, stand);
                return;
            }
            if (s.SettleUntil >= 0f)
            {
                // round PB3 review: arrival counts within ArriveMeters; square to the bag needs her spot's middle - a short step there
                // (the move set again every 0.25 s, as a straight walk does), at most SettleSeconds
                if (Time.time < s.SettleUntil && !Near(self, stand, ScTraining.SettleMeters) && self.moveHelper != null)
                {
                    if (Time.time >= s.SettleMoveAt)
                    {
                        self.moveHelper.SetMoveTo(stand, false, self.GetMoveSpeed());
                        s.SettleMoveAt = Time.time + 0.25f;
                    }
                    self.SetLookPosition(face);
                    return;
                }
                // round PB3 re-check: ended short of the middle (something on the cell's edge) - not tried again at this spot
                if (!Near(self, stand, ScTraining.SettleMeters)) s.SettleMissed = true;
                s.SettleUntil = -1f;
            }
            if (self.moveHelper != null && self.moveHelper.IsActive) self.moveHelper.Stop();
            self.SetLookPosition(face);
            self.RotateTo(face.x, face.y, face.z, 30f, 30f);
            ScTraining.AtPiece(s);
            if (s.Trains == ScTraining.TrainBoth) ScTraining.GymSwing(self, s);
            else ScTraining.GymClip(self, s);
        }

        /// <summary>
        /// Round AS1 review: a walk to her standing spot - its clock (StandFrom) starts with the first try, not each retry. Round PB3
        /// review: it starts again whenever she moves StandProgressMeters (Update); ApproachFrom, the cap's clock, starts in Update
        /// once she is within StandApproachMeters of the spot and does not start again.
        /// </summary>
        private void GoStand(EntityAlive self, ScTraining.Session s, Vector3 stand)
        {
            if (s.StandFrom < 0f) { s.StandFrom = Time.time; s.StandFromPos = self.position; }
            Go(self, stand, true);
        }

        /// <summary>A walk to spot: straight across open ground, else the route. Round PF1: watch - the walk to her standing spot;
        /// its route gets ScRoute's short-route test. piece (review fix 3) - the walk toward a piece with no spot to stand: a
        /// short route there is only dropped (no wait, no placement).</summary>
        private void Go(EntityAlive self, Vector3 spot, bool watch = false, bool piece = false)
        {
            retryAt[self.entityId] = Time.time + 2f;
            self.moveHelper.CanBreakBlocks = false;
            if (ScStraightWalk.TryGo(self, spot, self.GetMoveSpeed(), GymLine)) return;
            self.FindPath(spot, self.GetMoveSpeed(), false, null);
            if (watch || piece) ScRoute.Watch(self, spot, piece);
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
                ScTraining.Session s = ScTraining.GymOf(self.entityId);
                // round AS1 review: our own clip's busy action took the task - she is still at her piece (its mark runs on)
                if (s != null && !ScTraining.ClipHolds(s.ClipUntil, Time.time)) { s.Arrived = false; s.AtUntil = -1f; }
                if (s != null) { s.StandFrom = -1f; s.ApproachFrom = -1f; s.SettleUntil = -1f; }
                else noStand.Remove(self.entityId);          // round FX10: the session is over - its no-stand clock goes
            }
            catch (System.Exception e)
            {
                ScLog.Once("gym-session-stop", e);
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
