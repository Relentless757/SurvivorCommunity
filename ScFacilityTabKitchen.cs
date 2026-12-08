using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round KS1 (decisions 61-64): the Facilities tab's Kitchen row - it took the Campfire row's place and kept its activities (the
    /// feast and rationing: ScActivities.All's fifth column). Built from saved state and the server's derived figures (a client:
    /// its copy and faclv=), like the Lounge's. Four facts (level, working stoves, feast, rationing), three buttons (Upgrade with
    /// its kit, Feast, Rationing); the rest - the rule, the speed, what is too far or unpowered, the campfires, the next level - is
    /// in the About text.
    /// </summary>
    public static partial class ScFacilityTab
    {
        private static void AddKitchen(List<FacilityEntry> into, EntityPlayer viewer)
        {
            Community c = ScRegistry.Community;
            string id = Kitchen;
            FacState s = ScFacilityKinds.State(id);
            int bought = ScFacilityKinds.Bought(id), top = ScFacilityKinds.Top(id);
            int level = ScFacilityKinds.WorkingLevel(id, bought, s.Allowed, top);   // round FB1: 0 while stopped
            int pct = ScKitchen.KitchenPercent(level, ScConfig.KitchenSpeed);
            int stovesIn = At(s.In, 0), stovesFar = At(s.Out, 0);
            string tooFar = ScFacilityKinds.CountsText(id, s.Out), unpowered = ScFacilityKinds.CountsText(id, s.Off);
            int fires = CampfireCount();
            bool partStations, partWater;
            MissingSites(out partStations, out partWater);
            var e = new FacilityEntry
            {
                Key = Kitchen,
                Name = L("scUiFacKitchen"),
                Icon = "ui_game_symbol_cookware",
                Status = level > 0 ? Fmt("scUiFacKitchenRow", level, pct) : L(s.HasSite ? "scUiFacKitchenSmall" : "scUiFacKitchenNone"),
                StatusColor = level > 0 ? Good : s.HasSite ? Warn : Off,
                Sub = tooFar.Length > 0 ? Fmt(s.Custom ? "scUiFacOutside" : "scUiFacTooFar", tooFar) : L("scUiFacKitchenSub"),
            };
            e.Fact("scUiFacLevel", LevelText(level, bought, top), level > 0 ? (level < bought ? Warn : Body) : bought > 1 ? Warn : Off);
            e.Fact("scUiFacKitchenStoves", stovesFar > 0 ? Fmt(s.Custom ? "scUiFacPiecesOutside" : "scUiFacPiecesFar", stovesIn, stovesFar) : N(stovesIn),
                   stovesFar > 0 ? Warn : stovesIn > 0 ? Body : Off);
            e.Fact("scUiFacFeast", FeastStatus(), FeastStatusColor());
            e.Fact("scUiFacRation", RationStatus(), RationStatusColor());

            var about = new StringBuilder();
            int[] steps = ScConfig.KitchenLevelStoves, speed = ScConfig.KitchenSpeed;
            about.Append(Fmt("scUiFacKitchenAbout", ScConfig.KitchenRadius, ScConfig.FacilitySpan, At(steps, 0), At(steps, 1), At(steps, 2),
                             Math.Max(1, ScConfig.KitchenFridgeFromLevel)));
            if (s.Custom) about.Append('\n').Append(ScFacilityArea.AboutText(s));      // round BX1: the area set by hand
            about.Append('\n').Append(Fmt("scUiFacKitchenSpeedAbout", At(speed, 0), At(speed, 1), At(speed, 2),
                                          ScConfig.CookSpeedPerLevel.ToString("0.#", CultureInfo.InvariantCulture)));
            Member cook;
            int cookLevel = ScSkills.BestSpecialist(Specialty.Cooking, out cook);
            if (cook != null && cookLevel > 0)
                about.Append(' ').Append(Fmt("scUiFacKitchenCook", cook.Name, cookLevel,
                                             ScKitchen.CookPercent(true, true, cookLevel, ScConfig.CookSpeedPerLevel).ToString("0.#", CultureInfo.InvariantCulture)));
            if (tooFar.Length > 0) about.Append('\n').Append(Fmt(s.Custom ? "scUiFacOutsideAbout" : "scUiFacKitchenFarAbout", tooFar));
            if (unpowered.Length > 0) about.Append('\n').Append(Fmt("scUiFacKitchenOffAbout", unpowered));
            about.Append('\n').Append(KitchenNext(s, bought, top, c));
            about.Append('\n').Append(Fmt("scUiFacKitchenCampfires", partStations ? Fmt("scUiFacCountPart", fires) : N(fires)));
            // the activities this facility hosts (ScActivities.All's fifth column): one line each
            int feastCook = Math.Max(1, cookLevel);              // the best cook's, or a level-1 cook's
            foreach (string[] a in ScActivities.All)
            {
                if (a.Length < 5 || a[4] != Kitchen) continue;
                about.Append('\n');
                if (a[0] == ScActivities.Feast)
                    about.Append(Fmt("scUiFacAboutFeast", ScConfig.FeastFood, ScActivities.FeastMoraleFor(feastCook), ScActivities.FeastStaminaFor(feastCook),
                                     ScActivities.FormatMinutes(ScConfig.FeastMinutes)));
                else if (a[0] == ScActivities.Ration)
                    about.Append(Fmt("scUiFacAboutRation", Mathf.RoundToInt(ScConfig.RationShare * 100f), ScConfig.RationMorale, ScConfig.RationStamina,
                                     ScActivities.FormatMinutes(ScConfig.RationMinutes)));
                else
                    about.Append(L(a[2]));
            }
            about.Append('\n').Append(L(ScConfig.CampfireGathering ? "scUiFacCampfireAbout" : "scUiFacCampfireAboutOff"));
            about.Append('\n').Append(L("scUiFacCampfireDrinksMoved"));       // round FA1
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
                if (a.Length < 5 || a[4] != Kitchen) continue;
                if (a[0] == ScActivities.Feast)
                    e.Actions.Add(new FacilityAction { Label = L("scUiActFeastDo"), Id = "scUiActFeastDo", Ready = ScActivities.WhyNotFeast() == null, Run = HoldFeast });
                else if (a[0] == ScActivities.Ration)         // round MP2: Owner (SharedOwnerOnly: the owner and admins)
                    e.Actions.Add(new FacilityAction { Label = L("scUiActRationDo"), Id = "scUiActRationDo", Ready = ScActivities.WhyNotRation() == null, Run = Ration,
                                                       Access = ScActionAccess.Owner });
            }
            into.Add(e);
        }

        /// <summary>
        /// What the Kitchen's next step needs: first what the level bought still needs (a working stove to start it, its stoves and
        /// fridge), then the next level - its materials and what it works with (it can be bought before the kitchen is ready) - or
        /// the top.
        /// </summary>
        private static string KitchenNext(FacState s, int bought, int top, Community c)
        {
            int[] steps = ScConfig.KitchenLevelStoves;
            int stoves = At(s.In, 0), fridges = At(s.In, 1);
            var sb = new StringBuilder();
            if (!s.HasSite) sb.Append(L("scUiFacKitchenNextStove"));
            else if (s.Custom && !s.AnchorIn) sb.Append(ScFacilityArea.NeedsAnchorText(ScFacilityKinds.Def(Kitchen))).Append('.');   // review fix 5: an area set by hand with no stove
            else if (s.Allowed < Math.Max(1, bought))
            {
                int want = Math.Max(1, bought);
                sb.Append(NeedsFridge(want) ? Fmt("scUiFacKitchenNeedsFridge", want, At(steps, want - 1), stoves, fridges)
                                            : Fmt("scUiFacKitchenNeeds", want, At(steps, want - 1), stoves));
            }
            if (sb.Length > 0) sb.Append(' ');
            if (bought >= top) return sb.Append(L("scUiFacTopLevel")).ToString();
            int next = bought + 1, cost = ScFacilityKinds.CostOf(next), have = c.Get(Resource.Materials);
            sb.Append(Fmt(NeedsFridge(next) ? "scUiFacKitchenNextBuyFridge" : "scUiFacKitchenNextBuy", next, cost, have, At(steps, next - 1)));
            string kit = ScFacilityKinds.KitText(Kitchen, next);
            if (kit.Length > 0) sb.Append(' ').Append(Fmt("scUiFacLevelKit", kit));
            return sb.ToString();
        }

        private static bool NeedsFridge(int level)
        {
            return ScConfig.KitchenFridgeFromLevel > 0 && level >= ScConfig.KitchenFridgeFromLevel;
        }
    }
}
