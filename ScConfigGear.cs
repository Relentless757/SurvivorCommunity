using System;
using System.Globalization;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round GE1 (2026-12-03): the config keys of gear by tier. Config/blocks.xml, block ConfigSurvivorCommunity, beside the
    /// armor keys (GearQualityByTier, Outfits); each key is commented there.
    ///  - WeaponQualityByTier: the quality range of every weapon SC hands an NPC it spawns, and of the attachments on it, by
    ///    the NPC's tier (ScGearQuality), as GearQualityByTier is for armor.
    ///  - OutfitTierWeights: a mod outfit's weight by the NPC's tier and the outfit's armor class (light, medium, heavy), as
    ///    GearTierWeights is for the vanilla armor sets.
    ///  - DaySpawnsByGamestage and the four *DayT2/T3Gamestage keys: the gamestages from which a Town or Wild Day spawn comes
    ///    in at T2 or T3 (ScLoadout.DayFloor).
    /// No NPC SC spawns ever gets a quality 6 item: that cap (ScGearQuality.MaxSpawnQuality) is fixed, not a setting.
    /// Round PT1 (the play-test: Tier 1 survivors in heavy armor):
    ///  - OutfitClassMinTier: the lowest tier (1-3) that wears each armor class, a hard rule for every outfit SC rolls - the
    ///    vanilla sets (GearSetTiers' class), the Outfits entries and the automatic ones (ScLooks.Fits, ScConfig.GearSetWeight).
    ///  - OutfitTierWeights became real odds as well as weights: an outfit picked for a new NPC is kept with its weight over the
    ///    heaviest weight of her tier's row (ScLooks.RollOutfit), else she wears the vanilla sets.
    /// </summary>
    public static partial class ScConfig
    {
        /// <summary>Weapon (and attachment) quality [min, max] by tier, T1 1-2, T2 2-4, T3 3-5; a 6 is capped at 5.</summary>
        public static int[][] WeaponQualityByTier = DefaultWeaponQuality();
        /// <summary>OutfitTierWeights[tier][class]: a mod outfit's weight factor (class 0 light, 1 medium, 2 heavy).</summary>
        public static float[][] OutfitTierWeights = DefaultOutfitTierWeights();
        /// <summary>Whether Town Day and Wild Day spawns come in at a higher tier as the gamestage rises.</summary>
        public static bool DaySpawnsByGamestage = true;
        /// <summary>The gamestage from which a Town Day spawn comes in at T2, and at T3.</summary>
        public static int TownDayT2Gamestage = 50, TownDayT3Gamestage = 100;
        /// <summary>The gamestage from which a Wild Day spawn comes in at T2, and at T3.</summary>
        public static int WildDayT2Gamestage = 60, WildDayT3Gamestage = 120;
        /// <summary>
        /// Round PT1: OutfitClassMinTier[class] - the lowest tier (1-3, T1-T3) that wears armor of that class (0 light, 1 medium,
        /// 2 heavy); "light:1,medium:1,heavy:2": no heavy armor at T1.
        /// </summary>
        public static int[] OutfitClassMinTier = DefaultOutfitClassMinTier();

        private static int[][] DefaultWeaponQuality()
        {
            return new[] { new[] { 1, 2 }, new[] { 2, 4 }, new[] { 3, 5 } };
        }

        /// <summary>The vanilla sets' GearTierWeights with T3's light weight 0.3 (0.35 there): about 18% light at T3.</summary>
        private static float[][] DefaultOutfitTierWeights()
        {
            return new[] { new[] { 1f, 0.5f, 0.25f }, new[] { 0.6f, 1f, 0.6f }, new[] { 0.3f, 0.7f, 1f } };
        }

        private static int[] DefaultOutfitClassMinTier()
        {
            return new[] { 1, 1, 2 };
        }

        private static void ResetGear()
        {
            WeaponQualityByTier = DefaultWeaponQuality();
            OutfitTierWeights = DefaultOutfitTierWeights();
            OutfitClassMinTier = DefaultOutfitClassMinTier();      // round PT1
            DaySpawnsByGamestage = true;
            TownDayT2Gamestage = 50;
            TownDayT3Gamestage = 100;
            WildDayT2Gamestage = 60;
            WildDayT3Gamestage = 120;
        }

        private static void ParseGear(DynamicProperties p)
        {
            string s;
            if (p.Values.TryGetValue("WeaponQualityByTier", out s) && !string.IsNullOrEmpty(s))
            {
                int[][] q = ParseQualityBands(s);
                if (q != null) WeaponQualityByTier = q;
                else ScLog.Warn("config WeaponQualityByTier: cannot parse '" + s + "' (want three min-max ranges within 1-6) - using the defaults");
            }
            if (p.Values.TryGetValue("OutfitTierWeights", out s) && !string.IsNullOrEmpty(s))
            {
                float[][] w = ParseTierRows(s);
                if (w != null) OutfitTierWeights = w;
                else ScLog.Warn("config OutfitTierWeights: cannot parse '" + s + "' (want three a/b/c groups) - using the defaults");
            }
            if (p.Values.TryGetValue("OutfitClassMinTier", out s) && !string.IsNullOrEmpty(s))      // round PT1
            {
                int[] m = ParseClassMinTier(s);
                if (m != null) OutfitClassMinTier = m;
                else ScLog.Warn("config OutfitClassMinTier: cannot parse '" + s + "' (want class:tier pairs - light, medium, heavy, tier 1-3) - using the defaults");
            }
            bool day = DaySpawnsByGamestage;
            if (p.Values.ContainsKey("DaySpawnsByGamestage")) p.ParseBool("DaySpawnsByGamestage", ref day);
            DaySpawnsByGamestage = day;
            ParseInt(p, "TownDayT2Gamestage", ref TownDayT2Gamestage, 0, 100000);
            ParseInt(p, "TownDayT3Gamestage", ref TownDayT3Gamestage, 0, 100000);
            ParseInt(p, "WildDayT2Gamestage", ref WildDayT2Gamestage, 0, 100000);
            ParseInt(p, "WildDayT3Gamestage", ref WildDayT3Gamestage, 0, 100000);
        }

        /// <summary>"1-2,2-4,3-5": three min-max ranges within 1-6, one per tier; null when it does not read.</summary>
        internal static int[][] ParseQualityBands(string s)
        {
            string[] rows = (s ?? "").Split(',');
            if (rows.Length != 3) return null;
            var q = new int[3][];
            for (int i = 0; i < 3; i++)
            {
                string[] mm = rows[i].Split('-');
                int a, b;
                if (mm.Length != 2 || !int.TryParse(mm[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out a)
                    || !int.TryParse(mm[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out b) || a < 1 || b > 6 || a > b)
                    return null;
                q[i] = new[] { a, b };
            }
            return q;
        }

        /// <summary>"1/0.5/0.25,0.6/1/0.6,0.3/0.7/1": three rows of three weights (ParseWeights), else null.</summary>
        internal static float[][] ParseTierRows(string s)
        {
            string[] rows = (s ?? "").Split(',');
            if (rows.Length != 3) return null;
            var w = new float[3][];
            for (int i = 0; i < 3; i++)
            {
                w[i] = ParseWeights(rows[i], 3);
                if (w[i] == null) return null;
            }
            return w;
        }

        /// <summary>
        /// Round PT1: "light:1,medium:1,heavy:2" - class:tier pairs (light, medium, heavy, or 0-2; tier 1-3, a "T" before it
        /// allowed); a class it leaves out keeps its default. null when a pair does not read.
        /// </summary>
        internal static int[] ParseClassMinTier(string s)
        {
            int[] m = DefaultOutfitClassMinTier();
            foreach (string raw in (s ?? "").Split(','))
            {
                string pair = raw.Trim();
                if (pair.Length == 0) continue;
                string[] kv = pair.Split(':');
                if (kv.Length != 2) return null;
                string k = kv[0].Trim().ToLowerInvariant(), v = kv[1].Trim();
                if (v.StartsWith("t", StringComparison.OrdinalIgnoreCase)) v = v.Substring(1);
                int cls = k == "light" || k == "0" ? 0 : k == "medium" || k == "1" ? 1 : k == "heavy" || k == "2" ? 2 : -1;
                int tier;
                if (cls < 0 || !int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out tier) || tier < 1 || tier > 3) return null;
                m[cls] = tier;
            }
            return m;
        }

        /// <summary>
        /// Round PT1: may an NPC of this band (0-2, T1-T3) wear armor of this class (0 light, 1 medium, 2 heavy)?
        /// OutfitClassMinTier; yes when either is unknown (below 0).
        /// </summary>
        public static bool ClassAllowed(int band, int armorClass)
        {
            if (band < 0 || armorClass < 0 || armorClass >= OutfitClassMinTier.Length) return true;
            return band + 1 >= OutfitClassMinTier[armorClass];
        }

        /// <summary>
        /// Round PT1: the share of an outfit of this class that is kept once picked - its OutfitTierWeights weight over the
        /// heaviest of the band's row (1 when either is unknown, or the row weighs nothing).
        /// </summary>
        public static float OutfitKeepOdds(int band, int armorClass)
        {
            if (band < 0 || armorClass < 0) return 1f;
            float[] row = OutfitTierWeights[Math.Min(band, OutfitTierWeights.Length - 1)];
            float max = 0f;
            foreach (float x in row) if (x > max) max = x;
            if (max <= 0f) return 1f;
            return Math.Max(0f, Math.Min(1f, OutfitTierWeight(band, armorClass) / max));
        }

        /// <summary>The weapon quality range for a tier (0..2; anything else reads as the nearest).</summary>
        public static void WeaponQuality(int band, out int min, out int max)
        {
            int[] q = WeaponQualityByTier[Math.Max(0, Math.Min(band, WeaponQualityByTier.Length - 1))];
            min = q[0];
            max = q[1];
        }

        /// <summary>A mod outfit's weight factor for a tier and armor class (1 when either is unknown, below 0).</summary>
        public static float OutfitTierWeight(int band, int armorClass)
        {
            if (band < 0 || armorClass < 0) return 1f;
            float[] row = OutfitTierWeights[Math.Min(band, OutfitTierWeights.Length - 1)];
            return row[Math.Min(armorClass, row.Length - 1)];
        }

        private static string GearLine()
        {
            return "weaponQuality=" + string.Join(",", Array.ConvertAll(WeaponQualityByTier, q => q[0] + "-" + q[1]))
                   + " (Q6 capped at " + ScGearQuality.MaxSpawnQuality + ")"
                   + " outfitTierWeights=" + string.Join(",", Array.ConvertAll(OutfitTierWeights,
                         r => string.Join("/", Array.ConvertAll(r, x => x.ToString("0.##", CultureInfo.InvariantCulture)))))
                   + " outfitClassMinTier=light:" + OutfitClassMinTier[0] + ",medium:" + OutfitClassMinTier[1] + ",heavy:" + OutfitClassMinTier[2]   // round PT1
                   + " daySpawns=" + (DaySpawnsByGamestage ? "town T2@" + TownDayT2Gamestage + " T3@" + TownDayT3Gamestage
                                                             + ", wild T2@" + WildDayT2Gamestage + " T3@" + WildDayT3Gamestage : "off");
        }
    }
}
