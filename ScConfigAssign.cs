using System;
using System.Globalization;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round AS1 (2026-12-02; ASSIGN_GYM_RANGE_RESEARCH.md, decisions 83-91): the config keys of assigning members to the Gym and
    /// the Range (ScTraining). Config/blocks.xml, block ConfigSurvivorCommunity, right after FA3b's practice keys; each key is
    /// commented there. Round AR1 (2026-12-03, decisions 97-99): the RangeBow* keys and RangeAssignStringArrows - a bow or crossbow
    /// session, by time. Round PF1 (2026-12-03): TrainingPlaceUnseen and TrainingPlaceWaitSeconds - a training walk whose route
    /// stops short of her spot (ScRoute).
    /// </summary>
    public static partial class ScConfig
    {
        /// <summary>A gym session's length in real minutes (round FT2: counted in real time, ScTraining's clock).</summary>
        public static int GymSessionMinutes = 15;
        /// <summary>The XP a whole gym session pays at gym levels 1, 2, 3 (accrued while she trains at her piece; an early end pays what was done).</summary>
        public static int[] GymSessionXp = { 20, 40, 60 };
        /// <summary>Whole Ammo bundles a range assignment takes from the stockpile at once (turned into rounds of her ammo).</summary>
        public static int RangeAssignBundles = 2;
        /// <summary>The rounds one string fires before she walks to her target to look at it.</summary>
        public static int RangeAssignStringRounds = 30;
        /// <summary>The Shooting XP a whole assignment pays at range levels 1, 2, 3 (in proportion to the rounds fired).</summary>
        public static int[] RangeAssignXp = { 45, 70, 90 };
        /// <summary>A string's score (hits on her target / rounds fired) for a good and an OK emote; below RangeScoreOk is a bad one.</summary>
        public static float RangeScoreGood = 0.7f, RangeScoreOk = 0.4f;
        /// <summary>Sessions (gym or range) one member may start a day (0: no cap).</summary>
        public static int TrainSessionsPerDay = 0;
        /// <summary>
        /// Round AR1: a bow or crossbow session's length in real minutes (round FT2: counted in real time, ScTraining's clock).
        /// </summary>
        public static int RangeBowSessionMinutes = 15;
        /// <summary>Round AR1: whole Ammo bundles a bow or crossbow session takes from the stockpile at once (an early end gives back the unused share).</summary>
        public static int RangeBowBundles = 1;
        /// <summary>Round AR1: the arrows or bolts of one string (she starts with this many; lost ones are replaced between strings).</summary>
        public static int RangeAssignStringArrows = 10;
        /// <summary>Round AR1: how long she holds a bow drawn before the release (0: she lets go at once; a crossbow never draws).</summary>
        public static float RangeBowDrawSeconds = 1f;
        /// <summary>Round AR1: after a string she collects her arrows lying within this many meters of the target's middle; the rest despawn.</summary>
        public static float RangeBowCollectMeters = 3f;
        /// <summary>
        /// Round PF1: a training walk (the gym, an assigned range string) whose route stops short of her spot is never walked; she
        /// is put on the spot once nobody is looking (true), or the spot is given up at once (false).
        /// </summary>
        public static bool TrainingPlaceUnseen = true;
        /// <summary>
        /// Round PF1: how long she waits to be put on her spot while someone looks; then the spot is given up (0: at once).
        /// </summary>
        public static int TrainingPlaceWaitSeconds = 60;

        private static void ResetAssign()
        {
            GymSessionMinutes = 15;
            GymSessionXp = new[] { 20, 40, 60 };
            RangeAssignBundles = 2;
            RangeAssignStringRounds = 30;
            RangeAssignXp = new[] { 45, 70, 90 };
            RangeScoreGood = 0.7f;
            RangeScoreOk = 0.4f;
            TrainSessionsPerDay = 0;
            RangeBowSessionMinutes = 15;
            RangeBowBundles = 1;
            RangeAssignStringArrows = 10;
            RangeBowDrawSeconds = 1f;
            RangeBowCollectMeters = 3f;
            TrainingPlaceUnseen = true;
            TrainingPlaceWaitSeconds = 60;
        }

        private static void ParseAssign(DynamicProperties p)
        {
            ParseInt(p, "GymSessionMinutes", ref GymSessionMinutes, 1, 120);
            ParseInts(p, "GymSessionXp", ref GymSessionXp, 0, 1000, 3, 3, false);
            ParseInt(p, "RangeAssignBundles", ref RangeAssignBundles, 1, 20);
            ParseInt(p, "RangeAssignStringRounds", ref RangeAssignStringRounds, 1, 300);
            ParseInts(p, "RangeAssignXp", ref RangeAssignXp, 0, 10000, 3, 3, false);
            ParseFloat(p, "RangeScoreGood", ref RangeScoreGood, 0f, 1f);
            ParseFloat(p, "RangeScoreOk", ref RangeScoreOk, 0f, 1f);
            if (RangeScoreOk > RangeScoreGood)
            {
                ScLog.Warn("config RangeScoreOk " + F2(RangeScoreOk) + " is above RangeScoreGood " + F2(RangeScoreGood) + " - using " + F2(RangeScoreGood) + " for both");
                RangeScoreOk = RangeScoreGood;
            }
            ParseInt(p, "TrainSessionsPerDay", ref TrainSessionsPerDay, 0, 20);
            ParseInt(p, "RangeBowSessionMinutes", ref RangeBowSessionMinutes, 1, 120);
            ParseInt(p, "RangeBowBundles", ref RangeBowBundles, 1, 20);
            ParseInt(p, "RangeAssignStringArrows", ref RangeAssignStringArrows, 1, 50);
            ParseFloat(p, "RangeBowDrawSeconds", ref RangeBowDrawSeconds, 0f, 3f);
            ParseFloat(p, "RangeBowCollectMeters", ref RangeBowCollectMeters, 0.5f, 10f);
            ParseBoolKey(p, "TrainingPlaceUnseen", ref TrainingPlaceUnseen);
            ParseInt(p, "TrainingPlaceWaitSeconds", ref TrainingPlaceWaitSeconds, 0, 600);
        }

        /// <summary>Round AS1: the config log line.</summary>
        private static string AssignLine()
        {
            Func<int[], string> j = a => string.Join("/", Array.ConvertAll(a, x => x.ToString(CultureInfo.InvariantCulture)));
            return "gym sessions of " + GymSessionMinutes + " real minutes for " + j(GymSessionXp) + " XP; range assignments of " + RangeAssignBundles
                   + " Ammo bundle(s) in strings of " + RangeAssignStringRounds + " rounds for " + j(RangeAssignXp) + " Shooting XP, scores " + F2(RangeScoreGood) + " good / "
                   + F2(RangeScoreOk) + " OK; " + (TrainSessionsPerDay > 0 ? TrainSessionsPerDay + " session(s) a member a day" : "no daily cap")
                   + "; bow and crossbow sessions of " + RangeBowSessionMinutes + " real minutes for " + RangeBowBundles + " Ammo bundle(s) in strings of " + RangeAssignStringArrows
                   + " arrows (draw " + F2(RangeBowDrawSeconds) + " s, collected within " + F2(RangeBowCollectMeters) + " m)"
                   + "; a route that stops short of a trainee's spot: " + (TrainingPlaceUnseen
                       ? "she is put on it once nobody looks (given up after " + TrainingPlaceWaitSeconds + " s in view)"
                       : "the spot is given up");
        }
    }
}
