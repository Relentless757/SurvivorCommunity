#if SC_V34
using SurvivorCommunity;
using UnityEngine;

// Round FA2b's UAI classes (2026-12-02; FACILITIES_PLAN.md section 2c, decisions 30 and 31): SCResident's ScPatient (3.78) walks a patient
// to the floor beside her Infirmary bed and holds her while 0-XNPCCore's posture lays her down and keeps her there; ScRounds (3.776) walks
// a medic on her rounds to each patient's bedside and faces her. Both reuse round U2's ReviveSC walk (UAITaskReviveSC) at her walking
// pace, with no fight-back of their own: a fight is ScPatients' release (1 Hz) and every fight action outranks both. The considerations
// are PURE READS of ScPatients, which only its tick writes (round PL1: and the patient walk's route check - its wait, its
// give-up). Config/utilityai.xml, round FA2b's block.
namespace UAI
{
    /// <summary>SCResident's ScPatient (3.78, IsSelf): 1 while ScPatients holds her as a patient (walking to her bed or lying in it), else 0.</summary>
    public class UAIConsiderationScPatientHeld : UAIConsiderationBase
    {
        public override float GetScore(Context _context, object target)
        {
            try { return ScPatients.Held(_context.Self) ? 1f : 0f; }
            catch (System.Exception e)
            {
                ScLog.Once("uai-patient-held", e);
                return 0f;
            }
        }
    }

    /// <summary>SCResident's ScRounds (3.776, IsSelf): 1 while a round has her with a bed left to visit, else 0.</summary>
    public class UAIConsiderationScOnRounds : UAIConsiderationBase
    {
        public override float GetScore(Context _context, object target)
        {
            try { return ScPatients.OnRounds(_context.Self) ? 1f : 0f; }
            catch (System.Exception e)
            {
                ScLog.Once("uai-on-rounds", e);
                return 0f;
            }
        }
    }

    /// <summary>
    /// ScReturn's gate (round FA2b): 0 for a patient or a medic on her rounds - an Infirmary bed may be further from her post than the
    /// leash's 25 m - else 1.
    /// </summary>
    public class UAIConsiderationScNotInInfirmary : UAIConsiderationBase
    {
        public override float GetScore(Context _context, object target)
        {
            try { return _context.Self != null && ScPatients.SkipsWatchdog(_context.Self.entityId) ? 0f : 1f; }
            catch (System.Exception e)
            {
                ScLog.Once("uai-not-in-infirmary", e);
                return 1f;
            }
        }
    }

    /// <summary>
    /// ScPatient's task: walk to the floor beside her bed (ScPatients.WalkSpot) and stand there; once 0-XNPCCore steps her onto her spot
    /// or lays her down (ScPatientPose) it touches nothing - no path, no move helper, no turn. The posture's clips are profile "emote"
    /// ones, which set SdcsAnimBusy, so 0-XNPCCore's busy action (12) holds her while they play; this action (above ScChat, the post,
    /// the roam and the quiet night) holds her through the walk and the gaps around them (round FA2b fix: the comment said "not busy").
    /// </summary>
    public class UAITaskPatientSC : UAITaskReviveSC
    {
        protected override bool Target(EntityAlive self, out Vector3 at, out Vector3 look)
        {
            bool handsOff;
            bool ok = ScPatients.WalkSpot(self, out at, out handsOff);
            look = at;
            return ok;
        }

        protected override bool HandsOff(EntityAlive self)
        {
            Vector3 at;
            bool handsOff;
            return ScPatients.WalkSpot(self, out at, out handsOff) && handsOff;
        }

        protected override float Speed(EntityAlive self) { return self.GetMoveSpeed(); }
        protected override float ArriveXZ { get { return 0.7f; } }
        protected override bool Faces { get { return false; } }
        protected override bool FightsBack { get { return false; } }

        /// <summary>Round PL1: ScRoute.Step's check of her bed's floor while she waits (a cached delegate: no closure each
        /// update).</summary>
        private static readonly System.Func<EntityAlive, object, string> SpotCheck = (e, o) => ScPatients.SpotProblem(e);
        /// <summary>Round PL1: her spot in ScRoute's lines ("patients: Rose's route to her Infirmary bed's floor at
        /// ...").</summary>
        private const string SpotWhat = "her Infirmary bed's floor";

        /// <summary>Round PL1: each route request of her walk gets round PF1's short-route test (a route that stops short is never
        /// walked).</summary>
        protected override void Requested(EntityAlive self, Vector3 at) { ScRoute.Watch(self, at); }

        /// <summary>
        /// Round PL1, round PF1's route check on her walk (as the gym's): a route that stops short of her bed's floor (the A*
        /// partial-path trap: an upstairs spot she can't reach gives a route to the floor under it) is never walked - she stands
        /// and is put on the floor beside her bed facing it once nobody is looking (her no-gain clock waits meanwhile:
        /// RouteWaiting); seen for TrainingPlaceWaitSeconds (or with TrainingPlaceUnseen off) the walk is given up and the next
        /// pass lets her go (RouteGaveUp). Placed, she has arrived (the next update holds her there and the pass lays her down).
        /// </summary>
        protected override bool Holds(EntityAlive self, Vector3 at, Vector3 look)
        {
            if (ScPatients.RouteGivenUp(self)) return true;            // let go at the next pass: no new route meanwhile
            int step = ScRoute.Step(self, at, ScPatients.BedPoint(self), SpotWhat, SpotCheck, null);
            if (step == ScRoute.StepWait)
            {
                ScPatients.RouteWaiting(self);
                return true;
            }
            if (step == ScRoute.StepGiveUp)
            {
                ScPatients.RouteGaveUp(self, "");
                return true;
            }
            return false;
        }

        /// <summary>Round PL1: a wait at a short route ends with the task.</summary>
        protected override void Stopped(EntityAlive self) { ScRoute.Forget(self); }
    }

    /// <summary>ScRounds' task: walk to the patient she visits now (ScPatients.RoundTarget), stand beside the bed and face her.</summary>
    public class UAITaskRoundsSC : UAITaskReviveSC
    {
        protected override bool Target(EntityAlive self, out Vector3 at, out Vector3 look)
        {
            return ScPatients.RoundTarget(self, out at, out look);
        }

        protected override float Speed(EntityAlive self) { return self.GetMoveSpeed(); }
        protected override bool FightsBack { get { return false; } }
    }
}
#endif
