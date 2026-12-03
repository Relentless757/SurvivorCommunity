using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FA1 (2026-12-01; FACILITIES_PLAN.md section 2e, decisions 10 -> 41 and 11): the Lounge. Seats (LoungeBlocks) and SC's
    /// powered TVs that are switched on (LoungeTvBlocks: vanilla TV models on vanilla's PoweredLight class) make it; any seat
    /// anchors its site (LoungeRadius sideways, FacilitySpan up or down), and only the best site counts (ScFacilityKinds.Pick).
    /// Levels at LoungeLevelPieces (2, 4, 8) pieces in the site; level 1 is free, 2 and 3 are bought (ScFacilityKinds.TryUpgrade),
    /// ahead of the room too, each with its seats (LoungeKit2 / LoungeKit3). Standing in the room shows the checklist (Checklist).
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

        // ------------------------------------------------------------------ the checklist HUD (user decision 2026-12-01) ----

        /// <summary>
        /// The level the checklist works toward: the bought level while the room does not reach it (its needs first), else the next
        /// one while there is one; 0 at the top with the room reaching it.
        /// </summary>
        public static int Target(int bought, int allowed, int top)
        {
            int level = ScFacilityKinds.EffectiveLevel(bought, allowed, top);
            if (level < Math.Max(1, bought)) return Math.Max(1, bought);
            return bought < top ? bought + 1 : 0;
        }

        /// <summary>The checklist rows now (XUiC_ScFacilityHud through FacDef.Checklist). Any machine: a client reads its copy.</summary>
        public static List<FacCheck> Checklist(FacState s)
        {
            int have = ScRegistry.Ready ? ScRegistry.Community.Get(Resource.Materials) : 0;
            return ChecklistFor(s, ScFacilityKinds.Bought(Id), ScFacilityKinds.Top(Id), have);
        }

        /// <summary>
        /// The rows for a state, the level bought, the top and the stockpile's materials (pure but for the words): the pieces the
        /// target level needs (seats and TVs that are on, in the room), buying it when it is above the level bought, the room's TVs that
        /// are off, and the pieces too far away to count; at the top, "Top level reached".
        /// </summary>
        public static List<FacCheck> ChecklistFor(FacState s, int bought, int top, int materials)
        {
            var o = new List<FacCheck>();
            int target = Target(bought, s.Allowed, top);
            int[] steps = ScConfig.LoungeLevelPieces;
            if (target <= 0) o.Add(new FacCheck(Localization.Get("scUiFacTopLevel"), FacCheck.Done));
            else
            {
                int want = steps != null && target <= steps.Length ? steps[target - 1] : 0;
                o.Add(new FacCheck(string.Format(Localization.Get("scFacHudPieces"), target, s.InSite, want), s.InSite >= want ? FacCheck.Done : FacCheck.Todo));
                if (target > Math.Max(1, bought))
                {
                    int cost = ScFacilityKinds.CostOf(target);
                    o.Add(new FacCheck(string.Format(Localization.Get("scFacHudBuy"), target, cost, materials), FacCheck.Todo));
                }
            }
            FacDef d = ScFacilityKinds.Def(Id);
            int tv = d != null ? Array.IndexOf(d.KindIdx, ScFacilityKinds.Kind(ScFacilityKinds.KindTv).Index) : -1;
            if (tv >= 0)
            {
                int on = tv < s.In.Length ? s.In[tv] : 0, off = tv < s.OffIn.Length ? s.OffIn[tv] : 0;   // part 3 (review fix 5): the TVs off in this room only
                if (on + off > 0) o.Add(new FacCheck(string.Format(Localization.Get("scFacHudTvs"), on, on + off), off == 0 ? FacCheck.Done : FacCheck.Todo));
            }
            string far = ScFacilityKinds.CountsText(Id, s.Out);
            if (far.Length > 0) o.Add(new FacCheck(string.Format(Localization.Get(s.Custom ? "scFacHudOutside" : "scFacHudFar"), far), FacCheck.Note));
            return o;
        }
    }
}
