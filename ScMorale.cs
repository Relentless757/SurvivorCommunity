using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Community morale (0-100) and each survivor's mood, recomputed from the registry (State of Decay
    /// style: food days, thirst, medicine, beds, facilities, the other resources, traits, recent deaths, outposts,
    /// the Activities' round of drinks, E6's enclaves: allies, Comfort in Numbers, a group lost; I3's infestations near home). Morale
    /// drives: XP x1.5 above HighMoraleThreshold (ScSkills.AddXp), (P2) no refusal of orders by default (RefuseOrdersBelowMood)
    /// (ScCommunity.Follow), and below LowMoraleThreshold for LowMoraleDays in a row the unhappiest survivor
    /// threatens to leave and does so the next day unless morale recovers. The player sees it as the
    /// buffSCMorale HUD icon (cvar sc_morale) while the community has members.
    /// </summary>
    public static class ScMorale
    {
        public const string HudBuff = "buffSCMorale";
        public const string HudCvar = "sc_morale";

        /// <summary>Round MP6 (part H): a community's console override - one per community (ScHomeState).</summary>
        private sealed class OverrideState { public int Value = -1; }
        private static readonly ScHomeState<OverrideState> overrides = new ScHomeState<OverrideState>();
        /// <summary>Console override for testing (-1 = none). Round MP6 (part H): the community in scope's (the console's).</summary>
        public static int Override { get { return overrides.Current.Value; } set { overrides.Current.Value = value; } }

        /// <summary>Round MP6 (part H): one per community (ScHomeState) - each community's HUD is kept on its own clock.</summary>
        private static readonly ScHomeState<ScHomeTimer> huds = new ScHomeState<ScHomeTimer>();
        private static float nextHud { get { return huds.Current.Next; } set { huds.Current.Next = value; } }

        public struct Parts
        {
            public int Food, Meds, Beds, Facilities, Supplies, Traits, Deaths;
            /// <summary>SurvivorOrigins' Leadership: a positive part ($soLeadMorale); its shield already shrank the negative ones.</summary>
            public int Leadership;
            /// <summary>Outposts: +OutpostMoralePer per producing outpost (capped), minus the fading penalty for lost ones.</summary>
            public int Territory;
            /// <summary>Base defence: home attacks held lately, less those lost without the player (DefenceTriumph - DefenceLoss, each fading a point a day).</summary>
            public int Defence;
            /// <summary>Thirst (round wl): -20 while the last rollover ran short of water (a water outpost's cistern floors it), else 0.</summary>
            public int Water;
            /// <summary>
            /// Activities (round wl): the round of drinks while it lasts. Round ME1: plus the morale other mods give through the
            /// sc_morale_extra cvars (ScMoraleExtra.Shown() of it; no part of its own, so parts= and the protocol stay as they were).
            /// </summary>
            public int Activity;
            /// <summary>Round fd1: the feast while it lasts (+), rationing's penalty while it lasts (-).</summary>
            public int Feast, Rationing;
            /// <summary>
            /// E6 (ScEncAllies): Allies, +EnclaveAllyMorale per Allied enclave up to EnclaveAllyMoraleCap; Comfort in Numbers,
            /// +EnclaveBenefitMorale for each such ally (past that cap); Enclave lost, the fading -EnclaveLostMorale for each
            /// Friendly or Allied group lost (Community.EnclaveLoss).
            /// </summary>
            public int Allies, Comfort, EnclaveLost;
            /// <summary>
            /// I3, infestations near home (ScInfestations.NearHome): minus each of the nearest InfestHomeMoraleNests nests' distance
            /// band cost (InfestHomeMoraleBands), at most InfestHomeMoraleCap in all; 0 with no home.
            /// </summary>
            public int Nests;
            /// <summary>
            /// Round FA1: the Lounge (ScLounge.Morale: +2/+4/+6 by its level, x the entertainer's multiplier) and the Latrines
            /// (ScLatrine.Morale: +2 with enough clean ones, -2 per one short, 0 with no need). FacilityCut: what the cap
            /// (FacilityMoraleCap, decision 6) took off the positive part of Facilities + Lounge + Latrines (from Facilities first).
            /// </summary>
            public int Lounge, Latrines, FacilityCut;
            /// <summary>Round LG1: recreation's boosts running (ScRecreation.Morale), at most RecreationMoraleCap, outside FacilityMoraleCap.</summary>
            public int Recreation;
            /// <summary>
            /// Whole days the food lasts at the next rollover's use, the cook's saving included (round ie1: ScEconomy.FoodEaten,
            /// the figure the rollover takes; it ignored the cook and showed a fraction before), less what an ordinary day brings
            /// in (round MF1: ScEconomy.FoodDaysLeft, the window's days under the food). 99 = nobody eats, or what comes in covers
            /// the day.
            /// </summary>
            public int FoodDays;
            /// <summary>Whole days the water lasts at today's use less what the wells and dew collectors add (99 = no need / more made than drunk).</summary>
            public int WaterDays;
            public int Total;
            /// <summary>
            /// The review of ie1 (M1): Total with the food term as if the community were fed (the same as Total when it is not
            /// hungry, or with a console override). A member whose trait spares her the hunger (Eats Like a Bird) takes her mood
            /// from this, so going hungry lowers it neither through her own -10 nor through the community's food term.
            /// </summary>
            public int FedTotal;
        }

        // round ie1: DailyFoodNeed / DailyWaterShortfall are gone - ScEconomy.FoodEaten and WaterShortfall are the rollover's own
        // figures, read here, by the windows and by the Home Status panel alike

        /// <summary>Computes every term without storing anything.</summary>
        public static Parts Compute()
        {
            // round MP1: a client shows the server's terms (they read the server's runtime state, its Leadership and power)
            if (ScMirror.Active)
            {
                Parts mp;
                if (ScMirror.TryParts(out mp)) return mp;
            }
            Community c = ScRegistry.Community;
            var p = new Parts();
            int members = ScRegistry.Members.Count;
            p.FoodDays = ScEconomy.FoodDaysLeft();      // round MF1: the Food tile's days - what comes in each day counts
            if (c.Hungry) p.Food = ScOutpostPerks.PerkActive(Resource.Food) ? Math.Max(-20, ScConfig.OutpostCanteenFloor) : -20;   // a food outpost's canteen
            else p.Food = Mathf.Clamp((Math.Min(p.FoodDays, 30) - 2) * 4, -10, 20);          // whole days: -8, -4, 0, +4 ... +20

            bool injuredNoMeds = false;
            foreach (var m in ScRegistry.Members.Values) if (m.Injured && c.Get(Resource.Meds) <= 0) { injuredNoMeds = true; break; }
            p.Meds = injuredNoMeds ? -10 : (c.Get(Resource.Meds) > 0 ? 5 : 0);

            int deficit = members - ScEncAllies.TotalBeds();       // E6: an ally's Overflow Barracks counts
            p.Beds = members == 0 ? 0 : (deficit <= 0 ? 10 : Math.Max(-15, -5 * deficit));

            p.Facilities = Math.Min(15, 3 * c.Facilities);
            p.Lounge = ScLounge.Morale();                           // round FA1
            p.Latrines = ScLatrine.Morale();
            p.Supplies = (c.Get(Resource.Ammo) > 0 ? 2 : 0) + (c.Get(Resource.Materials) > 0 ? 2 : 0) + (c.Get(Resource.Fuel) > 0 ? 2 : 0);
            foreach (var m in ScRegistry.Members.Values) p.Traits += ScTraits.MoraleOffset(m);
            p.Deaths = -Mathf.RoundToInt(c.DeathPenalty);
            int producing = 0;
            foreach (Outpost o in ScRegistry.Outposts) if (o.State == OutpostState.Active) producing++;
            p.Territory = Math.Min(ScConfig.OutpostMoraleCap, ScConfig.OutpostMoralePer * producing) - Mathf.RoundToInt(c.OutpostLoss)
                          + Mathf.RoundToInt(c.OutpostTriumph);
            p.Defence = Mathf.RoundToInt(c.DefenceTriumph - c.DefenceLoss);       // D4: fights lost without the player count against it
            // round wl: thirst works like hunger (a water outpost's cistern is the canteen's twin); the round of drinks
            p.WaterDays = ScEconomy.DaysOf(c.Get(Resource.Water), ScEconomy.WaterShortfall());
            if (c.Thirsty) p.Water = ScOutpostPerks.PerkActive(Resource.Water) ? Math.Max(-20, ScConfig.OutpostCisternFloor) : -20;
            p.Activity = ScActivities.MoraleBonus() + ScMoraleExtra.Value();     // round ME1: other mods' morale adds to the round's
            p.Feast = ScActivities.FeastMoraleNow();               // round fd1
            p.Rationing = ScActivities.RationMoraleNow();
            // E6: the allies, an ally's Comfort in Numbers, and the groups lost lately
            p.Allies = ScEncAllies.AlliesMorale();
            p.Comfort = ScEncAllies.ComfortMorale();
            p.EnclaveLost = -Mathf.RoundToInt(c.EnclaveLoss);
            p.Nests = -ScInfestations.NestsMorale();             // I3: the infestations near home

            // SurvivorOrigins' Leadership (0 / 0 without it): a part of its own, and a shield that shrinks every
            // negative part toward 0 (never past it)
            p.Leadership = ScLeadership.MoraleBonus();
            int shield = ScLeadership.Shield();
            if (shield > 0)
            {
                p.Food = ScLeadership.Shielded(p.Food, shield);
                p.Meds = ScLeadership.Shielded(p.Meds, shield);
                p.Beds = ScLeadership.Shielded(p.Beds, shield);
                p.Traits = ScLeadership.Shielded(p.Traits, shield);
                p.Deaths = ScLeadership.Shielded(p.Deaths, shield);
                p.Territory = ScLeadership.Shielded(p.Territory, shield);
                p.Defence = ScLeadership.Shielded(p.Defence, shield);
                p.Water = ScLeadership.Shielded(p.Water, shield);
                p.EnclaveLost = ScLeadership.Shielded(p.EnclaveLost, shield);
                p.Nests = ScLeadership.Shielded(p.Nests, shield);
                p.Rationing = ScLeadership.Shielded(p.Rationing, shield);
                p.Latrines = ScLeadership.Shielded(p.Latrines, shield);     // round FA1: short of latrines is a negative part too
            }
            // round FA1 (decision 6): the positive part of Facilities + Lounge + Latrines together at most FacilityMoraleCap; negatives never
            p.FacilityCut = ScFacilityKinds.ApplyMoraleCap(ref p.Facilities, ref p.Lounge, ref p.Latrines, ScConfig.FacilityMoraleCap);
            p.Recreation = ScRecreation.Morale();                  // round LG1: its own cap, not the facilities'

            int total = 50 + p.Food + p.Meds + p.Beds + p.Facilities + p.Supplies + p.Traits + p.Deaths + p.Leadership + p.Territory + p.Defence
                        + p.Water + p.Activity + p.Feast + p.Rationing + p.Allies + p.Comfort + p.EnclaveLost + p.Nests
                        + p.Lounge + p.Latrines                  // round FA1
                        + p.Recreation;                          // round LG1
            p.Total = Mathf.Clamp(total, 0, 100);
            p.FedTotal = p.Total;
            if (c.Hungry)
            {
                int fed = Mathf.Clamp((Math.Min(p.FoodDays, 30) - 2) * 4, -10, 20);
                if (shield > 0) fed = ScLeadership.Shielded(fed, shield);
                p.FedTotal = Mathf.Clamp(total - p.Food + fed, 0, 100);
            }
            if (Override >= 0) p.Total = p.FedTotal = Mathf.Clamp(Override, 0, 100);
            return p;
        }

        /// <summary>Stores morale and every member's mood. Returns the morale.</summary>
        public static int Recompute()
        {
            try
            {
                // round MP1: stored only in the real registry - a client's copy keeps the server's morale and moods (the window asks)
                if (!ScRegistry.Loaded) return ScRegistry.Community.Morale;
                Community c = ScRegistry.Community;
                Parts p = Compute();
                c.Morale = p.Total;
                foreach (var m in ScRegistry.Members.Values)
                {
                    // round ie1 (the user's D1): hunger does not lower the mood of one whose trait says so (Eats Like a Bird) -
                    // neither her own -10 nor the community's hungry food term (the review's M1: she starts from FedTotal)
                    bool spared = c.Hungry && ScTraits.NoHungerMood(m);
                    int mood = (spared ? p.FedTotal : c.Morale) + ScTraits.MoodOffset(m) - (m.Injured ? 15 : 0) - (c.Hungry && !spared ? 10 : 0) - (c.Thirsty ? 10 : 0) + ScGarrison.MoodOffset(m);
#if SC_V34
                    mood += ScBond.MoodTerm(m);        // round U4: her Bond (0-XNPCCore's relationship events, SC-owned)
                    mood += ScTraitEffects.SituationalMood(m);   // round m1t: Night Owl on a night watch
                    mood += ScHidden.MoodTerm(m);                // round H1: her timed terms (a withdrawal), a drinker's extra lift from a round
                    mood += ScSickness.MoodTerm(m);              // round FA2a: latrine sickness (-LatrineSickMood while sick)
                    mood += ScPatients.MoodTerm(m);              // round FA2b: lying in an Infirmary bed with a clean curtain beside it (+InfirmaryCurtainMood)
#endif
                    mood += ScWatchFatigue.MoodTerm(m);   // round m1f (BD1): a long watch tires, a night watch suits a night person
                    m.Mood = Mathf.Clamp(mood, 0, 100);
                }
                // a threat is withdrawn the moment morale is back above the line (not only at the next rollover)
                if (c.ThreatMemberId >= 0 && c.Morale >= ScConfig.LowMoraleThreshold)
                {
                    Member t = ScRegistry.GetMember(c.ThreatMemberId);
                    c.ThreatMemberId = -1;
                    c.LowMoraleDays = 0;
                    if (t != null)
                    {
                        // round MP0: the community's news, to every community player online, no longer the host alone
                        // round MP4 (part: tells): this file's tells go by localization key (ScCommunity.TellKey / ScPlayers.TellCommunityKey), so each player reads them in their own language
                        ScPlayers.TellCommunityKey("scThreatCalmed", "", t.Name);
                        ScLog.Out(t.Name + " withdrew the threat to leave (morale " + c.Morale + ")");
                    }
                    ScRegistry.SaveAtomic();
                }
                ScMoraleVoice.TrackBand(c);   // round vo10: the line said when morale first drops into Uneasy or Breaking
                return c.Morale;
            }
            catch (Exception e)
            {
                ScLog.Once("morale", e);
                return ScRegistry.Community.Morale;
            }
        }

        // ---- round vo10: the morale bands, shared by the community window and the low-morale voice lines ----

        /// <summary>Round vo10: Band's values, worst first (a lower value is a worse band).</summary>
        public const int BandBreaking = 0, BandUneasy = 1, BandSteady = 2;

        /// <summary>
        /// Round vo10: the band of a morale or a mood - Steady from 50 (Thriving above HighMoraleThreshold is part of it), Uneasy
        /// from LowMoraleThreshold, Breaking below. The community window's word, color and fill (XUiC_ScCommunity.BandWord,
        /// BandColor, BandFillSprite) and the low-morale voice lines (ScMoraleVoice) all read it, so they agree.
        /// </summary>
        public static int Band(int v)
        {
            if (v >= 50) return BandSteady;
            if (v >= ScConfig.LowMoraleThreshold) return BandUneasy;
            return BandBreaking;
        }

        /// <summary>
        /// Round vo10 (the user's decision 1): the band a member speaks from - her own mood's, except that the member threatening
        /// to leave counts as Breaking whatever her mood (a trait can lift it over the line while morale is low). Any machine (a
        /// client reads its copy of the registry: the mood every 5 s, the threat with the snapshot).
        /// </summary>
        public static int SpeakerBand(Member m)
        {
            if (m == null) return BandSteady;
            if (Threatens(m)) return BandBreaking;
            return Band(m.Mood);
        }

        /// <summary>
        /// Round vo11 (the user's decision 1 of 2026-11-29): the band a member's greetings and
        /// talk openers are picked by. Breaking when SpeakerBand is (her mood under LowMoraleThreshold, or she threatens to
        /// leave); otherwise Uneasy when her own band is, or (GreetBandByCommunity) her community's morale is under 50; else
        /// Steady. Community morale can pull her from Steady to Uneasy, never to Breaking, so the upbeat lines need both her mood
        /// and the HUD's morale at 50 or more. The low-morale lines keep SpeakerBand. Any machine (a client: its copy).
        /// </summary>
        public static int GreetBand(Member m)
        {
            if (m == null) return BandSteady;
            int own = SpeakerBand(m);
            if (own != BandSteady || !ScConfig.GreetBandByCommunity) return own;
            int morale;
            using (ScRegistry.Use(m)) morale = ScRegistry.Community.Morale;
            return Band(morale) == BandSteady ? BandSteady : BandUneasy;
        }

        /// <summary>Round vo11: her community's morale (the HUD's number), read in her community's scope. Any machine.</summary>
        public static int CommunityMoraleOf(Member m)
        {
            if (m == null) return ScRegistry.Community.Morale;
            using (ScRegistry.Use(m)) return ScRegistry.Community.Morale;
        }

        /// <summary>Round vo10: this member is the one threatening to leave her community (its ThreatMemberId).</summary>
        public static bool Threatens(Member m)
        {
            if (m == null) return false;
            using (ScRegistry.Use(m)) return ScRegistry.Community.ThreatMemberId == m.Id;
        }

        public static string Breakdown()
        {
            Parts p = Compute();
            var sb = new StringBuilder();
            sb.Append(string.Format(Localization.Get("scMoraleLine"), p.Total));
            sb.Append('\n').Append(Term("scMoraleFood", p.Food)).Append(FoodDaysText(p));
            if (ScRegistry.Members.Count > 0 || ScRegistry.Community.HomeWater > 0)
                sb.Append('\n').Append(Term("scMoraleWater", p.Water)).Append(DaysLeft(p.WaterDays))
                  .Append(' ').Append(string.Format(Localization.Get("scMoraleWaterMade"), ScRegistry.Community.HomeWater));
            // round ME1: the Activity part is the round of drinks plus other mods' morale (ScMoraleExtra), each on its own line
            int extra = Math.Min(Math.Max(0, ScMoraleExtra.Shown()), Math.Max(0, p.Activity));
            int drinks = p.Activity - extra;
            if (drinks != 0) sb.Append('\n').Append(Term("scMoraleActivity", drinks)).Append(" (").Append(ScActivities.TimeLeft()).Append(')');
            if (extra != 0) sb.Append('\n').Append(Term("scMoraleAddons", extra));
            if (p.Feast != 0) sb.Append('\n').Append(Term("scMoraleFeast", p.Feast)).Append(" (").Append(ScActivities.FeastTimeLeft()).Append(')');      // round fd1
            if (p.Rationing != 0) sb.Append('\n').Append(Term("scMoraleRationing", p.Rationing)).Append(" (").Append(ScActivities.RationTimeLeft()).Append(')');
            sb.Append('\n').Append(Term("scMoraleMeds", p.Meds));
            sb.Append('\n').Append(Term("scMoraleBeds", p.Beds)).Append(' ').Append(string.Format(Localization.Get("scMoraleBedsDetail"), ScEncAllies.TotalBeds(), ScRegistry.Members.Count));
            int allyBeds = ScEncAllies.ExtraBeds();
            if (allyBeds > 0) sb.Append(' ').Append(string.Format(Localization.Get("scMoraleBedsAllies"), allyBeds));
            sb.Append('\n').Append(Term("scMoraleFacilities", p.Facilities)).Append(" (").Append(ScRegistry.Community.Facilities).Append(')');
            if (p.Lounge != 0) sb.Append('\n').Append(Term("scMoraleLounge", p.Lounge));            // round FA1
            if (p.Latrines != 0) sb.Append('\n').Append(Term("scMoraleLatrines", p.Latrines));
            if (p.FacilityCut > 0) sb.Append('\n').Append(string.Format(Localization.Get("scMoraleFacilityCap"), ScConfig.FacilityMoraleCap, p.FacilityCut));
            if (p.Recreation != 0)                                  // round LG1: the activities running in brackets, none when there is none
            {
                string running = ScRecreation.ActiveText();
                sb.Append('\n').Append(Term("scMoraleRecreation", p.Recreation));
                if (running.Length > 0) sb.Append(" (").Append(running).Append(')');
            }
            sb.Append('\n').Append(Term("scMoraleSupplies", p.Supplies));
            if (p.Traits != 0) sb.Append('\n').Append(Term("scMoraleTraits", p.Traits));
            if (p.Deaths != 0) sb.Append('\n').Append(Term("scMoraleDeaths", p.Deaths));
            if (p.Leadership != 0) sb.Append('\n').Append(Term("scMoraleLeadership", p.Leadership));
            if (p.Territory != 0) sb.Append('\n').Append(Term("scMoraleTerritory", p.Territory));
            if (p.Defence != 0) sb.Append('\n').Append(Term("scMoraleDefence", p.Defence));
            if (p.Allies != 0) sb.Append('\n').Append(Term("scMoraleAllies", p.Allies)).Append(ScEncAllies.AlliesDetail());
            if (p.Comfort != 0) sb.Append('\n').Append(Term("scEncBenefit_comfort", p.Comfort));
            if (p.EnclaveLost != 0) sb.Append('\n').Append(Term("scMoraleEnclaveLost", p.EnclaveLost));
            if (p.Nests != 0) sb.Append('\n').Append(Term("scMoraleNests", p.Nests)).Append(ScInfestations.NestsDetail());    // I3
            return sb.ToString();
        }

        /// <summary>
        /// Round MF1: the days beside the Food line (the breakdown and the window's morale panel) - "" while the community is
        /// hungry (the -20 is the hunger's: the days count what comes in, so they can read 2 while the stockpile and the garden
        /// still fall short of a day, HC1's rule) and when what comes in covers the day (99). Any machine (the clients' copy has
        /// the hunger flag; the parts are the server's).
        /// </summary>
        public static string FoodDaysText(Parts p)
        {
            if (!ScRegistry.Ready || ScRegistry.Community.Hungry) return "";
            return DaysLeft(p.FoodDays);
        }

        /// <summary>" (3 days left)" in whole days (round ie1; it showed one decimal), "" with no use (99); round MF1: under a
        /// day " (less than a day left)", as the window's "Less than a day left".</summary>
        private static string DaysLeft(int days)
        {
            if (days >= 99) return "";
            if (days <= 0) return Localization.Get("scMoraleFoodUnderDay");
            return days == 1 ? Localization.Get("scMoraleFoodOneDay") : string.Format(Localization.Get("scMoraleFoodDays"), days);
        }

        private static string Term(string key, int v)
        {
            return Localization.Get(key) + " " + (v >= 0 ? "+" : "") + v;
        }

        /// <summary>Day rollover: the death penalty fades, then the threat / departure logic runs.</summary>
        public static void Daily(int day, EntityPlayer player, StringBuilder summary)     // round MP0: any player (the anchor)
        {
            Community c = ScRegistry.Community;
            c.DeathPenalty = Math.Max(0f, c.DeathPenalty - ScConfig.DeathDecayPerDay);
            c.EnclaveLoss = Math.Max(0f, c.EnclaveLoss - 1f);       // E6: a group lost fades a point a day
            int morale = Recompute();
            summary.Append(' ').Append(string.Format(Localization.Get("scDailyMorale"), morale));

            if (ScRegistry.Members.Count == 0) { c.LowMoraleDays = 0; c.ThreatMemberId = -1; return; }

            if (morale < ScConfig.LowMoraleThreshold) c.LowMoraleDays++; else c.LowMoraleDays = 0;

            // somebody already threatened to leave
            if (c.ThreatMemberId >= 0)
            {
                Member t = ScRegistry.GetMember(c.ThreatMemberId);
                if (t == null) { c.ThreatMemberId = -1; }
                else if (morale >= ScConfig.LowMoraleThreshold)
                {
                    c.ThreatMemberId = -1;
                    summary.Append(' ').Append(string.Format(Localization.Get("scDailyStays"), t.Name));
                    ScPlayers.TellCommunityKey("scThreatCalmed", "", t.Name);     // round MP0: the community's news
                }
                else
                {
                    c.ThreatMemberId = -1;
                    summary.Append(' ').Append(string.Format(Localization.Get("scDailyLeft"), t.Name));
                    ScCommunity.Leave(t, "scLeftMorale");    // tooltip + registry + entity cleanup
                    c.LowMoraleDays = 0;
                }
                return;
            }

            if (c.LowMoraleDays >= ScConfig.LowMoraleDays)
            {
                Member worst = null;
                foreach (var m in ScRegistry.Members.Values)
                {
                    if (ScRunners.IsPhysical(m)) continue;            // out on a run: they cannot pack up and leave from there
                    if (m.Status == MemberStatus.Transit) continue;   // round op1: nor from the road to or from an outpost
                    if (m.Status == MemberStatus.Arriving) continue;  // nor before they have even arrived (E12, ScEncJoin)
                    if (worst == null || m.Mood < worst.Mood) worst = m;
                }
                if (worst != null)
                {
                    c.ThreatMemberId = worst.Id;
                    summary.Append(' ').Append(string.Format(Localization.Get("scDailyThreat"), worst.Name));
                    ScPlayers.TellCommunityKey("scThreatens", "ui_denied", worst.Name);     // round MP0: the community's news
                    ScLog.Out(worst.Name + " threatens to leave (morale " + morale + " for " + c.LowMoraleDays + " days)");
                    ScMoraleVoice.OnThreat(worst);   // round vo10: and says so aloud when she is near a player
                }
            }
            else if (morale > ScConfig.HighMoraleThreshold)
            {
                summary.Append(' ').Append(Localization.Get("scDailyHigh"));
            }
        }

        /// <summary>Round HC1: the community in scope's HUD sync is due now - its next SyncHud (this ticker pass) runs at once.</summary>
        public static void HudDue() { nextHud = 0f; }

        /// <summary>
        /// Ticker: keeps morale fresh and the player's HUD icon in step (every few seconds). Round MP0: the cvar and the buff go
        /// on every community player online (a server-side SetCustomVar on a remote player's entity is sent to the clients, and
        /// so are AddBuff / RemoveBuff: EntityBuffs); player is the anchor (ScPlayers.Anchor), and only says someone is online.
        /// </summary>
        public static void SyncHud(EntityPlayer player)
        {
            try
            {
                if (player == null || player.Buffs == null) return;
                float now = Time.unscaledTime;
                if (now < nextHud) return;
                nextHud = now + 5f;
                int morale = Recompute();
                BuffClass hud = BuffManager.GetBuff(HudBuff);
                bool want = ScRegistry.Members.Count > 0 && hud != null;
                // R32b (U32): the icon takes the morale's band color; the HUD reads BuffClass.IconColor every frame.
                // Round MP0: this machine's BuffClass - only where a local player sees it (MP1: each client tints its own from sc_morale)
                if (want && player is EntityPlayerLocal) hud.IconColor = MoodColor32(morale);
                List<EntityPlayer> all = ScPlayers.All;
                for (int i = 0; i < all.Count; i++)
                {
                    EntityPlayer p = all[i];
                    if (p == null || p.Buffs == null || !ScPlayers.InCommunity(p)) continue;
                    if (want)
                    {
                        if (p.Buffs.GetCustomVar(HudCvar) != morale) p.Buffs.SetCustomVar(HudCvar, morale);
                        if (!p.Buffs.HasBuff(HudBuff)) p.Buffs.AddBuff(HudBuff);
                    }
                    else if (p.Buffs.HasBuff(HudBuff))
                    {
                        p.Buffs.RemoveBuff(HudBuff);
                    }
                }
            }
            catch (Exception e)
            {
                ScLog.Once("morale-hud", e);
            }
        }

        public static string StatusText(Member m)
        {
            if (m == null) return "";
            string held = ScOrders.StateWord(m);   // a voice / order-wheel order the follower holds
            switch (m.Status)
            {
                case MemberStatus.Following: return Localization.Get("scStatusFollowing") + (held.Length > 0 ? " (" + held + ")" : "");
                case MemberStatus.PendingStation: return Localization.Get("scStatusPending") + (held.Length > 0 ? " (" + held + ")" : "");
                case MemberStatus.OnRun: return Localization.Get("scStatusOnRun");
                case MemberStatus.Garrison: return Localization.Get("scStatusPosted");
                case MemberStatus.Arriving: return Localization.Get("scStatusArriving");     // E12: on the way to the base
                case MemberStatus.Transit: return Localization.Get(m.RunLeg == RunLeg.Outbound ? "scStatusTransitOut" : "scStatusTransitHome");   // round op1
                default: return Localization.Get("scStatusResident");
            }
        }

        public static string MoodWord(int mood)
        {
            if (mood >= 75) return Localization.Get("scMoodHappy");
            if (mood >= 50) return Localization.Get("scMoodContent");
            if (mood >= 25) return Localization.Get("scMoodUneasy");
            return Localization.Get("scMoodMiserable");
        }

        /// <summary>
        /// R32b (U32): MoodWord's bands as a color, for the morale indicators outside the community window - the Home
        /// Status dot, the snapshot's mood word and the HUD buff's icon: green while content or happy, amber while uneasy,
        /// red while miserable. (The community window's bars follow its own words, XUiC_ScCommunity.BandColor: the same
        /// bands at the default LowMoraleThreshold of 25.)
        /// </summary>
        public static string MoodColor(int mood)
        {
            if (mood >= 50) return "96,200,96,255";
            if (mood >= 25) return "232,170,60,255";
            return "235,72,60,255";
        }

        /// <summary>MoodColor as a Color32 (the buff icon's tint).</summary>
        public static Color32 MoodColor32(int mood)
        {
            if (mood >= 50) return new Color32(96, 200, 96, 255);
            if (mood >= 25) return new Color32(232, 170, 60, 255);
            return new Color32(235, 72, 60, 255);
        }
    }
}
