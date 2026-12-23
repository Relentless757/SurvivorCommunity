using System;
using System.Collections.Generic;
using System.Globalization;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round MIL1 (2026-12-16, the military design's section 3.9): GRANITE's settings - the switch, reputation (start, bands,
    /// the passive gains and their daily cap, the freeze), the aimed drops' costs, clocks and arrival window. Config/blocks.xml,
    /// block ConfigSurvivorCommunity, after InfluenceGearFactor; each is commented there. The aimed standard drop costs what the
    /// radio's air drop costs (InfluenceRadioDrop, free with InfluenceRadio false) and lands where an ally's supply drop does
    /// (EnclaveDropRangeMin..Max m from the caller, from EnclaveDropHeight): no keys of its own for those.
    /// Round MILv: MilitaryVoice, GRANITE's voice on the radio (ScMilVoice); its volume and effect are the radio's own
    /// (RunnerRadioVolume, RunnerRadioEffect), and VoiceLines false silences it with every other voice.
    /// Round MIL2: levels replace MIL1's bands (MilitaryLevels: where each level after the first begins; MIL1's MilitaryBands is
    /// ignored with one warning), and GRANITE's daily contracts (ScMilContracts): the board's size, the pay, the losses, the
    /// kill targets by level and the special zombie's biomes and variants by game stage.
    /// Round MIL1p: MilitaryDropPlane, vanilla's supply plane flies GRANITE's aimed drops in (ScMilDrops.Launch).
    /// Round MILi: the military intro (ScMilIntro) - the switch, the zombies, the building's distance, the call's delay and
    /// the mornings, the soldier's gun, armor and rounds, how long he waits for the thanks, his follow range.
    /// Round MIL3: the weapon and vehicle drops (ScMilDrops, ScMilVehicles) - each tier's Influence and the level that opens it,
    /// a clock per kind, the rounds a weapon crate holds, and which mod vehicles GRANITE flies (the exclusions, the default tier).
    /// Round MIL4: the recon flyover (ScMilRecon: its price, clock and level, how long and how far it marks) and the Overwatch
    /// soldier (ScMilOverwatch: price, clock, level, the hours of the loan, his armor, rifle, melee weapon and rounds, how long
    /// he may lie downed and what losing him costs); the armor sets of GRANITE's soldiers take tiers (ScArmorSets: "|").
    /// Round MIL5: the drone strike (ScMilDrone) - its price, clock and level, how far from the caller and how near a player it may
    /// come down, its damage and radii, the drone's flight and the explosion shown. Round MIL5a: the radius of the full damage and
    /// how big the blast looks (ScDroneBlast).
    /// </summary>
    public static partial class ScConfig
    {
        /// <summary>GRANITE answers the radio: reputation, the aimed drops, the Military tab's sections. false: the radio's air drop as before MIL1.</summary>
        public static bool Military = true;
        /// <summary>The reputation a community starts with (a new one, and one from a save before MIL1): 0 to the top level's threshold.</summary>
        public static int MilitaryRepStart = 0;
        /// <summary>
        /// Round MIL2: where each level after the first begins, rising (N numbers: N+1 levels - "100,300,500": Unknown 0-99, Recognized
        /// 100-299, Trusted 300-499, Honored 500). Reputation stops at the last one. Never empty.
        /// </summary>
        public static int[] MilitaryLevels = { 100, 300, 500 };
        /// <summary>The most reputation the passive gains below add in one day (the request clock's day), per community. 0: none.</summary>
        public static int MilitaryPassiveCap = 6;
        /// <summary>Passive gains: an infestation cleared with a community player near, a raider band wiped out, an enclave's siege won, a base attack held.</summary>
        public static int MilitaryGainInfestation = 3, MilitaryGainRaiders = 3, MilitaryGainSiege = 3, MilitaryGainBaseHeld = 2;
        /// <summary>How long a freeze closes the channel, in game days (the console's sc mil freeze in MIL1; a soldier killed, later).</summary>
        public static int MilitaryFreezeDays = 3;
        /// <summary>The aimed standard drop's clock: the sandbox roll this many days sooner at Recognized and Trusted, and at Honored (at least 1 day).</summary>
        public static int MilitarySoonerDays = 1, MilitarySoonerDaysHonored = 2;
        /// <summary>A supply drop's Influence: Food, Water, Materials, Fuel; Meds, Ammo; Luxury. 0 = free.</summary>
        public static int MilitaryCostSupplies = 250, MilitaryCostSuppliesValuable = 300, MilitaryCostSuppliesLuxury = 250;
        /// <summary>One supply drop per community every this many game days (every kind shares the clock).</summary>
        public static int MilitaryClockSupplies = 1;
        /// <summary>An aimed crate lands this many game minutes after the call (low, high: rolled per call).</summary>
        public static int MilitaryDropMinutesMin = 20, MilitaryDropMinutesMax = 40;
        /// <summary>The sandbox's air drops off (frequency Never): supply drops off too. The aimed standard drop is off then whatever this says.</summary>
        public static bool MilitaryDropsFollowSandboxOff = true;
        /// <summary>Round MILv: GRANITE also speaks its moments on the radio, in its own voice, beside the text (ScMilVoice). false: the text alone.</summary>
        public static bool MilitaryVoice = true;
        /// <summary>Round MIL2: GRANITE's daily contracts (ScMilContracts) - a board of offers each game day, on the Military tab.</summary>
        public static bool MilitaryContracts = true;
        /// <summary>Round MIL2: contracts on a community's board each day (1-4: the tab's rows).</summary>
        public static int MilitaryContractsPerDay = 4;
        /// <summary>Round MIL2: a contract done pays the community this much reputation; the High Priority one this times MilitaryHighPriorityMult, rounded.</summary>
        public static int MilitaryContractRep = 15;
        public static float MilitaryHighPriorityMult = 1.5f;
        /// <summary>Round MIL2: a contract done pays the player who took it this much Influence (the High Priority one too).</summary>
        public static int MilitaryContractInfluence = 20;
        /// <summary>Round MIL2: the reputation lost for a taken contract unfinished at the day's start, and for one abandoned.</summary>
        public static int MilitaryContractFailRep = 2, MilitaryContractAbandonRep = 1;
        /// <summary>Round MIL2: a kill contract's target by the community's level when the board is rolled ("low-high" per level; past the list, the last).</summary>
        public static int[] MilitaryKillLow = { 20, 30, 40, 50 }, MilitaryKillHigh = { 30, 40, 50, 60 };
        /// <summary>Round MIL2: the biomes a special zombie hunt may name, each from a game stage (the community's highest when the board is rolled).</summary>
        public static string[] MilitarySpecialBiomes = { "pine_forest", "burnt_forest", "desert", "snow", "wasteland" };
        public static int[] MilitarySpecialBiomeStages = { 0, 25, 40, 70, 120 };
        /// <summary>Round MIL2: where the hunted zombie's variants begin by the taker's game stage: base, feral, radiated, charged, infernal.</summary>
        public static readonly int[] MilitarySpecialTierGS = { 0, 60, 120, 200, 300 };
        /// <summary>Round MIL1p: vanilla's supply plane flies an aimed drop in and the crate falls from it. false: the crate appears in the sky above the spot (as MIL1).</summary>
        public static bool MilitaryDropPlane = true;

        // ---- round MILi: the military intro (ScMilIntro) ----
        /// <summary>GRANITE's first contact comes through the stranded soldier (false: GRANITE answers from the start, as before MILi).</summary>
        public static bool MilitaryIntro = true;
        /// <summary>The zombies of the fight in all, and at most this many alive at once.</summary>
        public static int MilitaryIntroZombies = 15, MilitaryIntroZombiesAlive = 8;
        /// <summary>The soldier's building lies this far from home (meters, its center).</summary>
        public static int MilitaryIntroMin = 300, MilitaryIntroMax = 1200;
        /// <summary>The distress call comes this many game hours after the radio first has power ("low,high"), and not before MilitaryIntroDelayDays.</summary>
        public static int MilitaryIntroDelayHoursMin = 1, MilitaryIntroDelayHoursMax = 3;
        /// <summary>Round LC3 (the user): GRANITE's first call comes no sooner than this many days after the community started.</summary>
        public static int MilitaryIntroDelayDays = 3;
        /// <summary>The morning repeat of the call and GRANITE's call the day after come from this hour (0-23).</summary>
        public static int MilitaryIntroMorningHour = 7;
        /// <summary>The soldier's gun (an item name; missing: the Tactical Assault Rifle). Config/blocks.xml sets EFTX's M4A1 when EFTX is loaded.</summary>
        public static string MilitaryIntroGun = "gunMGT2TacticalAR";
        /// <summary>
        /// The armor sets he wears one of (round MIL4: ScArmorSets - "|" between tiers, the first tier with an installed set; a
        /// set is its ArmorGroup items, group + name, and "armor" + name + Helmet/Outfit/Gloves/Boots).
        /// </summary>
        public static string MilitaryIntroArmor = "ArmyCombat|Commando,Nomad";
        /// <summary>His loose rounds for the gun ("few rounds"); not with Locked and Loaded's magazines.</summary>
        public static int MilitaryIntroAmmo = 20;
        /// <summary>After the fight, nobody talks to him this many game hours: he leaves unthanked.</summary>
        public static int MilitaryIntroLeaveHours = 4;
        /// <summary>A community player this close to him (meters) - or in the building with him - and he follows them: the fight starts.</summary>
        public static int MilitaryIntroFollowRange = 20;

        // ---- round MIL6b: the downed pilot (ScMilPilot, a contract of ScMilContracts) ----
        /// <summary>GRANITE's boards may hold a downed pilot to bring home, and how often: the share of the boards that have one (never two).</summary>
        public static bool MilitaryPilot = true;
        public static float MilitaryPilotChance = 0.5f;
        /// <summary>The crash site lies this far from home (meters, in a straight line; the user: up to 6 km, players have vehicles).</summary>
        public static int MilitaryPilotMin = 300, MilitaryPilotMax = 6000;
        /// <summary>The reputation it pays (the High Priority one this times MilitaryHighPriorityMult); its Influence is MilitaryContractInfluence.</summary>
        public static int MilitaryPilotRep = 20;
        /// <summary>The zombies that come at the wreck in all, and at most this many alive at once; they come once a community player is this near the pilot (meters).</summary>
        public static int MilitaryPilotZombies = 12, MilitaryPilotZombiesAlive = 6, MilitaryPilotFightRange = 40;
        /// <summary>The pilot's health when they are found, in percent; their sidearm (item names, the first one there is).</summary>
        public static int MilitaryPilotHealth = 40;
        public static string MilitaryPilotGun = "gunHandgunT1Pistol";
        /// <summary>The contract never fails sooner than this many game hours after it was taken (and not while the pilot is with somebody).</summary>
        public static int MilitaryPilotHoldHours = 24;
        /// <summary>Brought home, the pilot leaves from this hour (0-23); the wreck goes this many days after the contract ended.</summary>
        public static int MilitaryPilotLeaveHour = 7, MilitaryPilotWreckDays = 2;

        // ---- round MIL3: weapon and vehicle drops (ScMilDrops, ScMilVehicles) ----
        /// <summary>A weapon drop's Influence by tier (1-3), and the level that opens each tier.</summary>
        public static int[] MilitaryCostWeapons = { 200, 300, 450 }, MilitaryLevelWeapons = { 2, 3, 4 };
        /// <summary>One weapon drop per community every this many game days (every tier shares the clock).</summary>
        public static int MilitaryClockWeapons = 2;
        /// <summary>A weapon crate's rounds: this many magazines' worth, at least MilitaryWeaponRoundsMin (a third of a stack at most for that floor), and a second stack of half as many.</summary>
        public static int MilitaryWeaponMagazines = 3, MilitaryWeaponRoundsMin = 30;
        /// <summary>A vehicle drop's Influence by the vehicle's tier (0-4), and the level that opens each tier.</summary>
        public static int[] MilitaryCostVehicles = { 300, 300, 450, 600, 800 }, MilitaryLevelVehicles = { 3, 3, 3, 4, 4 };
        /// <summary>One vehicle drop per community every this many game days.</summary>
        public static int MilitaryClockVehicles = 7;
        /// <summary>Placeable item names GRANITE never flies, and mods (a ModInfo name or folder) whose vehicles it never flies (case ignored).</summary>
        public static readonly HashSet<string> MilitaryVehicleExclude = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public static readonly HashSet<string> MilitaryVehicleExcludeMods = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>The tier of a vehicle with no scMilTier or T0-T5 tag (0-4).</summary>
        public static int MilitaryVehicleDefaultTier = 2;
        /// <summary>Round VS1: the vehicle lineup (ScMilLineup) - new vehicles every this many game days (1-30), this many per tier (1-6).</summary>
        public static int MilitaryVehicleRotationDays = 7, MilitaryVehicleLineup = 2;

        // ---- round MIL4: recon and Overwatch (ScMilRecon, ScMilOverwatch) ----
        /// <summary>The recon flyover's Influence, one per community every this many game days, from this level.</summary>
        public static int MilitaryCostRecon = 75, MilitaryClockRecon = 1, MilitaryLevelRecon = 3;
        /// <summary>It marks every hostile within this many meters of the caller (the circle moves with them) for this many minutes of play.</summary>
        public static int MilitaryReconMinutes = 10, MilitaryReconRadius = 150;
        /// <summary>Overwatch's Influence, one per community every this many game days, from this level; the soldier follows this many game hours.</summary>
        public static int MilitaryCostOverwatch = 150, MilitaryClockOverwatch = 3, MilitaryLevelOverwatch = 3, MilitaryOverwatchHours = 24;
        /// <summary>The Overwatch soldier's armor sets (ScArmorSets).</summary>
        public static string MilitaryOverwatchArmor = "Ghillie|Nomad";
        /// <summary>
        /// His rifle: one of the roll list's firearms with this tag whose trader stage is this tier or above (ScLoadout.TaggedFirearms),
        /// at random each loan; with none, MilitaryOverwatchGun.
        /// </summary>
        public static string MilitaryOverwatchGunTag = "eftBoltAction";
        public static int MilitaryOverwatchGunTier = 3;
        public static string MilitaryOverwatchGun = "gunRifleT3SniperRifle";
        /// <summary>His melee weapon: one of the roll list's of this tier or above (the game's T1 and up).</summary>
        public static int MilitaryOverwatchMeleeTier = 1;
        /// <summary>His loose rounds for the rifle (his starting stack cut or topped up to this; 100, the user's decision of 2026-12-20); not with Locked and Loaded's magazines.</summary>
        public static int MilitaryOverwatchAmmo = 100;
        /// <summary>
        /// Round MIL4a (the user, 2026-12-20: he ran dry): his rounds kept up while he is out (ScMilOverwatch.KeepAmmo) - his
        /// Locked and Loaded magazines refilled, else his loose rounds kept at MilitaryOverwatchAmmo. False: what he spawns with.
        /// </summary>
        public static bool MilitaryOverwatchInfiniteAmmo = true;
        /// <summary>Downed this many minutes of play without a revive: GRANITE counts him lost - this much reputation - and the loan ends.</summary>
        public static int MilitaryOverwatchDownMinutes = 3, MilitaryOverwatchLostRep = 5;
        /// <summary>
        /// Round MILVO (the user's decision of 2026-12-20): the chance each loan's soldier is a woman (0-1; 0.5, a fair coin) - SC's
        /// top-tier survivor class of that sex, a face and a first name of it, and a soldier's voice of that sex and race
        /// (ScVoice.SoldierChain). The armor and the weapons are the same either way.
        /// </summary>
        public static float MilitaryOverwatchFemaleChance = 0.5f;
        /// <summary>The armor sets of GRANITE's patrol soldiers (ScArmorSets; ScMilSoldier.Armor: Ghillie by MilitarySoldierGhillieChance).</summary>
        public static string MilitarySoldierArmor = "ArmyCombat,Ghillie|Commando,Nomad";

        // ---- round MIL6: GRANITE's soldiers (ScMilSoldier) and their patrols (ScBandsPatrol, ScMilPatrol) ----
        /// <summary>
        /// The least stars every GRANITE soldier has in each core skill and their specialty (the user, 2026-12-22: at least 6); each
        /// is this or one more, never above 7. Every soldier: the patrols, the Overwatch soldier, the stranded soldier.
        /// </summary>
        public static int MilitarySoldierStars = 6;
        /// <summary>The chance one soldier of a patrol wears the Ghillie set (the user: less often than Combat Army) and so carries a sniper rifle; never two in a patrol.</summary>
        public static float MilitarySoldierGhillieChance = 0.5f;
        /// <summary>The chance each patrol soldier is a woman (the Overwatch soldier has MilitaryOverwatchFemaleChance).</summary>
        public static float MilitarySoldierFemaleChance = 0.5f;
        /// <summary>
        /// A patrol soldier's gun: a firearm of the NPC weapons list with any of the tags at the tier or above (the trader stage's or
        /// the T&lt;n&gt; in its name, the higher), or named in the third, and never one named in the fourth. The tags are the game's:
        /// machine guns and assault rifles, submachine guns, shotguns.
        /// </summary>
        public static string MilitarySoldierGunTags = "perkMachineGunner,9mmGun,perkBoomstick";
        public static int MilitarySoldierGunTier = 3;
        public static string MilitarySoldierGuns = "gunMGT2TacticalAR";
        public static string MilitarySoldierGunExclude = "guntoz106";
        /// <summary>A patrol soldier's melee weapon: one of the list's with any of the tags (blades, batons) at this tier or above.</summary>
        public static string MilitarySoldierMeleeTags = "perkDeepCuts,perkElectrocutioner";
        public static int MilitarySoldierMeleeTier = 2;
        /// <summary>A patrol soldier's loose rounds, kept there (MilitarySoldierInfiniteAmmo; with Locked and Loaded their magazines are refilled instead).</summary>
        public static int MilitarySoldierAmmo = 120;
        public static bool MilitarySoldierInfiniteAmmo = true;
        /// <summary>What a patrol soldier's backpack holds, whoever killed them (the user: some ammo and first aid): rounds for their gun, bandages.</summary>
        public static int MilitarySoldierDropAmmo = 20, MilitarySoldierDropBandages = 2;
        /// <summary>GRANITE's patrols on the road: at most this many, a new one with this chance each day, of this many soldiers.</summary>
        public static bool MilitaryPatrols = true;
        public static int MilitaryPatrolMax = 2, MilitaryPatrolSizeMin = 2, MilitaryPatrolSizeMax = 3;
        public static float MilitaryPatrolDailyChance = 0.5f;
        /// <summary>They help whoever is fighting zombies, hostile animals or raiders within this many meters (0: they only fight what comes at them).</summary>
        public static int MilitaryPatrolHelpRange = 50;
        /// <summary>Killing one of a patrol: this much reputation, once per patrol and community (and the channel closed MilitaryFreezeDays days).</summary>
        public static int MilitaryPatrolKillRep = 50;
        /// <summary>"Can you spare anything?": the level it opens at, the rounds for the gun held, or the bandages; once per patrol and community.</summary>
        public static int MilitaryLevelPatrolSupplies = 3, MilitaryPatrolSuppliesAmmo = 50, MilitaryPatrolSuppliesBandages = 2;
        /// <summary>"What have you seen?": how far from the patrol, in meters, an infestation, a raider band or an enclave may be.</summary>
        public static int MilitaryPatrolSeenRange = 1000;
        /// <summary>"Walk with us.": the level it opens at, how long in game hours, one per community every this many game days, a soldier lost on the way.</summary>
        public static int MilitaryLevelPatrolWalk = 4, MilitaryPatrolWalkHours = 4, MilitaryClockPatrolWalk = 3, MilitaryPatrolLostRep = 5;

        // ---- round MIL5: the drone strike (ScMilDrone) ----
        /// <summary>The drone strike's Influence, one per community every this many game days, from this level.</summary>
        public static int MilitaryCostDrone = 800, MilitaryClockDrone = 3, MilitaryLevelDrone = 4;
        /// <summary>The target lies within this many meters of the caller, and no player within the second many of it.</summary>
        public static int MilitaryDroneRange = 200, MilitaryDronePlayerGap = 25;
        /// <summary>The blast's damage to a body within the full radius (round MIL5a: what the game is handed at the center is ScMilDrone.CenterDamage); its damage to a block at the center is this percent of it.</summary>
        public static int MilitaryDroneEntityDamage = 10000;
        public static float MilitaryDroneBlockDamagePercent = 5f;
        /// <summary>
        /// Round MIL5a (the user's decision of 2026-12-21: full damage at about 15 m): a body within the first many meters takes at least
        /// MilitaryDroneEntityDamage; from there it falls to nothing at the second. The first is always the smaller (ParseMilitary).
        /// </summary>
        public static int MilitaryDroneRadiusFull = 15, MilitaryDroneRadiusEntities = 20;
        /// <summary>How far the blast reaches blocks (meters): their damage falls evenly to nothing there.</summary>
        public static float MilitaryDroneRadiusBlocks = 5f;
        /// <summary>The drone's flight: from the call to the weapon away, in seconds of play. The blast comes about 2 s after.</summary>
        public static float MilitaryDroneFlightSeconds = 5f;
        /// <summary>
        /// The game's explosion that goes off (Prefabs/prefabExplosion&lt;n&gt;): its sound, light and push. 19 is four barrel blasts
        /// in one, which nothing in the game uses (the high-explosive rocket shows 5, dynamite 22). One the game lacks: the rocket's.
        /// How big the blast looks is MilitaryDroneBlastScale's since round MIL5a.
        /// </summary>
        public static int MilitaryDroneParticle = 19;
        /// <summary>
        /// Round MIL5a: how big the blast looks, as a multiple of that explosion's own look (19 reads about ScDroneBlast.GameMeters in
        /// radius): 5 reads as the 15 m of the full damage. 1 or less: the game's own explosion alone.
        /// </summary>
        public static float MilitaryDroneBlastScale = 5f;

        private static void ResetMilitary()
        {
            Military = true;
            MilitaryRepStart = 0;
            MilitaryLevels = new[] { 100, 300, 500 };          // round MIL2: levels replace MIL1's bands
            MilitaryPassiveCap = 6;
            MilitaryGainInfestation = 3;
            MilitaryGainRaiders = 3;
            MilitaryGainSiege = 3;
            MilitaryGainBaseHeld = 2;
            MilitaryFreezeDays = 3;
            MilitarySoonerDays = 1;
            MilitarySoonerDaysHonored = 2;
            MilitaryCostSupplies = 250;
            MilitaryCostSuppliesValuable = 300;
            MilitaryCostSuppliesLuxury = 250;
            MilitaryClockSupplies = 1;
            MilitaryDropMinutesMin = 20;
            MilitaryDropMinutesMax = 40;
            MilitaryDropsFollowSandboxOff = true;
            MilitaryVoice = true;                      // round MILv
            MilitaryContracts = true;                  // round MIL2: the daily contracts
            MilitaryContractsPerDay = 4;
            MilitaryContractRep = 15;
            MilitaryHighPriorityMult = 1.5f;
            MilitaryContractInfluence = 20;
            MilitaryContractFailRep = 2;
            MilitaryContractAbandonRep = 1;
            MilitaryPilot = true;                      // round MIL6b: the downed pilot
            MilitaryPilotChance = 0.5f;
            MilitaryPilotMin = 300;
            MilitaryPilotMax = 6000;
            MilitaryPilotRep = 20;
            MilitaryPilotZombies = 12;
            MilitaryPilotZombiesAlive = 6;
            MilitaryPilotFightRange = 40;
            MilitaryPilotHealth = 40;
            MilitaryPilotGun = "gunHandgunT1Pistol";
            MilitaryPilotHoldHours = 24;
            MilitaryPilotLeaveHour = 7;
            MilitaryPilotWreckDays = 2;
            MilitaryKillLow = new[] { 20, 30, 40, 50 };
            MilitaryKillHigh = new[] { 30, 40, 50, 60 };
            MilitarySpecialBiomes = new[] { "pine_forest", "burnt_forest", "desert", "snow", "wasteland" };
            MilitarySpecialBiomeStages = new[] { 0, 25, 40, 70, 120 };
            int[] tiers = { 0, 60, 120, 200, 300 };
            for (int i = 0; i < tiers.Length; i++) MilitarySpecialTierGS[i] = tiers[i];
            MilitaryDropPlane = true;                  // round MIL1p
            // round MILi
            MilitaryIntro = true;
            MilitaryIntroZombies = 15;
            MilitaryIntroZombiesAlive = 8;
            MilitaryIntroMin = 300;
            MilitaryIntroMax = 1200;
            MilitaryIntroDelayHoursMin = 1;
            MilitaryIntroDelayHoursMax = 3;
            MilitaryIntroDelayDays = 3;
            MilitaryIntroMorningHour = 7;
            MilitaryIntroGun = "gunMGT2TacticalAR";
            MilitaryIntroArmor = "ArmyCombat|Commando,Nomad";        // round MIL4: ScArmorSets' tiers
            MilitaryIntroAmmo = 20;
            MilitaryIntroLeaveHours = 4;
            MilitaryIntroFollowRange = 20;
            // round MIL3
            MilitaryCostWeapons = new[] { 200, 300, 450 };
            MilitaryLevelWeapons = new[] { 2, 3, 4 };
            MilitaryClockWeapons = 2;
            MilitaryWeaponMagazines = 3;
            MilitaryWeaponRoundsMin = 30;
            MilitaryCostVehicles = new[] { 300, 300, 450, 600, 800 };
            MilitaryLevelVehicles = new[] { 3, 3, 3, 4, 4 };
            MilitaryClockVehicles = 7;
            MilitaryVehicleExclude.Clear();
            MilitaryVehicleExcludeMods.Clear();
            MilitaryVehicleDefaultTier = 2;
            MilitaryVehicleRotationDays = 7;                   // round VS1
            MilitaryVehicleLineup = 2;
            // round MIL4
            MilitaryCostRecon = 75;
            MilitaryClockRecon = 1;
            MilitaryLevelRecon = 3;
            MilitaryReconMinutes = 10;
            MilitaryReconRadius = 150;
            MilitaryCostOverwatch = 150;
            MilitaryClockOverwatch = 3;
            MilitaryLevelOverwatch = 3;
            MilitaryOverwatchHours = 24;
            MilitaryOverwatchArmor = "Ghillie|Nomad";
            MilitaryOverwatchGunTag = "eftBoltAction";
            MilitaryOverwatchGunTier = 3;
            MilitaryOverwatchGun = "gunRifleT3SniperRifle";
            MilitaryOverwatchMeleeTier = 1;
            MilitaryOverwatchAmmo = 100;
            MilitaryOverwatchInfiniteAmmo = true;
            MilitaryOverwatchDownMinutes = 3;
            MilitaryOverwatchLostRep = 5;
            MilitaryOverwatchFemaleChance = 0.5f;   // round MILVO
            MilitarySoldierArmor = "ArmyCombat,Ghillie|Commando,Nomad";
            // round MIL6
            MilitarySoldierStars = 6;
            MilitarySoldierGhillieChance = 0.5f;
            MilitarySoldierFemaleChance = 0.5f;
            MilitarySoldierGunTags = "perkMachineGunner,9mmGun,perkBoomstick";
            MilitarySoldierGunTier = 3;
            MilitarySoldierGuns = "gunMGT2TacticalAR";
            MilitarySoldierGunExclude = "guntoz106";
            MilitarySoldierMeleeTags = "perkDeepCuts,perkElectrocutioner";
            MilitarySoldierMeleeTier = 2;
            MilitarySoldierAmmo = 120;
            MilitarySoldierInfiniteAmmo = true;
            MilitarySoldierDropAmmo = 20;
            MilitarySoldierDropBandages = 2;
            MilitaryPatrols = true;
            MilitaryPatrolMax = 2;
            MilitaryPatrolSizeMin = 2;
            MilitaryPatrolSizeMax = 3;
            MilitaryPatrolDailyChance = 0.5f;
            MilitaryPatrolHelpRange = 50;
            MilitaryPatrolKillRep = 50;
            MilitaryLevelPatrolSupplies = 3;
            MilitaryPatrolSuppliesAmmo = 50;
            MilitaryPatrolSuppliesBandages = 2;
            MilitaryPatrolSeenRange = 1000;
            MilitaryLevelPatrolWalk = 4;
            MilitaryPatrolWalkHours = 4;
            MilitaryClockPatrolWalk = 3;
            MilitaryPatrolLostRep = 5;
            // round MIL5
            MilitaryCostDrone = 800;
            MilitaryClockDrone = 3;
            MilitaryLevelDrone = 4;
            MilitaryDroneRange = 200;
            MilitaryDronePlayerGap = 25;
            MilitaryDroneEntityDamage = 10000;
            MilitaryDroneBlockDamagePercent = 5f;
            MilitaryDroneRadiusFull = 15;              // round MIL5a
            MilitaryDroneRadiusEntities = 20;
            MilitaryDroneRadiusBlocks = 5f;
            MilitaryDroneFlightSeconds = 5f;
            MilitaryDroneParticle = 19;
            MilitaryDroneBlastScale = 5f;              // round MIL5a
        }

        private static void ParseMilitary(DynamicProperties p)
        {
            ParseBoolKey(p, "Military", ref Military);
            string v;
            // round MIL2: the levels first (the start value is checked against their top)
            if (p.Values.TryGetValue("MilitaryLevels", out v) && !string.IsNullOrEmpty(v)) ParseMilitaryLevels(v);
            if (p.Values.ContainsKey("MilitaryBands"))
                ScLog.Warn("config MilitaryBands is MIL1's and is ignored now: GRANITE has levels (MilitaryLevels \"" + LevelsText() + "\")");
            ParseInt(p, "MilitaryRepStart", ref MilitaryRepStart, 0, MilitaryLevels[MilitaryLevels.Length - 1]);
            ParseInt(p, "MilitaryPassiveCap", ref MilitaryPassiveCap, 0, 100);
            ParseInt(p, "MilitaryGainInfestation", ref MilitaryGainInfestation, 0, 100);
            ParseInt(p, "MilitaryGainRaiders", ref MilitaryGainRaiders, 0, 100);
            ParseInt(p, "MilitaryGainSiege", ref MilitaryGainSiege, 0, 100);
            ParseInt(p, "MilitaryGainBaseHeld", ref MilitaryGainBaseHeld, 0, 100);
            ParseInt(p, "MilitaryFreezeDays", ref MilitaryFreezeDays, 1, 30);
            if (p.Values.TryGetValue("MilitarySoonerDays", out v) && !string.IsNullOrEmpty(v))
                ParseMilitaryPair("MilitarySoonerDays", v, 0, 30, ref MilitarySoonerDays, ref MilitarySoonerDaysHonored);
            ParseInt(p, "MilitaryCostSupplies", ref MilitaryCostSupplies, 0, 100000);
            ParseInt(p, "MilitaryCostSuppliesValuable", ref MilitaryCostSuppliesValuable, 0, 100000);
            ParseInt(p, "MilitaryCostSuppliesLuxury", ref MilitaryCostSuppliesLuxury, 0, 100000);
            ParseInt(p, "MilitaryClockSupplies", ref MilitaryClockSupplies, 1, 30);
            if (p.Values.TryGetValue("MilitaryDropMinutes", out v) && !string.IsNullOrEmpty(v))
                ParseMilitaryPair("MilitaryDropMinutes", v, 1, 600, ref MilitaryDropMinutesMin, ref MilitaryDropMinutesMax);
            ParseBoolKey(p, "MilitaryDropsFollowSandboxOff", ref MilitaryDropsFollowSandboxOff);
            ParseBoolKey(p, "MilitaryVoice", ref MilitaryVoice);           // round MILv
            // round MIL2: the daily contracts
            ParseBoolKey(p, "MilitaryContracts", ref MilitaryContracts);
            ParseInt(p, "MilitaryContractsPerDay", ref MilitaryContractsPerDay, 1, ScMilContracts.MaxSlots);
            ParseInt(p, "MilitaryContractRep", ref MilitaryContractRep, 0, 1000);
            ParseFloat(p, "MilitaryHighPriorityMult", ref MilitaryHighPriorityMult, 1f, 10f);
            ParseInt(p, "MilitaryContractInfluence", ref MilitaryContractInfluence, 0, 100000);
            ParseInt(p, "MilitaryContractFailRep", ref MilitaryContractFailRep, 0, 1000);
            ParseInt(p, "MilitaryContractAbandonRep", ref MilitaryContractAbandonRep, 0, 1000);
            if (p.Values.TryGetValue("MilitaryKillTargets", out v) && !string.IsNullOrEmpty(v)) ParseMilitaryKillTargets(v);
            if (p.Values.TryGetValue("MilitarySpecialBiomeGS", out v) && !string.IsNullOrEmpty(v)) ParseMilitaryBiomes(v);
            if (p.Values.TryGetValue("MilitarySpecialTierGS", out v) && !string.IsNullOrEmpty(v)) ParseMilitaryTiers(v);
            ParseBoolKey(p, "MilitaryDropPlane", ref MilitaryDropPlane);   // round MIL1p
            // round MIL6b: the downed pilot
            ParseBoolKey(p, "MilitaryPilot", ref MilitaryPilot);
            ParseFloat(p, "MilitaryPilotChance", ref MilitaryPilotChance, 0f, 1f);
            ParseInt(p, "MilitaryPilotMin", ref MilitaryPilotMin, 50, 20000);
            ParseInt(p, "MilitaryPilotMax", ref MilitaryPilotMax, 50, 20000);
            if (MilitaryPilotMax < MilitaryPilotMin)
            {
                ScLog.Warn("config MilitaryPilotMax=" + MilitaryPilotMax + " is below MilitaryPilotMin=" + MilitaryPilotMin + " - using " + MilitaryPilotMin + " for both");
                MilitaryPilotMax = MilitaryPilotMin;
            }
            ParseInt(p, "MilitaryPilotRep", ref MilitaryPilotRep, 0, 1000);
            ParseInt(p, "MilitaryPilotZombies", ref MilitaryPilotZombies, 1, 100);
            ParseInt(p, "MilitaryPilotZombiesAlive", ref MilitaryPilotZombiesAlive, 1, 30);
            ParseInt(p, "MilitaryPilotFightRange", ref MilitaryPilotFightRange, 5, 100);
            ParseInt(p, "MilitaryPilotHealth", ref MilitaryPilotHealth, 1, 100);
            if (p.Values.TryGetValue("MilitaryPilotGun", out v)) MilitaryPilotGun = (v ?? "").Trim();
            ParseInt(p, "MilitaryPilotHoldHours", ref MilitaryPilotHoldHours, 0, 240);
            ParseInt(p, "MilitaryPilotLeaveHour", ref MilitaryPilotLeaveHour, 0, 23);
            ParseInt(p, "MilitaryPilotWreckDays", ref MilitaryPilotWreckDays, 0, 60);
            // round MILi: the military intro
            ParseBoolKey(p, "MilitaryIntro", ref MilitaryIntro);
            ParseInt(p, "MilitaryIntroZombies", ref MilitaryIntroZombies, 1, 100);
            ParseInt(p, "MilitaryIntroZombiesAlive", ref MilitaryIntroZombiesAlive, 1, 30);
            ParseInt(p, "MilitaryIntroMin", ref MilitaryIntroMin, 50, 5000);
            ParseInt(p, "MilitaryIntroMax", ref MilitaryIntroMax, 50, 5000);
            if (MilitaryIntroMax < MilitaryIntroMin)
            {
                ScLog.Warn("config MilitaryIntroMax=" + MilitaryIntroMax + " is below MilitaryIntroMin=" + MilitaryIntroMin + " - using " + MilitaryIntroMin + " for both");
                MilitaryIntroMax = MilitaryIntroMin;
            }
            if (p.Values.TryGetValue("MilitaryIntroDelayHours", out v) && !string.IsNullOrEmpty(v))
                ParseMilitaryPair("MilitaryIntroDelayHours", v, 0, 48, ref MilitaryIntroDelayHoursMin, ref MilitaryIntroDelayHoursMax);
            ParseInt(p, "MilitaryIntroDelayDays", ref MilitaryIntroDelayDays, 0, 60);
            ParseInt(p, "MilitaryIntroMorningHour", ref MilitaryIntroMorningHour, 0, 23);
            if (p.Values.TryGetValue("MilitaryIntroGun", out v) && !string.IsNullOrEmpty(v)) MilitaryIntroGun = v.Trim();
            if (p.Values.TryGetValue("MilitaryIntroArmor", out v)) MilitaryIntroArmor = (v ?? "").Trim();
            ParseInt(p, "MilitaryIntroAmmo", ref MilitaryIntroAmmo, 0, 1000);
            ParseInt(p, "MilitaryIntroLeaveHours", ref MilitaryIntroLeaveHours, 1, 48);
            ParseInt(p, "MilitaryIntroFollowRange", ref MilitaryIntroFollowRange, 5, 100);
            // round MIL3: weapon and vehicle drops
            if (p.Values.TryGetValue("MilitaryCostWeapons", out v) && !string.IsNullOrEmpty(v)) ParseMilitaryList("MilitaryCostWeapons", v, 0, 100000, ref MilitaryCostWeapons);
            if (p.Values.TryGetValue("MilitaryLevelWeapons", out v) && !string.IsNullOrEmpty(v)) ParseMilitaryList("MilitaryLevelWeapons", v, 1, 21, ref MilitaryLevelWeapons);
            ParseInt(p, "MilitaryClockWeapons", ref MilitaryClockWeapons, 1, 30);
            ParseInt(p, "MilitaryWeaponMagazines", ref MilitaryWeaponMagazines, 1, 20);
            ParseInt(p, "MilitaryWeaponRoundsMin", ref MilitaryWeaponRoundsMin, 0, 1000);
            if (p.Values.TryGetValue("MilitaryCostVehicles", out v) && !string.IsNullOrEmpty(v)) ParseMilitaryList("MilitaryCostVehicles", v, 0, 100000, ref MilitaryCostVehicles);
            if (p.Values.TryGetValue("MilitaryLevelVehicles", out v) && !string.IsNullOrEmpty(v)) ParseMilitaryList("MilitaryLevelVehicles", v, 1, 21, ref MilitaryLevelVehicles);
            ParseInt(p, "MilitaryClockVehicles", ref MilitaryClockVehicles, 1, 30);
            if (p.Values.TryGetValue("MilitaryVehicleExclude", out v)) ParseNameSet(v, MilitaryVehicleExclude);
            if (p.Values.TryGetValue("MilitaryVehicleExcludeMods", out v)) ParseNameSet(v, MilitaryVehicleExcludeMods);
            ParseInt(p, "MilitaryVehicleDefaultTier", ref MilitaryVehicleDefaultTier, 0, ScMilVehicles.TopTier);
            ParseInt(p, "MilitaryVehicleRotationDays", ref MilitaryVehicleRotationDays, 1, 30);     // round VS1: the vehicle lineup
            ParseInt(p, "MilitaryVehicleLineup", ref MilitaryVehicleLineup, 1, 6);
            // round MIL4: recon and Overwatch
            ParseInt(p, "MilitaryCostRecon", ref MilitaryCostRecon, 0, 100000);
            ParseInt(p, "MilitaryClockRecon", ref MilitaryClockRecon, 1, 30);
            ParseInt(p, "MilitaryLevelRecon", ref MilitaryLevelRecon, 1, 21);
            ParseInt(p, "MilitaryReconMinutes", ref MilitaryReconMinutes, 1, 60);
            ParseInt(p, "MilitaryReconRadius", ref MilitaryReconRadius, 25, 500);
            if (p.Values.ContainsKey("MilitaryReconRange"))
                ScLog.Warn("config MilitaryReconRange is ignored: recon marks what is around the caller (MilitaryReconRadius " + MilitaryReconRadius + " m)");
            ParseInt(p, "MilitaryCostOverwatch", ref MilitaryCostOverwatch, 0, 100000);
            ParseInt(p, "MilitaryClockOverwatch", ref MilitaryClockOverwatch, 1, 30);
            ParseInt(p, "MilitaryLevelOverwatch", ref MilitaryLevelOverwatch, 1, 21);
            ParseInt(p, "MilitaryOverwatchHours", ref MilitaryOverwatchHours, 1, 168);
            if (p.Values.TryGetValue("MilitaryOverwatchArmor", out v)) MilitaryOverwatchArmor = (v ?? "").Trim();
            if (p.Values.TryGetValue("MilitaryOverwatchGunTag", out v)) MilitaryOverwatchGunTag = (v ?? "").Trim();
            ParseInt(p, "MilitaryOverwatchGunTier", ref MilitaryOverwatchGunTier, 0, 6);
            if (p.Values.TryGetValue("MilitaryOverwatchGun", out v) && !string.IsNullOrEmpty(v)) MilitaryOverwatchGun = v.Trim();
            ParseInt(p, "MilitaryOverwatchMeleeTier", ref MilitaryOverwatchMeleeTier, 0, 6);
            ParseInt(p, "MilitaryOverwatchAmmo", ref MilitaryOverwatchAmmo, 0, 1000);
            ParseBoolKey(p, "MilitaryOverwatchInfiniteAmmo", ref MilitaryOverwatchInfiniteAmmo);     // round MIL4a
            ParseInt(p, "MilitaryOverwatchDownMinutes", ref MilitaryOverwatchDownMinutes, 1, 60);
            ParseInt(p, "MilitaryOverwatchLostRep", ref MilitaryOverwatchLostRep, 0, 1000);
            ParseFloat(p, "MilitaryOverwatchFemaleChance", ref MilitaryOverwatchFemaleChance, 0f, 1f);    // round MILVO
            if (p.Values.TryGetValue("MilitarySoldierArmor", out v)) MilitarySoldierArmor = (v ?? "").Trim();
            // round MIL6: the soldiers and their patrols
            ParseInt(p, "MilitarySoldierStars", ref MilitarySoldierStars, 1, Member.MaxStars);
            ParseFloat(p, "MilitarySoldierGhillieChance", ref MilitarySoldierGhillieChance, 0f, 1f);
            ParseFloat(p, "MilitarySoldierFemaleChance", ref MilitarySoldierFemaleChance, 0f, 1f);
            if (p.Values.TryGetValue("MilitarySoldierGunTags", out v)) MilitarySoldierGunTags = (v ?? "").Trim();
            ParseInt(p, "MilitarySoldierGunTier", ref MilitarySoldierGunTier, 0, 6);
            if (p.Values.TryGetValue("MilitarySoldierGuns", out v)) MilitarySoldierGuns = (v ?? "").Trim();
            if (p.Values.TryGetValue("MilitarySoldierGunExclude", out v)) MilitarySoldierGunExclude = (v ?? "").Trim();
            if (p.Values.TryGetValue("MilitarySoldierMeleeTags", out v)) MilitarySoldierMeleeTags = (v ?? "").Trim();
            ParseInt(p, "MilitarySoldierMeleeTier", ref MilitarySoldierMeleeTier, 0, 6);
            ParseInt(p, "MilitarySoldierAmmo", ref MilitarySoldierAmmo, 0, 1000);
            ParseBoolKey(p, "MilitarySoldierInfiniteAmmo", ref MilitarySoldierInfiniteAmmo);
            ParseInt(p, "MilitarySoldierDropAmmo", ref MilitarySoldierDropAmmo, 0, 1000);
            ParseInt(p, "MilitarySoldierDropBandages", ref MilitarySoldierDropBandages, 0, 100);
            ParseBoolKey(p, "MilitaryPatrols", ref MilitaryPatrols);
            ParseInt(p, "MilitaryPatrolMax", ref MilitaryPatrolMax, 0, 10);
            ParseInt(p, "MilitaryPatrolSizeMin", ref MilitaryPatrolSizeMin, 1, 6);
            ParseInt(p, "MilitaryPatrolSizeMax", ref MilitaryPatrolSizeMax, 1, 6);
            if (MilitaryPatrolSizeMax < MilitaryPatrolSizeMin)
            {
                ScLog.Warn("config MilitaryPatrolSizeMax=" + MilitaryPatrolSizeMax + " is below MilitaryPatrolSizeMin=" + MilitaryPatrolSizeMin + " - using " + MilitaryPatrolSizeMin + " for both");
                MilitaryPatrolSizeMax = MilitaryPatrolSizeMin;
            }
            ParseFloat(p, "MilitaryPatrolDailyChance", ref MilitaryPatrolDailyChance, 0f, 1f);
            ParseInt(p, "MilitaryPatrolHelpRange", ref MilitaryPatrolHelpRange, 0, 100);
            ParseInt(p, "MilitaryPatrolKillRep", ref MilitaryPatrolKillRep, 0, 1000);
            ParseInt(p, "MilitaryLevelPatrolSupplies", ref MilitaryLevelPatrolSupplies, 1, 21);
            ParseInt(p, "MilitaryPatrolSuppliesAmmo", ref MilitaryPatrolSuppliesAmmo, 0, 1000);
            ParseInt(p, "MilitaryPatrolSuppliesBandages", ref MilitaryPatrolSuppliesBandages, 0, 100);
            ParseInt(p, "MilitaryPatrolSeenRange", ref MilitaryPatrolSeenRange, 50, 20000);
            ParseInt(p, "MilitaryLevelPatrolWalk", ref MilitaryLevelPatrolWalk, 1, 21);
            ParseInt(p, "MilitaryPatrolWalkHours", ref MilitaryPatrolWalkHours, 1, 48);
            ParseInt(p, "MilitaryClockPatrolWalk", ref MilitaryClockPatrolWalk, 1, 30);
            ParseInt(p, "MilitaryPatrolLostRep", ref MilitaryPatrolLostRep, 0, 1000);
            // round MIL5: the drone strike
            ParseInt(p, "MilitaryCostDrone", ref MilitaryCostDrone, 0, 100000);
            ParseInt(p, "MilitaryClockDrone", ref MilitaryClockDrone, 1, 30);
            ParseInt(p, "MilitaryLevelDrone", ref MilitaryLevelDrone, 1, 21);
            ParseInt(p, "MilitaryDroneRange", ref MilitaryDroneRange, 50, 10000);
            ParseInt(p, "MilitaryDronePlayerGap", ref MilitaryDronePlayerGap, 0, 200);
            ParseInt(p, "MilitaryDroneEntityDamage", ref MilitaryDroneEntityDamage, 0, 1000000);
            ParseFloat(p, "MilitaryDroneBlockDamagePercent", ref MilitaryDroneBlockDamagePercent, 0f, 100f);
            ParseInt(p, "MilitaryDroneRadiusFull", ref MilitaryDroneRadiusFull, 0, 39);              // round MIL5a
            ParseInt(p, "MilitaryDroneRadiusEntities", ref MilitaryDroneRadiusEntities, 1, 40);
            if (MilitaryDroneRadiusFull >= MilitaryDroneRadiusEntities)                              // the damage needs a meter to fall over
            {
                ScLog.Warn("config MilitaryDroneRadiusFull=" + MilitaryDroneRadiusFull + " must be less than MilitaryDroneRadiusEntities=" + MilitaryDroneRadiusEntities
                           + " (the blast's reach) - using " + (MilitaryDroneRadiusEntities - 1));
                MilitaryDroneRadiusFull = MilitaryDroneRadiusEntities - 1;
            }
            if (MilitaryDronePlayerGap < MilitaryDroneRadiusEntities)
                ScLog.Warn("config MilitaryDronePlayerGap=" + MilitaryDronePlayerGap + " is less than the blast's reach (MilitaryDroneRadiusEntities=" + MilitaryDroneRadiusEntities
                           + "): a drone strike can hurt the players near its spot, the caller too - kept as set");
            ParseFloat(p, "MilitaryDroneRadiusBlocks", ref MilitaryDroneRadiusBlocks, 0f, 15f);
            ParseFloat(p, "MilitaryDroneFlightSeconds", ref MilitaryDroneFlightSeconds, 0f, 120f);
            ParseInt(p, "MilitaryDroneParticle", ref MilitaryDroneParticle, 1, 99);
            ParseFloat(p, "MilitaryDroneBlastScale", ref MilitaryDroneBlastScale, 0f, ScDroneBlast.MaxScale);    // round MIL5a
        }

        /// <summary>
        /// Round MIL3: exactly as many whole numbers as the list has ("200,300,450": one per tier), each within min..max. Anything
        /// else keeps the list as it was, with a warning.
        /// </summary>
        private static void ParseMilitaryList(string key, string s, int min, int max, ref int[] list)
        {
            string[] parts = s.Split(',');
            var b = new int[list.Length];
            bool ok = parts.Length == list.Length;
            for (int i = 0; ok && i < parts.Length; i++)
                ok = int.TryParse(parts[i].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out b[i]) && b[i] >= min && b[i] <= max;
            if (!ok) { ScLog.Warn("config " + key + " '" + s + "' needs " + list.Length + " whole numbers within " + min + ".." + max + " (\"" + ListText(list) + "\") - kept"); return; }
            list = b;
        }

        /// <summary>Round MIL3: a comma-separated list of names into a set (empty: none), trimmed.</summary>
        private static void ParseNameSet(string s, HashSet<string> set)
        {
            set.Clear();
            foreach (string part in (s ?? "").Split(','))
            {
                string n = part.Trim();
                if (n.Length > 0) set.Add(n);
            }
        }

        /// <summary>Round MIL3: a list as the setting writes it ("200,300,450").</summary>
        internal static string ListText(int[] list)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; list != null && i < list.Length; i++) sb.Append(i > 0 ? "," : "").Append(list[i].ToString(CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        /// <summary>Round MIL3: the weapon and vehicle drops' settings in one line (the startup log, sc mil vehicles).</summary>
        internal static string MilitaryDropsLine()
        {
            return "weapons=" + ListText(MilitaryCostWeapons) + " at levels " + ListText(MilitaryLevelWeapons) + " every " + MilitaryClockWeapons + "d ammo="
                   + MilitaryWeaponMagazines + " mags, at least " + MilitaryWeaponRoundsMin + " vehicles=" + ListText(MilitaryCostVehicles) + " at levels "
                   + ListText(MilitaryLevelVehicles) + " every " + MilitaryClockVehicles + "d defaultTier=" + MilitaryVehicleDefaultTier + " exclude="
                   + (MilitaryVehicleExclude.Count > 0 ? string.Join(",", new List<string>(MilitaryVehicleExclude).ToArray()) : "none") + " excludeMods="
                   + (MilitaryVehicleExcludeMods.Count > 0 ? string.Join(",", new List<string>(MilitaryVehicleExcludeMods).ToArray()) : "none")
                   + " lineup=" + MilitaryVehicleLineup + " per tier, new every " + MilitaryVehicleRotationDays + "d";     // round VS1
        }

        /// <summary>
        /// Round MIL2: "100,300,500" - rising whole numbers within 1..100000, 1 to 20 of them (each starts the next level). Anything
        /// else keeps the levels as they were, with a warning.
        /// </summary>
        private static void ParseMilitaryLevels(string s)
        {
            string[] parts = s.Split(',');
            var b = new int[parts.Length];
            bool ok = parts.Length >= 1 && parts.Length <= 20;
            for (int i = 0; ok && i < parts.Length; i++)
                ok = int.TryParse(parts[i].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out b[i]) && b[i] >= 1 && b[i] <= 100000 && (i == 0 || b[i] > b[i - 1]);
            if (!ok) { ScLog.Warn("config MilitaryLevels '" + s + "' needs 1-20 rising whole numbers within 1..100000 (\"100,300,500\") - kept"); return; }
            MilitaryLevels = b;
        }

        /// <summary>The levels as the setting writes them ("100,300,500").</summary>
        internal static string LevelsText()
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < MilitaryLevels.Length; i++) sb.Append(i > 0 ? "," : "").Append(MilitaryLevels[i].ToString(CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        /// <summary>Round MIL2: "20-30,30-40,40-50,50-60" - a "low-high" range (or one number) per level, within 1..1000. Anything else keeps them, with a warning.</summary>
        private static void ParseMilitaryKillTargets(string s)
        {
            string[] parts = s.Split(',');
            var lo = new int[parts.Length];
            var hi = new int[parts.Length];
            bool ok = parts.Length >= 1 && parts.Length <= 21;
            for (int i = 0; ok && i < parts.Length; i++)
            {
                string[] r = parts[i].Split('-');
                ok = r.Length >= 1 && r.Length <= 2 && int.TryParse(r[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out lo[i])
                     && int.TryParse(r[r.Length - 1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out hi[i]) && lo[i] >= 1 && hi[i] <= 1000 && lo[i] <= hi[i];
            }
            if (!ok) { ScLog.Warn("config MilitaryKillTargets '" + s + "' needs a \"low-high\" range per level within 1..1000 (\"20-30,30-40,40-50,50-60\") - kept"); return; }
            MilitaryKillLow = lo;
            MilitaryKillHigh = hi;
        }

        /// <summary>
        /// Round MIL2: "pine_forest:0,burnt_forest:25,desert:40,snow:70,wasteland:120" - a biome's name (biomes.xml) and the game stage
        /// it is offered from, 1 to 20 pairs. Anything else keeps them, with a warning.
        /// </summary>
        private static void ParseMilitaryBiomes(string s)
        {
            string[] parts = s.Split(',');
            var names = new string[parts.Length];
            var gs = new int[parts.Length];
            bool ok = parts.Length >= 1 && parts.Length <= 20;
            for (int i = 0; ok && i < parts.Length; i++)
            {
                string[] f = parts[i].Split(':');
                ok = f.Length == 2 && f[0].Trim().Length > 0 && int.TryParse(f[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out gs[i]) && gs[i] >= 0 && gs[i] <= 10000;
                if (ok) names[i] = f[0].Trim();
            }
            if (!ok) { ScLog.Warn("config MilitarySpecialBiomeGS '" + s + "' needs biome:gamestage pairs (\"pine_forest:0,desert:40\") - kept"); return; }
            MilitarySpecialBiomes = names;
            MilitarySpecialBiomeStages = gs;
        }

        /// <summary>Round MIL2: "0,60,120,200,300" - five rising game stages (base, feral, radiated, charged, infernal). Anything else keeps them, with a warning.</summary>
        private static void ParseMilitaryTiers(string s)
        {
            string[] parts = s.Split(',');
            var t = new int[5];
            bool ok = parts.Length == 5;
            for (int i = 0; ok && i < 5; i++)
                ok = int.TryParse(parts[i].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out t[i]) && t[i] >= 0 && t[i] <= 10000 && (i == 0 || t[i] >= t[i - 1]);
            if (!ok) { ScLog.Warn("config MilitarySpecialTierGS '" + s + "' needs five rising game stages (\"0,60,120,200,300\") - kept"); return; }
            for (int i = 0; i < 5; i++) MilitarySpecialTierGS[i] = t[i];
        }

        /// <summary>"low,high" (a single number is both) within min..max, low at most high. Anything else keeps both, with a warning.</summary>
        private static void ParseMilitaryPair(string key, string s, int min, int max, ref int lo, ref int hi)
        {
            string[] parts = s.Split(',');
            int a, b;
            if (parts.Length < 1 || parts.Length > 2 || !int.TryParse(parts[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out a)
                || !int.TryParse(parts[parts.Length - 1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out b) || a < min || b > max || a > b)
            {
                ScLog.Warn("config " + key + " '" + s + "' needs \"low,high\" within " + min + ".." + max + " - kept");
                return;
            }
            lo = a;
            hi = b;
        }

        internal static string MilitaryLine()
        {
            return (Military ? "on" : "OFF") + " repStart=" + MilitaryRepStart + " levels=" + LevelsText()
                   + " passive=+" + MilitaryGainInfestation + " infestation, +" + MilitaryGainRaiders + " raiders, +" + MilitaryGainSiege + " siege, +"
                   + MilitaryGainBaseHeld + " base held (at most +" + MilitaryPassiveCap + " a day) freeze=" + MilitaryFreezeDays + "d"
                   + " standard=" + MilitarySoonerDays + "/" + MilitarySoonerDaysHonored + "d sooner supplies=" + MilitaryCostSupplies + "/"
                   + MilitaryCostSuppliesValuable + "/" + MilitaryCostSuppliesLuxury + " every " + MilitaryClockSupplies + "d lands="
                   + MilitaryDropMinutesMin + "-" + MilitaryDropMinutesMax + "min followSandboxOff=" + MilitaryDropsFollowSandboxOff
                   + " voice=" + (MilitaryVoice ? "on" : "off")                                        // round MILv
                   + " contracts=" + (MilitaryContracts ? MilitaryContractsPerDay + "/day" : "OFF") + " rep=+" + MilitaryContractRep + " (high priority x"
                   + MilitaryHighPriorityMult.ToString("0.##", CultureInfo.InvariantCulture) + ") influence=+" + MilitaryContractInfluence + " fail=-"
                   + MilitaryContractFailRep + " abandon=-" + MilitaryContractAbandonRep + " kills=" + KillTargetsText() + " biomes=" + BiomesText()
                   + " tiers=" + MilitarySpecialTierGS[0] + "/" + MilitarySpecialTierGS[1] + "/" + MilitarySpecialTierGS[2] + "/" + MilitarySpecialTierGS[3]
                   + "/" + MilitarySpecialTierGS[4]                                                      // round MIL2
                   + " plane=" + (MilitaryDropPlane ? "on" : "off")                                    // round MIL1p
                   + " intro=" + (MilitaryIntro ? "on" : "OFF")                                        // round MILi (sc mil intro: the rest)
                   + " " + MilitaryDropsLine()                                                           // round MIL3
                   + " " + MilitarySupportLine();                                                        // round MIL4
        }

        /// <summary>Round MIL4: recon's and Overwatch's settings in one line (sc config, sc mil recon / overwatch); round MIL5: the drone strike's.</summary>
        internal static string MilitarySupportLine()
        {
            return "recon=" + MilitaryCostRecon + "/" + MilitaryClockRecon + "d/L" + MilitaryLevelRecon + " " + MilitaryReconMinutes + "min " + MilitaryReconRadius + "m"
                   + " overwatch=" + MilitaryCostOverwatch + "/" + MilitaryClockOverwatch + "d/L" + MilitaryLevelOverwatch + " " + MilitaryOverwatchHours + "h armor="
                   + (MilitaryOverwatchArmor.Length > 0 ? MilitaryOverwatchArmor : "(rolled)") + " gun=" + (MilitaryOverwatchGunTag.Length > 0 ? MilitaryOverwatchGunTag : "-")
                   + ">=T" + MilitaryOverwatchGunTier + " else " + MilitaryOverwatchGun + " melee>=T" + MilitaryOverwatchMeleeTier + " ammo=" + MilitaryOverwatchAmmo + (MilitaryOverwatchInfiniteAmmo ? " (kept up)" : "")
                   + " down=" + MilitaryOverwatchDownMinutes + "min lost=-" + MilitaryOverwatchLostRep
                   + " women=" + MilitaryOverwatchFemaleChance.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)   // round MILVO
                   + " soldierArmor=" + (MilitarySoldierArmor.Length > 0 ? MilitarySoldierArmor : "(rolled)")
                   + " drone=" + MilitaryCostDrone + "/" + MilitaryClockDrone + "d/L" + MilitaryLevelDrone + " " + MilitaryDroneRange + "m gap=" + MilitaryDronePlayerGap + "m damage="   // round MIL5
                   + MilitaryDroneEntityDamage + "/" + MilitaryDroneRadiusFull + "-" + MilitaryDroneRadiusEntities + "m blocks=" + MilitaryDroneBlockDamagePercent.ToString("0.##", CultureInfo.InvariantCulture) + "%/"
                   + MilitaryDroneRadiusBlocks.ToString("0.##", CultureInfo.InvariantCulture) + "m flight=" + MilitaryDroneFlightSeconds.ToString("0.##", CultureInfo.InvariantCulture)
                   + "s particle=" + MilitaryDroneParticle + " look=x" + MilitaryDroneBlastScale.ToString("0.##", CultureInfo.InvariantCulture)
                   + " " + MilitaryPatrolLine();                                                         // round MIL6
        }

        /// <summary>Round MIL6: the soldiers' and patrols' settings in one line (sc config, sc mil patrol).</summary>
        internal static string MilitaryPatrolLine()
        {
            return "soldiers=" + MilitarySoldierStars + "+ stars ghillie=" + MilitarySoldierGhillieChance.ToString("0.##", CultureInfo.InvariantCulture) + " women="
                   + MilitarySoldierFemaleChance.ToString("0.##", CultureInfo.InvariantCulture) + " guns=" + (MilitarySoldierGunTags.Length > 0 ? MilitarySoldierGunTags : "-")
                   + ">=T" + MilitarySoldierGunTier + " and " + (MilitarySoldierGuns.Length > 0 ? MilitarySoldierGuns : "-") + " not " + (MilitarySoldierGunExclude.Length > 0 ? MilitarySoldierGunExclude : "-")
                   + " melee=" + (MilitarySoldierMeleeTags.Length > 0 ? MilitarySoldierMeleeTags : "-") + ">=T" + MilitarySoldierMeleeTier + " ammo=" + MilitarySoldierAmmo
                   + (MilitarySoldierInfiniteAmmo ? " (kept up)" : "") + " drops=" + MilitarySoldierDropAmmo + "+" + MilitarySoldierDropBandages
                   + " patrols=" + (MilitaryPatrols ? MilitaryPatrolDailyChance.ToString("0.##", CultureInfo.InvariantCulture) + "/day up to " + MilitaryPatrolMax + ", " + MilitaryPatrolSizeMin + "-" + MilitaryPatrolSizeMax : "OFF")
                   + " help=" + MilitaryPatrolHelpRange + "m killed=-" + MilitaryPatrolKillRep + " supplies=L" + MilitaryLevelPatrolSupplies + " " + MilitaryPatrolSuppliesAmmo + "/" + MilitaryPatrolSuppliesBandages
                   + " seen=" + MilitaryPatrolSeenRange + "m walk=L" + MilitaryLevelPatrolWalk + " " + MilitaryPatrolWalkHours + "h/" + MilitaryClockPatrolWalk + "d lost=-" + MilitaryPatrolLostRep;
        }

        /// <summary>Round MILi: the intro's settings in one line (sc mil intro).</summary>
        internal static string MilitaryIntroLine()
        {
            return (MilitaryIntro ? "on" : "OFF") + " zombies=" + MilitaryIntroZombies + " (" + MilitaryIntroZombiesAlive + " alive) range=" + MilitaryIntroMin
                   + "-" + MilitaryIntroMax + "m delay=" + MilitaryIntroDelayDays + "d+" + MilitaryIntroDelayHoursMin + "-" + MilitaryIntroDelayHoursMax + "h morning=" + MilitaryIntroMorningHour
                   + ":00 gun=" + MilitaryIntroGun + " armor=" + (MilitaryIntroArmor.Length > 0 ? MilitaryIntroArmor : "(rolled)") + " ammo=" + MilitaryIntroAmmo
                   + " leave=" + MilitaryIntroLeaveHours + "h follow=" + MilitaryIntroFollowRange + "m";
        }

        /// <summary>Round MIL6b: the downed pilot's settings in one line (sc mil).</summary>
        internal static string MilitaryPilotLine()
        {
            return (MilitaryPilot ? "on, " + (100f * MilitaryPilotChance).ToString("0.#", CultureInfo.InvariantCulture) + "% of the boards" : "OFF") + ", " + MilitaryPilotMin + "-" + MilitaryPilotMax + " m, +" + MilitaryPilotRep
                   + " reputation, " + MilitaryPilotZombies + " zombies (" + MilitaryPilotZombiesAlive + " alive) within " + MilitaryPilotFightRange + " m, health " + MilitaryPilotHealth + "%, gun " + MilitaryPilotGun
                   + ", holds " + MilitaryPilotHoldHours + " h, leaves " + MilitaryPilotLeaveHour + ":00, wreck " + MilitaryPilotWreckDays + " d";
        }

        /// <summary>Round MIL2: the kill targets as the setting writes them.</summary>
        internal static string KillTargetsText()
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < MilitaryKillLow.Length; i++)
                sb.Append(i > 0 ? "," : "").Append(MilitaryKillLow[i]).Append(MilitaryKillLow[i] == MilitaryKillHigh[i] ? "" : "-" + MilitaryKillHigh[i]);
            return sb.ToString();
        }

        /// <summary>Round MIL2: the hunt's biomes as the setting writes them.</summary>
        internal static string BiomesText()
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < MilitarySpecialBiomes.Length; i++) sb.Append(i > 0 ? "," : "").Append(MilitarySpecialBiomes[i]).Append(':').Append(MilitarySpecialBiomeStages[i]);
            return sb.ToString();
        }
    }
}
