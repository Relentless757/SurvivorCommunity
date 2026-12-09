using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FA3a (FACILITIES_PLAN.md sections 2f, 2g, 4d): the Facilities tab's Gym and Range rows, after the Lounge. Built from saved
    /// state and the server's derived figures (a client: its copy, faclv= and facday=), like the Lounge's. Four facts each (level,
    /// the pieces, the XP a day, the trainer or instructor); the Gym has Upgrade and Sparring day, the Range Upgrade and
    /// (round FA3b) Target practice. The rest - the rule, the lanes, what is too far, the next level, how practice works and
    /// today's bouts - is in the About text.
    /// </summary>
    public static partial class ScFacilityTab
    {
        public const string Gym = ScGym.Id, Range = ScRange.Id;

        // ------------------------------------------------------------------ the Gym ----

        private static void AddGym(List<FacilityEntry> into, EntityPlayer viewer)
        {
            Community c = ScRegistry.Community;
            string id = Gym;
            FacState s = ScFacilityKinds.State(id);
            int bought = ScFacilityKinds.Bought(id), top = ScFacilityKinds.Top(id);
            int level = ScFacilityKinds.WorkingLevel(id, bought, s.Allowed, top);   // round FB1: 0 while stopped
            Member trainer;
            float mult = ScGym.TrainerMult(out trainer);
            int xp = ScGym.XpAt(level, ScConfig.GymFightingXp);
            int fight, cardio;
            ScGym.Split(xp, s.In, out fight, out cardio);                                       // round GY2: by the site's mix
            string xpText = ScGym.XpText(ScGym.Shown(fight, mult), ScGym.Shown(cardio, mult));
            string tooFar = ScFacilityKinds.CountsText(id, s.Out);
            var e = new FacilityEntry
            {
                Key = Gym,
                Name = L("scUiFacGym"),
                Icon = "ui_game_symbol_muscle",
                Status = level > 0 ? Fmt("scUiFacGymRow", level, xpText) : L(s.HasSite ? "scUiFacGymSmall" : "scUiFacGymNone"),
                StatusColor = level > 0 ? Good : s.HasSite ? Warn : Off,
                Sub = tooFar.Length > 0 ? Fmt(s.Custom ? "scUiFacOutside" : "scUiFacTooFar", tooFar) : L("scUiFacGymSub"),
            };
            e.Fact("scUiFacLevel", LevelText(level, bought, top), level > 0 ? (level < bought ? Warn : Body) : bought > 1 ? Warn : Off);
            e.Fact("scUiFacGymPieces", s.OutTotal > 0 ? Fmt(s.Custom ? "scUiFacPiecesOutside" : "scUiFacPiecesFar", s.InSite, s.OutTotal) : N(s.InSite), s.OutTotal > 0 ? Warn : s.InSite > 0 ? Body : Off);
            e.Fact("scUiFacGymXp", level > 0 && xp > 0 ? Fmt("scUiFacGymXpEach", xpText) : L("scUiFacLevelNone"), level > 0 && xp > 0 ? Good : Off);
            e.Fact("scUiFacTrainer", trainer != null ? Fmt("scUiFacTrainerVal", trainer.Name, trainer.SpecLevel, Mathf01(mult)) : L("scUiFacNobodyHome"),
                   trainer != null ? Body : Off);

            var about = new StringBuilder();
            string bonus = ScFacilityBonus.TabLines(id);                   // round FB2: the Gym's bonuses first, as facts' colors
            if (bonus.Length > 0) about.Append(bonus).Append('\n');
            int[] steps = ScConfig.GymLevelPieces, gx = ScConfig.GymFightingXp;
            about.Append(Fmt("scUiFacGymAbout", ScConfig.GymRadius, ScConfig.FacilitySpan, At(steps, 0), At(steps, 1), At(steps, 2)));
            about.Append('\n').Append(L(ScGym.Slot(s.In, ScGym.SlotBag) > 0 || ScGym.Slot(s.Out, ScGym.SlotBag) > 0 ? "scUiFacGymTrainsBag" : "scUiFacGymTrains"));   // round GY2
            if (s.Custom) about.Append('\n').Append(ScFacilityArea.AboutText(s));      // round BX1: the area set by hand
            if (tooFar.Length > 0) about.Append('\n').Append(Fmt(s.Custom ? "scUiFacOutsideAbout" : "scUiFacGymFarAbout", tooFar));
            about.Append('\n').Append(GymNext(s, bought, top, c));
            about.Append('\n').Append(Fmt("scUiFacGymXpAbout", At(gx, 0), At(gx, 1), At(gx, 2), Mathf01(ScConfig.FitnessGymPerStar)));
            about.Append('\n').Append(Fmt("scUiFacSparAbout", ScConfig.SparringFood, ScConfig.SparringMembers, ScConfig.SparringXp))
                 .Append(' ').Append(L(ScFacDay.UsedToday(Gym) ? "scUiFacSparToday" : ScConfig.SparringNeedsGym ? "scUiFacSparNeedsGym" : "scUiFacSparAnywhere"));
            // round AS1: assigning a member, and who trains here now
            int[] sx = ScConfig.GymSessionXp;
            about.Append('\n').Append(Fmt("scUiFacGymAssignAbout", ScConfig.GymSessionMinutes, At(sx, 0), At(sx, 1), At(sx, 2)));
            string gymNow = ScTraining.NowLine(ScTraining.KindGym);
            if (gymNow.Length > 0) about.Append('\n').Append(gymNow);
            e.About = about.ToString();

            e.Actions.Add(new FacilityAction
            {
                Label = L("scUiFacUpgrade"),
                // the bought level shown is part of the id (the wells' rule): a second press never buys two levels
                Id = "scUiFacUpgrade@" + bought.ToString(CultureInfo.InvariantCulture),
                Ready = ScFacilityKinds.WhyNotUpgrade(id) == null,
                WhyNot = () => ScFacilityKinds.WhyNotUpgrade(id),
                Run = (EntityPlayer p, out string msg) => UpgradeWithKit(id, p, out msg),
            });
            e.Actions.Add(new FacilityAction
            {
                Label = L("scUiFacSparDo"),
                Id = "scUiFacSparDo",
                Ready = ScGym.WhyNotSparring() == null,
                WhyNot = ScGym.WhyNotSparring,
                Run = HoldSparring,
            });
            // round AS1: Assign - a member, then what she trains on a free piece (Fighting, Cardio, Both); picking one who trains stops her
            e.Actions.Add(new FacilityAction
            {
                Label = L("scUiFacTrainDo"),
                Id = "scUiFacTrainDo",
                Ready = ScTraining.WhyNotGym() == null,
                WhyNot = ScTraining.WhyNotGym,
                PickHint = L("scUiFacPickTrainGym"),
                Pick = (Member m, EntityPlayer p, out string msg) => TrainPick(ScTraining.GymPick, m, "", p, out msg),
                PickWith = (Member m, string choice, EntityPlayer p, out string msg) => TrainPick(ScTraining.GymPick, m, choice, p, out msg),
                Choices = ScTraining.GymChoices,
                PickState = ScTraining.PickState,
            });
            into.Add(e);
        }

        /// <summary>
        /// What the Gym's next step needs: first what the level bought still needs (a piece to start it, its pieces), then the next
        /// level - its materials, the pieces it works with and the equipment it gives (it can be bought before the gym is ready) - or the top.
        /// </summary>
        private static string GymNext(FacState s, int bought, int top, Community c)
        {
            int[] steps = ScConfig.GymLevelPieces;
            var sb = new StringBuilder();
            if (!s.HasSite) sb.Append(L("scUiFacGymNextFirst"));
            else if (s.Custom && !s.AnchorIn) sb.Append(ScFacilityArea.NeedsAnchorText(ScFacilityKinds.Def(Gym))).Append('.');   // review fix 5: an area set by hand with no equipment
            else if (s.Allowed < Math.Max(1, bought))
            {
                int want = Math.Max(1, bought);
                sb.Append(Fmt("scUiFacGymNeeds", want, At(steps, want - 1), s.InSite));
            }
            if (sb.Length > 0) sb.Append(' ');
            if (bought >= top) return sb.Append(L("scUiFacTopLevel")).ToString();
            int next = bought + 1, cost = ScFacilityKinds.CostOf(next), have = c.Get(Resource.Materials);
            sb.Append(Fmt("scUiFacGymNextBuy", next, cost, have, At(steps, next - 1)));
            string kit = ScFacilityKinds.KitText(Gym, next);
            if (kit.Length > 0) sb.Append(' ').Append(Fmt("scUiFacLevelKit", kit));
            return sb.ToString();
        }

        // round MP2's pattern: any player (the one who pressed, on the server); the tell reaches a remote one as a tooltip
        private static bool HoldSparring(EntityPlayer player, out string message)
        {
            bool ok = ScGym.HoldSparring(player, out message);
            if (ok && player != null) ScCommunity.Tell(player, message, "");
            return ok;
        }

        // ------------------------------------------------------------------ the Range ----

        private static void AddRange(List<FacilityEntry> into, EntityPlayer viewer)
        {
            Community c = ScRegistry.Community;
            string id = Range;
            int today = ScCommunity.Today;
            FacState s = ScFacilityKinds.State(id);
            int bought = ScFacilityKinds.Bought(id), top = ScFacilityKinds.Top(id);
            int level = ScFacilityKinds.WorkingLevel(id, bought, s.Allowed, top);   // round FB1: 0 while stopped
            Member instructor;
            float mult = ScRange.InstructorMult(out instructor);
            int xp = ScGym.XpAt(level, ScConfig.RangeShootingXp);
            int lanes = At(s.In, 0), noLane = At(s.Off, 0), far = At(s.Out, 0);
            bool waits = !ScRange.XpLive();       // decision 38: the XP needs a fired bout (round FA3b: none while RangePractice is off)
            var e = new FacilityEntry
            {
                Key = Range,
                Name = L("scUiFacRange"),
                Icon = "ui_game_symbol_marksmanship",
                Status = level > 0 ? Fmt("scUiFacRangeRow", level, lanes) : L(s.HasSite ? "scUiFacRangeSmall" : "scUiFacRangeNone"),
                StatusColor = level > 0 ? Good : s.HasSite ? Warn : Off,
                Sub = noLane > 0 ? Fmt("scUiFacRangeSubNoLane", noLane) : far > 0 ? Fmt(s.Custom ? "scUiFacOutside" : "scUiFacTooFar", ScFacilityKinds.CountsText(id, s.Out)) : L("scUiFacRangeSub"),
            };
            e.Fact("scUiFacLevel", LevelText(level, bought, top), level > 0 ? (level < bought ? Warn : Body) : bought > 1 ? Warn : Off);
            var extra = new List<string>();
            if (noLane > 0) extra.Add(Fmt("scUiFacRangeNoLanePart", noLane));
            if (far > 0) extra.Add(Fmt(s.Custom ? "scUiFacRangeOutsidePart" : "scUiFacRangeFarPart", far));
            e.Fact("scUiFacRangeTargets", extra.Count > 0 ? Fmt("scUiFacRangeTargetsMore", lanes, string.Join(", ", extra.ToArray())) : N(lanes),
                   extra.Count > 0 ? Warn : lanes > 0 ? Body : Off);
            string xpText;
            string xpColor;
            if (level <= 0 || xp <= 0) { xpText = L("scUiFacLevelNone"); xpColor = Off; }
            else if (waits) { xpText = L("scUiFacRangeXpLater"); xpColor = Warn; }
            else if (ScConfig.RangeXpNeedsBout) { xpText = Fmt("scUiFacRangeXpBout", Rounded(xp * mult)); xpColor = Good; }
            else { xpText = Fmt("scUiFacXpEach", Rounded(xp * mult)); xpColor = Good; }
            e.Fact("scUiFacRangeXp", xpText, xpColor);
            e.Fact("scUiFacInstructor", instructor != null ? Fmt("scUiFacInstructorVal", instructor.Name, instructor.SpecLevel, Mathf01(mult)) : L("scUiFacNobodyHome"),
                   instructor != null ? Body : Off);

            var about = new StringBuilder();
            string bonus = ScFacilityBonus.TabLines(id);                   // round FB2: the bonuses first, in facts' colors
            if (bonus.Length > 0) about.Append(bonus).Append('\n');
            int[] steps = ScConfig.RangeLevelTargets, rx = ScConfig.RangeShootingXp;
            about.Append(Fmt("scUiFacRangeAbout", ScConfig.RangeLaneMin, ScConfig.RangeLaneMax, ScConfig.RangeStandMin, ScConfig.RangeRadius, ScConfig.FacilitySpan,
                             At(steps, 0), At(steps, 1), At(steps, 2)));
            if (s.Custom) about.Append('\n').Append(ScFacilityArea.AboutText(s));      // round BX1: the area set by hand
            if (noLane > 0) about.Append('\n').Append(Fmt("scUiFacRangeNoLaneAbout", ScFacilityKinds.CountsText(id, s.Off)));
            if (far > 0) about.Append('\n').Append(Fmt(s.Custom ? "scUiFacOutsideAbout" : "scUiFacRangeFarAbout", ScFacilityKinds.CountsText(id, s.Out)));
            about.Append('\n').Append(RangeNext(s, bought, top, c));
            about.Append('\n').Append(Fmt(ScConfig.RangeXpNeedsBout ? "scUiFacRangeXpAbout" : "scUiFacRangeXpAboutAll", At(rx, 0), At(rx, 1), At(rx, 2),
                                          Mathf01(ScConfig.FirearmsRangePerStar)));
            if (waits) about.Append(' ').Append(L("scUiFacRangePracticeLater"));
            // round FA3b: how target practice works, and today's bouts (facday=bout.<id>, a client: its copy)
            if (ScConfig.RangePractice)
            {
                about.Append('\n').Append(Fmt("scUiFacPracticeAbout", ScConfig.RangeBoutMinRounds, ScConfig.RangeBoutRounds, ScConfig.RangeDistBase,
                                               ScConfig.RangeDistPerStar, ScConfig.RangeAutoBouts));
                about.Append(' ').Append(Fmt("scUiFacPracticeToday", ScRangePractice.FiredOn(c, today)))
                     .Append(' ').Append(L(ScFacDay.UsedOn(c, ScRange.PracticeDay, today) ? "scUiFacPracticeCalled" : "scUiFacPracticeNotCalled"));
                // round AS1: assigning a member, and who shoots here now
                int[] ax = ScConfig.RangeAssignXp;
                about.Append('\n').Append(Fmt("scUiFacRangeAssignAbout", ScConfig.RangeAssignBundles, ScConfig.RangeAssignStringRounds, At(ax, 0), At(ax, 1), At(ax, 2)));
                about.Append(' ').Append(Fmt("scUiFacRangeBowAbout", ScConfig.RangeBowBundles, ScConfig.RangeBowSessionMinutes, ScConfig.RangeAssignStringArrows));   // round AR1
                string rangeNow = ScTraining.NowLine(ScTraining.KindRange);
                if (rangeNow.Length > 0) about.Append('\n').Append(rangeNow);
            }
            e.About = about.ToString();

            e.Actions.Add(new FacilityAction
            {
                Label = L("scUiFacUpgrade"),
                Id = "scUiFacUpgrade@" + bought.ToString(CultureInfo.InvariantCulture),
                Ready = ScFacilityKinds.WhyNotUpgrade(id) == null,
                WhyNot = () => ScFacilityKinds.WhyNotUpgrade(id),
                Run = (EntityPlayer p, out string msg) => UpgradeWithKit(id, p, out msg),
            });
            // round FA3b: Target practice (once a day; the server picks who and where)
            e.Actions.Add(new FacilityAction
            {
                Label = L("scUiFacPracticeDo"),
                Id = "scUiFacPracticeDo",
                Ready = ScRangePractice.WhyNotTargetPractice() == null,
                WhyNot = ScRangePractice.WhyNotTargetPractice,
                Run = CallTargetPractice,
            });
            // round AS1: Assign - a member with a firearm takes RangeAssignBundles of Ammo and shoots it in strings; picking one who shoots stops her
            // (round AR1: with a bow or crossbow, RangeBowBundles for a RangeBowSessionMinutes session)
            e.Actions.Add(new FacilityAction
            {
                Label = L("scUiFacTrainDo"),
                Id = "scUiFacTrainDo",
                Ready = ScTraining.WhyNotRange() == null,
                WhyNot = ScTraining.WhyNotRange,
                PickHint = L("scUiFacPickTrainRange"),
                Pick = (Member m, EntityPlayer p, out string msg) => TrainPick(ScTraining.RangePick, m, "", p, out msg),
                PickWith = (Member m, string choice, EntityPlayer p, out string msg) => TrainPick(ScTraining.RangePick, m, choice, p, out msg),
                PickState = ScTraining.PickState,
            });
            into.Add(e);
        }

        // round AS1, the Sparring day's pattern: the outcome reaches a remote player as a tooltip
        private static bool TrainPick(FacilityAction.PickWithFn pick, Member m, string choice, EntityPlayer player, out string message)
        {
            if (HostOnly(out message)) return false;
            bool ok = pick(m, choice, player, out message);
            if (string.IsNullOrEmpty(message)) message = L("scInternal");
            return ok;
        }

        // round FA3b, the Sparring day's pattern: the tell reaches a remote player as a tooltip
        private static bool CallTargetPractice(EntityPlayer player, out string message)
        {
            bool ok = ScRangePractice.TargetPractice(player, out message);
            if (ok && player != null) ScCommunity.Tell(player, message, "");
            return ok;
        }

        /// <summary>What the Range's next step needs: what the level bought still needs (a target with a lane, its targets), then the next level, or the top.</summary>
        private static string RangeNext(FacState s, int bought, int top, Community c)
        {
            int[] steps = ScConfig.RangeLevelTargets;
            int lanes = At(s.In, 0);
            var sb = new StringBuilder();
            if (!s.HasSite || (s.Allowed <= 0 && lanes == 0)) sb.Append(L("scUiFacRangeNextFirst"));
            else if (s.Allowed < Math.Max(1, bought))
            {
                int want = Math.Max(1, bought);
                sb.Append(Fmt("scUiFacRangeNeeds", want, At(steps, want - 1), lanes));
            }
            if (sb.Length > 0) sb.Append(' ');
            if (bought >= top) return sb.Append(L("scUiFacTopLevel")).ToString();
            int next = bought + 1, cost = ScFacilityKinds.CostOf(next), have = c.Get(Resource.Materials);
            sb.Append(Fmt("scUiFacRangeNextBuy", next, cost, have, At(steps, next - 1)));
            string kit = ScFacilityKinds.KitText(Range, next);
            if (kit.Length > 0) sb.Append(' ').Append(Fmt("scUiFacLevelKit", kit));
            return sb.ToString();
        }

        /// <summary>A whole number of XP for the tab (at least 1 when there is any).</summary>
        private static int Rounded(float v) { return v <= 0f ? 0 : Math.Max(1, (int)Math.Round(v)); }
    }
}
