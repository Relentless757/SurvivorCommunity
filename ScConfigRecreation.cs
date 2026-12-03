using System;
using System.Collections.Generic;
using System.Globalization;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round LG1 (2026-12-02; FACILITIES_PLAN.md revision 8, decision 80): the config keys of recreation
    /// (ScRecreation) - game night at the video game console, the pool tournament, card night - and the Recreation morale part.
    /// Config/blocks.xml, block ConfigSurvivorCommunity, right after the KS1 kitchen keys; each key is commented there.
    /// </summary>
    public static partial class ScConfig
    {
        /// <summary>The Recreation morale part (the boosts running, added up) is at most this; 0: no cap. Outside FacilityMoraleCap.</summary>
        public static int RecreationMoraleCap = 15;
        /// <summary>Game night and card night need at least this many residents at home (0: none).</summary>
        public static int RecreationMinResidents = 1;

        /// <summary>Video game consoles: block name prefixes (placement helpers never count).</summary>
        public static readonly List<string> GameConsoleBlocks = new List<string>();
        public const string DefaultGameConsoleBlocks = "scGameConsole";
        /// <summary>Game night: the morale (times the entertainer's Lounge multiplier), for this many game hours, once a game day.</summary>
        public static int GameNightMorale = 10;
        public static float GameNightHours = 1f;
        /// <summary>A console counts within this many blocks (sideways, and up or down) of a lit TV; both in the Lounge's site.</summary>
        public static int GameNightTvDistance = 2;

        /// <summary>Pool tables: block name prefixes.</summary>
        public static readonly List<string> PoolTableBlocks = new List<string>();
        public const string DefaultPoolTableBlocks = "decoPoolTable";
        /// <summary>The pool tournament: the morale (times the entertainer's multiplier), for this many game hours, once a game day.</summary>
        public static int PoolMorale = 6;
        public static float PoolHours = 2f;
        /// <summary>The tournament needs this many residents at home who are not down (ScRecreation.UpAtHome).</summary>
        public static int PoolMinResidents = 2;
        /// <summary>The winner's mood lifts this much for the rest of the day (0: no winner's lift).</summary>
        public static int PoolWinnerMood = 5;

        /// <summary>Card night: the item a base container must hold (exact item names).</summary>
        public static readonly List<string> CardNightItems = new List<string>();
        public const string DefaultCardNightItems = "scGameBox";
        /// <summary>Card night: the morale (times the entertainer's multiplier), for this many game hours, once a game day.</summary>
        public static int CardNightMorale = 4;
        public static float CardNightHours = 2f;
        /// <summary>Card night starts from this hour up to (not at) CardNightToHour (24: midnight).</summary>
        public static int CardNightFromHour = 18, CardNightToHour = 24;
        /// <summary>Card night needs a Lounge of at least this level (0: none).</summary>
        public static int CardNightLoungeLevel = 1;

        private static void ResetRecreation()
        {
            RecreationMoraleCap = 15;
            RecreationMinResidents = 1;
            GameConsoleBlocks.Clear();
            GameConsoleBlocks.AddRange(SplitList(DefaultGameConsoleBlocks));
            GameNightMorale = 10;
            GameNightHours = 1f;
            GameNightTvDistance = 2;
            PoolTableBlocks.Clear();
            PoolTableBlocks.AddRange(SplitList(DefaultPoolTableBlocks));
            PoolMorale = 6;
            PoolHours = 2f;
            PoolMinResidents = 2;
            PoolWinnerMood = 5;
            CardNightItems.Clear();
            CardNightItems.AddRange(SplitList(DefaultCardNightItems));
            CardNightMorale = 4;
            CardNightHours = 2f;
            CardNightFromHour = 18;
            CardNightToHour = 24;
            CardNightLoungeLevel = 1;
        }

        private static void ParseRecreation(DynamicProperties p)
        {
            ParseInt(p, "RecreationMoraleCap", ref RecreationMoraleCap, 0, 100);
            ParseInt(p, "RecreationMinResidents", ref RecreationMinResidents, 0, 50);
            ParseList(p, "GameConsoleBlocks", GameConsoleBlocks);
            ParseInt(p, "GameNightMorale", ref GameNightMorale, 0, 50);
            ParseFloat(p, "GameNightHours", ref GameNightHours, 0.25f, 24f);
            ParseInt(p, "GameNightTvDistance", ref GameNightTvDistance, 0, 8);
            ParseList(p, "PoolTableBlocks", PoolTableBlocks);
            ParseInt(p, "PoolMorale", ref PoolMorale, 0, 50);
            ParseFloat(p, "PoolHours", ref PoolHours, 0.25f, 24f);
            ParseInt(p, "PoolMinResidents", ref PoolMinResidents, 1, 50);
            ParseInt(p, "PoolWinnerMood", ref PoolWinnerMood, 0, 50);
            ParseList(p, "CardNightItems", CardNightItems);
            ParseInt(p, "CardNightMorale", ref CardNightMorale, 0, 50);
            ParseFloat(p, "CardNightHours", ref CardNightHours, 0.25f, 24f);
            ParseInt(p, "CardNightFromHour", ref CardNightFromHour, 0, 23);
            ParseInt(p, "CardNightToHour", ref CardNightToHour, 1, 24);
            ParseInt(p, "CardNightLoungeLevel", ref CardNightLoungeLevel, 0, 3);
            if (CardNightToHour <= CardNightFromHour)
            {
                ScLog.Warn("config CardNightToHour=" + CardNightToHour + " is not after CardNightFromHour=" + CardNightFromHour + " - card night runs to midnight");
                CardNightToHour = 24;
            }
        }

        /// <summary>Round LG1: the config log line.</summary>
        private static string RecreationLine()
        {
            Func<float, string> h = f => f.ToString("0.##", CultureInfo.InvariantCulture);
            return "cap " + (RecreationMoraleCap > 0 ? "+" + RecreationMoraleCap : "none") + ", game night and card night need " + RecreationMinResidents + " resident(s) at home"
                   + "; game night +" + GameNightMorale + " for " + h(GameNightHours) + " h (" + GameConsoleBlocks.Count + " console prefix(es), a lit TV within " + GameNightTvDistance + ")"
                   + "; pool +" + PoolMorale + " for " + h(PoolHours) + " h (" + PoolTableBlocks.Count + " table prefix(es), " + PoolMinResidents + " residents, the winner +" + PoolWinnerMood + " mood)"
                   + "; card night +" + CardNightMorale + " for " + h(CardNightHours) + " h, " + CardNightFromHour + ":00 to " + CardNightToHour + ":00 (" + CardNightItems.Count
                   + " item(s), Lounge level " + CardNightLoungeLevel + ")";
        }
    }
}
