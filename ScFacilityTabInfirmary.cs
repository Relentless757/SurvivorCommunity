using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FA2a: the Facilities tab's Infirmary row (ScInfirmary), after the Kitchen. Built from saved state and the server's
    /// derived figures (a client: its copy and faclv=), like the Kitchen's. Four facts (level, beds, free care, the sick and
    /// injured now), three buttons (Upgrade with its kit, Treat everyone, Dry out - the coordinator's three-button rule); the
    /// Sub line names what the level worked toward still needs ("Level 3 needs: a powered X-ray viewer"); the rest - the rule,
    /// the care, latrine sickness, Dry out, what is too far or unpowered, the next level - is in the About text.
    /// </summary>
    public static partial class ScFacilityTab
    {
        public const string Infirmary = ScInfirmary.Id;

        private static void AddInfirmary(List<FacilityEntry> into, EntityPlayer viewer)
        {
            Community c = ScRegistry.Community;
            string id = Infirmary;
            FacState s = ScFacilityKinds.State(id);
            int bought = ScFacilityKinds.Bought(id), top = ScFacilityKinds.Top(id);
            int level = ScFacilityKinds.WorkingLevel(id, bought, s.Allowed, top);   // round FB1: 0 while stopped
            int free = ScInfirmary.FreeCareFor(level, ScConfig.InfirmaryFreeCare);
            Member medic;
            ScSkills.BestSpecialist(Specialty.Medicine, out medic);
            int bonus = ScInfirmary.MedicBonusFor(level, medic != null, ScConfig.InfirmaryMedicBundleHeals);
            // review fix 5: only the beds near a cabinet are "too far" (no site: none) - a dormitory's hospital beds aren't
            int bedsIn = At(s.In, ScInfirmary.SlotBed), bedsFar = s.HasSite ? Math.Min(At(s.Out, ScInfirmary.SlotBed), ScInfirmary.NearBedsOut(s)) : 0;
            string tooFar = ScInfirmary.FarText(s), unpowered = ScFacilityKinds.CountsText(id, s.Off), needs = ScInfirmary.NeedsText(s, bought, top);
            int sick = 0, hurt = 0, dry = 0;
            foreach (Member m in ScRegistry.Members.Values)
            {
                if (ScSickness.IsSick(m)) sick++;
                if (m.Injured) hurt++;
                if (m.DryOut >= 0) dry++;
            }
            var e = new FacilityEntry
            {
                Key = Infirmary,
                Name = L("scUiFacInfirmary"),
                Icon = "ui_game_symbol_medical",
                Status = level > 0 ? Fmt("scUiFacInfRow", level, free) : L(s.HasSite ? "scUiFacInfSmall" : "scUiFacInfNone"),
                StatusColor = level > 0 ? Good : s.HasSite ? Warn : Off,
                Sub = needs.Length > 0 ? needs : tooFar.Length > 0 ? Fmt(s.Custom ? "scUiFacOutside" : "scUiFacTooFar", tooFar) : L("scUiFacInfSub"),
            };
            e.Fact("scUiFacLevel", LevelText(level, bought, top), level > 0 ? (level < bought ? Warn : Body) : bought > 1 ? Warn : Off);
            e.Fact("scUiFacInfBeds", bedsFar > 0 ? Fmt(s.Custom ? "scUiFacPiecesOutside" : "scUiFacPiecesFar", bedsIn, bedsFar) : N(bedsIn), bedsFar > 0 ? Warn : bedsIn > 0 ? Body : Off);
            e.Fact("scUiFacInfFree", level <= 0 ? "-" : bonus > 0 ? Fmt("scUiFacInfFreeMedic", free, bonus) : Fmt("scUiFacInfFreeVal", free), level > 0 ? Body : Off);
            e.Fact("scUiFacInfPatients", dry > 0 ? Fmt("scUiFacInfPatientsDry", sick, hurt, dry) : Fmt("scUiFacInfPatientsVal", sick, hurt),
                   sick + hurt > 0 ? Warn : Body);

            var about = new StringBuilder();
            about.Append(Fmt("scUiFacInfAbout", ScConfig.InfirmaryRadius, ScConfig.FacilitySpan));
            if (s.Custom) about.Append('\n').Append(ScFacilityArea.AboutText(s));      // round BX1: the area set by hand
            for (int lv = 1; lv <= top; lv++) about.Append('\n').Append(Fmt("scUiFacInfLevelAbout", lv, ScInfirmary.LevelRecipe(lv)));
            about.Append('\n').Append(L("scUiFacInfCurtainAbout"));
            int[] care = ScConfig.InfirmaryFreeCare;
            about.Append('\n').Append(Fmt("scUiFacInfCareAbout", At(care, 0), At(care, 1), At(care, 2), ScConfig.InfirmaryMedicBundleHeals));
            if (medic != null) about.Append(' ').Append(Fmt("scUiFacInfMedic", medic.Name));
            about.Append('\n').Append(L("scUiFacInfTreatAbout"));
            if (ScConfig.LatrineSickness)
                about.Append('\n').Append(Fmt("scUiFacInfSickAbout", Math.Max(1, ScConfig.LatrineFromMembers), Math.Round(ScConfig.LatrineSickChance * 100f, 1).ToString("0.#", CultureInfo.InvariantCulture),
                                              ScConfig.LatrineSickDays, ScConfig.LatrineSickMood));
            if (ScConfig.DryOutDays > 0) about.Append('\n').Append(Fmt("scUiFacInfDryAbout", ScConfig.DryOutDays));
            if (tooFar.Length > 0) about.Append('\n').Append(Fmt(s.Custom ? "scUiFacOutsideAbout" : "scUiFacInfFarAbout", tooFar));
            if (unpowered.Length > 0) about.Append('\n').Append(Fmt("scUiFacInfOffAbout", unpowered));
            about.Append('\n').Append(InfirmaryNext(s, bought, top, c));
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
                Label = L("scUiFacInfTreatDo"),
                Id = "scUiFacInfTreatDo",
                Ready = ScInfirmary.WhyNotTreat() == null,
                WhyNot = ScInfirmary.WhyNotTreat,
                Run = TreatEveryone,
            });
            e.Actions.Add(new FacilityAction
            {
                Label = L("scUiFacInfDryDo"),
                Id = "scUiFacInfDryDo",
                Ready = ScInfirmary.WhyNotDryOutAny() == null,
                WhyNot = ScInfirmary.WhyNotDryOutAny,
                PickHint = L("scUiFacPickDryOut"),
                Pick = DryOutPick,
                // like Call to work: one drying out stops, anyone else starts - the state seen goes with the pick
                PickState = m => m.DryOut >= 0 ? 0 : 1,      // review fix 4: one on a course reads "stop" even with DryOutDays off
            });
            into.Add(e);
        }

        private static bool TreatEveryone(EntityPlayer player, out string message)
        {
            bool ok = ScInfirmary.Treat(player, out message);
            if (ok && player != null) ScCommunity.Tell(player, message, "");
            return ok;
        }

        private static bool DryOutPick(Member m, EntityPlayer player, out string message)
        {
            if (HostOnly(out message)) return false;
            bool ok = ScInfirmary.StartOrStop(m, player, out message);
            if (string.IsNullOrEmpty(message)) message = L("scInternal");
            return ok;
        }

        /// <summary>
        /// What the Infirmary's next step needs: first what the level bought still needs (a pill case to start it, its pieces), then the
        /// next level - its materials and what it works with (it can be bought before the room is ready) - or the top.
        /// </summary>
        private static string InfirmaryNext(FacState s, int bought, int top, Community c)
        {
            var sb = new StringBuilder();
            if (!s.HasSite) sb.Append(L("scUiFacInfNextPillCase"));
            else if (s.Custom && !s.AnchorIn) sb.Append(ScFacilityArea.NeedsAnchorText(ScFacilityKinds.Def(Infirmary))).Append('.');   // review fix 5: an area set by hand with no cabinet
            else if (s.Allowed < Math.Max(1, bought))
            {
                // round BX1: an area set by hand counts its own cabinets; the square always has its anchor
                int cabinets = s.Custom ? At(s.In, ScInfirmary.SlotCabinet) : Math.Max(1, At(s.In, ScInfirmary.SlotCabinet));
                List<string> miss = ScInfirmary.MissingFor(Math.Max(1, bought), cabinets, At(s.In, ScInfirmary.SlotBed),
                                                           At(s.In, ScInfirmary.SlotIv), At(s.In, ScInfirmary.SlotSink), At(s.In, ScInfirmary.SlotXRay),
                                                           At(s.OffIn, ScInfirmary.SlotXRay), ScConfig.InfirmaryLevelBeds, ScConfig.InfirmaryIvFromLevel,
                                                           ScConfig.InfirmarySinkFromLevel, ScConfig.InfirmaryXRayFromLevel);
                string t = ScInfirmary.MissingText(Math.Max(1, bought), miss);
                if (t.Length > 0) sb.Append(t).Append('.');
            }
            if (sb.Length > 0) sb.Append(' ');
            if (bought >= top) return sb.Append(L("scUiFacTopLevel")).ToString();
            int next = bought + 1, cost = ScFacilityKinds.CostOf(next), have = c.Get(Resource.Materials);
            sb.Append(Fmt("scUiFacInfNextBuy", next, cost, have, ScInfirmary.LevelRecipe(next)));
            string kit = ScFacilityKinds.KitText(Infirmary, next);
            if (kit.Length > 0) sb.Append(' ').Append(Fmt("scUiFacLevelKit", kit));
            return sb.ToString();
        }
    }
}
