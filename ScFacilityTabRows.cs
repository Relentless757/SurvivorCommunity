using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FA1 (2026-12-01): the Facilities tab's Lounge and Latrine rows (ScFacilityTab.All, after the Campfire). Both are built
    /// from saved state and the server's derived figures (a client: its copy and faclv=), never from the blocks, so the tab reads
    /// the same from anywhere. The window shows four facts and three buttons (FacilityFactSlots / FacilityActionSlots): everything
    /// else - the pieces too far away, the TVs with no power, what the next level needs, the rules - is in the About text.
    /// </summary>
    public static partial class ScFacilityTab
    {
        // ------------------------------------------------------------------ the Lounge ----

        private static void AddLounge(List<FacilityEntry> into, EntityPlayer viewer)
        {
            Community c = ScRegistry.Community;
            string id = Lounge;
            FacState s = ScFacilityKinds.State(id);
            int bought = ScFacilityKinds.Bought(id), top = ScFacilityKinds.Top(id);
            int level = ScFacilityKinds.WorkingLevel(id, bought, s.Allowed, top);   // round FB1: 0 while stopped
            ScMorale.Parts parts = ScMorale.Compute();
            int morale = parts.Lounge;
            string tooFar = ScFacilityKinds.CountsText(id, s.Out), unlit = ScFacilityKinds.CountsText(id, s.Off);
            var e = new FacilityEntry
            {
                Key = Lounge,
                Name = L("scUiFacLounge"),
                Icon = "ui_game_symbol_beer",
                Status = level > 0 ? Fmt("scUiFacLoungeRow", level, Signed(morale)) : L(s.HasSite ? "scUiFacLoungeSmall" : "scUiFacLoungeNone"),
                StatusColor = level > 0 ? Good : s.HasSite ? Warn : Off,
                Sub = tooFar.Length > 0 ? Fmt(s.Custom ? "scUiFacOutside" : "scUiFacTooFar", tooFar) : L("scUiFacLoungeSub"),
            };
            e.Fact("scUiFacLevel", LevelText(level, bought, top), level > 0 ? (level < bought ? Warn : Body) : bought > 1 ? Warn : Off);
            e.Fact("scUiFacLoungePieces", s.OutTotal > 0 ? Fmt(s.Custom ? "scUiFacPiecesOutside" : "scUiFacPiecesFar", s.InSite, s.OutTotal) : N(s.InSite),
                   s.OutTotal > 0 ? Warn : s.InSite > 0 ? Body : Off);
            e.Fact("scUiFacMorale", Signed(morale), morale > 0 ? Good : Body);
            e.Fact("scUiFacDrinks", DrinksStatus(), DrinksStatusColor());

            var about = new StringBuilder();
            int[] steps = ScConfig.LoungeLevelPieces;
            about.Append(Fmt("scUiFacLoungeAbout", ScConfig.LoungeRadius, ScConfig.FacilitySpan, At(steps, 0), At(steps, 1), At(steps, 2)));
            if (s.Custom) about.Append('\n').Append(ScFacilityArea.AboutText(s));      // round BX1: the area set by hand
            if (tooFar.Length > 0) about.Append('\n').Append(Fmt(s.Custom ? "scUiFacOutsideAbout" : "scUiFacLoungeFarAbout", tooFar));
            if (unlit.Length > 0) about.Append('\n').Append(Fmt("scUiFacLoungeUnlitAbout", unlit));
            about.Append('\n').Append(LoungeNext(s, level, bought, top, c));
            Member host;
            float mult = ScLifeSkills.LoungeMoraleMult(out host);
            int[] m = ScConfig.LoungeMorale;
            about.Append('\n').Append(Fmt("scUiFacLoungeMoraleAbout", At(m, 0), At(m, 1), At(m, 2)));
            if (host != null) about.Append(' ').Append(Fmt("scUiFacLoungeHost", host.Name, mult.ToString("0.#", CultureInfo.InvariantCulture)));
            else about.Append(' ').Append(Fmt("scUiFacLoungeNoHost", Mathf01(ScConfig.EntertainmentLoungePerStar)));
            if (parts.FacilityCut > 0 || ScConfig.FacilityMoraleCap > 0) about.Append('\n').Append(Fmt("scUiFacCapAbout", ScConfig.FacilityMoraleCap));
            // the round of drinks, the Lounge's own activity (ScActivities.All's fifth column)
            foreach (string[] a in ScActivities.All)
            {
                if (a.Length < 5 || a[4] != Lounge || a[0] != ScActivities.Drinks) continue;
                about.Append('\n').Append(Fmt("scUiFacAboutDrinks", ScConfig.DrinksLuxury, ScConfig.DrinksFood, ScConfig.DrinksMorale + ScLifeSkills.DrinksBonus(),
                                              ScActivities.FormatMinutes(ScConfig.DrinksMinutes)))
                     .Append(' ').Append(L("scUiFacDrinksNeedLounge"));
            }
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
            foreach (string[] a in ScActivities.All)
            {
                if (a.Length < 5 || a[4] != Lounge || a[0] != ScActivities.Drinks) continue;
                e.Actions.Add(new FacilityAction { Label = L("scUiActDrinksDo"), Id = "scUiActDrinksDo", Ready = ScActivities.WhyNotDrinks() == null, Run = PourDrinks });
            }
            into.Add(e);
        }

        /// <summary>"2 of 3", "1 of 3 (2 bought)", "None", "None (2 bought)".</summary>
        private static string LevelText(int level, int bought, int top)
        {
            if (level <= 0) return bought > 1 ? Fmt("scUiFacLevelNoneBought", bought) : L("scUiFacLevelNone");   // part 3 (review fix 8): a level bought ahead shows
            return level < bought ? Fmt("scUiFacLevelOfBought", level, top, bought) : Fmt("scUiFacLevelOf", level, top);
        }

        /// <summary>
        /// What the Lounge's next step needs: first what the level bought still needs from the room (a seat to start it, its pieces),
        /// then the next level - its materials, the pieces it works with and the seats it gives (it can be bought before the room is
        /// ready) - or the top.
        /// </summary>
        private static string LoungeNext(FacState s, int level, int bought, int top, Community c)
        {
            int[] steps = ScConfig.LoungeLevelPieces;
            var sb = new StringBuilder();
            if (!s.HasSite) sb.Append(Fmt("scUiFacLoungeNextSeat", At(steps, 0)));
            else if (s.Custom && !s.AnchorIn) sb.Append(ScFacilityArea.NeedsAnchorText(ScFacilityKinds.Def(Lounge))).Append('.');   // review fix 5: an area set by hand with no seat
            else if (s.Allowed < Math.Max(1, bought))
                sb.Append(bought <= 1 ? Fmt("scUiFacLoungeNextFirst", At(steps, 0), s.InSite) : Fmt("scUiFacLoungeBelowBought", bought, At(steps, bought - 1), s.InSite));
            if (sb.Length > 0) sb.Append(' ');
            if (bought >= top) return sb.Append(L("scUiFacTopLevel")).ToString();
            int next = bought + 1, cost = ScFacilityKinds.CostOf(next), have = c.Get(Resource.Materials);
            sb.Append(Fmt("scUiFacLoungeNextBuy", next, cost, have, At(steps, next - 1)));
            string kit = ScFacilityKinds.KitText(Lounge, next);
            if (kit.Length > 0) sb.Append(' ').Append(Fmt("scUiFacLevelKit", kit));
            return sb.ToString();
        }

        // ------------------------------------------------------------------ items for the one who pressed ----

        /// <summary>facility.do's reply hint key for items the action hands the player who pressed (ScItemTx.StacksToHint).</summary>
        internal const string HintGive = "give";

        /// <summary>Server, main thread: what the action facility.do just ran hands its player (TakeReplyGive reads it after Run).</summary>
        private static List<ItemStack> replyGive;

        /// <summary>facility.do (server): the items the action it just ran hands the one who pressed, once; null with none.</summary>
        internal static List<ItemStack> TakeReplyGive()
        {
            List<ItemStack> g = replyGive;
            replyGive = null;
            return g;
        }

        /// <summary>
        /// The Upgrade button: the next level for materials, and (user decision 2026-12-01) its kit for the player who pressed -
        /// facility.do puts it in its reply, and that player's own machine puts it in their bag (the rest at their feet).
        /// </summary>
        private static bool UpgradeWithKit(string id, EntityPlayer player, out string message)
        {
            var give = new List<ItemStack>();
            bool ok = ScFacilityKinds.TryUpgrade(id, player, out message, give);
            if (ok && give.Count > 0) replyGive = give;
            return ok;
        }

        private static int At(int[] a, int i) { return a != null && i >= 0 && i < a.Length ? a[i] : 0; }

        private static string Mathf01(float f) { return f.ToString("0.##", CultureInfo.InvariantCulture); }

        // ------------------------------------------------------------------ the Latrine ----

        private static void AddLatrine(List<FacilityEntry> into, EntityPlayer viewer)
        {
            ScLatrine.Facts f = ScLatrine.Now();
            int morale = ScMorale.Compute().Latrines;
            bool none = f.Total <= 0, needed = f.Need > 0, shortOf = needed && f.Usable < f.Need;
            var e = new FacilityEntry
            {
                Key = Latrine,
                Name = L("scUiFacLatrine"),
                Icon = "ui_game_symbol_dysentery",
                Status = !needed ? (none ? L("scUiFacLatNone") : Fmt("scUiFacLatRowNoNeed", f.Total))
                         : f.Dirty ? L("scUiFacLatRowDirty")
                         : shortOf ? Fmt("scUiFacLatRowShort", f.Need - f.Usable, f.Need) : Fmt("scUiFacLatRowOk", f.Usable, f.Need),
                StatusColor = !needed ? (none ? Off : Body) : f.Dirty || shortOf ? Bad : Good,
                Sub = none ? L("scUiFacLatSub") : f.Dirty ? L("scUiFacLatSubDirty")
                      : f.DaysLeft >= 0 ? (f.DaysLeft == 1 ? L("scUiFacLatSubCleanOne") : Fmt("scUiFacLatSubClean", f.DaysLeft)) : L("scUiFacLatSub"),
            };
            // round LT1: who cleans them now (the Sub and the About say so)
            string cleaning = ScLatrine.NowLine();
            if (cleaning.Length > 0) e.Sub = cleaning;
            e.Fact("scUiFacLatCount", f.Pits > 0 ? Fmt("scUiFacLatCountPits", f.Total, f.Pits) : N(f.Total), none ? Off : Body);
            e.Fact("scUiFacLatNeeded", needed ? Fmt("scUiFacLatNeedVal", f.Need, f.Members) : Fmt("scUiFacLatNeedNone", Math.Max(1, ScConfig.LatrineFromMembers)),
                   needed ? (shortOf ? Bad : Body) : Off);
            e.Fact("scUiFacMorale", Signed(morale), morale > 0 ? Good : morale < 0 ? Bad : Body);
            string clean = none ? "-" : f.Dirty ? L("scUiFacLatDirty") : f.DaysLeft < 0 ? L("scUiFacLatClean")
                           : f.DaysLeft == 1 ? L("scUiFacLatCleanOne") : Fmt("scUiFacLatCleanDays", f.DaysLeft);
            e.Fact("scUiFacLatState", clean, none ? Off : f.Dirty ? Bad : f.DaysLeft == 1 ? Warn : Good);

            var about = new StringBuilder();
            about.Append(Fmt("scUiFacLatAbout", Math.Max(1, ScConfig.LatrineMembersPer), Math.Max(1, ScConfig.LatrineFromMembers), ScConfig.LatrineMorale, ScConfig.LatrineShortMorale));
            if (ScConfig.LatrineDirtyDays > 0)
                about.Append('\n').Append(Fmt("scUiFacLatCleanAbout",
                    ScConfig.LatrineDirtyDays == 1 ? L("scUiFacLatDays1") : Fmt("scUiFacLatDaysN", ScConfig.LatrineDirtyDays),
                    ScConfig.LatrineCleanWater,
                    ScConfig.LatrineCleanMinutes == 1 ? L("scUiFacLatMin1")
                        : Fmt("scUiFacLatMinN", ScConfig.LatrineCleanMinutes)));
            if (cleaning.Length > 0) about.Append('\n').Append(cleaning);
            about.Append('\n').Append(Fmt("scUiFacLatGetAbout", ScConfig.LatrinePitMaterials, ScConfig.LatrinePitsMax));
            e.About = about.ToString();

            // round LT1: the cleaning is a member's job - Assign as on the Gym's row (one at a time; picking her again stops her,
            // nothing back)
            e.Actions.Add(new FacilityAction
            {
                Label = L("scUiFacLatCleanDo"),
                Id = "scUiFacLatCleanDo",
                Ready = ScLatrine.WhyNotAssign() == null,
                WhyNot = ScLatrine.WhyNotAssign,
                PickHint = L("scUiFacPickLatClean"),
                Pick = AssignCleaner,
                PickState = ScLatrine.PickState,
            });
            int pits = ScRegistry.Ready ? ScRegistry.Community.LatrinePits : 0;
            e.Actions.Add(new FacilityAction
            {
                Label = L("scUiFacLatDigDo"),
                // the pits shown are part of the id: a second press never digs two
                Id = "scUiFacLatDigDo@" + pits.ToString(CultureInfo.InvariantCulture),
                Ready = ScLatrine.WhyNotDig() == null,
                WhyNot = ScLatrine.WhyNotDig,
                Run = DigPit,
            });
            into.Add(e);
        }

        // round LT1, the Gym's Assign pattern (TrainPick): the outcome reaches a remote player as a tooltip
        private static bool AssignCleaner(Member m, EntityPlayer player, out string message)
        {
            if (HostOnly(out message)) return false;
            bool ok = ScLatrine.JobPick(m, player, out message);
            if (string.IsNullOrEmpty(message)) message = L("scInternal");
            return ok;
        }

        private static bool DigPit(EntityPlayer player, out string message)
        {
            bool ok = ScLatrine.Dig(player, out message);
            if (ok && player != null) ScCommunity.Tell(player, message, "");
            return ok;
        }
    }
}
