using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round MIL2: one contract on a community's daily board (ScMilState.Board) - what it asks, what it pays, and who took it.
    /// Saved in milboard= (ScMilContracts.Write / Parse); the taker's platform id never goes to a client.
    /// </summary>
    public sealed class MilContract
    {
        /// <summary>The kinds (the save's words): kill a number of zombies, clear an infestation, hunt a special zombie; round MIL6b: bring a downed pilot home (ScMilPilot).</summary>
        public const string KindKills = "kill", KindInfest = "inf", KindHunt = "hunt", KindPilot = "pilot";
        /// <summary>Round MIL6b, a pilot contract's Stage: the crash site to reach, the fight there, the way home.</summary>
        public const int PilotReach = 0, PilotFight = 1, PilotHome = 2;
        /// <summary>The states (the save's words: StateWords).</summary>
        public const int Offered = 0, Taken = 1, Done = 2, Failed = 3, Abandoned = 4, Withdrawn = 5;

        public int Id, Slot;
        public string Kind = "";
        /// <summary>The day's High Priority contract (its reputation is the setting's times MilitaryHighPriorityMult, already in Rep).</summary>
        public bool Hp;
        public int State;
        /// <summary>The reputation it pays when done, fixed when the board was rolled.</summary>
        public int Rep;
        /// <summary>A kill contract's target and the kills counted since it was taken; a pilot's: the zombies at the wreck, and how many of them are dead.</summary>
        public int Target, Progress;
        /// <summary>Round MIL6b, a pilot's: how far it is (PilotReach, PilotFight, PilotHome), and the world time it was taken (it may run past midnight: ScMilPilot.Holds).</summary>
        public int Stage;
        public ulong TakenAt;
        /// <summary>
        /// An infestation contract's infestation (ScInfestations; 0 while it names a POI not infested yet - infested when taken),
        /// its POI's name and prefab, footprint corner (the POI key) and size.
        /// </summary>
        public int InfId;
        public string Place = "", Prefab = "";
        public Vector3i At, Size;
        /// <summary>A hunt: the biome (biomes.xml's name), the zombie kind (HuntKinds' id) and, once taken, the class picked by the taker's game stage.</summary>
        public string Biome = "", Zombie = "", ZombieClass = "";
        /// <summary>A hunt: its spot (At) was chosen and marked (when taken). A pilot's: always (the offer says how far it is).</summary>
        public bool Spot;
        /// <summary>The taker's platform id (the server's only: never to a client) and display name.</summary>
        public string Taker = "", TakerName = "";
        public int TakenDay = -1;
        /// <summary>Session only (never saved): the hunted zombie's entity id while it is in the world (-1: none).</summary>
        public int EntityId = -1;

        public bool Open { get { return State == Offered || State == Taken; } }
    }

    /// <summary>
    /// Round MIL2 (the military design's section 8, decided by the user 2026-12-16): GRANITE's daily contracts. Each community
    /// (not a personal record) has a board of MilitaryContractsPerDay contracts (4) rolled at the start of each of its days (the
    /// community day, Community.LastDay, changing - midnight), one of them High Priority (its reputation x MilitaryHighPriorityMult,
    /// rounded: +23 for +15), never more than 2 of one kind. Every one can be taken, each by one player (the Military tab's
    /// Accept: radio.mil.contract), who gets its journal quest. Done: +MilitaryContractRep reputation to the community (the
    /// High Priority one's +23), +MilitaryContractInfluence Influence to the taker (the normal earning path: their Leadership
    /// bonus and the daily cap), a ledger line, the community told, GRANITE's "done" line. At the next day's start the offers
    /// nobody took go at no cost, and every taken unfinished one fails: -MilitaryContractFailRep (2), the "failed" line; then
    /// the new board. Abandoned (the tab's Abandon, or removing the journal quest): -MilitaryContractAbandonRep (1), the
    /// "abandoned" line; it stays on the board as abandoned (not offered again).
    /// The kinds:
    ///  - kill (KindKills): zombies (EntityZombie: no animals, raiders or NPCs) killed after it was taken, by the taker or any
    ///    player of their community, up to a target rolled by the community's level from MilitaryKillTargets;
    ///  - clear an infestation (KindInfest): an infestation within InfestHomeRange of home that no other open contract names,
    ///    else a POI there the daily roll could infest (ScInfestations.ContractCandidate), infested only when the contract is
    ///    taken (InfestForContract) - an offer nobody takes leaves nothing behind; done when ScInfestations ends it as cleared
    ///    with a living player of the community within InfestDiscoverRange (its passive gain's rule: OnInfestationEnded).
    ///    Ended any other way, or cleared with none of them near, the contract is withdrawn with no cost;
    ///  - hunt a special zombie (KindHunt, only while Elisk's Zombie Pack's classes exist): a kind (HuntKinds) and a biome
    ///    unlocked by the community's highest game stage online (MilitarySpecialBiomeGS) that the map has. Taken: the variant
    ///    by the taker's game stage (MilitarySpecialTierGS, the nearest variant the kind has), a spot of open ground in the
    ///    stretch of that biome nearest home (the taker's position without one) - never in a POI's bounds, a trader area or a
    ///    claim - marked on their map (the quest's marker) with GRANITE's "target sighted" line. The zombie is made when a
    ///    player of the community comes within HuntSpawnRange of the spot with its chunk loaded, Dynamic (never saved with the
    ///    chunk), and made again after a load while the contract is taken. Done when that zombie dies, whoever killed it. At
    ///    the day's start an unfinished hunt fails and its zombie goes when no player is near.
    ///  - round MIL6b: bring a downed pilot home (KindPilot; ScMilPilot is all that happens out there): on MilitaryPilotChance of
    ///    the boards, one at most, its crash site chosen with the offer (300 m to 6 km from home, in a biome open to the
    ///    community), +MilitaryPilotRep. It may run past midnight (ScMilPilot.Holds) and then keeps its slot on the new board.
    /// Voice (ScMilVoice): the board rolled, the High Priority kind's offer line to the community's players online who hear
    /// the radio; taken: accepted (the taker); a hunt's spot: targetsighted (the taker); done (the community); failed (the
    /// community, once per day's pass); abandoned (the taker).
    /// The journal quests are display only (quest_scMilContract1..4, one class per slot: ObjectiveScMilContract), closed by
    /// code, with their own QuestCode and QuestUniqueId; they never lock or reset a POI (no vanilla objective subscribes to
    /// one, Patches_Quest keeps their close from unlocking any, and the POI data goes before the close). A client's come by
    /// NetPackageScQuestOp (kinds 8 start, 9 close) and its journal reports them (ScJournalReport kind 4): one whose contract
    /// ended closes, a taken one its journal lacks starts again once a session. The host's own journal is squared once a
    /// session (SyncHostJournal). Removing the quest in the journal abandons the contract (OnQuestRemoved: the op with the
    /// journal's action, no radio needed). Host decides everything; main thread.
    /// </summary>
    public static class ScMilContracts
    {
        /// <summary>The board's rows (the tab has four; MilitaryContractsPerDay is 1 to this).</summary>
        public const int MaxSlots = 4;
        /// <summary>radio.mil.contract's actions (ScActionsMilitary): Accept, Abandon at the radio, Abandon by removing the journal quest.</summary>
        public const int ActAccept = 1, ActAbandon = 2, ActJournal = 3;
        /// <summary>The per-slot quest classes (Config/quests.xml): quest_scMilContract1..4.</summary>
        public const string QuestPrefix = "quest_scMilContract";
        public const string IdVar = "ScMilContract", CidVar = "ScMilCid", KindVar = "ScMilKind", TargetVar = "ScMilTarget", PlaceVar = "ScMilPlace",
                            BiomeVar = "ScMilBiome", ZombieVar = "ScMilZombie", HpVar = "ScMilHp";
        /// <summary>StartQuestData's error when the player's record is not in yet (tried again).</summary>
        public const string JournalNotReady = "the player's journal is not ready";
        /// <summary>A hunted zombie is made when a community player is within this many meters (flat) of its spot, its chunk loaded (out of sight, mostly).</summary>
        public const float HuntSpawnRange = 120f;
        /// <summary>At the day's start an unfinished hunt's zombie goes only when no player is within this many meters of it.</summary>
        public const float HuntRemoveRange = 70f;
        /// <summary>The contract-due alert: a taken contract unfinished with fewer than this many game hours to midnight.</summary>
        public const int DueHours = 6;

        private const float TickSeconds = 1f;
        private const int RingStep = 48, SpotSpread = 160, SpotTries = 80, MapScanStep = 128;
        private const ulong TicksPerDay = 24000UL;

        /// <summary>A special zombie kind: its id (the save's word), the class whose name the offer shows, its variants by tier (null: none).</summary>
        private sealed class HuntKind
        {
            public readonly string Id, NameClass;
            /// <summary>base, feral, radiated, charged, infernal (MilitarySpecialTierGS' order).</summary>
            public readonly string[] Tiers;
            /// <summary>Round PK1: may a new board offer it? A retired kind stays known, so a contract taken before the update keeps its name and its zombie.</summary>
            public readonly bool Offered;
            public HuntKind(string id, string nameClass, string[] tiers, bool offered = true) { Id = id; NameClass = nameClass; Tiers = tiers; Offered = offered; }
        }

        /// <summary>
        /// Elisk's Zombie Pack's special zombies (its Config/entityclasses.xml; each localized by its class name). The Mole and the
        /// Reaper Harvester have no base variant (feral is their first); the Conductor, the Hush and the Apex Bloodshot have one; the
        /// Reaper's Shadow (its invisible variant) stands at the radiated step.
        /// Round PK1 (the user, 2026-12-22): the Riot Cop and the Hush are no hunts any more, the Apex Bloodshot is one (the plain
        /// Bloodshot is too easy to take down).
        /// </summary>
        private static readonly HuntKind[] HuntKinds =
        {
            new HuntKind("charger", "zombieCharger", new[] { "zombieCharger", "zombieChargerFeral", "zombieChargerRadiated", "zombieChargerCharged", "zombieChargerInfernal" }),
            new HuntKind("mole", "zombieMoleFeral", new[] { null, "zombieMoleFeral", "zombieMoleRadiated", "zombieMoleCharged", "zombieMoleInfernal" }),
            new HuntKind("riotcop", "zombieRiotCop", new[] { "zombieRiotCop", "zombieRiotCopFeral", "zombieRiotCopRadiated", "zombieRiotCopCharged", "zombieRiotCopInfernal" }, false),
            new HuntKind("conductor", "zombieConductor", new[] { "zombieConductor", null, null, null, null }),
            new HuntKind("hush", "zombieHush", new[] { "zombieHush", null, null, null, null }, false),
            new HuntKind("reaper", "zombieReaper", new[] { "zombieReaper", null, "zombieReaperShadow", null, null }),
            new HuntKind("harvester", "zombieReaperHarvester", new[] { null, "zombieReaperHarvester", "zombieReaperHarvesterRadiated", "zombieReaperHarvesterCharged", "zombieReaperHarvesterInfernal" }),
            new HuntKind("apex", "zombieBloodshotApex", new[] { "zombieBloodshotApex", null, null, null, null }),
        };

        private static readonly string[] StateWords = { "offered", "taken", "done", "failed", "abandoned", "withdrawn" };

        // ---- session ----
        private static readonly Dictionary<int, float> nextTick = new Dictionary<int, float>();
        /// <summary>Kills counted since the last save (a horde would write the registry at every kill): saved within a second.</summary>
        private static bool saveOwed;
        /// <summary>The host's own journal was squared with the boards this session.</summary>
        private static bool hostJournalSynced;
        /// <summary>The contracts whose quest went to each remote player this session ("player key" -> "cid:id").</summary>
        private static readonly Dictionary<string, HashSet<string>> questSent = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        /// <summary>The biomes this map has (biome names), scanned once a world.</summary>
        private static HashSet<string> mapBiomes;
        /// <summary>A quest closed by code (its QuestRemoved is not the player abandoning it).</summary>
        private static bool closingByCode;
        /// <summary>Round MIL6b, the console: the next board has a downed pilot whatever the chance.</summary>
        private static bool forcePilot;
        private static EntityPlayerLocal hookedPlayer;
        private static bool updateHooked;
        private static float nextHookCheck;

        /// <summary>Per world (ModApi): the session's state goes; the local player's journal hook is checked once a second (GameUpdate, once a process).</summary>
        public static void Reset()
        {
            nextTick.Clear();
            saveOwed = false;
            hostJournalSynced = false;
            questSent.Clear();
            mapBiomes = null;
            closingByCode = false;
            Unhook();
            if (updateHooked) return;
            updateHooked = true;
            ModEvents.GameUpdate.RegisterHandler((ref ModEvents.SGameUpdateData _d) => HookTick());
        }

        private static string L(string key) { return Localization.Get(key); }
        private static string Num(int n) { return n.ToString(CultureInfo.InvariantCulture); }

        // ------------------------------------------------------------------ reading (every machine) ----

        /// <summary>Contracts are on (Military and MilitaryContracts).</summary>
        public static bool On { get { return ScConfig.Military && ScConfig.MilitaryContracts; } }

        /// <summary>The scope's board (a client's copy too); empty without a registry.</summary>
        public static List<MilContract> Board(Community c = null)
        {
            c = c ?? (ScRegistry.Ready ? ScRegistry.Community : null);
            return c != null ? c.Mil.Board : new List<MilContract>();
        }

        /// <summary>The contract in a slot of the scope's board (1-based), or null.</summary>
        public static MilContract AtSlot(int slot, Community c = null)
        {
            foreach (MilContract k in Board(c)) if (k.Slot == slot) return k;
            return null;
        }

        /// <summary>A contract by community and id: the host searches that community's board, a client its own copy (cid not checked).</summary>
        public static MilContract Find(int cid, int id)
        {
            if (id <= 0 || !ScRegistry.Ready) return null;
            Community c = null;
            if (ScCommunity.IsHost)
            {
                CommunityState cs = ScCommunities.ById(cid);
                c = cs != null ? cs.Community : null;
            }
            else c = ScRegistry.Community;
            if (c == null) return null;
            foreach (MilContract k in c.Mil.Board) if (k.Id == id) return k;
            return null;
        }

        /// <summary>The contract's words ("Kill 27 zombies", "Clear the infestation at the Crack-a-Book", "Hunt a Charger in the Desert"), in this machine's language.</summary>
        public static string WhatText(string kind, int target, string place, string zombieClass, string biome)
        {
            switch (kind)
            {
                case MilContract.KindKills: return string.Format(L("scMilAskKills"), target);
                case MilContract.KindInfest: return string.Format(L("scMilAskInfest"), ScQuests.SafeName(place ?? ""));
                case MilContract.KindHunt:
                {
                    string name = L(zombieClass ?? "");
                    return string.Format(L(StartsWithVowel(name) ? "scMilAskHuntAn" : "scMilAskHunt"), name, BiomeName(biome));      // round PK1: "Hunt an Apex Bloodshot"
                }
                case MilContract.KindPilot: return L("scMilAskPilot");
                default: return kind ?? "";
            }
        }

        private static bool StartsWithVowel(string s) { return !string.IsNullOrEmpty(s) && "AEIOUaeiou".IndexOf(s[0]) >= 0; }

        public static string WhatText(MilContract k)
        {
            if (k != null && k.Kind == MilContract.KindPilot && k.Spot && ScZone.HasHome) return string.Format(L("scMilAskPilotAt"), ScMilPilot.Where(k.At));    // round MIL6b: "Rescue a downed pilot, 2.4 km northeast of home"
            return k != null ? WhatText(k.Kind, k.Target, k.Place, KindNameClass(k), k.Biome) : "";
        }

        /// <summary>The class whose name the offer shows ("Hunt a Charger"): the kind's own, whatever variant comes (a variant's name may start with a vowel).</summary>
        private static string KindNameClass(MilContract k)
        {
            HuntKind h = HuntKindOf(k.Zombie);
            return h != null ? h.NameClass : k.Zombie;
        }

        /// <summary>The class the tells and the objective name ("the Feral Charger"): the variant once taken, else the kind's name.</summary>
        private static string ZombieClassShown(MilContract k)
        {
            return !string.IsNullOrEmpty(k.ZombieClass) ? k.ZombieClass : KindNameClass(k);
        }

        /// <summary>A biome's name: vanilla's biome_&lt;name&gt; row, else the name as it is.</summary>
        public static string BiomeName(string biome)
        {
            if (string.IsNullOrEmpty(biome)) return "";
            string key = "biome_" + biome;
            return Localization.Exists(key) ? L(key) : biome;
        }

        /// <summary>The tab's state words for a row ("Offered", "Taken by Alex", "12 of 27, Alex", "Done", ...).</summary>
        public static string StateText(MilContract k)
        {
            if (k == null) return "";
            string who = string.IsNullOrEmpty(k.TakerName) ? L("scMilCallerUnknown") : k.TakerName;
            switch (k.State)
            {
                case MilContract.Offered: return L("scMilStateOffered");
                case MilContract.Taken:
                    if (k.Kind == MilContract.KindPilot && k.Stage > MilContract.PilotReach)
                        return string.Format(L(k.Stage == MilContract.PilotFight ? "scMilStatePilotFight" : "scMilStatePilotHome"), who);
                    return k.Kind == MilContract.KindKills ? string.Format(L("scMilStateProgress"), k.Progress, k.Target, who) : string.Format(L("scMilStateTaken"), who);
                case MilContract.Done: return string.Format(L("scMilStateDone"), who);
                case MilContract.Failed: return L("scMilStateFailed");
                case MilContract.Abandoned: return L("scMilStateAbandoned");
                default: return L("scMilStateWithdrawn");
            }
        }

        /// <summary>The game hours left until midnight (the board's renewal), rounded up.</summary>
        public static int HoursToMidnight()
        {
            return (int)((TicksToMidnight() + 999UL) / 1000UL);
        }

        /// <summary>The game time to midnight in world ticks (1000 an hour; a full day with no world).</summary>
        public static ulong TicksToMidnight()
        {
            World w = ScCommunity.World;
            if (w == null) return TicksPerDay;
            return TicksPerDay - w.worldTime % TicksPerDay;
        }

        /// <summary>Under DueHours game hours to midnight: a taken contract is due (the alert, the badge).</summary>
        public static bool DueSoon() { return TicksToMidnight() < (ulong)DueHours * 1000UL; }

        /// <summary>The scope's taken contracts still unfinished (the alert's count: under DueHours to midnight).</summary>
        public static int OpenTaken(Community c = null)
        {
            int n = 0;
            foreach (MilContract k in Board(c)) if (k.State == MilContract.Taken && EndsAtMidnight(k)) n++;
            return n;
        }

        /// <summary>
        /// Does this taken contract fail at the coming midnight when nothing more is done? Every kind does but a pilot's (round MIL6b):
        /// not within MilitaryPilotHoldHours of being taken, nor while the pilot is with somebody (ScMilPilot.Holds; a joined player's
        /// machine knows that of a pilot around them). Any machine, the community in scope.
        /// </summary>
        public static bool EndsAtMidnight(MilContract k)
        {
            if (k == null || k.Kind != MilContract.KindPilot) return k != null;
            World w = ScCommunity.World;
            if (w == null || k.TakenAt == 0UL || k.TakenAt + (ulong)Math.Max(0, ScConfig.MilitaryPilotHoldHours) * 1000UL > w.worldTime + TicksToMidnight()) return false;
            return k.Stage == MilContract.PilotReach || !ScMilPilot.InCompany(w);
        }

        /// <summary>A kill contract quest's live status ("12/27"), a pilot's what to do now; "" for the others - from the record (the client's copy too).</summary>
        public static string StatusFor(int cid, int id)
        {
            MilContract k = Find(cid, id);
            if (k != null && k.Kind == MilContract.KindPilot)
                return k.Stage == MilContract.PilotReach ? L("scObjectiveMilPilotReach")
                       : k.Stage == MilContract.PilotHome ? L("scObjectiveMilPilotHome") : string.Format(L("scObjectiveMilPilotFight"), Math.Max(0, k.Target - k.Progress));
            if (k == null || k.Kind != MilContract.KindKills) return "";
            return k.Progress.ToString(CultureInfo.InvariantCulture) + "/" + k.Target.ToString(CultureInfo.InvariantCulture);
        }

        private static HuntKind HuntKindOf(string id)
        {
            foreach (HuntKind h in HuntKinds) if (h.Id == id) return h;
            return null;
        }

        private static bool ClassExists(string cls)
        {
            return !string.IsNullOrEmpty(cls) && ScCommunity.ClassExists(EntityClass.FromString(cls));
        }

        /// <summary>The special zombie kinds a board may offer whose classes exist now (Elisk's Zombie Pack loaded): a kind with any variant.</summary>
        private static List<HuntKind> HuntKindsHere()
        {
            var l = new List<HuntKind>();
            foreach (HuntKind h in HuntKinds)
            {
                if (!h.Offered) continue;
                foreach (string t in h.Tiers)
                    if (ClassExists(t)) { l.Add(h); break; }
            }
            return l;
        }

        /// <summary>
        /// Round PK1: a board posted before the update can still offer a hunt of a retired kind: it gets another zombie, in the same slot and
        /// biome at the same pay (withdrawn when there is no other kind). One that was taken runs on: the player keeps their contract.
        /// </summary>
        private static void SwapRetiredHunts(World w, Community c)
        {
            foreach (MilContract k in c.Mil.Board)
            {
                if (k.Kind != MilContract.KindHunt || k.State != MilContract.Offered) continue;
                HuntKind h = HuntKindOf(k.Zombie);
                if (h == null || h.Offered) continue;
                List<HuntKind> kinds = HuntKindsHere();
                if (kinds.Count == 0) { Withdraw(k, h.Id + " is no hunt any more"); continue; }
                k.Zombie = kinds[w.GetGameRandom().RandomRange(0, kinds.Count)].Id;
                ScRegistry.SaveAtomic();
                ScLog.Out("military: contract #" + k.Id + " offered a " + h.Id + ", no hunt any more - it is a hunt for the " + k.Zombie + " now");
            }
        }

        // ------------------------------------------------------------------ the tick (the server) ----

        /// <summary>
        /// The ticker, each community online in its scope, once a second: the day's pass (the old board's end and the new one, when
        /// the community's day moved on; the board's day follows a world clock that went back with no pass), the hunts' zombies,
        /// the host's own journal once a session, and the kills' save owed.
        /// </summary>
        public static void Tick(World w, EntityPlayer player)
        {
            try
            {
                if (!ScCommunity.IsHost || w == null || !ScRegistry.Loaded) return;
                if (saveOwed) { saveOwed = false; ScRegistry.SaveAtomic(); }
                CommunityState cs = ScRegistry.Current;
                if (cs == null || cs.Personal) return;          // a personal record has no radio (and no GRANITE)
                Community c = cs.Community;
                float real = Time.unscaledTime, next;
                if (nextTick.TryGetValue(cs.Id, out next) && real < next) return;
                nextTick[cs.Id] = real + TickSeconds;
                if (!On)
                {
                    // the review's LOW-3: GRANITE or its contracts switched off (a restart with the setting changed) - the open
                    // contracts end at no cost now (quests closed, hunts' zombies gone), never hanging to fail when it is back on
                    if (RetireAll(cs, "contracts switched off (Military " + ScConfig.Military + ", MilitaryContracts " + ScConfig.MilitaryContracts + ")") > 0)
                        ScRegistry.SaveAtomic();
                    SyncHostJournal();                          // a quest the retire could not reach yet (the journal not in) closes too
                    return;
                }
                if (!ScMilIntro.Contacted(cs)) return;          // round MILi: no board before GRANITE's contact (the intro's call)
                ScMilState m = c.Mil;
                int day = c.LastDay;
                if (day < 0) return;                            // the ticker's first look sets the community's day
                if (m.BoardDay > day)
                {
                    ScLog.Out("military: " + cs.Label + "'s contract board was for day " + m.BoardDay + " - the world went back to day " + day + ": it stands for this day now");
                    m.BoardDay = day;
                    ScRegistry.SaveAtomic();
                }
                if (m.BoardDay < day)
                {
                    DayPass(w, c, cs, "the day's start (day " + day + ")");
                    Roll(w, c, cs, day);
                }
                SwapRetiredHunts(w, c);                         // round PK1: a board posted before a kind was taken off the hunts
                TickHunts(w, c, cs);
                SyncHostJournal();
            }
            catch (Exception e)
            {
                ScLog.Once("mil-contracts-tick", e);
            }
        }

        /// <summary>
        /// The old board ends (the scope's community): every taken unfinished contract fails (its loss, told, its quest removed,
        /// a hunt's zombie gone when no player is near), the offers go at no cost. GRANITE's "failed" line once for the pass.
        /// </summary>
        private static void DayPass(World w, Community c, CommunityState cs, string why)
        {
            int failed = 0, held = 0, levelWas = ScMilitary.LevelOf(ScMilitary.Rep(c));
            foreach (MilContract k in c.Mil.Board)
            {
                if (k.State != MilContract.Taken) continue;
                if (ScMilPilot.Holds(w, cs, k)) { held++; continue; }       // round MIL6b: a pilot's rescue runs on
                Fail(w, c, k, why, false);
                failed++;
            }
            // GRANITE's "failed" line once for the pass (a level lost has its own line instead)
            if (failed > 0 && ScMilitary.LevelOf(ScMilitary.Rep(c)) >= levelWas) ScMilVoice.ToCommunity(ScMilVoice.Failed);
            int offers = 0;
            foreach (MilContract k in c.Mil.Board) if (k.State == MilContract.Offered) offers++;
            if (c.Mil.Board.Count > 0)
                ScLog.Out("military: " + cs.Label + "'s board of day " + c.Mil.BoardDay + " ends (" + why + "): " + failed + " taken contract(s) failed, " + offers + " offer(s) never taken" + (held > 0 ? ", " + held + " rescue(s) run on" : ""));
        }

        /// <summary>A taken contract fails: its loss (quiet AddRep: this tell carries it), the community told, the quest removed, a hunt's zombie gone when nobody is near.</summary>
        private static void Fail(World w, Community c, MilContract k, string why, bool voice, bool dead = false)
        {
            k.State = MilContract.Failed;
            int loss = Math.Max(0, ScConfig.MilitaryContractFailRep);
            int made = loss > 0 ? ScMilitary.AddRep(-loss, "scMilWhyContractFailed", "contract #" + k.Id + " (" + Describe(k) + ") failed: " + why, true) : 0;
            ScPlayers.TellCommunityKey(dead ? "scMilPilotDied" : "scMilContractFailed", "ui_denied", TakerWords(k), made.ToString(CultureInfo.InvariantCulture));
            if (voice) ScMilVoice.ToCommunity(dead ? ScMilVoice.PilotLost : ScMilVoice.Failed);
            CloseQuestFor(k, false);
            RemoveHuntZombie(w, k, false);
            if (k.Kind == MilContract.KindPilot) ScMilPilot.OnClosed(w, ScRegistry.Current, k, false, why);
            ScMilitary.Count(c, "contractsfailed");
            ScLog.Out("military: contract #" + k.Id + " of " + ScRegistry.Current.Label + " failed (" + why + "), " + made + " reputation");
            ScRegistry.SaveAtomic();
        }

        // ------------------------------------------------------------------ rolling the board ----

        /// <summary>
        /// The day's new board for the scope's community: MilitaryContractsPerDay slots, one High Priority, at most 2 of a kind
        /// (only kinds that can be made: an infestation near home, Elisk's Zombie Pack's classes and a biome for a hunt; kills
        /// always), the High Priority kind's offer line and the community told.
        /// </summary>
        private static void Roll(World w, Community c, CommunityState cs, int day)
        {
            ScMilState m = c.Mil;
            List<MilContract> held = m.Board.FindAll(x => ScMilPilot.Holds(w, cs, x));      // round MIL6b: a rescue under way keeps its slot
            m.Board.Clear();
            m.Board.AddRange(held);
            m.BoardDay = day;
            GameRandom rnd = w.GetGameRandom();
            int n = Math.Max(1, Math.Min(MaxSlots, ScConfig.MilitaryContractsPerDay));
            var free = new List<int>();
            for (int i = 1; i <= n; i++) if (!held.Exists(x => x.Slot == i)) free.Add(i);
            int hp = free.Count > 0 ? free[rnd.RandomRange(0, free.Count)] : 0, pilotAt = 0;
            string pilotNo;
            if (free.Count > 0 && held.Count == 0 && (forcePilot || rnd.RandomFloat < ScConfig.MilitaryPilotChance) && ScMilPilot.Available(out pilotNo)) pilotAt = free[rnd.RandomRange(0, free.Count)];
            forcePilot = false;
            int level = ScMilitary.LevelOf(ScMilitary.Rep(c));
            int stage = HighestStage(cs.Id);
            List<HuntKind> hunts = HuntKindsHere();
            List<string> biomes = BiomesFor(w, stage);
            var count = new Dictionary<string, int>(StringComparer.Ordinal);
            var notes = new StringBuilder();
            foreach (int slot in free)
            {
                var kinds = new List<string>();
                foreach (string kd in new[] { MilContract.KindKills, MilContract.KindInfest, MilContract.KindHunt })
                {
                    int had;
                    count.TryGetValue(kd, out had);
                    if (had < 2) kinds.Add(kd);
                }
                if (hunts.Count == 0 || biomes.Count == 0) kinds.Remove(MilContract.KindHunt);
                MilContract k = slot == pilotAt ? Make(MilContract.KindPilot, slot, level, hunts, biomes, rnd, m.Board, notes) : null;
                while (k == null && kinds.Count > 0)
                {
                    string kind = kinds[rnd.RandomRange(0, kinds.Count)];
                    k = Make(kind, slot, level, hunts, biomes, rnd, m.Board, notes);
                    if (k == null) kinds.Remove(kind);
                }
                if (k == null) k = Make(MilContract.KindKills, slot, level, hunts, biomes, rnd, m.Board, notes);    // a third kill contract before none
                k.Id = m.NextContractId++;
                k.Hp = slot == hp;
                int pay = Math.Max(0, k.Kind == MilContract.KindPilot ? ScConfig.MilitaryPilotRep : ScConfig.MilitaryContractRep);
                k.Rep = k.Hp ? (int)Math.Floor(pay * ScConfig.MilitaryHighPriorityMult + 0.5f) : pay;
                m.Board.Add(k);
                int c0;
                count.TryGetValue(k.Kind, out c0);
                count[k.Kind] = c0 + 1;
            }
            m.Board.Sort((a, b) => a.Slot.CompareTo(b.Slot));
            ScRegistry.SaveAtomic();
            MilContract top = m.Board.Find(x => x.Hp && x.State == MilContract.Offered);
            if (free.Count == 1) ScPlayers.TellCommunityKey("scMilBoardRolledOne", "");   // the review's NIT-2: MilitaryContractsPerDay 1
            else if (free.Count > 1) ScPlayers.TellCommunityKey("scMilBoardRolled", "", free.Count);
            ScMilVoice.ToCommunity(OfferStem(top));
            var sb = new StringBuilder();
            foreach (MilContract k in m.Board) sb.Append(sb.Length > 0 ? "; " : "").Append(k.Slot).Append(' ').Append(Describe(k)).Append(k.Hp ? " (high priority)" : "").Append(" +").Append(k.Rep);
            ScLog.Out("military: " + cs.Label + "'s contract board for day " + day + " (level " + level + ", highest game stage online " + stage + "): " + sb
                      + (notes.Length > 0 ? " - " + notes : ""));
        }

        private static string OfferStem(MilContract k)
        {
            if (k == null) return null;
            switch (k.Kind)
            {
                case MilContract.KindInfest: return ScMilVoice.OfferInfestation;
                case MilContract.KindHunt: return ScMilVoice.OfferSpecial;
                case MilContract.KindPilot: return ScMilVoice.OfferPilot;
                default: return ScMilVoice.OfferKills;
            }
        }

        /// <summary>One contract of a kind for a slot, or null when that kind can't be made now (why into notes).</summary>
        private static MilContract Make(string kind, int slot, int level, List<HuntKind> hunts, List<string> biomes, GameRandom rnd, List<MilContract> board, StringBuilder notes)
        {
            var k = new MilContract { Slot = slot, Kind = kind, State = MilContract.Offered };
            switch (kind)
            {
                case MilContract.KindKills:
                {
                    int[] lo = ScConfig.MilitaryKillLow, hi = ScConfig.MilitaryKillHigh;
                    int i = Math.Max(0, Math.Min(level - 1, lo.Length - 1));
                    k.Target = Math.Max(1, rnd.RandomRange(lo[i], hi[i] + 1));
                    return k;
                }
                case MilContract.KindInfest:
                {
                    string why;
                    if (!InfestationFor(k, board, rnd, out why)) { notes.Append(notes.Length > 0 ? "; " : "").Append("no infestation contract: ").Append(why); return null; }
                    return k;
                }
                case MilContract.KindHunt:
                {
                    if (hunts.Count == 0 || biomes.Count == 0) return null;
                    List<HuntKind> others = hunts.FindAll(x => !board.Exists(b => b.Kind == MilContract.KindHunt && b.Zombie == x.Id));      // round MIL6b: not the same hunt twice on one board
                    if (others.Count == 0) others = hunts;
                    k.Zombie = others[rnd.RandomRange(0, others.Count)].Id;
                    k.Biome = biomes[rnd.RandomRange(0, biomes.Count)];
                    return k;
                }
                case MilContract.KindPilot:
                {
                    // round MIL6b: the crash site is chosen now - the offer says how far and which way
                    string why;
                    if (!ScMilPilot.FindSpot(ScCommunity.World, biomes, rnd, out k.At, out k.Biome, out why)) { notes.Append(notes.Length > 0 ? "; " : "").Append("no pilot to rescue: ").Append(why); return null; }
                    k.Size = Vector3i.one;
                    k.Spot = true;
                    return k;
                }
            }
            return null;
        }

        /// <summary>The biomes the community's hunts and rescues may be in now (its highest game stage online).</summary>
        internal static List<string> OpenBiomes(World w, CommunityState cs) { return BiomesFor(w, HighestStage(cs.Id)); }

        /// <summary>
        /// An infestation contract's target for the scope's community, into k: an infestation within InfestHomeRange of home that
        /// no open contract of any community names (at random), else a POI near home the roll could infest (infested when taken).
        /// False and why.
        /// </summary>
        private static bool InfestationFor(MilContract k, List<MilContract> board, GameRandom rnd, out string why)
        {
            why = null;
            if (!ScConfig.Infestations) { why = "Infestations is off"; return false; }
            Community c = ScRegistry.Community;
            if (c == null || !c.HasHome) { why = "no home"; return false; }
            var named = new HashSet<int>();
            var namedPoi = new HashSet<Vector3i>();
            Action<MilContract> note = x =>
            {
                if (x.Kind != MilContract.KindInfest || !x.Open) return;
                if (x.InfId > 0) named.Add(x.InfId);
                namedPoi.Add(x.At);
            };
            foreach (MilContract x in board) note(x);
            foreach (CommunityState cs in ScCommunities.All)
                foreach (MilContract x in cs.Community.Mil.Board) note(x);
            var free = new List<Infestation>();
            foreach (NearNest nn in ScInfestations.NearHome())
                if (nn != null && nn.Inf != null && !named.Contains(nn.Inf.Id) && !namedPoi.Contains(nn.Inf.Poi)) free.Add(nn.Inf);
            if (free.Count > 0)
            {
                Infestation inf = free[rnd.RandomRange(0, free.Count)];
                k.InfId = inf.Id;
                k.Place = inf.PoiName ?? "";
                k.Prefab = inf.Prefab ?? "";
                k.At = inf.Poi;
                k.Size = inf.Size;
                return true;
            }
            PoiEntry pe = ScInfestations.ContractCandidate(rnd, namedPoi, out why);
            if (pe == null) return false;
            k.InfId = 0;
            k.Place = pe.Display ?? "";
            k.Prefab = pe.Prefab ?? "";
            k.At = pe.Key;
            k.Size = pe.Size;
            return true;
        }

        /// <summary>The community's highest game stage among its players online (0 with none).</summary>
        private static int HighestStage(int cid)
        {
            int best = 0;
            foreach (EntityPlayer p in ScPlayers.Community(cid).ToArray())
                if (p != null) best = Math.Max(best, p.gameStage);
            return best;
        }

        /// <summary>The hunt's biomes open at a game stage (MilitarySpecialBiomeGS) that this map has.</summary>
        private static List<string> BiomesFor(World w, int stage)
        {
            var l = new List<string>();
            HashSet<string> have = MapBiomes(w);
            for (int i = 0; i < ScConfig.MilitarySpecialBiomes.Length; i++)
                if (stage >= ScConfig.MilitarySpecialBiomeStages[i] && have.Contains(ScConfig.MilitarySpecialBiomes[i].ToLowerInvariant())) l.Add(ScConfig.MilitarySpecialBiomes[i]);
            return l;
        }

        /// <summary>The biome names this map has (lower case), from a coarse scan of its biome map, once a world.</summary>
        private static HashSet<string> MapBiomes(World w)
        {
            if (mapBiomes != null) return mapBiomes;
            var s = new HashSet<string>(StringComparer.Ordinal);
            try
            {
                Vector3i min, max;
                if (w.GetWorldExtent(out min, out max))
                {
                    for (int x = min.x + MapScanStep / 2; x < max.x; x += MapScanStep)
                        for (int z = min.z + MapScanStep / 2; z < max.z; z += MapScanStep)
                        {
                            BiomeDefinition bd = w.GetBiomeInWorld(x, z);
                            if (bd != null && !string.IsNullOrEmpty(bd.m_sBiomeName)) s.Add(bd.m_sBiomeName.ToLowerInvariant());
                        }
                }
            }
            catch (Exception e)
            {
                ScLog.Once("mil-map-biomes", e);
            }
            // the review's LOW-4: an empty scan (the biome map not ready yet) is not kept - the next roll scans again
            if (s.Count == 0)
            {
                ScLog.OnceOut("mil-map-biomes-empty", "military: the biome map gave no biomes yet - GRANITE's hunts wait for the next roll's scan");
                return s;
            }
            mapBiomes = s;
            ScLog.Out("military: this map's biomes for GRANITE's hunts: " + string.Join(", ", new List<string>(s).ToArray()));
            return s;
        }

        // ------------------------------------------------------------------ the radio's acts (the server) ----

        /// <summary>
        /// radio.mil.contract (ScActionsMilitary): Accept a slot's offer, or Abandon the sender's taken contract (at the radio, or
        /// from the journal). The contract id names the row the client saw: another one there now answers scMilContractGone.
        /// Round MIL6: inPerson - taken from a patrol's soldier (ScMilPatrol): the same board and limits, no radio, no word from GRANITE on it.
        /// </summary>
        public static void Act(EntityPlayer sender, int slot, int action, int id, int cid, ScActionReply reply, bool inPerson = false)
        {
            try
            {
                if (!ScCommunity.IsHost || !ScRegistry.Loaded) { reply.Fail("scActionNotReady"); return; }
                if (slot < 1 || slot > MaxSlots || (action != ActAccept && action != ActAbandon && action != ActJournal)) { reply.Fail("scActionChanged"); return; }
                // the review's LOW-2: a journal's quest names its contract's community - one the sender is no longer of has nothing
                // of theirs to abandon here (that board fails it at midnight, or it was withdrawn); a quiet answer, no cost
                if (action == ActJournal && cid != ScRegistry.CurrentId)
                {
                    ScLog.Out("military: " + (sender != null ? sender.PlayerDisplayName : "?") + "'s journal dropped contract #" + id + " of community " + cid
                              + ", not of " + ScRegistry.Current.Label + " - nothing abandoned");
                    reply.Done();
                    return;
                }
                string why = WhyNotHere();
                if (why != null && action == ActAccept) { reply.Fail(why); return; }
                MilContract k = AtSlot(slot);
                if (k == null || k.Id != id) { reply.Fail("scMilContractGone"); return; }
                if (action == ActAccept) Accept(sender, k, reply, inPerson);
                else Abandon(sender, k, action == ActJournal, reply);
            }
            catch (Exception e)
            {
                ScLog.Once("mil-contract-act", e);
                reply.Fail("scActionNotReady");
            }
        }

        /// <summary>Why the scope's community can take no contract now (null when it can): GRANITE or the contracts off, a personal record, the channel closed.</summary>
        public static string WhyNotHere()
        {
            if (!ScConfig.Military) return L("scMilOff");
            if (!ScConfig.MilitaryContracts) return L("scMilContractsOff");
            CommunityState cs = ScRegistry.Current;
            if (cs == null || cs.Personal) return L("scMilContractsNoCommunity");
            if (!ScMilIntro.Contacted(cs)) return L("scMiliNoContact");          // round MILi: nobody answers on the military channel yet
            int fh = ScMilitary.FrozenHours();
            if (fh > 0) return ScMilitary.FrozenText(fh);
            return null;
        }

        /// <summary>The sender's platform id for a record ("" only for this machine's own player with none), or null (a client whose id did not resolve).</summary>
        private static string PidOf(EntityPlayer p)
        {
            string pid = ScPlayers.IdOf(p);
            return pid.Length > 0 || p is EntityPlayerLocal ? pid : null;
        }

        /// <summary>The view's mask of the scope's board slots this player holds taken (bit slot-1).</summary>
        public static int MineMask(EntityPlayer p)
        {
            int mask = 0;
            foreach (MilContract k in Board())
                if (k.Slot >= 1 && k.Slot <= MaxSlots && TakenBy(k, p)) mask |= 1 << (k.Slot - 1);
            return mask;
        }

        private static bool TakenBy(MilContract k, EntityPlayer p)
        {
            string pid = p != null ? PidOf(p) : null;
            return k != null && pid != null && k.State == MilContract.Taken && string.Equals(k.Taker, pid, StringComparison.Ordinal);
        }

        /// <summary>The taker online, or null (this machine's own player for the empty id).</summary>
        private static EntityPlayer TakerOnline(MilContract k)
        {
            if (k == null) return null;
            if (k.Taker.Length == 0)
            {
                EntityPlayerLocal lp = ScCommunity.LocalPlayer;
                return lp != null && ScPlayers.IdOf(lp).Length == 0 ? lp : null;
            }
            return ScPlayers.ById(k.Taker);
        }

        private static string TakerWords(MilContract k) { return string.IsNullOrEmpty(k.TakerName) ? L("scMilCallerUnknown") : k.TakerName; }

        private static void Accept(EntityPlayer sender, MilContract k, ScActionReply reply, bool inPerson)
        {
            if (k.State == MilContract.Taken) { reply.Fail(string.Format(L("scMilContractTakenAlready"), TakerWords(k))); return; }
            if (k.State != MilContract.Offered) { reply.Fail("scMilContractGone"); return; }
            string pid = PidOf(sender);
            if (pid == null) { reply.Fail("scActionNotReady"); return; }
            World w = ScCommunity.World;
            string place = "";
            if (k.Kind == MilContract.KindInfest)
            {
                Infestation inf;
                string why = null;
                if (k.InfId > 0) inf = ScInfestations.ById(k.InfId);
                else
                {
                    // an offer naming a POI: infested now (an infestation there since is taken as it is, unless another contract names it)
                    inf = ScInfestations.InfestForContract(k.At, k.Prefab, sender, out why);
                    if (inf != null && NamedByOther(k, inf.Id)) { why = "infestation #" + inf.Id + " there is another contract's"; inf = null; }
                }
                if (inf == null)
                {
                    Withdraw(k, k.InfId > 0 ? "infestation #" + k.InfId + " is gone" : "its POI could not be infested: " + why);
                    reply.Fail("scMilContractGone");
                    return;
                }
                k.InfId = inf.Id;
                k.At = inf.Poi;
                k.Size = inf.Size;
                k.Place = inf.PoiName ?? k.Place;
                ScInfestations.SetKnown(inf, true, sender);         // the scope's community knows it now: its marker
                place = inf.PoiName;
            }
            if (k.Kind == MilContract.KindHunt)
            {
                string cls = VariantFor(k.Zombie, sender.gameStage);
                if (cls == null) { Withdraw(k, "no class of " + k.Zombie + " exists now"); reply.Fail("scMilContractGone"); return; }
                Community c = ScRegistry.Community;
                Vector3 origin = c != null && c.HasHome ? new Vector3(c.Home.x, c.Home.y, c.Home.z) : sender.position;
                Vector3i spot;
                string why = "no world";
                if (w == null || !FindHuntSpot(w, k.Biome, origin, w.GetGameRandom(), out spot, out why))
                {
                    ScLog.Out("military: contract #" + k.Id + " (" + Describe(k) + ") - no spot for the hunt: " + why);
                    reply.Fail(string.Format(L("scMilHuntNoSpot"), BiomeName(k.Biome)));
                    return;
                }
                k.ZombieClass = cls;
                k.At = spot;
                k.Size = Vector3i.one;
                k.Spot = true;
            }
            if (k.Kind == MilContract.KindPilot)
            {
                // round MIL6b: the site chosen with the offer, unless somebody built or claimed there since: then another
                string why;
                if (w == null || ScRegistry.Community == null || !ScRegistry.Community.HasHome || !ScMilPilot.Available(out why)) { Withdraw(k, "no pilot to rescue here now"); reply.Fail("scMilContractGone"); return; }
                Vector3i spot;
                string biome;
                if (!ScMilPilot.StillGood(w, k.At, k.Biome))
                {
                    if (!ScMilPilot.FindSpot(w, OpenBiomes(w, ScRegistry.Current), w.GetGameRandom(), out spot, out biome, out why)) { Withdraw(k, "no crash site: " + why); reply.Fail("scMilContractGone"); return; }
                    k.At = spot;
                    k.Biome = biome;
                }
                k.TakenAt = w.worldTime;
                ScMilPilot.Begin(w, ScRegistry.Current, k);
            }
            k.State = MilContract.Taken;
            k.Taker = pid;
            k.TakerName = sender.PlayerDisplayName ?? "";
            k.TakenDay = ScRegistry.Community != null ? ScRegistry.Community.LastDay : ScCommunity.Today;
            k.Progress = 0;
            k.EntityId = -1;
            ScRegistry.SaveAtomic();
            StartQuestFor(sender, k);
            switch (k.Kind)
            {
                case MilContract.KindKills: ScPlayers.TellCommunityKey("scMilTakenKills", "", k.TakerName, k.Target); break;
                case MilContract.KindInfest: ScPlayers.TellCommunityKey("scMilTakenInfest", "", k.TakerName, ScQuests.SafeName(place)); break;
                case MilContract.KindPilot: ScPlayers.TellCommunityKey("scMilTakenPilot", "", k.TakerName, ScMilPilot.Far(k.At), ScCommunity.LocArg(ScMilPilot.DirKey(k.At))); break;
                default: ScPlayers.TellCommunityKey("scMilTakenHunt", "", k.TakerName, ScCommunity.LocArg(k.ZombieClass), BiomeArg(k.Biome)); break;
            }
            if (!inPerson) ScMilVoice.ToCaller(sender, ScMilVoice.Accepted);        // round MIL6: taken from a patrol, nobody is on the radio
            if (k.Kind == MilContract.KindHunt)
            {
                int m = Mathf.RoundToInt(Vector2.Distance(new Vector2(sender.position.x, sender.position.z), new Vector2(k.At.x, k.At.z)));
                ScCommunity.TellKey(sender, "scMilContractSighted", "", ScCommunity.LocArg(k.ZombieClass), m);
                if (!inPerson) ScMilVoice.ToCaller(sender, ScMilVoice.TargetSighted);
            }
            if (k.Kind == MilContract.KindPilot && !inPerson) ScMilVoice.ToCaller(sender, ScMilVoice.PilotSite);
            ScLog.Out("military: " + k.TakerName + " took contract #" + k.Id + " (" + Describe(k) + (k.Hp ? ", high priority" : "") + ") for " + ScRegistry.Current.Label);
            reply.Done("scMilContractInJournal");
        }

        /// <summary>Does an open contract other than k (any community's) name this infestation?</summary>
        private static bool NamedByOther(MilContract k, int infId)
        {
            foreach (CommunityState cs in ScCommunities.All)
                foreach (MilContract x in cs.Community.Mil.Board)
                    if (x != k && x.Kind == MilContract.KindInfest && x.Open && x.InfId == infId) return true;
            return false;
        }

        private static object BiomeArg(string biome)
        {
            string key = "biome_" + biome;
            return Localization.Exists(key) ? (object)ScCommunity.LocArg(key) : biome;
        }

        private static void Abandon(EntityPlayer sender, MilContract k, bool fromJournal, ScActionReply reply)
        {
            if (!TakenBy(k, sender))
            {
                // a journal removal of a quest whose contract ended already (or another's) costs nothing and says nothing
                if (fromJournal) { reply.Done(); return; }
                reply.Fail(k.State == MilContract.Taken ? "scMilContractNotYours" : "scMilContractGone");
                return;
            }
            k.State = MilContract.Abandoned;
            int loss = Math.Max(0, ScConfig.MilitaryContractAbandonRep);
            int made = loss > 0 ? ScMilitary.AddRep(-loss, "scMilWhyContractAbandoned", "contract #" + k.Id + " (" + Describe(k) + ") abandoned by " + k.TakerName
                                                     + (fromJournal ? " (the journal quest removed)" : ""), true) : 0;
            ScPlayers.TellCommunityKey("scMilContractAbandoned", "", TakerWords(k), made.ToString(CultureInfo.InvariantCulture));
            ScMilVoice.ToCaller(sender, ScMilVoice.Abandoned);
            if (!fromJournal) CloseQuestFor(k, false);
            RemoveHuntZombie(ScCommunity.World, k, false);
            if (k.Kind == MilContract.KindPilot) ScMilPilot.OnClosed(ScCommunity.World, ScRegistry.Current, k, false, "abandoned");
            ScMilitary.Count(ScRegistry.Community, "contractsabandoned");
            ScLog.Out("military: contract #" + k.Id + " of " + ScRegistry.Current.Label + " abandoned by " + k.TakerName + (fromJournal ? " (journal)" : "") + ", " + made + " reputation");
            ScRegistry.SaveAtomic();
            reply.Done(fromJournal ? "" : "scMilContractAbandonedYou");
        }

        /// <summary>A contract withdrawn with no cost (its target is gone): an offer simply goes; a taken one's quest is removed, the taker told.</summary>
        private static void Withdraw(MilContract k, string why)
        {
            bool taken = k.State == MilContract.Taken;
            k.State = MilContract.Withdrawn;
            if (taken)
            {
                ScPlayers.TellCommunityKey("scMilContractWithdrawn", "", TakerWords(k));
                CloseQuestFor(k, false);
                RemoveHuntZombie(ScCommunity.World, k, false);
                if (k.Kind == MilContract.KindPilot) ScMilPilot.OnClosed(ScCommunity.World, ScRegistry.Current, k, false, why);
            }
            ScLog.Out("military: contract #" + k.Id + " (" + Describe(k) + ") of " + ScRegistry.Current.Label + " withdrawn, no cost: " + why);
            ScRegistry.SaveAtomic();
        }

        /// <summary>
        /// A community about to retire (ScMembership: a disband into community 0, a record joining another; beside ScMilDrops.RefundAll),
        /// or (the review's LOW-3, from Tick) one whose contracts are switched off: its open contracts end with no cost and no tell -
        /// the taken ones' quests closed for takers online (a quest of an offline taker closes at their next journal report: its
        /// contract is gone), a hunt's zombie removed even with a player near it. Returns how many ended; the caller saves.
        /// </summary>
        internal static int RetireAll(CommunityState cs, string why)
        {
            int n = 0;
            if (cs == null || cs.Community == null || cs.Community.Mil.Board.Count == 0) return 0;
            try
            {
                using (ScRegistry.Use(cs.Id))
                {
                    foreach (MilContract k in cs.Community.Mil.Board)
                    {
                        if (!k.Open) continue;
                        if (k.State == MilContract.Taken)
                        {
                            CloseQuestFor(k, false);
                            RemoveHuntZombie(ScCommunity.World, k, true);
                            if (k.Kind == MilContract.KindPilot) ScMilPilot.OnClosed(ScCommunity.World, cs, k, false, why);
                        }
                        k.State = MilContract.Withdrawn;
                        n++;
                    }
                    if (n > 0) ScLog.Out("military: " + cs.Label + "'s " + n + " open contract(s) withdrawn, no cost: " + why);
                }
            }
            catch (Exception e)
            {
                ScLog.Once("mil-contract-retire", e);
            }
            return n;
        }

        /// <summary>
        /// A taken contract done (the scope's community): its reputation (quiet AddRep: this tell carries it), the taker's Influence
        /// (ScInfluenceEarn.Pay - online, else PayOffline), the community told, GRANITE's "done" line, the quest completed.
        /// </summary>
        private static void Complete(MilContract k, string why)
        {
            k.State = MilContract.Done;
            if (k.Kind == MilContract.KindKills) k.Progress = Math.Max(k.Progress, k.Target);
            int levelWas = ScMilitary.LevelOf(ScMilitary.Rep());
            int made = k.Rep > 0 ? ScMilitary.AddRep(k.Rep, k.Hp ? "scMilWhyContractHp" : "scMilWhyContract", "contract #" + k.Id + " (" + Describe(k) + ") done: " + why, true) : 0;
            bool levelUp = ScMilitary.LevelOf(ScMilitary.Rep()) > levelWas;     // GRANITE's level-up line plays instead of "done"
            EntityPlayer taker = TakerOnline(k);
            int infl = 0;
            int amount = Math.Max(0, ScConfig.MilitaryContractInfluence);
            if (amount > 0 && ScInfluence.On)
            {
                string reason = "GRANITE contract #" + k.Id;
                // online: their Leadership bonus, the daily cap and the tell ("+N Influence"); away: the cap, no bonus, no tell
                infl = taker != null ? ScInfluenceEarn.Pay(taker, amount, reason, "scMilContractInfluence") : ScInfluenceEarn.PayOffline(k.Taker, amount, reason);
            }
            string signed = made.ToString(CultureInfo.InvariantCulture);
            switch (k.Kind)
            {
                case MilContract.KindKills: ScPlayers.TellCommunityKey("scMilDoneKills", "", TakerWords(k), k.Target, signed); break;
                case MilContract.KindInfest: ScPlayers.TellCommunityKey("scMilDoneInfest", "", TakerWords(k), ScQuests.SafeName(k.Place), signed); break;
                case MilContract.KindPilot: ScPlayers.TellCommunityKey("scMilDonePilot", "", TakerWords(k), signed); break;
                default: ScPlayers.TellCommunityKey("scMilDoneHunt", "", TakerWords(k), ScCommunity.LocArg(ZombieClassShown(k)), signed); break;
            }
            if (!levelUp) ScMilVoice.ToCommunity(k.Kind == MilContract.KindPilot ? ScMilVoice.PilotHome : ScMilVoice.Done);
            CloseQuestFor(k, true);
            if (k.Kind == MilContract.KindPilot) ScMilPilot.OnClosed(ScCommunity.World, ScRegistry.Current, k, true, why);
            ScMilitary.Count(ScRegistry.Community, "contractsdone");
            ScLog.Out("military: contract #" + k.Id + " of " + ScRegistry.Current.Label + " done (" + why + "): +" + made + " reputation, +" + infl + " Influence to " + k.TakerName);
            ScRegistry.SaveAtomic();
        }

        // ---- round MIL6b: what ScMilPilot reports (the scope's community) ----

        /// <summary>The pilot is home: done.</summary>
        internal static void CompletePilot(MilContract k, string why) { if (k != null && k.State == MilContract.Taken) Complete(k, why); }

        /// <summary>The pilot died before they were home: failed.</summary>
        internal static void FailPilot(CommunityState cs, int id, string why)
        {
            MilContract k = cs.Community.Mil.Board.Find(x => x.Id == id && x.Kind == MilContract.KindPilot);
            if (k != null && k.State == MilContract.Taken) Fail(ScCommunity.World, cs.Community, k, why, true, true);
        }

        /// <summary>The wreck finds no place anywhere: withdrawn, no cost.</summary>
        internal static void WithdrawPilot(MilContract k, string why) { if (k != null && k.Open) Withdraw(k, why); }

        /// <summary>The taker's quest takes the contract's shape now: its marker at the crash site, or at home on the way back.</summary>
        internal static void UpdateQuest(MilContract k)
        {
            EntityPlayer taker = TakerOnline(k);
            if (taker == null || k.State != MilContract.Taken) return;
            QuestData d = QuestData.Of(ScRegistry.CurrentId, k);
            if (taker is EntityPlayerLocal) Reshape(FindQuest(taker, d.Cid, d.Id), d);
            else if (ScQuestNet.SendMilStart(taker, d)) SentSet(taker).Add(ShapeKey(d.Cid, k));      // one the journal has already is reshaped (ScQuestNet)
        }

        /// <summary>What a taker's marker shows: the stage and the place (the home on the way back).</summary>
        private static string ShapeKey(int cid, MilContract k)
        {
            return "shape:" + cid + ":" + k.Id + ":" + k.Stage + ":" + (k.Stage == MilContract.PilotHome ? ScZone.Home : k.At);
        }

        // ------------------------------------------------------------------ the hooks (the server) ----

        /// <summary>
        /// ModEvents.EntityKilled (ModApi): a zombie (EntityZombie: no animal, raider or NPC) killed by a player counts for their
        /// community's taken kill contracts; any entity that is a taken hunt's zombie finishes that hunt, whoever killed it.
        /// </summary>
        public static void OnEntityKilled(Entity victim, Entity killer)
        {
            try
            {
                if (!ScCommunity.IsHost || !ScRegistry.Loaded || victim == null || !On) return;
                bool hunted = false;
                foreach (CommunityState cs in ScCommunities.All)
                {
                    if (cs.Personal || hunted) continue;
                    foreach (MilContract k in cs.Community.Mil.Board)
                    {
                        if (k.Kind != MilContract.KindHunt || k.State != MilContract.Taken || k.EntityId != victim.entityId) continue;
                        using (ScRegistry.Use(cs.Id)) Complete(k, "the " + k.ZombieClass + " (entity " + victim.entityId + ") died" + (killer != null ? " (killed by " + Who(killer) + ")" : ""));
                        k.EntityId = -1;
                        hunted = true;
                        break;
                    }
                }
                if (!(victim is EntityZombie)) return;          // a hunted zombie counts as a kill too
                EntityPlayer p = killer as EntityPlayer;
                int cid;
                if (p == null || !ScPlayers.TryCommunityOf(p, out cid) || cid < 0) return;
                CommunityState own = ScCommunities.ById(cid);
                if (own == null || own.Personal) return;
                foreach (MilContract k in own.Community.Mil.Board)
                {
                    if (k.Kind != MilContract.KindKills || k.State != MilContract.Taken) continue;
                    k.Progress = Math.Min(k.Target, k.Progress + 1);
                    if (k.Progress >= k.Target)
                        using (ScRegistry.Use(cid)) Complete(k, k.Target + " zombies killed (the last by " + p.PlayerDisplayName + ")");
                    else saveOwed = true;
                }
            }
            catch (Exception e)
            {
                ScLog.Once("mil-contract-kill", e);
            }
        }

        private static string Who(Entity e)
        {
            EntityPlayer p = e as EntityPlayer;
            return p != null ? p.PlayerDisplayName : e.GetType().Name + " " + e.entityId;
        }

        /// <summary>
        /// ScInfestations.End: an infestation ended. Each community's open contract naming it: a taken one is done when it was
        /// cleared with a living player of that community within InfestDiscoverRange (the passive gain's rule), else withdrawn with no
        /// cost; an offer is withdrawn.
        /// </summary>
        public static void OnInfestationEnded(Infestation inf, string how)
        {
            try
            {
                if (!ScCommunity.IsHost || !ScRegistry.Loaded || inf == null || !On) return;     // the review's LOW-3: off pays nothing (Tick retires them)
                foreach (CommunityState cs in ScCommunities.All)
                {
                    foreach (MilContract k in cs.Community.Mil.Board)
                    {
                        if (k.Kind != MilContract.KindInfest || k.InfId != inf.Id || !k.Open) continue;
                        using (ScRegistry.Use(cs.Id))
                        {
                            if (k.State == MilContract.Taken && how == "cleared" && PlayerOfNear(cs.Id, inf))
                                Complete(k, "infestation #" + inf.Id + " at " + inf.PoiName + " cleared");
                            else Withdraw(k, "infestation #" + inf.Id + " ended (" + how + ")" + (how == "cleared" ? " with none of the community's players near" : ""));
                        }
                    }
                }
            }
            catch (Exception e)
            {
                ScLog.Once("mil-contract-infestation", e);
            }
        }

        private static bool PlayerOfNear(int cid, Infestation inf)
        {
            foreach (EntityPlayer p in ScPlayers.Community(cid).ToArray())
                if (p != null && !p.IsDead() && inf.DistanceXZ(p.position.x, p.position.z) <= ScConfig.InfestDiscoverRange) return true;
            return false;
        }

        // ------------------------------------------------------------------ the hunts ----

        /// <summary>The variant of a kind for a game stage: its tier by MilitarySpecialTierGS, else the nearest it has (lower first). Null: none exists.</summary>
        private static string VariantFor(string kind, int stage)
        {
            HuntKind h = HuntKindOf(kind);
            if (h == null) return null;
            int tier = 0;
            for (int i = 0; i < ScConfig.MilitarySpecialTierGS.Length && i < h.Tiers.Length; i++) if (stage >= ScConfig.MilitarySpecialTierGS[i]) tier = i;
            for (int d = 0; d < h.Tiers.Length; d++)
            {
                int lo = tier - d, hi = tier + d;
                if (lo >= 0 && ClassExists(h.Tiers[lo])) return h.Tiers[lo];
                if (hi < h.Tiers.Length && ClassExists(h.Tiers[hi])) return h.Tiers[hi];
            }
            return null;
        }

        private static bool BiomeIs(World w, int x, int z, string biome)
        {
            BiomeDefinition bd = w.GetBiomeInWorld(x, z);
            return bd != null && string.Equals(bd.m_sBiomeName, biome, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// A hunt's spot: the nearest point of the biome to origin (rings outward, RingStep apart, to the world's edge), then open
        /// ground within SpotSpread of it in the same biome - inside the world, not water, no prefab's bounds within 6 m, no
        /// trader area, claim or bedroll within 10 m, no enclave within 40 m. A ring further out is tried when that stretch has
        /// none. False and why when the biome has no such ground.
        /// </summary>
        internal static bool FindHuntSpot(World w, string biome, Vector3 origin, GameRandom rnd, out Vector3i spot, out string why)
        {
            spot = Vector3i.zero;
            why = null;
            Vector3i wmin, wmax;
            if (!w.GetWorldExtent(out wmin, out wmax)) { why = "no world extent"; return false; }
            DynamicPrefabDecorator dec = GameManager.Instance != null ? GameManager.Instance.GetDynamicPrefabDecorator() : null;
            int ox = Mathf.RoundToInt(origin.x), oz = Mathf.RoundToInt(origin.z);
            int maxR = Math.Max(Math.Max(Math.Abs(wmax.x - ox), Math.Abs(ox - wmin.x)), Math.Max(Math.Abs(wmax.z - oz), Math.Abs(oz - wmin.z))) + RingStep;
            int anchors = 0, rejected = 0;
            for (int r = 0; r <= maxR && anchors < 4; r += RingStep)
            {
                int n = r == 0 ? 1 : Math.Max(8, Mathf.CeilToInt(2f * Mathf.PI * r / RingStep));
                float a0 = rnd.RandomFloat * Mathf.PI * 2f;
                for (int i = 0; i < n; i++)
                {
                    float a = a0 + i * Mathf.PI * 2f / n;
                    int x = ox + Mathf.RoundToInt(Mathf.Cos(a) * r), z = oz + Mathf.RoundToInt(Mathf.Sin(a) * r);
                    if (x < wmin.x + 64 || x > wmax.x - 64 || z < wmin.z + 64 || z > wmax.z - 64) continue;
                    if (!BiomeIs(w, x, z, biome)) continue;
                    anchors++;
                    for (int t = 0; t < SpotTries; t++)
                    {
                        float ang = rnd.RandomFloat * Mathf.PI * 2f, d = Mathf.Sqrt(rnd.RandomFloat) * SpotSpread;
                        int sx = x + Mathf.RoundToInt(Mathf.Cos(ang) * d), sz = z + Mathf.RoundToInt(Mathf.Sin(ang) * d);
                        if (OpenGround(w, dec, sx, sz, biome, wmin, wmax))
                        {
                            float h = w.GetHeightAt(sx, sz);
                            spot = new Vector3i(sx, Mathf.FloorToInt(h) + 1, sz);
                            ScLog.Out("military: a hunt's spot in " + biome + " at " + spot + ", " + Mathf.RoundToInt(Vector2.Distance(new Vector2(ox, oz), new Vector2(sx, sz)))
                                      + " m from " + new Vector3i(ox, 0, oz) + " (" + anchors + " stretch(es) tried, " + rejected + " point(s) refused)");
                            return true;
                        }
                        rejected++;
                    }
                    break;              // this ring's stretch had no open ground: the next ring
                }
            }
            why = anchors == 0 ? "the map has no " + biome + " inside its edges" : "no open ground in the " + anchors + " nearest stretch(es) of " + biome + " (" + rejected + " point(s) refused)";
            return false;
        }

        internal static bool OpenGround(World w, DynamicPrefabDecorator dec, int x, int z, string biome, Vector3i wmin, Vector3i wmax)
        {
            if (x < wmin.x + 64 || x > wmax.x - 64 || z < wmin.z + 64 || z > wmax.z - 64) return false;
            if (!BiomeIs(w, x, z, biome)) return false;
            if (w.GetWaterAt(x, z)) return false;
            if (w.GetHeightAt(x, z) < 2f) return false;
            if (dec != null && dec.HasPrefabsAtXZ(x - 6, x + 6, z - 6, z + 6)) return false;
            if (w.IsWithinTraderArea(new Vector3i(x - 10, 0, z - 10), new Vector3i(x + 10, 255, z + 10))) return false;
            if (GameUtils.CheckForAnyPlayerHome(w, new Vector3i(x - 10, 0, z - 10), new Vector3i(x + 10, 255, z + 10)) != GameUtils.EPlayerHomeType.None) return false;
            if (ScEnclaves.NearEnclave(new Vector3(x + 0.5f, 0f, z + 0.5f), 40f)) return false;
            return true;
        }

        /// <summary>The scope's taken hunts: the zombie made when a community player is near its spot (chunk loaded), forgotten once it is gone from the world.</summary>
        private static void TickHunts(World w, Community c, CommunityState cs)
        {
            foreach (MilContract k in c.Mil.Board)
            {
                if (k.Kind != MilContract.KindHunt || k.State != MilContract.Taken || !k.Spot) continue;
                if (k.EntityId >= 0)
                {
                    EntityAlive e = w.GetEntity(k.EntityId) as EntityAlive;
                    if (e != null && !e.IsDead()) continue;
                    if (e != null && e.IsDead())
                    {
                        // its death passed the kill hook unseen (it should not): the hunt is done all the same
                        Complete(k, "the " + k.ZombieClass + " (entity " + k.EntityId + ") is dead");
                        k.EntityId = -1;
                        continue;
                    }
                    ScLog.Verbose("military: contract #" + k.Id + "'s " + k.ZombieClass + " (entity " + k.EntityId + ") left the world (unloaded) - made again when a player comes near");
                    k.EntityId = -1;
                }
                if (!PlayerNearSpot(cs.Id, k, HuntSpawnRange)) continue;
                Spawn(w, k, "a player of " + cs.Label + " came near");
            }
        }

        private static bool PlayerNearSpot(int cid, MilContract k, float range)
        {
            float sq = range * range;
            foreach (EntityPlayer p in ScPlayers.Community(cid).ToArray())
            {
                if (p == null || p.IsDead()) continue;
                float dx = p.position.x - k.At.x, dz = p.position.z - k.At.z;
                if (dx * dx + dz * dz <= sq) return true;
            }
            return false;
        }

        /// <summary>The hunt's zombie at its spot (Dynamic: never saved with the chunk; IsHordeZombie: no despawn while a player is about). False when its chunk is not loaded.</summary>
        private static bool Spawn(World w, MilContract k, string why)
        {
            Vector3i b = k.At;
            if (!(w.GetChunkFromWorldPos(b) is Chunk)) return false;
            int y;
            if (!ScCommunity.FindStandable(w, b.x, b.z, Mathf.RoundToInt(w.GetHeightAt(b.x, b.z)) + 1, out y)) y = Mathf.RoundToInt(w.GetHeightAt(b.x, b.z)) + 1;
            int cls = EntityClass.FromString(k.ZombieClass);
            if (!ScCommunity.ClassExists(cls)) { ScLog.Once("mil-hunt-class-" + k.ZombieClass, "military: the hunted class " + k.ZombieClass + " does not exist now (Elisk's Zombie Pack removed?)"); return false; }
            EntityAlive z = EntityFactory.CreateEntity(cls, new Vector3(b.x + 0.5f, y, b.z + 0.5f)) as EntityAlive;
            if (z == null) return false;
            z.SetSpawnerSource(EnumSpawnerSource.Dynamic);
            w.SpawnEntityInWorld(z);
            EntityEnemy en = z as EntityEnemy;
            if (en != null) en.IsHordeZombie = true;
            k.EntityId = z.entityId;
            ScLog.Out("military: contract #" + k.Id + "'s " + k.ZombieClass + " made at " + new Vector3i(b.x, y, b.z) + " (entity " + z.entityId + "): " + why);
            return true;
        }

        /// <summary>A hunt's zombie goes (the contract ended): only when no player is within HuntRemoveRange of it, or forced.</summary>
        private static void RemoveHuntZombie(World w, MilContract k, bool force)
        {
            if (w == null || k == null || k.Kind != MilContract.KindHunt || k.EntityId < 0) return;
            EntityAlive e = w.GetEntity(k.EntityId) as EntityAlive;
            int id = k.EntityId;
            k.EntityId = -1;
            if (e == null || e.IsDead()) return;
            if (!force && ScPlayers.AnyWithin(e.position, HuntRemoveRange, true))
            {
                // the review's LOW-1: it stays as an ordinary zombie - one that can despawn as the game's own do
                EntityEnemy en = e as EntityEnemy;
                if (en != null) en.IsHordeZombie = false;
                ScLog.Out("military: contract #" + k.Id + "'s " + k.ZombieClass + " (entity " + id + ") stays as an ordinary zombie: a player is near it");
                return;
            }
            w.RemoveEntity(id, EnumRemoveEntityReason.Despawned);
            ScLog.Out("military: contract #" + k.Id + "'s " + k.ZombieClass + " (entity " + id + ") removed");
        }

        // ------------------------------------------------------------------ the journal quests ----

        /// <summary>A contract's journal quest (quest_scMilContract1..4).</summary>
        public static bool IsQuest(Quest q)
        {
            return q != null && q.ID != null && q.ID.StartsWith(QuestPrefix, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>What a contract's quest is made of - the host's own and a client's (NetPackageScQuestOp kind 8) alike.</summary>
        public sealed class QuestData
        {
            public int Cid, Id, Slot, Target;
            public bool Hp, HasPlace;
            /// <summary>Round MIL6b, a pilot's: MilContract.Stage - on the way back its place is home.</summary>
            public int Stage;
            /// <summary>Zombie: the variant's class (the objective's "Kill the Feral Charger"); ZombieName: the kind's name class (the title's "Hunt a Charger").</summary>
            public string Kind = "", Place = "", Biome = "", Zombie = "", ZombieName = "";
            public Vector3i At, Size;

            public static QuestData Of(int cid, MilContract k)
            {
                bool pilot = k.Kind == MilContract.KindPilot, back = pilot && k.Stage == MilContract.PilotHome && ScZone.HasHome;
                bool place = k.Kind == MilContract.KindInfest || ((k.Kind == MilContract.KindHunt || pilot) && k.Spot);
                return new QuestData
                {
                    Cid = cid, Id = k.Id, Slot = k.Slot, Target = k.Target, Hp = k.Hp, HasPlace = place, Kind = k.Kind ?? "", Place = k.Place ?? "",
                    Biome = k.Biome ?? "", Zombie = ZombieClassShown(k) ?? "", ZombieName = KindNameClass(k) ?? "", At = back ? ScZone.Home : k.At,
                    Size = k.Kind == MilContract.KindHunt || pilot ? Vector3i.one : k.Size, Stage = k.Stage
                };
            }

            public int[] Ints() { return new[] { Cid, Slot, Target, Hp ? 1 : 0, HasPlace ? 1 : 0, At.x, At.y, At.z, Size.x, Size.y, Size.z, Stage }; }
            public string[] Strs() { return new[] { Kind, Place, Biome, Zombie, ZombieName }; }

            /// <summary>The marked place's name, in this machine's language.</summary>
            internal string PlaceName()
            {
                if (Kind == MilContract.KindPilot) return L(Stage == MilContract.PilotHome ? "scMilPilotHomeMark" : "scMilPilotSiteMark");
                return Kind == MilContract.KindHunt ? BiomeName(Biome) : Place;
            }

            public static QuestData From(int id, int[] ints, string[] strs)
            {
                Func<int, int> at = i => ints != null && i < ints.Length ? ints[i] : 0;
                Func<int, string> st = i => strs != null && i < strs.Length && strs[i] != null ? strs[i] : "";
                return new QuestData
                {
                    Id = id, Cid = at(0), Slot = at(1), Target = at(2), Hp = at(3) != 0, HasPlace = at(4) != 0,
                    At = new Vector3i(at(5), at(6), at(7)), Size = new Vector3i(at(8), at(9), at(10)),
                    Kind = st(0), Place = st(1), Biome = st(2), Zombie = st(3), ZombieName = st(4).Length > 0 ? st(4) : st(3), Stage = at(11)
                };
            }
        }

        /// <summary>The contract's quest in a player's journal (in progress), or null.</summary>
        public static Quest FindQuest(EntityPlayer player, int cid, int id)
        {
            QuestJournal j = player != null ? player.QuestJournal : null;
            if (j == null || j.quests == null) return null;
            foreach (Quest q in j.quests)
            {
                // the review's LOW-2: ids are per community - a player who changed community may hold another one's #id
                if (IsQuest(q) && q.CurrentState == Quest.QuestState.InProgress && IntVar(q, IdVar) == id && IntVar(q, CidVar) == cid) return q;
            }
            return null;
        }

        /// <summary>
        /// A contract's quest in this machine's journal, from its data: the slot's class, the title (in this machine's language), the
        /// place's marker (an infestation's building, a hunt's spot), a code and a unique id of its own (a null id once broke every
        /// player save: round n11b). Null and why; JournalNotReady while the player's record is not in (tried again).
        /// </summary>
        public static Quest StartQuestData(EntityPlayerLocal player, QuestData d, out string error)
        {
            error = null;
            try
            {
                if (player == null || d == null) { error = "no player or contract"; return null; }
                Quest had = FindQuest(player, d.Cid, d.Id);
                if (had != null) { Reshape(had, d); return null; }         // in the journal already
                string id = QuestPrefix + Mathf.Clamp(d.Slot, 1, MaxSlots).ToString(CultureInfo.InvariantCulture);
                if (QuestClass.s_Quests == null || !QuestClass.s_Quests.ContainsKey(id))
                {
                    error = "quest class " + id + " is not loaded";
                    ScLog.Once("no-mil-quest-" + id, "quest class " + id + " is not loaded - Config/quests.xml did not apply (contracts work without the journal)");
                    return null;
                }
                QuestJournal j = player.QuestJournal;
                GameManager gm = GameManager.Instance;
                if (j == null || gm == null || gm.persistentPlayers == null || gm.persistentPlayers.GetPlayerDataFromEntityID(player.entityId) == null)
                {
                    error = JournalNotReady;
                    return null;
                }
                Quest q = QuestClass.CreateQuest(id);
                if (q == null) { error = "quest class " + id + " made no quest"; return null; }
                if (d.HasPlace)
                {
                    q.SetPositionData(Quest.PositionDataTypes.POIPosition, new Vector3(d.At.x, d.At.y, d.At.z));
                    q.SetPositionData(Quest.PositionDataTypes.POISize, new Vector3(Math.Max(1, d.Size.x), 1f, Math.Max(1, d.Size.z)));
                    q.DataVariables[ScQuests.PoiNameVar] = ScQuests.SafeName(d.PlaceName());
                }
                q.DataVariables[IdVar] = d.Id.ToString(CultureInfo.InvariantCulture);
                q.DataVariables[CidVar] = d.Cid.ToString(CultureInfo.InvariantCulture);
                q.DataVariables[KindVar] = d.Kind;
                q.DataVariables[TargetVar] = d.Target.ToString(CultureInfo.InvariantCulture);
                q.DataVariables[PlaceVar] = ScQuests.SafeName(d.Place);
                q.DataVariables[BiomeVar] = d.Biome;
                q.DataVariables[ZombieVar] = d.Zombie;
                q.DataVariables[HpVar] = d.Hp ? "1" : "0";
                q.DataVariables[ScQuests.TitleVar] = ScQuests.SafeName(string.Format(L(d.Hp ? "scMilQuestTitleHp" : "scMilQuestTitle"),
                                                                                    WhatText(d.Kind, d.Target, d.Place, d.ZombieName, d.Biome)));
                string uid = "scMilContract_" + d.Cid + "_" + d.Id + "_" + player.entityId + "_"
                             + DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture) + "_" + Time.unscaledTime.ToString("R", CultureInfo.InvariantCulture);
                int code = uid.GetHashCode();
                q.QuestCode = code != 0 ? code : 1;
#if SC_V34
                q.QuestUniqueId = uid;          // round n11b's trap: a quest in progress with no unique id fails the whole player save
                j.AddQuest(q, Quest.QuestSource.QuestSystem);
#else
                j.AddQuest(q);
#endif
                if (d.Kind == MilContract.KindHunt || d.Kind == MilContract.KindPilot) j.TrackedQuest = q;         // the marked spot on screen at once
                return q;
            }
            catch (Exception ex)
            {
                ScLog.Once("mil-quest-start", ex);
                error = "the journal threw (see the log)";
                return null;
            }
        }

        /// <summary>Round MIL6b: a quest in the journal whose contract's place moved (the crash site, then home): its marker goes there. Any machine, its own journal.</summary>
        internal static void Reshape(Quest q, QuestData d)
        {
            try
            {
                if (q == null || d == null || d.Kind != MilContract.KindPilot || !d.HasPlace) return;
                Vector3 pos, want = new Vector3(d.At.x, d.At.y, d.At.z);
                q.DataVariables[ScQuests.PoiNameVar] = ScQuests.SafeName(d.PlaceName());
                if (q.GetPositionData(out pos, Quest.PositionDataTypes.POIPosition) && pos == want) return;
                q.SetPositionData(Quest.PositionDataTypes.POIPosition, want);
                q.SetPositionData(Quest.PositionDataTypes.POISize, new Vector3(Math.Max(1, d.Size.x), 1f, Math.Max(1, d.Size.z)));
                if (q.NavObject != null && NavObjectManager.HasInstance) NavObjectManager.Instance.UnRegisterNavObject(q.NavObject);
                q.NavObject = null;
                ScQuests.EnsureMapObject(q);
                ScLog.Verbose("contract #" + d.Id + "'s marker moved to " + d.At);
            }
            catch (Exception ex) { ScLog.Once("mil-quest-reshape", ex); }
        }

        /// <summary>
        /// A contract's quest closed in a player's journal - completed, or removed. Its POI data goes first: the close never unlocks
        /// a building (Patches_Quest's prefix too), and a hunt's spot has none. The removal is the code's (OnQuestRemoved ignores it).
        /// </summary>
        public static void CloseQuest(EntityPlayer player, int cid, int id, bool completed)
        {
            Quest q = FindQuest(player, cid, id);
            QuestJournal j = player != null ? player.QuestJournal : null;
            if (q == null || j == null) return;
            bool was = closingByCode;
            closingByCode = true;
            try
            {
                q.RemovePositionData(Quest.PositionDataTypes.POIPosition);
                q.RemovePositionData(Quest.PositionDataTypes.POISize);
                if (completed) q.CloseQuest(Quest.QuestState.Completed);
                else j.RemoveQuest(q);
            }
            catch (Exception ex)
            {
                ScLog.Once("mil-quest-close", ex);
            }
            finally
            {
                closingByCode = was;
            }
        }

        /// <summary>The server: the taker's quest - the host's own journal directly, a remote player's by op.</summary>
        private static void StartQuestFor(EntityPlayer taker, MilContract k)
        {
            int cid = ScRegistry.CurrentId;
            EntityPlayerLocal lp = taker as EntityPlayerLocal;
            QuestData d = QuestData.Of(cid, k);
            if (lp != null)
            {
                string error;
                Quest q = StartQuestData(lp, d, out error);
                if (q == null && error != null) ScLog.Warn("contract #" + k.Id + "'s quest could not start: " + error + " (the contract stands)");
                return;
            }
            if (ScQuestNet.SendMilStart(taker, d)) SentSet(taker).Add(cid + ":" + k.Id);
        }

        /// <summary>The server: the taker's quest closes - the host's own journal directly, a remote taker online by op (one away: their next report).</summary>
        private static void CloseQuestFor(MilContract k, bool completed)
        {
            EntityPlayer taker = TakerOnline(k);
            if (taker == null) return;
            if (taker is EntityPlayerLocal) CloseQuest(taker, ScRegistry.CurrentId, k.Id, completed);
            else ScQuestNet.SendMilClose(taker, ScRegistry.CurrentId, k.Id, completed);
        }

        private static HashSet<string> SentSet(EntityPlayer p)
        {
            string key = ScPlayers.IdOf(p);
            if (key.Length == 0) key = "entity:" + (p != null ? p.entityId : 0);
            HashSet<string> s;
            if (!questSent.TryGetValue(key, out s)) questSent[key] = s = new HashSet<string>(StringComparer.Ordinal);
            return s;
        }

        /// <summary>
        /// The host's own journal, once a session (its record in): a contract quest whose contract is no longer taken by the host's
        /// player closes (completed when it is done), and a contract they took that the journal lacks starts.
        /// </summary>
        private static void SyncHostJournal()
        {
            if (hostJournalSynced) return;
            EntityPlayerLocal lp = ScCommunity.LocalPlayer;
            GameManager gm = GameManager.Instance;
            if (lp == null || lp.QuestJournal == null || lp.QuestJournal.quests == null || gm == null || gm.persistentPlayers == null
                || gm.persistentPlayers.GetPlayerDataFromEntityID(lp.entityId) == null) return;
            hostJournalSynced = true;
            int cid;
            if (!ScPlayers.TryCommunityOf(lp, out cid)) cid = ScPlayers.NoCommunity;
            int closed = 0, started = 0;
            foreach (Quest q in lp.QuestJournal.quests.ToArray())
            {
                if (!IsQuest(q) || q.CurrentState != Quest.QuestState.InProgress) continue;
                int id = IntVar(q, IdVar), qc = IntVar(q, CidVar);
                MilContract k = qc == cid ? Find(qc, id) : null;
                if (k != null && TakenBy(k, lp)) { Reshape(q, QuestData.Of(cid, k)); continue; }
                CloseQuest(lp, qc, id, k != null && k.State == MilContract.Done);
                closed++;
            }
            CommunityState cs = ScCommunities.ById(cid);
            if (cs != null && !cs.Personal)
                foreach (MilContract k in cs.Community.Mil.Board)
                {
                    if (!TakenBy(k, lp) || FindQuest(lp, cid, k.Id) != null) continue;
                    string error;
                    if (StartQuestData(lp, QuestData.Of(cid, k), out error) != null) started++;
                    else if (error == JournalNotReady) { hostJournalSynced = false; return; }
                }
            if (closed + started > 0) ScLog.Out("military: the host's journal squared with the contract boards - " + closed + " quest(s) closed, " + started + " started");
        }

        private static int IntVar(Quest q, string key)
        {
            string v;
            int n;
            return q != null && q.DataVariables != null && q.DataVariables.TryGetValue(key, out v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? n : 0;
        }

        /// <summary>A client's journal report: its contract quests in progress (ScJournalReport kind 4: the contract id, the community in EncPerson).</summary>
        internal static void AddToReport(ScJournalReport r, Quest q)
        {
            int id = IntVar(q, IdVar);
            if (id > 0) r.Add(ScJournalReport.KindMilContract, id, IntVar(q, CidVar), ScJournalReport.FlagInProgress);
        }

        /// <summary>
        /// The server (ScQuestNet.OnReport, in the sender's community's scope): a quest whose contract is not theirs and taken any
        /// more closes (completed when it is done); a contract they took that their journal lacks starts, once a session.
        /// </summary>
        internal static void OnReport(EntityPlayer p, ScJournalReport rep)
        {
            try
            {
                int cid = ScRegistry.CurrentId;
                var held = new HashSet<int>();
                foreach (ScJournalReport.Entry e in rep.Entries)
                {
                    if (e.Kind != ScJournalReport.KindMilContract || !e.InProgress) continue;
                    MilContract k = e.EncPerson == cid ? Find(cid, e.Id) : null;
                    if (k != null && TakenBy(k, p))
                    {
                        held.Add(k.Id);
                        // round MIL6b: a pilot's contract may have moved on while the taker was away: its marker, once for each stage and place
                        if (k.Kind == MilContract.KindPilot && SentSet(p).Add(ShapeKey(cid, k))) ScQuestNet.SendMilStart(p, QuestData.Of(cid, k));
                        continue;
                    }
                    ScQuestNet.SendMilClose(p, e.EncPerson, e.Id, k != null && k.State == MilContract.Done);
                }
                CommunityState cs = ScRegistry.Current;
                if (cs == null || cs.Personal) return;
                HashSet<string> sent = SentSet(p);
                foreach (MilContract k in cs.Community.Mil.Board)
                {
                    if (!TakenBy(k, p) || held.Contains(k.Id) || sent.Contains(cid + ":" + k.Id)) continue;
                    if (ScQuestNet.SendMilStart(p, QuestData.Of(cid, k)))
                    {
                        sent.Add(cid + ":" + k.Id);
                        ScLog.Out("military: contract #" + k.Id + "'s quest sent to " + p.PlayerDisplayName + " (their journal lacked it)");
                    }
                }
            }
            catch (Exception e)
            {
                ScLog.Once("mil-contract-report", e);
            }
        }

        // ------------------------------------------------------------------ the journal's removal (every machine) ----

        /// <summary>Once a second (GameUpdate): this machine's own player's QuestRemoved is hooked (a new body after a respawn or a new world: hooked again).</summary>
        private static void HookTick()
        {
            try
            {
                float now = Time.realtimeSinceStartup;
                if (now < nextHookCheck) return;
                nextHookCheck = now + 1f;
                EntityPlayerLocal lp = GameManager.IsDedicatedServer ? null : ScCommunity.LocalPlayer;
                if (lp == hookedPlayer) return;
                Unhook();
                if (lp == null) return;
                lp.QuestRemoved += OnQuestRemoved;
                hookedPlayer = lp;
            }
            catch (Exception e)
            {
                ScLog.Once("mil-quest-hook", e);
            }
        }

        private static void Unhook()
        {
            try { if (hookedPlayer != null) hookedPlayer.QuestRemoved -= OnQuestRemoved; }
            catch (Exception e) { ScLog.Once("mil-quest-unhook", e); }
            hookedPlayer = null;
        }

        /// <summary>
        /// The player removed a contract's quest from their journal (not the code's close): the contract is abandoned - the op
        /// radio.mil.contract with the journal's action (no radio needed), on the host inline. The server checks that it is still
        /// theirs and taken: a quest of a contract that ended costs nothing.
        /// </summary>
        private static void OnQuestRemoved(Quest q)
        {
            try
            {
                if (closingByCode || !IsQuest(q)) return;       // (vanilla's RemoveQuest closes it Cancelled before the event, and fires only for an active one)
                int id = IntVar(q, IdVar), cid = IntVar(q, CidVar);
                if (id <= 0) return;
                int slot = 0;
                string qid = q.ID ?? "";
                int.TryParse(qid.Substring(Math.Min(qid.Length, QuestPrefix.Length)), NumberStyles.Integer, CultureInfo.InvariantCulture, out slot);
                ScLog.Out("military: contract #" + id + " (community " + cid + ")'s quest removed in the journal - abandoning it");
                // the review's LOW-2: the contract's community rides along (int 7) - ids are per community
                ScActions.Request(ScActionsMilitary.OpContract, new[] { 0, 0, 0, 0, slot, ActJournal, id, cid }, null,
                                  r => { if (r != null && !r.Ok) ScLog.Out("military: abandoning contract #" + id + ": " + r.Text); });
            }
            catch (Exception e)
            {
                ScLog.Once("mil-quest-removed", e);
            }
        }

        // ------------------------------------------------------------------ the save ----

        private static string Esc(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            foreach (char ch in s)
            {
                switch (ch)
                {
                    case '%': sb.Append("%25"); break;
                    case ',': sb.Append("%2C"); break;
                    case '|': sb.Append("%7C"); break;
                    case ':': sb.Append("%3A"); break;
                    case ';': sb.Append("%3B"); break;
                    case '=': sb.Append("%3D"); break;
                    case '\r': sb.Append("%0D"); break;
                    case '\n': sb.Append("%0A"); break;
                    default: sb.Append(ch); break;
                }
            }
            return sb.ToString();
        }

        private static string Unesc(string s)
        {
            if (string.IsNullOrEmpty(s) || s.IndexOf('%') < 0) return s ?? "";
            return s.Replace("%2C", ",").Replace("%7C", "|").Replace("%3A", ":").Replace("%3B", ";").Replace("%3D", "=").Replace("%0D", "\r")
                    .Replace("%0A", "\n").Replace("%25", "%");
        }

        /// <summary>
        /// milboard=: "day:12,next:57" then '|' and each contract as name:value pairs between commas (values %-escaped): id, slot,
            /// kind, hp, state (a word), rep, target, prog, inf, place, prefab, ax/ay/az, sx/sy/sz, biome, zombie, cls, spot, pst and tat (round MIL6b: a pilot's stage and when it was taken), taker
        /// (never to a client), name, tday. A reader skips the names it does not know (a later round's fields), and a contract of a kind or
        /// state it does not know (logged). An older build has no case for the key and drops it at its next save.
        /// </summary>
        internal static void Write(Community c, StringBuilder sb, bool forClients)
        {
            if (c == null || sb == null) return;
            ScMilState m = c.Mil;
            if (m.BoardDay < 0 && m.Board.Count == 0 && m.NextContractId <= 1) return;
            var s = new StringBuilder();
            s.Append("day:").Append(Num(m.BoardDay)).Append(",next:").Append(Num(m.NextContractId));
            foreach (MilContract k in m.Board)
            {
                s.Append("|id:").Append(Num(k.Id)).Append(",slot:").Append(Num(k.Slot)).Append(",kind:").Append(Esc(k.Kind)).Append(",hp:").Append(k.Hp ? "1" : "0")
                 .Append(",state:").Append(StateWords[Math.Max(0, Math.Min(StateWords.Length - 1, k.State))]).Append(",rep:").Append(Num(k.Rep));
                if (k.Kind == MilContract.KindKills) s.Append(",target:").Append(Num(k.Target)).Append(",prog:").Append(Num(k.Progress));
                if (k.Kind == MilContract.KindInfest)
                    s.Append(",inf:").Append(Num(k.InfId)).Append(",place:").Append(Esc(k.Place)).Append(",prefab:").Append(Esc(k.Prefab)).Append(",ax:").Append(Num(k.At.x)).Append(",ay:").Append(Num(k.At.y))
                     .Append(",az:").Append(Num(k.At.z)).Append(",sx:").Append(Num(k.Size.x)).Append(",sy:").Append(Num(k.Size.y)).Append(",sz:").Append(Num(k.Size.z));
                if (k.Kind == MilContract.KindHunt)
                {
                    s.Append(",biome:").Append(Esc(k.Biome)).Append(",zombie:").Append(Esc(k.Zombie));
                    if (k.ZombieClass.Length > 0) s.Append(",cls:").Append(Esc(k.ZombieClass));
                    if (k.Spot) s.Append(",spot:1,ax:").Append(Num(k.At.x)).Append(",ay:").Append(Num(k.At.y)).Append(",az:").Append(Num(k.At.z));
                }
                if (k.Kind == MilContract.KindPilot)                       // round MIL6b
                {
                    s.Append(",biome:").Append(Esc(k.Biome)).Append(",spot:1,ax:").Append(Num(k.At.x)).Append(",ay:").Append(Num(k.At.y)).Append(",az:").Append(Num(k.At.z));
                    if (k.State != MilContract.Offered)
                        s.Append(",target:").Append(Num(k.Target)).Append(",prog:").Append(Num(k.Progress)).Append(",pst:").Append(Num(k.Stage)).Append(",tat:").Append(k.TakenAt.ToString(CultureInfo.InvariantCulture));
                }
                if (k.State != MilContract.Offered)
                {
                    if (!forClients) s.Append(",taker:").Append(Esc(k.Taker));
                    s.Append(",name:").Append(Esc(k.TakerName)).Append(",tday:").Append(Num(k.TakenDay));
                }
            }
            sb.AppendLine("milboard=" + s);
        }

        internal static void Parse(Community c, string val)
        {
            if (c == null) return;
            ScMilState m = c.Mil;
            m.Board.Clear();
            string[] parts = (val ?? "").Split('|');
            foreach (string f in parts[0].Split(','))
            {
                int colon = f.IndexOf(':');
                if (colon <= 0) continue;
                int n;
                if (!int.TryParse(f.Substring(colon + 1).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) continue;
                switch (f.Substring(0, colon).Trim())
                {
                    case "day": m.BoardDay = n; break;
                    case "next": m.NextContractId = Math.Max(1, n); break;
                }
            }
            for (int i = 1; i < parts.Length; i++)
            {
                if (parts[i].Trim().Length == 0) continue;
                var k = new MilContract();
                bool stateOk = false;
                foreach (string f in parts[i].Split(','))
                {
                    int colon = f.IndexOf(':');
                    if (colon <= 0) continue;
                    string name = f.Substring(0, colon).Trim(), raw = f.Substring(colon + 1);
                    int n;
                    bool num = int.TryParse(raw.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out n);
                    switch (name)
                    {
                        case "id": if (num) k.Id = n; break;
                        case "slot": if (num) k.Slot = n; break;
                        case "kind": k.Kind = Unesc(raw).Trim(); break;
                        case "hp": k.Hp = raw.Trim() == "1"; break;
                        case "state": { int st = Array.IndexOf(StateWords, raw.Trim()); if (st >= 0) { k.State = st; stateOk = true; } break; }
                        case "rep": if (num) k.Rep = Math.Max(0, n); break;
                        case "target": if (num) k.Target = Math.Max(1, n); break;
                        case "prog": if (num) k.Progress = Math.Max(0, n); break;
                        case "inf": if (num) k.InfId = n; break;
                        case "place": k.Place = Unesc(raw); break;
                        case "prefab": k.Prefab = Unesc(raw); break;
                        case "ax": if (num) k.At.x = n; break;
                        case "ay": if (num) k.At.y = n; break;
                        case "az": if (num) k.At.z = n; break;
                        case "sx": if (num) k.Size.x = n; break;
                        case "sy": if (num) k.Size.y = n; break;
                        case "sz": if (num) k.Size.z = n; break;
                        case "biome": k.Biome = Unesc(raw).Trim(); break;
                        case "zombie": k.Zombie = Unesc(raw).Trim(); break;
                        case "cls": k.ZombieClass = Unesc(raw).Trim(); break;
                        case "spot": k.Spot = raw.Trim() == "1"; break;
                        case "taker": k.Taker = Unesc(raw); break;
                        case "name": k.TakerName = Unesc(raw); break;
                        case "tday": if (num) k.TakenDay = n; break;
                        case "pst": if (num) k.Stage = Math.Max(MilContract.PilotReach, Math.Min(MilContract.PilotHome, n)); break;     // round MIL6b
                        case "tat": { ulong u; if (ulong.TryParse(raw.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out u)) k.TakenAt = u; break; }
                        // any other name: a later round's field - skipped
                    }
                }
                if (k.Kind != MilContract.KindKills && k.Kind != MilContract.KindInfest && k.Kind != MilContract.KindHunt && k.Kind != MilContract.KindPilot)
                {
                    ScLog.Once("mil-board-kind-" + k.Kind, "registry: skipped a contract of a kind this build does not know (" + k.Kind + "): " + parts[i]);
                    continue;
                }
                if (!stateOk || k.Id <= 0 || k.Slot < 1 || k.Slot > MaxSlots)
                {
                    ScLog.Warn("registry: skipped a contract it cannot read: " + parts[i]);
                    continue;
                }
                if ((k.Kind == MilContract.KindHunt || k.Kind == MilContract.KindPilot) && k.Spot) k.Size = Vector3i.one;
                if (k.Kind == MilContract.KindKills) k.Progress = Math.Min(k.Progress, Math.Max(1, k.Target));
                m.Board.RemoveAll(x => x.Slot == k.Slot);
                m.Board.Add(k);
                if (k.Id >= m.NextContractId) m.NextContractId = k.Id + 1;
            }
            m.Board.Sort((a, b) => a.Slot.CompareTo(b.Slot));
        }

        // ------------------------------------------------------------------ the console ----

        /// <summary>A contract for the log and the console ("kill 27 zombies", "clear infestation #4 at ...", "hunt a charger (zombieChargerFeral) in desert at ...").</summary>
        public static string Describe(MilContract k)
        {
            if (k == null) return "";
            switch (k.Kind)
            {
                case MilContract.KindKills: return "kill " + k.Target + " zombies";
                case MilContract.KindInfest: return (k.InfId > 0 ? "clear infestation #" + k.InfId : "clear an infestation (not started yet: " + k.Prefab + ")") + " at " + k.Place + " " + k.At;
                case MilContract.KindHunt: return "hunt a " + k.Zombie + (k.ZombieClass.Length > 0 ? " (" + k.ZombieClass + ")" : "") + " in " + k.Biome + (k.Spot ? " at " + k.At : "");
                case MilContract.KindPilot: return "rescue a pilot in " + k.Biome + " at " + k.At + (ScZone.HasHome ? ", " + ScMilPilot.Far(k.At) + " from home" : "") + (k.State == MilContract.Taken ? ScMilPilot.Describe(ScRegistry.Current, k) : "");
                default: return k.Kind;
            }
        }

        /// <summary>sc mil's board lines.</summary>
        internal static void StatusLines(Community c, List<string> o)
        {
            ScMilState m = c.Mil;
            o.Add("contracts: " + (On ? "on" : "OFF (Military or MilitaryContracts false)") + ", board of day " + (m.BoardDay >= 0 ? m.BoardDay.ToString(CultureInfo.InvariantCulture) : "(none yet)")
                  + " (community day " + c.LastDay + "), next id " + m.NextContractId + "; renews at midnight, in " + HoursToMidnight() + " h");
            foreach (MilContract k in m.Board) o.Add("  " + Line(k));
            o.Add("  done " + Stat(c, "contractsdone") + ", failed " + Stat(c, "contractsfailed") + ", abandoned " + Stat(c, "contractsabandoned") + " (all time)");
        }

        private static int Stat(Community c, string key) { int n; return c.Mil.Stats.TryGetValue(key, out n) ? n : 0; }

        private static string Line(MilContract k)
        {
            return "slot " + k.Slot + " #" + k.Id + ": " + Describe(k) + (k.Hp ? " [HIGH PRIORITY]" : "") + " +" + k.Rep + " - " + StateWords[Math.Max(0, Math.Min(StateWords.Length - 1, k.State))]
                   + (k.State != MilContract.Offered ? " by " + k.TakerName + (k.Taker.Length > 0 ? " (" + k.Taker + ")" : "") : "")
                   + (k.Kind == MilContract.KindKills && k.State == MilContract.Taken ? ", " + k.Progress + "/" + k.Target : "")
                   + (k.Kind == MilContract.KindHunt && k.State == MilContract.Taken ? (k.EntityId >= 0 ? ", zombie in the world (entity " + k.EntityId + ")" : ", zombie not made yet") : "");
        }

        /// <summary>
        /// sc mil contract [list | roll [pilot] | done &lt;slot&gt; | fail &lt;slot&gt; | spawn &lt;slot&gt; [here] | pilot [meters]] - the console community's board. roll:
        /// a fresh board now, every contract on the old one withdrawn with no cost (taken ones' quests removed), with a downed pilot on it when asked;
        /// pilot (round MIL6b): slot 1 becomes a pilot's contract, its crash site that many meters ahead of the typing player (none: found as a board's); done and fail: a
        /// taken contract finished or failed now; spawn: a taken hunt's zombie made now at its spot (its chunk loaded), or here:
        /// beside the typing player (the spot moves there).
        /// </summary>
        public static void ConsoleCmd(List<string> p, Action<string> output, EntityPlayer me)
        {
            string sub = p.Count > 2 ? p[2].ToLowerInvariant() : "list";
            CommunityState cs = ScRegistry.Current;
            Community c = cs != null ? cs.Community : null;
            World w = ScCommunity.World;
            if (c == null || w == null) { output("[SC] mil contract: no community registry loaded yet"); return; }
            if (cs.Personal) { output("[SC] mil contract: " + cs.Label + " is a personal record - GRANITE offers contracts to communities only"); return; }
            switch (sub)
            {
                case "list":
                {
                    var o = new List<string>();
                    StatusLines(c, o);
                    foreach (string line in o) output("[SC] " + line);
                    return;
                }
                case "roll":
                {
                    if (!On) { output("[SC] contracts are off (Military " + ScConfig.Military + ", MilitaryContracts " + ScConfig.MilitaryContracts + ")"); return; }
                    foreach (MilContract k in c.Mil.Board) if (k.Open) Withdraw(k, "sc mil contract roll");
                    forcePilot = p.Count > 3 && p[3].ToLowerInvariant() == "pilot";
                    Roll(w, c, cs, c.LastDay);
                    output("[SC] a new board for " + cs.Label + " (day " + c.LastDay + "):");
                    foreach (MilContract k in c.Mil.Board) output("[SC]   " + Line(k));
                    return;
                }
                case "pilot":
                {
                    string why;
                    if (!On) { output("[SC] contracts are off (Military " + ScConfig.Military + ", MilitaryContracts " + ScConfig.MilitaryContracts + ")"); return; }
                    if (!ScMilPilot.Available(out why)) { output("[SC] no pilot's contract: " + why); return; }
                    if (c.Mil.Board.Exists(x => x.Kind == MilContract.KindPilot && x.State == MilContract.Taken)) { output("[SC] a pilot's contract is taken already - finish it first (sc mil contract)"); return; }
                    int meters = 0;
                    if (p.Count > 3 && !int.TryParse(p[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out meters)) { output("[SC] usage: sc mil contract pilot [meters ahead of you]"); return; }
                    var k = new MilContract { Slot = 1, Kind = MilContract.KindPilot, State = MilContract.Offered, Size = Vector3i.one, Spot = true, Rep = Math.Max(0, ScConfig.MilitaryPilotRep) };
                    if (meters > 0)
                    {
                        if (me == null) { output("[SC] with a distance it needs a player in the world"); return; }
                        Vector3 f = me.GetForwardVector();
                        f.y = 0f;
                        Vector3 at = me.position + f.normalized * meters;
                        k.At = new Vector3i(Mathf.FloorToInt(at.x), Mathf.FloorToInt(w.GetHeightAt(at.x, at.z)) + 1, Mathf.FloorToInt(at.z));
                        BiomeDefinition bd = w.GetBiomeInWorld(k.At.x, k.At.z);
                        k.Biome = bd != null ? bd.m_sBiomeName ?? "" : "";
                        if (!ScMilPilot.StillGood(w, k.At, k.Biome)) { output("[SC] no open ground " + meters + " m ahead of you (a building, a trader, a claim, an enclave or water): turn, or take another distance"); return; }
                    }
                    else if (!ScMilPilot.FindSpot(w, OpenBiomes(w, cs), w.GetGameRandom(), out k.At, out k.Biome, out why)) { output("[SC] no crash site: " + why); return; }
                    foreach (MilContract old in c.Mil.Board) if (old.Open && (old.Slot == 1 || old.Kind == MilContract.KindPilot)) Withdraw(old, "sc mil contract pilot");
                    c.Mil.Board.RemoveAll(x => x.Slot == 1 || x.Kind == MilContract.KindPilot);
                    k.Id = c.Mil.NextContractId++;
                    c.Mil.Board.Insert(0, k);
                    if (c.Mil.BoardDay < 0) c.Mil.BoardDay = c.LastDay;
                    ScRegistry.SaveAtomic();
                    output("[SC] " + Line(k));
                    return;
                }
                case "done":
                case "fail":
                case "spawn":
                {
                    int slot;
                    if (p.Count < 4 || !int.TryParse(p[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out slot) || slot < 1 || slot > MaxSlots)
                    {
                        output("[SC] usage: sc mil contract " + sub + " <slot 1-" + MaxSlots + ">" + (sub == "spawn" ? " [here]" : ""));
                        return;
                    }
                    MilContract k = AtSlot(slot, c);
                    if (k == null || k.State != MilContract.Taken) { output("[SC] slot " + slot + " holds no taken contract" + (k != null ? " (" + Line(k) + ")" : "")); return; }
                    if (sub == "done") { Complete(k, "sc mil contract done"); output("[SC] " + Line(k)); return; }
                    if (sub == "fail") { Fail(w, c, k, "sc mil contract fail", true); output("[SC] " + Line(k)); return; }
                    if (k.Kind != MilContract.KindHunt) { output("[SC] slot " + slot + " is not a hunt"); return; }
                    if (k.EntityId >= 0 && w.GetEntity(k.EntityId) != null) { output("[SC] its zombie is in the world already (entity " + k.EntityId + ")"); return; }
                    bool here = p.Count > 4 && p[4].ToLowerInvariant() == "here";
                    if (here)
                    {
                        if (me == null) { output("[SC] spawn here needs a player in the world"); return; }
                        Vector3 at = me.position + me.GetForwardVector() * 12f;
                        k.At = new Vector3i(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.y), Mathf.FloorToInt(at.z));
                        ScRegistry.SaveAtomic();
                    }
                    if (Spawn(w, k, "sc mil contract spawn" + (here ? " here" : ""))) output("[SC] " + Line(k));
                    else output("[SC] its spot " + k.At + " is not loaded (or its class is gone) - go near it, or add \"here\"");
                    return;
                }
                default:
                    output("[SC] usage: sc mil contract [list | roll [pilot] | done <slot> | fail <slot> | spawn <slot> [here] | pilot [meters]]");
                    return;
            }
        }
    }
}
