using System;
using System.Globalization;

namespace SurvivorCommunity
{
    /// <summary>
    /// Rounds U4, U5 and U6 (2026-11-16, the 0-XNPCCore 3.4.06 feature audit - the user's decisions D7 to
    /// D10 and D12): the config keys of 0-XNPCCore 3.4.06's relationships, gifts, weapon perks and party cap as SC adapts them.
    /// Kept apart from ScConfig.cs's long lists, as ScConfigTeam. Config/blocks.xml, block ConfigSurvivorCommunity, after
    /// RegenNearRadius; each key is commented there. ResetNpc306 also clears ScBond's, ScPerks' and ScDrinks' per-world state
    /// (ScConfig.Reset runs at GameStarting).
    /// </summary>
    public static partial class ScConfig
    {
        // ------------------------------------------------------------------ U4: Bond (D7, D9) ----

        /// <summary>
        /// U4 (D7): 0-XNPCCore's relationship events feed each member's Bond, a term of her mood (ScBond). false: no Bond and no
        /// mood term; 0-XNPCCore's numbers stay SC's all the same (its writes skipped for SC's people, the Progress line from mood).
        /// </summary>
        public static bool MemberBond = true;
        /// <summary>Bond never goes past +- this (the user: 15).</summary>
        public static int BondCap = 15;
        /// <summary>Bond fades this much toward 0 at every day rollover (the user: 1).</summary>
        public static int BondDecayPerDay = 1;
        /// <summary>Bond per point of a gift (0-XNPCCore's gift points: log2 of its value, at most 6 a day per member). The user: 1:1.</summary>
        public static int BondGiftPerPoint = 1;
        /// <summary>Bond when she is revived, whoever revives her (the user: +3).</summary>
        public static int BondRevive = 3;
        /// <summary>Bond for a blood moon survived together (the user: +4).</summary>
        public static int BondBloodMoon = 4;
        /// <summary>Bond when she goes down (the user: -2).</summary>
        public static int BondDowned = -2;
        /// <summary>Bond when you kill an enemy that was on her (the user: +1).</summary>
        public static int BondKillOnHer = 1;
        /// <summary>
        /// The Fable review of U4 (finding 2): at most this many kills on her give Bond per in-game day (the gift cap's twin: a
        /// base horde would put every fighting resident at the cap, and daily kills outran the fade). 0: kills never give Bond.
        /// </summary>
        public static int BondKillPerDay = 3;
        /// <summary>The Progress page says "Trust: loyal" from this Bond up and "wary" from minus this down (and while she threatens to leave).</summary>
        public static int BondLoyalAt = 8;

        /// <summary>U4 (D9): coins handed to a member or a stand-in as a gift are refused ("I've no use for that."): members are never paid.</summary>
        public static bool MemberRefuseCoins = true;
        /// <summary>
        /// Round N35 (Q2): food and drink given to a member or a stand-in as a gift are refused too ("eats from the community's
        /// stockpile"): she has no needs of her own (ScNpcNeeds), the community feeds her.
        /// </summary>
        public static bool MemberRefuseFood = true;
        /// <summary>U4 (D9): ScMedic uses painkillers when she has no first aid kit or first aid bandage left (a last resort).</summary>
        public static bool MedicPainkillers = true;
        /// <summary>Health a painkiller gives one of SC's bodies (vanilla's painkillers heal 40 once).</summary>
        public static int PainkillerHeal = 40;
        /// <summary>
        /// U4 (D9): at home a follower is topped up to this many drinks from the Water stockpile (0-XNPCCore's hired survivors spend a
        /// drink to put out fire on themselves; residents douse for free). 0: never.
        /// </summary>
        public static int MemberDrinks = 2;
        /// <summary>The top-up happens when she carries fewer drinks than this.</summary>
        public static int MemberDrinksBelow = 1;
        /// <summary>The drink the top-up gives (one of 0-XNPCCore's douse drinks).</summary>
        public static string MemberDrinkItem = "drinkJarBoiledWater";
        /// <summary>In-game hours between two drink top-ups of one member (session only).</summary>
        public static float MemberDrinksCooldownHours = 12f;

        // ------------------------------------------------------------------ U5: weapon perks (D10) ----

        /// <summary>
        /// U5 (D10): a member's Shooting stars give 0-XNPCCore's ranged weapon-class perk ranks and her Fighting stars the melee
        /// ones, rank = clamp((stars - 1) / 2, 0, 3), within 0-XNPCCore's PerkRankCap and its PerkList (ScPerks).
        /// </summary>
        public static bool MemberWeaponPerks = true;

        // ------------------------------------------------------------------ U6: party cap (D12) ----

        /// <summary>
        /// U6 (D12): SC's own Follow (talk, voice, community window) honors 0-XNPCCore's PartyMaxMembers, which paid hires and SC's
        /// followers share (ScPartyCap). MaxFollowers stays SC's own lower cap.
        /// </summary>
        public static bool SharePartyCap = true;

        // ------------------------------------------------------------------ round nc4: 0-XNPCCore 3.4.07 (the user's decisions) ----

        /// <summary>
        /// Round nc4 (Q7): a member on a physical supply or mining run (or walking to an outpost) shows 0-XNPCCore's hire arrow on
        /// the map and compass while her body is loaded (ScHireArrows). Residents never get one during a shift or a talk hold.
        /// </summary>
        public static bool RunnerMapArrows = true;

        /// <summary>Round FV1: ResidentMapArrows' three values (ResidentArrowsWord reads the config's words).</summary>
        public const int ResidentArrowsOff = 0, ResidentArrowsMap = 1, ResidentArrowsBoth = 2;

        /// <summary>
        /// Round FV1 (the user's request, 2026-12-11: "icons on compass/map for all residents (the same icon the runners get)";
        /// the favors design study's defaults D1-D6): a resident of this machine's player's community whose body is loaded
        /// here shows the runners' pale-blue arrow with her name (ScResidentArrows). Both: on the map at any distance and on the
        /// compass within 150 m (nav class sc_resident); Map: on the map only (sc_resident_map); Off: none. Runners keep
        /// RunnerMapArrows' arrow, followers 0-XNPCCore's own rule.
        /// </summary>
        public static int ResidentMapArrows = ResidentArrowsBoth;

        /// <summary>
        /// Round FV1: Both / Map / Off (any case) as ResidentMapArrows' value, or -1. The FV1 review (N6): true reads as Both and
        /// false as Off, as SC's other switches are spelled.
        /// </summary>
        public static int ResidentArrowsWord(string s)
        {
            switch ((s ?? "").Trim().ToLowerInvariant())
            {
                case "both": case "true": return ResidentArrowsBoth;
                case "map": return ResidentArrowsMap;
                case "off": case "false": return ResidentArrowsOff;
                default: return -1;
            }
        }

        /// <summary>Round FV1: ResidentMapArrows as the config spells it.</summary>
        public static string ResidentArrowsText()
        {
            return ResidentMapArrows == ResidentArrowsBoth ? "Both" : ResidentMapArrows == ResidentArrowsMap ? "Map" : "Off";
        }

        /// <summary>
        /// Round nc4 (Q1): the game's aiming flag (EntityAlive.AimingGun) on SC's bodies - members, strangers, raiders - follows
        /// 0-XNPCCore 3.4.07's aim-down-sights decision (from 10 m, a coin flip to 15 m, zombies only by its settings): the aimed
        /// shot's critical and stagger, the smaller kickback, aim-only perks. SC's pose (ScAim) stays SC's and the Shooting stars
        /// still decide where shots land. false: aiming stays a pose only (SurvivorAimVisualOnly).
        /// </summary>
        public static bool SurvivorAds = true;

        /// <summary>
        /// Round nc4 (Q5): SC's own walks - the roam, the walk to the campfire, the walk back to the post (residents, enclave
        /// people) and a physical runner's legs - go straight across open ground when 0-XNPCCore 3.4.07's line check finds it
        /// clear (ScStraightWalk), falling back to a route when the line closes or she stalls. Fights keep their routes.
        /// false: every walk asks for its route as before.
        /// </summary>
        public static bool StraightWalks = true;

        // ------------------------------------------------------------------ round N35: 0-XNPCCore 3.5.00 (the user's decisions) ----

        /// <summary>
        /// Round N35 (Q3): a member who follows you, and an enclave person you enlisted, may take 0-XNPCCore 3.5.00's Driver role
        /// (drive and fly your vehicles; ScDrivers). Residents, outpost stand-ins, enclave and band people never do. false: none
        /// of SC's people drives (the role is refused, and taken off a follower once she is out of the driver's seat).
        /// </summary>
        public static bool MemberDrivers = true;

        /// <summary>
        /// Round RD1 (the resident driving study's decision 11, approved: on by default): residents drive the community's lent
        /// cars. Phase 1: a player may lend a 4+ wheel ground vehicle of theirs to the community's supply runs (its E menu;
        /// ScVehicleLend) and the Outposts tab lists the lent cars. Phase 2 (round RD2, ScRunCars): a supply run takes a lent car
        /// near home and drives it. false: no Lend or Stop lending entry on the E menu, the server refuses vehicle.lend, and no
        /// new run takes a car (a run already out with one finishes as it is); a car already lent keeps its stamp for when this is
        /// turned back on. "sc drivetest" is a console test and runs either way.
        /// </summary>
        public static bool ResidentDrivers = true;

        /// <summary>
        /// Round RD2: a supply run that takes a lent car picks its site up to this far from home (meters; RunMaxDist on foot, the
        /// larger of the two counts). The user's decision: about 1500 m.
        /// </summary>
        public static int RunCarMaxDist = 1500;

        /// <summary>
        /// Round RD2: an offline runner's pace with her car - straight-line meters per real second, as RunWalkMps on foot. Phase 0
        /// measured about 7.4 m/s on a 200 m test drive (start-up included, 11 m/s at the top); 6 leaves room for roads and
        /// detours, as RunWalkMps sits under what a runner really covers.
        /// </summary>
        public static float RunCarMps = 6f;

        /// <summary>Round RD2: a run with a car brings home up to RunLootCapPoints x this in site loot (the user's decision: a bigger haul cap).</summary>
        public static float RunCarHaulMult = 2f;

        private static void ResetNpc306()
        {
            MemberBond = true;
            BondCap = 15;
            BondDecayPerDay = 1;
            BondGiftPerPoint = 1;
            BondRevive = 3;
            BondBloodMoon = 4;
            BondDowned = -2;
            BondKillOnHer = 1;
            BondKillPerDay = 3;
            BondLoyalAt = 8;
            MemberRefuseCoins = true;
            MemberRefuseFood = true;          // round N35 (Q2)
            MedicPainkillers = true;
            PainkillerHeal = 40;
            MemberDrinks = 2;
            MemberDrinksBelow = 1;
            MemberDrinkItem = "drinkJarBoiledWater";
            MemberDrinksCooldownHours = 12f;
            MemberWeaponPerks = true;
            SharePartyCap = true;
            RunnerMapArrows = true;           // round nc4 (Q7)
            ResidentMapArrows = ResidentArrowsBoth;   // round FV1
            SurvivorAds = true;               // round nc4 (Q1)
            StraightWalks = true;             // round nc4 (Q5)
            MemberDrivers = true;             // round N35 (Q3)
            ResidentDrivers = true;           // round RD1
            RunCarMaxDist = 1500;             // round RD2
            RunCarMps = 6f;
            RunCarHaulMult = 2f;
            // the per-world state of the three rounds: a new world starts with none of it
            ScBond.Reset();
            ScPerks.Reset();
            ScDrinks.Reset();
            ScPartyCap.Reset();
            Patches_Relationship.Reset();
            ScHireArrows.Reset();             // round nc4
            ScResidentArrows.Reset();         // round FV1
            ScStraightWalk.Reset();           // round nc4 (Q5)
            ScUniqueNames.Reset();            // round nc4 (Q8)
        }

        private static void ParseNpc306(DynamicProperties p)
        {
            ParseBoolKey(p, "MemberBond", ref MemberBond);
            ParseInt(p, "BondCap", ref BondCap, 0, 100);
            ParseInt(p, "BondDecayPerDay", ref BondDecayPerDay, 0, 100);
            ParseInt(p, "BondGiftPerPoint", ref BondGiftPerPoint, 0, 10);
            ParseInt(p, "BondRevive", ref BondRevive, -100, 100);
            ParseInt(p, "BondBloodMoon", ref BondBloodMoon, -100, 100);
            ParseInt(p, "BondDowned", ref BondDowned, -100, 100);
            ParseInt(p, "BondKillOnHer", ref BondKillOnHer, -100, 100);
            ParseInt(p, "BondKillPerDay", ref BondKillPerDay, 0, 100);
            ParseInt(p, "BondLoyalAt", ref BondLoyalAt, 1, 100);
            ParseBoolKey(p, "MemberRefuseCoins", ref MemberRefuseCoins);
            ParseBoolKey(p, "MemberRefuseFood", ref MemberRefuseFood);     // round N35 (Q2)
            ParseBoolKey(p, "MedicPainkillers", ref MedicPainkillers);
            ParseInt(p, "PainkillerHeal", ref PainkillerHeal, 0, 1000);
            ParseInt(p, "MemberDrinks", ref MemberDrinks, 0, 10);
            ParseInt(p, "MemberDrinksBelow", ref MemberDrinksBelow, 0, 10);
            string v;
            if (p.Values.TryGetValue("MemberDrinkItem", out v) && !string.IsNullOrEmpty(v)) MemberDrinkItem = v.Trim();
            ParseFloat(p, "MemberDrinksCooldownHours", ref MemberDrinksCooldownHours, 0f, 720f);
            ParseBoolKey(p, "MemberWeaponPerks", ref MemberWeaponPerks);
            ParseBoolKey(p, "SharePartyCap", ref SharePartyCap);
            ParseBoolKey(p, "RunnerMapArrows", ref RunnerMapArrows);     // round nc4 (Q7)
            ParseBoolKey(p, "SurvivorAds", ref SurvivorAds);             // round nc4 (Q1)
            ParseBoolKey(p, "StraightWalks", ref StraightWalks);         // round nc4 (Q5)
            ParseBoolKey(p, "MemberDrivers", ref MemberDrivers);         // round N35 (Q3)
            ParseBoolKey(p, "ResidentDrivers", ref ResidentDrivers);     // round RD1
            ParseInt(p, "RunCarMaxDist", ref RunCarMaxDist, 100, 10000);  // round RD2
            ParseFloat(p, "RunCarMps", ref RunCarMps, 0.5f, 30f);
            ParseFloat(p, "RunCarHaulMult", ref RunCarHaulMult, 1f, 10f);
            // round FV1
            if (p.Values.TryGetValue("ResidentMapArrows", out v) && !string.IsNullOrEmpty(v))
            {
                int mode = ResidentArrowsWord(v);
                if (mode < 0) ScLog.Warn("config: ResidentMapArrows '" + v + "' is not Both, Map or Off - " + ResidentArrowsText() + " kept");
                else ResidentMapArrows = mode;
            }
        }

        /// <summary>The config line's U4-U6 part.</summary>
        internal static string Npc306Line()
        {
            return "bond=" + (MemberBond ? "on cap " + BondCap + " decay " + BondDecayPerDay + "/day, gift x" + BondGiftPerPoint + " revive " + Signed(BondRevive)
                                           + " bloodmoon " + Signed(BondBloodMoon) + " downed " + Signed(BondDowned) + " kill-on-her " + Signed(BondKillOnHer) + " (" + BondKillPerDay + "/day)"
                                           + ", loyal at " + BondLoyalAt : "off")
                   + " refuseCoins=" + MemberRefuseCoins
                   + " refuseFood=" + MemberRefuseFood
                   + " painkillers=" + (MedicPainkillers ? "last resort, heal " + PainkillerHeal : "off")
                   + " drinks=" + (MemberDrinks > 0 ? "followers to " + MemberDrinks + " below " + MemberDrinksBelow + " (" + MemberDrinkItem + ", every "
                                                      + MemberDrinksCooldownHours.ToString("0.##", CultureInfo.InvariantCulture) + " h)" : "off")
                   + " weaponPerks=" + MemberWeaponPerks
                   + " sharePartyCap=" + SharePartyCap
                   + " runnerArrows=" + RunnerMapArrows
                   + " residentArrows=" + ResidentArrowsText()
                   + " survivorAds=" + SurvivorAds
                   + " straightWalks=" + StraightWalks
                   + " memberDrivers=" + MemberDrivers
                   + " residentDrivers=" + ResidentDrivers
                   + " runCars=" + RunCarMaxDist + " m, " + RunCarMps.ToString("0.##", CultureInfo.InvariantCulture) + " m/s, haul x"
                   + RunCarHaulMult.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private static string Signed(int v) { return (v >= 0 ? "+" : "") + v.ToString(CultureInfo.InvariantCulture); }
    }
}
