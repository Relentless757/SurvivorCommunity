using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FA3a (2026-12-02; FACILITIES_PLAN.md section 2f, decisions 4, 12, 13, 22, 23): the Gym.
    ///  - Pieces (FA1's framework, ScFacilityKinds): vanilla gym equipment (GymBlocks: the weight bar, the bench press, the
    ///    treadmill; placed with SC's scGymEquipmentHelper, crafted at a workbench). Any piece anchors the site (GymRadius sideways,
    ///    FacilitySpan up or down); levels 1, 2, 3 at GymLevelPieces (1, 2, 3) pieces. Level 1 is free, 2 and 3 are bought with
    ///    FA1's TryUpgrade, each with its kit. Vanilla's pickup rule stays (decision 13: break it to take it back).
    ///  - The rollover (ScStockpile.DailyConsume, after Wits): every resident at home - status Resident (not on a run, not following
    ///    a player) and not missing - gets GymFightingXp (2/4/6) Fighting XP at the level that works, x(1 + GymBonus: the best
    ///    Fitness member at home, FitnessGymPerStar a star), x Brawler (gymxp=1.5); the trainer earns LifeSkillUseXp for it.
    ///  - Sparring day (the tab's action, decision 12): SparringFood food, once a day (facday=gym:D, ScFacDay), and the
    ///    SparringMembers residents at home with the least Fighting get +SparringXp Fighting XP each, with the same multipliers.
    /// No save key of its own besides facday=: the pieces are in facpieces=, the level bought in faclevels=gym:N (an older build skips
    /// the unknown kind and keeps the level).
    /// </summary>
    public static class ScGym
    {
        public const string Id = "gym";
        public const string KindGear = "gymgear";

        private static byte gearKind;
        private static int daysTrained, sparDays;

        /// <summary>ScFacilityKinds' static constructor: the Gym's kind and facility (before the first world loads).</summary>
        internal static void Register()
        {
            gearKind = ScFacilityKinds.RegisterKind(new FacKind
            {
                Id = KindGear, Facility = Id, Anchor = true, Names = () => ScConfig.GymBlocks, Excludes = () => ScConfig.GymBlocksExclude,
                OneKey = "scFacKindGym1", ManyKey = "scFacKindGymN",
            });
            ScFacilityKinds.RegisterFacility(new FacDef
            {
                Id = Id, NameKey = "scUiFacGym", Icon = "ui_game_symbol_muscle", Bounded = true, Levels = true,
                Radius = () => ScConfig.GymRadius, Span = () => ScConfig.FacilitySpan,
                MaxLevel = () => Math.Min(ScConfig.GymLevelPieces.Length, ScConfig.FacilityLevelCost.Length + 1),
                Allowed = c => ScFacilityKinds.LevelFrom(c != null && c.Length > 0 ? c[0] : 0, ScConfig.GymLevelPieces),
                KindIdx = new[] { gearKind },
                Kit = level => level == 2 ? ScConfig.GymKit2 : level == 3 ? ScConfig.GymKit3 : null,
                Checklist = s => Checklist(s),
            });
        }

        public static byte GearKind { get { return gearKind; } }

        public static void Reset()
        {
            daysTrained = 0;
            sparDays = 0;
        }

        /// <summary>The level that works now (0: no gym). Any machine (a client: its copy).</summary>
        public static int Level() { return ScFacilityKinds.Effective(Id); }

        // ------------------------------------------------------------------ XP (pure) ----

        /// <summary>The table's value at a level (table[level - 1], the last one past its end; 0 below level 1).</summary>
        public static int XpAt(int level, int[] table)
        {
            if (level < 1 || table == null || table.Length == 0) return 0;
            return Math.Max(0, table[Math.Min(level, table.Length) - 1]);
        }

        /// <summary>A trainer's or an instructor's multiplier: 1 + perStar per star (at most 7 stars; 1 with none).</summary>
        public static float BonusMult(int stars, float perStar)
        {
            if (stars <= 0 || perStar <= 0f) return 1f;
            return 1f + perStar * Math.Min(Member.MaxStars, stars);
        }

        /// <summary>The XP one resident gets: baseXp x the trainer's multiplier x her trait's (Brawler, Gun Nut); 0 with none.</summary>
        public static float XpFor(int baseXp, float bonusMult, float traitMult)
        {
            if (baseXp <= 0) return 0f;
            return baseXp * Math.Max(0f, bonusMult) * Math.Max(0f, traitMult);
        }

        /// <summary>A resident at home for the training: status Resident (not on a run, not following, not on the way) and not missing.</summary>
        public static bool AtHome(Member m)
        {
            return m != null && m.Status == MemberStatus.Resident && !ScMissing.IsMissing(m);
        }

        /// <summary>The trainer's multiplier now: the best Fitness member at home (1 with none). who: her, or null.</summary>
        public static float TrainerMult(out Member who)
        {
            float bonus = ScLifeSkills.GymBonus(out who);
            return 1f + bonus;
        }

        // ------------------------------------------------------------------ the rollover ----

        /// <summary>
        /// Server, the rollover (ScStockpile.DailyConsume, after Wits; the community in scope): the Gym's Fighting XP for every
        /// resident at home, and the trainer's own XP for it. A line in the day's summary when anyone trained.
        /// </summary>
        public static void Daily(int day, StringBuilder summary)
        {
            try
            {
                int lv = Level();
                int baseXp = XpAt(lv, ScConfig.GymFightingXp);
                if (lv <= 0 || baseXp <= 0) return;
                Member trainer;
                float mult = TrainerMult(out trainer);
                int n = 0;
                foreach (Member m in ScRegistry.Members.Values)
                {
                    if (!AtHome(m)) continue;
                    ScSkills.AddXp(m, Skill.Fighting, XpFor(baseXp, mult, ScTraitEffects.GymXpMult(m)));
                    n++;
                }
                if (n == 0) return;
                daysTrained++;
                if (trainer != null) ScLifeSkills.OnGymTrained(trainer);
                if (summary != null)
                {
                    if (summary.Length > 0) summary.Append(' ');
                    summary.Append(string.Format(Localization.Get("scDailyGym"), n, Math.Max(1, (int)Math.Round(baseXp * mult))));
                }
                ScLog.Out("gym: level " + lv + " trained " + n + " resident(s) at home, +" + baseXp + " Fighting XP x" + mult.ToString("0.##", CultureInfo.InvariantCulture)
                          + (trainer != null ? " (trainer " + trainer.Name + ")" : "") + " (day " + day + ")");
            }
            catch (Exception e)
            {
                ScLog.Once("gym-daily", e);
            }
        }

        // ------------------------------------------------------------------ Sparring day ----

        /// <summary>
        /// Pure: who spars - the residents in pool who can still learn Fighting, the lowest Fighting level first, then the least
        /// Fighting XP, then the lowest id; at most n.
        /// </summary>
        public static List<Member> Lowest(IEnumerable<Member> pool, int n)
        {
            var o = new List<Member>();
            if (pool == null || n <= 0) return o;
            foreach (Member m in pool)
                if (m != null && m.Skill(Skill.Fighting).Level < Member.MaxStars) o.Add(m);
            o.Sort((a, b) =>
            {
                SkillState sa = a.Skill(Skill.Fighting), sb = b.Skill(Skill.Fighting);
                int s = sa.Level.CompareTo(sb.Level);
                if (s != 0) return s;
                s = sa.Xp.CompareTo(sb.Xp);
                return s != 0 ? s : a.Id.CompareTo(b.Id);
            });
            if (o.Count > n) o.RemoveRange(n, o.Count - n);
            return o;
        }

        /// <summary>The residents who would spar now (the community in scope; a client: its copy).</summary>
        public static List<Member> Sparrers()
        {
            var pool = new List<Member>();
            if (ScRegistry.Ready) foreach (Member m in ScRegistry.Members.Values) if (AtHome(m)) pool.Add(m);
            return Lowest(pool, ScConfig.SparringMembers);
        }

        /// <summary>Why Sparring day cannot be held now, as a finished line; null = it can. A read (a client asks its copy).</summary>
        public static string WhyNotSparring()
        {
            if (!ScRegistry.Ready || !ScRegistry.Community.HasHome) return Localization.Get("scNeedHome");
            Community c = ScRegistry.Community;
            if (ScFacDay.UsedOn(c, Id, ScCommunity.Today)) return Localization.Get("scSparDoneToday");
            if (ScConfig.SparringNeedsGym && Level() <= 0) return Localization.Get("scSparNeedsGym");
            if (ScConfig.SparringMembers <= 0 || ScConfig.SparringXp <= 0) return Localization.Get("scSparOff");
            int have = c.Get(Resource.Food);
            if (have < ScConfig.SparringFood) return string.Format(Localization.Get("scSparNoFood"), ScConfig.SparringFood, have);
            if (Sparrers().Count == 0) return Localization.Get("scSparNobody");
            return null;
        }

        /// <summary>
        /// The tab's Sparring day (the server, for the player who pressed; facility.do): the food, today's mark, and the XP for the
        /// residents at home with the least Fighting. The trainer earns LifeSkillUseXp for it.
        /// </summary>
        public static bool HoldSparring(EntityPlayer player, out string message)
        {
            message = null;
            if (!ScCommunity.IsHost || !ScRegistry.Loaded) { message = Localization.Get("scHostOnly"); return false; }
            message = WhyNotSparring();
            if (message != null) return false;
            try
            {
                Community c = ScRegistry.Community;
                List<Member> who = Sparrers();
                Member trainer;
                float mult = TrainerMult(out trainer);
                c.Add(Resource.Food, -ScConfig.SparringFood);
                ScFacDay.Mark(c, Id, ScCommunity.Today);
                var names = new List<string>();
                foreach (Member m in who)
                {
                    ScSkills.AddXp(m, Skill.Fighting, XpFor(ScConfig.SparringXp, mult, ScTraitEffects.GymXpMult(m)));
                    names.Add(m.Name);
                }
                sparDays++;
                if (trainer != null) ScLifeSkills.OnGymTrained(trainer);
                ScRegistry.SaveAtomic();
                message = string.Format(Localization.Get("scSparHeld"), string.Join(", ", names.ToArray()), Math.Max(1, (int)Math.Round(ScConfig.SparringXp * mult)),
                                        ScConfig.SparringFood);
                ScLog.Out("gym: sparring day - " + string.Join(", ", names.ToArray()) + " +" + ScConfig.SparringXp + " Fighting XP x" + mult.ToString("0.##", CultureInfo.InvariantCulture)
                          + ", " + ScConfig.SparringFood + " food" + (player != null ? " (by " + player.EntityName + ")" : "") + (trainer != null ? ", trainer " + trainer.Name : ""));
                return true;
            }
            catch (Exception e)
            {
                ScLog.Once("gym-sparring", e);
                message = Localization.Get("scInternal");
                return false;
            }
        }

        // ------------------------------------------------------------------ the checklist HUD ----

        /// <summary>The checklist rows now (XUiC_ScFacilityHud through FacDef.Checklist). Any machine: a client reads its copy.</summary>
        public static List<FacCheck> Checklist(FacState s)
        {
            int have = ScRegistry.Ready ? ScRegistry.Community.Get(Resource.Materials) : 0;
            return ChecklistFor(s, ScFacilityKinds.Bought(Id), ScFacilityKinds.Top(Id), have);
        }

        /// <summary>
        /// The rows for a state, the level bought, the top and the stockpile's materials: the equipment the target level needs, buying it
        /// when it is above the level bought, and the equipment too far away to count; at the top, "Top level reached".
        /// </summary>
        public static List<FacCheck> ChecklistFor(FacState s, int bought, int top, int materials)
        {
            var o = new List<FacCheck>();
            int target = ScLounge.Target(bought, s.Allowed, top);
            int[] steps = ScConfig.GymLevelPieces;
            if (target <= 0) o.Add(new FacCheck(Localization.Get("scUiFacTopLevel"), FacCheck.Done));
            else
            {
                int want = steps != null && target <= steps.Length ? steps[target - 1] : 0;
                o.Add(new FacCheck(string.Format(Localization.Get("scFacHudGym"), target, s.InSite, want), s.InSite >= want ? FacCheck.Done : FacCheck.Todo));
                if (target > Math.Max(1, bought))
                    o.Add(new FacCheck(string.Format(Localization.Get("scFacHudBuy"), target, ScFacilityKinds.CostOf(target), materials), FacCheck.Todo));
            }
            string far = ScFacilityKinds.CountsText(Id, s.Out);
            if (far.Length > 0) o.Add(new FacCheck(string.Format(Localization.Get("scFacHudFar"), far), FacCheck.Note));
            return o;
        }

        /// <summary>sc facility's Gym line.</summary>
        public static string ConsoleLine()
        {
            int lv = Level();
            Member trainer;
            float mult = TrainerMult(out trainer);
            return "gym: level " + lv + " gives +" + XpAt(lv, ScConfig.GymFightingXp) + " Fighting XP a day to each resident at home, x"
                   + mult.ToString("0.##", CultureInfo.InvariantCulture) + (trainer != null ? " (trainer " + trainer.Name + ")" : " (no trainer at home)")
                   + "; sparring " + (ScFacDay.UsedToday(Id) ? "held today" : WhyNotSparring() == null ? "ready" : "not now") + "; this session: " + daysTrained
                   + " training day(s), " + sparDays + " sparring day(s)";
        }
    }
}
