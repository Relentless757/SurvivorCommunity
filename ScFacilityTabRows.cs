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
            int level = ScFacilityKinds.EffectiveLevel(bought, s.Allowed, top);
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
                Sub = tooFar.Length > 0 ? Fmt("scUiFacTooFar", tooFar) : L("scUiFacLoungeSub"),
            };
            e.Fact("scUiFacLevel", LevelText(level, bought, top), level > 0 ? (level < bought ? Warn : Body) : Off);
            e.Fact("scUiFacLoungePieces", s.OutTotal > 0 ? Fmt("scUiFacPiecesFar", s.InSite, s.OutTotal) : N(s.InSite),
                   s.OutTotal > 0 ? Warn : s.InSite > 0 ? Body : Off);
            e.Fact("scUiFacMorale", Signed(morale), morale > 0 ? Good : Body);
            e.Fact("scUiFacDrinks", DrinksStatus(), DrinksStatusColor());

            var about = new StringBuilder();
            int[] steps = ScConfig.LoungeLevelPieces;
            about.Append(Fmt("scUiFacLoungeAbout", ScConfig.LoungeRadius, ScConfig.FacilitySpan, At(steps, 0), At(steps, 1), At(steps, 2)));
            if (tooFar.Length > 0) about.Append('\n').Append(Fmt("scUiFacLoungeFarAbout", tooFar));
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
                Run = (EntityPlayer p, out string msg) => ScFacilityKinds.TryUpgrade(id, p, out msg),
            });
            foreach (string[] a in ScActivities.All)
            {
                if (a.Length < 5 || a[4] != Lounge || a[0] != ScActivities.Drinks) continue;
                e.Actions.Add(new FacilityAction { Label = L("scUiActDrinksDo"), Id = "scUiActDrinksDo", Ready = ScActivities.WhyNotDrinks() == null, Run = PourDrinks });
            }
            into.Add(e);
        }

        /// <summary>"2 of 3", "1 of 3 (2 bought)", "None".</summary>
        private static string LevelText(int level, int bought, int top)
        {
            if (level <= 0) return L("scUiFacLevelNone");
            return level < bought ? Fmt("scUiFacLevelOfBought", level, top, bought) : Fmt("scUiFacLevelOf", level, top);
        }

        /// <summary>What the Lounge's next step needs: a seat, pieces for level 1 (free), the next level's pieces and materials, or the top.</summary>
        private static string LoungeNext(FacState s, int level, int bought, int top, Community c)
        {
            int[] steps = ScConfig.LoungeLevelPieces;
            if (!s.HasSite) return Fmt("scUiFacLoungeNextSeat", At(steps, 0));
            if (level <= 0) return Fmt("scUiFacLoungeNextFirst", At(steps, 0), s.InSite);
            var sb = new StringBuilder();
            if (level < bought) sb.Append(Fmt("scUiFacLoungeBelowBought", bought, At(steps, bought - 1), s.InSite)).Append(' ');
            if (bought >= top) return sb.Append(L("scUiFacTopLevel")).ToString();
            int next = bought + 1, cost = ScFacilityKinds.CostOf(next), have = c.Get(Resource.Materials);
            if (s.Allowed >= next) sb.Append(Fmt("scUiFacLoungeNextBuy", next, cost, have));
            else sb.Append(Fmt("scUiFacLoungeNextNeeds", next, At(steps, next - 1), s.InSite, cost));
            return sb.ToString();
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
            e.Fact("scUiFacLatCount", f.Pits > 0 ? Fmt("scUiFacLatCountPits", f.Total, f.Pits) : N(f.Total), none ? Off : Body);
            e.Fact("scUiFacLatNeeded", needed ? Fmt("scUiFacLatNeedVal", f.Need, f.Members) : Fmt("scUiFacLatNeedNone", Math.Max(1, ScConfig.LatrineFromMembers)),
                   needed ? (shortOf ? Bad : Body) : Off);
            e.Fact("scUiFacMorale", Signed(morale), morale > 0 ? Good : morale < 0 ? Bad : Body);
            string clean = none ? "-" : f.Dirty ? L("scUiFacLatDirty") : f.DaysLeft < 0 ? L("scUiFacLatClean")
                           : f.DaysLeft == 1 ? L("scUiFacLatCleanOne") : Fmt("scUiFacLatCleanDays", f.DaysLeft);
            e.Fact("scUiFacLatState", clean, none ? Off : f.Dirty ? Bad : f.DaysLeft == 1 ? Warn : Good);

            var about = new StringBuilder();
            about.Append(Fmt("scUiFacLatAbout", Math.Max(1, ScConfig.LatrineMembersPer), Math.Max(1, ScConfig.LatrineFromMembers), ScConfig.LatrineMorale, ScConfig.LatrineShortMorale));
            if (ScConfig.LatrineDirtyDays > 0) about.Append('\n').Append(Fmt("scUiFacLatCleanAbout", ScConfig.LatrineDirtyDays, ScConfig.LatrineCleanWater));
            about.Append('\n').Append(Fmt("scUiFacLatGetAbout", ScConfig.LatrinePitMaterials, ScConfig.LatrinePitsMax));
            e.About = about.ToString();

            e.Actions.Add(new FacilityAction
            {
                Label = L("scUiFacLatCleanDo"),
                Id = "scUiFacLatCleanDo",
                Ready = ScLatrine.WhyNotClean() == null,
                WhyNot = ScLatrine.WhyNotClean,
                Run = CleanLatrines,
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

        // round FA1: the community's news to the one who pressed (a remote one: as a tooltip), as the campfire's actions do
        private static bool CleanLatrines(EntityPlayer player, out string message)
        {
            bool ok = ScLatrine.Clean(player, out message);
            if (ok && player != null) ScCommunity.Tell(player, message, "");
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
