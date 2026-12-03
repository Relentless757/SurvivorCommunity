using System;
using System.Collections.Generic;
using System.Globalization;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FA3a (2026-12-02; FACILITIES_PLAN.md sections 2f, 2g and revisions 2 and 8, decisions 4, 12, 13, 22, 23, 33-35, 38): the
    /// config keys of the Gym (ScGym) and the Range (ScRange). Config/blocks.xml, block ConfigSurvivorCommunity, right after the KS1
    /// kitchen keys; each key is commented there.
    /// </summary>
    public static partial class ScConfig
    {
        /// <summary>
        /// The Gym's strength equipment (trains Fighting): block name prefixes (helpers never count), minus GymBlocksExclude. Round GY2
        /// (decision 83): the treadmill left it for GymCardioBlocks; a config that still lists it here is read right (the cardio and
        /// bag kinds are matched first).
        /// </summary>
        public static readonly List<string> GymBlocks = new List<string>();
        public const string DefaultGymBlocks = "decoWeightBar,decoBenchPress";
        /// <summary>Round GY2: the Gym's cardio equipment (trains Cardio): block name prefixes, minus GymBlocksExclude.</summary>
        public static readonly List<string> GymCardioBlocks = new List<string>();
        public const string DefaultGymCardioBlocks = "decoTreadmill";
        /// <summary>Round GY2: the Gym's punching bags (train both, half and half): block name prefixes, minus GymBlocksExclude. SC's scPunchingBag since round PB1.</summary>
        public static readonly List<string> GymBagBlocks = new List<string>();
        public const string DefaultGymBagBlocks = "scPunchingBag";
        /// <summary>Left out of every kind of gym equipment (GymBlocks, GymCardioBlocks, GymBagBlocks).</summary>
        public static readonly List<string> GymBlocksExclude = new List<string>();
        public const string DefaultGymBlocksExclude = "";
        /// <summary>The Gym's site: equipment within this many blocks of a piece of equipment, sideways (a square).</summary>
        public static int GymRadius = 5;
        /// <summary>Pieces of equipment in the site for levels 1, 2 and 3.</summary>
        public static int[] GymLevelPieces = { 1, 2, 3 };
        /// <summary>
        /// The XP each resident at home gets at the rollover at levels 1, 2 and 3 (before the trainer, Brawler and the usual XP
        /// multipliers). Round GY2 (decision 84): split between Fighting and Cardio by the site's mix of equipment (ScGym.Split).
        /// </summary>
        public static int[] GymFightingXp = { 2, 4, 6 };
        /// <summary>What buying Gym level 2 / 3 gives the player who pressed Upgrade (item:count,...; "none": nothing).</summary>
        public static string GymKit2 = DefaultGymKit2, GymKit3 = DefaultGymKit3;
        public const string DefaultGymKit2 = "scGymEquipmentHelper:1";
        public const string DefaultGymKit3 = "scGymEquipmentHelper:1";
        /// <summary>The best Fitness member at home (the trainer) raises the Gym's XP by this much per star (0.1: x1.7 at 7 stars).</summary>
        public static float FitnessGymPerStar = 0.1f;
        /// <summary>Sparring day: the food it costs, the Fighting XP each sparring resident gets, and how many spar (the lowest Fighting first).</summary>
        public static int SparringFood = 2, SparringXp = 10, SparringMembers = 4;
        /// <summary>Sparring day needs a Gym that works (level 1 or more); false: it can be held anywhere.</summary>
        public static bool SparringNeedsGym = true;

        /// <summary>The Range's targets: block name prefixes (helpers never count), minus RangeBlocksExclude. They count only with a clear lane.</summary>
        public static readonly List<string> RangeBlocks = new List<string>();
        public const string DefaultRangeBlocks = "shootingRangeTarget,targetPoster";
        public static readonly List<string> RangeBlocksExclude = new List<string>();
        public const string DefaultRangeBlocksExclude = "";
        /// <summary>The targets that can be shot from either side (prefixes): the longer of their two lanes counts. Every other one only from the front.</summary>
        public static readonly List<string> RangeTwoSidedBlocks = new List<string>();
        public const string DefaultRangeTwoSidedBlocks = "shootingRangeTarget";
        /// <summary>The Range's site: targets within this many blocks of a target with a lane, sideways (a square).</summary>
        public static int RangeRadius = 8;
        /// <summary>A lane counts with at least this many clear blocks in front of the target.</summary>
        public static int RangeLaneMin = 3;
        /// <summary>A lane is measured up to this many blocks (at most 31: it is saved in 5 bits).</summary>
        public static int RangeLaneMax = 20;
        /// <summary>A lane also needs a spot to stand on at least this many blocks from the target (at most 31).</summary>
        public static int RangeStandMin = 3;
        /// <summary>Targets with a clear lane in the site for levels 1, 2 and 3.</summary>
        public static int[] RangeLevelTargets = { 1, 2, 3 };
        /// <summary>Shooting XP a resident gets at the rollover at levels 1, 2 and 3 (before the instructor, Gun Nut and the usual XP multipliers).</summary>
        public static int[] RangeShootingXp = { 6, 12, 18 };
        /// <summary>Decision 38: the Range's XP only for a resident who fired a practice bout that day (false: every resident at home, like the Gym).</summary>
        public static bool RangeXpNeedsBout = true;
        /// <summary>What buying Range level 2 / 3 gives the player who pressed Upgrade (item:count,...; "none": nothing).</summary>
        public static string RangeKit2 = DefaultRangeKit2, RangeKit3 = DefaultRangeKit3;
        public const string DefaultRangeKit2 = "scRangeTargetHelper:1";
        public const string DefaultRangeKit3 = "scRangeTargetHelper:1";
        /// <summary>The best Firearms Instructor at home raises the Range's XP by this much per star.</summary>
        public static float FirearmsRangePerStar = 0.1f;

        private static void ResetTraining()
        {
            GymBlocks.Clear();
            GymBlocks.AddRange(SplitList(DefaultGymBlocks));
            GymCardioBlocks.Clear();
            GymCardioBlocks.AddRange(SplitList(DefaultGymCardioBlocks));
            GymBagBlocks.Clear();
            GymBagBlocks.AddRange(SplitList(DefaultGymBagBlocks));
            GymBlocksExclude.Clear();
            GymBlocksExclude.AddRange(SplitList(DefaultGymBlocksExclude));
            GymRadius = 5;
            GymLevelPieces = new[] { 1, 2, 3 };
            GymFightingXp = new[] { 2, 4, 6 };
            GymKit2 = DefaultGymKit2;
            GymKit3 = DefaultGymKit3;
            FitnessGymPerStar = 0.1f;
            SparringFood = 2;
            SparringXp = 10;
            SparringMembers = 4;
            SparringNeedsGym = true;
            RangeBlocks.Clear();
            RangeBlocks.AddRange(SplitList(DefaultRangeBlocks));
            RangeBlocksExclude.Clear();
            RangeBlocksExclude.AddRange(SplitList(DefaultRangeBlocksExclude));
            RangeTwoSidedBlocks.Clear();
            RangeTwoSidedBlocks.AddRange(SplitList(DefaultRangeTwoSidedBlocks));
            RangeRadius = 8;
            RangeLaneMin = 3;
            RangeLaneMax = 20;
            RangeStandMin = 3;
            RangeLevelTargets = new[] { 1, 2, 3 };
            RangeShootingXp = new[] { 6, 12, 18 };
            RangeXpNeedsBout = true;
            RangeKit2 = DefaultRangeKit2;
            RangeKit3 = DefaultRangeKit3;
            FirearmsRangePerStar = 0.1f;
        }

        private static void ParseTraining(DynamicProperties p)
        {
            ParseList(p, "GymBlocks", GymBlocks);
            ParseList(p, "GymCardioBlocks", GymCardioBlocks);
            ParseList(p, "GymBagBlocks", GymBagBlocks);
            ParseList(p, "GymBlocksExclude", GymBlocksExclude);
            ParseInt(p, "GymRadius", ref GymRadius, 0, 32);
            ParseInts(p, "GymLevelPieces", ref GymLevelPieces, 1, 32, 3, 3, true);
            ParseInts(p, "GymFightingXp", ref GymFightingXp, 0, 1000, 3, 3, false);
            ParseKit(p, "GymKit2", ref GymKit2);
            ParseKit(p, "GymKit3", ref GymKit3);
            ParseFloat(p, "FitnessGymPerStar", ref FitnessGymPerStar, 0f, 1f);
            ParseInt(p, "SparringFood", ref SparringFood, 0, 100);
            ParseInt(p, "SparringXp", ref SparringXp, 0, 1000);
            ParseInt(p, "SparringMembers", ref SparringMembers, 0, 100);
            ParseBoolKey(p, "SparringNeedsGym", ref SparringNeedsGym);
            ParseList(p, "RangeBlocks", RangeBlocks);
            ParseList(p, "RangeBlocksExclude", RangeBlocksExclude);
            ParseList(p, "RangeTwoSidedBlocks", RangeTwoSidedBlocks);
            ParseInt(p, "RangeRadius", ref RangeRadius, 0, 32);
            ParseInt(p, "RangeLaneMax", ref RangeLaneMax, 1, ScRange.LaneCap);
            ParseInt(p, "RangeLaneMin", ref RangeLaneMin, 1, ScRange.LaneCap);
            ParseInt(p, "RangeStandMin", ref RangeStandMin, 1, ScRange.LaneCap);
            if (RangeLaneMin > RangeLaneMax)
            {
                ScLog.Warn("config RangeLaneMin " + RangeLaneMin + " is above RangeLaneMax " + RangeLaneMax + " - no lane could count; using " + RangeLaneMax);
                RangeLaneMin = RangeLaneMax;
            }
            if (RangeStandMin > RangeLaneMax)
            {
                ScLog.Warn("config RangeStandMin " + RangeStandMin + " is above RangeLaneMax " + RangeLaneMax + " - no spot to stand could be found; using " + RangeLaneMax);
                RangeStandMin = RangeLaneMax;
            }
            ParseInts(p, "RangeLevelTargets", ref RangeLevelTargets, 1, 32, 3, 3, true);
            ParseInts(p, "RangeShootingXp", ref RangeShootingXp, 0, 1000, 3, 3, false);
            ParseBoolKey(p, "RangeXpNeedsBout", ref RangeXpNeedsBout);
            ParseKit(p, "RangeKit2", ref RangeKit2);
            ParseKit(p, "RangeKit3", ref RangeKit3);
            ParseFloat(p, "FirearmsRangePerStar", ref FirearmsRangePerStar, 0f, 1f);
        }

        /// <summary>Round FA3a: the config log line.</summary>
        private static string TrainingLine()
        {
            Func<int[], string> j = a => string.Join("/", Array.ConvertAll(a, x => x.ToString(CultureInfo.InvariantCulture)));
            return "gym: " + GymBlocks.Count + " strength, " + GymCardioBlocks.Count + " cardio and " + GymBagBlocks.Count + " bag prefix(es) (" + GymBlocksExclude.Count
                   + " excluded), radius " + GymRadius + ", levels at " + j(GymLevelPieces) + " pieces, " + j(GymFightingXp)
                   + " XP a day split Fighting/Cardio by the equipment, a trainer +" + F2(FitnessGymPerStar) + " a star, kits: level 2 "
                   + (GymKit2.Length > 0 ? GymKit2 : "none") + ", level 3 " + (GymKit3.Length > 0 ? GymKit3 : "none")
                   + "; sparring " + SparringFood + " food, +" + SparringXp + " Fighting XP for the " + SparringMembers + " lowest" + (SparringNeedsGym ? " (needs the gym)" : "")
                   + "; range: " + RangeBlocks.Count + " prefix(es) (" + RangeBlocksExclude.Count + " excluded, " + RangeTwoSidedBlocks.Count + " two-sided), radius " + RangeRadius
                   + ", lanes " + RangeLaneMin + " to " + RangeLaneMax + " blocks with a spot " + RangeStandMin + "+ away, levels at " + j(RangeLevelTargets) + " targets, "
                   + j(RangeShootingXp) + " Shooting XP a day" + (RangeXpNeedsBout ? " after a fired bout" : " for every resident at home")
                   + ", an instructor +" + F2(FirearmsRangePerStar) + " a star, kits: level 2 " + (RangeKit2.Length > 0 ? RangeKit2 : "none") + ", level 3 "
                   + (RangeKit3.Length > 0 ? RangeKit3 : "none");
        }
    }
}
