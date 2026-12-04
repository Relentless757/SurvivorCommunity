using System;
using System.Collections.Generic;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round m1f (2026-11-17, ROADMAP.md section 3 items 4 and 5): the config keys of base defense BD1 - Lights out
    /// (ScLightsOut), Watch fatigue (ScWatchFatigue) and Salvage (ScSalvage). Kept apart from ScConfig.cs's long lists, as
    /// ScConfigTeam. Config/blocks.xml, block ConfigSurvivorCommunity, right after the watch post keys; each key is commented
    /// there. The Facilities tab itself has no keys.
    /// </summary>
    public static partial class ScConfig
    {
        /// <summary>The Defense entry offers Lights out (false: not offered; one already ordered still ends at dawn).</summary>
        public static bool LightsOut = true;
        /// <summary>During Lights out the people's part of the base's noise is multiplied by this (0.5: halved).</summary>
        public static float LightsOutPeopleNoise = 0.5f;
        /// <summary>Lights out switches the running generators inside the home zone off until dawn (false: the people's part only).</summary>
        public static bool LightsOutGenerators = true;
        /// <summary>Lights out can be ordered from this many game hours before dusk until dawn (24: at any time).</summary>
        public static float LightsOutBeforeDuskHours = 2f;

        /// <summary>A long watch costs a little mood (false: no watch term in the mood).</summary>
        public static bool WatchFatigue = true;
        /// <summary>A guard is tired once on watch this many game hours, and stays tired through the rest after a full shift.</summary>
        public static float WatchFatigueHours = 8f;
        /// <summary>The mood a tired guard loses.</summary>
        public static int WatchFatigueMood = 5;
        /// <summary>Traits that like a night watch: on watch while it is dark they gain WatchNightMood and are never tired (Insomniac).</summary>
        public static readonly List<string> WatchNightTraits = new List<string>();
        public const string DefaultWatchNightTraits = "Insomniac";
        /// <summary>The mood a night person gains on a night watch.</summary>
        public static int WatchNightMood = 3;

        /// <summary>After a held attack the corpse pile yields 1 material per this many kills (0: no salvage).</summary>
        public static int SalvageKillsPerMaterial = 5;

        // ---- round FA1 (2026-12-01): the new facilities - the Lounge and the Latrine (ScFacilityKinds, ScLounge, ScLatrine) ----

        /// <summary>Materials for each facility level above the free level 1 (levels 2 and 3: 6 and 12). Its length + 1 is the top level.</summary>
        public static int[] FacilityLevelCost = { 6, 12 };
        /// <summary>A site's height: pieces count within this many blocks up or down of the anchor (2: one floor).</summary>
        public static int FacilitySpan = 2;
        /// <summary>The positive morale of Facilities, the Lounge and the Latrines together is at most this (0: no cap). Negatives are never capped.</summary>
        public static int FacilityMoraleCap = 20;
        /// <summary>Standing in a facility's room shows its checklist panel at the HUD's right side (XUiC_ScFacilityHud; false: never).</summary>
        public static bool FacilityHud = true;
        /// <summary>Round BX1: an area set by hand (the editor) is at most this many blocks across, each horizontal way.</summary>
        public static int FacilityAreaMaxSide = 32;
        /// <summary>Round BX1: an area set by hand is at most this many blocks tall (12: three stories).</summary>
        public static int FacilityAreaMaxHeight = 12;

        /// <summary>The Lounge's seats: block name prefixes (placement helpers never count), minus LoungeBlocksExclude.</summary>
        public static readonly List<string> LoungeBlocks = new List<string>();
        public const string DefaultLoungeBlocks = "couch,sectionalLeatherCouchSofa,sectionalPlaidCouchSofa,sectionalLeatherChair,sectionalPlaidChair,oldChair1,officeChair01,barStool,chairWood01,parkBench,churchPew,chairCamping,chairFoldingMetalUnfolded";
        public static readonly List<string> LoungeBlocksExclude = new List<string>();
        public const string DefaultLoungeBlocksExclude = "oldChair1Broken,churchPewPile";
        /// <summary>The Lounge's powered TVs (prefixes): they count only while powered and switched on (meta bit 2, vanilla's PoweredLight).</summary>
        public static readonly List<string> LoungeTvBlocks = new List<string>();
        public const string DefaultLoungeTvBlocks = "scTv";
        /// <summary>The Lounge's site: pieces within this many blocks of a seat, sideways (a square).</summary>
        public static int LoungeRadius = 6;
        /// <summary>Pieces in the Lounge's site for levels 1, 2 and 3.</summary>
        public static int[] LoungeLevelPieces = { 2, 4, 8 };
        /// <summary>The Lounge's morale at levels 1, 2 and 3 (before the entertainer's multiplier).</summary>
        public static int[] LoungeMorale = { 2, 4, 6 };
        /// <summary>
        /// What buying Lounge level 2 / 3 gives the player who pressed Upgrade (user decision 2026-12-01): the seats that level adds,
        /// as item:count,item:count - variant helpers, so the player picks the style. "": nothing.
        /// </summary>
        public static string LoungeKit2 = DefaultLoungeKit2, LoungeKit3 = DefaultLoungeKit3;
        public const string DefaultLoungeKit2 = "couchUglySingleBlockVariantHelper:2";
        public const string DefaultLoungeKit3 = "sectionalLeatherCouchSofaBlockVariantHelper:4";
        /// <summary>The Lounge's morale is multiplied by 1 + this per star of the best entertainer at home (rounded).</summary>
        public static float EntertainmentLoungePerStar = 0.1f;

        /// <summary>The Latrine's latrines: block name prefixes (helpers never count), minus LatrineBlocksExclude. Toilets can be added once a water system exists.</summary>
        public static readonly List<string> LatrineBlocks = new List<string>();
        public const string DefaultLatrineBlocks = "portaPotty";
        public static readonly List<string> LatrineBlocksExclude = new List<string>();
        public const string DefaultLatrineBlocksExclude = "portaPottyBack,portaPottyTopSides,portaPottyDoor,portaPottyDamaged";
        /// <summary>One latrine is needed per this many members, rounded up, ...</summary>
        public static int LatrineMembersPer = 6;
        /// <summary>... once the community has this many members (fewer: none needed).</summary>
        public static int LatrineFromMembers = 4;
        /// <summary>Morale with enough latrines, and lost per latrine short.</summary>
        public static int LatrineMorale = 2;
        public static int LatrineShortMorale = 2;
        /// <summary>The latrines are dirty (count as missing) once not cleaned for this many days (0: never dirty).</summary>
        public static int LatrineDirtyDays = 3;
        /// <summary>Clean the latrines: this much Water per latrine.</summary>
        public static int LatrineCleanWater = 1;
        /// <summary>Round LT1: a member assigned to clean them works this many real minutes (1-60).</summary>
        public static int LatrineCleanMinutes = 5;
        /// <summary>Dig a pit latrine: Materials for one, and how many the base can have.</summary>
        public static int LatrinePitMaterials = 2;
        public static int LatrinePitsMax = 1;

        private static void ResetFacilities()
        {
            LightsOut = true;
            LightsOutPeopleNoise = 0.5f;
            LightsOutGenerators = true;
            LightsOutBeforeDuskHours = 2f;
            WatchFatigue = true;
            WatchFatigueHours = 8f;
            WatchFatigueMood = 5;
            WatchNightTraits.Clear();
            WatchNightTraits.AddRange(SplitList(DefaultWatchNightTraits));
            WatchNightMood = 3;
            SalvageKillsPerMaterial = 5;
            // round FA1
            FacilityLevelCost = new[] { 6, 12 };
            FacilitySpan = 2;
            FacilityMoraleCap = 20;
            FacilityHud = true;
            FacilityAreaMaxSide = 32;     // round BX1
            FacilityAreaMaxHeight = 12;
            LoungeBlocks.Clear();
            LoungeBlocks.AddRange(SplitList(DefaultLoungeBlocks));
            LoungeBlocksExclude.Clear();
            LoungeBlocksExclude.AddRange(SplitList(DefaultLoungeBlocksExclude));
            LoungeTvBlocks.Clear();
            LoungeTvBlocks.AddRange(SplitList(DefaultLoungeTvBlocks));
            LoungeRadius = 6;
            LoungeLevelPieces = new[] { 2, 4, 8 };
            LoungeMorale = new[] { 2, 4, 6 };
            LoungeKit2 = DefaultLoungeKit2;
            LoungeKit3 = DefaultLoungeKit3;
            EntertainmentLoungePerStar = 0.1f;
            LatrineBlocks.Clear();
            LatrineBlocks.AddRange(SplitList(DefaultLatrineBlocks));
            LatrineBlocksExclude.Clear();
            LatrineBlocksExclude.AddRange(SplitList(DefaultLatrineBlocksExclude));
            LatrineMembersPer = 6;
            LatrineFromMembers = 4;
            LatrineMorale = 2;
            LatrineShortMorale = 2;
            LatrineDirtyDays = 3;
            LatrineCleanWater = 1;
            LatrineCleanMinutes = 5;
            LatrinePitMaterials = 2;
            LatrinePitsMax = 1;
        }

        private static void ParseFacilities(DynamicProperties p)
        {
            ParseBoolKey(p, "LightsOut", ref LightsOut);
            ParseFloat(p, "LightsOutPeopleNoise", ref LightsOutPeopleNoise, 0f, 1f);
            ParseBoolKey(p, "LightsOutGenerators", ref LightsOutGenerators);
            ParseFloat(p, "LightsOutBeforeDuskHours", ref LightsOutBeforeDuskHours, 0f, 24f);
            ParseBoolKey(p, "WatchFatigue", ref WatchFatigue);
            ParseFloat(p, "WatchFatigueHours", ref WatchFatigueHours, 0.5f, 48f);
            ParseInt(p, "WatchFatigueMood", ref WatchFatigueMood, 0, 50);
            ParseList(p, "WatchNightTraits", WatchNightTraits);   // no NightOwl: its night watch is round m1t's nightwatch=6, its fatigue exemption ScTraitEffects.LikesNightWatch at the merge
            ParseInt(p, "WatchNightMood", ref WatchNightMood, 0, 50);
            ParseInt(p, "SalvageKillsPerMaterial", ref SalvageKillsPerMaterial, 0, 1000);
            // round FA1
            ParseInts(p, "FacilityLevelCost", ref FacilityLevelCost, 0, 1000, 1, 2, false);
            ParseInt(p, "FacilitySpan", ref FacilitySpan, 0, 16);
            ParseInt(p, "FacilityMoraleCap", ref FacilityMoraleCap, 0, 100);
            ParseBoolKey(p, "FacilityHud", ref FacilityHud);
            ParseInt(p, "FacilityAreaMaxSide", ref FacilityAreaMaxSide, 1, 64);       // round BX1
            ParseInt(p, "FacilityAreaMaxHeight", ref FacilityAreaMaxHeight, 1, 32);
            ParseList(p, "LoungeBlocks", LoungeBlocks);
            ParseList(p, "LoungeBlocksExclude", LoungeBlocksExclude);
            ParseList(p, "LoungeTvBlocks", LoungeTvBlocks);
            ParseInt(p, "LoungeRadius", ref LoungeRadius, 0, 32);
            ParseInts(p, "LoungeLevelPieces", ref LoungeLevelPieces, 1, 64, 3, 3, true);
            ParseInts(p, "LoungeMorale", ref LoungeMorale, 0, 50, 3, 3, false);
            ParseKit(p, "LoungeKit2", ref LoungeKit2);
            ParseKit(p, "LoungeKit3", ref LoungeKit3);
            ParseFloat(p, "EntertainmentLoungePerStar", ref EntertainmentLoungePerStar, 0f, 1f);
            ParseList(p, "LatrineBlocks", LatrineBlocks);
            ParseList(p, "LatrineBlocksExclude", LatrineBlocksExclude);
            ParseInt(p, "LatrineMembersPer", ref LatrineMembersPer, 1, 100);
            ParseInt(p, "LatrineFromMembers", ref LatrineFromMembers, 0, 100);
            ParseInt(p, "LatrineMorale", ref LatrineMorale, 0, 50);
            ParseInt(p, "LatrineShortMorale", ref LatrineShortMorale, 0, 50);
            ParseInt(p, "LatrineDirtyDays", ref LatrineDirtyDays, 0, 100);
            ParseInt(p, "LatrineCleanWater", ref LatrineCleanWater, 0, 100);
            ParseInt(p, "LatrineCleanMinutes", ref LatrineCleanMinutes, 1, 60);       // round LT1
            ParseInt(p, "LatrinePitMaterials", ref LatrinePitMaterials, 0, 1000);
            ParseInt(p, "LatrinePitsMax", ref LatrinePitsMax, 0, 10);
        }

        /// <summary>
        /// Round FA1: a comma list of whole numbers ("6,12"), from min to max each, minCount..maxCount of them, rising when rising is
        /// set. Anything unreadable keeps the whole list as it was, with one warning.
        /// </summary>
        private static void ParseInts(DynamicProperties p, string key, ref int[] v, int min, int max, int minCount, int maxCount, bool rising)
        {
            string raw;
            if (!p.Values.TryGetValue(key, out raw)) return;
            var list = new List<int>();
            foreach (string part in SplitList(raw ?? ""))
            {
                int n;
                if (!int.TryParse(part, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out n) || n < min || n > max
                    || (rising && list.Count > 0 && n <= list[list.Count - 1]))
                {
                    ScLog.Warn("config " + key + "=" + raw + ": '" + part + "' is not a whole number " + min + ".." + max + (rising ? " above the one before" : "")
                               + " - keeping " + string.Join(",", Array.ConvertAll(v, x => x.ToString(System.Globalization.CultureInfo.InvariantCulture))));
                    return;
                }
                list.Add(n);
            }
            if (list.Count < minCount || list.Count > maxCount)
            {
                ScLog.Warn("config " + key + "=" + raw + ": needs " + (minCount == maxCount ? minCount.ToString() : minCount + " to " + maxCount) + " numbers - keeping "
                           + string.Join(",", Array.ConvertAll(v, x => x.ToString(System.Globalization.CultureInfo.InvariantCulture))));
                return;
            }
            v = list.ToArray();
        }

        /// <summary>
        /// Round FA1: a facility level's kit (item:count,item:count; "" or "none": nothing). An entry it cannot read is left out, and a count
        /// above 99 is kept as 99, each with a warning; whether the items exist is checked when the kit is given (the item list loads
        /// after the settings).
        /// </summary>
        private static void ParseKit(DynamicProperties p, string key, ref string v)
        {
            string raw;
            if (!p.Values.TryGetValue(key, out raw)) return;
            raw = (raw ?? "").Trim();
            if (raw.Length == 0 || string.Equals(raw, "none", StringComparison.OrdinalIgnoreCase)) { v = ""; return; }
            var ok = ScFacilityKinds.ParseKit(raw);
            int entries = 0;
            foreach (string part in raw.Split(',')) if (part.Trim().Length > 0) entries++;
            if (ok.Count < entries) ScLog.Warn("config " + key + "=" + raw + ": " + (entries - ok.Count) + " entry(ies) are not item or item:count (a count of 1 or more) - left out");
            // part 3 (review fix 7): a count above 99 is kept as 99, not left out - say so
            int over = 0;
            foreach (string part in raw.Split(','))
            {
                string[] f = part.Trim().Split(':');
                int n;
                if (f.Length == 2 && f[0].Trim().Length > 0 && int.TryParse(f[1].Trim(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out n) && n > 99) over++;
            }
            if (over > 0) ScLog.Warn("config " + key + "=" + raw + ": " + over + " count(s) above 99 - 99 given");
            var parts = new List<string>();
            foreach (KeyValuePair<string, int> e in ok) parts.Add(e.Key + ":" + e.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
            v = string.Join(",", parts.ToArray());
        }

        /// <summary>Round FA1: the config log line for the Lounge and the Latrine.</summary>
        private static string NewFacilitiesLine()
        {
            Func<int[], string> j = a => string.Join("/", Array.ConvertAll(a, x => x.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            return "levels 2-" + (FacilityLevelCost.Length + 1) + " for " + j(FacilityLevelCost) + " materials; sites " + FacilitySpan + " up or down; positive morale of facilities, lounge and latrines "
                   + (FacilityMoraleCap > 0 ? "at most +" + FacilityMoraleCap : "not capped") + "; checklist HUD " + (FacilityHud ? "on" : "off") + "; areas set by hand at most " + FacilityAreaMaxSide + " across, " + FacilityAreaMaxHeight + " tall"
                   + "; lounge: " + LoungeBlocks.Count + " seat prefix(es) (" + LoungeBlocksExclude.Count + " excluded), " + LoungeTvBlocks.Count + " powered TV prefix(es), radius "
                   + LoungeRadius + ", levels at " + j(LoungeLevelPieces) + " pieces, morale +" + j(LoungeMorale) + " x(1 + " + F2(EntertainmentLoungePerStar) + " per entertainer star), kits: level 2 " + (LoungeKit2.Length > 0 ? LoungeKit2 : "none") + ", level 3 " + (LoungeKit3.Length > 0 ? LoungeKit3 : "none")
                   + "; latrine: " + LatrineBlocks.Count + " prefix(es) (" + LatrineBlocksExclude.Count + " excluded), 1 per " + LatrineMembersPer + " members from " + LatrineFromMembers
                   + ", +" + LatrineMorale + " / -" + LatrineShortMorale + " per one short, dirty after " + (LatrineDirtyDays > 0 ? LatrineDirtyDays + " day(s)" : "never")
                   + ", cleaning " + LatrineCleanWater + " water each by a member in " + LatrineCleanMinutes + " real minute(s), pit " + LatrinePitMaterials + " materials (at most " + LatrinePitsMax + ")";
        }

        /// <summary>The config log line.</summary>
        private static string FacilitiesLine()
        {
            return "lights out " + (LightsOut ? "offered from " + F2(LightsOutBeforeDuskHours) + " h before dusk, people's noise x" + F2(LightsOutPeopleNoise)
                                               + (LightsOutGenerators ? ", the zone's generators off until dawn" : ", generators left on") : "off")
                   + "; watch fatigue " + (WatchFatigue ? "-" + WatchFatigueMood + " mood after " + F2(WatchFatigueHours) + " h on watch and through the rest, +"
                                                         + WatchNightMood + " on a night watch for " + (WatchNightTraits.Count > 0 ? string.Join("/", WatchNightTraits.ToArray()) : "nobody") : "off")
                   + "; salvage " + (SalvageKillsPerMaterial > 0 ? "1 material per " + SalvageKillsPerMaterial + " kills of a held attack" : "off");
        }
    }
}
