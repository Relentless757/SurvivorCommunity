using System;
using System.Globalization;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FF1 (2026-12-22): the settings of the warnings a friendly NPC gives before it turns on a player (ScFriendlyFire).
    /// Config/blocks.xml, block ConfigSurvivorCommunity, after CommunityFriendlyFire. They take the place of EnclaveWarnWindow and
    /// EnclaveHitDebounce, which only the enclaves had (a file that still sets one is told so). EnclaveWarnPenalty stays: the
    /// standing a warning out of combat costs.
    /// </summary>
    public static partial class ScConfig
    {
        /// <summary>Warnings a player gets out of combat before the next hit turns them (0: the first hit does).</summary>
        public static int FriendlyWarnings = 1;
        /// <summary>The same while there is a fight (ScFriendlyFire.InCombat); a count that began in one keeps it. Never fewer than FriendlyWarnings.</summary>
        public static int FriendlyWarningsCombat = 5;
        /// <summary>Seconds of play without a hit on them that empty the count.</summary>
        public static float FriendlyWarnReset = 120f;
        /// <summary>Hits this many seconds of a warning are the attack it was given for (as are a held trigger's: ScFriendlyFire.HeldGap).</summary>
        public static float FriendlyWarnGap = 2f;
        /// <summary>The share taken off a player's damage to them until every warning is given (0-1; it never kills them, whatever this says).</summary>
        public static float FriendlyWarnDamageCut = 0.99f;

        private static void ResetFriendly()
        {
            FriendlyWarnings = 1;
            FriendlyWarningsCombat = 5;
            FriendlyWarnReset = 120f;
            FriendlyWarnGap = 2f;
            FriendlyWarnDamageCut = 0.99f;
        }

        private static void ParseFriendly(DynamicProperties p)
        {
            ParseInt(p, "FriendlyWarnings", ref FriendlyWarnings, 0, 100);
            ParseInt(p, "FriendlyWarningsCombat", ref FriendlyWarningsCombat, 0, 100);
            ParseFloat(p, "FriendlyWarnReset", ref FriendlyWarnReset, 10f, 3600f);      // shorter, and nobody would ever run out of warnings
            ParseFloat(p, "FriendlyWarnGap", ref FriendlyWarnGap, 0f, 30f);
            ParseFloat(p, "FriendlyWarnDamageCut", ref FriendlyWarnDamageCut, 0f, 1f);
            if (p.Values.ContainsKey("EnclaveWarnWindow")) ScLog.Warn("config EnclaveWarnWindow is retired (round FF1) and ignored: see FriendlyWarnReset");
            if (p.Values.ContainsKey("EnclaveHitDebounce")) ScLog.Warn("config EnclaveHitDebounce is retired (round FF1) and ignored: see FriendlyWarnGap");
        }

        /// <summary>The config line's part.</summary>
        internal static string FriendlyLine()
        {
            return "friendlyWarnings=" + FriendlyWarnings + "/" + FriendlyWarningsCombat + " in combat, reset " + FriendlyWarnReset.ToString("0.#", CultureInfo.InvariantCulture)
                   + "s, an attack " + FriendlyWarnGap.ToString("0.##", CultureInfo.InvariantCulture) + "s, damage -"
                   + (100f * FriendlyWarnDamageCut).ToString("0.##", CultureInfo.InvariantCulture) + "%";
        }
    }
}
