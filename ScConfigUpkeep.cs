using System;
using System.Collections.Generic;
using System.Globalization;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FB1 (2026-12-08, FACILITY_BONUSES_PLAN.md 2.1, 2.2 and section 6): the config keys of facility action costs
    /// (ScFacilityCosts) and of upkeep with stop until repaired (ScUpkeep). Config/blocks.xml, block ConfigSurvivorCommunity,
    /// right after the Facilities keys; each key is commented there.
    /// </summary>
    public static partial class ScConfig
    {
        /// <summary>
        /// What each Facilities tab action costs in Influence: a default and Action:price pairs (ScFacilityCosts.Ids), "0" free.
        /// An action not named costs the default. Influence switched off: everything is free.
        /// </summary>
        public const string DefaultFacilityActionInfluence = "Default:40,Upgrade:50,DigPit:40,Lights:30,CallToWork:30,Ration:30,Clean:30,DryOut:40,"
                                                             + "Assign:35,Guard:35,Drinks:30,GameNight:30,Pool:30,CardNight:30,Sparring:35,"
                                                             + "TargetPractice:35,TreatEveryone:40,Feast:50";
        /// <summary>The default price (an action the table does not name).</summary>
        public static int FacilityActionDefault = 40;
        /// <summary>The prices by action id (ScFacilityCosts.Ids; case ignored).</summary>
        public static readonly Dictionary<string, int> FacilityActionPrices = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Materials a day for the five rooms by their working level 1, 2, 3 (the last number for any level above; "0":
        /// no upkeep).</summary>
        public static int[] FacilityUpkeep = { 0, 1, 1 };
        /// <summary>Materials a day for each well and dew collector by its own level 1..5 (the last number for any level
        /// above).</summary>
        public static int[] WaterUpkeep = { 0, 1, 1, 1, 1 };
        /// <summary>Materials from the stockpile to repair one stopped room or water source (0: free).</summary>
        public static int FacilityRepairCost = 2;

        private static void ResetUpkeep()
        {
            FacilityActionDefault = 40;
            FacilityActionPrices.Clear();
            ScFacilityCosts.ParseTable(DefaultFacilityActionInfluence, ref FacilityActionDefault, FacilityActionPrices, null);
            FacilityUpkeep = new[] { 0, 1, 1 };
            WaterUpkeep = new[] { 0, 1, 1, 1, 1 };
            FacilityRepairCost = 2;
        }

        private static void ParseUpkeep(DynamicProperties p)
        {
            string raw;
            if (p.Values.TryGetValue("FacilityActionInfluence", out raw))
            {
                var warnings = new List<string>();
                int def = 40;
                var table = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                ScFacilityCosts.ParseTable(raw, ref def, table, warnings);
                foreach (string w in warnings) ScLog.Warn("config FacilityActionInfluence=" + raw + ": " + w);
                FacilityActionDefault = def;
                FacilityActionPrices.Clear();
                foreach (KeyValuePair<string, int> kv in table) FacilityActionPrices[kv.Key] = kv.Value;
            }
            ParseInts(p, "FacilityUpkeep", ref FacilityUpkeep, 0, 100, 1, 3, false);
            ParseInts(p, "WaterUpkeep", ref WaterUpkeep, 0, 100, 1, 5, false);
            ParseInt(p, "FacilityRepairCost", ref FacilityRepairCost, 0, 1000);
        }

        /// <summary>The config log line.</summary>
        private static string UpkeepLine()
        {
            Func<int[], string> j = a => string.Join("/", Array.ConvertAll(a, x => x.ToString(CultureInfo.InvariantCulture)));
            return "action prices (Influence) " + ScFacilityCosts.TableText(FacilityActionDefault, FacilityActionPrices)
                   + "; room upkeep by level " + j(FacilityUpkeep) + " materials a day, water source upkeep by level " + j(WaterUpkeep)
                   + "; repair " + FacilityRepairCost + " materials each";
        }
    }
}
