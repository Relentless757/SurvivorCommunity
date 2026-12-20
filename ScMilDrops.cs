using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round MIL1 (the military design, section 3.3, the user's answers 2026-12-16): GRANITE's drops from the radio's Military
    /// tab (ScActionsMilitary, radio.mil.drop). Four categories - Standard, Supplies, and Weapons and Vehicle (later rounds:
    /// refused here as "not on the list yet").
    ///
    /// The standard drop. While the community is Unknown to GRANITE (or Military is off) it is exactly the radio's air drop
    /// before MIL1: vanilla's plane flies to the caller (ScRadio.RequestDrop), InfluenceRadioDrop, the sandbox's clock
    /// (radiodrop=). From Recognized it is an aimed crate instead (scMilDropStandard: the air drop's own loot list, airDrop) that
    /// lands by the caller, at the same price, its clock the sandbox's roll MilitarySoonerDays sooner (Honored:
    /// MilitarySoonerDaysHonored), at least a day; the sandbox's air drops off keep it off.
    /// Supply drops, from Recognized: Food, Water, Meds, Ammo, Materials, Fuel or Luxury - a crate scMilDrop&lt;Resource&gt;
    /// holding two Large bundles of it (put in at the spawn, Contents; Config/loot.xml the fallback) for MilitaryCostSupplies (Meds and Ammo: ...Valuable, Luxury:
    /// ...Luxury), one a community every MilitaryClockSupplies days (every kind shares the clock, milclock=res:).
    ///
    /// A request (Request) checks, in order: the category, the level (round MIL2; MIL1: the band), the freeze, the clock, the sandbox's loot (LootContainer.NoLoot:
    /// a crate would open empty - the radio's own air drop refuses it too since MIL1, ScRadio.CanDrop), the sandbox's air drops
    /// (MilitaryDropsFollowSandboxOff for supplies) - then the caller's Influence (IN3's order: the act's own refusals first). Made,
    /// it charges, sets the clock and records the call (Community.Mil.Calls, milcall=): the caller, what, the charge, the clock
    /// before, due MilitaryDropMinutes game minutes from now. When due (Tick, each community's pass), the crate falls by the
    /// caller (ScDropCrates: an open column EnclaveDropRangeMin..Max m away, registered with vanilla's air drop director - the
    /// map marker, the smoke) and the caller is told. No spot within GiveUpSeconds real seconds of being due - the caller dead,
    /// offline or nowhere open - and the call fails: its Influence back to the caller (ScInfluence.Refund, offline too), its
    /// clock back as it was (Fail). Military switched off with calls on their way: each fails the same way. A save keeps them.
    /// Host only; Influence with InfluenceRadio false costs nothing here either (as every radio act).
    /// Round MILv: GRANITE says each of these to the caller too (ScMilVoice.ToCaller) - the plane's air drop or an aimed drop
    /// called, a crate down or called off, and a request refused for the wait, the level, the closed channel or the Influence
    /// (WhyNot's refusal) - beside the text, which is unchanged.
    /// Round MIL1p (the user's test, 2026-12-16: "the vanilla plane didn't fly over"): with MilitaryDropPlane on, an aimed crate
    /// comes by vanilla's supply plane. Once a due call's ground is found, Launch sends supplyPlane over the spot from a random
    /// heading (PlanePath: PlaneApproach m out, inside the map) at vanilla's height, and the call is in flight (flights, session
    /// only); FlightStep, every frame, releases the crate as the plane passes over (Release, then Land: the crate at the plane's
    /// height - CrateUnderPlane, the call done, the counter, the log, the save) and tells the caller when it is down (a Fall:
    /// the tell and the landed voice at its touchdown, Down). The call stays in Community.Mil.Calls until
    /// the crate exists, so a save or quit in flight only repeats the arrival on load (a new plane), and every refund path is
    /// unchanged. No plane could be made: logged once, the crate appears in the sky as in MIL1. An ally's drop (ScEncCalls) has no
    /// plane. The plane is vanilla's entity and replicates as vanilla's does (NetEntityDistribution: 1200 m, its motion sent).
    /// Round MIL3 (the military design, 3.3.2-3.3.4): Weapons and Vehicle are on the list. A weapon drop (tiers 1-3, levels
    /// MilitaryLevelWeapons - 2, 3, 4 - for MilitaryCostWeapons, one a community every MilitaryClockWeapons days, every tier
    /// sharing the clock, milclock=wpn:) is a scMilDropWeapon crate holding one gun picked at the landing from vanilla's quest
    /// reward group groupQuestWeaponsRangedT&lt;tier&gt; - round MIL3f: every weapon in it equally likely (WeaponPool), made as the
    /// game makes a loot item (LootContainer.SpawnItem: the group's quality template, the community's level as the quest tier -
    /// see WeaponContents), its rounds (AddAmmo: the gun's ranged action's first ammo item, MilitaryWeaponMagazines magazines'
    /// worth, at least MilitaryWeaponRoundsMin except a launcher's, and a second stack of half that) and, with Locked and
    /// Loaded, an empty magazine it takes. A tier with no weapon, or a pick that gives nothing, fails the call (refunded). A
    /// vehicle drop (ScMilVehicles: the mod vehicles the rule flies; their tier's level, MilitaryLevelVehicles, and price,
    /// MilitaryCostVehicles; one every MilitaryClockVehicles days, milclock=veh:) names its placeable item (the request's string,
    /// checked again here) and lands a scMilDropVehicle crate holding the placeable, a full tank of gas (one stack at most) and
    /// VehicleRepairKits repair kits: the player places it with the game's own action (its checks, the owner, the vehicle cap).
    /// GRANITE says the MIL3 lines when they are called (ScMilVoice.DropWeapons, DropVehicle).
    /// </summary>
    public static class ScMilDrops
    {
        public const int CatStandard = 0, CatSupplies = 1, CatWeapons = 2, CatVehicle = 3, CatCount = 4;
        /// <summary>
        /// A call's kind - and the clock it sets: the standard drop's radiodrop=, supply drops' milclock=res:; round MIL3: weapon
        /// drops' milclock=wpn:, vehicle drops' milclock=veh:.
        /// </summary>
        public const string KindStandard = "std", KindSupplies = "res", KindWeapons = "wpn", KindVehicle = "veh";
        /// <summary>Round MIL3: the weapon tiers (vanilla's quest reward groups groupQuestWeaponsRangedT1..T3).</summary>
        public const int WeaponTiers = 3;
        public const string WeaponGroup = "groupQuestWeaponsRangedT";
        /// <summary>Round MIL3: what a vehicle crate holds besides the placeable - gas (a full tank, in as many stacks as it takes) and repair kits.</summary>
        public const string GasItem = "ammoGasCan", RepairKitItem = "resourceRepairKit";
        public const int VehicleRepairKits = 2;
        /// <summary>Round MIL3: gas cans for one unit of a vehicle's fuel tank (EntityVehicle.AddFuelFromInventory: 25 a unit).</summary>
        private const float GasPerFuel = 25f;
        /// <summary>
        /// Round MIL3 (review): the most gas stacks a vehicle crate takes (its loot list is 8 x 4 = 32 slots; the placeable and the
        /// kits need a few). 24 stacks of 10,000 cans fill a 9,600-unit tank - far past any vehicle known.
        /// </summary>
        private const int GasStacksMax = 24;
        /// <summary>
        /// Round MIL3f: picks from a tier's weapons before the drop is called off - a pick the game won't make (LootContainer.SpawnItem
        /// gives nothing: the sandbox's loot tier or tech settings) is picked again.
        /// </summary>
        private const int WeaponRolls = 10;
        /// <summary>
        /// Round MIL3f: the game's own guns in groupQuestWeaponsRangedT1-T3 (3.5's Data/Config/loot.xml) - only for the log's
        /// "from the game / from mods" count; the pick doesn't read it.
        /// </summary>
        private static readonly HashSet<string> GameQuestGuns = new HashSet<string>(StringComparer.Ordinal)
        {
            "gunRifleT1HuntingRifle", "gunShotgunT1DoubleBarrel", "gunMGT1AK47", "gunBowT1WoodenBow", "gunBowT1IronCrossbow", "gunHandgunT1Pistol",
            "gunRifleT2LeverActionRifle", "gunMGT2TacticalAR", "gunShotgunT2PumpShotgun", "gunHandgunT2Magnum44", "gunBotT2JunkTurret",
            "gunBowT3CompoundBow", "gunBowT3CompoundCrossbow",
            "gunRifleT3SniperRifle", "gunExplosivesT3RocketLauncher", "gunShotgunT3AutoShotgun", "gunMGT3M60", "gunHandgunT3SMG5",
            "gunHandgunT3DesertVulture", "gunBotT3JunkDrone"
        };
        /// <summary>
        /// Round MIL3 (review): when no magazine size can be read for a gun (an EFTX/KFLib gun gates its MagazineSize by the action's
        /// index, which needs the action's data), this many rounds a magazine - unless its ammo is a launcher's (below): then 1.
        /// </summary>
        private const int AssumedMagazine = 30;
        /// <summary>
        /// Round MIL3 (review): ammo that stacks to at most this many counts as a launcher's (vanilla's rockets 20, EFTX's 40 mm
        /// grenades 10 to 20, a modded HE shell 50; bullets, shells, arrows and bolts stack to 150 or more), as does any ammo fired by an
        /// ItemActionLauncher (crossbows, catapults - bows - and launchers): an assumed magazine is 1 round for it.
        /// Round MIL3f: the stack read is the item's own (Stacknumber), not MaxCount, which the sandbox's stack-size option scales
        /// (500% made vanilla's rockets 100 and the floor gave 30). Launcher ammo by this stack gets no MilitaryWeaponRoundsMin
        /// floor: its magazines' worth only (vanilla's rocket launcher 3 + 1).
        /// </summary>
        private const int LauncherStackMax = 50;
        /// <summary>The supply drops in the tab's order (a pick is the resource's number).</summary>
        public static readonly Resource[] SupplyPicks = { Resource.Food, Resource.Water, Resource.Meds, Resource.Ammo, Resource.Materials, Resource.Fuel, Resource.Luxury };
        /// <summary>Two Large bundles in each supply crate (Config/loot.xml, scMilDrop&lt;Resource&gt;).</summary>
        public const int SupplyBundles = 2;
        /// <summary>A due call finds no spot near its caller in this many real seconds: it fails (refunded).</summary>
        private const float GiveUpSeconds = 300f;
        private const float TickSeconds = 1f;
        private const ulong TicksPerDay = 24000UL;
        /// <summary>Each community's next tick (real time), by id.</summary>
        private static readonly Dictionary<int, float> nextTick = new Dictionary<int, float>();
        /// <summary>Session only: the entity of the player who made each call (the same object as the record).</summary>
        private static readonly Dictionary<ScMilCall, int> callers = new Dictionary<ScMilCall, int>();

        /// <summary>Round MIL1p: vanilla's supply plane (Data/Config/entityclasses.xml), which flies GRANITE's aimed crates in.</summary>
        public const string PlaneClass = "supplyPlane";
        /// <summary>The plane starts this many meters before the spot, and flies on this far past it before it unloads itself (vanilla's paths are 1500-2000 m).</summary>
        private const float PlaneApproach = 900f, PlaneBeyond = 900f;
        /// <summary>Vanilla's height (AIAirDrop.CreateFlightPaths): a player's height + 180, at most 276.</summary>
        private const float PlaneAbove = 180f, PlaneTop = 276f;
        /// <summary>
        /// Vanilla's crate: 10 under the plane, at least 15 over the ground, and at most CrateTop - vanilla's crate start goes
        /// through AIAirDrop.ClampToMapExtents (World.ClampToValidWorldPos), which clamps y to the world's extent, 255 (the
        /// plane itself flies up to 276). Above an ally crate's 250 ceiling (ScDropCrates).
        /// </summary>
        private const float CrateUnderPlane = 10f, CrateOverGround = 15f, CrateTop = 255f;
        /// <summary>Vanilla's FindSafePoint keeps a path's start this far from every player.</summary>
        private const float PlaneClearOfPlayers = 600f;
        /// <summary>Random headings tried for a start inside the map and clear of the players.</summary>
        private const int PlaneTries = 12;
        /// <summary>A start clamped into the map with less than this left to the spot: the plane comes from off the map instead (as vanilla's can).</summary>
        private const float PlaneMinApproach = 150f;
        /// <summary>
        /// A plane still in the world and short of the spot this long after it was due over it has stopped moving: the crate is
        /// released anyway. Only that: the plane moves by motion x partial ticks, which is scaled real time (Time.time), so a
        /// slow server keeps it at 120 m/s and on the clock's time; a pause (time scale 0) holds the plane and the clock alike.
        /// </summary>
        private const float PlaneStuckSeconds = 120f;
        /// <summary>
        /// A released crate's caller is told it is down at its touchdown, or at its deadline whatever (Fall): the time its fall
        /// takes at the parachute's speed (about 2.4 m/s), half again for a slow server (the crate falls by game ticks, unlike
        /// the plane) and TouchdownExtraSeconds more - never under TouchdownMinSeconds.
        /// </summary>
        private const float ParachuteSpeed = 2.4f, TouchdownMargin = 1.5f, TouchdownExtraSeconds = 10f, TouchdownMinSeconds = 90f;

        /// <summary>Round MIL1p, session only: a call's plane in the air - the crate falls when it passes over the spot (FlightStep).</summary>
        private sealed class Flight
        {
            /// <summary>The call's community (the scope of its release).</summary>
            public int Cid;
            /// <summary>The plane's entity.</summary>
            public int PlaneId = -1;
            /// <summary>The open ground by the caller (ScDropCrates.Spot), where the plane started, its heading on the ground (unit).</summary>
            public Vector3 Ground, Start;
            public Vector2 Dir;
            /// <summary>Start to the spot on the ground (m); the crate's starting height.</summary>
            public float Distance, ReleaseY;
            /// <summary>Time.time it is due over the spot (Distance at 120 m/s): the release by the clock when the plane is gone.</summary>
            public float ReleaseAt;
        }

        /// <summary>Round MIL1p, session only: the calls whose plane is in the air (keyed as callers). Cleared with a world.</summary>
        private static readonly Dictionary<ScMilCall, Flight> flights = new Dictionary<ScMilCall, Flight>();
        private static readonly List<ScMilCall> flying = new List<ScMilCall>();

        /// <summary>
        /// Round MIL1p, session only: a crate released by the plane, still under its parachute. Its call is done and saved; the
        /// caller is told it is down (scMilDropLanded, the landed voice) at its touchdown (Down). Not saved: a reload mid-fall
        /// tells nobody.
        /// </summary>
        private sealed class Fall
        {
            /// <summary>The crate's entity; the caller's entity at the release (-1: none) and platform id; the call's community.</summary>
            public int CrateId, CallerId = -1, Cid;
            public string Payer = "", WhatKey = "";
            /// <summary>The ground it was aimed at (the meters when the crate is gone).</summary>
            public Vector3 Ground;
            /// <summary>Time.time the caller is told whatever (Deadline: by the fall's height), and that span (for the log).</summary>
            public float Deadline, Span;
        }

        private static readonly List<Fall> falls = new List<Fall>();

        public static void Reset()
        {
            nextTick.Clear();
            callers.Clear();
            flights.Clear();                       // round MIL1p: a plane in the air is not saved (vanilla's); its call is, and flies again
            flying.Clear();
            falls.Clear();                         // round MIL1p: a crate falling at the quit is saved (vanilla's); its "down" goes untold
        }

        // ------------------------------------------------------------------ the catalog (every machine) ----

        /// <summary>
        /// How many picks a category has: Standard 1, Supplies 7; round MIL3: Weapons 3 (the tiers), Vehicle the vehicles flown on
        /// this machine (ScMilVehicles; the tab cycles those its level opens).
        /// </summary>
        public static int PickCount(int cat)
        {
            return cat == CatStandard ? 1 : cat == CatSupplies ? SupplyPicks.Length : cat == CatWeapons ? WeaponTiers : cat == CatVehicle ? ScMilVehicles.Flown().Count : 0;
        }

        /// <summary>The pick at position i of a category (Supplies: the resource's number; Standard: 0; round MIL3: Weapons the tier, 1-3).</summary>
        public static int PickAt(int cat, int i)
        {
            if (cat == CatSupplies) return (int)SupplyPicks[((i % SupplyPicks.Length) + SupplyPicks.Length) % SupplyPicks.Length];
            if (cat == CatWeapons) return ((i % WeaponTiers) + WeaponTiers) % WeaponTiers + 1;
            return 0;
        }

        /// <summary>The position of a pick in its category's list (0 when it is not there).</summary>
        public static int IndexOf(int cat, int pick)
        {
            if (cat == CatWeapons) return pick >= 1 && pick <= WeaponTiers ? pick - 1 : 0;
            if (cat != CatSupplies) return 0;
            for (int i = 0; i < SupplyPicks.Length; i++) if ((int)SupplyPicks[i] == pick) return i;
            return 0;
        }

        /// <summary>Round MIL3: a call kind this build knows (the save's milcall=).</summary>
        public static bool IsKind(string kind) { return kind == KindStandard || kind == KindSupplies || kind == KindWeapons || kind == KindVehicle; }

        /// <summary>Round MIL3: a category's call kind (and clock).</summary>
        public static string KindOf(int cat) { return cat == CatSupplies ? KindSupplies : cat == CatWeapons ? KindWeapons : cat == CatVehicle ? KindVehicle : KindStandard; }

        /// <summary>Round MIL3: a call kind's category.</summary>
        public static int CatOf(string kind) { return kind == KindSupplies ? CatSupplies : kind == KindWeapons ? CatWeapons : kind == KindVehicle ? CatVehicle : CatStandard; }

        /// <summary>Round MIL3: a kind's clock in days (supplies, weapons, vehicles; the standard drop rolls the sandbox's).</summary>
        private static int ClockDays(string kind)
        {
            return Math.Max(1, kind == KindWeapons ? ScConfig.MilitaryClockWeapons : kind == KindVehicle ? ScConfig.MilitaryClockVehicles : ScConfig.MilitaryClockSupplies);
        }

        /// <summary>Round MIL3: the level a weapon tier (1-3) opens at (MilitaryLevelWeapons).</summary>
        public static int WeaponLevel(int tier)
        {
            int[] l = ScConfig.MilitaryLevelWeapons;
            return l != null && l.Length > 0 ? l[Math.Max(0, Math.Min(tier - 1, l.Length - 1))] : ScMilitary.LevelRecognized;
        }

        /// <summary>
        /// Round MIL3: the level a pick needs - the standard drop and supply drops level 2 (Recognized, MIL1's), a weapon tier its
        /// MilitaryLevelWeapons, a vehicle its tier's MilitaryLevelVehicles (the vehicle's own entry on this machine).
        /// </summary>
        public static int NeedLevel(int cat, int pick, string item = null)
        {
            if (cat == CatWeapons) return WeaponLevel(pick);
            if (cat == CatVehicle)
            {
                ScMilVehicles.Entry e = ScMilVehicles.Find(item);
                return ScMilVehicles.LevelFor(e != null ? e.Tier : pick);
            }
            return ScMilitary.LevelRecognized;
        }

        private static bool IsSupply(int pick)
        {
            for (int i = 0; i < SupplyPicks.Length; i++) if ((int)SupplyPicks[i] == pick) return true;
            return false;
        }

        /// <summary>
        /// The standard drop goes by vanilla's air drop (as before MIL1: the director's plane, its own path and loot): Military off,
        /// or the community below level 2 (Recognized). (Round MIL1p: the aimed drops come by vanilla's plane too - Launch - but
        /// stay GRANITE's calls.) Round MILi: and before GRANITE's contact (ScMilIntro.Contacted) - vanilla's air drop is no GRANITE request.
        /// </summary>
        public static bool ByPlane() { return !ScConfig.Military || !ScMilIntro.Contacted() || ScMilitary.Level() < ScMilitary.LevelRecognized; }

        /// <summary>
        /// The Influence a pick costs (0 = free; free with InfluenceRadio or Influence false, as every radio act): the standard drop what the radio's
        /// air drop costs (InfluenceRadioDrop, by plane or aimed), a supply drop MilitaryCostSupplies / ...Valuable (Meds, Ammo) / ...Luxury.
        /// </summary>
        public static int Cost(int cat, int pick, string item = null)
        {
            if (!ScInfluence.On) return 0;                  // Influence off: nothing is charged (ScInfluenceSpend.Charge)
            if (cat == CatStandard) return ScInfluenceSpend.RadioCost(ScInfluenceSpend.RadioDrop);
            if (!ScConfig.InfluenceRadio) return 0;
            if (cat == CatWeapons)                          // round MIL3: by tier (MilitaryCostWeapons)
            {
                int[] w = ScConfig.MilitaryCostWeapons;
                return w != null && w.Length > 0 ? Math.Max(0, w[Math.Max(0, Math.Min(pick - 1, w.Length - 1))]) : 0;
            }
            if (cat == CatVehicle)                          // round MIL3: by the vehicle's tier (MilitaryCostVehicles)
            {
                ScMilVehicles.Entry e = ScMilVehicles.Find(item);
                return ScMilVehicles.Cost(e != null ? e.Tier : pick);
            }
            if (cat != CatSupplies) return 0;
            var r = (Resource)pick;
            return Math.Max(0, r == Resource.Luxury ? ScConfig.MilitaryCostSuppliesLuxury
                             : r == Resource.Meds || r == Resource.Ammo ? ScConfig.MilitaryCostSuppliesValuable : ScConfig.MilitaryCostSupplies);
        }

        /// <summary>
        /// The drop's words in a sentence ("the standard drop", "an Ammo supply drop"): a localization key. Round MIL3: a weapon
        /// drop's by tier (scMilWhatWeapons1-3), a vehicle drop's scMilWhatVehicle.
        /// </summary>
        public static string WhatKey(int cat, int pick)
        {
            if (cat == CatSupplies) return "scMilWhat" + (Resource)pick;
            if (cat == CatWeapons) return "scMilWhatWeapons" + Math.Max(1, Math.Min(pick, WeaponTiers)).ToString(CultureInfo.InvariantCulture);
            if (cat == CatVehicle) return "scMilWhatVehicle";
            return "scMilWhatStandard";
        }

        private static string WhatKey(ScMilCall k) { return WhatKey(CatOf(k.Kind), k.Pick); }

        /// <summary>The crate's entity class (Config/entityclasses.xml): scMilDropStandard, or scMilDrop + the resource; round MIL3: scMilDropWeapon, scMilDropVehicle.</summary>
        public static string CrateClass(string kind, int pick)
        {
            if (kind == KindSupplies) return "scMilDrop" + (Resource)pick;
            if (kind == KindWeapons) return "scMilDropWeapon";
            if (kind == KindVehicle) return "scMilDropVehicle";
            return "scMilDropStandard";
        }

        /// <summary>The units a supply crate holds: two Large bundles at the server's sizes (BundleUnits&lt;Resource&gt;).</summary>
        public static int SupplyUnits(int pick)
        {
            int r = pick >= 0 && pick < ScConfig.BundleUnitsBy.Length ? pick : 0;
            return SupplyBundles * ScConfig.BundleUnitsBy[r][2];
        }

        /// <summary>The aimed standard drop's days sooner than the sandbox's roll at a level (round MIL2: from level 4, Honored, the second number).</summary>
        public static int Sooner(int level) { return level >= ScMilitary.LevelHonored ? ScConfig.MilitarySoonerDaysHonored : ScConfig.MilitarySoonerDays; }

        /// <summary>Game minutes as world ticks (1000 an hour).</summary>
        private static ulong Minutes(int minutes) { return (ulong)Math.Max(0, minutes) * 1000UL / 60UL; }

        private static string L(string key) { return Localization.Get(key); }

        // ------------------------------------------------------------------ asking (the server) ----

        /// <summary>
        /// Why a pick cannot be requested now (the server's words), null when it can - Influence not checked (Request does, after).
        /// The standard drop by plane: the freeze, then the radio's air drop's own (ScRadio.CanDrop: off, the loot, the clock).
        /// </summary>
        public static string WhyNot(int cat, int pick, string item = null)
        {
            string refusal;
            return WhyNot(cat, pick, item, out refusal);
        }

        /// <summary>
        /// Round MILv: WhyNot with GRANITE's refusal for the answer (ScMilVoice's moment: the wait, the level, the closed channel),
        /// null when it is none of those (the text alone) or the pick can be requested.
        /// </summary>
        internal static string WhyNot(int cat, int pick, string item, out string refusal)
        {
            refusal = null;
            if (!ScCommunity.IsHost) return L("scHostOnly");
            if (!ScRegistry.Loaded) return L("scActionNotReady");
            int fh = ScMilitary.FrozenHours();
            if (cat == CatStandard && ByPlane())
            {
                if (fh > 0) { refusal = ScMilVoice.RefuseClosed; return ScMilitary.FrozenText(fh); }
                string key;
                if (ScRadio.CanDrop(out key)) return null;
                if (key == "scRadioDropWait") refusal = ScMilVoice.RefuseWait;
                return ScRadio.DropWhy(key);
            }
            if (!ScConfig.Military) return L("scMilOff");
            if (!ScMilIntro.Contacted()) return L("scMiliNoContact");          // round MILi: nobody answers on the military channel yet
            if (cat == CatWeapons)                                              // round MIL3: a tier
            {
                if (pick < 1 || pick > WeaponTiers) return L("scActionChanged");
            }
            else if (cat == CatVehicle)                                         // round MIL3: the vehicle, checked again here
            {
                if (string.IsNullOrEmpty(item))                                 // round VS1: none selected yet (Select, then Request)
                {
                    if (ScMilVehicles.Flown().Count == 0) return L("scMilVehiclesNone");
                    int first = ScMilVehicles.FirstLevel();
                    if (ScMilitary.Level() < first)
                    {
                        refusal = ScMilVoice.RefuseBand;
                        return string.Format(L("scMilNeedLevel"), ScMilitary.LevelLine(first), ScMilitary.LevelStart(first));
                    }
                    return L("scMilVehicleNoPick");
                }
                ScMilVehicles.Entry e = ScMilVehicles.Find(item);
                if (e == null || !e.Ok) return L(ScMilVehicles.Flown().Count == 0 ? "scMilVehiclesNone" : "scMilVehicleNot");
                if (!ScMilLineup.Has(e.Item)) return L("scMilVehicleRotated");  // round VS1: not in this period's lineup (it rotated since the pick)
            }
            else if (cat != CatStandard && (cat != CatSupplies || !IsSupply(pick))) return L("scActionChanged");
            int need = NeedLevel(cat, pick, item);
            if (ScMilitary.Level() < need)
            {
                refusal = ScMilVoice.RefuseBand;
                return string.Format(L("scMilNeedLevel"), ScMilitary.LevelLine(need), ScMilitary.LevelStart(need));
            }
            if (fh > 0) { refusal = ScMilVoice.RefuseClosed; return ScMilitary.FrozenText(fh); }
            Community c = ScRegistry.Community;
            ulong now = ScMilitary.Now();
            if (cat == CatStandard)
            {
                if (now < c.RadioNextDrop) { refusal = ScMilVoice.RefuseWait; return ScRadio.DropWhy("scRadioDropWait"); }
            }
            else
            {
                string kind = KindOf(cat);
                ulong t = ScMilitary.Clock(c, kind);
                string wait = cat == CatWeapons ? "scMilWeaponsWait" : cat == CatVehicle ? "scMilVehiclesWait" : "scMilSuppliesWait";   // round MIL3
                if (now < t) { refusal = ScMilVoice.RefuseWait; return string.Format(L(wait), ScMilitary.HoursUntil(t)); }
            }
            if (LootContainer.NoLoot) return L("scRadioDropNoLoot");
            if (cat == CatStandard && ScRadio.DropMaxDays() <= 0) return L("scRadioDropsOff");
            if (cat != CatStandard && ScConfig.MilitaryDropsFollowSandboxOff && ScRadio.DropMaxDays() <= 0)
                return L(cat == CatSupplies ? "scMilSuppliesOff" : "scMilDropsOff");                 // round MIL3: weapons and vehicles too
            if (cat != CatStandard && !ScCommunity.ClassExists(EntityClass.FromString(CrateClass(KindOf(cat), pick)))) return L("scMilNoCrate");
            return null;
        }

        /// <summary>
        /// radio.mil.drop's act (ScActionsMilitary, after the radio's own checks): the standard drop by plane exactly as radio.drop, else
        /// the aimed drop - WhyNot, the Influence, the charge, the clock, the call. The reply carries the words (the window's footer).
        /// </summary>
        public static void Request(EntityPlayer sender, int cat, int pick, string item, ScActionReply reply)
        {
            if (cat == CatStandard && ByPlane())
            {
                int fh = ScMilitary.FrozenHours();
                if (fh > 0) { reply.Fail(ScMilitary.FrozenText(fh)); ScMilVoice.ToCaller(sender, ScMilVoice.RefuseClosed); return; }   // round MILv: GRANITE says so too
                // radio.drop's own (round IN3): a cooldown says so itself, the Influence is checked once its rules pass and charged
                // only when the planes are sent; RequestDrop tells the sender either way (MIL1: it refuses a game with no loot first)
                string why;
                bool can = ScRadio.CanDrop(out why);
                if (can && !ScInfluenceSpend.RadioAfford(sender, ScInfluenceSpend.RadioDrop, reply)) { ScMilVoice.ToCaller(sender, ScMilVoice.RefuseInfluence); return; }
                if (ScRadio.RequestDrop(sender))
                {
                    ScInfluenceSpend.RadioCharge(sender, ScInfluenceSpend.RadioDrop, "");
                    reply.Done("scRadioDropSent");
                    ScMilVoice.ToCaller(sender, ScMilVoice.DropPlane);              // round MILv
                }
                else
                {
                    reply.Fail("", "");
                    if (!can && why == "scRadioDropWait") ScMilVoice.ToCaller(sender, ScMilVoice.RefuseWait);   // round MILv: the clock; other refusals the text alone
                }
                return;
            }
            string refusal;
            string no = WhyNot(cat, pick, item, out refusal);
            if (no != null)
            {
                reply.Fail(no);
                if (refusal != null) ScMilVoice.ToCaller(sender, refusal);          // round MILv: the wait, the level, the closed channel
                return;
            }
            World w = ScCommunity.World;
            Community c = ScRegistry.Community;
            ScMilVehicles.Entry veh = cat == CatVehicle ? ScMilVehicles.Find(item) : null;   // round MIL3: WhyNot found it flown
            if (veh != null) pick = veh.Tier;
            string whatKey = WhatKey(cat, pick);
            int cost = Cost(cat, pick, item), have, shortfall, charged;
            string pid = ScPlayers.IdOf(sender);
            string what = Log(cat, pick, veh != null ? veh.Item : null);
            if (!ScInfluenceSpend.CanPay(sender, cost, out have, out shortfall))
            {
                ScLog.Out("influence: " + ScInfluence.Who(pid) + " cannot pay " + cost + " for GRANITE's " + what + " - holds " + have + ", " + shortfall + " short: refused");
                reply.Fail(ScInfluenceSpend.ShortText(ScInfluenceSpend.KeyRadioShort, cost, shortfall, L(whatKey)));
                ScMilVoice.ToCaller(sender, ScMilVoice.RefuseInfluence);            // round MILv
                return;
            }
            if (!ScInfluenceSpend.Charge(sender, cost, "GRANITE's " + what, out charged, out shortfall))
            {
                ScLog.Warn("influence: GRANITE's " + what + " was called but " + ScInfluence.Who(pid) + " could not be charged " + cost + " (" + shortfall + " short) - free this time");
                charged = 0;
            }
            CommunityState payIn = charged > 0 ? ScInfluence.Locate(pid, false) : null;
            var k = new ScMilCall
            {
                Kind = KindOf(cat),
                Pick = cat == CatStandard ? 0 : pick,
                Item = veh != null ? veh.Item : "",                                 // round MIL3: the vehicle's placeable
                Payer = pid,
                Charge = charged,
                ChargeCid = charged > 0 ? (payIn != null ? payIn.Id : ScRegistry.CurrentId) : -1
            };
            ulong now = w.worldTime;
            GameRandom rnd = w.GetGameRandom();
            int days;
            if (k.Kind == KindStandard)
            {
                int roll = Math.Max(1, rnd != null ? rnd.RandomRange(ScRadio.DropMinDays(), ScRadio.DropMaxDays() + 1) : ScRadio.DropMaxDays());
                days = Math.Max(1, roll - Sooner(ScMilitary.Level()));
                k.ClockBefore = c.RadioNextDrop;
                c.RadioNextDrop = k.ClockSet = now + (ulong)days * TicksPerDay;
            }
            else
            {
                days = ClockDays(k.Kind);                                           // round MIL3: supplies, weapons or vehicles
                k.ClockBefore = ScMilitary.Clock(c, k.Kind);
                c.Mil.Clocks[k.Kind] = k.ClockSet = now + (ulong)days * TicksPerDay;
            }
            int lo = Math.Max(0, ScConfig.MilitaryDropMinutesMin), hi = Math.Max(lo, ScConfig.MilitaryDropMinutesMax);
            int minutes = rnd != null ? rnd.RandomRange(lo, hi + 1) : hi;
            k.Due = now + Math.Max(1UL, Minutes(minutes));
            c.Mil.Calls.Add(k);
            callers[k] = sender.entityId;
            string who = sender.PlayerDisplayName ?? "";
            ScOutposts.NoteLedger(string.Format(L("scMilLedgerDrop"), L(whatKey), charged, who));
            // round MIL3: a vehicle drop's tell names the vehicle (its item name is its Localization row: each machine's language)
            string tell = veh != null ? (charged > 0 ? "scMilDropCalledVehicle" : "scMilDropCalledVehicleFree") : charged > 0 ? "scMilDropCalled" : "scMilDropCalledFree";
            string whatArg = veh != null ? veh.Item : whatKey;
            ScCommunity.TellKey(sender, tell, "", ScCommunity.LocArg(whatArg), minutes, charged);
            ScMilVoice.ToCaller(sender, cat == CatSupplies ? ScMilVoice.DropSupplies : cat == CatWeapons ? ScMilVoice.DropWeapons
                                        : cat == CatVehicle ? ScMilVoice.DropVehicle : ScMilVoice.DropAimed);   // round MILv; MIL3's two
            ScLog.Out("military: " + who + " called GRANITE's " + what + " (" + ScRegistry.Current.Label + ", level " + ScMilitary.Level() + ") for " + charged
                      + " Influence - due in " + minutes + " game min; the " + ClockName(k.Kind) + " clock now " + days + " day(s)");
            ScRegistry.SaveAtomic();
            reply.Done(string.Format(L(tell), L(whatArg), minutes, charged));
        }

        /// <summary>Round MIL3: a clock's name for the log.</summary>
        private static string ClockName(string kind)
        {
            return kind == KindStandard ? "standard drop" : kind == KindWeapons ? "weapons" : kind == KindVehicle ? "vehicles" : "supplies";
        }

        /// <summary>
        /// The console's forced drop (sc mil drop): to me, free, no clock, any level, due now. Its answer's words. Round MIL3: a
        /// weapon tier (pick 1-3), or a vehicle by its placeable's item name (one the rule flies: sc mil vehicles).
        /// </summary>
        public static string Forced(EntityPlayer me, int cat, int pick, string item = null)
        {
            if (!ScConfig.Military) return "GRANITE is off (Military false): sc mil drop needs it on";
            World w = ScCommunity.World;
            if (w == null || me == null) return "no world or player";
            Community c = ScRegistry.Community;
            ScMilVehicles.Entry veh = null;
            if (cat == CatVehicle)
            {
                veh = ScMilVehicles.Find(item);
                if (veh == null) return "no vehicle placeable named " + item + " (sc mil vehicles lists them)";
                if (!veh.Ok) return veh.Item + " is not a vehicle GRANITE flies: " + veh.Why;
                pick = veh.Tier;
            }
            var k = new ScMilCall
            {
                Kind = KindOf(cat),
                Pick = cat == CatStandard ? 0 : pick,
                Item = veh != null ? veh.Item : "",
                Payer = ScPlayers.IdOf(me),
                Due = w.worldTime,
                ClockBefore = 0UL,
                ClockSet = ulong.MaxValue          // never the clock's value: a failure leaves the clock alone
            };
            c.Mil.Calls.Add(k);
            callers[k] = me.entityId;
            ScRegistry.SaveAtomic();
            ScLog.Out("military: sc mil drop - GRANITE's " + Log(cat, pick, k.Item) + " forced for " + me.PlayerDisplayName + " (free, no clock)");
            return "GRANITE's " + Log(cat, pick, k.Item) + " is coming down by you (" + CrateClass(k.Kind, k.Pick) + ", free, no clock)";
        }

        private static string Log(int cat, int pick, string item = null)
        {
            if (cat == CatSupplies) return ScNames.Key((Resource)pick) + " supply drop";
            if (cat == CatWeapons) return "tier " + pick + " weapon drop";                                         // round MIL3
            if (cat == CatVehicle) return "vehicle drop (" + (string.IsNullOrEmpty(item) ? "?" : item) + ", tier " + pick + ")";
            return "standard drop";
        }

        // ------------------------------------------------------------------ the calls (the server, each community's pass) ----

        /// <summary>
        /// The scope's community's calls (ScTicker, after an ally's calls), once a second: a due call's crate falls by its caller as
        /// soon as a spot is open (Land); none in GiveUpSeconds - the caller dead, gone or nowhere open - and it fails (Fail).
        /// Round MIL1p: with MilitaryDropPlane, a spot found sends the plane (Launch) and the crate falls as it passes (FlightStep);
        /// a call whose plane is in the air is left alone here.
        /// </summary>
        public static void Tick(World w, EntityPlayer player)
        {
            try
            {
                if (!ScCommunity.IsHost || w == null || !ScRegistry.Loaded) return;
                Community c = ScRegistry.Community;
                if (c == null) return;
                float real = Time.unscaledTime;
                int cid = ScRegistry.CurrentId;
                float next;
                if (nextTick.TryGetValue(cid, out next) && real < next) return;
                nextTick[cid] = real + TickSeconds;
                ulong now = w.worldTime;
                ScMilitary.Normalize(c, now);
                if (c.Mil.Calls.Count == 0) return;
                if (!ScConfig.Military) { FailAll("GRANITE is off in this game's settings (Military false)"); return; }
                ulong span = Math.Max(1UL, Minutes(ScConfig.MilitaryDropMinutesMax));
                foreach (ScMilCall k in c.Mil.Calls.ToArray())
                {
                    if (flights.ContainsKey(k)) continue;            // round MIL1p: its plane is in the air - FlightStep drops the crate as it passes
                    if (k.Due > now + span) k.Due = now + span;      // the world clock went back: due within the window again
                    if (now < k.Due) continue;
                    if (k.SearchSince < 0f) k.SearchSince = real;
                    EntityPlayer caller = Caller(k);
                    Vector3 ground;
                    if (caller != null && !caller.IsDead() && ScDropCrates.Spot(w, caller.position, out ground))
                    {
                        // round MIL1p: vanilla's plane flies it in and the crate falls as it passes; no plane (MilitaryDropPlane false,
                        // or none could be made) - it appears in the sky above the spot now, as in MIL1
                        if (!ScConfig.MilitaryDropPlane || !Launch(w, k, caller, ground)) Land(w, c, k, caller, ground, null);
                        continue;
                    }
                    if (real - k.SearchSince <= GiveUpSeconds) continue;
                    Fail(c, k, caller == null ? "the caller was not in the world" : caller.IsDead() ? "the caller was dead"
                             : "no open ground within " + ScConfig.EnclaveDropRangeMin + "-" + ScConfig.EnclaveDropRangeMax + " m of them in " + Mathf.RoundToInt(GiveUpSeconds) + " s");
                }
            }
            catch (Exception e)
            {
                ScLog.Once("mil-drops-tick", e);
            }
        }

        /// <summary>
        /// What a supply crate holds: SupplyBundles Large bundles of its resource, put in at the spawn (ScDropCrates.Spawn) so the
        /// sandbox's loot abundance cannot shrink what was paid for (vanilla scales a crate's roll by it, down to nothing at 25%).
        /// Null for the standard drop (its airDrop list rolls as vanilla's), and when the bundle item did not load (the crate's
        /// own list, Config/loot.xml, rolls the same two then - scaled).
        /// Round MIL3: a weapon crate's gun and rounds (WeaponContents), a vehicle crate's placeable, gas and repair kits
        /// (VehicleContents) - their crates have empty loot lists, so with nothing to put in, err says why and the call fails.
        /// </summary>
        private static ItemStack[] Contents(Community c, ScMilCall k, out string err)
        {
            err = null;
            if (k.Kind == KindWeapons) return WeaponContents(c, k.Pick, out err);
            if (k.Kind == KindVehicle) return VehicleContents(k.Item, out err);
            if (k.Kind != KindSupplies) return null;
            string name = ScNames.BundleItem((Resource)k.Pick, BundleSize.Large);
            ItemValue iv = ItemClass.GetItem(name, false);
            if (iv == null || iv.IsEmpty() || iv.ItemClass == null)
            {
                ScLog.Once("mil-bundle-" + name, "GRANITE: no item " + name + " - the supply crate rolls its loot list instead");
                return null;
            }
            return new[] { new ItemStack(iv, SupplyBundles) };
        }

        /// <summary>
        /// Round MIL3: a weapon crate - one gun from vanilla's quest reward group of the tier (WeaponGroup + tier); mods that add
        /// their guns to these groups are in. Its quality as a quest reward's: the group's loot_quality_template, with the
        /// community's GRANITE level (2-4; at most 7, the templates' top) as the quest tier the template's levels read - vanilla's
        /// questT1-T3QualTemplate give tier 1 quality 2-3 at level 2 (3-5 above), tier 2 quality 3-4 at level 3 and 4-6 at level
        /// 4, tier 3 quality 4-6 at level 4 - the design's table. Then its rounds (AddAmmo). Null with err when the group is
        /// missing, has no weapon or gives nothing.
        /// Round MIL3f (the user's play test, 2026-12-19: every tier 3 drop was a game gun): the gun is picked here, every weapon
        /// of the group equally likely (WeaponPool), not by LootContainer.GetRewardItem. Its ignoreLootProb only skips the
        /// player's LootProb effect: an entry's loot_prob_template still applies at the quest tier, and the mods tag the guns they
        /// add with the game's QuestT1Prob-QuestT3Prob (QuestT3Prob is 0 at tiers 1-4, the community's levels), while the game's
        /// own entries have none - so every mod gun in tier 3 had no chance. The pick is then made as the game makes a loot item
        /// (LootContainer.SpawnItem, which GetRewardItem ends in: the quality template, the sandbox's loot tier and tech type,
        /// default mods, durability), at the community's level, so quality is as before. A pick it won't make is picked again,
        /// up to WeaponRolls times.
        /// </summary>
        private static ItemStack[] WeaponContents(Community c, int tier, out string err)
        {
            err = null;
            int t = Math.Max(1, Math.Min(tier, WeaponTiers));
            string group = WeaponGroup + t.ToString(CultureInfo.InvariantCulture);
            LootContainer.LootGroup g;
            if (!LootContainer.lootGroups.TryGetValue(group, out g) || g == null) { err = "no loot group " + group; return null; }
            int level = Math.Max(1, Math.Min(7, ScMilitary.LevelOf(ScMilitary.Rep(c))));
            List<LootContainer.LootEntry> pool = WeaponPool(g, t);
            if (pool.Count == 0) { err = "no weapon in " + group; return null; }
            GameRandom rnd = GameManager.Instance != null && GameManager.Instance.lootManager != null ? GameManager.Instance.lootManager.Random : null;
            if (rnd == null) { err = "no loot manager"; return null; }
            ItemStack gun = null;
            string missed = "";
            for (int i = 0; i < WeaponRolls && gun == null; i++)
            {
                LootContainer.LootEntry e = pool[rnd.RandomRange(pool.Count)];
                var made = new List<ItemStack>();
                int slots = 1;
                if (LootContainer.SpawnItem(rnd, e, e.item.itemValue, 1, made, ref slots, level, g.lootQualityTemplate, null, FastTags<TagGroup.Global>.none, false)
                    && made.Count > 0 && made[0] != null && !made[0].IsEmpty() && made[0].itemValue != null && made[0].itemValue.ItemClass != null)
                    gun = made[0];
                else missed = e.item.itemValue.ItemClass.GetItemName();
            }
            if (gun == null) { err = "the game made none of " + WeaponRolls + " picks from " + group + " (the last " + missed + ": the sandbox's loot settings?)"; return null; }
            var o = new List<ItemStack> { gun };
            string ammo = AddAmmo(gun.itemValue, o);
            ScLog.Out("military: GRANITE's weapon crate rolled " + gun.itemValue.ItemClass.GetItemName() + " (quality " + gun.itemValue.Quality + ", " + group
                      + " at level " + level + ", 1 of " + pool.Count + ")" + (ammo.Length > 0 ? " with " + ammo : ", no rounds (it takes none)"));
            return o.ToArray();
        }

        /// <summary>
        /// Round MIL3f: a tier's weapons - the group's item entries (its sub-groups' too), each item once (a mod may add one twice),
        /// weapons only (IsWeapon: an EFTX add-on puts night-vision mods in groupQuestWeaponsRangedT3); probability templates,
        /// probabilities and requirements are not read. Logged once per tier and count, with what was left out.
        /// </summary>
        private static List<LootContainer.LootEntry> WeaponPool(LootContainer.LootGroup g, int tier)
        {
            var pool = new List<LootContainer.LootEntry>();
            var names = new HashSet<string>(StringComparer.Ordinal);
            var left = new List<string>();
            Gather(g, pool, names, new HashSet<LootContainer.LootGroup>(), left);
            int game = 0;
            foreach (LootContainer.LootEntry e in pool)
                if (GameQuestGuns.Contains(e.item.itemValue.ItemClass.GetItemName())) game++;
            ScLog.OnceOut("mil-wpn-pool-" + g.name + "-" + pool.Count + "-" + left.Count,
                          "military: GRANITE's tier " + tier + " weapons: " + pool.Count + " (" + game + " from the game, " + (pool.Count - game) + " from mods), from "
                          + g.name + ", each as likely" + (left.Count > 0 ? "; left out, not weapons: " + string.Join(", ", left.ToArray()) : "") + " (round MIL3f)");
            return pool;
        }

        private static void Gather(LootContainer.LootGroup g, List<LootContainer.LootEntry> pool, HashSet<string> names, HashSet<LootContainer.LootGroup> seen, List<string> left)
        {
            if (g == null || g.items == null || !seen.Add(g)) return;
            foreach (LootContainer.LootEntry e in g.items)
            {
                if (e == null) continue;
                if (e.group != null) { Gather(e.group, pool, names, seen, left); continue; }
                ItemClass ic = e.item != null && e.item.itemValue != null ? e.item.itemValue.ItemClass : null;
                if (ic == null) continue;
                string n = ic.GetItemName();
                if (!names.Add(n)) continue;
                if (IsWeapon(ic)) pool.Add(e);
                else left.Add(n);
            }
        }

        /// <summary>
        /// Round MIL3 (review): a weapon - not an item modifier (a mod, a cosmetic), and with an attack action (ItemActionAttack: ranged,
        /// launcher, catapult; a hybrid with a ranged action passes; 3.x melee is ItemActionDynamicMelee, not an attack action, so a
        /// melee-only item is refused) or a turret placer (ItemActionSpawnTurret: vanilla's T3 junk drone, a real quest reward whose
        /// ranged action is commented out in 3.5; it comes with no rounds). Vanilla's T2 junk turret has a Ranged action.
        /// </summary>
        private static bool IsWeapon(ItemClass ic)
        {
            if (ic == null || ic is ItemClassModifier || ic.Actions == null) return false;
            foreach (ItemAction a in ic.Actions)
                if (a is ItemActionAttack || a is ItemActionSpawnTurret) return true;
            return false;
        }

        /// <summary>
        /// Round MIL3: the gun's rounds into o - its first ranged action on finite ammo (any of its actions: an EFTX/KFLib gun's
        /// module action is a ranged action too), that action's first ammo item: MilitaryWeaponMagazines magazines' worth, at
        /// least MilitaryWeaponRoundsMin - but that floor at most a third of a stack, so a launcher's few rockets stay few - within
        /// one stack; then a second stack of half as many. With Locked and Loaded running, an empty magazine the gun takes
        /// (ScMags.StandardMagazine) goes in too. The log's words ("" with none).
        /// Round MIL3f: "a stack" is the ammo's own Stacknumber (the sandbox's stack-size option doesn't move the floor; MaxCount,
        /// which it scales, caps each stack - so a gun whose magazines' worth is more than one stack gets more at a larger stack
        /// size: the M60 150 + 75 at 100%, 180 + 90 at 500%), and launcher ammo (that stack at most LauncherStackMax) gets no floor - its
        /// magazines' worth only. Bows and crossbows (ItemActionLauncher too) keep the floor: arrows and bolts stack to 150.
        /// Round MIL3 (review): the magazine is read without an entity (EffectManager.GetValue with none reads a stale cached event
        /// and gets KFLib's per-action gates wrong): ItemMagazine (the item's own requirement-free MagazineSize), else the action's
        /// Magazine_size; under 2 that way, assumed - AssumedMagazine (30), or 1 for a launcher's ammo (LauncherStackMax) - and the
        /// log says "(magazine N, assumed)".
        /// </summary>
        private static string AddAmmo(ItemValue gun, List<ItemStack> o)
        {
            ItemClass ic = gun.ItemClass;
            ItemActionRanged r = null;
            if (ic.Actions != null)
                foreach (ItemAction a in ic.Actions)
                {
                    var ar = a as ItemActionRanged;
                    if (ar != null && !ar.InfiniteAmmo && ar.MagazineItemNames != null && ar.MagazineItemNames.Length > 0 && !string.IsNullOrEmpty(ar.MagazineItemNames[0])) { r = ar; break; }
                }
            if (r == null) return "";
            string name = r.MagazineItemNames[0].Trim();
            ItemValue ammo = ItemClass.GetItem(name, false);
            if (ammo == null || ammo.IsEmpty() || ammo.ItemClass == null) { ScLog.Once("mil-ammo-" + name, "GRANITE: no ammo item " + name + " for " + ic.GetItemName() + " - its crate comes without rounds"); return ""; }
            int cap = Math.Max(1, ammo.ItemClass.MaxCount);                    // the stack this game allows (the stack-size option)
            int stack = ammo.ItemClass.Stacknumber != null ? Math.Max(1, ammo.ItemClass.Stacknumber.Value) : cap;   // the item's own
            bool launcherAmmo = stack <= LauncherStackMax;
            bool assumed = false;
            int mag = 0;
            try { mag = ItemMagazine(gun); }
            catch (Exception e) { ScLog.Once("mil-ammo-magsize", e); }
            if (mag <= 0)
            {
                mag = r.BulletsPerMagazine;
                if (mag <= 1)
                {
                    assumed = true;
                    mag = r is ItemActionLauncher || launcherAmmo ? 1 : AssumedMagazine;
                }
            }
            mag = Math.Max(1, mag);
            int floor = launcherAmmo ? 0 : Math.Min(Math.Max(0, ScConfig.MilitaryWeaponRoundsMin), Math.Max(1, stack / 3));
            int first = Math.Max(1, Math.Min(cap, Math.Max(mag * Math.Max(1, ScConfig.MilitaryWeaponMagazines), floor)));
            int second = Math.Max(1, Math.Min(cap, first / 2));
            o.Add(new ItemStack(ammo, first));
            o.Add(new ItemStack(ammo.Clone(), second));
            string words = first + " + " + second + " " + name + " (magazine " + mag + (assumed ? ", assumed" : "") + ")";
            try
            {
                if (ScMags.Loaded && ScMags.Active)
                {
                    string m = ScMags.StandardMagazine(ic.GetItemName());
                    ItemValue mv = string.IsNullOrEmpty(m) ? null : ItemClass.GetItem(m, false);
                    if (mv != null && !mv.IsEmpty() && mv.ItemClass != null)
                    {
                        o.Add(new ItemStack(mv, 1));
                        words += " and an empty " + m;
                    }
                }
            }
            catch (Exception e) { ScLog.Once("mil-ammo-mag", e); }
            return words;
        }

        /// <summary>
        /// Round MIL3 (review): the gun's own magazine size from its item's effect groups, read with no entity and no cached event:
        /// MagazineSize base_set passives in a group with no requirements, with none of their own and no cvar values, whose tags
        /// fit the item's as the game matches them (vanilla's are perk tags: tags="perkMachineGunner" on an item tagged
        /// perkMachineGunner); the value at the gun's quality when the passive is tiered; the last one wins, as in the game. 0 when
        /// none - an EFTX gun gates its own by the action's index (a requirement): skipped.
        /// </summary>
        private static int ItemMagazine(ItemValue gun)
        {
            ItemClass ic = gun != null ? gun.ItemClass : null;
            MinEffectController fx = ic != null ? ic.Effects : null;
            if (fx == null || fx.EffectGroups == null) return 0;
            FastTags<TagGroup.Global> tags = ic.ItemTags;
            float found = 0f;
            foreach (MinEffectGroup g in fx.EffectGroups)
            {
                if (g == null || g.Requirements != null || g.PassiveEffects == null) continue;
                foreach (PassiveEffect pe in g.PassiveEffects)
                {
                    if (pe == null || pe.Type != PassiveEffects.MagazineSize || pe.Modifier != PassiveEffect.ValueModifierTypes.base_set) continue;
                    if (pe.Requirements != null || pe.CVarValues != null || pe.Values == null || pe.Values.Length == 0) continue;
                    bool fits = pe.Tags.IsEmpty ? !pe.InvertTagCheck
                              : (pe.MatchAnyTags ? tags.Test_AnySet(pe.Tags) : tags.Test_AllSet(pe.Tags)) != pe.InvertTagCheck;
                    if (fits) found = AtQuality(pe, gun.Quality);
                }
            }
            return Mathf.FloorToInt(found);
        }

        /// <summary>Round MIL3 (review): a passive's value at a quality - its levels' straight line (as the game's), else its first value.</summary>
        private static float AtQuality(PassiveEffect pe, float q)
        {
            float[] v = pe.Values, l = pe.Levels;
            if (l == null || l.Length < 2 || l.Length != v.Length) return v[0];
            if (q <= l[0]) return v[0];
            for (int i = 1; i < l.Length; i++)
                if (q <= l[i]) return l[i] > l[i - 1] ? Mathf.Lerp(v[i - 1], v[i], (q - l[i - 1]) / (l[i] - l[i - 1])) : v[i];
            return v[v.Length - 1];
        }

        /// <summary>Round MIL3 (review): count of an item into o, in stacks of its stack size (a mod may make a stack small).</summary>
        private static void AddStacks(List<ItemStack> o, ItemValue iv, int count)
        {
            int max = Math.Max(1, iv.ItemClass != null ? iv.ItemClass.MaxCount : 1);
            for (bool firstOne = true; count > 0; firstOne = false)
            {
                int n = Math.Min(count, max);
                o.Add(new ItemStack(firstOne ? iv : iv.Clone(), n));
                count -= n;
            }
        }

        /// <summary>
        /// Round MIL3: a vehicle crate - the placeable (made as the game's give command makes one), a full tank of gas for its
        /// vehicle (its fuel tank's capacity x 25 cans, as the game fills a tank; one stack when the tank does not read) and
        /// VehicleRepairKits repair kits. Null with err when the placeable is gone (a mod removed since the call).
        /// Round MIL3 (review, the user's "a full tank"): the gas in as many stacks as the tank takes (a 650-unit tank is 16,250
        /// cans, two stacks of 10,000), at most GasStacksMax; the kits in stacks of their size too.
        /// </summary>
        private static ItemStack[] VehicleContents(string item, out string err)
        {
            err = null;
            ItemClass ic = string.IsNullOrEmpty(item) ? null : ItemClass.GetItemClass(item, true);
            if (ic == null) { err = "no vehicle item " + (string.IsNullOrEmpty(item) ? "(none)" : item); return null; }
            var o = new List<ItemStack> { new ItemStack(new ItemValue(ic.Id, true), 1) };
            ItemValue gas = ItemClass.GetItem(GasItem, false);
            if (gas != null && !gas.IsEmpty() && gas.ItemClass != null)
            {
                ScMilVehicles.Entry e = ScMilVehicles.Find(item);
                long max = Math.Max(1, gas.ItemClass.MaxCount);
                long cans = e != null && e.Tank > 0f ? (long)Math.Ceiling(e.Tank * GasPerFuel) : max;
                long cap = max * GasStacksMax;
                if (cans > cap) ScLog.Once("mil-gas-cap-" + item, "military: " + item + "'s tank takes " + cans + " " + GasItem + ", more than a crate's "
                                          + GasStacksMax + " stacks - it gets " + cap + " (round MIL3)");
                AddStacks(o, gas, (int)Math.Max(1L, Math.Min(cans, cap)));
            }
            ItemValue kit = ItemClass.GetItem(RepairKitItem, false);
            if (kit != null && !kit.IsEmpty() && kit.ItemClass != null) AddStacks(o, kit, VehicleRepairKits);
            return o.ToArray();
        }

        /// <summary>The player a call comes to: the one who made it this session, else by its platform id (online), else none.</summary>
        private static EntityPlayer Caller(ScMilCall k)
        {
            int eid;
            return CallerOf(callers.TryGetValue(k, out eid) ? eid : -1, k.Payer);
        }

        /// <summary>
        /// The player by an entity id while it still has the platform id, else by the platform id (online), else none. Round MIL4:
        /// internal (the recon flyover's and the Overwatch soldier's caller).
        /// </summary>
        internal static EntityPlayer CallerOf(int eid, string payer)
        {
            if (eid != -1)
            {
                EntityPlayer p = ScPlayers.ByEntity(eid);
                if (p != null && string.Equals(ScPlayers.IdOf(p), payer ?? "", StringComparison.Ordinal)) return p;
            }
            return string.IsNullOrEmpty(payer) ? ScInfluence.LocalWithNoId() : ScPlayers.ById(payer);
        }

        /// <summary>
        /// The crate falls: spawned and registered (ScDropCrates), the call done, the caller told, a counter, the log, a save.
        /// Round MIL1p: f, the plane it falls from (its release height; null: no plane - EnclaveDropHeight up, as in MIL1). caller
        /// null when they are gone by the time the plane passes: the crate still falls, nobody is told. From a plane the crate
        /// starts about 170 m up, so the caller is told at its touchdown instead (a Fall; FlightStep); without one, at once (MIL1).
        /// </summary>
        private static void Land(World w, Community c, ScMilCall k, EntityPlayer caller, Vector3 ground, Flight f)
        {
            string used, err;
            Vector3 at;
            ItemStack[] contents = Contents(c, k, out err);                         // round MIL3: a weapon roll or a vehicle item that fails
            if (err != null) { Fail(c, k, err); return; }
            Entity crate = ScDropCrates.Spawn(w, CrateClass(k.Kind, k.Pick), ground, "GRANITE", out used, out at, out err, contents, f != null ? f.ReleaseY : -1f);
            if (crate == null) { Fail(c, k, err); return; }
            c.Mil.Calls.Remove(k);
            callers.Remove(k);
            flights.Remove(k);                                                      // round MIL1p
            ScMilitary.Count(c, "drops");
            string near = "its caller gone";
            if (caller != null)
            {
                int meters = Mathf.RoundToInt(ScRunners.XZ(ground, caller.position));
                near = meters + " m from " + caller.PlayerDisplayName;
                if (f == null)
                {
                    ScCommunity.TellKey(caller, "scMilDropLanded", "", ScCommunity.LocArg(WhatKey(k)), meters);
                    ScMilVoice.ToCaller(caller, ScMilVoice.Landed);                 // round MILv
                }
            }
            if (f != null)                                                          // round MIL1p: told at its touchdown
            {
                float span = Mathf.Max(TouchdownMinSeconds, TouchdownMargin * (at.y - ground.y) / ParachuteSpeed + TouchdownExtraSeconds);
                falls.Add(new Fall
                {
                    CrateId = crate.entityId,
                    CallerId = caller != null ? caller.entityId : -1,
                    Payer = k.Payer ?? "",
                    Cid = ScRegistry.CurrentId,
                    WhatKey = WhatKey(k),
                    Ground = ground,
                    Deadline = Time.time + span,
                    Span = span
                });
            }
            ScLog.Out("military: GRANITE's crate (" + used + ", entity " + crate.entityId + ") falls from " + Mathf.RoundToInt(at.y)
                      + (f != null ? " under its plane (entity " + f.PlaneId + ")" : "") + " onto " + World.worldToBlockPos(ground) + ", " + near
                      + (f != null && caller != null ? " (told at its touchdown)" : "") + " (" + ScRegistry.Current.Label + ")");
            ScRegistry.SaveAtomic();
        }

        // ------------------------------------------------------------------ the plane (round MIL1p; the server) ----

        /// <summary>
        /// Round MIL1p: vanilla's supply plane sent over the spot, made as AIAirDrop.SpawnPlane makes its own (the class, the
        /// heading's angle, SetDirectionToFly at 120 m/s for the path and 10 s more - it unloads itself then - and
        /// SpawnEntityInWorld): PlaneApproach m before the spot (PlanePath), at vanilla's height (the caller's y + PlaneAbove, the
        /// ground's when that is higher; at most PlaneTop), on to PlaneBeyond m past it. The call is then in flight (flights): FlightStep releases the crate as the
        /// plane passes, CrateUnderPlane under it and at most CrateTop (255, as vanilla's; above an ally crate's 250), at least
        /// CrateOverGround over the ground.
        /// False when no plane could be made (logged once): the caller lands the crate now, as in MIL1.
        /// </summary>
        private static bool Launch(World w, ScMilCall k, EntityPlayer caller, Vector3 ground)
        {
            Entity made = null;
            try
            {
                int cls = EntityClass.FromString(PlaneClass);
                if (!ScCommunity.ClassExists(cls))
                {
                    ScLog.Once("mil-plane-class", "GRANITE: no entity class " + PlaneClass + " (vanilla's supply plane) - its crates appear in the sky with no plane");
                    return false;
                }
                // vanilla's height from the caller's y, or the ground's when the caller is under it (a basement, a mine); the plane
                // never under its crate (a peak near the top of the world)
                float planeY = Mathf.Min(Mathf.Max(caller != null ? caller.position.y : ground.y, ground.y) + PlaneAbove, PlaneTop);
                float releaseY = Mathf.Max(Mathf.Min(planeY - CrateUnderPlane, CrateTop), ground.y + CrateOverGround);
                planeY = Mathf.Max(planeY, releaseY + CrateUnderPlane);
                Vector3 start;
                Vector2 dir;
                float dist;
                string how = PlanePath(w, ground, out start, out dir, out dist);
                start.y = planeY;
                float heading = AIAirDrop.Angle(dir);
                made = EntityFactory.CreateEntity(cls, start, new Vector3(0f, heading, 0f));
                var plane = made as EntitySupplyPlane;
                if (plane == null)
                {
                    ScLog.Once("mil-plane-make", "GRANITE: the factory made no supply plane from " + PlaneClass + " (" + (made != null ? made.GetType().Name : "nothing")
                               + ") - its crates appear in the sky with no plane");
                    if (made != null) UnityEngine.Object.Destroy(made.gameObject);
                    made = null;
                    return false;
                }
                plane.SetDirectionToFly(new Vector3(dir.x, 0f, dir.y), (int)(20f * ((dist + PlaneBeyond) / AIAirDrop.cPlaneMetersPerSecond + 10f)));
                made = null;                       // the world's from here: never destroyed below, whatever throws
                w.SpawnEntityInWorld(plane);
                float secs = dist / AIAirDrop.cPlaneMetersPerSecond;
                flights[k] = new Flight
                {
                    Cid = ScRegistry.CurrentId,
                    PlaneId = plane.entityId,
                    Ground = ground,
                    Start = start,
                    Dir = dir,
                    Distance = dist,
                    ReleaseY = releaseY,
                    ReleaseAt = Time.time + secs
                };
                ScLog.Out("military: GRANITE's plane (" + PlaneClass + ", entity " + plane.entityId + ") for the " + Describe(k, false) + " starts at " + P(start)
                          + ", heading " + Mathf.RoundToInt(heading) + " deg" + how + ": over " + World.worldToBlockPos(ground) + " in " + secs.ToString("0.0", CultureInfo.InvariantCulture)
                          + " s (" + Mathf.RoundToInt(dist) + " m), the crate released at " + Mathf.RoundToInt(releaseY) + " (" + (caller != null ? caller.PlayerDisplayName : "?")
                          + ", " + ScRegistry.Current.Label + ")");
                return true;
            }
            catch (Exception e)
            {
                ScLog.Once("mil-plane", e);
                if (made != null) { try { UnityEngine.Object.Destroy(made.gameObject); } catch (Exception) { } }
                return flights.ContainsKey(k);     // in flight already: its crate comes with the plane; else the caller lands it now
            }
        }

        /// <summary>
        /// Round MIL1p: the plane's way to the spot. Of PlaneTries random headings, the first whose start (PlaneApproach m before
        /// the spot) is inside the map (World.ClampToValidWorldPos: the map less vanilla's 90 m edge, which AIAirDrop's
        /// ClampToMapExtents keeps its crates in) and PlaneClearOfPlayers m from every player (vanilla's FindSafePoint keeps its
        /// start that far from them); else the first inside the map; else the first heading's start clamped into the map - or,
        /// when that leaves less than PlaneMinApproach m, unclamped (vanilla's own planes may start off the map: they are never
        /// killed out of the world and pass through blocks). start (the spot's y), dir (on the ground, unit), dist (start to the
        /// spot). Answers how the start was found, for the log ("" when inside and clear).
        /// </summary>
        private static string PlanePath(World w, Vector3 ground, out Vector3 start, out Vector2 dir, out float dist)
        {
            GameRandom r = w.GetGameRandom();
            Vector3 first = ground, inside = ground;
            bool haveInside = false, clear = false;
            for (int i = 0; i < PlaneTries && !clear; i++)
            {
                float ang = (r != null ? r.RandomFloat : UnityEngine.Random.value) * 360f;
                Vector3 d = Quaternion.Euler(0f, ang, 0f) * Vector3.forward;
                Vector3 s = new Vector3(ground.x - d.x * PlaneApproach, ground.y, ground.z - d.z * PlaneApproach);
                if (i == 0) first = s;
                if (!InsideMap(w, s)) continue;
                if (!haveInside) { haveInside = true; inside = s; }
                if (ClearOfPlayers(w, s)) { inside = s; clear = true; }
            }
            string how = "";
            Vector3 st;
            if (haveInside)
            {
                st = inside;
                if (!clear) how = " (no start " + Mathf.RoundToInt(PlaneClearOfPlayers) + " m from every player)";
            }
            else
            {
                st = w.ClampToValidWorldPos(first);
                st.y = ground.y;
                how = " (its start clamped into the map)";
                if (ScRunners.XZ(st, ground) < PlaneMinApproach) { st = first; how = " (from off the map: the spot is too near its edge)"; }
            }
            Vector2 v = new Vector2(ground.x - st.x, ground.z - st.z);
            dist = v.magnitude;
            dir = dist > 0.01f ? v / dist : new Vector2(0f, 1f);
            start = st;
            return how;
        }

        /// <summary>The point is inside the map's valid area (World.ClampToValidWorldPos leaves it where it is, on the ground).</summary>
        private static bool InsideMap(World w, Vector3 p)
        {
            Vector3 c = w.ClampToValidWorldPos(p);
            return Mathf.Abs(c.x - p.x) < 0.01f && Mathf.Abs(c.z - p.z) < 0.01f;
        }

        /// <summary>No player within PlaneClearOfPlayers m of the point (on the ground), as vanilla's FindSafePoint asks.</summary>
        private static bool ClearOfPlayers(World w, Vector3 p)
        {
            float min = PlaneClearOfPlayers * PlaneClearOfPlayers;
            List<EntityPlayer> all = w.Players.list;
            for (int i = 0; i < all.Count; i++)
            {
                EntityPlayer pl = all[i];
                if (pl == null) continue;
                float dx = pl.position.x - p.x, dz = pl.position.z - p.z;
                if (dx * dx + dz * dz < min) return false;
            }
            return true;
        }

        /// <summary>
        /// Round MIL1p, every frame (ScTicker.OnGameUpdate, ahead of its once-a-second gate: a second is 120 m of flight), the
        /// server: each plane past its spot (Passed) releases its crate (Release), in its call's community's scope. The flight goes
        /// first, so a plane releases one crate at most whatever follows. Then each released crate that is down (Down) tells its
        /// caller (Touchdown), once. Nothing at all while no plane is in the air and no crate is falling.
        /// </summary>
        public static void FlightStep()
        {
            if (flights.Count == 0 && falls.Count == 0) return;
            try
            {
                World w = ScCommunity.World;
                if (w == null || !ScCommunity.IsHost || !ScRegistry.Loaded) return;
                float t = Time.time;
                flying.Clear();
                foreach (KeyValuePair<ScMilCall, Flight> kv in flights) if (Passed(w, kv.Value, t)) flying.Add(kv.Key);
                for (int i = 0; i < flying.Count; i++)
                {
                    ScMilCall k = flying[i];
                    Flight f;
                    if (!flights.TryGetValue(k, out f)) continue;
                    flights.Remove(k);
                    if (ScCommunities.ById(f.Cid) == null)
                    {
                        ScLog.Out("military: GRANITE's plane (entity " + f.PlaneId + ") passed over " + World.worldToBlockPos(f.Ground) + ", but community " + f.Cid + " is gone - no crate");
                        continue;
                    }
                    using (ScRegistry.Use(f.Cid)) Release(w, k, f);
                }
                flying.Clear();
                for (int i = falls.Count - 1; i >= 0; i--)
                {
                    if (i >= falls.Count) continue;
                    Fall d = falls[i];
                    string how = Down(w, d, t);
                    if (how == null) continue;
                    falls.RemoveAt(i);                     // first: one message a crate, whatever follows
                    if (ScCommunities.ById(d.Cid) == null)
                    {
                        ScLog.Out("military: GRANITE's crate (entity " + d.CrateId + ") is down (" + how + "), but community " + d.Cid
                                  + " is gone (merged or disbanded) - nobody told");
                        continue;
                    }
                    using (ScRegistry.Use(d.Cid)) Touchdown(w, d, how);
                }
            }
            catch (Exception e)
            {
                ScLog.Once("mil-flight-step", e);
            }
        }

        /// <summary>
        /// The plane is over (or past) the spot: its position along its heading reached the spot's distance. It moves by motion x
        /// partial ticks, scaled real time: a slow server keeps it at 120 m/s (on ReleaseAt's clock), a pause (time scale 0) holds
        /// it; it unloads itself after its ticks, which at the game's 20 a second or fewer run out well past the spot. Gone
        /// (unloaded early): by the clock. Still there PlaneStuckSeconds after it was due: stopped.
        /// </summary>
        private static bool Passed(World w, Flight f, float t)
        {
            Entity plane = w.GetEntity(f.PlaneId);
            if (plane == null || plane.IsMarkedForUnload()) return t >= f.ReleaseAt;
            float along = (plane.position.x - f.Start.x) * f.Dir.x + (plane.position.z - f.Start.z) * f.Dir.y;
            return along >= f.Distance || t >= f.ReleaseAt + PlaneStuckSeconds;
        }

        /// <summary>
        /// Round MIL1p: a released crate is down - on the ground (its onGround, set by the server's own physics: what vanilla's
        /// EntitySupplyCrate.OnUpdateEntity answers its landing with), in water (where vanilla folds its parachute too), gone
        /// (opened, broken, or unloaded: a crate whose own chunk unloads leaves the world with it, Chunk.OnUnload), or its
        /// deadline (Fall.Deadline: by the fall's height; only an unloaded neighbor chunk holds it in the air, no longer updated).
        /// Why, for the log; null while it falls.
        /// </summary>
        private static string Down(World w, Fall d, float t)
        {
            Entity crate = w.GetEntity(d.CrateId);
            if (crate == null || crate.IsMarkedForUnload() || crate.IsDead()) return "gone";
            if (crate.onGround) return "on the ground";
            if (crate.IsInWater()) return "in water";
            if (t >= d.Deadline) return "still falling after " + Mathf.RoundToInt(d.Span) + " s";
            return null;
        }

        /// <summary>
        /// Round MIL1p: the crate is down - its caller told (scMilDropLanded with the meters to the crate, the landed voice) when
        /// they are in the world, and a log line. Its community in scope. The call was done and saved at the release.
        /// </summary>
        private static void Touchdown(World w, Fall d, string how)
        {
            Entity crate = w.GetEntity(d.CrateId);
            Vector3 at = crate != null ? crate.position : d.Ground;
            EntityPlayer caller = CallerOf(d.CallerId, d.Payer);
            string told = "its caller not in the world: nobody told";
            if (caller != null)
            {
                int meters = Mathf.RoundToInt(ScRunners.XZ(at, caller.position));
                ScCommunity.TellKey(caller, "scMilDropLanded", "", ScCommunity.LocArg(d.WhatKey), meters);
                ScMilVoice.ToCaller(caller, ScMilVoice.Landed);                     // round MILv
                told = meters + " m from " + caller.PlayerDisplayName + ", told";
            }
            ScLog.Out("military: GRANITE's crate (entity " + d.CrateId + ") is down (" + how + ") at " + World.worldToBlockPos(at) + ", " + told);
        }

        /// <summary>
        /// Round MIL1p: the plane is over the spot - the crate falls from under it (Land at the flight's height; its caller is
        /// told at its touchdown). Not when the call is gone meanwhile (failed or refunded: sc mil fail, Military
        /// off, a merge - it was told and refunded then), nor when the spot's chunk unloaded (the call stays due: the next tick
        /// finds ground by its caller and sends another plane, or gives up as before). The call's community in scope.
        /// </summary>
        private static void Release(World w, ScMilCall k, Flight f)
        {
            Community c = ScRegistry.Community;
            Vector3i spot = World.worldToBlockPos(f.Ground);
            if (c == null || !c.Mil.Calls.Contains(k))
            {
                ScLog.Out("military: GRANITE's plane (entity " + f.PlaneId + ") passed over " + spot + " with its call gone (called off meanwhile) - no crate");
                return;
            }
            if (w.GetChunkFromWorldPos(spot.x, 0, spot.z) == null)
            {
                ScLog.Out("military: GRANITE's plane (entity " + f.PlaneId + ") passed over " + spot + ", no longer loaded - the " + Describe(k, false) + " looks for ground by its caller again");
                return;
            }
            Land(w, c, k, Caller(k), f.Ground, f);
        }

        /// <summary>A position for the log, whole meters.</summary>
        private static string P(Vector3 v) { return "(" + Mathf.RoundToInt(v.x) + ", " + Mathf.RoundToInt(v.y) + ", " + Mathf.RoundToInt(v.z) + ")"; }

        /// <summary>
        /// A call fell through: gone from the list, its clock back to what it was (while it still reads what the call set), its
        /// Influence back to the caller in the community it was charged in (ScInfluence.Refund, offline too), the caller told when
        /// online, a ledger line, the log, a save. The scope's community (c).
        /// </summary>
        private static void Fail(Community c, ScMilCall k, string why)
        {
            c.Mil.Calls.Remove(k);
            EntityPlayer caller = Caller(k);
            callers.Remove(k);
            flights.Remove(k);                     // round MIL1p: a plane in the air flies on with no crate
            if (k.Kind == KindStandard)
            {
                if (c.RadioNextDrop == k.ClockSet) c.RadioNextDrop = k.ClockBefore;
            }
            else if (ScMilitary.Clock(c, k.Kind) == k.ClockSet)                    // round MIL3: the call's own clock (supplies, weapons, vehicles)
            {
                if (k.ClockBefore == 0UL) c.Mil.Clocks.Remove(k.Kind);
                else c.Mil.Clocks[k.Kind] = k.ClockBefore;
            }
            int back = 0;
            if (k.Charge > 0)
            {
                if (ScInfluence.Refund(k.ChargeCid, k.Payer ?? "", k.Charge, "GRANITE's " + Describe(k, false) + " fell through (" + why + ")")) back = k.Charge;
                else ScLog.Warn("influence: GRANITE's " + Describe(k, false) + " fell through (" + why + ") - its " + k.Charge + " could not go back to " + ScInfluence.Who(k.Payer ?? ""));
            }
            if (caller != null)
            {
                ScCommunity.TellKey(caller, back > 0 ? "scMilDropRefund" : "scMilDropFailed", "ui_denied", ScCommunity.LocArg(WhatKey(k)), back);
                ScMilVoice.ToCaller(caller, ScMilVoice.CalledOff);                  // round MILv (nothing while Military is off: ScMilVoice.On)
            }
            ScOutposts.NoteLedger(string.Format(L("scMilLedgerRefund"), L(WhatKey(k)), back));
            ScLog.Out("military: GRANITE's " + Describe(k, false) + " failed (" + why + ") - " + back + " Influence back, the clock " + (k.ClockSet == ulong.MaxValue ? "untouched (forced)" : "back"));
            ScRegistry.SaveAtomic();
        }

        /// <summary>Every call of the scope's community fails now (sc mil fail; Military switched off). Returns how many.</summary>
        public static int FailAll(string why)
        {
            Community c = ScRegistry.Community;
            if (c == null) return 0;
            ScMilCall[] all = c.Mil.Calls.ToArray();
            foreach (ScMilCall k in all) Fail(c, k, why);
            return all.Length;
        }

        /// <summary>
        /// A community about to retire into another (ScMembership's merges, before the balances fold): each call's Influence back to its
        /// payer in that community, the calls dropped (their clocks retire with it). Returns what came back. The caller saves.
        /// </summary>
        internal static int RefundAll(Community c, string why)
        {
            int n = 0;
            if (c == null) return 0;
            foreach (ScMilCall k in c.Mil.Calls.ToArray())
            {
                c.Mil.Calls.Remove(k);
                callers.Remove(k);
                flights.Remove(k);                 // round MIL1p
                if (k.Charge <= 0) continue;
                try
                {
                    if (ScInfluence.Refund(k.ChargeCid, k.Payer ?? "", k.Charge, "GRANITE's " + Describe(k, false) + " was called off (" + why + ")")) n += k.Charge;
                }
                catch (Exception e) { ScLog.Once("mil-refund-all", e); }
            }
            return n;
        }

        // ------------------------------------------------------------------ words ----

        /// <summary>A call for the log and the console: what, for whom, when, the charge.</summary>
        public static string Describe(ScMilCall k, bool full = true)
        {
            string what = Log(CatOf(k.Kind), k.Pick, k.Item);
            if (!full) return what;
            ulong now = ScMilitary.Now();
            Flight f;
            string due = flights.TryGetValue(k, out f)                             // round MIL1p
                ? "due, its plane in the air (entity " + f.PlaneId + ", over " + World.worldToBlockPos(f.Ground) + " in about " + Mathf.Max(0, Mathf.CeilToInt(f.ReleaseAt - Time.time)) + " s)"
                : now < k.Due ? "due in " + ((k.Due - now) * 60UL / 1000UL) + " game min" : "due" + (k.SearchSince >= 0f ? ", searching " + Mathf.RoundToInt(Time.unscaledTime - k.SearchSince) + " s" : "");
            return what + " (" + CrateClass(k.Kind, k.Pick) + ") for " + ScInfluence.Who(k.Payer ?? "") + ", " + due
                   + ", " + (k.Charge > 0 ? k.Charge + " Influence (community " + k.ChargeCid + ")" : "free") + (k.ClockSet == ulong.MaxValue ? ", forced" : "");
        }

        /// <summary>
        /// The tab's clocks line (the server's words on a client): the standard drop's, and supply drops' once they are open. Round
        /// MIL3: weapon drops' and vehicle drops' too (vehicles only while a vehicle mod gives GRANITE any to fly), each as the
        /// level that opens it while the community is below it.
        /// </summary>
        public static string ClocksText()
        {
            Community c = ScRegistry.Community;
            if (c == null) return "";
            var sb = new StringBuilder();
            sb.Append(string.Format(L("scMilClockStandard"), When(c.RadioNextDrop)));
            if (ScConfig.Military)
            {
                int level = ScMilitary.Level();
                sb.Append(' ').Append(string.Format(L("scMilClockSupplies"), ClockOrLevel(c, KindSupplies, ScMilitary.LevelRecognized, level)));
                sb.Append(' ').Append(string.Format(L("scMilClockWeapons"), ClockOrLevel(c, KindWeapons, WeaponLevel(1), level)));
                int first = ScMilVehicles.FirstLevel();
                if (first > 0) sb.Append(' ').Append(string.Format(L("scMilClockVehicles"), ClockOrLevel(c, KindVehicle, first, level)));
            }
            return sb.ToString();
        }

        /// <summary>Round MIL3: a kind's clock ("in 5 h", "ready"), or the level it opens at ("at Level 3 - Trusted (300)") while below it.</summary>
        private static string ClockOrLevel(Community c, string kind, int need, int level)
        {
            return level < need ? string.Format(L("scMilAtLevel"), ScMilitary.LevelLine(need), ScMilitary.LevelStart(need)) : When(ScMilitary.Clock(c, kind));
        }

        private static string When(ulong at)
        {
            int h = ScMilitary.HoursUntil(at);
            return h > 0 ? string.Format(L("scMilInHours"), h) : L("scMilReady");
        }

        /// <summary>The scope's calls on their way, one line each (the server's words on a client): what, for whom, about when. "" with none.</summary>
        public static string PendingText()
        {
            Community c = ScRegistry.Community;
            if (c == null || c.Mil.Calls.Count == 0) return "";
            var sb = new StringBuilder();
            ulong now = ScMilitary.Now();
            foreach (ScMilCall k in c.Mil.Calls)
            {
                EntityPlayer p = Caller(k);
                string who = p != null && !string.IsNullOrEmpty(p.PlayerDisplayName) ? p.PlayerDisplayName : ScMembership.NameOf(k.Payer ?? "");
                if (string.IsNullOrEmpty(who)) who = L("scMilCallerUnknown");
                if (sb.Length > 0) sb.Append('\n');
                if (now < k.Due) sb.Append(string.Format(L("scMilPending"), L(WhatKey(k)), who, Math.Max(1UL, ((k.Due - now) * 60UL + 999UL) / 1000UL)));
                else sb.Append(string.Format(L("scMilPendingDue"), L(WhatKey(k)), who));
            }
            return sb.ToString();
        }
    }
}
