#if SC_V34
using System.Collections.Generic;
using SurvivorCommunity;
using UnityEngine;

// Round LT1 (2026-12-03): SCResident's ScLatrineClean action (Config/utilityai.xml). The consideration only READS the member's
// train= (ScTraining.LatrineOf), whose 1 Hz tick (ScLatrine.TickJob) starts, moves and ends the job; the task walks the body to
// her latrine and keeps her there. Task objects are shared singletons (one per <task> element): per-entity state by entityId.
namespace UAI
{
    /// <summary>ScLatrineCleaning: 1 while she has the latrine job (ScTraining.LatrineOf). A pure read.</summary>
    public class UAIConsiderationScLatrineCleaning : UAIConsiderationBase
    {
        public override float GetScore(Context _context, object target)
        {
            return ScTraining.LatrineOf(_context.Self.entityId) != null ? 1f : 0f;
        }
    }

    /// <summary>
    /// LatrineCleanSC: the gym task's walk (ScTraining.GymStand: a standable cell beside her porta potty, or beside the land claim
    /// block when the community has only pits; straight across open ground, else the route; a spot not reached is left out and
    /// another picked, none left: NoReach, and the tick sends her to the next latrine), then she stays there facing it, marked at
    /// it each update (ScTraining.AtPiece: the tick counts her time while the mark lasts), and the clips rotate
    /// (ScLatrine.CleanStep; a danger ends the clip on her: ScLatrine.CleanPause). The clips are of 0-XNPCCore's Work profile: a
    /// walk ends them, so the move is stopped while she is there. Shoved more than DriftMeters off her spot she walks back (our
    /// clip ended first). No standable cell beside her spot for ScTraining.StandRepickSeconds: NoReach, and the tick tries the
    /// next (review fix). The look is released, the move and our clip stopped on Stop.
    /// </summary>
    public class UAITaskLatrineCleanSC : UAITaskBase
    {
        private const string Line = "latrine";
        /// <summary>Farther than this from her spot (a shove), she walks back to it.</summary>
        private const float DriftMeters = 2f;
        private const float ArriveMeters = 0.9f;
        private readonly Dictionary<int, float> retryAt = new Dictionary<int, float>();
        /// <summary>Review fix: since when no standable cell beside her spot was found (by entityId; for this job and spot, so
        /// it outlives the task's own stops and starts); after ScTraining.StandRepickSeconds the spot counts as one she can't
        /// reach (NoReach: the tick tries the next).</summary>
        private readonly Dictionary<int, NoStand> noStand = new Dictionary<int, NoStand>();

        private sealed class NoStand
        {
            public ScTraining.Session S;
            public Vector3i At;
            public float Since;
        }

        public override void Start(Context _context)
        {
            base.Start(_context);
            EntityAlive self = _context.Self;
            ScTraining.Session s = ScTraining.LatrineOf(self.entityId);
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

        private static void Arrive(ScTraining.Session s)
        {
            s.Arrived = true;
            s.StandFrom = -1f;
            s.ApproachFrom = -1f;
        }

        public override void Update(Context _context)
        {
            EntityAlive self = _context.Self;
            Member m = ScRegistry.Ready ? ScRegistry.GetMember(self.entityId) : null;
            ScTraining.Session s = ScTraining.LatrineOf(m);
            if (s == null) { Stop(_context); return; }
            Vector3 stand, face;
            if (!ScTraining.GymStand(self, s, out stand, out face))
            {
                // no standable cell beside it now (a chunk not ready, walled in): toward it, the spot looked for again; review
                // fix: none for StandRepickSeconds and it is a spot she can't reach (the tick sends her to the next)
                ScLatrine.CleanPause(self, s);
                NoStand ns;
                if (!noStand.TryGetValue(self.entityId, out ns) || ns.S != s || ns.At != s.At)
                    noStand[self.entityId] = ns = new NoStand { S = s, At = s.At, Since = Time.time };
                if (Time.time - ns.Since >= ScTraining.StandRepickSeconds && !s.NoReach)
                {
                    s.NoReach = true;
                    noStand.Remove(self.entityId);
                    ScLog.Out("latrine: " + self.EntityName + " found nowhere to stand at her latrine at " + s.At + " for "
                              + ScTraining.StandRepickSeconds + " s - another");
                    return;
                }
                float t;
                if (!retryAt.TryGetValue(self.entityId, out t) || Time.time >= t) Go(self, new Vector3(s.At.x + 0.5f, s.At.y, s.At.z + 0.5f));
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
                    // as the gym's: the count runs while she makes no headway; the cap's clock starts once she is near her spot
                    if (s.StandFrom >= 0f && ScTraining.Progressed(s.StandFromPos, self.position)) { s.StandFrom = Time.time; s.StandFromPos = self.position; }
                    if (s.ApproachFrom < 0f && ScTraining.ApproachNear(self.position, stand)) s.ApproachFrom = Time.time;
                    bool lost = ScTraining.ApproachDue(s.ApproachFrom, Time.time, s.Arrived);
                    if (lost || ScTraining.RepickDue(s.StandFrom, Time.time, s.Arrived))
                    {
                        ScStraightWalk.End(self);
                        self.getNavigator().clearPath();
                        ScTraining.GiveUpStand(s, self.EntityName, lost);
                        if (ScTraining.GymStand(self, s, out stand, out face)) GoStand(self, s, stand);
                        return;
                    }
                    if (ScStraightWalk.Tick(self, Line, stand)) { self.SetLookPosition(stand); return; }
                    float t;
                    if (self.getNavigator().noPathAndNotPlanningOne() && (!retryAt.TryGetValue(self.entityId, out t) || Time.time >= t)) GoStand(self, s, stand);
                    self.SetLookPosition(stand);
                    return;
                }
            }
            else if (!Near(self, stand, DriftMeters))
            {
                // shoved off her spot: our clip ends (on the clients too) before she walks back (review fix)
                ScLatrine.CleanPause(self, s);
                s.Arrived = false;
                GoStand(self, s, stand);
                return;
            }
            if (self.moveHelper != null && self.moveHelper.IsActive) self.moveHelper.Stop();
            self.SetLookPosition(face);
            self.RotateTo(face.x, face.y, face.z, 30f, 30f);
            ScTraining.AtPiece(s);
            if (ScTraining.Paused(self)) ScLatrine.CleanPause(self, s);
            else ScLatrine.CleanStep(self, m, s);
        }

        private void GoStand(EntityAlive self, ScTraining.Session s, Vector3 stand)
        {
            if (s.StandFrom < 0f) { s.StandFrom = Time.time; s.StandFromPos = self.position; }
            Go(self, stand);
        }

        private void Go(EntityAlive self, Vector3 spot)
        {
            retryAt[self.entityId] = Time.time + 2f;
            self.moveHelper.CanBreakBlocks = false;
            if (!ScStraightWalk.TryGo(self, spot, self.GetMoveSpeed(), Line)) self.FindPath(spot, self.GetMoveSpeed(), false, null);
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
                ScTraining.Session s = ScTraining.LatrineOf(self.entityId);
                if (s != null)
                {
                    if (s.ClipName != null) { ScOwnClips.Stop(self, "her task stopped"); s.ClipName = null; s.ClipUntil = -1f; }
                    s.Arrived = false;
                    s.AtUntil = -1f;
                    s.StandFrom = -1f;
                    s.ApproachFrom = -1f;
                }
                else noStand.Remove(self.entityId);          // the job is over: its no-stand clock goes
            }
            catch (System.Exception e)
            {
                ScLog.Once("latrine-task-stop", e);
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
