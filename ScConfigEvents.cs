using System.Globalization;

namespace SurvivorCommunity
{
    /// <summary>Round EV1 (2026-12-24): the settings of random events (ScEvents). Config/blocks.xml, block ConfigSurvivorCommunity.</summary>
    public static partial class ScConfig
    {
        public static bool Events = true;
        /// <summary>The chance that a day has one (0-1).</summary>
        public static float EventDailyChance = 0.57f;
        /// <summary>No event before this day of the world.</summary>
        public static int EventMinDay = 3;
        /// <summary>How many of those who ask for help on the road are bait (0-1): the last value of any roll with setting="EventFakeChance".</summary>
        public static float EventFakeChance = 0.3f;
        /// <summary>Events and stories that never come: their names, with commas.</summary>
        public static string EventsOff = "";

        private static void ResetEvents()
        {
            Events = true;
            EventDailyChance = 0.57f;
            EventMinDay = 3;
            EventFakeChance = 0.3f;
            EventsOff = "";
        }

        private static void ParseEvents(DynamicProperties p)
        {
            ParseBoolKey(p, "Events", ref Events);
            ParseFloat(p, "EventDailyChance", ref EventDailyChance, 0f, 1f);
            ParseInt(p, "EventMinDay", ref EventMinDay, 1, 1000);
            ParseFloat(p, "EventFakeChance", ref EventFakeChance, 0f, 1f);
            string s;
            if (p.Values.TryGetValue("EventsOff", out s)) EventsOff = (s ?? "").Trim();
        }

        internal static string EventsLine()
        {
            return "events=" + (Events ? "on" : "OFF") + ", " + (100f * EventDailyChance).ToString("0.#", CultureInfo.InvariantCulture) + "% a day from day " + EventMinDay + ", bait "
                   + (100f * EventFakeChance).ToString("0.#", CultureInfo.InvariantCulture) + "%" + (EventsOff.Length > 0 ? ", off: " + EventsOff : "");
        }
    }
}
