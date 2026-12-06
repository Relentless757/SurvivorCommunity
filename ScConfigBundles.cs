using System;
using System.Collections.Generic;
using System.Globalization;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round 33b (B33): the config keys of opening bundles (ScBundleOpen). Kept apart from ScConfig.cs's long lists, as
    /// ScConfigNames. Config/blocks.xml, block ConfigSurvivorCommunity, after FuelItems (the packing keys); each key is
    /// commented there. ResetBundles also clears ScBundleOpen's per-world pools (ScConfig.Reset runs at GameStarting). Both
    /// games. Round BS1 (2026-12-05): the BundleUnits&lt;Resource&gt; keys too - the units each bundle size holds, per resource
    /// (beside the PointsPerBundle keys in blocks.xml).
    /// </summary>
    public static partial class ScConfig
    {
        // The default pools: everyday things a scavenger would carry for each resource, item[:weight] (weight 1 when left
        // out). Only items the packing station puts in that resource count (ScBundleOpen warns once and skips any other).
        // Nails are not in the materials pool: they are tagged ammo (the nail gun's), so they pack as ammo.
        public const string DefaultBundleOpenFood =
            "foodCanChili:3,foodCanBeef:2,foodCanChicken:2,foodCanPasta:2,foodCanSoup:2,foodCanPeas:2,foodCanPears:2,foodCanTuna:2,"
            + "foodCanSham:2,foodCanSalmon,foodCanLamb,foodCanMiso,foodCanStock,foodCanDogfood,foodCanCatfood,foodGrilledMeat:2,"
            + "foodBoiledMeat:2,foodBakedPotato,foodCornBread,foodEggBoiled,foodBaconAndEggs,foodVegetableStew,foodMeatStew,foodHoboStew";
        public const string DefaultBundleOpenWater =
            "drinkJarBoiledWater:6,drinkJarRedTea:2,drinkJarGoldenRodTea:2,drinkJarCoffee:2,drinkJarYuccaJuice:2,drinkJarPureMineralWater,"
            + "drinkCanMegaCrush";
        public const string DefaultBundleOpenMeds =
            "medicalBandage:4,medicalFirstAidBandage:3,medicalAloeCream:2,medicalSplint,drugPainkillers:2,drugVitamins,"
            + "drugHerbalAntibiotics:2,drugAntibiotics,medicalFirstAidKit";
        public const string DefaultBundleOpenAmmo =
            "ammo9mmBulletBall:6,ammo762mmBulletBall:4,ammoShotgunShell:4,ammo44MagnumBulletBall:2,ammoArrowStone:2,ammoArrowIron,"
            + "ammoCrossbowBoltStone,ammoCrossbowBoltIron";
        public const string DefaultBundleOpenMaterials =
            "resourceWood:3,resourceForgedIron:3,resourceScrapIron:2,resourceCloth:2,resourceDuctTape:2,resourceMechanicalParts:2,"
            + "resourceGlue,resourceElectricParts,resourceSpring,resourceLeather,resourceMetalPipe";
        public const string DefaultBundleOpenFuel = "ammoGasCan";
        public const string DefaultBundleOpenLuxury =
            "drinkJarBeer:4,drinkJarGrandpasAwesomeSauce,drinkJarGrandpasMoonshine,drinkJarGrandpasLearningElixir";

        /// <summary>The highest share of a bundle's packing value an opened bundle may hold (BundleOpenValueShare above it is cut to this).</summary>
        public const float BundleOpenShareMax = 0.85f;

        /// <summary>
        /// Every SC bundle can be opened (hold it and click, or Open in the backpack): one bundle becomes a random assortment of
        /// its resource's items. False: no Open action at all, the bundles as before round 33b.
        /// </summary>
        public static bool BundleOpen = true;
        /// <summary>
        /// What an opened bundle holds, as a share of its packing value (units x PointsPerBundle&lt;Resource&gt;, the trade value
        /// the packing station counts): below 1, so packing goods and opening the bundle again always loses some. At most
        /// BundleOpenShareMax, and lower still when the community's craftsmen pack cheaply enough to beat it (ScBundleOpen.ShareCap).
        /// </summary>
        public static float BundleOpenValueShare = 0.75f;
        /// <summary>Per resource (index = (int)Resource): the pool as the config spells it, an item[:weight] comma list ("" = that resource's bundles stay closed).</summary>
        public static readonly string[] BundleOpenPools =
        {
            DefaultBundleOpenFood, DefaultBundleOpenMeds, DefaultBundleOpenAmmo, DefaultBundleOpenMaterials, DefaultBundleOpenFuel,
            DefaultBundleOpenWater, DefaultBundleOpenLuxury
        };

        /// <summary>A resource's default pool text.</summary>
        public static string DefaultBundleOpenPool(Resource r)
        {
            switch (r)
            {
                case Resource.Food: return DefaultBundleOpenFood;
                case Resource.Meds: return DefaultBundleOpenMeds;
                case Resource.Ammo: return DefaultBundleOpenAmmo;
                case Resource.Materials: return DefaultBundleOpenMaterials;
                case Resource.Fuel: return DefaultBundleOpenFuel;
                case Resource.Water: return DefaultBundleOpenWater;
                case Resource.Luxury: return DefaultBundleOpenLuxury;
                default: return "";
            }
        }

        /// <summary>The config key of a resource's pool: BundleOpenFood, BundleOpenMeds ... BundleOpenLuxury.</summary>
        public static string BundleOpenPoolKey(Resource r) { return "BundleOpen" + r; }

        // ---- round BS1 (2026-12-05): the units a Small, Medium and Large bundle hold, per resource ----

        /// <summary>
        /// Round BS1: the sizes every resource has by default - Small 1, Medium 2, Large 3 (what BundleSize's values were).
        /// </summary>
        public const int DefaultBundleSmall = 1, DefaultBundleMedium = 2, DefaultBundleLarge = 3;
        /// <summary>Round BS1: the most units a Large bundle may hold (a bigger value is refused).</summary>
        public const int BundleUnitsMax = 100;

        /// <summary>
        /// Round BS1: per resource (index = (int)Resource), the units ONE bundle item of each size holds, as
        /// BundleUnits&lt;Resource&gt; sets them - [0] Small, [1] Medium, [2] Large; the old one-size bundle holds the Small
        /// one's. Default 1, 2, 3 for every resource. Only how many units a bundle item holds changes: the stockpile, consumption,
        /// runs, outposts, barters, costs and requests all count units, as before. Read on every machine from the server's block
        /// (the game sends the server's blocks.xml to every player), so a client counts a bundle as the server does.
        /// </summary>
        public static readonly int[][] BundleUnitsBy = NewBundleUnits();

        private static int[][] NewBundleUnits()
        {
            var a = new int[ScNames.ResourceCount][];
            for (int i = 0; i < a.Length; i++) a[i] = new[] { DefaultBundleSmall, DefaultBundleMedium, DefaultBundleLarge };
            return a;
        }

        /// <summary>
        /// Round BS1: the config key of a resource's sizes: BundleUnitsFood, BundleUnitsMeds ... BundleUnitsLuxury.
        /// </summary>
        public static string BundleUnitsKey(Resource r) { return "BundleUnits" + r; }

        /// <summary>
        /// Round BS1: the units one bundle item of this resource and size holds (Legacy = the old one-size bundle: the Small
        /// one's). Pure: reads only BundleUnitsBy (the offline harness runs it). A resource out of range gets the default sizes.
        /// </summary>
        public static int BundleUnits(Resource r, BundleSize size)
        {
            int i = (int)r;
            int[] u = i >= 0 && i < BundleUnitsBy.Length ? BundleUnitsBy[i] : null;
            switch (size)
            {
                case BundleSize.Large: return u != null ? u[2] : DefaultBundleLarge;
                case BundleSize.Medium: return u != null ? u[1] : DefaultBundleMedium;
                default: return u != null ? u[0] : DefaultBundleSmall;       // Small, and Legacy follows it
            }
        }

        /// <summary>Round BS1: whether a resource's sizes are the defaults (1, 2, 3).</summary>
        public static bool BundleUnitsDefault(Resource r)
        {
            return BundleUnits(r, BundleSize.Small) == DefaultBundleSmall
                   && BundleUnits(r, BundleSize.Medium) == DefaultBundleMedium
                   && BundleUnits(r, BundleSize.Large) == DefaultBundleLarge;
        }

        /// <summary>
        /// Round BS1: the fewest units any bundle item holds (every resource's Small) - stock.deposit's plausibility floor.
        /// </summary>
        public static int BundleUnitsLeast()
        {
            int least = int.MaxValue;
            for (int i = 0; i < ScNames.ResourceCount; i++) least = Math.Min(least, BundleUnits((Resource)i, BundleSize.Small));
            return least == int.MaxValue ? DefaultBundleSmall : least;
        }

        /// <summary>
        /// Round BS1: the most units any bundle item holds (every resource's Large) - stock.deposit's plausibility ceiling.
        /// </summary>
        public static int BundleUnitsMost()
        {
            int most = 0;
            for (int i = 0; i < ScNames.ResourceCount; i++) most = Math.Max(most, BundleUnits((Resource)i, BundleSize.Large));
            return most <= 0 ? DefaultBundleLarge : most;
        }

        /// <summary>
        /// Round BS1: one BundleUnits&lt;Resource&gt; value, "Small,Medium,Large" (e.g. "2,5,10"): three whole numbers, Small at
        /// least 1, Small &lt; Medium &lt; Large, Large at most BundleUnitsMax. False with the reason in problem (the caller keeps
        /// 1, 2, 3). Pure: no game state (the offline harness runs it).
        /// </summary>
        public static bool ParseBundleUnits(string text, out int small, out int medium, out int large, out string problem)
        {
            small = DefaultBundleSmall; medium = DefaultBundleMedium; large = DefaultBundleLarge;
            problem = null;
            string[] parts = (text ?? "").Split(',');
            if (parts.Length != 3) { problem = "not three whole numbers Small,Medium,Large"; return false; }
            var v = new int[3];
            for (int i = 0; i < 3; i++)
            {
                if (!int.TryParse(parts[i].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out v[i]))
                {
                    problem = "'" + parts[i].Trim() + "' is not a whole number";
                    return false;
                }
            }
            if (v[0] < 1) { problem = "Small must be 1 or more"; return false; }
            if (v[0] >= v[1] || v[1] >= v[2]) { problem = "the sizes must grow: Small < Medium < Large"; return false; }
            if (v[2] > BundleUnitsMax) { problem = "Large must be at most " + BundleUnitsMax; return false; }
            small = v[0]; medium = v[1]; large = v[2];
            return true;
        }

        /// <summary>
        /// Round BS1: the sizes for the config line - "default (1,2,3)" while every resource has them, else the ones that differ,
        /// e.g. "Food 2,5,10, Water 1,3,4 (the rest 1,2,3)".
        /// </summary>
        public static string BundleUnitsText()
        {
            var parts = new List<string>();
            for (int i = 0; i < ScNames.ResourceCount; i++)
            {
                var r = (Resource)i;
                if (BundleUnitsDefault(r)) continue;
                parts.Add(r + " " + BundleUnits(r, BundleSize.Small) + "," + BundleUnits(r, BundleSize.Medium) + ","
                          + BundleUnits(r, BundleSize.Large));
            }
            if (parts.Count == 0) return "default (1,2,3)";
            return string.Join(", ", parts.ToArray()) + (parts.Count < ScNames.ResourceCount ? " (the rest 1,2,3)" : "");
        }

        private static void ResetBundles()
        {
            BundleOpen = true;
            BundleOpenValueShare = 0.75f;
            for (int i = 0; i < ScNames.ResourceCount; i++) BundleOpenPools[i] = DefaultBundleOpenPool((Resource)i);
            // round BS1: every resource's bundle sizes back to 1, 2, 3
            for (int i = 0; i < BundleUnitsBy.Length; i++)
            {
                BundleUnitsBy[i][0] = DefaultBundleSmall;
                BundleUnitsBy[i][1] = DefaultBundleMedium;
                BundleUnitsBy[i][2] = DefaultBundleLarge;
            }
            // the per-world state of the feature: this world's pools are resolved again
            ScBundleOpen.Reset();
        }

        private static void ParseBundles(DynamicProperties p)
        {
            ParseBoolKey(p, "BundleOpen", ref BundleOpen);
            ParseFloat(p, "BundleOpenValueShare", ref BundleOpenValueShare, 0.05f, 1f);
            for (int i = 0; i < ScNames.ResourceCount; i++)
            {
                // present = replaces the default (an empty value empties it: that resource's bundles stay closed)
                string s;
                if (p.Values.TryGetValue(BundleOpenPoolKey((Resource)i), out s)) BundleOpenPools[i] = s ?? "";
            }
            // round BS1: each resource's bundle sizes; a bad value warns (once a world: the block is parsed once) and keeps
            // 1, 2, 3
            for (int i = 0; i < ScNames.ResourceCount; i++)
            {
                string key = BundleUnitsKey((Resource)i), s, problem;
                int small, medium, large;
                if (!p.Values.TryGetValue(key, out s)) continue;
                if (!ParseBundleUnits(s, out small, out medium, out large, out problem))
                {
                    ScLog.Warn("config " + key + "=" + (s ?? "") + ": " + problem + " - " + (Resource)i + " bundles keep 1,2,3");
                    continue;
                }
                BundleUnitsBy[i][0] = small;
                BundleUnitsBy[i][1] = medium;
                BundleUnitsBy[i][2] = large;
            }
        }

        /// <summary>
        /// One pool's text, "item[:weight],item[:weight]..." (a weight left out is 1; 0 leaves the item out), into names and
        /// weights; an entry that cannot be read is skipped with a line in problems. Returns the entries read. Pure: no game
        /// state (the offline harness runs it).
        /// </summary>
        public static int ParseBundlePool(string text, List<string> names, List<float> weights, List<string> problems)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            int n = 0;
            foreach (string part in text.Split(','))
            {
                string t = part.Trim();
                if (t.Length == 0) continue;
                string name = t;
                float w = 1f;
                int c = t.IndexOf(':');
                if (c >= 0)
                {
                    name = t.Substring(0, c).Trim();
                    if (!float.TryParse(t.Substring(c + 1).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out w) || w < 0f || float.IsNaN(w) || float.IsInfinity(w))
                    {
                        if (problems != null) problems.Add("'" + t + "': the weight is not a number of 0 or more");
                        continue;
                    }
                }
                if (name.Length == 0)
                {
                    if (problems != null) problems.Add("'" + t + "': no item name");
                    continue;
                }
                if (w <= 0f) continue;          // weight 0: left out on purpose
                names.Add(name);
                weights.Add(w);
                n++;
            }
            return n;
        }
    }
}
