using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FA2a (2026-12-02; FACILITIES_PLAN.md section 2c, revisions 2, 3 and 8, decisions 9, 28, 29, 46): the Infirmary.
    ///  - Pieces (FA1's framework, ScFacilityKinds): a pill case (Medical Cabinet in game; InfirmaryCabinetBlocks: cntPillCaseClosed, or cntPillCaseEmpty
    ///    that a closed one turns into once emptied, looted POI ones too; round IC1, decision 82 - it was the medicine cabinet)
    ///    anchors the site (InfirmaryRadius sideways, FacilitySpan up or down). Only the hospital and gurney
    ///    beds in it count (InfirmaryBlocks; BedBlocks decides which also stay beds to sleep in: hospital beds do, gurneys don't,
    ///    decision 29), with its equipment: IV stands, sinks and SC's X-ray viewers (counted only while powered and switched on;
    ///    Lights out holds one lit as it holds a TV).
    ///    Curtains (the clean drapes) are counted for round FA2b's patient comfort and never change the level.
    ///  - Levels (decision 46): 1 a pill case and InfirmaryLevelBeds[0] (1) bed; 2: 2 beds, an IV stand and a sink; 3: 3 beds and
    ///    a lit X-ray viewer, the level 2 pieces kept (the From-level settings move each piece). Level 1 is free, 2 and 3 bought
    ///    (FA1's TryUpgrade), each with its kit (InfirmaryKit2/3).
    ///  - Care: at each rollover the Infirmary treats InfirmaryFreeCare (1/2/3) members at home for free, the sick before the
    ///    injured (ScStockpile.DailyConsume through TreatSick and the injured loop); a medic at home adds InfirmaryMedicBundleHeals
    ///    heals to every Meds bundle (MedicBonus). MedsForRollover keeps that in its reserve (RolloverMeds / MedsNeeded).
    ///  - Treat everyone (the tab, once a day: facday=infirmary): every sick or injured member at home now, at the normal Meds price.
    ///  - Dry out (HIDDEN_TRAITS_PLAN.md decision 2): a known drinker (the hidden Alcoholic, revealed) spends DryOutDays days in
    ///    the Infirmary with a medic at home other than herself (Member.DryOut counts them; saved as dryout=); away, with no
    ///    Infirmary or no medic, the days wait. Done: the drinker trait is gone. No more at once than the site's beds.
    /// No save key of its own for the pieces (FA1's facpieces=, faclevels=infirmary:N); an FA1 build skips the unknown kinds.
    /// Round FA2b reads InfBedKind and SiteBeds for its patients (ScPatients, the posture behind ScPatientPose); Treat everyone sends a
    /// round of its own after its bookkeeping (ScPatients.OnTreatEveryone).
    /// </summary>
    public static class ScInfirmary
    {
        public const string Id = "infirmary";
        /// <summary>
        /// The kinds' ids (facpieces=). The anchor's is "pillcase" since round IC1 (decision 82; its C# names keep "Cabinet"): an
        /// older save's "cabinet" pieces (medicine cabinets) are an unknown kind, skipped at load, so the drop is clean.
        /// </summary>
        public const string KindCabinet = "pillcase", KindBed = "infbed", KindIv = "iv", KindSink = "sink", KindXRay = "xray", KindCurtain = "curtain";
        /// <summary>The slots of the Infirmary's per-kind arrays (FacState.In / Out / Off), in KindIdx order.</summary>
        public const int SlotCabinet = 0, SlotBed = 1, SlotIv = 2, SlotSink = 3, SlotXRay = 4, SlotCurtain = 5;
        /// <summary>The care a patient got at one step (Step).</summary>
        public const int CareNone = 0, CareFree = 1, CareClinic = 2, CareBundle = 3;

        private static byte cabinetKind, bedKind, ivKind, sinkKind, xrayKind, curtainKind;

        /// <summary>ScFacilityKinds' static constructor: the Infirmary's kinds and facility (before the first world loads).</summary>
        internal static void Register()
        {
            cabinetKind = ScFacilityKinds.RegisterKind(new FacKind
            {
                Id = KindCabinet, Facility = Id, Anchor = true, Names = () => ScConfig.InfirmaryCabinetBlocks, Excludes = () => null,
                OneKey = "scFacKindPillCase1", ManyKey = "scFacKindPillCaseN",
            });
            bedKind = ScFacilityKinds.RegisterKind(new FacKind
            {
                Id = KindBed, Facility = Id, Names = () => ScConfig.InfirmaryBlocks, Excludes = () => null,
                OneKey = "scFacKindInfBed1", ManyKey = "scFacKindInfBedN",
            });
            ivKind = ScFacilityKinds.RegisterKind(new FacKind
            {
                Id = KindIv, Facility = Id, Names = () => ScConfig.InfirmaryIvBlocks, Excludes = () => null,
                OneKey = "scFacKindIv1", ManyKey = "scFacKindIvN",
            });
            sinkKind = ScFacilityKinds.RegisterKind(new FacKind
            {
                Id = KindSink, Facility = Id, Names = () => ScConfig.InfirmarySinkBlocks, Excludes = () => null,
                OneKey = "scFacKindSink1", ManyKey = "scFacKindSinkN",
            });
            xrayKind = ScFacilityKinds.RegisterKind(new FacKind
            {
                Id = KindXRay, Facility = Id, Powered = true, Names = () => ScConfig.InfirmaryXRayBlocks, Excludes = () => null,
                OneKey = "scFacKindXRay1", ManyKey = "scFacKindXRayN",
            });
            curtainKind = ScFacilityKinds.RegisterKind(new FacKind
            {
                Id = KindCurtain, Facility = Id, Names = () => ScConfig.InfirmaryCurtainBlocks, Excludes = () => ScConfig.InfirmaryCurtainBlocksExclude,
                OneKey = "scFacKindCurtain1", ManyKey = "scFacKindCurtainN",
            });
            ScFacilityKinds.RegisterFacility(new FacDef
            {
                Id = Id, NameKey = "scUiFacInfirmary", Icon = "ui_game_symbol_medical", Bounded = true, Levels = true,
                Radius = () => ScConfig.InfirmaryRadius, Span = () => ScConfig.FacilitySpan,
                MaxLevel = () => Math.Min(ScConfig.InfirmaryLevelBeds.Length, ScConfig.FacilityLevelCost.Length + 1),
                Allowed = c => AllowedFor(At(c, SlotCabinet), At(c, SlotBed), At(c, SlotIv), At(c, SlotSink), At(c, SlotXRay), ScConfig.InfirmaryLevelBeds,
                                          ScConfig.InfirmaryIvFromLevel, ScConfig.InfirmarySinkFromLevel, ScConfig.InfirmaryXRayFromLevel),
                KindIdx = new[] { cabinetKind, bedKind, ivKind, sinkKind, xrayKind, curtainKind },
                Kit = level => level == 2 ? ScConfig.InfirmaryKit2 : level == 3 ? ScConfig.InfirmaryKit3 : null,
                Checklist = s => Checklist(s),
                Extras = s => Extras(s),        // review fix 5: the beds near a cabinet but outside the site, for a client's "too far"
            });
        }

        public static byte CabinetKind { get { return cabinetKind; } }
        /// <summary>Round FA2b: the Infirmary bed kind (its pieces in facpieces=).</summary>
        public static byte InfBedKind { get { return bedKind; } }
        public static byte CurtainKind { get { return curtainKind; } }

        internal static int At(int[] a, int i) { return a != null && i >= 0 && i < a.Length ? a[i] : 0; }

        // ------------------------------------------------------------------ levels (pure) ----

        /// <summary>Does level need the piece that is required from fromLevel on (0: never)?</summary>
        public static bool Needs(int fromLevel, int level) { return fromLevel > 0 && level >= fromLevel; }

        /// <summary>
        /// The level a site allows: 0 without a pill case; else the highest L whose beds step (bedSteps[L-1]) the site reaches and whose
        /// required pieces (an IV stand from ivFrom, a sink from sinkFrom, a lit X-ray viewer from xrayFrom) are all in it.
        /// </summary>
        public static int AllowedFor(int cabinets, int beds, int iv, int sinks, int xrayLit, int[] bedSteps, int ivFrom, int sinkFrom, int xrayFrom)
        {
            if (cabinets < 1 || bedSteps == null) return 0;
            int lv = 0;
            for (int i = 0; i < bedSteps.Length; i++)
            {
                int level = i + 1;
                if (beds < bedSteps[i]) break;
                if (Needs(ivFrom, level) && iv < 1) break;
                if (Needs(sinkFrom, level) && sinks < 1) break;
                if (Needs(xrayFrom, level) && xrayLit < 1) break;
                lv = level;
            }
            return lv;
        }

        /// <summary>
        /// What level still needs, as tokens: "pillcase", "beds:N" (N more), "iv", "sink", "xray" (none in the site) or "xrayon" (one
        /// there, not powered or not switched on). Empty: nothing is missing.
        /// </summary>
        public static List<string> MissingFor(int level, int cabinets, int beds, int iv, int sinks, int xrayLit, int xrayOff, int[] bedSteps, int ivFrom, int sinkFrom, int xrayFrom)
        {
            var o = new List<string>();
            if (level < 1) return o;
            if (cabinets < 1) o.Add("pillcase");
            int want = bedSteps != null && level <= bedSteps.Length ? bedSteps[level - 1] : 0;
            if (beds < want) o.Add("beds:" + (want - beds).ToString(CultureInfo.InvariantCulture));
            if (Needs(ivFrom, level) && iv < 1) o.Add("iv");
            if (Needs(sinkFrom, level) && sinks < 1) o.Add("sink");
            if (Needs(xrayFrom, level) && xrayLit < 1) o.Add(xrayOff > 0 ? "xrayon" : "xray");
            return o;
        }

        /// <summary>"Level 3 needs: a powered X-ray viewer" ("" when nothing is missing).</summary>
        public static string MissingText(int level, List<string> tokens)
        {
            if (tokens == null || tokens.Count == 0) return "";
            var parts = new List<string>();
            foreach (string t in tokens)
            {
                if (t.StartsWith("beds:", StringComparison.Ordinal))
                {
                    int n;
                    int.TryParse(t.Substring(5), NumberStyles.Integer, CultureInfo.InvariantCulture, out n);
                    parts.Add(n == 1 ? Localization.Get("scInfNeedBed1") : string.Format(Localization.Get("scInfNeedBedN"), n));
                }
                else parts.Add(Localization.Get("scInfNeed_" + t));
            }
            return string.Format(Localization.Get("scInfNeeds"), level, string.Join(", ", parts.ToArray()));
        }

        /// <summary>What a level is made of, for the About text: "1 bed", "2 beds, an IV stand and a sink" (the settings' rule).</summary>
        public static string LevelRecipe(int level)
        {
            int[] steps = ScConfig.InfirmaryLevelBeds;
            int beds = steps != null && level >= 1 && level <= steps.Length ? steps[level - 1] : 0;
            var parts = new List<string> { beds == 1 ? Localization.Get("scInfBed1") : string.Format(Localization.Get("scInfBedN"), beds) };
            if (Needs(ScConfig.InfirmaryIvFromLevel, level)) parts.Add(Localization.Get("scInfNeed_iv"));
            if (Needs(ScConfig.InfirmarySinkFromLevel, level)) parts.Add(Localization.Get("scInfNeed_sink"));
            if (Needs(ScConfig.InfirmaryXRayFromLevel, level)) parts.Add(Localization.Get("scInfNeed_xray"));
            return string.Join(", ", parts.ToArray());
        }

        /// <summary>The level that works now (0: no Infirmary). Any machine (a client: its copy).</summary>
        public static int Level() { return ScFacilityKinds.Effective(Id); }

        // ------------------------------------------------------------------ care (pure) ----

        /// <summary>Members treated free at a rollover at this level (InfirmaryFreeCare[level - 1]; 0 below level 1).</summary>
        public static int FreeCareFor(int level, int[] care)
        {
            if (level < 1 || care == null || care.Length == 0) return 0;
            return Math.Max(0, care[Math.Min(level, care.Length) - 1]);
        }

        /// <summary>The free care of the Infirmary that works now.</summary>
        public static int FreeCareToday() { return FreeCareFor(Level(), ScConfig.InfirmaryFreeCare); }

        /// <summary>A medic's extra heals a Meds bundle: InfirmaryMedicBundleHeals with a working Infirmary and a medic (BestSpecialist's).</summary>
        public static int MedicBonusFor(int level, bool medic, int perBundle)
        {
            return level >= 1 && medic ? Math.Max(0, perBundle) : 0;
        }

        public static int MedicBonus(Member medic) { return MedicBonusFor(Level(), medic != null, ScConfig.InfirmaryMedicBundleHeals); }

        /// <summary>
        /// One patient's care, in the rollover's order: the Infirmary's free care (only at home), a clinic place (clinicOk: the
        /// injured only), else a heal from the open Meds bundle (a new bundle opened when none is, while meds last). Returns the
        /// care given (CareNone: none left). The counts are updated; nothing else is touched.
        /// </summary>
        public static int Step(bool home, bool clinicOk, ref int free, ref int clinic, ref int healsLeft, ref int meds, ref int medsUsed, int healsPerBundle)
        {
            if (home && free > 0) { free--; return CareFree; }
            if (clinicOk && clinic > 0) { clinic--; return CareClinic; }
            if (healsLeft <= 0 && meds > 0) { meds--; medsUsed++; healsLeft = Math.Max(1, healsPerBundle); }
            if (healsLeft > 0) { healsLeft--; return CareBundle; }
            return CareNone;
        }

        /// <summary>
        /// The Meds bundles the next rollover needs (ScStockpile.MedsForRollover): the sick first (free care at home), then the
        /// injured (free care at home, then the clinic's places for anyone), the rest at healsPerBundle heals a bundle.
        /// </summary>
        public static int MedsNeeded(int sickHome, int sickAway, int injHome, int injAway, int free, int clinic, int healsPerBundle)
        {
            free = Math.Max(0, free);
            int fs = Math.Min(free, Math.Max(0, sickHome));
            free -= fs;
            int fi = Math.Min(free, Math.Max(0, injHome));
            int inj = Math.Max(0, injHome) + Math.Max(0, injAway) - fi;
            int ci = Math.Min(Math.Max(0, clinic), inj);
            int heals = Math.Max(0, sickHome) - fs + Math.Max(0, sickAway) + inj - ci;
            if (heals <= 0) return 0;
            int per = Math.Max(1, healsPerBundle);
            return (heals + per - 1) / per;
        }

        /// <summary>
        /// ScStockpile.MedsForRollover (SC_V34): the bundles tomorrow's rollover needs - the sick still sick after its count-down
        /// (Sick &gt; 1) and the injured, less the free care and the clinic, at the bundle's heals plus the medic's.
        /// </summary>
        public static int RolloverMeds(int healsPerBundle, Member medic)
        {
            int sickHome = 0, sickAway = 0, injHome = 0, injAway = 0;
            foreach (Member m in ScRegistry.Members.Values)
            {
                bool home = ScSickness.AtHome(m);
                if (ScSickness.IsSick(m) && m.Sick > 1) { if (home) sickHome++; else sickAway++; }
                if (m.Injured) { if (home) injHome++; else injAway++; }
            }
            int clinic = ScOutpostPerks.PerkActive(Resource.Meds) ? ScConfig.OutpostClinicHeals : 0;
            return MedsNeeded(sickHome, sickAway, injHome, injAway, FreeCareToday(), clinic, healsPerBundle + MedicBonus(medic));
        }

        // ------------------------------------------------------------------ the rollover (ScStockpile.DailyConsume) ----

        /// <summary>
        /// The rollover's sick, before the injured: each one still sick after the count-down gets the Infirmary's free care (at
        /// home) or a heal from a Meds bundle (anywhere) and is well again; with neither she stays sick. free, healsLeft and
        /// medsUsed are the rollover's own (a bundle opened here heals the injured after). Returns how many were cured; freeUsed
        /// the free care used. Server only.
        /// </summary>
        internal static int TreatSick(ref int free, ref int healsLeft, ref int medsUsed, int healsPerBundle, StringBuilder lines, out int freeUsed)
        {
            freeUsed = 0;
            int cured = 0, still = 0, clinic = 0;
            Community c = ScRegistry.Community;
            int meds = c.Get(Resource.Meds), before = meds;
            var names = new List<string>();
            foreach (Member m in ScRegistry.Members.Values)
            {
                if (!ScSickness.IsSick(m)) continue;
                int care = Step(ScSickness.AtHome(m), false, ref free, ref clinic, ref healsLeft, ref meds, ref medsUsed, healsPerBundle);
                if (care == CareNone) { still++; continue; }
                if (care == CareFree) freeUsed++;
                ScSickness.Cure(m);
                cured++;
                names.Add(m.Name);
            }
            if (meds != before) c.Add(Resource.Meds, meds - before);
            if (cured > 0)
            {
                ScSickness.Append(lines, string.Format(Localization.Get("scDailySickCured"), string.Join(", ", names.ToArray())));
                ScLog.Out("sickness: cured at the rollover - " + string.Join(", ", names.ToArray()) + " (" + freeUsed + " by the infirmary's free care)");
            }
            if (still > 0) ScSickness.Append(lines, string.Format(Localization.Get("scDailySickStill"), still));
            return cured;
        }

        // ------------------------------------------------------------------ Treat everyone ----

        /// <summary>The sick or injured members Treat everyone would treat now: at home, not downed; the sick first.</summary>
        public static List<Member> Patients()
        {
            var sick = new List<Member>();
            var hurt = new List<Member>();
            Patients(sick, hurt);
            sick.AddRange(hurt);      // one who is both is in twice: each is its own treatment
            return sick;
        }

        /// <summary>
        /// Treat everyone's patients in two lists (review fix 1): the sick, and the injured. One who is both is in each - her sickness
        /// and her injury are two treatments - and the lists keep which is which.
        /// </summary>
        public static void Patients(List<Member> sick, List<Member> hurt)
        {
            if (!ScRegistry.Ready) return;
            foreach (Member m in ScRegistry.Members.Values)
            {
                if (!ScSickness.AtHome(m) || ScDowned.MemberDown(m)) continue;
                if (ScSickness.IsSick(m)) sick.Add(m);
                if (m.Injured) hurt.Add(m);
            }
        }

        /// <summary>
        /// Treat everyone's treatments (review fix 1): the sick list first (each is cured), then the injured list (each is no longer
        /// injured), one heal each from the open Meds bundle (per heals a bundle, a new one opened while meds last). One who is both
        /// is in both lists and is cured once and healed once. sickDone and hurtDone count the treatments given, left the ones the
        /// meds didn't reach, used the bundles opened (meds goes down by it). Touches only the members and the counts.
        /// </summary>
        public static void TreatLists(List<Member> sick, List<Member> hurt, ref int meds, int per, out int sickDone, out int hurtDone, out int left, out int used)
        {
            int free = 0, clinic = 0, healsLeft = 0;
            sickDone = hurtDone = left = used = 0;
            int ns = sick != null ? sick.Count : 0, nh = hurt != null ? hurt.Count : 0;
            for (int i = 0; i < ns + nh; i++)
            {
                if (Step(true, false, ref free, ref clinic, ref healsLeft, ref meds, ref used, per) == CareNone) { left++; continue; }
                if (i < ns) { ScSickness.Cure(sick[i]); sickDone++; }
                else { hurt[i - ns].Injured = false; hurtDone++; }
            }
        }

        /// <summary>Why Treat everyone can't act now (null: it can). Any machine (a client's is a hint).</summary>
        public static string WhyNotTreat()
        {
            if (!ScRegistry.Ready || !ScRegistry.Community.HasHome) return Localization.Get("scNeedHome");
            if (Level() < 1) return Localization.Get("scInfNone");
            if (ScFacDay.UsedToday(Id)) return Localization.Get("scInfTreatUsed");
            if (Patients().Count == 0) return Localization.Get("scInfTreatNobody");
            if (ScRegistry.Community.Get(Resource.Meds) <= 0) return Localization.Get("scInfTreatNoMeds");
            return null;
        }

        /// <summary>
        /// Treat everyone (server, facility.do): every sick or injured member at home now, the sick first, at the normal price - a
        /// Meds bundle heals 1 + the medic's stars x MedicPerStar + the Infirmary's medic bonus. As many as the Meds allow; once a day.
        /// </summary>
        public static bool Treat(EntityPlayer player, out string message)
        {
            if (!ScCommunity.IsHost || !ScRegistry.Loaded) { message = Localization.Get("scHostOnly"); return false; }
            message = WhyNotTreat();
            if (message != null) return false;
            try
            {
                Community c = ScRegistry.Community;
                Member medic;
                int medicStars = ScSkills.BestSpecialist(Specialty.Medicine, out medic);
                int per = 1 + (int)Math.Floor(medicStars * ScConfig.MedicPerStar) + MedicBonus(medic);
                int meds = c.Get(Resource.Meds), before = meds, used, sick, hurt, left;
                // review fix 1: the sick and the injured in their own lists - one who is both gets two treatments, each counted once
                var sickList = new List<Member>();
                var hurtList = new List<Member>();
                Patients(sickList, hurtList);
                TreatLists(sickList, hurtList, ref meds, per, out sick, out hurt, out left, out used);
                if (meds != before) c.Add(Resource.Meds, meds - before);
                // round FA2b: the bookkeeping above is all of it; the treated patients lying down stay in bed until a medic has been to them
                ScPatients.OnTreatEveryone(medic, sickList, sick, hurtList, hurt);
                if (ScRegistry.Loaded) ScFacDay.Mark(ScRegistry.Community, Id, ScCommunity.Today);   // facday=infirmary:D (server)
                if (sick + hurt > 0 && medic != null && medicStars > 0) ScSkills.AddSpecialtyXp(medic, 2f);
                ScMorale.Recompute();
                ScRegistry.SaveAtomic();
                message = string.Format(Localization.Get(left > 0 ? "scInfTreatedShort" : "scInfTreated"), sick, hurt, before - meds, left);
                ScLog.Out("infirmary: Treat everyone" + (player != null ? " by " + player.EntityName : "") + " - " + sick + " sick and " + hurt + " injured treated for "
                          + (before - meds) + " meds (" + per + " heal(s) a bundle), " + left + " left untreated; " + meds + " meds left");
                return true;
            }
            catch (Exception e)
            {
                ScLog.Once("infirmary-treat", e);
                message = Localization.Get("scInternal");
                return false;
            }
        }

        // ------------------------------------------------------------------ Dry out (the hidden Alcoholic's cure) ----

        /// <summary>Her drinker trait that the community knows (DrinkEvery &gt; 0, not concealed); null: none.</summary>
        public static TraitDef KnownDrinker(Member m)
        {
            if (m == null) return null;
            for (int i = 0; i < m.Traits.Count; i++)
            {
                TraitDef t = ScTraits.Find(m.Traits[i]);
                if (t != null && t.DrinkEvery > 0 && !ScTraits.Conceals(m, t.Name)) return t;
            }
            return null;
        }

        /// <summary>
        /// Is she drying out now (any machine)? Never while DryOutDays is 0 or less (review fix 4): her course stops at the next
        /// rollover (SettleOff) or a pick of Dry out, and until then she drinks as before - no freeze.
        /// </summary>
        public static bool DryingOut(Member m) { return m != null && m.DryOut >= 0 && ScConfig.DryOutDays > 0; }

        /// <summary>
        /// Review fix 4, server: with DryOutDays 0 or less one still on a course stops as a pick of Dry out stops her - DryOut
        /// cleared, her drink clock restarted at day - so she gets neither a withdrawal for the days she was drying out nor a
        /// freeze. True when she was stopped now. ScHidden.Daily calls it before her drink, DryOutDaily for everyone.
        /// </summary>
        internal static bool SettleOff(Member m, int day, StringBuilder lines)
        {
            if (m == null || m.DryOut < 0 || ScConfig.DryOutDays > 0) return false;
            int had = m.DryOut;
            m.DryOut = -1;
            m.DrankDay = day;
            ScLog.Out("dry out: " + m.Name + " stops after " + had + " day(s) - DryOutDays is " + ScConfig.DryOutDays + " (her drink clock starts again on day " + day + ")");
            // FA2a re-check: the morning summary says so - once, as her course is gone after this
            ScSickness.Append(lines, string.Format(Localization.Get("scDailyDryOutOff"), m.Name));
            return true;
        }

        /// <summary>The card's "day N of D" for one drying out: N clamped to 1..D (review fix 4: never "day 6 of 5" or "of 0").</summary>
        public static int DayShown(int dryOut, int days) { return Math.Max(1, Math.Min(dryOut + 1, Math.Max(1, days))); }

        /// <summary>The best medic at home who is not the patient herself (a resident, not missing, one who may be a medic); null: none.</summary>
        public static Member MedicBesides(Member patient)
        {
            Member best = null;
            if (!ScRegistry.Ready) return null;
            foreach (Member m in ScRegistry.Members.Values)
            {
                if (m == patient || m.Specialty != Specialty.Medicine || !ScSickness.AtHome(m) || !ScTraitEffects.CanBeMedic(m)) continue;
                if (best == null || m.SpecLevel > best.SpecLevel) best = m;
            }
            return best;
        }

        /// <summary>Infirmary beds in its site now (the most that dry out at once).</summary>
        public static int BedsInSite() { return At(ScFacilityKinds.State(Id).In, SlotBed); }

        /// <summary>How many are on a course now (with DryOutDays off too, until the rollover stops them: a pick can stop one).</summary>
        public static int DryingOutCount()
        {
            int n = 0;
            if (!ScRegistry.Ready) return 0;
            foreach (Member m in ScRegistry.Members.Values) if (m.DryOut >= 0) n++;
            return n;
        }

        /// <summary>Why the tab's Dry out can't be used at all now (null: pick a member).</summary>
        public static string WhyNotDryOutAny()
        {
            if (!ScRegistry.Ready || !ScRegistry.Community.HasHome) return Localization.Get("scNeedHome");
            if (DryingOutCount() > 0) return null;                 // stopping one is always possible (review fix 4: before the off check)
            if (ScConfig.DryOutDays <= 0) return Localization.Get("scDryOutOff");
            if (Level() < 1) return Localization.Get("scInfNone");
            foreach (Member m in ScRegistry.Members.Values) if (KnownDrinker(m) != null) return null;
            return Localization.Get("scDryOutNobody");
        }

        /// <summary>Why she can't start drying out now (null: she can). Any machine.</summary>
        public static string WhyNotDryOut(Member m)
        {
            if (m == null) return Localization.Get("scInternal");
            if (ScConfig.DryOutDays <= 0) return Localization.Get("scDryOutOff");
            if (KnownDrinker(m) == null) return string.Format(Localization.Get("scDryOutNotDrinker"), m.Name);
            if (Level() < 1) return Localization.Get("scInfNone");
            if (!ScSickness.AtHome(m)) return string.Format(Localization.Get("scDryOutAway"), m.Name);
            if (MedicBesides(m) == null) return Localization.Get("scDryOutNoMedic");
            int beds = BedsInSite();
            if (DryingOutCount() >= beds) return string.Format(Localization.Get("scDryOutFull"), beds);
            return null;
        }

        /// <summary>
        /// The tab's Dry out for the member picked (server, facility.do): one drying out stops (her drink clock starts again today);
        /// a known drinker starts. True when something changed.
        /// </summary>
        public static bool StartOrStop(Member m, EntityPlayer player, out string message)
        {
            if (!ScCommunity.IsHost || !ScRegistry.Loaded) { message = Localization.Get("scHostOnly"); return false; }
            if (m == null) { message = Localization.Get("scInternal"); return false; }
            if (m.DryOut >= 0)
            {
                int had = m.DryOut;
                m.DryOut = -1;
                m.DrankDay = ScCommunity.Today;         // her clock starts again: no withdrawal for the days she was drying out
                ScRegistry.SaveAtomic();
                message = string.Format(Localization.Get("scDryOutStopped"), m.Name);
                ScLog.Out("dry out: " + m.Name + " stopped after " + had + " of " + ScConfig.DryOutDays + " day(s)" + (player != null ? " by " + player.EntityName : ""));
                return true;
            }
            message = WhyNotDryOut(m);
            if (message != null) return false;
            m.DryOut = 0;
            ScRegistry.SaveAtomic();
            Member medic = MedicBesides(m);
            message = string.Format(Localization.Get("scDryOutStarted"), m.Name, ScConfig.DryOutDays, medic != null ? medic.Name : "-");
            ScLog.Out("dry out: " + m.Name + " starts drying out (" + ScConfig.DryOutDays + " day(s)), medic " + (medic != null ? medic.Name : "none")
                      + (player != null ? ", by " + player.EntityName : ""));
            return true;
        }

        /// <summary>
        /// The rollover's Dry out: each one drying out counts a day while she is at home, the Infirmary works and another medic is at
        /// home (else the day waits, and the day's summary says why: one line each, once a rollover); at DryOutDays her drinker
        /// traits go (Done). One no longer a drinker stops. With DryOutDays off everyone still on a course stops (SettleOff). Server only.
        /// </summary>
        internal static void DryOutDaily(int day, StringBuilder lines)
        {
            if (!ScRegistry.Loaded) return;
            foreach (Member m in new List<Member>(ScRegistry.Members.Values))
            {
                try
                {
                    if (m.DryOut < 0) continue;
                    if (SettleOff(m, day, lines)) continue;           // review fix 4: off - she stops, no withdrawal and no freeze
                    if (KnownDrinker(m) == null) { m.DryOut = -1; ScLog.Out("dry out: " + m.Name + " is no longer a known drinker - stopped"); continue; }
                    Member medic = MedicBesides(m);
                    string waits = WaitKey(ScSickness.AtHome(m), Level(), medic != null);
                    if (waits != null)
                    {
                        ScLog.Out("dry out: " + m.Name + "'s day " + (m.DryOut + 1) + " waits (" + waits + ")");
                        ScSickness.Append(lines, string.Format(Localization.Get(waits), m.Name));    // review fix 4: the summary says so
                        continue;
                    }
                    m.DryOut++;
                    if (m.DryOut < ScConfig.DryOutDays) { ScLog.Out("dry out: " + m.Name + " day " + m.DryOut + " of " + ScConfig.DryOutDays + " (medic " + medic.Name + ")"); continue; }
                    string trait = Done(m);
                    ScSickness.Append(lines, string.Format(Localization.Get("scDailyDryOutDone"), m.Name, ScTraits.Display(trait)));
                    if (medic.Specialty == Specialty.Medicine) ScSkills.AddSpecialtyXp(medic, 2f);
                }
                catch (Exception e)
                {
                    ScLog.Once("dryout-daily-" + e.GetType().Name, e);
                }
            }
        }

        /// <summary>
        /// Why her Dry out day waits, as the summary line's key (null: it counts) - away first, then no working Infirmary, then no
        /// other medic at home (review fix 4).
        /// </summary>
        public static string WaitKey(bool atHome, int level, bool medic)
        {
            if (!atHome) return "scDailyDryOutWaitAway";
            if (level < 1) return "scDailyDryOutWaitNoInf";
            if (!medic) return "scDailyDryOutWaitNoMedic";
            return null;
        }

        /// <summary>Dry out done: her drinker traits (and their withdrawal) go, her buffs and cvars follow. Returns the trait's name.</summary>
        internal static string Done(Member m)
        {
            TraitDef first = KnownDrinker(m);
            string name = first != null ? first.Name : "";
            EntityAlive npc = ScCommunity.FindNpc(m.Id);
            if (npc != null) ScTraits.RemoveBuffs(m, npc);
            var gone = new List<string>();
            for (int i = m.Traits.Count - 1; i >= 0; i--)
            {
                TraitDef t = ScTraits.Find(m.Traits[i]);
                if (t == null || t.DrinkEvery <= 0 || ScTraits.Conceals(m, t.Name)) continue;
                gone.Add(m.Traits[i]);
                m.Traits.RemoveAt(i);
            }
            m.Revealed.RemoveAll(r => !m.Traits.Exists(x => string.Equals(x, r, StringComparison.OrdinalIgnoreCase)));
            m.MoodMods.RemoveAll(x => string.Equals(x.Why, ScHidden.WhyWithdrawal, StringComparison.OrdinalIgnoreCase)
                                      && gone.Exists(g => string.Equals(g, x.Trait, StringComparison.OrdinalIgnoreCase)));
            m.DryOut = -1;
            m.DrankDay = -1;
            if (npc != null)
            {
                ScTraits.ApplyBuffs(m, npc);
                ScSkills.StampCvars(m, npc);
            }
            ScMorale.Recompute();
            ScLog.Out("dry out: " + m.Name + " dried out - " + string.Join(", ", gone.ToArray()) + " gone" + (npc == null ? " (not loaded: her buffs follow when she is)" : ""));
            return name;
        }

        // ------------------------------------------------------------------ the checklist and the console ----

        /// <summary>The checklist rows now (XUiC_ScFacilityHud through FacDef.Checklist). Any machine: a client reads its copy.</summary>
        public static List<FacCheck> Checklist(FacState s)
        {
            int have = ScRegistry.Ready ? ScRegistry.Community.Get(Resource.Materials) : 0;
            return ChecklistFor(s, ScFacilityKinds.Bought(Id), ScFacilityKinds.Top(Id), have);
        }

        /// <summary>
        /// The level the player works toward (ScLounge.Target): its beds, its IV stand and sink (one row when both are needed), its
        /// X-ray viewer ("power it" when one is there unlit), the level to buy; then what is too far (beds and equipment: the
        /// cabinets and curtains outside the site are left out).
        /// </summary>
        public static List<FacCheck> ChecklistFor(FacState s, int bought, int top, int materials)
        {
            var o = new List<FacCheck>();
            int target = ScLounge.Target(bought, s.Allowed, top);
            int beds = At(s.In, SlotBed), iv = At(s.In, SlotIv), sinks = At(s.In, SlotSink), xray = At(s.In, SlotXRay), xrayOff = At(s.OffIn, SlotXRay);
            int[] steps = ScConfig.InfirmaryLevelBeds;
            if (target <= 0) o.Add(new FacCheck(Localization.Get("scUiFacTopLevel"), FacCheck.Done));
            else
            {
                int want = steps != null && target <= steps.Length ? steps[target - 1] : 0;
                o.Add(new FacCheck(string.Format(Localization.Get("scFacHudInfBeds"), target, beds, want), beds >= want ? FacCheck.Done : FacCheck.Todo));
                bool needIv = Needs(ScConfig.InfirmaryIvFromLevel, target), needSink = Needs(ScConfig.InfirmarySinkFromLevel, target);
                if (needIv && needSink)
                    o.Add(new FacCheck(string.Format(Localization.Get("scFacHudInfIvSink"), Math.Min(1, iv), Math.Min(1, sinks)), iv >= 1 && sinks >= 1 ? FacCheck.Done : FacCheck.Todo));
                else if (needIv) o.Add(new FacCheck(string.Format(Localization.Get("scFacHudInfIv"), Math.Min(1, iv)), iv >= 1 ? FacCheck.Done : FacCheck.Todo));
                else if (needSink) o.Add(new FacCheck(string.Format(Localization.Get("scFacHudInfSink"), Math.Min(1, sinks)), sinks >= 1 ? FacCheck.Done : FacCheck.Todo));
                if (Needs(ScConfig.InfirmaryXRayFromLevel, target))
                    o.Add(xray >= 1 ? new FacCheck(Localization.Get("scFacHudInfXRayOn"), FacCheck.Done)
                          : xrayOff > 0 ? new FacCheck(Localization.Get("scFacHudInfXRayPower"), FacCheck.Todo)
                          : new FacCheck(Localization.Get("scFacHudInfXRay"), FacCheck.Todo));
                if (target > Math.Max(1, bought))
                    o.Add(new FacCheck(string.Format(Localization.Get("scFacHudBuy"), target, ScFacilityKinds.CostOf(target), materials), FacCheck.Todo));
            }
            string far = FarText(s);
            if (far.Length > 0) o.Add(new FacCheck(string.Format(Localization.Get(s.Custom ? "scFacHudOutside" : "scFacHudFar"), far), FacCheck.Note));
            return o;
        }

        /// <summary>The counted pieces outside the site, as words: FarTextFor with the beds and IV stands near a cabinet (NearOut).</summary>
        public static string FarText(FacState s) { int[] n = NearOut(s); return FarTextFor(s, n[0], n[1]); }

        /// <summary>
        /// The counted pieces outside the site, as words (review fix 5): nothing without a site (no cabinet, no "too far from its
        /// cabinet"); the X-ray viewers (SC's own block, always the player's); the beds only up to nearBeds and the IV stands only
        /// up to nearIv (FA2a re-check) - the ones within twice InfirmaryRadius of a cabinet (NearBedsFor), so a hospital's beds
        /// and stands across the base aren't named for ever. Other cabinets, sinks (a kitchen's or a bathroom's) and curtains are
        /// never "too far".
        /// </summary>
        public static string FarTextFor(FacState s, int nearBeds, int nearIv)
        {
            if (s == null || !s.HasSite || s.Out == null) return "";
            var out2 = (int[])s.Out.Clone();
            if (out2.Length > SlotCabinet) out2[SlotCabinet] = 0;
            if (out2.Length > SlotSink) out2[SlotSink] = 0;
            if (out2.Length > SlotCurtain) out2[SlotCurtain] = 0;
            if (out2.Length > SlotBed) out2[SlotBed] = Math.Max(0, Math.Min(out2[SlotBed], nearBeds));
            if (out2.Length > SlotIv) out2[SlotIv] = Math.Max(0, Math.Min(out2[SlotIv], nearIv));
            return ScFacilityKinds.CountsText(Id, out2);
        }

        /// <summary>
        /// The pieces of one kind (bed) outside the site at anchor (radius sideways, span up or down) that lie within twice radius
        /// sideways and twice span up or down of any cabinet piece (review fix 5; the FA2a re-check counts IV stands with it too).
        /// Pure.
        /// </summary>
        public static int NearBedsFor(IList<FacPiece> pieces, Vector3i anchor, byte bed, byte cabinet, int radius, int span)
        {
            if (pieces == null) return 0;
            var cabs = new List<Vector3i>();
            foreach (FacPiece f in pieces) if (f.Kind == cabinet) cabs.Add(f.Pos);
            int n = 0, r2 = 2 * Math.Max(0, radius), v2 = 2 * Math.Max(0, span);
            foreach (FacPiece f in pieces)
            {
                if (f.Kind != bed || XUiC_ScFacilityHud.InSite(f.Pos, anchor, radius, span)) continue;
                foreach (Vector3i c in cabs)
                    if (XUiC_ScFacilityHud.InSite(f.Pos, c, r2, v2)) { n++; break; }
            }
            return n;
        }

        /// <summary>
        /// Round BX1: NearBedsFor for the site's area - outside box, and (custom: an area set by hand) within radius sideways and
        /// span up or down of the box itself (decision 92's "near" for an area: the research's A2), else (the default square) the
        /// old rule: within twice radius and twice span of any cabinet. Pure.
        /// </summary>
        public static int NearBedsFor(IList<FacPiece> pieces, FacBox box, bool custom, byte bed, byte cabinet, int radius, int span)
        {
            if (pieces == null) return 0;
            if (!custom)
            {
                // the default square is Around(anchor, radius, span): its center is the anchor
                var anchor = new Vector3i((box.X1 + box.X2) / 2, (box.Y1 + box.Y2) / 2, (box.Z1 + box.Z2) / 2);
                return NearBedsFor(pieces, anchor, bed, cabinet, radius, span);
            }
            FacBox near = box.Expand(radius, span);
            int n = 0;
            foreach (FacPiece f in pieces)
                if (f.Kind == bed && !box.Contains(f.X, f.Y, f.Z) && near.Contains(f.X, f.Y, f.Z)) n++;
            return n;
        }

        /// <summary>
        /// FA2a re-check: the beds and the IV stands near a cabinet outside the site, { beds, iv } (NearBedsFor each). Server: from
        /// the scan's pieces, cached on the state (FacState.Near; Derive keeps a state until the pieces change, and each community
        /// has its own); a client: the server's figures (faclv='s extras: Extras). Never null.
        /// </summary>
        public static int[] NearOut(FacState s)
        {
            try
            {
                if (s == null || !s.HasSite) return new int[2];
                if (ScMirror.Active || !ScRegistry.Loaded) return new[] { s.Extra1(0), s.Extra1(1) };
                if (s.Near != null && s.Near.Length >= 2) return s.Near;
                FacDef d = ScFacilityKinds.Def(Id);
                if (d == null) return new int[2];
                List<FacPiece> all = ScFacilityKinds.AllPieces(ScRegistry.Community);
                s.Near = new[] { NearBedsFor(all, s.Box, s.Custom, bedKind, cabinetKind, d.Radius(), d.Span()),      // round BX1: the area
                                 NearBedsFor(all, s.Box, s.Custom, ivKind, cabinetKind, d.Radius(), d.Span()) };
                return s.Near;
            }
            catch (Exception e)
            {
                ScLog.Once("infirmary-near-beds", e);
                return new int[2];
            }
        }

        /// <summary>The beds near a cabinet outside the site (NearOut's first figure).</summary>
        public static int NearBedsOut(FacState s) { return NearOut(s)[0]; }

        /// <summary>Server (ScFacilityKinds.EncodeDerived): what clients get - the beds and the IV stands near a cabinet outside the site.</summary>
        internal static int[] Extras(FacState s) { return (int[])NearOut(s).Clone(); }

        /// <summary>The tab's and the checklist's "Level 3 needs: ..." for the level worked toward ("" when nothing is missing).</summary>
        public static string NeedsText(FacState s, int bought, int top)
        {
            int target = s.HasSite ? ScLounge.Target(bought, s.Allowed, top) : 1;
            if (target <= 0) return "";
            // round BX1: an area set by hand may hold no cabinet (level 0, "needs" names it); the square always has its anchor
            int cabinets = !s.HasSite ? 0 : s.Custom ? At(s.In, SlotCabinet) : Math.Max(1, At(s.In, SlotCabinet));
            List<string> miss = MissingFor(target, cabinets, At(s.In, SlotBed), At(s.In, SlotIv), At(s.In, SlotSink),
                                           At(s.In, SlotXRay), At(s.OffIn, SlotXRay), ScConfig.InfirmaryLevelBeds, ScConfig.InfirmaryIvFromLevel,
                                           ScConfig.InfirmarySinkFromLevel, ScConfig.InfirmaryXRayFromLevel);
            return MissingText(target, miss);
        }

        /// <summary>sc facility's Infirmary line: the care now, who is sick, injured or drying out.</summary>
        public static string ConsoleLine()
        {
            int lv = Level();
            Member medic;
            int stars = ScSkills.BestSpecialist(Specialty.Medicine, out medic);
            int sick = 0, hurt = 0;
            var dry = new List<string>();
            foreach (Member m in ScRegistry.Members.Values)
            {
                if (ScSickness.IsSick(m)) sick++;
                if (m.Injured) hurt++;
                if (m.DryOut >= 0) dry.Add(m.Name + " " + m.DryOut + "/" + ScConfig.DryOutDays + (DryingOut(m) ? "" : " (off: stops at the rollover)"));
            }
            return "infirmary: level " + lv + " treats " + FreeCareToday() + " free at the rollover; a bundle heals " + (1 + (int)Math.Floor(stars * ScConfig.MedicPerStar) + MedicBonus(medic))
                   + " (medic " + (medic != null ? medic.Name + " " + stars : "none") + ", +" + MedicBonus(medic) + " from the infirmary); " + sick + " sick, " + hurt + " injured; Treat everyone "
                   + (ScFacDay.UsedToday(Id) ? "used today" : "not used today") + "; drying out: " + (dry.Count > 0 ? string.Join(", ", dry.ToArray()) : "nobody")
                   + "; next rollover needs " + ScStockpile.MedsForRollover() + " meds";
        }

        /// <summary>
        /// Round FA2b's seam: the Infirmary bed pieces in the site now (server: the scan's facpieces; a client has none). Each is the
        /// bed's parent cell and rotation, as the scan saw it.
        /// </summary>
        public static List<FacPiece> SiteBeds()
        {
            var o = new List<FacPiece>();
            try
            {
                if (!ScRegistry.Loaded || ScMirror.Active) return o;
                FacDef d = ScFacilityKinds.Def(Id);
                FacState s = ScFacilityKinds.State(Id);
                if (d == null || !s.Anchored) return o;               // round BX1 (review fix 1): an area set by hand with no cabinet has no beds
                foreach (FacPiece f in ScFacilityKinds.AllPieces(ScRegistry.Community))
                    if (f.Kind == bedKind && s.Box.Contains(f.X, f.Y, f.Z)) o.Add(f);          // round BX1: the Infirmary's area
            }
            catch (Exception e)
            {
                ScLog.Once("infirmary-site-beds", e);
            }
            return o;
        }
    }
}
