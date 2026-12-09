using System;
using System.Globalization;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FB2 (2026-12-08, FACILITY_BONUSES_PLAN.md 2.3-2.6 and 2.11): the config keys of the Firing Range's and the Fighting
    /// Gym's passive bonuses (ScFacilityBonus). Config/blocks.xml, block ConfigSurvivorCommunity, right after the FB1 keys; each
    /// key is commented there. Every bonus is a number and 0 turns that bonus off. The XP bonuses are fractions (0.25 = +25%).
    /// </summary>
    public static partial class ScConfig
    {
        /// <summary>Range level 1 and up: members' Shooting XP x(1 + this).</summary>
        public static float RangeShootingXpBonus = 0.25f;
        /// <summary>Range level 1 and up: members' Wits XP x(1 + this).</summary>
        public static float RangeWitsXpBonus = 0.15f;
        /// <summary>Range level 1 and up: the player's XP from kills with a ranged weapon, +this (PlayerExpGain).</summary>
        public static float RangeKillXpBonus = 0.25f;
        /// <summary>Range level 1 and up: the player's looting XP, +this (vanilla's PlayerExpGain).</summary>
        public static float RangeLootXpBonus = 0.15f;
        /// <summary>Range level 1 and up: the cvar sc_fac_xpguns on the player, for other mods' gun skills.</summary>
        public static float RangeSkillXpBonus = 0.15f;
        /// <summary>Range level 1 and up: the cvar sc_fac_xploot on the player, for other mods' looting skill.</summary>
        public static float RangeLootSkillXpBonus = 0.15f;
        /// <summary>Gym level 1 and up: members' Fighting XP x(1 + this).</summary>
        public static float GymFightingXpBonus = 0.25f;
        /// <summary>Gym level 1 and up: the player's XP from kills with a melee weapon, a tool or bare hands, +this.</summary>
        public static float GymKillXpBonus = 0.25f;
        /// <summary>Gym level 1 and up: the cvar sc_fac_xpmelee on the player, for other mods' melee skills.</summary>
        public static float GymSkillXpBonus = 0.15f;
        /// <summary>Gym level 1 and up: every member's max health +this (after her Cardio stars' bonus).</summary>
        public static int GymMemberHealth = 20;
        /// <summary>Gym level 1 and up: the player's max health +this.</summary>
        public static int GymPlayerHealth = 5;
        /// <summary>The Gym level the next three bonuses need (a level above the Gym's top: never).</summary>
        public static int GymBonusLevel2 = 2;
        /// <summary>Gym level GymBonusLevel2 and up: members' Cardio XP x(1 + this).</summary>
        public static float GymCardioXpBonus = 0.25f;
        /// <summary>Gym level GymBonusLevel2 and up: the cvar sc_fac_xpbody on the player, for other mods' body skills.</summary>
        public static float GymBodyXpBonus = 0.15f;
        /// <summary>Gym level GymBonusLevel2 and up: this share of injuries is avoided, by members and players (0-0.9).</summary>
        public static float GymInjuryCut = 0.2f;

        /// <summary>
        /// Round FB2 fix F1: +1 at every reset and parse of these keys (a config load), so ScFacilityBonus.Tick stamps the players
        /// again when a setting may have changed, without comparing the values every second.
        /// </summary>
        public static int FacilityBonusConfigs;

        private static void ResetFacilityBonus()
        {
            FacilityBonusConfigs++;
            RangeShootingXpBonus = 0.25f;
            RangeWitsXpBonus = 0.15f;
            RangeKillXpBonus = 0.25f;
            RangeLootXpBonus = 0.15f;
            RangeSkillXpBonus = 0.15f;
            RangeLootSkillXpBonus = 0.15f;
            GymFightingXpBonus = 0.25f;
            GymKillXpBonus = 0.25f;
            GymSkillXpBonus = 0.15f;
            GymMemberHealth = 20;
            GymPlayerHealth = 5;
            GymBonusLevel2 = 2;
            GymCardioXpBonus = 0.25f;
            GymBodyXpBonus = 0.15f;
            GymInjuryCut = 0.2f;
        }

        private static void ParseFacilityBonus(DynamicProperties p)
        {
            FacilityBonusConfigs++;
            ParseBonus(p, "RangeShootingXpBonus", ref RangeShootingXpBonus, 10f);
            ParseBonus(p, "RangeWitsXpBonus", ref RangeWitsXpBonus, 10f);
            ParseBonus(p, "RangeKillXpBonus", ref RangeKillXpBonus, 10f);
            ParseBonus(p, "RangeLootXpBonus", ref RangeLootXpBonus, 10f);
            ParseBonus(p, "RangeSkillXpBonus", ref RangeSkillXpBonus, 10f);
            ParseBonus(p, "RangeLootSkillXpBonus", ref RangeLootSkillXpBonus, 10f);
            ParseBonus(p, "GymFightingXpBonus", ref GymFightingXpBonus, 10f);
            ParseBonus(p, "GymKillXpBonus", ref GymKillXpBonus, 10f);
            ParseBonus(p, "GymSkillXpBonus", ref GymSkillXpBonus, 10f);
            ParseInt(p, "GymMemberHealth", ref GymMemberHealth, 0, 1000);
            ParseInt(p, "GymPlayerHealth", ref GymPlayerHealth, 0, 1000);
            ParseInt(p, "GymBonusLevel2", ref GymBonusLevel2, 1, 10);
            ParseBonus(p, "GymCardioXpBonus", ref GymCardioXpBonus, 10f);
            ParseBonus(p, "GymBodyXpBonus", ref GymBodyXpBonus, 10f);
            ParseBonus(p, "GymInjuryCut", ref GymInjuryCut, 0.9f);
        }

        /// <summary>ParseFloat within [0, max]; a value that is not a number (NaN) keeps what was there, with a warning.</summary>
        private static void ParseBonus(DynamicProperties p, string key, ref float v, float max)
        {
            float was = v;
            ParseFloat(p, key, ref v, 0f, max);
            if (float.IsNaN(v) || float.IsInfinity(v))
            {
                ScLog.Warn("config " + key + " is not a number, keeping " + was.ToString(CultureInfo.InvariantCulture));
                v = was;
            }
        }

        /// <summary>The config log line.</summary>
        private static string FacilityBonusLine()
        {
            Func<float, string> f = x => x.ToString("0.###", CultureInfo.InvariantCulture);
            return "range (level 1+): members Shooting XP +" + f(RangeShootingXpBonus) + ", Wits XP +" + f(RangeWitsXpBonus)
                   + "; player ranged kill XP +" + f(RangeKillXpBonus) + ", looting XP +" + f(RangeLootXpBonus) + "; other mods' cvars guns "
                   + f(RangeSkillXpBonus) + ", looting " + f(RangeLootSkillXpBonus) + ". gym (level 1+): members Fighting XP +"
                   + f(GymFightingXpBonus) + ", max health +" + GymMemberHealth + "; player melee/tool kill XP +" + f(GymKillXpBonus)
                   + ", max health +" + GymPlayerHealth + "; other mods' cvar melee " + f(GymSkillXpBonus) + ". gym (level "
                   + GymBonusLevel2 + "+): members Cardio XP +" + f(GymCardioXpBonus) + "; injuries avoided " + f(GymInjuryCut)
                   + " (members and player); other mods' cvar body " + f(GymBodyXpBonus);
        }
    }
}
