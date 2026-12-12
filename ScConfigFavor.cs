using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FV3 (2026-12-11, research favors_v2 DESIGN.md sections 2.7, 3 A-C and 6): the config keys of the favors after the yes -
    /// which kind she asks by her tier (D25), the building's tiers (D27) and how far the pick may look, the Bond of a clear done
    /// together (D30) and the skill asks' items by specialty (D32). Kept apart from ScConfig.cs's long lists, as ScConfigVisit.
    /// Config/blocks.xml, block ConfigSurvivorCommunity, after the home visit's keys; each key is commented there. ScFavorRoll
    /// reads them.
    /// </summary>
    public static partial class ScConfig
    {
        /// <summary>
        /// Round FV3 (D25): FavorKindWeights' default - every kind's weight by tier (rounds FV4-FV6 built the last
        /// four).
        /// </summary>
        public const string FavorKindWeightsDefault = "1:clear=35,supplies=25,keepsake=20,raiders=10,partner=5,debt=5"
                                                      + "|2:clear=30,skill=25,keepsake=15,raiders=15,partner=10,debt=5"
                                                      + "|3:clear=30,skill=25,keepsake=15,raiders=15,partner=10,debt=5";
        /// <summary>Round FV3 (D25): each tier's (1 to 3) kind weights, kind name (ScFavorRoll.KindNames) to weight.</summary>
        public static readonly Dictionary<string, int>[] FavorKindWeights =
        {
            new Dictionary<string, int>(StringComparer.Ordinal), new Dictionary<string, int>(StringComparer.Ordinal),
            new Dictionary<string, int>(StringComparer.Ordinal)
        };
        /// <summary>
        /// Round FV3 (D27): the building tiers (prefab DifficultyTier) a tier 1, 2, 3 survivor sends you to clear.
        /// </summary>
        public static readonly int[] FavorPoiTierMin = { 1, 3, 4 };
        public static readonly int[] FavorPoiTierMax = { 2, 4, 5 };
        /// <summary>
        /// Round FV3 (D27): the pick looks within PoiFavourRange, then twice that, then this far of the home (meters).
        /// </summary>
        public static int PoiFavorMaxRange = 1000;
        /// <summary>Round FV3 (D30): her Bond when she joins after a clear done with her at your side.</summary>
        public static int EscortBondBonus = 4;
        /// <summary>
        /// Round FV4 (3E, D26): a debt is owed to a known enclave that is not hostile within this many meters of your
        /// home (ScFavorDebt).
        /// </summary>
        public static int DebtEnclaveRange = 3000;
        /// <summary>
        /// Round FV4 (3D): the keepsakes she may have left behind (item names, one rolled per keepsake favor - one no
        /// other open keepsake of the community holds first). Config/items.xml's thirteen scKeepsake* items; a name
        /// the game lacks is skipped.
        /// </summary>
        public static readonly List<string> KeepsakeItems = new List<string>();
        private const string KeepsakeItemsDefault = "scKeepsakePhoto,scKeepsakeRing,scKeepsakeDogTags,scKeepsakeDrawing,"
                                                    + "scKeepsakeWatch,scKeepsakeWristwatch,scKeepsakeLocket,scKeepsakeTeddyBear,"
                                                    + "scKeepsakeHarmonica,scKeepsakeLetters,scKeepsakeRosary,scKeepsakeBabyShoe,"
                                                    + "scKeepsakeLighter";
        /// <summary>
        /// Round FV3 (D32): a skill ask's possible items by her specialty, in the table's order (vanilla item names and counts). A T2
        /// survivor asks two of them, a T3 three, picked at random among those the game has (ItemClass.GetItemClass at the roll).
        /// </summary>
        public static readonly Dictionary<Specialty, List<KeyValuePair<string, int>>> SkillFavors = new Dictionary<Specialty, List<KeyValuePair<string, int>>>();

        /// <summary>
        /// Round FV3: SkillFavors' default rows (each name checked against the 3.5 game's items, item modifiers and blocks).
        /// </summary>
        private static readonly string[][] SkillFavorsDefault =
        {
            new[] { "Medicine", "drugAntibiotics:2,medicalFirstAidKit:2,medicalSplint:2,drugPainkillers:3,medicalBloodBag:2" },
            new[] { "Cooking", "toolCookingPot:1,toolCookingGrill:1,resourceAnimalFat:6,foodHoney:3,drinkJarEmpty:5" },
            new[] { "Mechanics", "smallEngine:1,carBattery:1,resourceMechanicalParts:10,resourceElectricParts:8,resourceHeadlight:1" },
            new[] { "Gardening", "plantedCorn1:5,plantedPotato1:5,plantedBlueberry1:5,plantedPumpkin1:4,plantedMushroom1:4" },
            new[] { "Chemistry", "toolBeaker:1,resourceAcid:2,resourcePotassiumNitratePowder:20,resourceCoal:20" },
            new[] { "Craftsmanship", "toolAnvil:1,toolBellows:1,toolForgeCrucible:1,resourceRepairKit:3" },
            new[] { "Construction", "meleeToolRepairT1ClawHammer:1,resourceNail:40,resourceConcreteMix:20,resourceForgedIron:20" },
            new[] { "Logistics", "resourceDuctTape:4,resourceGlue:4,resourcePaper:20,resourceCloth:20" },
            new[] { "Bartering", "resourceSilverNugget:5,resourceGoldNugget:3,resourceRawDiamond:1,casinoCoin:200" },
            new[] { "Recon", "modGunScopeMedium:1,resourceScopeLens:2,meleeToolFlashlight02:1,drinkJarCoffee:3" },
            new[] { "Fitness", "drugVitamins:2,drugSteroids:1,drinkJarPureMineralWater:4,foodBaconAndEggs:2" },
            new[] { "FirearmsInstructor", "resourceGunPowder:30,resourceBulletCasing:30,resourceBulletTip:30,gunHandgunT1PistolParts:3" },
            new[] { "Entertainment", "drinkJarBeer:3,drinkJarGrandpasMoonshine:2,candle:3,drinkCanMegaCrush:2" }
        };

        private static void ResetFavor()
        {
            for (int i = 0; i < FavorKindWeights.Length; i++) FavorKindWeights[i].Clear();
            ParseKindWeights(FavorKindWeightsDefault, false);
            FavorPoiTierMin[0] = 1; FavorPoiTierMax[0] = 2;
            FavorPoiTierMin[1] = 3; FavorPoiTierMax[1] = 4;
            FavorPoiTierMin[2] = 4; FavorPoiTierMax[2] = 5;
            PoiFavorMaxRange = 1000;
            EscortBondBonus = 4;
            DebtEnclaveRange = 3000;                                     // round FV4
            KeepsakeItems.Clear();
            ParseKeepsakeItems(KeepsakeItemsDefault);
            SkillFavors.Clear();
            foreach (string[] row in SkillFavorsDefault) ParseSkillRow(row[0], row[1]);
            ResetRaiders();                     // round FV5 (ScFavorRaiders.cs)
            ScFavorRoll.Reset();                // this session's counters
            ScFavorKeepsake.Reset();            // round FV4: this session's boxes, markers and counters
            ScFavorDebt.Reset();
            ScFavorPartner.Reset();             // round FV6: this session's partner timers, markers and counters
        }

        private static void ParseFavor(DynamicProperties p)
        {
            ParseInt(p, "PoiFavorMaxRange", ref PoiFavorMaxRange, 20, 4000);
            ParseInt(p, "EscortBondBonus", ref EscortBondBonus, -100, 100);
            ParseInt(p, "DebtEnclaveRange", ref DebtEnclaveRange, 100, 20000);      // round FV4
            string v;
            if (p.Values.TryGetValue("KeepsakeItems", out v) && !string.IsNullOrEmpty(v))
            {
                KeepsakeItems.Clear();
                ParseKeepsakeItems(v);
            }
            if (p.Values.TryGetValue("FavorKindWeights", out v) && !string.IsNullOrEmpty(v)) ParseKindWeights(v, true);
            if (p.Values.TryGetValue("FavorPoiTiers", out v) && !string.IsNullOrEmpty(v)) ParsePoiTiers(v);
            ParseRaiders(p);                    // round FV5 (ScFavorRaiders.cs): RaiderTroubleSize
            DynamicProperties skills;
            if (p.Classes != null && p.Classes.TryGetValue("SkillFavors", out skills) && skills != null)
            {
                // the block's table replaces the defaults whole: a specialty left out has no row (her ask is the supplies one)
                SkillFavors.Clear();
                foreach (var kv in skills.Values) ParseSkillRow(kv.Key, kv.Value);
            }
        }

        /// <summary>
        /// FavorKindWeights: "tier:kind=weight,kind=weight" split by '|'. A tier given replaces that tier's weights whole; a tier left
        /// out keeps its own. An unknown kind is warned (and kept out).
        /// </summary>
        private static void ParseKindWeights(string s, bool warn)
        {
            foreach (string part in s.Split('|'))
            {
                string t = part.Trim();
                if (t.Length == 0) continue;
                int colon = t.IndexOf(':');
                int tier;
                if (colon <= 0 || !int.TryParse(t.Substring(0, colon).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out tier) || tier < 1 || tier > 3)
                {
                    if (warn) ScLog.Warn("config FavorKindWeights: cannot parse '" + t + "' (tier:kind=weight,..., tier 1 to 3)");
                    continue;
                }
                var into = FavorKindWeights[tier - 1];
                into.Clear();
                foreach (string pair in t.Substring(colon + 1).Split(','))
                {
                    string[] kv = pair.Split('=');
                    int w;
                    string kind = kv.Length == 2 ? kv[0].Trim().ToLowerInvariant() : "";
                    if (kv.Length == 2 && Array.IndexOf(ScFavorRoll.KindNames, kind) >= 0
                        && int.TryParse(kv[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out w))
                        into[kind] = Math.Max(0, w);
                    else if (warn && pair.Trim().Length > 0)
                        ScLog.Warn("config FavorKindWeights: cannot parse '" + pair + "' in tier " + tier + " (kinds: " + string.Join(", ", ScFavorRoll.KindNames) + ")");
                }
            }
        }

        /// <summary>FavorPoiTiers: "tier:min-max" split by '|' (1:1-2|2:3-4|3:4-5); a tier left out keeps its range.</summary>
        private static void ParsePoiTiers(string s)
        {
            foreach (string part in s.Split('|'))
            {
                string[] kv = part.Split(':');
                string[] mm = kv.Length == 2 ? kv[1].Split('-') : new string[0];
                int tier, min, max;
                if (kv.Length == 2 && int.TryParse(kv[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out tier) && tier >= 1 && tier <= 3
                    && mm.Length >= 1 && int.TryParse(mm[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out min)
                    && int.TryParse((mm.Length >= 2 ? mm[1] : mm[0]).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out max))
                {
                    FavorPoiTierMin[tier - 1] = Math.Max(0, Math.Min(min, max));
                    FavorPoiTierMax[tier - 1] = Math.Max(min, max);
                }
                else if (part.Trim().Length > 0) ScLog.Warn("config FavorPoiTiers: cannot parse '" + part + "' (tier:min-max, tier 1 to 3)");
            }
        }

        /// <summary>
        /// One SkillFavors row: the specialty's name, then "item:count,item:count" (a count left out is 1). The FV3
        /// review's N7: an item named twice is one entry, its counts summed (a pick of two could otherwise ask one item
        /// twice).
        /// </summary>
        private static void ParseSkillRow(string spec, string items)
        {
            Specialty sp;
            if (!ScNames.TrySpecialty(spec, out sp) || sp == Specialty.None)
            {
                ScLog.Warn("config SkillFavors: '" + spec + "' is no specialty (" + string.Join(", ", Enum.GetNames(typeof(Specialty))) + ")");
                return;
            }
            var row = new List<KeyValuePair<string, int>>();
            foreach (string part in (items ?? "").Split(','))
            {
                string t = part.Trim();
                if (t.Length == 0) continue;
                string[] kv = t.Split(':');
                int n = 1;
                if (kv[0].Trim().Length == 0 || (kv.Length >= 2 && !int.TryParse(kv[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out n)))
                {
                    ScLog.Warn("config SkillFavors " + sp + ": cannot parse '" + t + "' (item:count)");
                    continue;
                }
                string name = kv[0].Trim();
                int at = row.FindIndex(e => string.Equals(e.Key, name, StringComparison.OrdinalIgnoreCase));
                if (at >= 0)
                {
                    row[at] = new KeyValuePair<string, int>(row[at].Key, row[at].Value + Math.Max(1, n));
                    ScLog.Warn("config SkillFavors " + sp + ": '" + name + "' is named twice - one item, its counts summed (" + row[at].Value + ")");
                    continue;
                }
                row.Add(new KeyValuePair<string, int>(name, Math.Max(1, n)));
            }
            SkillFavors[sp] = row;
        }

        /// <summary>Round FV4: KeepsakeItems - item names split by commas (checked against the game's items at each
        /// roll).</summary>
        private static void ParseKeepsakeItems(string s)
        {
            foreach (string part in s.Split(','))
            {
                string n = part.Trim();
                if (n.Length > 0 && !KeepsakeItems.Contains(n)) KeepsakeItems.Add(n);
            }
        }

        /// <summary>The config line's FV3 part.</summary>
        internal static string FavorLine()
        {
            var sb = new StringBuilder();
            for (int t = 0; t < 3; t++)
            {
                if (t > 0) sb.Append(" | ");
                sb.Append("T").Append(t + 1).Append(" ");
                bool first = true;
                foreach (string k in ScFavorRoll.KindNames)
                {
                    int w;
                    if (!FavorKindWeights[t].TryGetValue(k, out w)) continue;
                    if (!first) sb.Append(",");
                    first = false;
                    sb.Append(k).Append("=").Append(w).Append(ScFavorRoll.Built(k) ? "" : "(later)");
                }
                sb.Append(" buildings ").Append(FavorPoiTierMin[t]).Append("-").Append(FavorPoiTierMax[t]);
            }
            sb.Append("; search ").Append(ScFavorRoll.Rings()).Append(" m; together Bond ").Append(EscortBondBonus >= 0 ? "+" : "").Append(EscortBondBonus);
            sb.Append("; skill rows ").Append(SkillFavors.Count);
            sb.Append("; debt within ").Append(DebtEnclaveRange).Append(" m; keepsakes ").Append(KeepsakeItems.Count);     // round FV4
            sb.Append("; ").Append(RaidersLine());      // round FV5
            return sb.ToString();
        }
    }
}
