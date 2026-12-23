using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FV2 (2026-12-11; research favors_v2 DESIGN.md sections 2.1-2.6 and 2.8): the first half of the new recruiting flow.
    /// Every survivor first asks to see your home (Prospect.Stage):
    ///   Met       "I could use someone like you in my community." - "Show me your place first." No favor is rolled yet (a
    ///             player with no community yet gets the old favor at once and her promise is kept: Held, D38).
    ///   Visiting  "Come with me. I'll show you.": she comes with you (the shared escort below), or waits where an escort ended,
    ///             or looks around (met inside the claim already).
    ///   Seen      VisitLookSeconds inside the home's claim with her leader there (or, with nobody leading her, a player of
    ///             the community): she has looked (tooltip scVisitLooked). Her favor is rolled now (round FV3: ScFavorRoll, by her
    ///             tier, around your home), so the yes's "Go on." rows show at once on a client too. She stays her leader's hire
    ///             until the verdict talk.
    ///   the verdict "So, what do you think?" (visit.verdict; Verdict below: the user's rule) - yes: Guest, the favor asked in
    ///             the same talk; no (morale, a skilled survivor's higher bar, a full roster): Refused.
    ///   Refused   a guest at your home until RefusedUntil (VisitRefusedDays); "Things are better now. Take another look." asks
    ///             again any number of times; then she leaves (scVisitLeft), walks out of sight and is gone.
    ///   Guest     a guest at your home (sc_guest) until her favor is done and she joins (the old rows, Legacy's and Guest's).
    ///             Round FV3: a clear rolled by FV3's rules (ScFavorRoll.IsNew) asks "Mark it. Come with me." - she comes along
    ///             with the escort below, from the home to the building and back (StartFavor; "Change of plans - come with me."
    ///             picks her up again: Resume), or waits at home. The escort also ends when the favor's quest has been gone
    ///             from her leader's journal for QuestGoneSeconds (scEscortFavorGone), and a clear marked done with her at his
    ///             side (TogetherMeters) is a clear done together: EscortBondBonus Bond when she joins (OnFavorDone, D30).
    ///   Legacy    the old flow, no visit: a favor taken before this update (D17), an enclave person's (D18).
    ///
    /// The escort (D19-D24): SC's enclave-hire shape (ScEnclaveDeals.Hire): leader and owner the player (force-sent), Persist,
    /// and the synced sc_escort (her prospect id), which keeps Voice Control's contract and billing off (Patches_VoiceControl)
    /// and 0-XNPCCore's relationship writes (Patches_Relationship). Not SC's MaxFollowers; 0-XNPCCore's party cap holds
    /// (ScPartyCap.Room). It ends - she waits where she stands, a Guard order there - on "Wait here. I'll handle it myself.",
    /// Voice Control's spoken dismiss and SCore's companion window's Dismiss (her leader's), a leash (EscortLeashMeters for
    /// EscortLeashSeconds), her leader gone for 60 s (a disconnect), a side door (her Leader cvar no longer names him) and the
    /// shutdown (stripped before the save; a crash's leftover is cleaned on the first tick). The leash and the leader gone wait
    /// while she is down (the review's N5: with no player leader 0-XNPCCore pauses her bleed-out). The escorts are this
    /// session's only (host), ticked every second whoever is online (TickEscorts, the review's N6), each in the community that
    /// holds her record now (Held, the review's N7).
    /// </summary>
    public static class ScVisit
    {
        /// <summary>Synced on a survivor coming with a player: her prospect id (&gt; 0). Server writes, every machine reads.</summary>
        public const string EscortCvar = "sc_escort";
        /// <summary>Synced on a guest at your home (Refused or Guest): 1.</summary>
        public const string GuestCvar = "sc_guest";
        /// <summary>sc_favour on a prospect with no favor rolled yet (its readers test &gt; 0 only: CarriesOurMarks).</summary>
        public const int FavourMarkVisit = 3;

        /// <summary>The verdict's codes (the talk facts', the rows' values and visit.verdict's argument).</summary>
        public const int VerdictNone = 0, VerdictYes = 1, VerdictYesSkilled = 2, VerdictYesDesperate = 3, VerdictNoLow = 4,
                         VerdictNoSkilled = 5, VerdictNoRoom = 6;
        private static readonly string[] VerdictWords = { "", "yes", "yesskilled", "yesdesperate", "nolow", "noskilled", "noroom" };

        /// <summary>A disconnected leader's grace before the escort ends (D24).</summary>
        private const float LeaderGoneSeconds = 60f;
        /// <summary>A verdict a row showed is still the one applied this long after (the morale may move while a talk is open).</summary>
        private const float VerdictShownSeconds = 120f;
        /// <summary>A leaver's walk: a point this far out from home, steps re-aimed every LeaverResteer seconds.</summary>
        private const float LeaverDistance = 120f, LeaverResteer = 8f, LeaverReached = 3f;
        /// <summary>
        /// Round FV3 (D30): a clear is done together when her leader finishes it with her body within this many meters of him
        /// (horizontal) - "fought beside you": with him at the building as its last sleeper falls.
        /// </summary>
        internal const float TogetherMeters = 60f;
        /// <summary>
        /// Round FV3: a favor escort ends when her leader's journal has not held her favor's quest for this long (the quest was
        /// abandoned or removed). A client's journal reports itself once a second on a change: the grace covers its first report.
        /// </summary>
        private const float QuestGoneSeconds = 15f;

        private sealed class Escort
        {
            public int Id;
            /// <summary>The community that holds her record (Held keeps it in step after a merge or a disband).</summary>
            public int Cid;
            /// <summary>Her prospect record itself: a merge or a disband moves the object, stamped with its new CommunityId (N7).</summary>
            public Prospect Record;
            public int LeaderId;
            public float FarSince = -1f;
            public float GoneSince = -1f;
            /// <summary>The review's N5: "kept while she is down" logged for this escort (once per down).</summary>
            public bool DownLogged;
            /// <summary>Round FV3: since when her leader's journal has not held her favor's quest (QuestGoneSeconds), -1 held.</summary>
            public float QuestGoneSince = -1f;
            /// <summary>
            /// Round FV6 (the delta review's NIT 2): a partner's escort only - where the body was last seen loaded
            /// (TickEscort; zero: never). Stop leaves an unloaded partner's NpcPos here (ScFavorPartner.TickLost
            /// reads it), not where they waited before the escort.
            /// </summary>
            public Vector3i LastAt;
        }

        private sealed class Leaver
        {
            public int Id;
            public ulong Born;
            public string Name = "";
            public Vector3 Away;
            public Vector3 Next;
            public float SteeredAt = -1f;
        }

        private struct Shown
        {
            public int Verdict;
            public float At;
        }

        private static readonly Dictionary<int, Escort> escorts = new Dictionary<int, Escort>();
        private static readonly Dictionary<int, float> lookSince = new Dictionary<int, float>();
        private static readonly List<Leaver> leavers = new List<Leaver>();
        private static readonly Dictionary<long, Shown> shown = new Dictionary<long, Shown>();
        private static readonly List<Prospect> scratch = new List<Prospect>();
        private static readonly List<Escort> escortScratch = new List<Escort>();
        private static int converted, started, seen, accepted, refused, left, ended, cleaned;
        private static int favorEscorts, together, questGone;      // round FV3

        /// <summary>Game start (ScConfig.Reset) and the world's end: this session's escorts, look clocks, leavers and shown verdicts go.</summary>
        public static void Reset()
        {
            escorts.Clear();
            lookSince.Clear();
            leavers.Clear();
            shown.Clear();
            converted = started = seen = accepted = refused = left = ended = cleaned = 0;
            favorEscorts = together = questGone = 0;
            ScTour.Reset();                  // round TG1: the tours go with the escorts
        }

        // ------------------------------------------------------------------ the stage word (the registry text) ----

        public static VisitStage StageOf(string word)
        {
            switch ((word ?? "").Trim().ToLowerInvariant())
            {
                case "met": return VisitStage.Met;
                case "visiting": return VisitStage.Visiting;
                case "seen": return VisitStage.Seen;
                case "refused": return VisitStage.Refused;
                case "guest": return VisitStage.Guest;
                default: return VisitStage.Legacy;
            }
        }

        public static string StageWord(VisitStage s)
        {
            switch (s)
            {
                case VisitStage.Met: return "met";
                case VisitStage.Visiting: return "visiting";
                case VisitStage.Seen: return "seen";
                case VisitStage.Refused: return "refused";
                case VisitStage.Guest: return "guest";
                default: return "legacy";
            }
        }

        /// <summary>A verdict code from a row's word (ScVerdict's value), or VerdictNone.</summary>
        public static int VerdictOf(string word)
        {
            string w = (word ?? "").Trim().ToLowerInvariant();
            for (int i = 1; i < VerdictWords.Length; i++) if (VerdictWords[i] == w) return i;
            return VerdictNone;
        }

        public static string VerdictWord(int v) { return v > 0 && v < VerdictWords.Length ? VerdictWords[v] : "none"; }

        public static bool IsYes(int v) { return v == VerdictYes || v == VerdictYesSkilled || v == VerdictYesDesperate; }

        /// <summary>
        /// D17, the registry's read of a prospect with no stage= line (a save from before FV2; the server always writes one, so a
        /// client's copy never converts): a favor already taken on (or done, or an enclave person's) keeps the old flow, Legacy;
        /// one not taken yet starts over with the visit, Met, its favor rolled again after the visit.
        /// </summary>
        public static void ConvertOld(Prospect p)
        {
            if (p == null) return;
            p.StageRead = true;
            if (p.Started || p.Done || p.EncPersonId > 0) { p.Stage = VisitStage.Legacy; return; }
            p.Stage = VisitStage.Met;
            p.Favour = FavourKind.None;
            p.PoiPos = Vector3i.zero;
            p.PoiName = "";
            p.PoiWidth = p.PoiDepth = 0;
            p.ItemCount = 0;
            converted++;
            ScLog.Out(p.Name + "'s favor was never taken on (a save from before the home visit) - she asks to see the home first now (round FV2, D17)");
        }

        /// <summary>Asked, but not yet a yes: the favor rows and the join stay closed (Met, Visiting, Seen, Refused).</summary>
        public static bool BeforeYes(Prospect p)
        {
            return p != null && (p.Stage == VisitStage.Met || p.Stage == VisitStage.Visiting || p.Stage == VisitStage.Seen || p.Stage == VisitStage.Refused);
        }

        /// <summary>sc_favour's value for this prospect: her favor's kind, or FavourMarkVisit while none is rolled.</summary>
        public static int FavourMark(Prospect p)
        {
            return p == null ? 0 : p.Favour != FavourKind.None ? (int)p.Favour : FavourMarkVisit;
        }

        // ------------------------------------------------------------------ the prospect's start (ScFavours.Ensure) ----

        /// <summary>
        /// ScFavours.Ensure, a new prospect (server): Met, her tier, desperation (DesperateChance, once) and where you met her; no
        /// favor yet - except for a player with no community yet (multiplayer's own relations, D38), whose favor is rolled now
        /// and held: she still comes to see the home later, and her verdict is always yes.
        /// </summary>
        internal static void Begin(Prospect p, EntityAlive npc, EntityPlayer player, GameRandom rnd)
        {
            p.Stage = VisitStage.Met;
            p.StageRead = true;
            RollPerson(p, npc, rnd);
            if (ScTalkContext.NoCommunity(player))
            {
                ScFavours.Roll(p, npc.position, rnd);
                p.Held = true;
            }
        }

        /// <summary>
        /// ScFavours.Ensure, a prospect already there (server): one converted from an older save gets her tier and desperation now;
        /// a Met one asked by a player with no community yet gets the held favor (D38). Saves and re-marks when it changed.
        /// </summary>
        internal static void Touch(Prospect p, EntityAlive npc, EntityPlayer player)
        {
            if (p == null || npc == null || p.Stage == VisitStage.Legacy || !ScRegistry.Loaded) return;
            bool changed = false;
            GameRandom rnd = npc.rand ?? (ScCommunity.World != null ? ScCommunity.World.GetGameRandom() : null);
            if (p.Tier <= 0)
            {
                RollPerson(p, npc, rnd);
                changed = true;
            }
            if (p.Stage == VisitStage.Met && p.Favour == FavourKind.None && ScTalkContext.NoCommunity(player))
            {
                ScFavours.Roll(p, npc.position, rnd);
                p.Held = true;
                changed = true;
                ScLog.Out(p.Name + " asks " + (player != null ? player.PlayerDisplayName : "a player") + " (no community yet) for a favor: " + ScFavours.Describe(p) + " - held: she still comes to see the home later and says yes (round FV2, D38)");
            }
            // round FV3: a clear of FV3's rules not taken on whose building another task took since her look - rolled again now,
            // before this talk's rows are chosen (a client's facts are built after this). The FV3 review: N5 tells the
            // talker when a guest's heard clear changes, N6 rolls a favor for one with none, N9 upgrades an unheard
            // older favor
            if (ScFavorRoll.Refresh(p, npc, player)) changed = true;
            if (!changed) return;
            ScCommunity.SetSynced(npc, "sc_favour", FavourMark(p));
            ScRegistry.SaveAtomic();
        }

        private static void RollPerson(Prospect p, EntityAlive npc, GameRandom rnd)
        {
            p.Tier = Math.Max(1, Math.Min(3, ScSkills.RecruitTier(npc) + 1));
            float chance = ScConfig.DesperateChance[p.Tier - 1];
            p.Desperate = chance > 0f && (rnd != null ? rnd.RandomFloat : UnityEngine.Random.value) < chance;
            if (p.MetPos == Vector3i.zero) p.MetPos = npc.GetBlockPosition();
        }

        // ------------------------------------------------------------------ the verdict (the user's rule) ----

        /// <summary>
        /// The verdict now (server; the community in scope): a full roster - no room; a held favor (D38) - the tier's yes; her
        /// tier's bar met (T1 VisitMoraleT1, T2 and T3 VisitMoraleSkilled) - the tier's yes; desperate - yes all the same; a skilled
        /// survivor below VisitMoraleT1 and anyone T1 below it - no (low); a skilled survivor between the bars - no (skilled).
        /// </summary>
        public static int Verdict(Prospect p)
        {
            if (p == null) return VerdictNone;
            if (ScRegistry.Members.Count >= ScConfig.MaxMembers) return VerdictNoRoom;
            bool skilled = p.Tier >= 2;
            int yes = skilled ? VerdictYesSkilled : VerdictYes;
            if (p.Held) return yes;
            int morale = ScRegistry.Community.Morale;
            if (morale >= (skilled ? ScConfig.VisitMoraleSkilled : ScConfig.VisitMoraleT1)) return yes;
            if (p.Desperate) return VerdictYesDesperate;
            if (!skilled || morale < ScConfig.VisitMoraleT1) return VerdictNoLow;
            return VerdictNoSkilled;
        }

        private static long ShownKey(int npcId, int playerId) { return ((long)npcId << 32) ^ (uint)playerId; }

        /// <summary>Server: the verdict a talk showed this player (a row's requirement, the talk facts) - visit.verdict applies it.</summary>
        internal static void NoteShown(int npcId, EntityPlayer player, int verdict)
        {
            if (player == null || verdict == VerdictNone) return;
            shown[ShownKey(npcId, player.entityId)] = new Shown { Verdict = verdict, At = Time.realtimeSinceStartup };
        }

        private static bool WasShown(int npcId, EntityPlayer player, int verdict)
        {
            Shown s;
            return player != null && shown.TryGetValue(ShownKey(npcId, player.entityId), out s) && s.Verdict == verdict
                   && Time.realtimeSinceStartup - s.At <= VerdictShownSeconds;
        }

        // ------------------------------------------------------------------ reads for the rows (any machine) ----

        /// <summary>A survivor coming with a player (the synced sc_escort; 0 on a client once cleared).</summary>
        public static bool IsEscortBody(EntityAlive e)
        {
            return e != null && e.Buffs != null && e.Buffs.GetCustomVar(EscortCvar) > 0f;
        }

        /// <summary>Who leads this escort (her Leader cvar), or 0.</summary>
        public static int EscortLeader(EntityAlive npc)
        {
            return IsEscortBody(npc) ? Math.Max(0, (int)npc.Buffs.GetCustomVar("Leader")) : 0;
        }

        /// <summary>The home's claim holds her (server: the zone; a client: the talk facts).</summary>
        public static bool InZone(EntityAlive npc)
        {
            if (npc == null) return false;
            if (!ScCommunity.IsHost)
            {
                ScTalkFacts f = ScTalkContext.Facts(npc.entityId);
                return f != null && f.VisitInZone;
            }
            return ScZone.HasHome && ScZone.Contains(npc.position);
        }

        /// <summary>
        /// 0-XNPCCore's party has room for her with this player (D20; server: ScPartyCap.Room, a client: the talk facts). SC's own
        /// MaxFollowers never counts an escort.
        /// </summary>
        public static bool PartyRoom(EntityAlive npc, EntityPlayer player)
        {
            if (npc == null || player == null) return false;
            if (!ScCommunity.IsHost)
            {
                ScTalkFacts f = ScTalkContext.Facts(npc.entityId);
                return f == null || f.EscortRoom;
            }
#if SC_V34
            return ScPartyCap.Room(npc, player);
#else
            return true;
#endif
        }

        /// <summary>The community in scope's guests and visitors now (Visiting, Seen, Refused, Guest), but not this one.</summary>
        public static int GuestCount(int exceptId)
        {
            int n = 0;
            foreach (Prospect p in ScRegistry.Prospects.Values)
            {
                // round FV6: a partner is her favor's, no visitor
                if (p.Id == exceptId || ScFavorPartner.IsPartner(p)) continue;
                if (p.Stage == VisitStage.Visiting || p.Stage == VisitStage.Seen || p.Stage == VisitStage.Refused || p.Stage == VisitStage.Guest) n++;
            }
            return n;
        }

        /// <summary>Room for one more visitor (D16; server: the count, a client: the talk facts). MaxGuests 0: no cap.</summary>
        public static bool GuestRoom(EntityAlive npc)
        {
            if (npc == null) return false;
            if (!ScCommunity.IsHost)
            {
                ScTalkFacts f = ScTalkContext.Facts(npc.entityId);
                return f == null || f.GuestRoom;
            }
            return ScConfig.MaxGuests <= 0 || GuestCount(npc.entityId) < ScConfig.MaxGuests;
        }

        /// <summary>The guest cap's tooltip text (the grayed row's words).</summary>
        public static string GuestCapText(EntityAlive npc)
        {
            int cap = ScConfig.MaxGuests;
            if (npc != null && !ScCommunity.IsHost)
            {
                ScTalkFacts f = ScTalkContext.Facts(npc.entityId);
                if (f != null && f.GuestCap > 0) cap = f.GuestCap;
            }
            return string.Format(Localization.Get("scGuestCap"), cap);
        }

        /// <summary>
        /// The verdict a row shows (ScVerdict): the server's own now (noted, so visit.verdict applies what was shown), a client's
        /// from the talk facts.
        /// </summary>
        public static int VerdictFor(EntityAlive npc, EntityPlayer player)
        {
            if (npc == null) return VerdictNone;
            if (!ScCommunity.IsHost)
            {
                ScTalkFacts f = ScTalkContext.Facts(npc.entityId);
                return f != null ? f.Verdict : VerdictNone;
            }
            Prospect p = ScRegistry.OwnProspect(npc.entityId);
            if (p == null || (p.Stage != VisitStage.Seen && p.Stage != VisitStage.Refused)) return VerdictNone;
            int v = Verdict(p);
            NoteShown(npc.entityId, player, v);
            return v;
        }

        /// <summary>The ask's tooltip (scVisitBar50 / 80 / Any; none for a held favor): what her verdict will need.</summary>
        public static string BarTip(Prospect p)
        {
            if (p == null || p.Held || !BeforeYes(p)) return "";
            if (p.Desperate) return Localization.Get("scVisitBarAny");
            return p.Tier >= 2 ? string.Format(Localization.Get("scVisitBar80"), ScConfig.VisitMoraleSkilled)
                               : string.Format(Localization.Get("scVisitBar50"), ScConfig.VisitMoraleT1);
        }

        /// <summary>
        /// The talk card's short bar (D10; the {snapbond} label, a member's Bond there): before her verdict, not for a held favor -
        /// "Morale 50+", "Morale 80+" or "Desperate". "" for anyone else. Any machine (a client: the facts, else its copy).
        /// </summary>
        public static string CardBar(EntityAlive npc)
        {
            if (npc == null) return "";
            int stage, tier;
            bool desperate, held;
            ScTalkFacts f = ScCommunity.IsHost ? null : ScTalkContext.Facts(npc.entityId);
            if (f != null && f.VisitStage != ScTalkFacts.NoStage)
            {
                stage = f.VisitStage;
                tier = f.VisitTier;
                desperate = f.VisitDesperate;
                held = f.VisitHeld;
            }
            else
            {
                Prospect p = ScRegistry.GetProspect(npc.entityId);
                if (p == null) return "";
                stage = (int)p.Stage;
                tier = p.Tier;
                desperate = p.Desperate;
                held = p.Held;
            }
            if (held || stage < (int)VisitStage.Met || stage > (int)VisitStage.Refused || tier <= 0) return "";
            if (desperate) return Localization.Get("scSnapBarDesperate");
            return string.Format(Localization.Get("scSnapBarMorale"), tier >= 2 ? ScConfig.VisitMoraleSkilled : ScConfig.VisitMoraleT1);
        }

        // ------------------------------------------------------------------ the talk facts (server) ----

        /// <summary>ScTalkContext.Build: the visit's part of the facts for player p (the community in scope).</summary>
        internal static void FillFacts(ScTalkFacts f, EntityPlayer player, EntityAlive npc, Prospect pr, bool visitOk)
        {
            f.VisitOk = visitOk;
            f.GuestCap = ScConfig.MaxGuests;
            if (pr == null) return;
            f.VisitStage = (int)pr.Stage;
            f.VisitTier = pr.Tier;
            f.VisitDesperate = pr.Desperate;
            f.VisitHeld = pr.Held;
            f.VisitInZone = ScZone.HasHome && ScZone.Contains(npc.position);
            f.EscortRoom = PartyRoom(npc, player);
            f.GuestCount = GuestCount(npc.entityId);
            f.GuestRoom = ScConfig.MaxGuests <= 0 || f.GuestCount < ScConfig.MaxGuests;
            f.EscortBy = EscortLeader(npc);
            f.VisitHired = ScCommunity.HiredBy(npc) > 0;          // the review's N4: Resume's own refusal (ScHired)
            if (pr.Stage == VisitStage.Seen || pr.Stage == VisitStage.Refused)
            {
                f.Verdict = Verdict(pr);
                NoteShown(npc.entityId, player, f.Verdict);
            }
        }

        // ------------------------------------------------------------------ the verbs (server; ScActionsVisit's ops) ----

        /// <summary>
        /// "Come with me. I'll show you." (visit.start): Met becomes Visiting - she comes with the player (the escort; round PT1:
        /// inside the claim already too, so the tour starts), or, with 0-XNPCCore's party full, waits where she stands (D20; inside
        /// the claim she looks around where she stands, the look clock). null when it went ahead (partyFull says which), else the
        /// refusal's key ("" silent).
        /// </summary>
        internal static string Start(Prospect p, EntityAlive npc, EntityPlayer player, out bool partyFull)
        {
            partyFull = false;
            if (p == null || npc == null || player == null || npc.IsDead()) return "";
            if (p.Stage != VisitStage.Met) return "";
            if (!ScZone.HasHome) return ScZone.NeedHomeKey();
            if (ScConfig.MaxGuests > 0 && GuestCount(p.Id) >= ScConfig.MaxGuests) return "";        // the row is grayed with its words
            p.Stage = VisitStage.Visiting;
            started++;
            if (ScZone.Contains(npc.position))
            {
                // round PT1 (play-test): inside the claim she stood where she was told to wait (the Guard order) and only the look
                // clock ran - no tour. With room in 0-XNPCCore's party she comes along with the player as from outside (the escort:
                // her wait order lifted), so the tour starts once both are in the claim (TickLook); without room, or as his hired
                // companion already, the look clock as before
                if (ScCommunity.HiredBy(npc) <= 0 && PartyRoom(npc, player))
                {
                    Hire(p, npc, player);
                    ScLog.Out(p.Name + " is shown " + ScRegistry.Current.Label + "'s home by " + player.PlayerDisplayName + " - inside the claim already, she comes along with "
                              + player.PlayerDisplayName + " for the tour (rounds FV2 and PT1: tier " + p.Tier + (p.Desperate ? ", desperate" : "") + (p.Held ? ", held favor" : "") + ")");
                }
                else
                {
                    if (ScCommunity.HiredBy(npc) <= 0) Wait(npc);       // round NB1: the talk no longer told her to wait - the look clock needs her here
                    ScLog.Out(p.Name + " is shown " + ScRegistry.Current.Label + "'s home by " + player.PlayerDisplayName + " - inside the claim already, she looks around"
                              + (ScCommunity.HiredBy(npc) > 0 ? " (the player's hired companion already)" : " (0-XNPCCore's party is full: no escort)") + " (rounds FV2 and PT1)");
                }
            }
            else if (ScCommunity.HiredBy(npc) > 0)
            {
                // the player's own paid companion (D9: she may be asked): she follows him already, under her contract - no escort
                ScLog.Out(p.Name + " comes along to see the home as " + player.PlayerDisplayName + "'s hired companion already (no escort; round FV2)");
            }
            else if (PartyRoom(npc, player))
            {
                Hire(p, npc, player);
                ScLog.Out(p.Name + " comes with " + player.PlayerDisplayName + " to see the home (round FV2: tier " + p.Tier + (p.Desperate ? ", desperate" : "") + (p.Held ? ", held favor" : "") + ")");
            }
            else
            {
                partyFull = true;
                Wait(npc);
                ScLog.Out(p.Name + " would come with " + player.PlayerDisplayName + " to see the home, but 0-XNPCCore's party is full - she waits where she stands (round FV2)");
            }
            p.NpcPos = npc.GetBlockPosition();
            ScRegistry.SaveAtomic();
            return null;
        }

        /// <summary>
        /// "Change of plans - come with me." (escort.start): a visitor nobody leads, outside the claim, comes along again - Visiting,
        /// or Seen (the review's S2: sent to wait after the look; she keeps her stage, the verdict is at the home). Round FV3: or a
        /// guest whose clear (FV3's rules) is taken on and not done yet, anywhere (FavorEscortable).
        /// </summary>
        internal static string Resume(Prospect p, EntityAlive npc, EntityPlayer player, out bool partyFull)
        {
            partyFull = false;
            if (p == null || npc == null || player == null || npc.IsDead()) return "";
            if ((p.Stage != VisitStage.Visiting && p.Stage != VisitStage.Seen && !FavorEscortable(p)) || escorts.ContainsKey(p.Id) || IsEscortBody(npc)) return "";
            if (ScCommunity.HiredBy(npc) > 0) return "scAlreadyHired";
            if (!PartyRoom(npc, player)) { partyFull = true; return null; }
            Hire(p, npc, player);
            ScRegistry.SaveAtomic();
            if (p.Stage == VisitStage.Guest) favorEscorts++;
            // round FV6: a partner found in the building comes along home (ScFavorPartner.Escortable)
            ScLog.Out(p.Name + " comes with " + player.PlayerDisplayName + " again (" + (ScFavorPartner.IsPartner(p) ? "home, as the partner a survivor asked for; round FV6"
                      : p.Stage == VisitStage.Guest ? "for her favor, " + p.PoiName + "; round FV3" : "round FV2") + ")");
            return null;
        }

        /// <summary>
        /// Round FV3 (D29): a guest's clear rolled by FV3's rules, taken on ("Mark it.") and not done - she may come along. Not
        /// D38's held favor nor an FV2 guest's older favor (D17: their flow stays as it was). Round FV5 (D35): her
        /// raider crew's too, taken on ("Come with me." / "I'll handle it myself.") and not done.
        /// </summary>
        public static bool FavorEscortable(Prospect p)
        {
            // round FV4: a keepsake too - "Come with me." to her old place and back (D29); round FV5: a raider crew's.
            // Round FV6: a partner favor too (she comes along to look), and the partner found, home too until the join
            // (ScFavorPartner.Escortable; the review of 68f2de84, SF2)
            return p != null && p.Stage == VisitStage.Guest
                   && ((ScFavorRoll.IsNew(p) && (p.Favour == FavourKind.Poi || p.Favour == FavourKind.Keepsake || p.Favour == FavourKind.Raiders
                                                 || p.Favour == FavourKind.Partner)
                        && p.Started && !p.Done)
                       || ScFavorPartner.Escortable(p));
        }

        /// <summary>
        /// Round FV3 (D29): "Mark it. Come with me." (favour.start with its escort argument, after the favor is marked taken on):
        /// she comes with the player to the building and back - the escort, from the home. Already with him, or his own paid
        /// companion (D9: she follows him under her contract): nothing more. 0-XNPCCore's party full: she waits (partyFull). null
        /// when it went ahead, else the refusal's key ("" silent: someone else's escort, a favor she cannot come along for).
        /// </summary>
        internal static string StartFavor(Prospect p, EntityAlive npc, EntityPlayer player, out bool partyFull)
        {
            partyFull = false;
            if (p == null || npc == null || player == null || npc.IsDead() || !FavorEscortable(p)) return "";
            Escort e;
            if (escorts.TryGetValue(p.Id, out e) || IsEscortBody(npc))
                return (e != null ? e.LeaderId : EscortLeader(npc)) == player.entityId ? null : "";
            int hirer = ScCommunity.HiredBy(npc);
            if (hirer > 0)
            {
                if (hirer != player.entityId) return "scAlreadyHired";
                ScLog.Out(p.Name + " comes along to " + p.PoiName + " as " + player.PlayerDisplayName + "'s hired companion already (no escort; round FV3)");
                return null;
            }
            if (!PartyRoom(npc, player))
            {
                partyFull = true;
                ScLog.Out(p.Name + " would come with " + player.PlayerDisplayName + " to " + p.PoiName + ", but 0-XNPCCore's party is full - she waits (round FV3)");
                return null;
            }
            Hire(p, npc, player);
            favorEscorts++;
            ScRegistry.SaveAtomic();
            ScLog.Out(p.Name + " comes with " + player.PlayerDisplayName + (p.Favour == FavourKind.Raiders ? " to the raiders at " : " to clear ") + p.PoiName
                      + " (tier " + p.PoiTier + ") for her favor (round " + (p.Favour == FavourKind.Raiders ? "FV5" : "FV3") + ")");
            return null;
        }

        /// <summary>
        /// Round FV3 (D30), ScFavours.MarkDone (server): her clear is done - by the player she came with (her escort's leader, or
        /// her hirer when she came as his paid companion, D9), with her body alive within TogetherMeters of him: it was done
        /// together (Prospect.ClearedTogether, saved: EscortBondBonus Bond when she joins, ScCommunity.Admit). Only a clear of
        /// FV3's rules (D17). The caller saves.
        /// The FV3 review's N2: whoever's report marked it done (a shared favor: another player of the community may
        /// report the clear first), it is her leader's own distance that counts, and the leader it is credited to
        /// (Prospect.ClearedWith, N3: the Bond history names him).
        /// The delta review's NIT3: never when her building already read cleared as her favor was taken on
        /// (Prospect.ClearedBeforeTaken, set by favour.start).
        /// </summary>
        internal static void OnFavorDone(Prospect p, EntityAlive npc, EntityPlayer by)
        {
            // round FV4: a keepsake's find too (ScFavorKeepsake.Take calls this as the box is searched: found with her
            // beside you). Round FV5 (D35): her raider crew destroyed counts the same (ScFavorRaiders.OnDestroyed) -
            // its "by" is the player who killed the last of them, or her leader. Round FV6: her partner home
            // (ScFavorPartner's arrival: brought home with her at her leader's side)
            if (p == null || p.ClearedTogether || (p.Favour != FavourKind.Poi && p.Favour != FavourKind.Keepsake && p.Favour != FavourKind.Raiders
                                                   && p.Favour != FavourKind.Partner)
                || !ScFavorRoll.IsNew(p)) return;
            string reporter = by != null ? by.PlayerDisplayName : "a report";
            // the FV3 delta review's NIT3: the building already read cleared when the favor was taken on ("Mark
            // it." on a building cleared before) - its quest completed at once, no clear was done with her (as
            // N1's "Actually, I've already cleared that."), whoever leads or hired her
            if (p.ClearedBeforeTaken)
            {
                ScLog.Out(p.Name + "'s clear was done (" + reporter + ") - " + p.PoiName
                          + " already read clear when her favor was taken on, so it was not done together"
                          + " (the FV3 delta review's NIT3)");
                return;
            }
            Escort e;
            bool session = escorts.TryGetValue(p.Id, out e) && ReferenceEquals(e.Record, p);
            int leader = session ? e.LeaderId : EscortLeader(npc);
            if (leader <= 0) leader = ScCommunity.HiredBy(npc);         // her paid companion's contract (D9): she came along all the same
            if (leader <= 0) return;
            EntityPlayer lead = by != null && by.entityId == leader ? by : ScPlayers.ByEntity(leader);
            if (lead == null || lead.IsDead() || npc == null || npc.IsDead())
            {
                ScLog.Out(p.Name + "'s clear was done (" + reporter + ") - not with her at her leader's side (" + (npc == null || npc.IsDead() ? "her body is not loaded" : "her leader is not here") + "; round FV3)");
                return;
            }
            float d = ScRunners.XZ(npc.position, lead.position);
            if (d > TogetherMeters)
            {
                ScLog.Out(p.Name + "'s clear was done (" + reporter + ") with her " + Mathf.RoundToInt(d) + " m from " + lead.PlayerDisplayName + " (more than " + TogetherMeters + " m) - not together (round FV3)");
                return;
            }
            p.ClearedTogether = true;
            p.ClearedWith = lead.PlayerDisplayName ?? "";
            together++;
            ScLog.Out(p.Name + (p.Favour == FavourKind.Raiders ? " destroyed the raiders at " : " cleared ") + p.PoiName + " together with " + lead.PlayerDisplayName + " (" + Mathf.RoundToInt(d) + " m apart"
                      + (lead != by ? "; " + reporter + "'s report marked it done" : "") + ") - she joins with +" + ScConfig.EscortBondBonus + " Bond (round FV3, D30)");
        }

        /// <summary>
        /// "Wait here. I'll handle it myself." (escort.stop; Visiting or Seen - no stage test), Voice Control's spoken dismiss and
        /// SCore's companion window's Dismiss: only her leader (D24).
        /// </summary>
        internal static bool StopBy(Prospect p, EntityAlive npc, EntityPlayer player, string why)
        {
            if (p == null || npc == null || player == null) return false;
            Escort e;
            bool session = escorts.TryGetValue(p.Id, out e);
            int leader = session ? e.LeaderId : EscortLeader(npc);
            if (leader != player.entityId) return false;
            Stop(p, npc, player, why, null);
            ScRegistry.SaveAtomic();
            return true;
        }

        /// <summary>
        /// "So, what do you think?" / "Take another look." (visit.verdict): the verdict the row showed, when it is the one now or
        /// was shown to this player within VerdictShownSeconds; else false (silent - the facts follow). Yes: the escort ends where
        /// she stands, she is a guest, her favor (rolled when she had seen the home; here if not yet) is asked in the same talk.
        /// No: Refused, a guest until RefusedUntil (set once, at the first no).
        /// </summary>
        internal static bool Judge(Prospect p, EntityAlive npc, EntityPlayer player, int verdictShown)
        {
            if (p == null || npc == null || player == null || npc.IsDead()) return false;
            if (p.Stage != VisitStage.Seen && p.Stage != VisitStage.Refused) return false;
            int now = Verdict(p);
            if (verdictShown != now && !WasShown(npc.entityId, player, verdictShown)) return false;
            int v = verdictShown;
            int morale = ScRegistry.Community.Morale;
            Escort e;
            if (escorts.TryGetValue(p.Id, out e) || IsEscortBody(npc))
            {
                int leaderId = e != null ? e.LeaderId : EscortLeader(npc);
                EntityPlayer leader = ScCommunity.World != null ? ScCommunity.World.GetEntity(leaderId) as EntityPlayer : null;
                Stop(p, npc, leader, "her verdict", null);
            }
            else if (ScCommunity.HiredBy(npc) <= 0) Wait(npc);          // a paid companion keeps her contract's orders (D9)
            ScCommunity.SetSynced(npc, GuestCvar, 1f);
            if (IsYes(v))
            {
                p.Stage = VisitStage.Guest;
                p.RefusedUntil = 0UL;
                ScFavorRoll.AtYes(p, npc);          // round FV3: rolled now by FV3's rules if her look rolled none (a rolled favor stays: D17)
                accepted++;
                ScLog.Out(p.Name + " says yes to " + ScRegistry.Current.Label + " (" + VerdictWord(v) + ": morale " + morale + ", tier " + p.Tier + (p.Desperate ? ", desperate" : "")
                          + (p.Held ? ", held favor" : "") + ") - a guest at your home until her favor is done: " + ScFavours.Describe(p) + " (round FV2)");
            }
            else
            {
                bool first = p.Stage != VisitStage.Refused || p.RefusedUntil == 0UL;
                p.Stage = VisitStage.Refused;
                World w = ScCommunity.World;
                if (first && w != null) p.RefusedUntil = w.worldTime + (ulong)Math.Max(1, ScConfig.VisitRefusedDays) * 24000UL;
                refused++;
                ScLog.Out(p.Name + " says no to " + ScRegistry.Current.Label + " (" + VerdictWord(v) + ": morale " + morale + ", tier " + p.Tier + ", roster " + ScRegistry.Members.Count + "/" + ScConfig.MaxMembers
                          + ") - a guest until day " + (p.RefusedUntil > 0 ? GameUtils.WorldTimeToDays(p.RefusedUntil).ToString(CultureInfo.InvariantCulture) : "?") + ", then she leaves (round FV2)");
            }
            ScCommunity.SetSynced(npc, "sc_favour", FavourMark(p));
            p.NpcPos = npc.GetBlockPosition();
            ScRegistry.SaveAtomic();
            return true;
        }

        /// <summary>Round FV3: her favor by FV3's rules (ScFavorRoll: by her tier, around your home), when she has seen the home.</summary>
        private static string RollFavour(Prospect p, EntityAlive npc)
        {
            World w = ScCommunity.World;
            return ScFavorRoll.Roll(p, npc, npc.rand ?? (w != null ? w.GetGameRandom() : null));
        }

        // ------------------------------------------------------------------ the escort ----

        /// <summary>The hire shape (ScEnclaveDeals.Hire's, with sc_escort for sc_enlisted): she follows this player.</summary>
        private static void Hire(Prospect p, EntityAlive npc, EntityPlayer player)
        {
            ScCommunity.DropPath(npc);
            if (npc.Buffs.HasBuff("buffOrderGuard")) npc.Buffs.RemoveBuff("buffOrderGuard");      // the prospect's wait order is lifted
            ScCommunity.SetSynced(npc, EscortCvar, p.Id);       // first: the billing guards read it the moment she has a leader
            ScNpc.SetLeaderAndOwner(npc.entityId, player.entityId);
            if (npc.Buffs.HasCustomVar("Leader")) npc.Buffs.SetCustomVar("Leader", npc.Buffs.GetCustomVar("Leader"), true, CVarOperation.set, true);
            if (npc.Buffs.HasCustomVar("Owner")) npc.Buffs.SetCustomVar("Owner", npc.Buffs.GetCustomVar("Owner"), true, CVarOperation.set, true);
            npc.Buffs.SetCustomVar("Persist", 1f);
            escorts[p.Id] = new Escort { Id = p.Id, Cid = ScRegistry.CurrentId, Record = p, LeaderId = player.entityId };
        }

        /// <summary>
        /// The escort ends: the hire undone (on the body when there is one: ScCommunity.Detach, sc_escort, the Driver role, the
        /// prospect's pin back - StaticSpawner, Persist - and the Guard order where she stands; else the player's side alone, the
        /// body cleaned when it loads), the player told (tellKey, {0} her name) when there is one. The caller saves.
        /// </summary>
        private static void Stop(Prospect p, EntityAlive npc, EntityPlayer pl, string why, string tellKey)
        {
            int id = p != null ? p.Id : npc != null ? npc.entityId : -1;
            ScTour.Drop(id, why);                   // round TG1: her tour ends with the escort (she waits where she stands, below)
            Escort was;
            escorts.TryGetValue(id, out was);
            escorts.Remove(id);
            ended++;
            // round FV6 (the delta review's NIT 2): a partner not loaded waits where their escort last saw them
            // (Escort.LastAt), not where they waited before it - ScFavorPartner.TickLost would make them again there
            bool lastSeen = npc == null && p != null && was != null && ReferenceEquals(was.Record, p) && was.LastAt != Vector3i.zero
                            && ScFavorPartner.IsPartner(p);
            if (lastSeen) p.NpcPos = was.LastAt;
            if (npc != null)
            {
                Unhire(npc, pl, why);
                if (!npc.IsDead())
                {
                    Wait(npc);
                    if (p != null) p.NpcPos = npc.GetBlockPosition();
                }
            }
            else if (id >= 0 && pl != null)
            {
                // the body is not loaded: the player's side of the hire alone (its own Leader and sc_escort are cleaned when it loads)
                SphereCache.LeaderCache.Remove(id);
                CompanionGroup g = pl.Companions;
                if (g != null)
                    for (int i = g.Count - 1; i >= 0; i--)
                    {
                        EntityAlive c = g[i];
                        if ((object)c != null && c.entityId == id) g.Remove(c);
                    }
                pl.Buffs.RemoveCustomVar("hired_" + id);
                EntityUtilities.CheckForDanglingHires(pl.entityId);
            }
            string name = p != null ? p.Name : npc != null ? ScCommunity.DisplayName(npc) : "?";
            if (tellKey != null && pl != null) ScCommunity.TellKey(pl, tellKey, "", name);
            ScLog.Out(name + " no longer comes with " + (pl != null ? pl.PlayerDisplayName : "her leader") + " (" + why + ")" + (npc != null && !npc.IsDead() ? " - she waits at " + npc.GetBlockPosition() : lastSeen ? " - not loaded, last seen at " + p.NpcPos : "") + " (round FV2)");
        }

        private static void Unhire(EntityAlive npc, EntityPlayer pl, string why)
        {
            ScCommunity.Detach(npc, pl);
            ScCommunity.ClearSynced(npc, EscortCvar);
#if SC_V34
            ScDrivers.ClearRole(npc, why);
#endif
            if (!npc.IsDead())
            {
                npc.SetSpawnerSource(EnumSpawnerSource.StaticSpawner);       // the prospect's pin (Ensure's) - never the enclave's Dynamic
                npc.Buffs.SetCustomVar("Persist", 1f);
            }
        }

        /// <summary>She waits where she stands (the Guard order there, facing on): the prospect's own wait, a guest's spot (D14).</summary>
        private static void Wait(EntityAlive npc)
        {
            Vector3 at = npc.position;
            Vector3 look = at + Quaternion.Euler(0f, npc.rotation.y, 0f) * Vector3.forward * 4f;
            ScEnclavePeople.GuardAt(npc, at, look);
        }

        /// <summary>
        /// Round NB1: a favor just taken on (favour.start, favor.raiders): the one who asked waits where they stand, so the player finds
        /// them again when it is done - what the talk itself used to do. Not an enclave's person (their own routine, E3), one who
        /// comes along or is somebody's hired companion, nor one who holds a spot already (a guest at home: Judge's). True when the
        /// order was given. The caller saves (favour.start marks the favor right before).
        /// </summary>
        internal static bool WaitForFavor(Prospect p, EntityAlive npc)
        {
            if (p == null || npc == null || npc.IsDead() || p.EncPersonId > 0 || p.Done) return false;
            if (escorts.ContainsKey(p.Id) || IsEscortBody(npc) || ScCommunity.HiredBy(npc) > 0) return false;
            if (EntityUtilities.GetCurrentOrder(npc.entityId) == EntityUtilities.Orders.Guard) return false;
            ScCommunity.DropPath(npc);
            Wait(npc);
            p.NpcPos = npc.GetBlockPosition();
            ScLog.Out(p.Name + " waits at " + p.NpcPos + " until the favor is done (round NB1)");
            return true;
        }

        /// <summary>
        /// Round NB1, ScTicker.TrackProspects (server, their body loaded): a stranger who was only talked to by an older build, whose
        /// talk left them on Guard where they stood - they go on with their day, once (Prospect.TalkFree). One with a visit or a favor
        /// taken on keeps waiting, and so does a hired companion's order. Review: one nobody has talked to is a radio contact an older
        /// build sent to its marker - they wait there until somebody comes. True: the record changed (the caller saves).
        /// </summary>
        internal static bool FreeMet(Prospect p, EntityAlive npc)
        {
            if (p == null || npc == null || p.TalkFree) return false;
            bool left = p.Stage == VisitStage.Met && !p.Started && !p.Done && p.EncPersonId <= 0 && ScCommunity.HiredBy(npc) <= 0
                        && EntityUtilities.GetCurrentOrder(npc.entityId) == EntityUtilities.Orders.Guard;
            if (left && ScConfig.ScMetAwayHours > 0f && !ScMet.AnyoneTalkedTo(npc.entityId)) return false;      // at 0 no talks are kept, so nobody can tell
            p.TalkFree = true;
            if (!left) return true;
            npc.Buffs.AddBuff("buffOrderWander");
            ScLog.Out(p.Name + " (" + npc.entityId + ") was left waiting at " + npc.GetBlockPosition() + " by an older version's talk - goes on with their day (round NB1)");
            return true;
        }

        // ------------------------------------------------------------------ the tick (server) ----

        /// <summary>
        /// ScTicker.TickCommunity, every second, in the community's scope: a leftover escort cleaned, the look around, refusals,
        /// leavers. The escorts themselves tick in TickEscorts (every community's, whoever is online).
        /// </summary>
        public static void Tick(World w)
        {
            try
            {
                if (w == null || !ScRegistry.Loaded || !ScCommunity.IsHost) return;
                int cid = ScRegistry.CurrentId;
                float now = Time.realtimeSinceStartup;
                scratch.Clear();
                foreach (Prospect p in ScRegistry.Prospects.Values) if (p.Stage != VisitStage.Legacy && p.EncPersonId <= 0) scratch.Add(p);
                for (int i = 0; i < scratch.Count; i++)
                {
                    Prospect p = scratch[i];
                    EntityAlive npc = ScNpc.As(ScNpc.Loaded(w, p.Id));
                    if (npc == null || npc.IsDead()) continue;
                    // a body still marked with no escort this session (keyed by her body: another community's escort of her - MP6 -
                    // is not a leftover) - never while she is down (the review's N5: with no player leader 0-XNPCCore pauses her
                    // bleed-out for good; cleaned once she is up, or OnDied)
                    if (!escorts.ContainsKey(p.Id) && IsEscortBody(npc) && !ScDowned.IsDown(npc)) Clean(w, p, npc);
                    if (p.Stage == VisitStage.Visiting) TickLook(p, npc, cid, now);
                    else if (p.Stage == VisitStage.Refused && p.RefusedUntil > 0UL && w.worldTime >= p.RefusedUntil) Leave(w, p, npc);
                }
                scratch.Clear();
                if (leavers.Count > 0) TickLeavers(w, now);
            }
            catch (Exception ex)
            {
                ScLog.Once("fv2-tick", ex);
            }
        }

        /// <summary>
        /// ScTicker.OnGameUpdate, every second on the server, before its "anyone online" test (the review's N6): every escort, each
        /// in the scope of the community that holds her record now (Held), whoever is online. In PerPlayer or PerParty a leader
        /// who was his community's only player online used to stop that community's tick with him, so the 60 s grace never ran.
        /// </summary>
        public static void TickEscorts(World w)
        {
            if (escorts.Count == 0 || w == null || !ScRegistry.Loaded || !ScCommunity.IsHost) return;
            ScConfig.EnsureParsed();                  // the leash's settings (ScTicker parses only after its online check)
            float now = Time.realtimeSinceStartup;
            escortScratch.Clear();
            escortScratch.AddRange(escorts.Values);
            for (int i = 0; i < escortScratch.Count; i++)
            {
                Escort e = escortScratch[i];
                Escort cur;
                if (!escorts.TryGetValue(e.Id, out cur) || !ReferenceEquals(cur, e)) continue;       // ended earlier in this pass
                try
                {
                    Prospect p = Held(e);
                    using (ScRegistry.Use(e.Cid))
                    {
                        EntityAlive npc = ScNpc.As(ScNpc.Loaded(w, e.Id));
                        if (p != null) TickEscort(w, p, npc, e, now);
                        else
                        {
                            Stop(e.Record, npc, w.GetEntity(e.LeaderId) as EntityPlayer, "her record left the community that courted her in a merge or a disband", null);
                            escorts.Remove(e.Id);   // delta check NIT 5: even with no record
                            ScRegistry.SaveAtomic();
                        }
                    }
                }
                catch (Exception ex)
                {
                    ScLog.Once("fv2-escort-tick", ex);
                }
            }
            escortScratch.Clear();
        }

        /// <summary>
        /// The review's N7: the escort's record where it is now. A merge or a disband moves the record itself to another community
        /// (ScRecordTable stamps its CommunityId), so the escort follows it (Cid; one log line a move). Null once no community
        /// holds that record (a merge kept the other community's record of her, or nobody took it): the escort ends.
        /// </summary>
        private static Prospect Held(Escort e)
        {
            Prospect p = e.Record, t;
            if (p == null) return null;
            CommunityState cs = ScCommunities.ById(p.CommunityId);
            if (cs == null || !cs.Prospects.TryGetValue(p.Id, out t) || !ReferenceEquals(t, p)) return null;
            if (cs.Id != e.Cid)
            {
                ScLog.Out(p.Name + "'s home visit follows her record from community " + e.Cid + " to " + cs.Label + " (a merge or a disband; round FV2)");
                e.Cid = cs.Id;
            }
            return p;
        }

        private static void TickEscort(World w, Prospect p, EntityAlive npc, Escort e, float now)
        {
            // round FV6 (the delta review's NIT 2): a partner's last loaded spot (Escort.LastAt) - no registry write
            if (npc != null && !npc.IsDead() && ScFavorPartner.IsPartner(p)) e.LastAt = npc.GetBlockPosition();
            EntityPlayer pl = w.GetEntity(e.LeaderId) as EntityPlayer;
            // the review's N5: a downed escort keeps her player leader - without one 0-XNPCCore pauses her bleed-out (DownedRules
            // .BleedStep) and she would lie there for good; her leader back (a reconnect, a respawn) can still revive her, or she
            // bleeds out (OnDied). The leash and the leader gone wait until she is up; the side door, the verdict and the
            // shutdown do not (a fresh load clears a downed state from an earlier session, so she stands up and waits)
            bool down = npc != null && !npc.IsDead() && ScDowned.IsDown(npc);
            if (!down) e.DownLogged = false;
            if (pl == null)
            {
                // her leader gone from the world (a disconnect): 60 s grace - a reconnect keeps his entity id (D24). The host's own
                // player leaves the world only at the shutdown (OnWorldShuttingDown); his death and a respawn far away are the leash's
                if (e.GoneSince < 0f) e.GoneSince = now;
                if (now - e.GoneSince < LeaderGoneSeconds) return;
                if (down) { HeldDown(p, e, "the player who led her left the game"); return; }
                Stop(p, npc, null, "the player who led her left the game " + LeaderGoneSeconds + " s ago", null);
                ScRegistry.SaveAtomic();
                return;
            }
            e.GoneSince = -1f;
            if (npc != null && npc.IsDead()) return;          // OnDied ends it
            if (npc != null && (int)npc.Buffs.GetCustomVar("Leader") != e.LeaderId)
            {
                Stop(p, npc, pl, "the follow was dropped through a side door (no Leader)", null);
                ScRegistry.SaveAtomic();
                return;
            }
            // round FV3: a guest comes along for her favor only - its quest gone from her leader's journal (abandoned, removed) for
            // QuestGoneSeconds ends it; a done favor's escort goes on (its quest waits on "return to <name>", or the join closed it)
            // round FV5: a raider crew's favor has no quest - it ends once her crew no longer stands (ended some other
            // way than destroyed, Bands off: ScFavorRaiders.CrewStands), quietly: the withdrawal was told when it
            // happened
            bool raid = p.Favour == FavourKind.Raiders;
            if (p.Stage == VisitStage.Guest && !p.Done && (raid ? !ScFavorRaiders.CrewStands(p) : !QuestHeld(pl, p, e, now)))
            {
                if (down) { HeldDown(p, e, raid ? "her raider crew is gone" : "her favor's quest left her leader's journal"); return; }
                if (raid)
                {
                    Stop(p, npc, pl, "her raider crew is gone - her favor is withdrawn (round FV5)", null);
                    ScRegistry.SaveAtomic();
                    return;
                }
                questGone++;
                Stop(p, npc, pl, "her favor's quest has not been in " + pl.PlayerDisplayName + "'s journal for " + QuestGoneSeconds + " s", "scEscortFavorGone");
                ScRegistry.SaveAtomic();
                return;
            }
            bool far = npc == null || pl.IsDead() || ScRunners.XZ(npc.position, pl.position) > ScConfig.EscortLeashMeters;
            if (!far) { e.FarSince = -1f; return; }
            if (e.FarSince < 0f) { e.FarSince = now; return; }
            if (now - e.FarSince < ScConfig.EscortLeashSeconds) return;
            if (down) { HeldDown(p, e, pl.IsDead() ? "her leader is dead" : "more than " + ScConfig.EscortLeashMeters + " m from her leader"); return; }
            Stop(p, npc, pl, npc == null ? "her body was not loaded for " + ScConfig.EscortLeashSeconds + " s" : "more than " + ScConfig.EscortLeashMeters + " m from her leader for " + ScConfig.EscortLeashSeconds + " s", "scEscortLost");
            ScRegistry.SaveAtomic();
        }

        /// <summary>
        /// Round FV3: her leader's journal still holds her favor's quest - the host's own journal, a remote player's last report
        /// (ScQuestNet.HoldsFavour; no report yet: held) - or has not held it for less than QuestGoneSeconds.
        /// </summary>
        private static bool QuestHeld(EntityPlayer pl, Prospect p, Escort e, float now)
        {
            // round FV6: a partner's escort is her favor's - the quest of the survivor who asked
            // (ScFavorPartner.QuestOwner)
            if (ScQuestNet.HoldsFavour(pl, ScFavorPartner.QuestOwner(p)) != 0) { e.QuestGoneSince = -1f; return true; }
            if (e.QuestGoneSince < 0f) { e.QuestGoneSince = now; return true; }
            return now - e.QuestGoneSince < QuestGoneSeconds;
        }

        /// <summary>The review's N5: an escort that would end now is kept while she is down (logged once per down).</summary>
        private static void HeldDown(Prospect p, Escort e, string why)
        {
            if (e.DownLogged) return;
            e.DownLogged = true;
            ScLog.Out(p.Name + " is down - her escort is kept while she is down (" + why + "): with no player leader 0-XNPCCore would pause her bleed-out for good (round FV2)");
        }

        /// <summary>A body still marked as coming with a player but with no escort this session (a crash, or ended while unloaded): cleaned.</summary>
        private static void Clean(World w, Prospect p, EntityAlive npc)
        {
            int leader = (int)npc.Buffs.GetCustomVar("Leader");
            EntityPlayer pl = leader > 0 ? w.GetEntity(leader) as EntityPlayer : null;
            Unhire(npc, pl, "a leftover escort");
            Wait(npc);
            p.NpcPos = npc.GetBlockPosition();
            cleaned++;
            ScRegistry.SaveAtomic();
            ScLog.Out(p.Name + " still carried a home visit's escort with no escort this session (a crash, or it ended while she was not loaded) - cleaned, she waits at " + p.NpcPos + " (round FV2)");
        }

        /// <summary>
        /// D8: inside the home's claim for VisitLookSeconds with her leader there - or, with nobody leading her, a player of the
        /// community - she has seen the home: Seen, today's favor rolled, the player told. She stays a hire until the verdict.
        /// </summary>
        private static void TickLook(Prospect p, EntityAlive npc, int cid, float now)
        {
            if (ScTour.Touring(p.Id)) return;                    // round TG1: her tour of the home sees to her look (ScTour)
            if (!ScZone.HasHome || !ScZone.Contains(npc.position)) { lookSince.Remove(p.Id); return; }
            EntityPlayer witness = null;
            int leader = EscortLeader(npc);
            if (leader > 0)
            {
                EntityPlayer pl = ScCommunity.World.GetEntity(leader) as EntityPlayer;
                if (pl != null && !pl.IsDead() && ScZone.Contains(pl.position)) witness = pl;
            }
            else
            {
                List<EntityPlayer> mine = ScPlayers.Community(cid);
                for (int i = 0; i < mine.Count && witness == null; i++)
                    if (mine[i] != null && !mine[i].IsDead() && ScZone.Contains(mine[i].position)) witness = mine[i];
            }
            if (witness == null) { lookSince.Remove(p.Id); return; }
            float t;
            if (!lookSince.TryGetValue(p.Id, out t)) { lookSince[p.Id] = now; return; }
            // round TG1 (D3): a visitor her leader brought tours the home instead, once both have been in the claim SettleSeconds
            // (ScTour: null started; "" she cannot - the clock below; else not now - she waits for it, the clock paused)
            if (leader > 0 && escorts.ContainsKey(p.Id) && ScTour.Wants(p.Id))
            {
                if (now - t < ScTour.SettleSeconds) return;
                string why = ScTour.Start(p, npc, witness, TourBad(p));
                if (why == null) { lookSince.Remove(p.Id); return; }
                if (why.Length > 0) { lookSince[p.Id] = now - ScTour.SettleSeconds; return; }
            }
            if (now - t < ScConfig.VisitLookSeconds) return;
            MarkSeen(p, npc, witness, ScConfig.VisitLookSeconds + " s with " + witness.PlayerDisplayName);
        }

        /// <summary>
        /// D8, the look done: Seen, today's favor rolled, the player (witness) told. Round TG1: shared by the look clock and the
        /// base tour (TourDone); how: the log's words for the look. The community in scope holds her record. Saves.
        /// </summary>
        private static void MarkSeen(Prospect p, EntityAlive npc, EntityPlayer witness, string how)
        {
            lookSince.Remove(p.Id);
            p.Stage = VisitStage.Seen;
            string roll = p.Favour == FavourKind.None ? RollFavour(p, npc) : "";
            ScCommunity.SetSynced(npc, "sc_favour", FavourMark(p));
            seen++;
            ScRegistry.SaveAtomic();
            if (witness != null) ScCommunity.TellKey(witness, "scVisitLooked", "", p.Name);
            ScLog.Out(p.Name + " has had a look around " + ScRegistry.Current.Label + "'s home (" + how + ") - her verdict is next; today's favor: " + ScFavours.Describe(p)
                      + (roll.Length > 0 ? " (round FV3's roll: " + roll + ")" : "") + " (round FV2)");
        }

        /// <summary>
        /// Round TG1 (ScTour): her stops' bad lines - the community's morale below the bar her verdict will use (T1 VisitMoraleT1,
        /// T2 and T3 VisitMoraleSkilled); never for a desperate survivor or a held favor (a yes all the same). Community in scope.
        /// </summary>
        private static bool TourBad(Prospect p)
        {
            if (p == null || p.Desperate || p.Held) return false;
            return ScRegistry.Community.Morale < (p.Tier >= 2 ? ScConfig.VisitMoraleSkilled : ScConfig.VisitMoraleT1);
        }

        /// <summary>
        /// Round TG1 (ScTour, every tick): the leader of this escort while she is still a visitor shown the home (Visiting), else 0;
        /// cid: the community that courts her (its scope for the tour); bad: TourBad now.
        /// </summary>
        internal static int TourLeader(int id, out int cid, out bool bad)
        {
            cid = -1;
            bad = false;
            Escort e;
            if (!escorts.TryGetValue(id, out e)) return 0;
            Prospect p = Held(e);
            if (p == null || p.Stage != VisitStage.Visiting) return 0;
            cid = e.Cid;
            using (ScRegistry.Use(e.Cid)) bad = TourBad(p);
            return e.LeaderId;
        }

        /// <summary>Round TG1 (ScTour): her tour is over, her leader the witness - she has seen the home (MarkSeen). False when she is no visitor now.</summary>
        internal static bool TourDone(EntityAlive npc, EntityPlayer witness, string how)
        {
            Escort e;
            if (npc == null || !escorts.TryGetValue(npc.entityId, out e)) return false;
            Prospect p = Held(e);
            if (p == null || p.Stage != VisitStage.Visiting) return false;
            using (ScRegistry.Use(e.Cid)) MarkSeen(p, npc, witness, how);
            return true;
        }

        /// <summary>
        /// D13: a refused survivor's days are over - she tells the community, leaves its records and walks out of sight (a leaver),
        /// then goes. Another community still courting her keeps her body (its own prospect pins it).
        /// </summary>
        private static void Leave(World w, Prospect p, EntityAlive npc)
        {
            Escort e;
            if (escorts.TryGetValue(p.Id, out e) && ReferenceEquals(e.Record, p))       // this community's escort of her (N7: the record)
            {
                Stop(p, npc, w.GetEntity(e.LeaderId) as EntityPlayer, "she leaves", null);
            }
            ScRegistry.Prospects.Remove(p.Id);
            lookSince.Remove(p.Id);
            // round FV6 (the delta review's follow-up): this community's journals only - another community's favor for
            // her goes on (with one community: every journal, as before)
            ScTrust.CloseFavourOfRecord(p, false);
            left++;
            ScPlayers.TellCommunityKey("scVisitLeft", "", p.Name);
            if (ScRegistry.GetProspect(npc.entityId) != null)
            {
                ScRegistry.SaveAtomic();
                ScLog.Out(p.Name + " decided " + ScRegistry.Current.Label + " isn't for her and is no longer its prospect - another community still courts her, so her body stays (round FV2)");
                return;
            }
            WalkOff(npc, p.Name);
            ScRegistry.SaveAtomic();
            ScLog.Out(p.Name + " decided " + ScRegistry.Current.Label + " isn't for her and leaves - she walks off and goes once nobody sees her (round FV2)");
        }

        /// <summary>
        /// Leave's body part (round FV6: ScFavorPartner's leavers too): SC's marks off, no longer pinned, a leaver -
        /// she walks out of the claim and goes once nobody sees her. The caller removed her record first.
        /// </summary>
        internal static void WalkOff(EntityAlive npc, string name)
        {
            if (npc == null || npc.IsDead()) return;
            ScCommunity.ClearSynced(npc, "sc_favour");
            ScCommunity.ClearSynced(npc, "sc_favourDone");
            ScCommunity.ClearSynced(npc, GuestCvar);
            npc.Buffs.RemoveCustomVar("Persist");
            npc.SetSpawnerSource(EnumSpawnerSource.Dynamic);
            Vector3 away = AwayPoint(npc.position);
            leavers.Add(new Leaver { Id = npc.entityId, Born = npc.WorldTimeBorn, Name = name ?? "", Away = away, Next = npc.position });
        }

        /// <summary>Round FV6: an escort of this record runs this session.</summary>
        internal static bool HasEscort(int id) { return escorts.ContainsKey(id); }

        /// <summary>
        /// Round FV6 (ScFavorPartner): her escort ends, if she has one (this session's, or a body still marked) - she
        /// waits where she stands, as after "Wait here." (no tell). False when nobody led her. The caller saves.
        /// </summary>
        internal static bool EndEscort(Prospect p, EntityAlive npc, string why)
        {
            Escort e = null;
            bool session = p != null && escorts.TryGetValue(p.Id, out e);
            if (!session && !IsEscortBody(npc)) return false;
            World w = ScCommunity.World;
            int leader = session ? e.LeaderId : EscortLeader(npc);
            Stop(p, npc, leader > 0 && w != null ? w.GetEntity(leader) as EntityPlayer : null, why, null);
            return true;
        }

        /// <summary>A point LeaverDistance out from the home's claim block, through her (straight out of the claim).</summary>
        private static Vector3 AwayPoint(Vector3 from)
        {
            Vector3 home = from;
            if (ScZone.HasHome)
            {
                Vector3i h = ScZone.Home;
                home = new Vector3(h.x + 0.5f, h.y, h.z + 0.5f);
            }
            Vector3 d = from - home;
            d.y = 0f;
            if (d.sqrMagnitude < 1f) d = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f) * Vector3.forward;
            return from + d.normalized * LeaverDistance;
        }

        /// <summary>Each leaver: gone with her body (an unload, a death), out of the world once nobody sees her, else on her way.</summary>
        private static void TickLeavers(World w, float now)
        {
            for (int i = leavers.Count - 1; i >= 0; i--)
            {
                Leaver l = leavers[i];
                EntityAlive npc = ScNpc.As(ScNpc.Loaded(w, l.Id));
                if (npc == null || npc.WorldTimeBorn != l.Born || npc.IsDead()) { leavers.RemoveAt(i); continue; }
                if (!ScEnclavePeople.SeenByAny(w, npc.position))
                {
                    leavers.RemoveAt(i);
                    ScEnclavePeople.RemoveStray(npc);
                    ScLog.Verbose(l.Name + " is out of sight - the body goes (round FV2)");
                    continue;
                }
                Vector3 pos = npc.position;
                if (l.SteeredAt >= 0f && now - l.SteeredAt < LeaverResteer && ScRunners.XZ(pos, l.Next) > LeaverReached) continue;
                if (l.SteeredAt < 0f) ScCommunity.DropPath(npc);
                l.SteeredAt = now;
                Vector3 next;
                if (!ScEnclaveDeals.StepToward(w, pos, l.Away, out next)) continue;
                l.Next = next;
                Vector3 d = next - pos;
                d.y = 0f;
                ScEnclavePeople.GuardAt(npc, next, d.sqrMagnitude > 0.01f ? next + d.normalized * 4f : next + Vector3.forward);
            }
        }

        // ------------------------------------------------------------------ the other paths ----

        /// <summary>ScCommunity.Admit: she is a member now - no escort or guest marks (her stationing or following re-stamps her leader).</summary>
        public static void OnJoined(EntityAlive npc)
        {
            if (npc == null) return;
            ScTour.Drop(npc.entityId, "she joined");        // round TG1
            ScTour.Forget(npc.entityId);                    // the TG1 review's NIT: her tour's bookkeeping too
            escorts.Remove(npc.entityId);
            lookSince.Remove(npc.entityId);
            ScCommunity.ClearSynced(npc, EscortCvar);
            ScCommunity.ClearSynced(npc, GuestCvar);
            ScGreetings.OnJoined(npc);              // round PT1: met and greeted under her member key, and her join's quiet window
        }

        /// <summary>
        /// ScCommunity.OnMemberDied, before her prospect is removed (D22: a real death, after 0-XNPCCore's downed state): an escort's
        /// hire comes off her leader, who is told (scEscortDied). The prospect's quest and record go in OnMemberDied.
        /// </summary>
        public static void OnDied(EntityAlive npc, Prospect p)
        {
            if (npc == null || !ScCommunity.IsHost) return;
            lookSince.Remove(npc.entityId);
            ScTour.Drop(npc.entityId, "she died");           // round TG1
            ScTour.Forget(npc.entityId);                     // the TG1 review's NIT: her tour's bookkeeping too
            Escort e;
            bool session = escorts.TryGetValue(npc.entityId, out e);
            if (!session && !IsEscortBody(npc)) return;
            World w = ScCommunity.World;
            int leader = session ? e.LeaderId : EscortLeader(npc);
            EntityPlayer pl = leader > 0 && w != null ? w.GetEntity(leader) as EntityPlayer : null;
            escorts.Remove(npc.entityId);
            ended++;
            ScCommunity.Detach(npc, pl);
            ScCommunity.ClearSynced(npc, EscortCvar);
            string name = p != null ? p.Name : ScCommunity.DisplayName(npc);
            // round FV6: a partner favor's death has its own tell for the whole community (scPartnerDied)
            if (pl != null && !ScFavorPartner.ToldOnDeath(p)) ScCommunity.TellKey(pl, "scEscortDied", "", name);
            ScLog.Out(name + " died while she came with " + (pl != null ? pl.PlayerDisplayName : "her leader") + " to see the home (round FV2)");
        }

        /// <summary>
        /// ModApi's WorldShuttingDown, before the save: every escort ends - she waits where she stands, as after "Wait here" (D23) -
        /// and every leaver goes. Then this session's state is dropped. A downed escort ends too (the review's N5): the next load
        /// is a new world session, and 0-XNPCCore clears a downed state saved in an earlier one (KeepDownOnBoot), so she stands up
        /// where she waits instead of lying unled with her bleed-out paused.
        /// </summary>
        public static void OnWorldShuttingDown()
        {
            World w = ScCommunity.World;
            if (w != null && ScCommunity.IsHost && ScRegistry.Loaded)
            {
                bool any = escorts.Count > 0;
                foreach (Escort e in new List<Escort>(escorts.Values))
                {
                    try
                    {
                        Prospect p = Held(e) ?? e.Record;          // N7: the community that holds her record now
                        using (ScRegistry.Use(e.Cid))
                        {
                            EntityAlive npc = ScNpc.As(ScNpc.Loaded(w, e.Id));
                            Stop(p, npc, w.GetEntity(e.LeaderId) as EntityPlayer, "the world is saved and shut down", null);
                        }
                    }
                    catch (Exception ex) { ScLog.Once("fv2-shutdown-escort", ex); }
                }
                foreach (Leaver l in leavers)
                {
                    EntityAlive npc = ScNpc.As(ScNpc.Loaded(w, l.Id));
                    if (npc != null && !npc.IsDead() && npc.WorldTimeBorn == l.Born) ScEnclavePeople.RemoveStray(npc);
                }
                if (any) ScRegistry.SaveAtomic();          // where each waits now (ScRegistry.FlushAndReset writes it last)
            }
            Reset();
        }

        /// <summary>The console's prospect list ends with this line: this session's visits.</summary>
        public static string Line()
        {
            return "home visits (round FV2): escorts now " + escorts.Count + ", looking " + lookSince.Count + ", leaving " + leavers.Count
                   + "; this session: started " + started + ", seen " + seen + ", yes " + accepted + ", no " + refused + ", left " + left
                   + ", escorts ended " + ended + ", leftovers cleaned " + cleaned + ", old prospects converted " + converted
                   + "; favor escorts (round FV3) started " + favorEscorts + ", cleared together " + together + ", ended with the quest gone " + questGone
                   + "; " + ScTour.Line();
        }
    }
}
