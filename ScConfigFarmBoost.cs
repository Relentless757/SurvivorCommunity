using System;
using System.Globalization;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FB3 (2026-12-08, FACILITY_BONUSES_PLAN.md 2.9 and 2.11): the config keys of the Farm row's Boost Yields
    /// (ScFarmBoost). Config/blocks.xml, block ConfigSurvivorCommunity, right after the FB2 keys; each key is commented there.
    /// </summary>
    public static partial class ScConfig
    {
        /// <summary>The fertilizer item Boost Yields takes (another mod's item can stand in).</summary>
        public const string DefaultFertilizerItem = "scFertilizer";
        /// <summary>Influence a press of Boost Yields costs the presser (0: free; Influence switched off: free too).</summary>
        public static int BoostYieldsInfluence = 35;
        /// <summary>Bags of FertilizerItem a press takes from the presser's own bag and toolbelt (0: none needed).</summary>
        public static int BoostYieldsFertilizer = 5;
        /// <summary>The boosted day's harvest and medicinal crops are multiplied by this (a whole number; 1 or less: the action
        /// is off and hidden).</summary>
        public static int BoostYieldsMult = 2;
        /// <summary>The item name BoostYieldsFertilizer counts (case as written; an unknown name refuses the press with the
        /// need line and a warning in the log).</summary>
        public static string FertilizerItem = DefaultFertilizerItem;

        private static void ResetFarmBoost()
        {
            BoostYieldsInfluence = 35;
            BoostYieldsFertilizer = 5;
            BoostYieldsMult = 2;
            FertilizerItem = DefaultFertilizerItem;
        }

        private static void ParseFarmBoost(DynamicProperties p)
        {
            ParseInt(p, "BoostYieldsInfluence", ref BoostYieldsInfluence, 0, 1000);
            ParseInt(p, "BoostYieldsFertilizer", ref BoostYieldsFertilizer, 0, 99);
            ParseInt(p, "BoostYieldsMult", ref BoostYieldsMult, 0, 10);
            string raw;
            if (p.Values.TryGetValue("FertilizerItem", out raw))
            {
                string t = (raw ?? "").Trim();
                if (t.Length == 0 || t.IndexOfAny(new[] { ',', ':', ';', ' ' }) >= 0)
                    ScLog.Warn("config FertilizerItem='" + (raw ?? "") + "' is not one item name - keeping " + FertilizerItem);
                else FertilizerItem = t;
            }
        }

        /// <summary>The config log line (sc farmboost shows it too).</summary>
        internal static string FarmBoostLine()
        {
            if (BoostYieldsMult <= 1) return "Boost Yields off (BoostYieldsMult " + BoostYieldsMult.ToString(CultureInfo.InvariantCulture) + ")";
            return "Boost Yields x" + BoostYieldsMult.ToString(CultureInfo.InvariantCulture) + " for "
                   + (BoostYieldsInfluence > 0 ? BoostYieldsInfluence.ToString(CultureInfo.InvariantCulture) + " Influence" : "no Influence")
                   + " and " + (BoostYieldsFertilizer > 0 ? BoostYieldsFertilizer.ToString(CultureInfo.InvariantCulture) + " " + FertilizerItem : "no fertilizer")
                   + ", once a day with a gardener at home";
        }
    }
}
