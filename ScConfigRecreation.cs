using System;
using System.Collections.Generic;
using System.Globalization;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round LG1 (2026-12-02; FACILITIES_PLAN.md revision 8, decision 80): the config keys of recreation
    /// (ScRecreation) - game night at the video game console, the pool tournament, card night - and the Recreation morale part.
    /// Config/blocks.xml, block ConfigSurvivorCommunity, right after the KS1 kitchen keys; each key is commented there.
    /// Round FT2 (2026-12-04, the user's rule: a facility action's boost lasts in real time): GameNightMinutes, PoolMinutes and
    /// CardNightMinutes (real minutes of play, 60 each) replace LG1's GameNightHours, PoolHours and CardNightHours (game hours).
    /// A config that still sets an old key gets one warning per key naming the new one, and the old value is ignored: a game
    /// hour is about 2.5 real minutes at the default day length, so reading it as either unit would be wrong.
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
        /// <summary>
        /// Game night: the morale (times the entertainer's Lounge multiplier), for this many real minutes (round FT2), once a game
        /// day.
        /// </summary>
        public static int GameNightMorale = 10;
        public static float GameNightMinutes = 60f;
        /// <summary>A console counts within this many blocks (sideways, and up or down) of a lit TV; both in the Lounge's site.</summary>
        public static int GameNightTvDistance = 2;

        /// <summary>Pool tables: block name prefixes.</summary>
        public static readonly List<string> PoolTableBlocks = new List<string>();
        public const string DefaultPoolTableBlocks = "decoPoolTable";
        /// <summary>
        /// The pool tournament: the morale (times the entertainer's multiplier), for this many real minutes (round FT2), once a
        /// game day.
        /// </summary>
        public static int PoolMorale = 6;
        public static float PoolMinutes = 60f;
        /// <summary>The tournament needs this many residents at home who are not down (ScRecreation.UpAtHome).</summary>
        public static int PoolMinResidents = 2;
        /// <summary>
        /// The winner's mood lifts this much for as long as the pool's boost, PoolMinutes (round FT2; 0: no winner's lift).
        /// </summary>
        public static int PoolWinnerMood = 5;

        /// <summary>Card night: the item a base container must hold (exact item names).</summary>
        public static readonly List<string> CardNightItems = new List<string>();
        public const string DefaultCardNightItems = "scGameBox";
        /// <summary>
        /// Card night: the morale (times the entertainer's multiplier), for this many real minutes (round FT2), once a game day.
        /// </summary>
        public static int CardNightMorale = 4;
        public static float CardNightMinutes = 60f;
        /// <summary>Card night starts from this hour up to (not at) CardNightToHour (24: midnight).</summary>
        public static int CardNightFromHour = 18, CardNightToHour = 24;
        /// <summary>Card night needs a Lounge of at least this level (0: none).</summary>
        public static int CardNightLoungeLevel = 1;

        /// <summary>Round FT2: the boosts' real minutes may be set from this to RecreationMaxMinutes.</summary>
        public const float RecreationMinMinutes = 1f, RecreationMaxMinutes = 1440f;

        /// <summary>
        /// Round FT2: LG1's game-hour keys, each with the key that replaced it. Ignored with one warning each
        /// (WarnRetiredRecreation), never read as minutes.
        /// </summary>
        public static readonly string[] RetiredRecreation =
        {
            "GameNightHours", "GameNightMinutes",
            "PoolHours", "PoolMinutes",
            "CardNightHours", "CardNightMinutes",
        };

        private static void ResetRecreation()
        {
            RecreationMoraleCap = 15;
            RecreationMinResidents = 1;
            GameConsoleBlocks.Clear();
            GameConsoleBlocks.AddRange(SplitList(DefaultGameConsoleBlocks));
            GameNightMorale = 10;
            GameNightMinutes = 60f;
            GameNightTvDistance = 2;
            PoolTableBlocks.Clear();
            PoolTableBlocks.AddRange(SplitList(DefaultPoolTableBlocks));
            PoolMorale = 6;
            PoolMinutes = 60f;
            PoolMinResidents = 2;
            PoolWinnerMood = 5;
            CardNightItems.Clear();
            CardNightItems.AddRange(SplitList(DefaultCardNightItems));
            CardNightMorale = 4;
            CardNightMinutes = 60f;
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
            ParseFloat(p, "GameNightMinutes", ref GameNightMinutes, RecreationMinMinutes, RecreationMaxMinutes);
            ParseInt(p, "GameNightTvDistance", ref GameNightTvDistance, 0, 8);
            ParseList(p, "PoolTableBlocks", PoolTableBlocks);
            ParseInt(p, "PoolMorale", ref PoolMorale, 0, 50);
            ParseFloat(p, "PoolMinutes", ref PoolMinutes, RecreationMinMinutes, RecreationMaxMinutes);
            ParseInt(p, "PoolMinResidents", ref PoolMinResidents, 1, 50);
            ParseInt(p, "PoolWinnerMood", ref PoolWinnerMood, 0, 50);
            ParseList(p, "CardNightItems", CardNightItems);
            ParseInt(p, "CardNightMorale", ref CardNightMorale, 0, 50);
            ParseFloat(p, "CardNightMinutes", ref CardNightMinutes, RecreationMinMinutes, RecreationMaxMinutes);
            ParseInt(p, "CardNightFromHour", ref CardNightFromHour, 0, 23);
            ParseInt(p, "CardNightToHour", ref CardNightToHour, 1, 24);
            ParseInt(p, "CardNightLoungeLevel", ref CardNightLoungeLevel, 0, 3);
            if (CardNightToHour <= CardNightFromHour)
            {
                ScLog.Warn("config CardNightToHour=" + CardNightToHour + " is not after CardNightFromHour=" + CardNightFromHour + " - card night runs to midnight");
                CardNightToHour = 24;
            }
            WarnRetiredRecreation(p);
        }

        /// <summary>Round FT2: one warning for each old game-hour key a config still sets (its value is ignored).</summary>
        private static void WarnRetiredRecreation(DynamicProperties p)
        {
            for (int i = 0; i + 1 < RetiredRecreation.Length; i += 2)
                if (p.Values.ContainsKey(RetiredRecreation[i]))
                    ScLog.Warn(RetiredRecreationLine(RetiredRecreation[i], RetiredRecreation[i + 1], p.Values[RetiredRecreation[i]], RecreationMinutesOf(RetiredRecreation[i + 1])));
        }

        /// <summary>Round FT2, pure: the warning for an old game-hour key.</summary>
        public static string RetiredRecreationLine(string oldKey, string newKey, string value, float now)
        {
            return "config " + oldKey + "=" + value + " is no longer read (round FT2: recreation lasts real minutes of play, not game hours) - ignored; set "
                   + newKey + " instead (now " + now.ToString("0.##", CultureInfo.InvariantCulture) + " real minutes)";
        }

        private static float RecreationMinutesOf(string key)
        {
            return key == "GameNightMinutes" ? GameNightMinutes : key == "PoolMinutes" ? PoolMinutes : CardNightMinutes;
        }

        /// <summary>Round LG1: the config log line (round FT2: the real minutes).</summary>
        private static string RecreationLine()
        {
            Func<float, string> m = f => f.ToString("0.##", CultureInfo.InvariantCulture);
            return "cap " + (RecreationMoraleCap > 0 ? "+" + RecreationMoraleCap : "none") + ", game night and card night need " + RecreationMinResidents + " resident(s) at home"
                   + "; game night +" + GameNightMorale + " for " + m(GameNightMinutes) + " real min (" + GameConsoleBlocks.Count + " console prefix(es), a lit TV within " + GameNightTvDistance + ")"
                   + "; pool +" + PoolMorale + " for " + m(PoolMinutes) + " real min (" + PoolTableBlocks.Count + " table prefix(es), " + PoolMinResidents + " residents, the winner +" + PoolWinnerMood
                   + " mood for as long)"
                   + "; card night +" + CardNightMorale + " for " + m(CardNightMinutes) + " real min, started " + CardNightFromHour + ":00 to " + CardNightToHour + ":00 (" + CardNightItems.Count
                   + " item(s), Lounge level " + CardNightLoungeLevel + "); each once a game day";
        }
    }
}
