using System.Globalization;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round RC1 (3.4 build only): the config keys of a loaded runner clearing and looting her site POI (ScSiteClear,
    /// ScRunLoot). Config/blocks.xml, block ConfigSurvivorCommunity, after the mining keys; each key is commented there.
    /// ResetSiteClear also clears the feature's per-world state (ScConfig.Reset runs at GameStarting).
    /// </summary>
    public static partial class ScConfig
    {
        /// <summary>
        /// A runner whose body is in the world at her site POI clears it (Route A) or loots it (Route B). False: she looks around
        /// outside.
        /// </summary>
        public static bool RunSiteClear = true;
        /// <summary>
        /// The most the items a runner loots on one run may be worth, in packing value points (ScCategories.MilliEach; a piece
        /// with no price counts 1 point). What is over it stays at the site. 0 = no cap.
        /// </summary>
        public static int RunLootCapPoints = 3000;
        /// <summary>
        /// Game hours a clear still making progress may run past the site's own hours (the user's decision 3: 1).
        /// </summary>
        public static float RunClearExtendHours = 1f;
        /// <summary>Real seconds with no progress (no room, kill or loot) before SC ends her clear or loot.</summary>
        public static float RunClearStallSeconds = 180f;
        /// <summary>
        /// How often one site visit starts the clear again after it ended early (she stepped out, 0-XNPCCore's own time-up).
        /// </summary>
        public static int RunClearRestarts = 3;

        private static void ResetSiteClear()
        {
            RunSiteClear = true;
            RunLootCapPoints = 3000;
            RunClearExtendHours = 1f;
            RunClearStallSeconds = 180f;
            RunClearRestarts = 3;
            ScSiteClear.Reset();
            ScRunLoot.Reset();
        }

        private static void ParseSiteClear(DynamicProperties p)
        {
            ParseBoolKey(p, "RunSiteClear", ref RunSiteClear);
            ParseInt(p, "RunLootCapPoints", ref RunLootCapPoints, 0, 1000000);
            ParseFloat(p, "RunClearExtendHours", ref RunClearExtendHours, 0f, 12f);
            ParseFloat(p, "RunClearStallSeconds", ref RunClearStallSeconds, 30f, 3600f);
            ParseInt(p, "RunClearRestarts", ref RunClearRestarts, 0, 10);
        }

        /// <summary>The config line's site clear part.</summary>
        private static string SiteClearLine()
        {
            if (!RunSiteClear) return "off";
            return "on cap=" + (RunLootCapPoints > 0 ? RunLootCapPoints + " points" : "none") + " extend="
                   + RunClearExtendHours.ToString("0.##", CultureInfo.InvariantCulture) + "h stall="
                   + RunClearStallSeconds.ToString("0", CultureInfo.InvariantCulture) + "s restarts=" + RunClearRestarts
                   + " routeA=" + (Patches_SiteClear.Active ? "on" : "off (" + Patches_SiteClear.State + ")");
        }
    }
}
