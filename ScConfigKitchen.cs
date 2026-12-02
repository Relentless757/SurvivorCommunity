using System;
using System.Collections.Generic;
using System.Globalization;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round KS1 (2026-12-02; FACILITIES_PLAN.md revision 5, decisions 7, 39-42, 47-49, 52-68): the config keys of the working
    /// stoves (BlockScStove), the appliance plug (BlockScAppliancePlug), the fridge hum and the Kitchen facility (ScKitchen).
    /// Config/blocks.xml, block ConfigSurvivorCommunity, right after the FA1 facility keys; each key is commented there.
    /// </summary>
    public static partial class ScConfig
    {
        /// <summary>The Kitchen's stoves: block name prefixes (SC's working stoves; helpers never count). Only working ones count.</summary>
        public static readonly List<string> KitchenStoveBlocks = new List<string>();
        public const string DefaultKitchenStoveBlocks = "scStove,scWallOven";
        /// <summary>The Kitchen's fridges (prefixes), minus KitchenFridgeBlocksExclude: they count only while a powered appliance plug touches them.</summary>
        public static readonly List<string> KitchenFridgeBlocks = new List<string>();
        public const string DefaultKitchenFridgeBlocks = "cntRetroFridgeVer1Closed,cntFridgeStainlessSteel";
        public static readonly List<string> KitchenFridgeBlocksExclude = new List<string>();
        public const string DefaultKitchenFridgeBlocksExclude = "cntFridgeStainlessSteelVer2Open";
        /// <summary>The Kitchen's site: pieces within this many blocks of a working stove, sideways (a square).</summary>
        public static int KitchenRadius = 5;
        /// <summary>Working stoves in the site for levels 1, 2 and 3.</summary>
        public static int[] KitchenLevelStoves = { 1, 2, 3 };
        /// <summary>From this level on the site also needs a powered fridge (0: never).</summary>
        public static int KitchenFridgeFromLevel = 2;
        /// <summary>Cooking at the Kitchen's own working stoves is this many percent faster at levels 1, 2 and 3.</summary>
        public static int[] KitchenSpeed = { 10, 20, 30 };
        /// <summary>A cook (a member whose specialty is Cooking) cooks this many percent faster per Cooking level, wherever she cooks.</summary>
        public static float CookSpeedPerLevel = 2f;
        /// <summary>The Kitchen's and the cook's parts together never cut more than this many percent of a craft's time.</summary>
        public static int CookSpeedMaxCut = 90;
        /// <summary>What buying Kitchen level 2 / 3 gives the player who pressed Upgrade (item:count,...; "none": nothing).</summary>
        public static string KitchenKit2 = DefaultKitchenKit2, KitchenKit3 = DefaultKitchenKit3;
        public const string DefaultKitchenKit2 = "scStoveHelper:1,appliancesVariantHelper:1,scAppliancePlug:1";
        public const string DefaultKitchenKit3 = "scStoveHelper:1";

        /// <summary>A gas stove goes out by itself once nothing is left to cook and nobody has it open (false: it burns until turned off).</summary>
        public static bool StoveGasOutWhenDone = true;
        /// <summary>... after it has had nothing to cook for this many seconds (a member may light it a moment before she queues).</summary>
        public static float StoveGasOutSeconds = 10f;
        /// <summary>
        /// Review fix (gas burn rate): seconds of cooking one gas can gives an SC gas stove, on the stove's own clock (the one its
        /// craft times run on; vanilla's gas can: FuelValue 2, a wood 50). Every item on the stove's StoveFuel list burns this long;
        /// 0: the item's vanilla FuelValue. Campfires, forges, generators and vehicles are not touched.
        /// </summary>
        public static int StoveGasSecondsPerCan = 10;

        /// <summary>Vanilla stoves, gas ranges and wall ovens get "Repair into a working stove" on their hold-E radial (decision 68).</summary>
        public static bool StoveRepair = true;
        /// <summary>What the repair takes from the player's inventory (item:count,...): half the stove helper's recipe.</summary>
        public static string StoveRepairCost = DefaultStoveRepairCost;
        public const string DefaultStoveRepairCost = "resourceForgedIron:5,resourceMechanicalParts:2,resourceElectricParts:2,resourceMetalPipe:1";
        /// <summary>Which vanilla block becomes which SC stove (vanilla:sc,...; exact names). A block not listed has no command.</summary>
        public static readonly Dictionary<string, string> StoveRepairMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public const string DefaultStoveRepairMap =
            "cntgasRangeWhite:scStoveGasWhite,cntgasRangeGrey:scStoveGasGray,cntgasRangeBlack:scStoveGasBlack,"
            + "cntStoveOldVer1Closed:scStoveElectricRetro,cntStoveOldVer1Closed_Player:scStoveElectricRetro,cntStoveOldVer2Open:scStoveElectricRetro,"
            + "cntStoveModernVer1Closed:scStoveElectricModern,cntStoveModernVer1Closed_Player:scStoveElectricModern,cntStoveModernVer2Open:scStoveElectricModern,"
            + "cntwallOvenFullWhite:scWallOvenWhite,cntwallOvenFullWhite_Player:scWallOvenWhite,cntwallOvenEmptyWhite:scWallOvenWhite,"
            + "cntwallOvenFullGrey:scWallOvenGray,cntwallOvenFullGrey_Player:scWallOvenGray,cntwallOvenEmptyGrey:scWallOvenGray,"
            + "cntwallOvenFullBlack:scWallOvenBlack,cntwallOvenFullBlack_Player:scWallOvenBlack,cntwallOvenEmptyBlack:scWallOvenBlack";
        /// <summary>A loot stove nobody has searched yet must be searched first (its loot is not rolled until then; false: it can be repaired unseen).</summary>
        public static bool StoveRepairNeedsSearch = true;

        /// <summary>Vanilla fridges hum only while a powered appliance plug touches them (false: vanilla's hum everywhere).</summary>
        public static bool FridgeHumNeedsPower = true;
        /// <summary>The fridges whose hum follows power (prefixes).</summary>
        public static readonly List<string> FridgeHumBlocks = new List<string>();
        public const string DefaultFridgeHumBlocks = "cntRetroFridge,cntFridgeStainlessSteel";

        private static void ResetKitchen()
        {
            KitchenStoveBlocks.Clear();
            KitchenStoveBlocks.AddRange(SplitList(DefaultKitchenStoveBlocks));
            KitchenFridgeBlocks.Clear();
            KitchenFridgeBlocks.AddRange(SplitList(DefaultKitchenFridgeBlocks));
            KitchenFridgeBlocksExclude.Clear();
            KitchenFridgeBlocksExclude.AddRange(SplitList(DefaultKitchenFridgeBlocksExclude));
            KitchenRadius = 5;
            KitchenLevelStoves = new[] { 1, 2, 3 };
            KitchenFridgeFromLevel = 2;
            KitchenSpeed = new[] { 10, 20, 30 };
            CookSpeedPerLevel = 2f;
            CookSpeedMaxCut = 90;
            KitchenKit2 = DefaultKitchenKit2;
            KitchenKit3 = DefaultKitchenKit3;
            StoveGasOutWhenDone = true;
            StoveGasOutSeconds = 10f;
            StoveGasSecondsPerCan = 10;
            StoveRepair = true;
            StoveRepairCost = DefaultStoveRepairCost;
            StoveRepairMap.Clear();
            ParseRepairMap(DefaultStoveRepairMap, StoveRepairMap, null);
            StoveRepairNeedsSearch = true;
            FridgeHumNeedsPower = true;
            FridgeHumBlocks.Clear();
            FridgeHumBlocks.AddRange(SplitList(DefaultFridgeHumBlocks));
        }

        private static void ParseKitchen(DynamicProperties p)
        {
            ParseList(p, "KitchenStoveBlocks", KitchenStoveBlocks);
            ParseList(p, "KitchenFridgeBlocks", KitchenFridgeBlocks);
            ParseList(p, "KitchenFridgeBlocksExclude", KitchenFridgeBlocksExclude);
            ParseInt(p, "KitchenRadius", ref KitchenRadius, 0, 32);
            ParseInts(p, "KitchenLevelStoves", ref KitchenLevelStoves, 1, 32, 3, 3, true);
            ParseInt(p, "KitchenFridgeFromLevel", ref KitchenFridgeFromLevel, 0, 3);
            ParseInts(p, "KitchenSpeed", ref KitchenSpeed, 0, 90, 3, 3, false);
            ParseFloat(p, "CookSpeedPerLevel", ref CookSpeedPerLevel, 0f, 20f);
            ParseInt(p, "CookSpeedMaxCut", ref CookSpeedMaxCut, 0, 95);
            ParseKit(p, "KitchenKit2", ref KitchenKit2);
            ParseKit(p, "KitchenKit3", ref KitchenKit3);
            ParseBoolKey(p, "StoveGasOutWhenDone", ref StoveGasOutWhenDone);
            ParseFloat(p, "StoveGasOutSeconds", ref StoveGasOutSeconds, 0f, 600f);
            ParseInt(p, "StoveGasSecondsPerCan", ref StoveGasSecondsPerCan, 0, 3600);
            ParseBoolKey(p, "StoveRepair", ref StoveRepair);
            ParseKit(p, "StoveRepairCost", ref StoveRepairCost);
            string raw;
            if (p.Values.TryGetValue("StoveRepairMap", out raw))
            {
                var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                ParseRepairMap(raw, map, "StoveRepairMap");
                StoveRepairMap.Clear();
                foreach (KeyValuePair<string, string> kv in map) StoveRepairMap[kv.Key] = kv.Value;
            }
            ParseBoolKey(p, "StoveRepairNeedsSearch", ref StoveRepairNeedsSearch);
            ParseBoolKey(p, "FridgeHumNeedsPower", ref FridgeHumNeedsPower);
            ParseList(p, "FridgeHumBlocks", FridgeHumBlocks);
        }

        /// <summary>
        /// StoveRepairMap's text: vanilla:sc pairs split by ','. An entry it cannot read is left out (with one warning when key is
        /// given); whether the blocks exist is checked when the command is built (the block list loads after the settings).
        /// </summary>
        public static void ParseRepairMap(string raw, Dictionary<string, string> into, string key)
        {
            int bad = 0;
            foreach (string part in (raw ?? "").Split(','))
            {
                string e = part.Trim();
                if (e.Length == 0 || string.Equals(e, "none", StringComparison.OrdinalIgnoreCase)) continue;
                string[] f = e.Split(':');
                if (f.Length != 2 || f[0].Trim().Length == 0 || f[1].Trim().Length == 0) { bad++; continue; }
                into[f[0].Trim()] = f[1].Trim();
            }
            if (bad > 0 && key != null) ScLog.Warn("config " + key + "=" + raw + ": " + bad + " entry(ies) are not vanilla:sc - left out");
        }

        /// <summary>Round KS1: the config log line.</summary>
        private static string KitchenLine()
        {
            Func<int[], string> j = a => string.Join("/", Array.ConvertAll(a, x => x.ToString(CultureInfo.InvariantCulture)));
            return KitchenStoveBlocks.Count + " stove prefix(es), " + KitchenFridgeBlocks.Count + " fridge prefix(es) (" + KitchenFridgeBlocksExclude.Count + " excluded), radius "
                   + KitchenRadius + ", levels at " + j(KitchenLevelStoves) + " working stoves" + (KitchenFridgeFromLevel > 0 ? " and a powered fridge from level " + KitchenFridgeFromLevel : "")
                   + ", " + j(KitchenSpeed) + "% faster at its stoves, a cook " + F2(CookSpeedPerLevel) + "% a Cooking level (at most " + CookSpeedMaxCut + "% together)"
                   + ", kits: level 2 " + (KitchenKit2.Length > 0 ? KitchenKit2 : "none") + ", level 3 " + (KitchenKit3.Length > 0 ? KitchenKit3 : "none")
                   + "; gas stoves " + (StoveGasOutWhenDone ? "go out " + F2(StoveGasOutSeconds) + " s after the last item" : "burn until turned off")
                   + ", a can burns " + (StoveGasSecondsPerCan > 0 ? StoveGasSecondsPerCan + " s" : "its FuelValue")
                   + "; repair " + (StoveRepair ? "on (" + StoveRepairMap.Count + " vanilla block(s), cost " + (StoveRepairCost.Length > 0 ? StoveRepairCost : "nothing")
                                                  + (StoveRepairNeedsSearch ? ", loot searched first" : "") + ")" : "off")
                   + "; fridge hum " + (FridgeHumNeedsPower ? "only with a powered plug (" + FridgeHumBlocks.Count + " prefix(es))" : "vanilla");
        }
    }
}
