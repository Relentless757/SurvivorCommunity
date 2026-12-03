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
    /// Round GY2 (2026-12-02; FACILITIES_PLAN.md revision 9, decisions 83, 84): a skill per piece. Three kinds - gymgear (GymBlocks,
    /// strength: Fighting), gymcardio (GymCardioBlocks, the treadmill: Cardio) and gymbag (GymBagBlocks, a punching bag: both, half
    /// and half; SC's scPunchingBag since round PB1). The level counts pieces of any kind; the day's XP is split by the site's mix (Split)
    /// in whole numbers before AddXp. The trainer's multiplier works on both skills, Brawler only on Fighting; Sparring stays
    /// Fighting. A star gained re-stamps her cvars at once. An older build reading facpieces= skips the two new kind words (those
    /// pieces wait for its next scan); faclv= skips unknown kinds by name, so an older client shows the strength pieces only.
    /// </summary>
    public static class ScGym
    {
        public const string Id = "gym";
        public const string KindGear = "gymgear", KindCardio = "gymcardio", KindBag = "gymbag";
        /// <summary>Round GY2: the share of a punching bag's XP that goes to Fighting (the rest to Cardio).</summary>
        public const float BagFightingShare = 0.5f;

        private static byte gearKind, cardioKind, bagKind;
        private static int daysTrained, sparDays;

        /// <summary>ScFacilityKinds' static constructor: the Gym's kind and facility (before the first world loads).</summary>
        internal static void Register()
        {
            // round GY2: the cardio and bag kinds first - KindOf is first-match, so a config whose GymBlocks still lists the treadmill
            // (FA3a's default) still reads it as cardio
            cardioKind = ScFacilityKinds.RegisterKind(new FacKind
            {
                Id = KindCardio, Facility = Id, Anchor = true, Names = () => ScConfig.GymCardioBlocks, Excludes = () => ScConfig.GymBlocksExclude,
                OneKey = "scFacKindGymCardio1", ManyKey = "scFacKindGymCardioN",
            });
            bagKind = ScFacilityKinds.RegisterKind(new FacKind
            {
                Id = KindBag, Facility = Id, Anchor = true, Names = () => ScConfig.GymBagBlocks, Excludes = () => ScConfig.GymBlocksExclude,
                OneKey = "scFacKindGymBag1", ManyKey = "scFacKindGymBagN",
            });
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
                Allowed = c => ScFacilityKinds.LevelFrom(Pieces(c), ScConfig.GymLevelPieces),     // round GY2: pieces of any kind
                KindIdx = new[] { gearKind, cardioKind, bagKind },                                // FacState's per-kind order: Strength, Cardio, Bag
                Kit = level => level == 2 ? ScConfig.GymKit2 : level == 3 ? ScConfig.GymKit3 : null,
                Checklist = s => Checklist(s),
            });
        }

        public static byte GearKind { get { return gearKind; } }
        public static byte CardioKind { get { return cardioKind; } }
        public static byte BagKind { get { return bagKind; } }

        /// <summary>Round GY2: the slots of the Gym's per-kind arrays (FacState.In and the rest).</summary>
        public const int SlotStrength = 0, SlotCardio = 1, SlotBag = 2;

        /// <summary>Round GY2: every piece in a per-kind array.</summary>
        public static int Pieces(int[] c)
        {
            int n = 0;
            if (c != null) foreach (int v in c) n += Math.Max(0, v);
            return n;
        }

        /// <summary>A per-kind array's slot (0 past its end).</summary>
        public static int Slot(int[] c, int i) { return c != null && i >= 0 && i < c.Length ? Math.Max(0, c[i]) : 0; }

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

        /// <summary>
        /// Round GY2 (decision 84), pure: a day's whole XP split by the site's mix - Fighting gets total x (strength + half the bags) /
        /// pieces, rounded half up, and Cardio the rest, so the two always add up to total. No pieces: all Fighting (FA3a's rule).
        /// </summary>
        public static void Split(int total, int strength, int cardio, int bags, out int fighting, out int cardioXp)
        {
            fighting = 0;
            cardioXp = 0;
            if (total <= 0) return;
            strength = Math.Max(0, strength);
            cardio = Math.Max(0, cardio);
            bags = Math.Max(0, bags);
            long pieces = (long)strength + cardio + bags;
            if (pieces <= 0) { fighting = total; return; }
            // Fighting = total x (2 x strength + bags) / (2 x pieces), rounded half up, in whole numbers (no float drift)
            long num = (long)total * (2L * strength + bags), den = 2L * pieces;
            fighting = (int)Math.Min(total, (2L * num + den) / (2L * den));
            cardioXp = total - fighting;
        }

        /// <summary>Round GY2: Split over a FacState's pieces in the site (In: Strength, Cardio, Bag).</summary>
        public static void Split(int total, int[] inSite, out int fighting, out int cardioXp)
        {
            Split(total, Slot(inSite, SlotStrength), Slot(inSite, SlotCardio), Slot(inSite, SlotBag), out fighting, out cardioXp);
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
                int fight, cardio;
                Split(baseXp, ScFacilityKinds.State(Id).In, out fight, out cardio);     // round GY2: by the site's mix
                Member trainer;
                float mult = TrainerMult(out trainer);
                int n = 0;
                foreach (Member m in ScRegistry.Members.Values)
                {
                    if (!AtHome(m)) continue;
                    Grant(m, fight, cardio, mult);
                    n++;
                }
                if (n == 0) return;
                daysTrained++;
                if (trainer != null) ScLifeSkills.OnGymTrained(trainer);
                if (summary != null)
                {
                    if (summary.Length > 0) summary.Append(' ');
                    summary.Append(string.Format(Localization.Get("scDailyGym"), n, XpText(Shown(fight, mult), Shown(cardio, mult))));
                }
                ScLog.Out("gym: level " + lv + " trained " + n + " resident(s) at home, +" + fight + " Fighting +" + cardio + " Cardio XP x"
                          + mult.ToString("0.##", CultureInfo.InvariantCulture) + (trainer != null ? " (trainer " + trainer.Name + ")" : "") + " (day " + day + ")");
            }
            catch (Exception e)
            {
                ScLog.Once("gym-daily", e);
            }
        }

        /// <summary>
        /// Round GY2: one resident's gym XP - fighting x the trainer x Brawler as Fighting, cardio x the trainer as Cardio (a part of
        /// 0 grants nothing); a star gained re-stamps her cvars at once. Server.
        /// </summary>
        public static void Grant(Member m, int fighting, int cardio, float trainerMult)
        {
            if (m == null) return;
            bool star = false;
            if (fighting > 0) star |= ScSkills.AddXp(m, Skill.Fighting, XpFor(fighting, trainerMult, ScTraitEffects.GymXpMult(m)));
            if (cardio > 0) star |= ScSkills.AddXp(m, Skill.Cardio, XpFor(cardio, trainerMult, 1f));
            if (star) Stamp(m);
        }

        /// <summary>Round GY2: her new star's levels on her body at once (the body may be unloaded: then the next relink stamps them).</summary>
        internal static void Stamp(Member m)
        {
            try
            {
                EntityAlive npc = m != null ? ScCommunity.FindNpc(m.Id) : null;
                if (npc != null && !npc.IsDead()) ScSkills.StampCvars(m, npc);
            }
            catch (Exception e)
            {
                ScLog.Once("gym-stamp", e);
            }
        }

        /// <summary>An XP figure as shown: x the trainer, rounded (0 stays 0, any other at least 1).</summary>
        public static int Shown(int xp, float mult) { return xp <= 0 ? 0 : Math.Max(1, (int)Math.Round(xp * Math.Max(0f, mult))); }

        /// <summary>Round GY2: "+4 Fighting, +2 Cardio" (a part of 0 left out; "+0 Fighting" when both are 0).</summary>
        public static string XpText(int fighting, int cardio)
        {
            var parts = new List<string>();
            if (fighting > 0) parts.Add(string.Format(Localization.Get("scGymXpFighting"), fighting));
            if (cardio > 0) parts.Add(string.Format(Localization.Get("scGymXpCardio"), cardio));
            if (parts.Count == 0) parts.Add(string.Format(Localization.Get("scGymXpFighting"), 0));
            return string.Join(", ", parts.ToArray());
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
                    if (ScSkills.AddXp(m, Skill.Fighting, XpFor(ScConfig.SparringXp, mult, ScTraitEffects.GymXpMult(m)))) Stamp(m);   // round GY2: the star at once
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
            if (far.Length > 0) o.Add(new FacCheck(string.Format(Localization.Get(s.Custom ? "scFacHudOutside" : "scFacHudFar"), far), FacCheck.Note));
            o.Add(new FacCheck(Localization.Get(Slot(s.In, SlotBag) > 0 || Slot(s.Out, SlotBag) > 0 ? "scFacHudGymTrainsBag" : "scFacHudGymTrains"), FacCheck.Note));   // round GY2
            return o;
        }

        /// <summary>sc facility's Gym line.</summary>
        public static string ConsoleLine()
        {
            int lv = Level();
            Member trainer;
            float mult = TrainerMult(out trainer);
            int fight, cardio;
            FacState s = ScFacilityKinds.State(Id);
            Split(XpAt(lv, ScConfig.GymFightingXp), s.In, out fight, out cardio);
            return "gym: level " + lv + " (" + Slot(s.In, SlotStrength) + " strength, " + Slot(s.In, SlotCardio) + " cardio, " + Slot(s.In, SlotBag) + " bag) gives +"
                   + fight + " Fighting +" + cardio + " Cardio XP a day to each resident at home, x"
                   + mult.ToString("0.##", CultureInfo.InvariantCulture) + (trainer != null ? " (trainer " + trainer.Name + ")" : " (no trainer at home)")
                   + "; sparring " + (ScFacDay.UsedToday(Id) ? "held today" : WhyNotSparring() == null ? "ready" : "not now") + "; this session: " + daysTrained
                   + " training day(s), " + sparDays + " sparring day(s)";
        }
    }
}
