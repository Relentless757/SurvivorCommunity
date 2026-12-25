#if SC_V34
using System.Collections.Generic;
using SurvivorCommunity;
using UnityEngine;

namespace UAI
{
    /// <summary>
    /// Round EV1 (the AI package SCEvent, IsSelf): 1 for one of an event's people turned loose on a player they cannot see
    /// (ScBands.ChargeTarget), else 0.
    /// </summary>
    public class UAIConsiderationScEventCharge : UAIConsiderationBase
    {
        public override float GetScore(Context _context, object target)
        {
            try { return ScBands.ChargeTarget(_context.Self) != null ? 1f : 0f; }
            catch (System.Exception e) { ScLog.Once("uai-event-charge", e); return 0f; }
        }
    }

    /// <summary>
    /// Round EV1: runs at the player the event turned them loose on, until they see them (then 0-XNPCCore's own fight has it).
    /// 0-XNPCCore's raiders only close in on somebody they see, seek where they last saw them, or listen: one waiting behind a hill
    /// had no move that led to the player at all. Shared singleton, per-entity state.
    /// </summary>
    public class UAITaskEventChargeSC : UAITaskBase
    {
        private const float RepathSeconds = 1f, RepathMoved = 2f;

        private sealed class Run { public Vector3 Was; public float Next; }

        private readonly Dictionary<int, Run> runs = new Dictionary<int, Run>();

        public override void Start(Context _context)
        {
            base.Start(_context);
            Go(_context, true);
        }

        public override void Update(Context _context) { Go(_context, false); }

        private void Go(Context _context, bool first)
        {
            try
            {
                EntityAlive self = _context.Self;
                EntityPlayer t = ScBands.ChargeTarget(self);
                if (t == null) { Stop(_context); return; }
                Run r;
                if (!runs.TryGetValue(self.entityId, out r)) runs[self.entityId] = r = new Run();
                Vector3 to = ScBands.ChargeAim(self, t);                                  // round EV3: through a gate first
                GamePath.PathNavigate nav = self.getNavigator();
                GamePath.PathEntity path = nav != null ? nav.getPath() : null;
                bool ended = !ScCommunity.PathPending(self) && (path == null || path.isFinished());
                if (!first && (Time.time < r.Next || !(ended || (to - r.Was).sqrMagnitude >= RepathMoved * RepathMoved))) return;
                r.Was = to;
                r.Next = Time.time + RepathSeconds;
                self.FindPath(UAITaskInvestigateWalkSC.StandAim(self.world, to), ScRetreat.RunSpeed(self), false, null);
            }
            catch (System.Exception e)
            {
                ScLog.Once("uai-event-run", e);
                Stop(_context);
            }
        }
    }

    /// <summary>Round EV2 (the AI package SCEvent, IsSelf): 1 for one of an event's people who runs to a player (ScBands.RunTarget), else 0.</summary>
    public class UAIConsiderationScEventRunTo : UAIConsiderationBase
    {
        public override float GetScore(Context _context, object target)
        {
            try { return ScBands.RunTarget(_context.Self) != null ? 1f : 0f; }
            catch (System.Exception e) { ScLog.Once("uai-event-to", e); return 0f; }
        }
    }

    /// <summary>
    /// Round EV2: runs to a player and stops before them, with whatever is behind them (over the pack's fight and flight). A long way is
    /// run in pieces (ScRunners.NextWaypoint): the path grid is a strip along the way (ScBands.TickRunTo). Shared singleton, per-entity state.
    /// </summary>
    public class UAITaskEventRunToSC : UAITaskBase
    {
        private const float RepathSeconds = 0.8f, RepathMoved = 2f, Piece = 24f;

        private sealed class Run { public Vector3 Was; public float Next; }

        private readonly Dictionary<int, Run> runs = new Dictionary<int, Run>();

        public override void Start(Context _context)
        {
            base.Start(_context);
            Go(_context, true);
        }

        public override void Update(Context _context) { Go(_context, false); }

        private void Go(Context _context, bool first)
        {
            try
            {
                EntityAlive self = _context.Self;
                EntityPlayer t = ScBands.RunTarget(self);
                if (t == null)
                {
                    if (self.getNavigator() != null) self.getNavigator().clearPath();        // there: not on to where the player stood before
                    Stop(_context);
                    return;
                }
                Run r;
                if (runs.Count > 64) runs.Clear();
                if (!runs.TryGetValue(self.entityId, out r)) runs[self.entityId] = r = new Run();
                GamePath.PathNavigate nav = self.getNavigator();
                GamePath.PathEntity path = nav != null ? nav.getPath() : null;
                bool ended = !ScCommunity.PathPending(self) && (path == null || path.isFinished());
                if (!first && (Time.time < r.Next || !(ended || (t.position - r.Was).sqrMagnitude >= RepathMoved * RepathMoved))) return;
                r.Was = t.position;
                r.Next = Time.time + RepathSeconds;
                Vector3 to = t.position;
                if (ScRunners.XZ(self.position, to) > Piece * 1.5f) ScRunners.NextWaypoint(self.world, self.position, 0, to, out to);
                self.FindPath(UAITaskInvestigateWalkSC.StandAim(self.world, to), ScRetreat.RunSpeed(self), false, null);
            }
            catch (System.Exception e)
            {
                ScLog.Once("uai-event-runs", e);
                Stop(_context);
            }
        }
    }

    /// <summary>Round EV1 (the AI package SCEvent, IsSelf): 1 for one of an event's people who is leaving (ScBands.WalkOffTo), else 0.</summary>
    public class UAIConsiderationScEventWalkOff : UAIConsiderationBase
    {
        public override float GetScore(Context _context, object target)
        {
            Vector3 to;
            try { return ScBands.WalkOffTo(_context.Self, out to) ? 1f : 0f; }
            catch (System.Exception e) { ScLog.Once("uai-event-leaves", e); return 0f; }
        }
    }

    /// <summary>Round EV1: walks to where they go next (ScBands.TickLeaving gives a new step every few seconds). SCore's Guard task runs there.</summary>
    public class UAITaskEventWalkOffSC : UAITaskBase
    {
        private readonly Dictionary<int, KeyValuePair<Vector3, float>> steps = new Dictionary<int, KeyValuePair<Vector3, float>>();

        public override void Start(Context _context)
        {
            base.Start(_context);
            Go(_context, true);
        }

        public override void Update(Context _context) { Go(_context, false); }

        private void Go(Context _context, bool first)
        {
            try
            {
                EntityAlive self = _context.Self;
                Vector3 to;
                bool fast;
                if (!ScBands.WalkOffTo(self, out to, out fast))
                {
                    if (self.getNavigator() != null) self.getNavigator().clearPath();        // there, or stopped by a talk: not on to where the path went
                    Stop(_context);
                    return;
                }
                KeyValuePair<Vector3, float> was;
                bool same = steps.TryGetValue(self.entityId, out was) && (was.Key - to).sqrMagnitude < 1f;
                GamePath.PathNavigate nav = self.getNavigator();
                GamePath.PathEntity path = nav != null ? nav.getPath() : null;
                bool ended = !ScCommunity.PathPending(self) && (path == null || path.isFinished());
                if (!first && same && (!ended || Time.time < was.Value)) return;
                if (steps.Count > 64) steps.Clear();
                steps[self.entityId] = new KeyValuePair<Vector3, float>(to, Time.time + 1.5f);
                self.FindPath(UAITaskInvestigateWalkSC.StandAim(self.world, to), fast ? ScRetreat.RunSpeed(self) : self.GetMoveSpeed(), false, null);
            }
            catch (System.Exception e)
            {
                ScLog.Once("uai-event-walk", e);
                Stop(_context);
            }
        }
    }
}
#endif
