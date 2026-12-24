using System;
using System.Collections.Generic;

namespace SurvivorCommunity
{
    public enum MemberStatus
    {
        /// <summary>Stationed at their post inside the home zone (Guard order, no leader).</summary>
        Resident,
        /// <summary>Hired to the player through SCore (Leader set, Follow order).</summary>
        Following,
        /// <summary>Following until the player brings them inside the home zone, then stationed.</summary>
        PendingStation,
        /// <summary>On a supply run. RunLeg None: hidden at home, resolved at the day rollover (legacy). Otherwise a
        /// physical run: walking to a POI and back (ScRunners), in the world near the player, a snapshot further out.</summary>
        OnRun,
        /// <summary>Posted to an outpost (ScGarrison): hidden and parked at home like a runner, OutpostId says where.</summary>
        Garrison,
        /// <summary>
        /// E12 (ScEncJoin): one of a whole enclave that joined, making their own way to the base - no body until they turn
        /// up at home (ArriveAt), keyed by ScEncJoin.Key meanwhile. A member all the same (they eat, need a bed, count for
        /// morale and the roster), but no orders, runs, postings or watches, and never missing. Saved as Resident with
        /// arrive= (an older build has a resident with no body: missing, and "Call back" brings them).
        /// </summary>
        Arriving,
        /// <summary>
        /// Round op1 (2026-11-19, ScGarrison): on the road to or from an outpost, on the runner legs (ScRunners) - Outbound to
        /// OutpostId, Inbound / Back home from it. A safe journey: no dice, no distress, no radio talk. Embodied (Snap set: the
        /// walker or their snapshot, IsPhysical) or parked (Snap null: the body waits hidden at home while the legs run on the
        /// clock). Holds a post at the outpost on the way out (the cap counts them) but adds nothing until they arrive. No
        /// runs, postings, watches or following meanwhile. Saved as Resident with transit= (an older build: a resident with
        /// no body - missing, "Call back" - or, parked, simply home).
        /// </summary>
        Transit
    }

    /// <summary>Where a physical runner is in the trip (None = the legacy hidden-at-home run).</summary>
    public enum RunLeg
    {
        None = 0,
        Outbound = 1,
        AtSite = 2,
        Inbound = 3,
        Back = 4
    }

    /// <summary>
    /// Round RD2: where a supply run's lent car is (ScRunCars). Saved as its number (runcar=), so never renumber one.
    /// </summary>
    public enum RunCarPhase
    {
        /// <summary>No car with her (she walks), or (with RunCar still set) the car's check-in at home waits for the vehicle save.</summary>
        None = 0,
        /// <summary>She walks to the car (at home to set off, at the site to come home); it is in the world.</summary>
        ToCar = 1,
        /// <summary>She drives it (0-XNPCCore's trip, her Driver role held).</summary>
        Driving = 2,
        /// <summary>It stands by the site while she searches it.</summary>
        Parked = 3,
        /// <summary>Checked out: no car in the world - RunCarSnap is the car, and it goes where her virtual walk goes.</summary>
        Out = 4,
        /// <summary>Put back into the world beside her re-created body (VehicleManager's list); it is not there yet.</summary>
        Placing = 5
    }

    public enum Skill
    {
        Cardio = 0,
        Wits = 1,
        Fighting = 2,
        Shooting = 3
    }

    /// <summary>
    /// A survivor's one life skill. APPEND ONLY: the profile cvar %sc_pf_spec and the body cvar sc_spec hold the number, and
    /// ScCraftMath.SpecialtyNames follows the first six by position. The registry saves the name (spec=Medicine:1:0), so an
    /// older build reading a name it does not know keeps None (round m1t's seven came after Craftsmanship).
    /// </summary>
    public enum Specialty
    {
        None = 0,
        Medicine,
        Cooking,
        Mechanics,
        Gardening,
        Chemistry,
        Craftsmanship,
        // ---- round m1t (T2, 2026-11-17): seven more life skills (ScLifeSkills) ----
        Construction,
        Logistics,
        Bartering,
        Recon,
        Fitness,
        FirearmsInstructor,
        Entertainment
    }

    /// <summary>
    /// The stockpile's resources. APPEND ONLY: the registry keeps per-outpost arrays by position (carry, pending, last,
    /// stash), so a value is never renumbered. Water and Luxury came in round wl (2026-10-10); a save from before simply
    /// has none of them.
    /// </summary>
    public enum Resource
    {
        Food = 0,
        Meds = 1,
        Ammo = 2,
        Materials = 3,
        Fuel = 4,
        /// <summary>Drinks that hydrate (not alcohol). Members drink MemberWaterPerDay a day; wells, dew collectors and water outposts make it.</summary>
        Water = 5,
        /// <summary>Alcohol (LuxuryItems). Never used up by the day: spent on the community window's Activities.</summary>
        Luxury = 6
    }

    /// <summary>
    /// A bundle item's size (round wl). Legacy = the old one-size bundle. The values were the units each size held before
    /// round BS1 made the units a setting per resource (BundleUnits&lt;Resource&gt;; round DF1: default 3, 5, 7, Luxury 2, 3,
    /// 4), so the units of a bundle are ScConfig.BundleUnits(resource, size) - never (int)size (the old bundle follows the
    /// Small one). 1, 2, 3 is now only what the texts say (ScConfig.TextBundleUnits).
    /// </summary>
    public enum BundleSize
    {
        Legacy = 0,
        Small = 1,
        Medium = 2,
        Large = 3
    }

    public enum FavourKind
    {
        None = 0,
        Poi = 1,
        Supplies = 2,
        // 3 is ScVisit.FavourMarkVisit's sc_favour value (no favor rolled yet), never a kind
        /// <summary>Round FV3 (D32): a T2 or T3 survivor's skill ask - the items of Prospect.SkillItems (ScFavorRoll).</summary>
        Skill = 4,
        /// <summary>Round FV4 (3D): her keepsake in a building near where you met her (ScFavorKeepsake).</summary>
        Keepsake = 5,
        /// <summary>Round FV6 (3G): find her partner in a building near where you met her and bring them home
        /// (ScFavorPartner).</summary>
        Partner = 6,
        // The numbers are what saves and the talk facts carry, not KindNames' order (raiders comes before partner
        // there): rounds FV4, FV5 and FV6 were numbered on separate branches
        /// <summary>
        /// Round FV5 (D35): Raider trouble - destroy the raider crew holed up at PoiPos (ScFavorRaiders;
        /// Prospect.RaidBand once taken on). An older build reads favour=raiders as no favor and rolls her another.
        /// </summary>
        Raiders = 7,
        /// <summary>Round FV4 (3E): her debt to an enclave, paid at its leader (ScFavorDebt).</summary>
        Debt = 8
    }

    public sealed class SkillState
    {
        public int Level = 1;
        public int Xp;
    }

    /// <summary>One community member. The registry file is the source of truth; NPC cvars mirror it.</summary>
    public sealed class Member : IScCommunityRecord      // round MP6 (core): a member belongs to one community
    {
        public const int SkillCount = 4;
        public const int MaxStars = 7;
        /// <summary>Round EV1: the story they came with (a sc_story's name, "" none): their remarks (ScEventStories).</summary>
        public string Story = "";

        public int Id;
        /// <summary>
        /// Round MP6 (core): the community whose roster holds her (stamped by ScRecordTable when she is put in; cid= in the save).
        /// Meaningless for an enclave or band person's Member (never in a roster).
        /// </summary>
        public int CommunityId { get; set; }
        public string Class = "";
        public string Name = "";
        /// <summary>Entity.WorldTimeBorn - a second identity key, so a reused entity id is never mistaken for the member.</summary>
        public ulong Born;
        public MemberStatus Status = MemberStatus.Resident;
        public Vector3i Post;
        public int JoinDay;
        public readonly SkillState[] Skills = { new SkillState(), new SkillState(), new SkillState(), new SkillState() };
        public Specialty Specialty = Specialty.None;
        public int SpecLevel = 1;
        public int SpecXp;
        public readonly List<string> Traits = new List<string>();
        /// <summary>
        /// Round H1 (hidden traits, ScHidden): the hidden traits of hers (TraitDef.Hidden, in Traits like any other) the community
        /// knows. A hidden trait not listed here is concealed: no card, window, bio, buff, profile cvar or client snapshot shows it
        /// (ScTraits.Conceals). Saved as revealed= (a key older builds ignore - they show every trait openly).
        /// </summary>
        public readonly List<string> Revealed = new List<string>();
        public int Mood = 50;
        /// <summary>
        /// Injured until treated (ScStockpile's Meds at the rollover, ScMedic, the Infirmary). Round FB2: every place that marks a
        /// member injured calls ScFacilityBonus.DodgeInjury(m, why) first and leaves this as it was when it returns true (the
        /// Gym's level-2 bonus) - the six today: ScRuns (a bad supply run), ScRunners (home hurt, hurt on the way home, a
        /// distress call that timed out), ScDefence (hurt while the base was defended without the player, before any Meds),
        /// ScOutpostRisk (an overrun garrison). A future injury source must call it too. Not sources: the save's load and the sc
        /// console's toggle.
        /// </summary>
        public bool Injured;
        /// <summary>
        /// Round md1 (ScMedic.Restock): the world time of her last medical restock from the stockpile, 0 = never. At home she is
        /// restocked at most once per MedsResupplyCooldownHours from it; a restock before a run ignores it and sets it. Saved as
        /// meds= beside injured= (a key older builds ignore; a save without it loads as never).
        /// </summary>
        public ulong MedsAt;
        /// <summary>
        /// Round U4 (decision D7, ScBond): her Bond with the community - a term of her mood fed by 0-XNPCCore's relationship events
        /// (a gift, a revive, a blood moon survived together, going down, an enemy on her killed by you), within +-BondCap, fading
        /// BondDecayPerDay toward 0 at every rollover. Saved as bond= when not 0 (a key older builds ignore; a save without it
        /// loads as 0).
        /// </summary>
        public int Bond;
        /// <summary>
        /// The Fable review of U4 (finding 2): the in-game day of her last kill Bond and how many kills gave her Bond that day
        /// (at most BondKillPerDay). Saved as bondkills=day:count while the count is not 0 (a key older builds ignore).
        /// </summary>
        public int BondKillDay = -1, BondKills;
        public bool Ranged;
        /// <summary>Resource being fetched while OnRun; meaningless otherwise.</summary>
        public Resource RunKind = Resource.Food;
        public int RunEndDay = -1;
        /// <summary>Days since the entity was last seen by the ticker (0 = seen this session).</summary>
        public int MissingDays;
        /// <summary>Set by the ticker when the entity must be re-hidden or un-hidden the next time it is loaded.</summary>
        public bool PendingUnhide;
        /// <summary>Seconds spent following since the last Cardio XP tick (session only).</summary>
        public int FollowSeconds;
        /// <summary>
        /// Session only: the SCore order a Following / PendingStation member holds, as the ticker last read it. A voice
        /// or order-wheel order (Stay, Guard, Wander, a route, Loot) is a member STATE (ScOrders, decision D6): the
        /// member is still following, holding where they were told. For the window, the console and the log only.
        /// </summary>
        public EntityUtilities.Orders HeldOrder = EntityUtilities.Orders.Follow;
        /// <summary>
        /// Session only: Time.unscaledTime when the community itself last gave this member the Follow order (join, the
        /// Follow verb, a re-link), 0 once the NPC has been seen on Follow. Until then a leftover Guard - the favour wait,
        /// the resident's station - is SC's own and repaired; after it, any held order is the player's (ScTicker).
        /// </summary>
        public float FollowIssued;
        /// <summary>
        /// Round MP0: the platform id of the player this member follows (ScPlayers.IdOf), kept fresh by ScTicker.Relink from the
        /// live leader link while it holds, so a link lost across a relog is restored to THAT player - never to whoever happens
        /// to host. "" = unknown (a save from before MP0: the host's own player re-links them, as before).
        /// </summary>
        public string LeaderId = "";
        /// <summary>Radio distress on this run: pinned at a POI, rescued by the player or not (see ScRadio).</summary>
        public bool RunDistress;
        public Vector3i RunPoi;
        public string RunPoiName = "";
        public Vector3i RunSpawn;
        public bool RunSafe;
        /// <summary>Session only: the rescue event on the ground.</summary>
        public bool EventSpawned;
        public int StandInId = -1;
        public readonly List<int> EventZombies = new List<int>();
        /// <summary>Stuck watchdog (session only): last position, seconds without progress, seconds far from the post.</summary>
        public UnityEngine.Vector3 LastPos;
        public int StillSeconds;
        public int AwaySeconds;
        /// <summary>
        /// The M11 fix 2's stuck bookkeeping (session only, STUCK_DIAG): the body's ticksExisted at the last sample (a
        /// paused or frozen world does not tick, and is not watched), ticksExisted when the current count began, and per
        /// signal the seconds it held while StillSeconds counted - a path request pending in the path finder, a path, the
        /// move helper aiming more than 1.5 m off, its BlockedTime over 1.5 s, SCore's IsStuck - for the log line.
        /// </summary>
        public int LastTicks, StuckTicks0;
        public int SigPlan, SigPath, SigMover, SigBlocked, SigIsStuck;
        /// <summary>Real times of the recent moves back to the post (three within three minutes get a new post instead).</summary>
        public readonly List<float> UnstickTimes = new List<float>();
        /// <summary>Posts this member was moved off this session: ChoosePost never gives them back. Warned: posts already warned about.</summary>
        public readonly HashSet<Vector3i> BadPosts = new HashSet<Vector3i>();
        public readonly HashSet<Vector3i> WarnedPosts = new HashSet<Vector3i>();
        /// <summary>With no better post to give, the stuck limit is StuckSeconds shifted left by this (doubling, at most 32x); 0 after ten quiet minutes.</summary>
        public int StuckShift;
        /// <summary>Real time of the last stuck verdict (the back-off's ten quiet minutes count from it).</summary>
        public float LastStuckAt;
        /// <summary>The post was checked against GoodPost once its chunk was loaded this session (ScCommunity.CheckPostOnce).</summary>
        public bool PostChecked;
        /// <summary>Face, hair and worn armor when the survivor wears the player's body (null for pack NPCs).</summary>
        public Look Look;
        /// <summary>
        /// The two weapons a 0-XNPCCore survivor carries (ScLoadout: vanilla item names), so that every body the community
        /// re-creates for them (ScSpawn) carries the same pair. Null for a member who joined without one.
        /// </summary>
        public Loadout Loadout;
#if SC_V34
        /// <summary>
        /// Round n12: the exact items she was handed, by ScHanded slot (ranged, melee, head, chest, hands, feet) - the weapon of
        /// each half of her pair and each armor piece as the player gave it (quality, wear, mods), kept so every copy carries it
        /// and taking it back returns exactly it. Null = nothing handed (every slot rolled). Saved as handed= lines (ScHanded).
        /// </summary>
        public ItemValue[] Handed;
        /// <summary>
        /// Round wq1: the quality her weapons really had, by item name - each pair weapon and the weapon in her hand when she
        /// joined (ScLoadout.RecordQualities, from ScCommunity.Admit), then every weapon she is handed for her pair (ScHanded.Put).
        /// ScLoadout.StableQuality gives every copy SCore rebuilds that quality instead of the seeded one. Null = none recorded (a
        /// member from before wq1, or one who joined with no body): the seeded quality, as before. Saved as wq=name:q,name:q.
        /// </summary>
        public Dictionary<string, int> WeaponQuality;
        /// <summary>
        /// Round FX10 (review N1, N2): her weapons' quality seed (ScLoadout.QualityWho): what her body showed when she joined -
        /// a stranger's entity id, an enclave or band person's EnclaveWho or BandWho (ScCommunity.Admit, the enclave and band
        /// joins) - or, for a member from before FX10, her id the first time a body is made for her under a new one
        /// (ScLoadout.KeepSeed). It never changes after, so her attachments survive every re-key. Null = not set (her body's
        /// id, as before). Saved as qseed=N; never to a client (the host fills the copies).
        /// </summary>
        public int? QualitySeed;
        /// <summary>
        /// Round IN3 (decision 14, the Influence plan's section 3c): her gear entitlement - per ScHanded slot (ranged, melee, head, chest,
        /// hands, feet) the score of what she joined with (ScInfluenceGear.RecordOnJoin: Admit, JoinArriving, the band join), lowered only
        /// when a player pays to leave her with less. Taking her below it costs Influence. Null = not recorded yet (a member from before
        /// IN3, or one who joined with no body): filled from her current gear that no player handed her, the first time it is needed.
        /// Saved as own=slot:score:item:quality,... (own=none: recorded, nothing); never to a client.
        /// </summary>
        public ScInfluenceGear.Own[] Own;
        /// <summary>
        /// Round n12 review: handed items with no slot of their own - one whose slot was filled again while its item was
        /// missing from the game (a mod uninstalled for a session) - waiting to be put into her pack the next time her body is
        /// loaded (ScHanded.KeepCopies). Saved as handed=spare|... lines. Null = none.
        /// </summary>
        public List<ItemValue> HandedSpare;
        /// <summary>
        /// Round n12 review: handed= lines whose item does not exist in this game (a mod uninstalled): kept verbatim and written
        /// back unchanged, so the item is there again once the mod is. Never acted on meanwhile. Null = none.
        /// </summary>
        public List<string> HandedRaw;
        /// <summary>
        /// Round n12 review: per look slot (Head, Chest, Hands, Feet), the piece she wears there because 0-XNPCCore's Wardrobe
        /// picked it from her pack (ScWardrobe.Honor) - a copy whose real item stays in her pack. Kept in the record, so it
        /// outlives ScWardrobe's in-memory snapshot (a restart, a re-created body): the member inventory panel never makes a
        /// second real item of it. In force only while her look still wears that piece; cleared by the panel, sc gear and the
        /// Wardrobe's "back to my own". Saved as wardrobe= (four names). Null = none.
        /// </summary>
        public string[] WardrobeWorn;
        /// <summary>
        /// Round U1: the ammo type the player chose for her gun in the member inventory panel (ScAmmoChoice): the gun it was
        /// chosen for and the ammo item, both item names. In force only while her pair's gun is that gun. Saved as
        /// ammopick=gun|ammo (a key older builds ignore). Null = no choice (the gun's own default).
        /// </summary>
        public string AmmoGun, AmmoPick;
        /// <summary>
        /// Round H1 (hidden traits, ScHidden): her timed mood terms (an Alcoholic's withdrawal; H2: an outburst), each until the
        /// rollover into its day. Saved as moodmods= (a key older builds ignore). A concealed trait's terms never go to a client.
        /// </summary>
        public readonly List<MoodMod> MoodMods = new List<MoodMod>();
        /// <summary>Round H1: the day she last drank (an Alcoholic, drinkevery=), -1 = her clock not started. Saved in hstate=.</summary>
        public int DrankDay = -1;
        /// <summary>Round H1: her thefts so far (a Kleptomaniac, stealreveal=). Saved in hstate=.</summary>
        public int Thefts;
        /// <summary>Round H1: the items (names) she took into her pack, newest last, at most ScHidden.StolenKeep (the inventory reveal). Saved in hstate=.</summary>
        public readonly List<string> Stolen = new List<string>();
        /// <summary>
        /// Round H2 (the review): the hidden traits whose skill= stars she was given - at their reveal, once (Crack Shot), so a conceal
        /// and a second reveal never add them twice. Saved in hstate=.
        /// </summary>
        public readonly List<string> HiddenSkills = new List<string>();
        // ---- round FA2a (the Infirmary and latrine sickness: ScSickness, ScInfirmary) ----
        /// <summary>
        /// Round FA2a: the days she stays sick (latrine sickness, ScSickness; 0 = well), counted down at each rollover. Saved as
        /// sick=N (clients get it: "Sick (2 days)"); an older build ignores the key and she is well there.
        /// </summary>
        public int Sick;
        /// <summary>
        /// Round FA2a: Dry out (ScInfirmary) - the days she has spent drying out in the Infirmary, -1 = not drying out. Saved as
        /// dryout=N while she is (clients get it); an older build ignores the key and she stops.
        /// </summary>
        public int DryOut = -1;
        /// <summary>
        /// Round AS1: her training (ScTraining) - a gym session or a range assignment while one runs (ScTraining.Busy), and the
        /// day's count of sessions after (the daily cap). Saved as train=... (clients get it: the tab and her card show it); an
        /// older build ignores the key and she is free (her range credit then stays spent).
        /// </summary>
        public ScTraining.Session Train;
        /// <summary>
        /// Round SA1: the safe area order (ScSafeArea) - she stays in the safe area until All clear. Saved as safe=1 while it
        /// holds (clients get it: her status and the Members tab's count); an older build ignores the key and the order ends
        /// there.
        /// </summary>
        public bool SafeOrder;
#endif
        /// <summary>
        /// The rounds for their gun they carried when last seen (ScAmmo: ammo item name -> count, the inventory window plus
        /// a loaded magazine), so a body the community re-creates for them (a call-back, a stand-in, a runner's fresh body)
        /// starts with what they had, not with a new survivor's starting stack. Null = never recorded (the body then starts
        /// empty, and a resupply in the base or at an outpost arms it).
        /// </summary>
        public Dictionary<string, int> Ammo;
        /// <summary>
        /// Their Locked &amp; Loaded magazines for the gun when last seen (M11: NpcMagazines.Record's text, the one in the gun
        /// included; ScAmmo), recorded with Ammo and saved in the same ammo= value; a re-created body gets them back as
        /// magazines. Null = none (a gun without magazines, no L&amp;L, or a save from before M11).
        /// </summary>
        public string Mags;
        /// <summary>
        /// The outpost a Garrison member holds (-1 otherwise). Round op1: while Transit, the outpost they walk to (Outbound) or
        /// home from (Inbound, Back - for the window's text only).
        /// </summary>
        public int OutpostId = -1;
        /// <summary>
        /// Round op1 review (M1): where their body last stood while it was loaded (the relink notes it whenever it crosses into
        /// another chunk; zero = never seen by this build). A posting or recall made while their body is not loaded briefly
        /// loads the chunks around it (ScGarrison's fetch) to take it into a snapshot. Saved as bodyat=x,y,z (a key older
        /// builds ignore).
        /// </summary>
        public Vector3i BodyAt;
        /// <summary>
        /// Round RD2: a resident's body last seen leaving the world with its chunk here, outside the 3x3 chunks round her post
        /// (ScMissing: not missing until those chunks are loaded again); zero = none. Saved as unloadedat=x,y,z, server only (a key
        /// older builds ignore).
        /// </summary>
        public Vector3i UnloadedAt;
        /// <summary>
        /// Round RD2 (review B): the world time UnloadedAt was noted - ScMissing hides her for UnloadedGraceTicks (about two days)
        /// at most from it. Saved as unloadedtime= with it (server only).
        /// </summary>
        public ulong UnloadedTime;
        /// <summary>Physical supply run (ScRunners). Saved only while OnRun with a leg other than None.</summary>
        public RunLeg RunLeg = RunLeg.None;
        /// <summary>The destination POI (its boundingBoxPosition key) and its name.</summary>
        public Vector3i RunDest;
        public string RunDestName = "";
        /// <summary>Where they reached the site: the virtual position while there, the distress spot.</summary>
        public Vector3i RunSite;
        /// <summary>The current leg: a straight line from/to, timed in world ticks at RunWalkMps.</summary>
        public Vector3i LegFrom, LegTo;
        public ulong LegStart, LegEnd;
        /// <summary>No entity may represent the runner: the snapshot is the runner.</summary>
        public bool Offline;
        /// <summary>
        /// "1:&lt;bytes&gt;:&lt;base64url&gt;" - the runner's EntityCreationData. Round op1: also a posting traveler's (Transit) and an
        /// arrived staffer's whose body walked there (Garrison: ScRunners.HeldOffline - no world body, the snapshot is them);
        /// null for one whose body waits parked at home.
        /// </summary>
        public string Snap;
        /// <summary>What they found at the site, deposited at the gate.</summary>
        public int RunCarry;
        /// <summary>
        /// Round RD2 (ScRunCars): the lent car of this run - its stamp's guid (the crash dedupe key, ScVehicleLend), "" with none.
        /// Saved with the phase, where it stood at home and the prepaid fuel as runcar= (server only), whatever her status: a car is
        /// never dropped with a status.
        /// </summary>
        public string RunCar = "";
        public RunCarPhase RunCarPhase = RunCarPhase.None;
        /// <summary>
        /// Round RD2: the car's own EntityCreationData while SC holds it (checked out, or put back and waiting for the vehicle save) -
        /// ScRunners.PackZ's "2:" blob; "" while the car is in the world. Saved as carsnap= (server only).
        /// </summary>
        public string RunCarSnap = "";
        /// <summary>Round RD2: where the car stood when she took it, and its heading: where it goes back at the end.</summary>
        public UnityEngine.Vector3 RunCarHome;
        public float RunCarYaw;
        /// <summary>Round RD2: the vehicle fuel taken off the tank at the checkout for the drive on paper (refunded in part at the re-create).</summary>
        public float RunCarPrepaid;
        /// <summary>Round RD2: the straight-line meters still to drive at the checkout (the re-create settles the fuel for what was driven of it).</summary>
        public float RunCarPlanned;
        /// <summary>
        /// Round RD2b: she was at the wheel when the car went onto paper with her (a capture while Driving) - coming back into the
        /// world on her way out or home, she comes back already driving (ScRunCars.HoldMaterialize). The 7th part of runcar=.
        /// </summary>
        public bool RunCarDrove;
        /// <summary>
        /// Round RD2 (review 7): a fuel settlement still owed to a car put back without her (at home, or beside her before it
        /// appeared): its guid, the fuel prepaid and the meters of the plan driven on paper. Applied to the car the first time it
        /// is in the world (ScRunCars.ApplyFuelDue), whatever her link does meanwhile. Saved as carfuel= (server only).
        /// </summary>
        public string RunCarFuelGuid = "";
        public float RunCarFuelPrepaid, RunCarFuelDriven;
        /// <summary>The run's dice are still to be rolled (only ever while offline).</summary>
        public bool RollPending;
        /// <summary>
        /// Round r2 (ScRunners.TurnHomeHurt), while OnRun: she gave the job up badly hurt with no way to heal and is on her way
        /// home. The run never turns back to the site, and she comes home injured unless she was patched up on the way. Saved
        /// as runhurt=1 while OnRun and set (a key older builds ignore); cleared when the run ends.
        /// </summary>
        public bool RunHurt;
        /// <summary>
        /// Base defence D3 (ScWatch): the Watch post block this resident keeps watch on (Vector3i.zero = not on watch).
        /// While on watch, Post is the cell above it; WatchHome is the post to go back to. WatchStart: world time the
        /// shift began (it lasts WatchShiftHours). WatchPrepaid: packing points left of the ammo the shift paid for at its
        /// start (ScAmmo spends them before the stockpile). Saved as watch=, a key older builds ignore.
        /// </summary>
        public Vector3i WatchPost;
        public Vector3i WatchHome;
        public ulong WatchStart;
        public int WatchPrepaid;
        /// <summary>No new shift before this world time: the rest after a full shift (saved as watchrest=).</summary>
        public ulong WatchRestUntil;
        /// <summary>
        /// E12, while Arriving (ScEncJoin): the world time they may turn up at home from, the enclave they came from (its id
        /// and the centre of its building - the side of the base they come in on) and its name. Saved as
        /// arrive=at:enclave:x,y,z:name, a key older builds ignore.
        /// </summary>
        public ulong ArriveAt;
        public int ArriveEnclave;
        public Vector3i ArriveFrom;
        public string ArriveName = "";
#if SC_V34
        /// <summary>
        /// C1 (ScCraft): her 0-XNPCCore crafting roles as a mask (1 cook, 2 blacksmith, 4 chemist, 8 crafter; -1 = never stamped),
        /// the specialty they were set for (a change re-applies its defaults), and the specialty XP her crafts earned that is not a
        /// whole point yet. Saved as craftroles=mask:Specialty and craftxp=, keys older builds ignore.
        /// </summary>
        public int CraftRoles = -1;
        public Specialty CraftRolesFor = Specialty.None;
        public float CraftXpCarry;
        /// <summary>
        /// R2 (ScHandheld, ScRadioTalk), while OnRun: the runner carries a handheld radio - snapshot when the run starts and
        /// whenever their body is seen, so it is known while the body is unloaded - and the moments of this run already said on
        /// it (RadioTalk bits, each said at most once). Saved as runradio=1 and runtalk=N, each written when set (keys older
        /// builds ignore); cleared when the run ends.
        /// </summary>
        public bool RunRadio;
        public int RunTalk;
        /// <summary>
        /// Round 33c (M33, ScMining), while OnRun: what the run is for - a supply run, Mine or Dig clay - and for a mining run the
        /// best tool they set out with (its item name and tier), the spot's biome (biomes.xml name) and its sub-biome index (-1:
        /// none; an ore vein when its layers hold ore). Saved as runjob=mine:tier:tool:biome:sub while OnRun on a mining run (a key
        /// older builds ignore: to them a mining run is a materials run that carries nothing, carry=0).
        /// </summary>
        public RunJob RunJob = RunJob.Supply;
        public string RunTool = "";
        public int RunToolTier;
        public string RunBiome = "";
        public int RunSub = -1;
        /// <summary>
        /// Round 33c (M33): a mining run's haul of real items, "item:count,item:count" - carried from the site, then waiting to be
        /// put away while the home crates are not loaded (or have no room and the inventory window is full). Saved as haul= in any
        /// status while it holds something; RunCarry is its total while OnRun.
        /// </summary>
        public string RunHaul = "";
        /// <summary>
        /// Round RC1 (ScRunLoot): what she looted at her site POI and carries home in her inventory window, "item:count,..." -
        /// the ledger's difference fixed at LeaveSite (capped, halved by a bad roll), then waiting to be moved from her window
        /// into the home crates at the gate. Saved as loot= in any status while it holds something.
        /// </summary>
        public string RunLoot = "";
        /// <summary>
        /// Round RC1 review M2 (ScRunLoot): the part of RunLoot looted on THIS run's visit - the only part an injured roll halves
        /// (ScRunLoot.Halve) and the radio's good haul counts. Saved as lootrun= while OnRun; emptied by ClearRun.
        /// </summary>
        public string RunLootRun = "";
        /// <summary>
        /// Round RC1 review M2 (ScRunLoot): her own pieces of RunLoot's item names in her window (fixed at LeaveSite) - nothing is
        /// ever taken out of the window below them. Saved as lootbase= while RunLoot holds something.
        /// </summary>
        public string RunLootBase = "";
        /// <summary>
        /// Round RC1 (ScRunLoot): her inventory window when her first clear or loot of this site visit began, "item:count,...";
        /// null = no ledger (she has not cleared or looted on this run). Saved as runledger= while OnRun ("-": an empty window).
        /// </summary>
        public string RunLedger;
        /// <summary>
        /// Round RC1 (ScSiteClear): world ticks of this site visit she spent clearing or looting (her bundles are for the rest).
        /// Saved as runclear=.
        /// </summary>
        public ulong RunClearTicks;
#endif

        public SkillState Skill(Skill s) { return Skills[(int)s]; }

        public int Stars(Skill s) { return Math.Max(1, Math.Min(MaxStars, Skills[(int)s].Level)); }

        public bool IsHome { get { return Status == MemberStatus.Resident || Status == MemberStatus.OnRun; } }
    }

#if SC_V34
    /// <summary>
    /// Round H1 (hidden traits, ScHidden): one timed term of a member's mood - why (a Localization suffix scMoodMod_&lt;why&gt;), the
    /// trait it comes from ("" = none), how much, and the day it ends (gone at the rollover into that day).
    /// Round FT2 (2026-12-04): or, a real-time term (Left &gt; 0: the pool winner's) - the real seconds of play it has left,
    /// counted down on recreation's clock (ScRecreation.Tick: paused and offline time never counts); its Until is unused.
    /// </summary>
    public sealed class MoodMod
    {
        public string Why = "";
        public string Trait = "";
        public int Amount;
        public int Until;
        /// <summary>Round FT2: the real seconds a real-time term has left (0: a day-bound term, the H1 kind).</summary>
        public float Left;
        /// <summary>Round FT2: is this a real-time term (ScHidden.AddMoodModReal)?</summary>
        public bool Real { get { return Left > 0f; } }
    }
#endif

    /// <summary>A wild NPC the player has talked to about joining; holds the favour they asked for.</summary>
    public sealed class Prospect : IScCommunityRecord    // round MP6 (core): a prospect belongs to one community
    {
        public int Id;
        /// <summary>Round MP6 (core): the community courting them (stamped by ScRecordTable; cid= in the save).</summary>
        public int CommunityId { get; set; }
        public string Class = "";
        public string Name = "";
        public FavourKind Favour = FavourKind.None;
        /// <summary>POI favour: footprint min corner (the quest's POIPosition), name and size.</summary>
        public Vector3i PoiPos;
        public string PoiName = "";
        public int PoiWidth;
        public int PoiDepth;
        /// <summary>Supplies favour: the category and count asked for.</summary>
        public Resource ItemCategory = Resource.Food;
        public int ItemCount;
        /// <summary>The player has taken the favour on ("Mark it" / "Sure, I'll see what I can find."); registry started=1.</summary>
        public bool Started;
        public bool Done;
        /// <summary>Where the survivor was last seen (they hold a guard order there); the return marker when unloaded.</summary>
        public Vector3i NpcPos;
        /// <summary>Face, hair and worn armor when the survivor wears the player's body (null for pack NPCs).</summary>
        public Look Look;
        /// <summary>The two weapons they carry (ScLoadout), handed on to the member record when they join.</summary>
        public Loadout Loadout;
        /// <summary>
        /// E3: the enclave person this favour belongs to (0: a wild survivor's). Their body is rebuilt under a new entity id at
        /// each spawn, so the prospect is the person's: Id (its registry key and the favour quest's giver) follows each new
        /// body, and is parked on ScEnclaveDeals.ParkedKey while they have none (ScEnclaveDeals.RekeyFavour). Saved as encp=.
        /// </summary>
        public int EncPersonId;

        // ---- round FV2: the home visit (ScVisit) ----

        /// <summary>
        /// Round FV2: where the recruiting stands (ScVisit): Legacy - today's flow, no visit (a favor taken before this update,
        /// D17; an enclave person's); Met - asked, not yet shown the home; Visiting - said yes to the visit (with you, waiting
        /// where an escort ended, or looking around); Seen - has looked, the verdict is asked next; Refused - said no, a guest
        /// until RefusedUntil; Guest - said yes, a guest until her favor is done and she joins. Saved as stage=.
        /// </summary>
        public VisitStage Stage = VisitStage.Legacy;
        /// <summary>Round FV2: her tier, 1 to 3 (ScSkills.RecruitTier + 1), rolled with the prospect; 0 = not yet (a save from before FV2). tier=.</summary>
        public int Tier;
        /// <summary>Round FV2 (D9): desperate - she takes any morale; rolled once with the prospect (DesperateChance by tier). desperate=1.</summary>
        public bool Desperate;
        /// <summary>
        /// Round FV2 (D38): her favor was asked by a player with no community yet (multiplayer's "Is there anything I can do for
        /// you?"): she keeps her promise - she still comes to see the home, but her verdict is always yes. held=1.
        /// </summary>
        public bool Held;
        /// <summary>Round FV2 (D13): a refused visit's deadline (world time): she leaves for good after it. refusedUntil=.</summary>
        public ulong RefusedUntil;
        /// <summary>Round FV2 (D26): where you met her (for the later rounds' favors around her old life). metpos=.</summary>
        public Vector3i MetPos;
        /// <summary>Round FV2: the text read held a stage= line (a save from before FV2 has none: ScRegistry converts it, D17). Not saved.</summary>
        public bool StageRead;
        /// <summary>
        /// Round NB1: this record is from a build whose talk leaves a stranger to go on with their day (ScFavours.Ensure). A Met record
        /// without it is from an older one, which told them to wait where they stood: ScVisit.FreeMet lets them go on, once. talkfree=1.
        /// </summary>
        public bool TalkFree;
        /// <summary>Round EV1: the story they carry (a sc_story's name, "" none) and whether they have told it (ScEventStories).</summary>
        public string Story = "";
        public bool StoryTold;

        // ---- round FV3: the favors after the yes (ScFavorRoll) ----

        /// <summary>
        /// Round FV3 (D17): which rules rolled her favor - 0, an older roll (today's favor near her, the old rows: an FV2 guest
        /// who got it before this update keeps it); ScFavorRoll.Round (3), FV3's (the tiered building around your base with
        /// "Mark it. Come with me.", supplies for T1, skill asks for T2 and T3). favorRound=.
        /// </summary>
        public int FavorRound;
        /// <summary>Round FV3 (D27): the building's difficulty tier (prefab DifficultyTier) - the tooltip's "(tier {1})"; 0 = unknown. poiTier=.</summary>
        public int PoiTier;
        /// <summary>
        /// Round FV3 (D32): a skill ask's items, "name:count,name:count" (vanilla item names, resolved when it was rolled). "" for
        /// any other favor. skill=.
        /// </summary>
        public string SkillItems = "";
        /// <summary>
        /// Round FV3 (D30): she was the escort of the player who finished her clear, within ScVisit.TogetherMeters of him when it
        /// was marked done - she joins with EscortBondBonus Bond. clearedTogether=1.
        /// </summary>
        public bool ClearedTogether;
        /// <summary>
        /// The FV3 review's N3: the player she cleared it with (her leader's display name when it was marked together)
        /// - the Bond history names him, not whoever later says "Join us". "" unknown (a save from FV3's first build).
        /// clearedWith=.
        /// </summary>
        public string ClearedWith = "";
        /// <summary>
        /// The FV3 delta review's NIT3: her building already read cleared when her clear was taken on ("Mark it",
        /// favour.start on the server) - its quest completes at once, and that is never a clear done with her, even
        /// with her as your paid companion beside you (ScVisit.OnFavorDone). Set again at each "Mark it". Set and
        /// read on the server (a client's snapshot carries it unread). clearedBeforeTaken=1.
        /// </summary>
        public bool ClearedBeforeTaken;

        // ---- round FV4: the keepsake and the enclave debt (ScFavorKeepsake, ScFavorDebt) ----

        /// <summary>
        /// Round FV4 (3D): the keepsake's item name (an scKeepsake* item); its building is
        /// PoiPos/PoiName/PoiWidth/PoiDepth/PoiTier as a clear's. "" for any other favor. keepsake=.
        /// </summary>
        public string KeepsakeItem = "";
        /// <summary>
        /// Round FV4: where SC placed her box (block position); zero = not placed yet (its chunk has not loaded since
        /// the favor was taken). The box is put back here, or at a new spot, while the favor is open and nobody holds
        /// the item. keepsakeSpot=.
        /// </summary>
        public Vector3i KeepsakeSpot;
        /// <summary>
        /// Round FV4: the item is in someone's hands - taken from the box and not reported lost since
        /// (ScFavorKeepsake's keeper rule). keepsakeTaken=1.
        /// </summary>
        public bool KeepsakeTaken;
        /// <summary>Round FV4: the platform id of the player who holds it (the last machine that reported carrying it).
        /// keepsakeBy=.</summary>
        public string KeepsakeBy = "";
        /// <summary>Round FV4 (3E): the enclave she owes (Enclave.Id); 0 for any other favor.
        /// debt=id:resource:units.</summary>
        public int DebtEnclave;
        /// <summary>Round FV4: the resource she owes (one of the five classic ones).</summary>
        public Resource DebtRes = Resource.Food;
        /// <summary>Round FV4: how many units she owes (ScEncRequests.AmountUnits by her tier).</summary>
        public int DebtUnits;
        /// <summary>Round FV4: the leader took the payment - "Your debt's settled." opens on her talk.
        /// debtPaid=1.</summary>
        public bool DebtPaid;

        // ---- round FV5: Raider trouble (ScFavorRaiders) ----

        /// <summary>
        /// Round FV5 (D35): the id of the raider crew made for her favor when it was taken on (ScBands, a band holed up
        /// at PoiPos); 0 before that. Taken on (Started) with no crew left: the crew ended some other way than
        /// destroyed (the console, Bands off) - the favor is withdrawn and rolled again at the next talk
        /// (ScFavorRoll.Refresh). Read on the server; raidBand= (a client's snapshot carries it for the console; an
        /// older build ignores it).
        /// </summary>
        public int RaidBand;

        // ---- round FV6: find my partner (ScFavorPartner) ----

        /// <summary>
        /// Round FV6 (3G): her partner's entity class, rolled with the favor (a wild survivor's group for the
        /// gamestage); the building is PoiPos/PoiName/PoiWidth/PoiDepth/PoiTier as a clear's. "" for any other favor.
        /// partnerClass=.
        /// </summary>
        public string PartnerClass = "";
        /// <summary>Round FV6: her partner's first name, rolled with the favor (free of the names in use).
        /// partnerName=.</summary>
        public string PartnerName = "";
        /// <summary>Round FV6: her partner's entity id once the body is made in the building (after the favor was
        /// taken on); 0 = not made yet. partnerId=.</summary>
        public int PartnerId;
        /// <summary>Round FV6: a player found the partner ("Your partner sent me."). partnerFound=1.</summary>
        public bool PartnerFound;
        /// <summary>Round FV6: on the partner's own record - whose partner this is (her entity id); 0 for anyone
        /// else. partnerOf=.</summary>
        public int PartnerOf;
    }

    /// <summary>Round FV2: a prospect's recruiting stage (Prospect.Stage; ScVisit). The numbers are the talk facts' too.</summary>
    public enum VisitStage
    {
        Legacy = 0,
        Met = 1,
        Visiting = 2,
        Seen = 3,
        Refused = 4,
        Guest = 5
    }

    public sealed class Community
    {
        /// <summary>Round MP6 (core): this community's id (its CommunityState's; written as cid= by the save, not a key of its own).</summary>
        public int Id { get; internal set; }
        /// <summary>Round MP6 (core): the community's name ("sc community new &lt;name&gt;"; "" for community 0). Saved as name= when set.</summary>
        public string Name = "";
        public bool HasHome;
        public Vector3i Home;
        /// <summary>The owner's display name, for the console and the log (whoever last set the home).</summary>
        public string Owner = "";
        /// <summary>
        /// Round MP0: the owner's platform id (ScPlayers.IdOf) - who the community belongs to in multiplayer. "" in a save from
        /// before MP0 until the home is set again (ScPlayers.OwnerOnline then matches the display name).
        /// </summary>
        public string OwnerId = "";
        public int Morale = 50;
        public int LastDay = -1;
        public readonly int[] Stock = new int[ScNames.ResourceCount];
        /// <summary>day:name of the last few deaths, newest first.</summary>
        public readonly List<KeyValuePair<int, string>> Deaths = new List<KeyValuePair<int, string>>();
        /// <summary>One summary line per day, newest first, last 7.</summary>
        public readonly List<string> Ledger = new List<string>();
        public int LowMoraleDays;
        /// <summary>Member who was warned they will leave; -1 = nobody.</summary>
        public int ThreatMemberId = -1;
        /// <summary>
        /// The last rollover found too little food. Round HC1: before the next rollover it follows the stockpile - off once it
        /// covers tonight's food, back on when it no longer does, the latter only on a day that began hungry (HungryDay;
        /// ScStockpile.TickCovered).
        /// </summary>
        public bool Hungry;
        /// <summary>The last rollover found too little water (round wl): thirst, the hunger rules over again (round HC1 too).</summary>
        public bool Thirsty;
        /// <summary>
        /// Round HC1: the day of the rollover that found too little food (-1: the last rollover did not) - while it is the
        /// community's day (ScStockpile.HungerArmed), hunger comes back when the stockpile drops below a day's food again.
        /// Saved as hungryday= while set (never to a client); an older build drops it and only loses the coming back.
        /// </summary>
        public int HungryDay = -1;
        /// <summary>Round HC1: the same for thirst (thirstyday=).</summary>
        public int ThirstyDay = -1;
        /// <summary>Morale penalty from recent deaths (DeathPenalty per death, fades DeathDecayPerDay per day).</summary>
        public float DeathPenalty;
        // round ie1: FoodCarry / WaterCarry (the fractional needs carried to the next day) are gone - every daily need is whole
        /// <summary>
        /// Water a day from the wells and dew collectors inside the home zone (ScScan, ScFacilities), and per counted
        /// chunk (only those with any; key WorldChunkCache.MakeChunkKey). Like the beds, a chunk that is not loaded keeps
        /// its last count.
        /// </summary>
        public int HomeWater;
        public readonly Dictionary<long, int> ScanWater = new Dictionary<long, int>();
        /// <summary>Upgraded dew collectors: parent block position -> level 2..5 (a collector not listed is level 1).</summary>
        public readonly Dictionary<Vector3i, int> DewLevels = new Dictionary<Vector3i, int>();
        /// <summary>
        /// Activities (ScActivities): real seconds the round of drinks still lifts morale (counted only while the game
        /// runs unpaused), and the world day it was last poured (once a day).
        /// </summary>
        public float DrinksLeft;
        public int DrinksDay = -1;
        /// <summary>
        /// Round fd1 (ScActivities): the feast - real seconds it still lasts, the world day it was held (once a day), and the
        /// morale and max stamina it gives (fixed when it starts, from the cook's level); rationing - real seconds its penalty
        /// still lasts and the world day it was enacted (that day's rollover eats RationShare of the food; once a day).
        /// </summary>
        public float FeastLeft;
        public int FeastDay = -1;
        public int FeastMorale, FeastStamina;
        public float RationLeft;
        public int RationDay = -1;
        /// <summary>
        /// Round FB3 (ScFarmBoost): the world day the Farm's Boost Yields was pressed (-1: never), and whether the rollover that
        /// closes that day has paid it out (the one payout: a rerun of that rollover - "sc day", a world day going back - pays
        /// nothing again). Saved as farmboost=day[:paid], to clients too (the tab's "Already boosted today").
        /// </summary>
        public int FarmBoostDay = -1;
        public bool FarmBoostPaid;
        /// <summary>
        /// Ammo (decision D3: no daily upkeep, only resupplies spend it). AmmoOpenPoints: packing points left in the ammo
        /// bundle ScAmmo last opened to hand out rounds, so a bundle is used up round by round instead of being lost to
        /// one resupply. AmmoOpened / AmmoShort: bundles opened, and whether a resupply found the stockpile empty, since
        /// the last day rollover (the daily ledger's "ammo used" and "out of ammo").
        /// </summary>
        public int AmmoOpenPoints;
        public int AmmoOpened;
        public bool AmmoShort;
        /// <summary>
        /// Round md1 (ScMedic.Restock): Meds bundles spent on members' own medical restocks since the last day rollover, apart
        /// from the injury Meds (the daily ledger shows both, decision 23). Saved as medsrestocked=.
        /// </summary>
        public int MedsRestocked;
        /// <summary>
        /// Beds / facilities / crops inside the zone (ScScan: recounted every few seconds from the loaded chunks). Round FP1: Crops
        /// is the FOOD crops grown from a seed (saved as crops=, scanmap='s fifth field: what an older build reads); MedCrops the
        /// medicinal ones (medcrops=) and OtherCrops the ones that give nothing (othercrops=). Wild crops count in none.
        /// </summary>
        public int Beds;
        public int Facilities;
        public int Crops;
        public int MedCrops;
        public int OtherCrops;
        /// <summary>
        /// Round FP1: per zone chunk (ScanChunks' keys), {medicinal crops, other crops} at its last count - only chunks with any
        /// (saved as scancrops=cx:cz:med:other;...). A chunk that is not loaded keeps its last count, as in ScanChunks.
        /// </summary>
        public readonly Dictionary<long, int[]> ScanCrops = new Dictionary<long, int[]>();
        /// <summary>
        /// Round FP1 (review): the crop counts are FP1's (saved as croprule=1). Without it - a save from before FP1, or one an older
        /// build wrote since - the crops in scanmap= and crops= were counted with wild crops and every crop as food:
        /// ScScan.ApplyCropRule drops them once at the first scan, and each chunk's crops are counted anew when it next loads.
        /// </summary>
        public bool CropRuleFp1;
        /// <summary>
        /// ScScan's last count per zone chunk, key WorldChunkCache.MakeChunkKey(cx, cz), value {cx, cz, beds,
        /// facilities, crops}: a chunk that is not loaded keeps its last count. Valid for ScanHome only.
        /// </summary>
        public readonly Dictionary<long, int[]> ScanChunks = new Dictionary<long, int[]>();
        public bool HasScanHome;
        public Vector3i ScanHome;
        /// <summary>Radio: world time the next air drop may be requested; day of the next survivor call.</summary>
        public ulong RadioNextDrop;
        public int RadioNextCallDay;
        /// <summary>Round MIL1: the community's standing with GRANITE - reputation, freeze, clocks, drops on their way (ScMilitary, ScMilDrops).</summary>
        public readonly ScMilState Mil = new ScMilState();
        /// <summary>Round MP6 (core): forwards to the world's contact id counter (ScWorldState: ids never collide between communities).</summary>
        public int NextContactId { get { return ScRegistry.WorldState.NextContactId; } set { ScRegistry.WorldState.NextContactId = value; } }
        /// <summary>
        /// Round LC3: the world time the community started (its first home set: ScZone.SetHome); 0 for one started before the round.
        /// GRANITE's first call waits from it (ScMilIntro).
        /// </summary>
        public ulong FoundedAt;
        /// <summary>The last day the home radio had power: that day's outpost deliveries report in.</summary>
        public int RadioOnlineDay = -1;
        /// <summary>Round MP6 (core): forwards to the world's outpost id counter (ScWorldState).</summary>
        public int NextOutpostId { get { return ScRegistry.WorldState.NextOutpostId; } set { ScRegistry.WorldState.NextOutpostId = value; } }
        /// <summary>
        /// Outpost economy: the last rollover could not pay the whole upkeep (run-down) or haulage (on foot). Round ie1: no debt
        /// is kept (UpkeepDebt / HaulDebt are gone): a flag holds until a day the stockpile pays in full.
        /// </summary>
        public bool OutpostRunDown;
        public bool OutpostOnFoot;
        /// <summary>Morale penalty from lost outposts (OutpostLostPenalty per loss, fades OutpostLostDecay a day).</summary>
        public float OutpostLoss;
        /// <summary>Radio scouting: sites marked by the chatter, and the day the next scout may go out.</summary>
        public readonly List<Scout> Scouts = new List<Scout>();
        public int RadioNextScoutDay;
        /// <summary>Radio barter: the day the next trade may go through.</summary>
        public int RadioNextBarterDay;
        /// <summary>Morale from outposts held in a fight (OutpostWinMorale each, fades 1 a day, at most 10).</summary>
        public float OutpostTriumph;
        /// <summary>Base defence (ScNoise): the fading part of the base's noise, and the dead's attention (0-100).</summary>
        public float NoiseEvents;
        public float Attention;
        /// <summary>World time the noise and attention were last advanced to (0 = not yet).</summary>
        public ulong NoiseStamp;
        /// <summary>
        /// Round MP6 (fix H-M2): the world time this community last ticked (0 = not yet). With several communities, a community that
        /// was paused (none of its players online, the user's decision 9) shifts its open fights' world-time stamps by the time other
        /// communities played meanwhile (ScTicker.PauseShift). Saved as seentime= only while there are several communities.
        /// </summary>
        public ulong SeenTime;
        /// <summary>
        /// Base defence D2 (ScBaseAttack): the open home attack. State 0 none, 1 called (AttackArrive = world time it
        /// arrives, 0 = when the player is next home), 2 live (since AttackStarted), 3 fought without the player (D4). The
        /// side it comes from, how many come,
        /// how many have been spawned and killed (a reload brings back only the ones still standing), and the stockpile's
        /// resupplies during the fight. AttackNotBefore: the next call waits until this world time.
        /// </summary>
        public int AttackState;
        public ulong AttackArrive, AttackStarted, AttackNotBefore;
        public int AttackBearing, AttackSize, AttackSpawned, AttackKilled, AttackAmmoRounds, AttackAmmoPoints;
        /// <summary>Morale from home attacks held (BaseAttackWinMorale each, fades 1 a day, at most 10): the Defence part.</summary>
        public float DefenceTriumph;
        /// <summary>
        /// Base defence D3 (ScWatch): the Watch post blocks in the home zone (at most WatchMaxPosts), saved as watchposts=;
        /// and what a guard on watch has told the player about the open attack: 0 nothing, 1 "gathering" (at the call),
        /// 2 "spotted" (saved as attackwarn=; cleared with the attack).
        /// </summary>
        public readonly List<Vector3i> WatchPosts = new List<Vector3i>();
        public int AttackWarned;
        /// <summary>
        /// Base defence D4 (ScBaseAttack state 3, ScDefence): the open attack fought without the player - since when, when it
        /// is settled, and how many were already killed when it began (a live fight's kills are credited); saved as
        /// attackaway=. AttackHeard: the radio's notices given for it (1 the call, 2 the arrival). AttackAwayUsed: this
        /// absence's attack has come (at most one per absence; cleared once the player is home with none open, awayused=).
        /// </summary>
        public ulong AttackAwaySince, AttackAwayEnd;
        public int AttackAwayBase, AttackHeard;
        public bool AttackAwayUsed;
        /// <summary>Morale lost in fights at home without the player (fades 1 a day): the Defence part is DefenceTriumph - DefenceLoss.</summary>
        public float DefenceLoss;
        /// <summary>Traps and turrets in the home zone (OutpostDefenseBlocks, the home scan) and per counted chunk (only those with any).</summary>
        public int HomeDefences;
        public readonly Dictionary<long, int> ScanDefences = new Dictionary<long, int>();
        /// <summary>The day the player was last seen at home during a blood moon (0: not this one) - no siege at its end.</summary>
        public int BloodMoonHomeDay;
        /// <summary>What happened at home while the player was away with no working radio, told when they are back (ScDefence.News).</summary>
        public readonly List<string> AwayNews = new List<string>();
        // ---- round MP6 (core): the world's fields moved to ScWorldState (ScRegistry.WorldState, saved as [world]). These
        // forwarding properties keep every call site as it was: each community reads and writes the one world record through
        // them. Their meaning is documented on ScWorldState.
        /// <summary>Round MP6 (core): forwards to the world (ScWorldState.StreamerNamesUsed).</summary>
        public List<string> StreamerNamesUsed { get { return ScRegistry.WorldState.StreamerNamesUsed; } }
        /// <summary>Round MP6 (core): forward to the world (ScWorldState: the enclave id counter and the seeding stamp).</summary>
        public int NextEnclaveId { get { return ScRegistry.WorldState.NextEnclaveId; } set { ScRegistry.WorldState.NextEnclaveId = value; } }
        public bool EnclaveSeeded { get { return ScRegistry.WorldState.EnclaveSeeded; } set { ScRegistry.WorldState.EnclaveSeeded = value; } }
        public int EnclaveSeedDay { get { return ScRegistry.WorldState.EnclaveSeedDay; } set { ScRegistry.WorldState.EnclaveSeedDay = value; } }
        public string EnclaveSeedMode { get { return ScRegistry.WorldState.EnclaveSeedMode; } set { ScRegistry.WorldState.EnclaveSeedMode = value ?? ""; } }
        public int EnclaveSeed { get { return ScRegistry.WorldState.EnclaveSeed; } set { ScRegistry.WorldState.EnclaveSeed = value; } }
        public int EnclaveSeedCount { get { return ScRegistry.WorldState.EnclaveSeedCount; } set { ScRegistry.WorldState.EnclaveSeedCount = value; } }
        /// <summary>Enclaves (ScEnclaves, E1): the day this community's radio may next reveal one (enclaveradio=).</summary>
        public int EnclaveRadioDay;
        /// <summary>Round MP6 (core): forward to the world (ScWorldState: the infestation, enclave person, band and band person id counters).</summary>
        public int NextInfestationId { get { return ScRegistry.WorldState.NextInfestationId; } set { ScRegistry.WorldState.NextInfestationId = value; } }
        public int NextEncPersonId { get { return ScRegistry.WorldState.NextEncPersonId; } set { ScRegistry.WorldState.NextEncPersonId = value; } }
        public int NextBandId { get { return ScRegistry.WorldState.NextBandId; } set { ScRegistry.WorldState.NextBandId = value; } }
        public int NextBandPersonId { get { return ScRegistry.WorldState.NextBandPersonId; } set { ScRegistry.WorldState.NextBandPersonId = value; } }
        /// <summary>Round MP6 (core): forward to the world (ScWorldState: the enclave request id counter and the request clock).</summary>
        public int NextEncRequestId { get { return ScRegistry.WorldState.NextEncRequestId; } set { ScRegistry.WorldState.NextEncRequestId = value; } }
        public int EncRequestDay { get { return ScRegistry.WorldState.EncRequestDay; } set { ScRegistry.WorldState.EncRequestDay = value; } }
        /// <summary>
        /// P2 (user, 2026-11-09: "Maximum requests for help should be limited to 3 per day"): the world's day the calls for help
        /// were last counted on and how many came that day - offers and siege calls (encoffers=day:n; EnclaveRequestMaxPerDay).
        /// </summary>
        public int EncOfferDay;
        public int EncOffersToday;
        /// <summary>
        /// E5 (ScEncSiege): the world time today's siege call is due (encsiegeat=; 0: none scheduled), set by the day's roll and
        /// fired by the ticker.
        /// </summary>
        public ulong EncSiegeAt;
        /// <summary>Round MP6 (core): forwards to the world (ScWorldState.EncRemains: a missing survivor's remains still to take out).</summary>
        public List<Vector3i> EncRemains { get { return ScRegistry.WorldState.EncRemains; } }
        /// <summary>
        /// E6 (ScEncAllies): the Enclave lost morale part - EnclaveLostMorale for each Friendly or Allied group lost, fading a
        /// point a day (encloss=).
        /// </summary>
        public float EnclaveLoss;
        /// <summary>Round MP6 (core): forwards to the world (ScWorldState.EncRefills: the refills owed for lost groups).</summary>
        public List<EncRefill> EncRefills { get { return ScRegistry.WorldState.EncRefills; } }

        // ---- round m1f (2026-11-17): the Facilities tab and base defense BD1. Read and written by ScFacilityTab.ParseKey /
        // WriteKeys; every key is new in [community], so an older build ignores them and drops them at its next save.
        /// <summary>
        /// The home scan's sites per zone chunk (key WorldChunkCache.MakeChunkKey): the position and block name of each work
        /// station, campfire, well, dew collector and radio the scan saw there (ScScan.Count). Like the counts, a chunk that is not
        /// loaded keeps its last list, so the Facilities tab lists them from anywhere. Saved as scansites=name@x,y,z;...
        /// </summary>
        public readonly Dictionary<long, List<KeyValuePair<Vector3i, string>>> ScanSites = new Dictionary<long, List<KeyValuePair<Vector3i, string>>>();
        /// <summary>
        /// Lights out (ScLightsOut): the world time it ends (the next dawn; 0 = off), the generators it switched off with their block
        /// ids (0: an old record without one), and the home it was ordered for (lightsout=until:x,y,z@id|...:home).
        /// </summary>
        public ulong LightsOutUntil;
        public readonly List<KeyValuePair<Vector3i, int>> LightsOutGens = new List<KeyValuePair<Vector3i, int>>();
        public Vector3i LightsOutHome;
        /// <summary>
        /// The last home attack's end (ScSalvage.Record): its world day, its kind (ScSalvage.Kind*), how many attackers it was
        /// about (killed, or the horde the defenders faced) and the materials salvaged from it (lastattack=day:kind:count:salvage).
        /// </summary>
        public int LastAttackDay = -1, LastAttackKind, LastAttackCount, LastAttackSalvage;
        /// <summary>Guard Towers SC built (ScTower), by the cell of their Watch post (towers=x,y,z;...).</summary>
        public readonly List<Vector3i> Towers = new List<Vector3i>();

        // ---- round FA1 (2026-12-01): the new facilities (ScFacilityKinds; the Lounge and the Latrine). Read and written by
        // ScFacilityKinds.ParseKey / WriteKeys; every key is new in [community], so an older build ignores them.
        /// <summary>
        /// The home scan's facility pieces per zone chunk (key WorldChunkCache.MakeChunkKey): each seat, powered TV and porta potty
        /// the scan saw there, with its world position, rotation and its kind's extra (a TV: lit). An empty list is a chunk counted
        /// with none; a zone chunk with no entry was never counted under FA1. Like the counts, a chunk that is not loaded keeps its
        /// last list. Saved as facpieces= (server only, never to a client).
        /// </summary>
        public readonly Dictionary<long, List<FacPiece>> FacPieces = new Dictionary<long, List<FacPiece>>();
        /// <summary>Bought facility levels above the free level 1, by facility id (faclevels=lounge:2,...). Unknown ids are kept.</summary>
        public readonly Dictionary<string, int> FacLevels = new Dictionary<string, int>(StringComparer.Ordinal);
        /// <summary>
        /// Round FB1: the rooms stopped for want of their upkeep until repaired (ScUpkeep), by facility id (facstop=kitchen,gym;
        /// clients too). Unknown ids are kept.
        /// </summary>
        public readonly HashSet<string> FacStopped = new HashSet<string>(StringComparer.Ordinal);
        /// <summary>
        /// Round FB1: the wells and dew collectors stopped for want of their upkeep until repaired, by parent position
        /// (facstopw=x,y,z;..., clients too; dewlevels='s key). A stopped one makes no water (ScScan.Count leaves it out).
        /// </summary>
        public readonly HashSet<Vector3i> WaterStopped = new HashSet<Vector3i>();
        /// <summary>
        /// Round BX1: the areas the players set for the bounded facilities, by facility id (facbox=, clients too; ScFacilityArea).
        /// No entry, or one not Custom: today's square around the best anchor. Unknown ids are kept.
        /// </summary>
        public readonly Dictionary<string, FacArea> FacBoxes = new Dictionary<string, FacArea>(StringComparer.Ordinal);
        /// <summary>
        /// Rounds RA1 and SA1: the roam area and the safe area the players set, by kind (roam, safe; areabox=, clients too;
        /// ScBaseAreas). No entry, or one not Custom: none set (roaming uses the whole zone, and there is no safe area). Each has
        /// its own edit counter; unknown kinds are kept.
        /// </summary>
        public readonly Dictionary<string, FacArea> AreaBoxes = new Dictionary<string, FacArea>(StringComparer.Ordinal);
        /// <summary>Pit latrines dug (the Latrine's Dig a pit latrine; latrinepits=N).</summary>
        public int LatrinePits;
        /// <summary>
        /// The world day the latrines were last cleaned, or the day the first one was counted (ScLatrine.NoClock: no clock yet).
        /// latrineclean=D. Kept when the last latrine goes, so one put back is as dirty as the old ones were. It can be below 0
        /// (the console's "dirty" on day 1 or 2).
        /// </summary>
        public int LatrineCleanDay = ScLatrine.NoClock;
        /// <summary>
        /// Round FA1 (part 3, review fix 3): the day the last latrine went (ScLatrine.NoClock: there are latrines, or no clock).
        /// While it is set the clock is frozen - the days since it count for nothing - so a latrine put back has the days left (or
        /// the dirt) the old ones had. latrineclean=D:I.
        /// </summary>
        public int LatrineIdleDay = ScLatrine.NoClock;
        /// <summary>
        /// Round FA1 (Fable review fix 4): the powered pieces (TVs) that were lit when Lights out was ordered: they still count
        /// while it lasts (the generators it switched off are the order's, not the players'). Part 3 (review fix 1): when the lights
        /// come back (ScLightsOut.End) the hold stays until a scan has counted every held TV's chunk again with the power back on
        /// (or FacLitReleaseBy passes). Server only; faclit=[end@T;]x,y,z;... while Lights out is on or the release is pending.
        /// </summary>
        public readonly List<Vector3i> FacLitHeld = new List<Vector3i>();
        /// <summary>Part 3: the world time the held TVs are released by at the latest, once Lights out has ended (0: not ending).</summary>
        public ulong FacLitReleaseBy;
        /// <summary>Server, not saved: the session time (Time.unscaledTime) from which a scan's count may release the hold.</summary>
        internal float FacLitSettleAt;
        /// <summary>Server, not saved: this pass may release the hold (ScFacilityKinds.BeginPass), and the chunks counted since.</summary>
        internal bool FacLitCounting;
        internal readonly HashSet<long> FacLitRecounted = new HashSet<long>();
        /// <summary>Server, not saved: the pieces changed since the facilities were last worked out (ScFacilityKinds.Derive).</summary>
        internal bool FacDirty = true;
        /// <summary>Server, not saved: zone chunks whose pieces were never counted at the last scan (the "rise, not fall" rule).</summary>
        internal int FacMissing;
        /// <summary>Server, not saved: each facility as last worked out (ScFacilityKinds.Derive), by facility id.</summary>
        internal Dictionary<string, FacState> FacStates;
        /// <summary>
        /// Rounds FA2a and FA3a (ScFacDay): the world day each facility's once-a-day action was last used, by its id (facday=id:D,...;
        /// "infirmary" for the Infirmary's Treat everyone, "gym" for Sparring day, "practice" for the Range's Target practice and
        /// "bout.&lt;member id&gt;" for a member's bout). Compared == Today. Clients get it too. Any id is kept.
        /// </summary>
        public readonly Dictionary<string, int> FacDays = new Dictionary<string, int>(StringComparer.Ordinal);

        // ---- round LG1 (2026-12-02): recreation (ScRecreation) - game night, the pool tournament, card night. Read and written
        // by ScRecreation.ParseKey / WriteKeys; both keys are new in [community], so an older build ignores them.
        /// <summary>
        /// The recreation boosts running, by activity id: the morale each gives and (round FT2) the real seconds it has left
        /// (recboost=id:amount:Ns,...; an LG1 save's world time until it is converted, RecBoost.OldUntil).
        /// </summary>
        public readonly Dictionary<string, RecBoost> RecBoosts = new Dictionary<string, RecBoost>(StringComparer.Ordinal);
        /// <summary>The world day each activity last ran (recday=id:day,...): each runs once a day.</summary>
        public readonly Dictionary<string, int> RecDays = new Dictionary<string, int>(StringComparer.Ordinal);
        /// <summary>Server, not saved: the base's containers holding a game box at the last look (-1: not looked yet), and the next look.</summary>
        internal int RecCardBoxes = -1;
        internal float RecCardsAt;

        public int Get(Resource r) { return Stock[(int)r]; }
        public void Set(Resource r, int v) { Stock[(int)r] = Math.Max(0, v); }
        public void Add(Resource r, int delta) { Set(r, Get(r) + delta); }
    }

    public static class ScNames
    {
        /// <summary>Every resource (the stockpile, the registry's arrays). Loops over resources run to this, never to a literal.</summary>
        public const int ResourceCount = 7;
        /// <summary>The five resources the game began with: the radio's barter and scouting and the supply runs stay on these.</summary>
        public const int ClassicCount = 5;
        public static readonly string[] ResourceKeys = { "food", "meds", "ammo", "mats", "fuel", "water", "luxury" };
        public static readonly string[] SkillKeys = { "cardio", "wits", "fighting", "shooting" };

        public static string Key(Resource r) { return ResourceKeys[(int)r]; }
        public static string Key(Skill s) { return SkillKeys[(int)s]; }

        public static bool TryResource(string s, out Resource r)
        {
            r = Resource.Food;
            if (string.IsNullOrEmpty(s)) return false;
            s = s.Trim().ToLowerInvariant();
            for (int i = 0; i < ResourceKeys.Length; i++)
            {
                if (ResourceKeys[i] == s) { r = (Resource)i; return true; }
            }
            // friendly aliases used by the config / console
            switch (s)
            {
                case "medical": case "medicine": r = Resource.Meds; return true;
                case "materials": case "material": r = Resource.Materials; return true;
                case "luxuries": case "lux": case "alcohol": r = Resource.Luxury; return true;
                default: return false;
            }
        }

        public static bool TrySkill(string s, out Skill k)
        {
            k = Skill.Cardio;
            if (string.IsNullOrEmpty(s)) return false;
            s = s.Trim().ToLowerInvariant();
            for (int i = 0; i < SkillKeys.Length; i++)
            {
                if (SkillKeys[i] == s) { k = (Skill)i; return true; }
            }
            return false;
        }

        public static bool TrySpecialty(string s, out Specialty sp)
        {
            sp = Specialty.None;
            if (string.IsNullOrEmpty(s)) return false;
            try
            {
                sp = (Specialty)Enum.Parse(typeof(Specialty), s.Trim(), true);
                // round m1t: a number Enum.Parse accepts but the enum does not define ("99" in a hand-edited save) is no specialty
                if (!Enum.IsDefined(typeof(Specialty), sp)) { sp = Specialty.None; return false; }
                return true;
            }
            catch (Exception) { return false; }
        }

        /// <summary>Localization key for a resource ("scResFood"), skill ("scSkillCardio") or specialty ("scSpecMedicine").</summary>
        public static string LocKey(Resource r) { return "scRes" + r; }
        public static string LocKey(Skill s) { return "scSkill" + s; }
        public static string LocKey(Specialty s) { return "scSpec" + s; }

        /// <summary>The old one-size bundle item for a resource (round wl keeps it working, worth 1; nothing makes it any more).</summary>
        public static string BundleItem(Resource r) { return "scBundle" + r; }

        /// <summary>A sized bundle: "scBundleFoodSmall", "scBundleWaterLarge" ...</summary>
        public static string BundleItem(Resource r, BundleSize size)
        {
            return size == BundleSize.Legacy ? BundleItem(r) : "scBundle" + r + size;
        }

        private static Dictionary<string, KeyValuePair<Resource, BundleSize>> bundleNames;

        /// <summary>
        /// Round BS1: a bundle item's resource and size, by its name alone ("scBundleFoodMedium": Food, Medium; the old one-size
        /// "scBundleFood": Food, Legacy). Pure: no settings, no game state.
        /// </summary>
        public static bool TryBundle(string itemName, out Resource r, out BundleSize size)
        {
            r = Resource.Food;
            size = BundleSize.Legacy;
            if (string.IsNullOrEmpty(itemName)) return false;
            if (bundleNames == null)
            {
                var map = new Dictionary<string, KeyValuePair<Resource, BundleSize>>(StringComparer.Ordinal);
                for (int i = 0; i < ResourceCount; i++)
                {
                    var res = (Resource)i;
                    map[BundleItem(res)] = new KeyValuePair<Resource, BundleSize>(res, BundleSize.Legacy);
                    for (int s = 1; s <= 3; s++)
                        map[BundleItem(res, (BundleSize)s)] = new KeyValuePair<Resource, BundleSize>(res, (BundleSize)s);
                }
                bundleNames = map;
            }
            KeyValuePair<Resource, BundleSize> hit;
            if (!bundleNames.TryGetValue(itemName, out hit)) return false;
            r = hit.Key;
            size = hit.Value;
            return true;
        }

        /// <summary>
        /// A bundle item's resource and the stockpile units ONE of it holds. Round BS1: that resource's size from the settings
        /// (ScConfig.BundleUnits: BundleUnits&lt;Resource&gt;, default 3, 5, 7, Luxury 2, 3, 4; the old bundle as a Small one).
        /// </summary>
        public static bool TryBundle(string itemName, out Resource r, out int units)
        {
            BundleSize size;
            units = 0;
            if (!TryBundle(itemName, out r, out size)) return false;
            units = ScConfig.BundleUnits(r, size);
            return true;
        }
    }
}
