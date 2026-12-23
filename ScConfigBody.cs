using System.Globalization;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round NB1 (2026-12-22): how a survivor's body is built (ScDress). Config/blocks.xml, block ConfigSurvivorCommunity, after
    /// XnpcWarmWeapons.
    /// </summary>
    public static partial class ScConfig
    {
        /// <summary>A body enters the world as its skeleton; face, clothes and weapons follow once their files are loaded. False: all at once, as before NB1.</summary>
        public static bool XnpcDressLater = true;
        /// <summary>Seconds a body waits for its files at most; what is missing then is loaded on the spot.</summary>
        public static float XnpcDressMaxWait = 6f;
        /// <summary>Seconds a loaded file is kept after its last use, for the next body that wears it.</summary>
        public static float XnpcFilesKeep = 120f;

        private static void ResetBody()
        {
            XnpcDressLater = true;
            XnpcDressMaxWait = 6f;
            XnpcFilesKeep = 120f;
        }

        private static void ParseBody(DynamicProperties p)
        {
            bool on = XnpcDressLater;
            if (p.Values.ContainsKey("XnpcDressLater")) p.ParseBool("XnpcDressLater", ref on);
            XnpcDressLater = on;
            ParseFloat(p, "XnpcDressMaxWait", ref XnpcDressMaxWait, 0.5f, 60f);
            ParseFloat(p, "XnpcFilesKeep", ref XnpcFilesKeep, 0f, 3600f);
        }

        /// <summary>The config line's part.</summary>
        internal static string BodyLine()
        {
            return "dressLater=" + (XnpcDressLater ? "on" : "off") + ", at most " + XnpcDressMaxWait.ToString("0.#", CultureInfo.InvariantCulture)
                   + "s, files kept " + XnpcFilesKeep.ToString("0.#", CultureInfo.InvariantCulture) + "s";
        }
    }
}
