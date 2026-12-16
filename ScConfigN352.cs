using System;
using System.Globalization;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round N352 (2026-12-16, 0-XNPCCore 3.5.02 and SCore 3.5.11; the user's answers Q1-Q6): the config keys of the stamina
    /// skills (ScStamina), the raiders' Fighting and Cardio stars, and the switch that hides 0-XNPCCore's paid Hire on SC's
    /// own strangers. Config/blocks.xml, block ConfigSurvivorCommunity: the stamina keys after HealthPerStar, the raiders'
    /// after RaiderShootingStars, the switch after SharePartyCap; each is commented there. ResetN352 also clears ScStamina's
    /// counters (ScConfig.Reset runs at GameStarting).
    /// </summary>
    public static partial class ScConfig
    {
        /// <summary>Q1-Q2: max stamina for each Cardio star above the first (100 at 1 star, 160 at 7). 0: Cardio leaves stamina alone.</summary>
        public static float StaminaMaxPerStar = 10f;
        /// <summary>
        /// Q1-Q3: a melee swing costs this share less stamina for each Fighting star above the first, up to MeleeStaminaCutMax in
        /// all - with the cut a weapon class perk on her already gives (a top-up, never stacked past it). 0: Fighting leaves it alone.
        /// </summary>
        public static float MeleeStaminaCutPerStar = 0.05f;
        /// <summary>The whole cut never goes past this (the perk's and SC's together): 0.30.</summary>
        public static float MeleeStaminaCutMax = 0.30f;
        /// <summary>A raider's Fighting stars by tier (T1, T2, T3): low and high, rolled at spawn (Q1: stars rolled by tier).</summary>
        public static readonly int[,] RaiderFightingStars = { { 1, 2 }, { 2, 4 }, { 4, 6 } };
        /// <summary>A raider's Cardio stars by tier, the same way.</summary>
        public static readonly int[,] RaiderCardioStars = { { 1, 2 }, { 2, 4 }, { 4, 6 } };
        /// <summary>
        /// Q6: 0-XNPCCore's paid "Hire" row (and a spoken "hire") is hidden on SC's own strangers - its survivor classes on its
        /// body - so recruiting goes through SC only. false: the Hire row is back; Trade stays either way.
        /// </summary>
        public static bool HideXnpcHireOnStrangers = true;

        private static void ResetN352()
        {
            StaminaMaxPerStar = 10f;
            MeleeStaminaCutPerStar = 0.05f;
            MeleeStaminaCutMax = 0.30f;
            SetTiers(RaiderFightingStars, new[,] { { 1, 2 }, { 2, 4 }, { 4, 6 } });
            SetTiers(RaiderCardioStars, new[,] { { 1, 2 }, { 2, 4 }, { 4, 6 } });
            HideXnpcHireOnStrangers = true;
            ScStamina.Reset();
        }

        private static void ParseN352(DynamicProperties p)
        {
            ParseFloat(p, "StaminaMaxPerStar", ref StaminaMaxPerStar, 0f, 100f);
            ParseFloat(p, "MeleeStaminaCutPerStar", ref MeleeStaminaCutPerStar, 0f, 0.5f);
            ParseFloat(p, "MeleeStaminaCutMax", ref MeleeStaminaCutMax, 0f, 0.9f);
            string v;
            if (p.Values.TryGetValue("RaiderFightingStars", out v) && !string.IsNullOrEmpty(v)) ParseRaiderTiers("RaiderFightingStars", v, RaiderFightingStars);
            if (p.Values.TryGetValue("RaiderCardioStars", out v) && !string.IsNullOrEmpty(v)) ParseRaiderTiers("RaiderCardioStars", v, RaiderCardioStars);
            ParseBoolKey(p, "HideXnpcHireOnStrangers", ref HideXnpcHireOnStrangers);
        }

        /// <summary>
        /// "1-2,2-4,4-6": low-high stars for tiers T1, T2, T3 (a single number is both), as RaiderShootingStars. Anything
        /// unreadable, outside 1..7 or low above high keeps the whole table as it was.
        /// </summary>
        private static void ParseRaiderTiers(string key, string s, int[,] into)
        {
            string[] parts = s.Split(',');
            if (parts.Length != 3) { ScLog.Warn("config " + key + " '" + s + "' needs three tiers (\"1-2,2-4,4-6\") - kept"); return; }
            var t = new int[3, 2];
            for (int i = 0; i < 3; i++)
            {
                string[] lh = parts[i].Trim().Split('-');
                int lo, hi;
                if (lh.Length < 1 || lh.Length > 2 || !int.TryParse(lh[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out lo)
                    || !int.TryParse(lh[lh.Length - 1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out hi)
                    || lo < 1 || hi > 7 || lo > hi)
                {
                    ScLog.Warn("config " + key + " '" + s + "' tier " + (i + 1) + " is not low-high within 1..7 - kept");
                    return;
                }
                t[i, 0] = lo;
                t[i, 1] = hi;
            }
            SetTiers(into, t);
        }

        private static void SetTiers(int[,] into, int[,] from)
        {
            for (int i = 0; i < 3; i++) { into[i, 0] = from[i, 0]; into[i, 1] = from[i, 1]; }
        }

        private static string TiersText(int[,] t)
        {
            return t[0, 0] + "-" + t[0, 1] + "/" + t[1, 0] + "-" + t[1, 1] + "/" + t[2, 0] + "-" + t[2, 1];
        }

        /// <summary>The config line's N352 part.</summary>
        internal static string N352Line()
        {
            return "stamina=+" + StaminaMaxPerStar.ToString("0.##", CultureInfo.InvariantCulture) + " a Cardio star"
                   + ", swing cost -" + (100f * MeleeStaminaCutPerStar).ToString("0.##", CultureInfo.InvariantCulture) + "% a Fighting star (at most "
                   + (100f * MeleeStaminaCutMax).ToString("0.##", CultureInfo.InvariantCulture) + "% with the weapon perk's)"
                   + " raiderFighting=" + TiersText(RaiderFightingStars) + " raiderCardio=" + TiersText(RaiderCardioStars)
                   + " hideXnpcHireOnStrangers=" + HideXnpcHireOnStrangers;
        }
    }
}
