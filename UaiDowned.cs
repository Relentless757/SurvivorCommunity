using System.Collections.Generic;
using SurvivorCommunity;
using UnityEngine;

// Round U2's UAI classes (2026-11-16; the user's decision D5: resident medics revive): SCResident's ScRevive (Config/utilityai.xml,
// 8.25) walks a resident medic to a downed member at home. The consideration is a PURE READ of ScDowned's state, which only
// ScDowned.Tick writes (ScTicker, once a second) - apart from the task's write-back NoteFight, as UAITaskRetreatSC writes back to
// ScRetreat. The task only walks and holds; in reach ScDowned.Tick hands her to 0-XNPCCore's own medic sequence (SdcsMedic.Begin,
// whose busy clip at 12 then outranks this action), so the item, the get-up and the revive's record are 0-XNPCCore's.
namespace UAI
{
    /// <summary>
    /// SCResident's ScRevive (8.25, IsSelf): 1 while ScDowned has sent her to a downed member who is still down, the treatment
    /// has not started and she is not fighting back at what is after her; else 0. A throw is logged once and means 0.
    /// </summary>
    public class UAIConsiderationScReviving : UAIConsiderationBase
    {
        public override float GetScore(Context _context, object target)
        {
            try
            {
                return ScDowned.Walking(_context.Self) ? 1f : 0f;
            }
            catch (System.Exception e)
            {
                ScLog.Once("uai-reviving", e);
                return 0f;
            }
        }
    }

    /// <summary>
    /// ScRevive's task: run to the downed member and stand beside her, facing her. FindPath at ScRetreat.RunSpeed (trap 11),
    /// never an SCore move task; the move helper breaks no block. Re-pathed every RepathSeconds, or at once when the path is
    /// gone (SCore clears a stalled human's path). Four times a second it looks for an enemy after her within
    /// ScDowned.FightBackRange: then it notes the fight (ScDowned.NoteFight, 2.5 s) and stops - the consideration is 0 meanwhile
    /// and the pack's attacks take her - and she goes on after. Progress, the reach and the treatment are ScDowned.Tick's.
    /// Round FA2b: the walk is shared - its goal, pace, reach, facing and fight-back are virtual (Target, Speed, ArriveXZ, Faces,
    /// FightsBack, HandsOff), so ScPatient (UAITaskPatientSC) and ScRounds (UAITaskRoundsSC) reuse it; ReviveSC's own answers are
    /// exactly the walk it had. Round PL1: three more (Requested, Holds, Stopped), empty here, through which ScPatient's walk
    /// gets round PF1's route check.
    /// </summary>
    public class UAITaskReviveSC : UAITaskBase
    {
        private sealed class Walk
        {
            public float NextPath, NextScan, LastPath;
            public bool Holding;
        }

        private readonly Dictionary<int, Walk> walks = new Dictionary<int, Walk>();
        private const float RepathSeconds = 2f, ScanSeconds = 0.25f, ArriveDy = 1.5f;

        /// <summary>Where she walks and what she faces there; false when the walk no longer holds. ReviveSC: the downed member ScDowned sent her to.</summary>
        protected virtual bool Target(EntityAlive self, out Vector3 at, out Vector3 look)
        {
            EntityAlive p;
            at = look = Vector3.zero;
            if (!ScDowned.Walking(self) || !ScDowned.WalkTarget(self, out p)) return false;
            at = p.position;
            look = p.position + new Vector3(0f, 0.5f, 0f);
            return true;
        }

        /// <summary>Her pace. ReviveSC: her run (ScRetreat.RunSpeed, trap 11).</summary>
        protected virtual float Speed(EntityAlive self) { return ScRetreat.RunSpeed(self); }

        /// <summary>How near (sideways) counts as there. ReviveSC: 1.6 m.</summary>
        protected virtual float ArriveXZ { get { return 1.6f; } }

        /// <summary>She turns to look at the target once there. ReviveSC: yes.</summary>
        protected virtual bool Faces { get { return true; } }

        /// <summary>She stops for an enemy after her (ScDowned.FoeOnMe). ReviveSC: yes.</summary>
        protected virtual bool FightsBack { get { return true; } }

        /// <summary>Someone else moves her now (round FA2b: 0-XNPCCore's posture): the task touches neither path nor move helper. ReviveSC: never.</summary>
        protected virtual bool HandsOff(EntityAlive self) { return false; }

        /// <summary>Round PL1: each route request of the walk (after FindPath) - PatientSC hands it to round PF1's route check.
        /// ReviveSC: nothing.</summary>
        protected virtual void Requested(EntityAlive self, Vector3 at) { }

        /// <summary>
        /// Round PL1: each update of the walk before her own repath - true: the walk holds this update (PatientSC: she waits at a
        /// route that stops short, or it was given up). ReviveSC: never.
        /// </summary>
        protected virtual bool Holds(EntityAlive self, Vector3 at, Vector3 look) { return false; }

        /// <summary>Round PL1: the task stopped - PatientSC: her route check forgets her. ReviveSC: nothing.</summary>
        protected virtual void Stopped(EntityAlive self) { }

        public override void Start(Context _context)
        {
            base.Start(_context);
            EntityAlive self = _context.Self;
            try
            {
                Vector3 at, look;
                // SCore re-starts a finished task before the action is scored again: bail out here when it no longer holds
                if (!Target(self, out at, out look)) { Stop(_context); return; }
                Walk wk = new Walk();
                walks[self.entityId] = wk;
                if (self.moveHelper != null) self.moveHelper.CanBreakBlocks = false;
                if (!HandsOff(self)) Go(self, at, wk, Time.time);
            }
            catch (System.Exception e)
            {
                ScLog.Once("revive-task-start", e);
                Stop(_context);
            }
        }

        private void Go(EntityAlive self, Vector3 at, Walk wk, float now)
        {
            wk.NextPath = now + RepathSeconds;
            wk.LastPath = now;
            if (Arrived(self, at))
            {
                if (!wk.Holding) ScCommunity.DropPath(self);
                wk.Holding = true;
                return;
            }
            wk.Holding = false;
            self.FindPath(at, Speed(self), false, null);
            Requested(self, at);                // round PL1
        }

        private bool Arrived(EntityAlive self, Vector3 at)
        {
            return ScRunners.XZ(self.position, at) <= ArriveXZ && Mathf.Abs(self.position.y - at.y) < ArriveDy;
        }

        public override void Update(Context _context)
        {
            EntityAlive self = _context.Self;
            try
            {
                Walk wk;
                Vector3 at, look;
                if (!Target(self, out at, out look) || !walks.TryGetValue(self.entityId, out wk)) { Stop(_context); return; }
                if (HandsOff(self)) { wk.Holding = true; return; }
                float now = Time.time;
                if (FightsBack && now >= wk.NextScan)
                {
                    wk.NextScan = now + ScanSeconds;
                    EntityAlive foe = ScDowned.FoeOnMe(self);
                    if (foe != null)
                    {
                        ScDowned.NoteFight(self, foe);
                        Stop(_context);
                        return;
                    }
                }
                if (Arrived(self, at))
                {
                    if (!wk.Holding) { ScCommunity.DropPath(self); wk.Holding = true; }
                    else if (self.moveHelper != null && self.moveHelper.IsActive) self.moveHelper.Stop();
                    if (Faces)
                    {
                        self.SetLookPosition(look);
                        self.RotateTo(look.x, look.y, look.z, 30f, 0f);
                    }
                    return;
                }
                if (Holds(self, at, look)) return;      // round PL1: a route check's wait (PatientSC)
                bool noPath = self.getNavigator() != null && self.getNavigator().noPathAndNotPlanningOne();
                if (wk.Holding || now >= wk.NextPath || (noPath && now >= wk.LastPath + 0.5f)) Go(self, at, wk, now);
            }
            catch (System.Exception e)
            {
                ScLog.Once("revive-task-update", e);
                Stop(_context);
            }
        }

        public override void Stop(Context _context)
        {
            EntityAlive self = _context.Self;
            try
            {
                if (self != null)
                {
                    walks.Remove(self.entityId);
                    Stopped(self);                                         // round PL1
                    if (!HandsOff(self)) ScCommunity.DropPath(self);      // round FA2b: never under 0-XNPCCore's step or posture
                    if (self.moveHelper != null) self.moveHelper.CanBreakBlocks = true;
                }
            }
            catch (System.Exception e) { ScLog.Once("revive-task-stop", e); }
            base.Stop(_context);
        }
    }
}
