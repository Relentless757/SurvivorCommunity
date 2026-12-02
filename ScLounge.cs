using System;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FA1 (2026-12-01; FACILITIES_PLAN.md section 2e, decisions 10 -> 41 and 11): the Lounge. Seats (LoungeBlocks) and SC's
    /// powered TVs that are switched on (LoungeTvBlocks: vanilla TV models on vanilla's PoweredLight class) make it; any seat
    /// anchors its site (LoungeRadius sideways, FacilitySpan up or down), and only the best site counts (ScFacilityKinds.Pick).
    /// Levels at LoungeLevelPieces (2, 4, 8) pieces in the site; level 1 is free, 2 and 3 are bought (ScFacilityKinds.TryUpgrade).
    /// Its morale part is LoungeMorale (2/4/6) at the level that works, times ScLifeSkills.LoungeMoraleMult (Entertainment: 1 +
    /// EntertainmentLoungePerStar per star of the best entertainer at home), rounded half up. The round of drinks is the Lounge's
    /// now, and needs one (decision 11: ScActivities.WhyNotDrinks).
    /// </summary>
    public static class ScLounge
    {
        public const string Id = ScFacilityKinds.Lounge;

        /// <summary>The level that works now (0: no lounge). Any machine (a client: its copy).</summary>
        public static int Level() { return ScFacilityKinds.Effective(Id); }

        /// <summary>The base has a Lounge (its site allows level 1): the round of drinks can be poured.</summary>
        public static bool Has() { return Level() >= 1; }

        /// <summary>The morale at a level with a multiplier: LoungeMorale[level], times mult, rounded half up; 0 below level 1.</summary>
        public static int MoraleAt(int level, float mult)
        {
            int[] m = ScConfig.LoungeMorale;
            if (level < 1 || m == null || m.Length == 0) return 0;
            int b = m[Math.Min(level, m.Length) - 1];
            return (int)Math.Floor(b * Math.Max(0f, mult) + 0.5 + 1e-4);
        }

        /// <summary>The Lounge's morale part now (server; a client reads the server's from ScMorale.Compute).</summary>
        public static int Morale()
        {
            int lv = Level();
            return lv > 0 ? MoraleAt(lv, ScLifeSkills.LoungeMoraleMult()) : 0;
        }
    }
}
