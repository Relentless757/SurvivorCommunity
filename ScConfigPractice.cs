using System;
using System.Globalization;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FA3b (2026-12-02; FACILITIES_PLAN.md section 2g's Practice row, decisions 36-38; BOUNDS_POWER_RANGE_RESEARCH.md section
    /// C): the config keys of live target practice (ScRangePractice). Config/blocks.xml, block ConfigSurvivorCommunity, right after
    /// the Range's FA3a keys; each key is commented there.
    /// </summary>
    public static partial class ScConfig
    {
        /// <summary>Live target practice: residents walk to a target's lane and fire bouts at it (false: no bouts; with RangeXpNeedsBout the range then gives no XP).</summary>
        public static bool RangePractice = true;
        /// <summary>The rounds one bout fires (decision 36: 8).</summary>
        public static int RangeBoutRounds = 8;
        /// <summary>The rounds a resident needs for her firearm (magazine and bag) to start a bout.</summary>
        public static int RangeBoutMinRounds = 8;
        /// <summary>A bout ends this many real seconds after she reached her spot, whatever she fired.</summary>
        public static int RangeBoutSeconds = 60;
        /// <summary>She has this many real seconds to reach her spot; past it the bout ends unfired.</summary>
        public static int RangeWalkSeconds = 45;
        /// <summary>At most one shot each this many seconds (a T1 pistol in a fight fires about once a second).</summary>
        public static float RangeShotSeconds = 1.2f;
        /// <summary>Her spot: RangeDistBase blocks out plus RangeDistPerStar a Shooting star at most (from RangeStandMin, up to the lane's end).</summary>
        public static int RangeDistBase = 3, RangeDistPerStar = 2;
        /// <summary>Automatic bouts a day for each target with a lane in the range, the lowest Shooting first (0: only the tab's Target practice).</summary>
        public static int RangeAutoBouts = 2;
        /// <summary>At least this many real seconds between two automatic bouts starting.</summary>
        public static int RangeAutoGapSeconds = 60;
        /// <summary>At her spot, a firearm not in her hand after this many seconds ends the bout.</summary>
        public static int RangeDrawSeconds = 8;

        private static void ResetPractice()
        {
            RangePractice = true;
            RangeBoutRounds = 8;
            RangeBoutMinRounds = 8;
            RangeBoutSeconds = 60;
            RangeWalkSeconds = 45;
            RangeShotSeconds = 1.2f;
            RangeDistBase = 3;
            RangeDistPerStar = 2;
            RangeAutoBouts = 2;
            RangeAutoGapSeconds = 60;
            RangeDrawSeconds = 8;
        }

        private static void ParsePractice(DynamicProperties p)
        {
            ParseBoolKey(p, "RangePractice", ref RangePractice);
            ParseInt(p, "RangeBoutRounds", ref RangeBoutRounds, 1, 100);
            ParseInt(p, "RangeBoutMinRounds", ref RangeBoutMinRounds, 1, 1000);
            ParseInt(p, "RangeBoutSeconds", ref RangeBoutSeconds, 10, 600);
            ParseInt(p, "RangeWalkSeconds", ref RangeWalkSeconds, 5, 300);
            ParseFloat(p, "RangeShotSeconds", ref RangeShotSeconds, 0.3f, 10f);
            ParseInt(p, "RangeDistBase", ref RangeDistBase, 1, ScRange.LaneCap);
            ParseInt(p, "RangeDistPerStar", ref RangeDistPerStar, 0, 10);
            ParseInt(p, "RangeAutoBouts", ref RangeAutoBouts, 0, 20);
            ParseInt(p, "RangeAutoGapSeconds", ref RangeAutoGapSeconds, 0, 3600);
            ParseInt(p, "RangeDrawSeconds", ref RangeDrawSeconds, 1, 60);
        }

        /// <summary>Round FA3b: the config log line.</summary>
        private static string PracticeLine()
        {
            if (!RangePractice) return "off (no bouts" + (RangeXpNeedsBout ? "; the range gives no Shooting XP: RangeXpNeedsBout" : "") + ")";
            return "bouts of " + RangeBoutRounds + " rounds (" + RangeBoutMinRounds + " needed), " + RangeWalkSeconds + " s to walk, " + RangeBoutSeconds + " s at the spot, a shot each "
                   + RangeShotSeconds.ToString("0.##", CultureInfo.InvariantCulture) + " s, " + RangeDistBase + " blocks out + " + RangeDistPerStar + " a star, "
                   + RangeAutoBouts + " automatic bout(s) a target a day " + RangeAutoGapSeconds + " s apart, " + RangeDrawSeconds + " s to draw";
        }
    }
}
