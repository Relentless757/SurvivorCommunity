using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FV6 (2026-12-12; the favors design study's 3G - D26, D28, D29, D36): "Find my partner." A guest's partner
    /// went into a building near where you met her and never came back; you find them and bring them home, and both
    /// join.
    ///  - The roll (ScFavorRoll, the kind "partner"): the building as a keepsake's (ScFavorRoll.PickPoiAround around
    ///    MetPos, else home; her tiers, D28), the partner's class (a wild survivor's group for the gamestage, as an
    ///    enclave's person) and a first name free of the names in use (ScUniqueNames.FreeName) - on HER record
    ///    (PartnerClass, PartnerName, the Poi* fields). Nothing is made then: a favor not taken on, rolled again or
    ///    declined leaves nothing in the world. Skipped when the roster has no room for two (Members + 2 over
    ///    MaxMembers), as when no building is in range; before her yes a roster that filled since rolls it again
    ///    (NoRoom, ScFavorRoll.Refresh).
    ///  - The partner (server, Tick): once the favor is taken on, the body is made in the building when a player is
    ///    within EnclaveSpawnRange and its chunks have settled (E5's way: a spot beside a sleeper spot, as the
    ///    keepsake's box, never in a player's view) - a guest record of its own (PartnerOf = her id, Stage Guest, no
    ///    favor of its own), pinned as every prospect (Persist, StaticSpawner, the guard order where it waits). The
    ///    quest's marker is on the building; inside it, a marker on the partner (LocalTick, every machine).
    ///  - Finding (favor.partner, verb 1): "Your partner sent me. Let's get you out of here." on the partner, with her
    ///    quest in the talker's journal - found (PartnerFound on both records), and they come along (ScVisit's escort,
    ///    the partner's quest test reads hers: QuestOwner). Party full: found, they wait. Lost (the leash, "Wait
    ///    here."): they wait where they stand; "Change of plans - come with me." picks them up
    ///    (ScVisit.FavorEscortable).
    ///  - Home: the partner alive, up, found, inside her community's home claim with a player leading them - the
    ///    arrival, the favor's earned event (Arrive): her favor is done (ScFavours.MarkDone: her +4 Bond when she came
    ///    along and stands by her leader, FV3's rule), her quest completes in her community's journals; the partner
    ///    keeps coming along until the join or "Wait here." (as a done clear's escort, FV3). Never from world state at
    ///    the roll or by a timer alone: only a partner found and led home counts.
    ///  - The join (favor.partner, verb 2): "You're both home. Come join my community." in HER talk - both join through
    ///    FV3's join path (ScCommunity.Join), her first; refused (grayed with the words) while the partner is not
    ///    within PartnerNearMeters, alive and up, or the roster has no room for two. member.join refuses either of
    ///    them alone (JoinsTogether).
    ///  - D36 (OnBodyDied, from ScCommunity.OnMemberDied, after 0-XNPCCore's downed state, D22): the partner dies -
    ///    found or not, home or not - her favor fails: her quest leaves her community's journals, her record goes and
    ///    she walks off (her body unloaded: removed when it loads, ScRegistry.Doomed); the community is told
    ///    (scPartnerDied). She dies with her partner made: the partner leaves the same way (the same words, the names
    ///    swapped).
    ///  - A partner's body gone while its record stays (a player near where it waited, its spot settled, no body for
    ///    RemakeSeconds) is made again there under a new id (the record re-keyed, the old id doomed).
    ///  - The review of 68f2de84: a player's stray hit on a partner is forgiven, as a hired companion's (SF1, the
    ///    user's call). The partner's record gone while someone else holds them, their body alive but no longer ours,
    ///    or after the arrival - the two can no longer join together: her favor fails as D36 (Split, SF3). A partner
    ///    is one community's: no other courts them, nor her once her partner is made (SF4,
    ///    ClaimedByPair; the body's synced sc_partner hides the vanilla hire on every machine); a disband or a merge
    ///    keeps the two together (SF5).
    ///  - The delta review of 817b4ea1: the arrival and a failed favor close her community's quests only, never
    ///    another community's favor for her (SF1); a partner's body nobody holds any more loses its pin and mark and
    ///    walks off (NIT 1); an escort ended while the partner was unloaded leaves them where they were last seen
    ///    (NIT 2); a refusal for a player's view waits a few seconds before the next spot search (NIT 3).
    /// Older saves (D17): only new rolls pick the kind; an older build reads favour=partner as none and skips the new
    /// keys (her favor is rolled again there; the partner's record is a plain guest's).
    /// </summary>
    public static class ScFavorPartner
    {
        /// <summary>The journal quest (Config/quests.xml).</summary>
        public const string QuestId = "quest_scPartner";
        /// <summary>favor.partner's verbs: the partner found ("Your partner sent me."), the two join.</summary>
        public const int VerbRescue = 1, VerbJoin = 2;
        /// <summary>The talk facts' prefixes (ScTalkFacts.SkillItems): her favor's, the partner's own
        /// record's.</summary>
        private const string FactsHer = "p|", FactsPartner = "q|";
        /// <summary>The building's area settled this long before the partner is made in it (seconds).</summary>
        private const float SettleSeconds = 3f;
        /// <summary>A partner's body is made again only with a player this near where it waited (meters)...</summary>
        private const float RemakeNearMeters = 30f;
        /// <summary>...and no body there for this long, the spot settled (seconds).</summary>
        private const float RemakeSeconds = 30f;
        /// <summary>The delta review's NIT 3: a spot refused because a player would see the partner appear waits
        /// this long before the next spot search (seconds).</summary>
        private const float ViewBackoffSeconds = 5f;
        /// <summary>The join: the partner within this distance of the talker (meters).</summary>
        internal const float PartnerNearMeters = 50f;

        private static readonly Vector3 Nudge = new Vector3(0f, 0.002f, 0f);
        private static readonly Dictionary<int, float> settledSince = new Dictionary<int, float>();   // her id
        // her id: no spot search before this time (ViewBackoffSeconds)
        private static readonly Dictionary<int, float> viewWaitUntil = new Dictionary<int, float>();
        // the partner's id
        private static readonly Dictionary<int, float> lostSince = new Dictionary<int, float>();
        private static readonly List<Prospect> scratch = new List<Prospect>();
        // Claimed: the ids whose land-claim overlap was logged (her id for the building, the partner's for a spot)
        private static readonly HashSet<int> claimLogged = new HashSet<int>();

        private static int rolls, noRoom, noClass, noBuilding, made, remade, found, home, joined, failed, released;

        /// <summary>Per world: the timers, the markers and the counters.</summary>
        public static void Reset()
        {
            settledSince.Clear();
            viewWaitUntil.Clear();
            lostSince.Clear();
            scratch.Clear();
            claimLogged.Clear();
            foreach (Local l in locals.Values) Unmark(l);
            locals.Clear();
            rolls = noRoom = noClass = noBuilding = made = remade = found = home = joined = failed = released = 0;
        }

        /// <summary>This session's counts (sc favor).</summary>
        public static string Line()
        {
            return "round FV6: partners rolled " + rolls + " (no room for two " + noRoom + ", no class " + noClass + ", no building " + noBuilding
                   + "), made " + made + ", made again " + remade + ", found " + found + ", home " + home + ", joined " + joined
                   + ", failed (a death or a split) " + failed + ", released " + released;
        }

        // ------------------------------------------------------------------ the records ----

        /// <summary>favour= of a partner favor (else FV4's words, which say "none" for any other kind).</summary>
        public static FavourKind KindOf(string word)
        {
            return word == ScFavorRoll.Partner ? FavourKind.Partner : ScFavorFv4.KindOf(word);
        }

        /// <summary>favour= for the partner kind and FV4's; "none" for any other kind this does not write.</summary>
        public static string Word(FavourKind k)
        {
            return k == FavourKind.Partner ? ScFavorRoll.Partner : ScFavorFv4.Word(k);
        }

        /// <summary>The partner's own record (PartnerOf: whose partner).</summary>
        public static bool IsPartner(Prospect p) { return p != null && p.PartnerOf > 0; }

        /// <summary>Whose favor's quest a record's escort reads (ScVisit.QuestHeld): the partner's is hers.</summary>
        public static int QuestOwner(Prospect p) { return p == null ? 0 : p.PartnerOf > 0 ? p.PartnerOf : p.Id; }

        /// <summary>
        /// A partner found: they come along (ScVisit.FavorEscortable) - home, and after the arrival until the join too
        /// (the review of 68f2de84, SF2: one left behind by "Wait here." or the leash must be brought to her for the
        /// join). The record lives only while her favor is open or done and not joined.
        /// </summary>
        public static bool Escortable(Prospect p)
        {
            return IsPartner(p) && p.Stage == VisitStage.Guest && p.PartnerFound;
        }

        /// <summary>
        /// Round FV6 (the review of 68f2de84, SF1; the user's call, 2026-12-12: option (a)): ScTrust.OnHitBy - a
        /// partner forgives a player's stray hit as a hired companion does: no grudge, their record and her favor go
        /// on. Any community's partner record: OnHitBy runs on the host only, so the records answer it (the delta
        /// review's NIT 1: never the body's synced mark, which serves the clients' talk and can outlive the favor).
        /// The trust rules still cover them otherwise (ScTrust.Subject: the profile, the talk card); her own guest
        /// rule is unchanged.
        /// </summary>
        internal static bool SparedTrust(EntityAlive npc)
        {
            return npc != null && HeldAsPartner(npc.entityId, -1);
        }

        /// <summary>The synced mark on a partner's body (every machine reads it: no vanilla hire of them). Round PT2 (the review's
        /// NIT-4): its value is the favor's community's id + 1 (it was 1), so ScDoors opens by that community's doors; every
        /// reader tests &gt; 0, and a body saved with 1 gets the new value at its next tick.</summary>
        internal const string PartnerCvar = "sc_partner";

        /// <summary>Round PT2: the value of PartnerCvar for a partner's record - its community's id + 1 (1 with none stamped).</summary>
        private static float PartnerMark(Prospect pr)
        {
            return pr != null && pr.CommunityId >= 0 ? pr.CommunityId + 1 : 1;
        }

        /// <summary>
        /// The review of 68f2de84, SF4: a partner's record of any community but exceptCid (-1: any) holds this id.
        /// </summary>
        internal static bool HeldAsPartner(int id, int exceptCid)
        {
            if (id <= 0 || !ScRegistry.Loaded) return false;
            foreach (Prospect p in ScCommunities.AllProspects())
                if (p != null && p.Id == id && IsPartner(p) && p.CommunityId != exceptCid) return true;
            return false;
        }

        /// <summary>The review of 68f2de84, SF3: any community's record of this id is a partner favor's or a partner's
        /// (JoinsTogether) - sc recruit refuses them.</summary>
        internal static bool InPairAnywhere(int id)
        {
            if (id <= 0 || !ScRegistry.Loaded) return false;
            foreach (Prospect p in ScCommunities.AllProspects())
                if (p != null && p.Id == id && JoinsTogether(p)) return true;
            return false;
        }

        /// <summary>
        /// The review of 68f2de84, SF4: another community may not court this body (ScFavours.Ensure, the talk's visit
        /// rows) - a partner of any community, or a survivor whose partner favor has its partner made (the two are one
        /// favor). exceptCid: the asking community's own records do not count.
        /// </summary>
        internal static bool ClaimedByPair(int id, int exceptCid)
        {
            if (id <= 0 || !ScRegistry.Loaded) return false;
            foreach (Prospect p in ScCommunities.AllProspects())
            {
                if (p == null || p.Id != id || p.CommunityId == exceptCid) continue;
                if (IsPartner(p) || (p.Favour == FavourKind.Partner && p.PartnerId > 0)) return true;
            }
            return false;
        }

        /// <summary>A partner favor's two join together (favor.partner) - member.join refuses either alone.</summary>
        public static bool JoinsTogether(Prospect p)
        {
            return p != null && (IsPartner(p) || p.Favour == FavourKind.Partner);
        }

        /// <summary>
        /// ScVisit.OnDied: this death has its own tell (scPartnerDied, OnProspectDied) - the partner's, or hers with
        /// her partner made - so her escort's leader is not told scEscortDied too.
        /// </summary>
        internal static bool ToldOnDeath(Prospect p)
        {
            if (p == null || !ScRegistry.Loaded) return false;
            if (IsPartner(p)) { Prospect her = RecordIn(p.CommunityId, p.PartnerOf); return her != null && her.Favour == FavourKind.Partner; }
            if (p.Favour != FavourKind.Partner || p.PartnerId <= 0) return false;
            Prospect pr = RecordIn(p.CommunityId, p.PartnerId);
            return pr != null && pr.PartnerOf == p.Id;
        }

        /// <summary>ScRegistry's [prospect] keys of FV6 (the key lowercased, as the parser gives it).</summary>
        public static void Parse(Prospect p, string key, string val)
        {
            if (p == null) return;
            val = (val ?? "").Trim();
            switch (key)
            {
                case "partnerclass": p.PartnerClass = val; break;
                case "partnername": p.PartnerName = val; break;
                case "partnerid": p.PartnerId = Math.Max(0, I(val)); break;
                case "partnerfound": p.PartnerFound = val == "1"; break;
                case "partnerof": p.PartnerOf = Math.Max(0, I(val)); break;
            }
        }

        /// <summary>The keys ScRegistry writes for FV6 (a client's copy gets them all: nothing private).</summary>
        public static void Write(StringBuilder sb, Prospect p)
        {
            if (sb == null || p == null) return;
            if (p.Favour == FavourKind.Partner)
            {
                if (!string.IsNullOrEmpty(p.PartnerClass)) sb.AppendLine("partnerClass=" + ScFavorFv4.Clean(p.PartnerClass));
                if (!string.IsNullOrEmpty(p.PartnerName)) sb.AppendLine("partnerName=" + ScFavorFv4.Clean(p.PartnerName));
                if (p.PartnerId > 0) sb.AppendLine("partnerId=" + p.PartnerId.ToString(CultureInfo.InvariantCulture));
            }
            if (p.PartnerOf > 0) sb.AppendLine("partnerOf=" + p.PartnerOf.ToString(CultureInfo.InvariantCulture));
            if ((p.Favour == FavourKind.Partner || p.PartnerOf > 0) && p.PartnerFound) sb.AppendLine("partnerFound=1");
        }

        /// <summary>
        /// ScFavorRoll.Wipe (a favor rolled again): the partner's fields go - and a partner made already leaves with
        /// them. A talk's open never rolls again a partner favor whose partner is made, taken on or not
        /// (ScFavorRoll.Refresh; the review of 68f2de84, N2: a favor no longer taken on after a member left, a mode
        /// switch or a disband keeps its partner) - only the console's roll does.
        /// </summary>
        public static void Wipe(Prospect p)
        {
            if (p == null) return;
            if (p.PartnerId > 0 && ScRegistry.Loaded)
            {
                Prospect pr;
                if (ScRegistry.Prospects.TryGetValue(p.PartnerId, out pr) && pr != null && pr.PartnerOf == p.Id)
                    Release(pr, p.Name + "'s favor was rolled again");
            }
            settledSince.Remove(p.Id);
            viewWaitUntil.Remove(p.Id);
            p.PartnerClass = "";
            p.PartnerName = "";
            p.PartnerId = 0;
            p.PartnerFound = false;
        }

        // ------------------------------------------------------------------ the roll (server) ----

        /// <summary>
        /// ScFavorRoll.Roll's partner: room for two in the roster, a class and a free first name, and a building of her
        /// tiers around where she was met (else your home). False when any is missing (the kind is skipped). how: the
        /// log's.
        /// </summary>
        internal static bool TryRoll(Prospect p, int tier, GameRandom rnd, StringBuilder how)
        {
            if (NoRoomNow())
            {
                how.Append("partner: no room for two in the roster (").Append(ScRegistry.Members.Count).Append(" of ").Append(ScConfig.MaxMembers).Append("); ");
                noRoom++;
                return false;
            }
            Vector3i center = p.MetPos;
            string around = "where she was met";
            if (center == Vector3i.zero)
            {
                if (!ScZone.HasHome) { how.Append("partner: no place she was met and no home; "); noBuilding++; return false; }
                center = ScZone.Home;
                around = "your home (no place she was met on record)";
            }
            int cls = RollClass(rnd);
            if (cls == 0) { how.Append("partner: no survivor class in this game; "); noClass++; return false; }
            int ring;
            float dist;
            PoiEntry e = ScFavorRoll.PickPoiAround(center, tier, false, "partner", how, out ring, out dist);
            if (e == null) { noBuilding++; return false; }
            string className = ClassNameOf(cls);
            // the name is told before any body exists (the tooltip, the quest): a class with no name list is skipped
            string name = ScUniqueNames.FreeName(cls, rnd != null ? rnd.RandomInt : p.Id);
            if (string.IsNullOrEmpty(name)) { how.Append("partner: no first-name list for ").Append(className).Append("; "); noClass++; return false; }
            p.Favour = FavourKind.Partner;
            p.PoiPos = e.Key;
            p.PoiName = e.Display ?? "";
            p.PoiWidth = e.Size.x;
            p.PoiDepth = e.Size.z;
            p.PoiTier = e.Tier;
            p.PartnerClass = className;
            p.PartnerName = name;
            p.PartnerId = 0;
            p.PartnerFound = false;
            rolls++;
            how.Append("partner: ").Append(name).Append(" (").Append(className).Append(") in ")
               .Append(e.Display).Append(" (tier ").Append(e.Tier).Append(", ").Append(Mathf.RoundToInt(dist)).Append(" m from ").Append(around)
               .Append(", the ").Append(ring).Append(" m ring)");
            return true;
        }

        /// <summary>The roster (the community in scope) has no room for two.</summary>
        private static bool NoRoomNow()
        {
            return ScRegistry.Members.Count + 2 > ScConfig.MaxMembers;
        }

        /// <summary>
        /// ScFavorRoll.Refresh before her yes (nobody has heard it): a partner favor not taken on whose roster has no
        /// room for two any more is rolled again. The reason (the log's), or null.
        /// </summary>
        internal static string NoRoom(Prospect p)
        {
            if (p == null || p.Favour != FavourKind.Partner || p.Started || !NoRoomNow()) return null;
            return "a partner favor with no room for two in the roster any more (round FV6)";
        }

        /// <summary>
        /// The partner's class: a weighted pick from SC's own wild survivor group for the gamestage tier now
        /// (scSurvivorGroupGS01/50/100, as an enclave's person, ScEnclavePeople.RollClass), else SC's own class of the
        /// tier. 0 when the game has none.
        /// </summary>
        private static int RollClass(GameRandom rnd)
        {
            int tier = Mathf.Clamp(ScLoadout.GamestageTier(), 0, 2);
            string group = "scSurvivorGroupGS" + (tier == 0 ? "01" : tier == 1 ? "50" : "100");
            float r = rnd != null ? rnd.RandomFloat : 0.5f;
            List<SEntityClassAndProb> list;
            if (EntityGroups.list != null && EntityGroups.list.TryGetValue(group, out list) && list != null)
            {
                float total = 0f;
                foreach (SEntityClassAndProb c in list) if (Pickable(c)) total += c.prob;
                if (total > 0f)
                {
                    float pick = r * total;
                    int last = 0;
                    foreach (SEntityClassAndProb c in list)
                    {
                        if (!Pickable(c)) continue;
                        last = c.entityClassId;
                        if (pick < c.prob) return c.entityClassId;
                        pick -= c.prob;
                    }
                    return last;
                }
            }
            string cls = ScXnpc.ClassFor((rnd != null ? rnd.RandomFloat : 0.5f) < 0.5f, tier);
            return string.IsNullOrEmpty(cls) ? 0 : EntityClass.FromString(cls);
        }

        private static bool Pickable(SEntityClassAndProb c)
        {
            return c.entityClassId != 0 && c.prob > 0f && ScCommunity.ClassExists(c.entityClassId);
        }

        private static string ClassNameOf(int cls)
        {
            EntityClass ec;
            return EntityClass.list != null && EntityClass.list.TryGetValue(cls, out ec) && ec != null ? ec.entityClassName ?? "" : "";
        }

        // ------------------------------------------------------------------ the tick (server) ----

        /// <summary>
        /// ScTicker.TickCommunity, every second, in the community's scope: each partner favor taken on whose partner is
        /// not made yet (made in the building), and each partner (home, an orphan, a body lost). Its own try.
        /// </summary>
        public static void Tick(World w)
        {
            try
            {
                if (w == null || !ScRegistry.Loaded || !ScCommunity.IsHost) return;
                float now = Time.time;
                scratch.Clear();
                foreach (Prospect p in ScRegistry.Prospects.Values) if (p.Favour == FavourKind.Partner || p.PartnerOf > 0) scratch.Add(p);
                for (int i = 0; i < scratch.Count; i++)
                {
                    Prospect p = scratch[i];
                    Prospect cur;
                    // gone this tick
                    if (!ScRegistry.Prospects.TryGetValue(p.Id, out cur) || !ReferenceEquals(cur, p)) continue;
                    try
                    {
                        if (IsPartner(p)) TickPartner(w, p, now);
                        else TickFavor(w, p, now);
                    }
                    catch (Exception e) { ScLog.Once("fv6-tick-" + p.Id, e); }
                }
                scratch.Clear();
            }
            catch (Exception e)
            {
                ScLog.Once("fv6-tick", e);
            }
        }

        /// <summary>
        /// Her favor: the partner made in the building once it is taken on and can be (TryMake); a partner whose record
        /// is gone - the two can no longer join together (Split), or, nobody holding the id and no live body of it
        /// here, made again (the review of 68f2de84, SF3).
        /// </summary>
        private static void TickFavor(World w, Prospect her, float now)
        {
            if (her.Stage != VisitStage.Guest) { settledSince.Remove(her.Id); return; }
            if (her.PartnerId > 0)
            {
                Prospect pr;
                if (ScRegistry.Prospects.TryGetValue(her.PartnerId, out pr) && pr != null && pr.PartnerOf == her.Id)
                {
                    if (!her.Started || her.Done) settledSince.Remove(her.Id);
                    return;
                }
                // the partner's record is gone. Held by anyone else (a member, another record), or the body alive here
                // and no longer ours (a hit no longer drops the record - SF1 forgives it - but an edit or another
                // path may), or her favor done (no partner left to join with): the pair is split - her favor ends
                // (Split, D36's way)
                int old = her.PartnerId;
                EntityAlive body = ScCommunity.FindNpc(old);
                string held = ScRegistry.GetMember(old) != null ? "a member of a community now"
                            : ScRegistry.GetProspect(old) != null ? "another record holds them now"
                            : body != null && !body.IsDead() ? "their record is gone and their body is not ours any more"
                            : her.Done ? "their record is gone after the arrival" : null;
                if (held != null) { Split(her, body, held); return; }
                // nobody holds the id and no live body of it is here (an edit, an older build's write): made again in
                // the building once the favor is taken on; a body of the old one that loads later goes
                ScRegistry.Doomed.Add(old);
                ScLog.Out(her.Name + "'s partner (entity " + old + ") has no record any more - made again in " + her.PoiName + " (round FV6)");
                her.PartnerId = 0;
                her.PartnerFound = false;
                ScRegistry.SaveAtomic();
            }
            if (!her.Started || her.Done) { settledSince.Remove(her.Id); return; }
            string why;
            TryMake(w, her, now, false, out why);
        }

        /// <summary>
        /// The partner made in her building: a player within EnclaveSpawnRange, its chunks settled for SettleSeconds, a
        /// spot inside (beside a sleeper spot, as the keepsake's box; a building this world no longer has: the
        /// standable ground at its middle), out of every player's view, and no player's land claim overlapping the
        /// building (Claimed). force (the console): no player, view or settle wait asked (the claim still is). why:
        /// what it waits for.
        /// </summary>
        private static bool TryMake(World w, Prospect her, float now, bool force, out string why)
        {
            why = null;
            Vector3 center = Center(her);
            // never in a building a player's land claim overlaps now (claimed since the roll): the favor waits while
            // it does - the console's spawn too
            if (Claimed(her.PoiPos, new Vector3i(Math.Max(1, her.PoiWidth), 1, Math.Max(1, her.PoiDepth)), her.Id,
                        her.Name + "'s partner: " + her.PoiName))
            {
                settledSince.Remove(her.Id);
                why = her.PoiName + " overlaps a player's land claim now";
                return false;
            }
            if (!force && !PlayerNear(w, center, ScConfig.EnclaveSpawnRange))
            {
                settledSince.Remove(her.Id);
                why = "nobody within " + ScConfig.EnclaveSpawnRange + " m of " + her.PoiName;
                return false;
            }
            if (!ScRunners.Settled(w, center))
            {
                settledSince.Remove(her.Id);
                why = "the building's chunks are not loaded and settled";
                return false;
            }
            float since;
            if (!settledSince.TryGetValue(her.Id, out since) || now < since) { settledSince[her.Id] = now; since = now; }
            if (!force && now - since < SettleSeconds) { why = "settling"; return false; }
            // the delta review's NIT 3: after a refusal for a player's view, no spot search (FindBoxSpot's random
            // one) for ViewBackoffSeconds
            float until;
            if (!force && viewWaitUntil.TryGetValue(her.Id, out until) && now < until && until - now <= ViewBackoffSeconds)
            {
                why = "a player would see them appear";
                return false;
            }
            Vector3i spot;
            int door, tight;
            // round PT2: a spot a body fits (BodyFits): never beside a door, room for them - logged once per reason
            if (!FindSpot(w, her, out spot, out door, out tight))
            {
                why = "no spot to stand in " + her.PoiName + ScFavorKeepsake.PassedOver(door, tight);
                ScLog.Once("fv6-nospot-" + her.Id + "-" + why, her.Name + "'s partner is not made yet - " + why + " (round FV6; logged once per reason)");
                return false;
            }
            var at = new Vector3(spot.x + 0.5f, spot.y, spot.z + 0.5f);
            if (!force && ScEnclavePeople.PopsInView(w, at))
            {
                viewWaitUntil[her.Id] = now + ViewBackoffSeconds;
                why = "a player would see them appear";
                return false;
            }
            if (!ScRunners.Settled(w, at)) { why = "the spot's chunks are not settled"; return false; }
            settledSince.Remove(her.Id);
            viewWaitUntil.Remove(her.Id);
            EntityAlive npc = Spawn(w, ClassId(her.PartnerClass), at, null, null, her.PartnerName);
            if (npc == null) { why = "no body could be made (class " + her.PartnerClass + ")"; return false; }
            Prospect pr = Adopt(npc, her, spot);
            made++;
            ScRegistry.SaveAtomic();
            ScLog.Out(her.Name + "'s partner " + pr.Name + " (" + pr.Class + ", entity " + pr.Id + ", tier " + pr.Tier + ") waits in " + her.PoiName + " at " + spot
                      + (force ? " (the console)" : "") + ScMilIntro.PassedCount(door, tight) + " (round FV6)");
            return true;
        }

        /// <summary>
        /// A spot to stand in her building (round PT2: FindBodySpot's - FindBoxSpot's search, never beside a door and with room
        /// for a body), or the standable ground at its middle if it passes the same test. door / tight: the spots passed over.
        /// </summary>
        private static bool FindSpot(World w, Prospect her, out Vector3i spot, out int door, out int tight)
        {
            spot = Vector3i.zero;
            door = tight = 0;
            PrefabInstance pi = ScSecurity.PoiByKey(her.PoiPos);
            if (pi != null && ScFavorKeepsake.FindBodySpot(w, pi, out spot, out door, out tight)) return true;
            Vector3 c = Center(her);
            int x = Mathf.FloorToInt(c.x), z = Mathf.FloorToInt(c.z), y;
            string why;
            int yRef = pi != null ? pi.boundingBoxPosition.y : her.PoiPos.y;
            if (!ScCommunity.FindStandable(w, x, z, yRef, out y)) return false;
            spot = new Vector3i(x, y, z);
            if (!ScCommunity.GoodPost(w, spot, false, out why)) return false;
            if (ScCommunity.BodyFits(w, spot, out why)) return true;
            if (why == "door") door++;
            else tight++;
            return false;
        }

        /// <summary>A body of the class (a stranger SC makes; the record's look and weapons when given), its name kept,
        /// into the world, its first name set before. Null when none could be made.</summary>
        private static EntityAlive Spawn(World w, int cls, Vector3 at, Look look, Loadout loadout, string name)
        {
            if (cls == 0 || !ScCommunity.ClassExists(cls))
            {
                ScLog.Once("fv6-noclass-" + cls, "the partner's class (" + cls + ") is not in this game - SC's own survivor class instead (round FV6)");
                string fallback = ScXnpc.ClassFor(UnityEngine.Random.value < 0.5f, Mathf.Clamp(ScLoadout.GamestageTier(), 0, 2));
                cls = string.IsNullOrEmpty(fallback) ? 0 : EntityClass.FromString(fallback);
                if (cls == 0) return null;
            }
            EntityAlive npc = null;
            try
            {
                npc = ScSpawn.Create(cls, at + Nudge, new Vector3(0f, UnityEngine.Random.Range(0f, 360f), 0f), look, loadout, null, "partner");
                if (npc == null) return null;
                ScStreamerNames.Keep(npc);           // the name the favor told is theirs: no list name, no rename
                if (!string.IsNullOrEmpty(name)) ScNpc.SetFirstName(npc, name);      // before the spawn (round MIL6b): joined players near are told of the body then, name and all
                w.SpawnEntityInWorld(npc);
            }
            catch (Exception e)
            {
                ScLog.Once("fv6-spawn", e);
                return null;
            }
            return npc;
        }

        /// <summary>The partner's guest record for a body just made (Ensure's pins; the guard order at the
        /// spot).</summary>
        private static Prospect Adopt(EntityAlive npc, Prospect her, Vector3i spot)
        {
            string name = ScCommunity.DisplayName(npc);
            var pr = new Prospect
            {
                Id = npc.entityId,
                Class = ScCommunity.ClassName(npc),
                Name = !string.IsNullOrEmpty(her.PartnerName) ? her.PartnerName : name ?? "",
                Stage = VisitStage.Guest,
                StageRead = true,
                FavorRound = ScFavorRoll.Round,
                MetPos = spot,
                NpcPos = spot,
                PartnerOf = her.Id,
                Tier = Mathf.Clamp(ScSkills.RecruitTier(npc) + 1, 1, 3)
            };
            pr.Look = ScLooks.Get(npc);
            pr.Loadout = ScLoadout.Current(npc);
            ScRegistry.Prospects[pr.Id] = pr;
            Pin(npc, pr, new Vector3(spot.x + 0.5f, spot.y, spot.z + 0.5f));
            her.PartnerId = pr.Id;
            her.PartnerFound = false;
            return pr;
        }

        /// <summary>A prospect's pins (ScFavours.Ensure's): Persist, the synced mark, the static spawner, the guard
        /// order where they wait.</summary>
        private static void Pin(EntityAlive npc, Prospect pr, Vector3 at)
        {
            npc.Buffs.SetCustomVar("Persist", 1f);
            ScCommunity.SetSynced(npc, "sc_favour", ScVisit.FavourMark(pr));
            // the review's SF4: every machine hides the vanilla hire
            ScCommunity.SetSynced(npc, PartnerCvar, PartnerMark(pr));
            npc.SetSpawnerSource(EnumSpawnerSource.StaticSpawner);
            ScEnclavePeople.GuardAt(npc, at, at + Quaternion.Euler(0f, npc.rotation.y, 0f) * Vector3.forward * 4f);
            ScDoors.Enable(npc, true);                           // round PT2: as TickPartner's loaded path
            ScCommunity.HoldSleeperLeave(npc);
        }

        /// <summary>
        /// A partner's record: an orphan (her favor gone, or another partner hers) leaves; loaded - the look filled
        /// once, the arrival; not loaded where it waited with a player near - made again (TickLost).
        /// </summary>
        private static void TickPartner(World w, Prospect pr, float now)
        {
            Prospect her;
            if (!ScRegistry.Prospects.TryGetValue(pr.PartnerOf, out her) || her == null || her.Favour != FavourKind.Partner || her.PartnerId != pr.Id)
            {
                Release(pr, "the survivor who asked for them is no longer waiting for them");
                ScRegistry.SaveAtomic();
                return;
            }
            EntityAlive npc = ScCommunity.FindNpc(pr.Id);
            if (npc != null && !npc.IsDead())
            {
                lostSince.Remove(pr.Id);
                if (pr.Look == null || pr.Loadout == null)
                {
                    if (pr.Look == null) pr.Look = ScLooks.Get(npc);
                    if (pr.Loadout == null) pr.Loadout = ScLoadout.Current(npc);
                }
                ScCommunity.SetSynced(npc, PartnerCvar, PartnerMark(pr));   // unchanged: nothing sent (the review's SF4)
                // round PT2: they open doors on the way (ScDoors' opener, UsesOurOpener), and while nobody leads them they hold
                // their ground in a sleeper volume instead of 0-XNPCCore's walk out of it (the soldier's play test)
                ScDoors.Enable(npc, true);
                if (ScCommunity.HiredBy(npc) <= 0) ScCommunity.HoldSleeperLeave(npc);
                if (!pr.Done && pr.PartnerFound && !her.Done && ScZone.HasHome && ScZone.Contains(npc.position) && !ScDowned.IsDown(npc))
                {
                    int leader = ScVisit.EscortLeader(npc);
                    EntityPlayer pl = leader > 0 ? ScPlayers.ByEntity(leader) : null;
                    // the review of 68f2de84, SF4: led home by a player of her community
                    if (pl != null && !pl.IsDead() && ScPlayers.CommunityOf(pl) == her.CommunityId) Arrive(her, pr, npc, pl);
                }
                return;
            }
            if (npc == null) TickLost(w, her, pr, now);
        }

        /// <summary>
        /// The arrival - the favor's earned event: the partner found and led home by a player of the community. Her
        /// favor is done (MarkDone: her Bond when she came along, the leader's Influence), her quest completes in her
        /// community's journals (ScTrust.CloseFavourOfRecord), the community is told. The partner keeps coming along
        /// with the leader (a done favor's escort goes on, FV3) until the join or "Wait here.".
        /// </summary>
        private static void Arrive(Prospect her, Prospect pr, EntityAlive npc, EntityPlayer leader)
        {
            pr.Done = true;
            EntityAlive herNpc = ScCommunity.FindNpc(her.Id);
            ScFavours.MarkDone(herNpc, her, leader);
            if (!her.Done)
            {
                // MarkDone refuses only an enclave person's favor while her enclave is not Allied (er1): kept open,
                // tried again each tick (logged once)
                pr.Done = false;
                ScLog.OnceOut("fv6-notdone-" + her.Id, her.Name + "'s partner is home, but her favor cannot count yet (an enclave's"
                              + " person whose enclave is not Allied; round FV6)");
                return;
            }
            home++;
            ScRegistry.SaveAtomic();
            // the delta review of 817b4ea1, SF1: her community's journals only - another community's favor for her
            // goes on (closed as completed, its CheckDone would count it done)
            ScTrust.CloseFavourOfRecord(her, true);
            ScPlayers.TellCommunityKey("scPartnerArrived", "", pr.Name, her.Name);
            ScLog.Out(pr.Name + " is home safe with " + leader.PlayerDisplayName + " - " + her.Name + "'s favor is done"
                      + (her.ClearedTogether ? ", brought home together (+Bond at the join)" : "") + "; both join in her talk (round FV6)");
        }

        /// <summary>
        /// The partner's body is not loaded: with a player within RemakeNearMeters of where they waited and that spot
        /// settled for RemakeSeconds (no escort, nothing pending), it is gone - made again there under a new id. Not
        /// while a player's land claim covers the spot, unless it is her community's own home (Claimed).
        /// </summary>
        private static void TickLost(World w, Prospect her, Prospect pr, float now)
        {
            if (ScVisit.HasEscort(pr.Id) || ScNpc.IsPending(w, pr.Id) || pr.NpcPos == Vector3i.zero) { lostSince.Remove(pr.Id); return; }
            var at = new Vector3(pr.NpcPos.x + 0.5f, pr.NpcPos.y, pr.NpcPos.z + 0.5f);
            if (!PlayerNear(w, at, RemakeNearMeters) || !ScRunners.Settled(w, at)) { lostSince.Remove(pr.Id); return; }
            // never made again where a player's land claim covers the spot, but her community's own home (waiting there
            // for the join): the partner waits while it does
            if (!(ScZone.HasHome && ScZone.Contains(at))
                && Claimed(pr.NpcPos, new Vector3i(1, 1, 1), pr.Id, her.Name + "'s partner " + pr.Name + ": the spot they waited at " + pr.NpcPos))
            {
                lostSince.Remove(pr.Id);
                return;
            }
            float since;
            if (!lostSince.TryGetValue(pr.Id, out since) || now < since) { lostSince[pr.Id] = now; return; }
            if (now - since < RemakeSeconds) return;
            lostSince.Remove(pr.Id);
            Remake(w, her, pr, at, "no body where they waited for " + RemakeSeconds + " s with a player near");
        }

        /// <summary>
        /// Rounds FV4, FV5 and FV6 together (FV4's review A2, as a keepsake's box and a raider crew's people): the
        /// footprint (a: its min corner, s: its size) overlaps a player's land claim now (ScSecurity.AnyClaimOverlaps).
        /// The roll and a talk's open before the take-on refuse such a building already (ScSecurity.FavorExcluded,
        /// ScFavorRoll.Stale); this is a claim placed after. Logged once per id until it is clear.
        /// </summary>
        private static bool Claimed(Vector3i a, Vector3i s, int id, string what)
        {
            if (!ScSecurity.AnyClaimOverlaps(a, s)) { claimLogged.Remove(id); return false; }
            if (claimLogged.Add(id))
                ScLog.Out(what + " overlaps a player's land claim now - nobody is made there while it does (round FV6)");
            return true;
        }

        /// <summary>The partner's body made again at at under a new id: the record re-keyed, her PartnerId with it, the
        /// old id doomed (a copy that loads later goes).</summary>
        private static bool Remake(World w, Prospect her, Prospect pr, Vector3 at, string why)
        {
            int cls = ClassId(pr.Class);
            if (cls == 0) cls = ClassId(her.PartnerClass);
            EntityAlive npc = Spawn(w, cls, at, pr.Look, pr.Loadout, pr.Name);
            if (npc == null) return false;
            int old = pr.Id;
            ScRegistry.Prospects.Remove(old);
            pr.Id = npc.entityId;
            pr.NpcPos = World.worldToBlockPos(at);
            ScRegistry.Prospects[pr.Id] = pr;
            ScRegistry.Doomed.Add(old);
            her.PartnerId = pr.Id;
            Pin(npc, pr, at);
            remade++;
            ScRegistry.SaveAtomic();
            ScLog.Out(her.Name + "'s partner " + pr.Name + " was made again at " + pr.NpcPos + " (entity " + old + " -> " + pr.Id + "; " + why + ") (round FV6)");
            return true;
        }

        /// <summary>
        /// A partner's record goes (the caller's scope is its community; the caller saves): the escort ends, and the
        /// body walks off and goes once nobody sees it (unloaded: removed when it loads). Kept for the body when
        /// another community courts them.
        /// </summary>
        private static void Release(Prospect pr, string why)
        {
            if (pr == null) return;
            ScRegistry.Prospects.Remove(pr.Id);
            ReleaseBody(pr, why);
        }

        // ------------------------------------------------------------------ the review's SF5: disband and merge ----

        /// <summary>
        /// ScMembership.DisbandSeparate's plan: a partner goes where her favor goes (each record's heir is the holder
        /// of a quest keyed to it, and none is keyed to the partner) - dropped with it when nobody takes hers.
        /// </summary>
        internal static void PairHeirs(CommunityState cs, List<KeyValuePair<Prospect, string>> favTo, List<Prospect> favDrop)
        {
            if (cs == null || favTo == null || favDrop == null) return;
            for (int i = 0; i < favTo.Count; i++)
            {
                Prospect pr = favTo[i].Key;
                Prospect her;
                if (!IsPartner(pr) || !cs.Prospects.TryGetValue(pr.PartnerOf, out her) || her == null) continue;
                string heir = null;
                foreach (KeyValuePair<Prospect, string> kv in favTo) if (ReferenceEquals(kv.Key, her)) { heir = kv.Value; break; }
                if (heir != null) favTo[i] = new KeyValuePair<Prospect, string>(pr, heir);
                else if (favDrop.Contains(her))
                {
                    favTo.RemoveAt(i--);
                    favDrop.Add(pr);
                }
            }
        }

        /// <summary>ScMembership.Merge's order: a partner's record after every other (her record has moved
        /// first).</summary>
        internal static void PartnersLast(List<Prospect> list)
        {
            if (list == null) return;
            var partners = list.FindAll(IsPartner);
            list.RemoveAll(IsPartner);
            list.AddRange(partners);
        }

        /// <summary>
        /// ScMembership.MergeFavour: a partner whose favor did not come along (the community's own record of her was
        /// kept) leaves - true when it was taken out of from and released.
        /// </summary>
        internal static bool MergeDropsPartner(CommunityState from, CommunityState into, Prospect pp)
        {
            if (from == null || into == null || !IsPartner(pp)) return false;
            Prospect her;
            if (into.Prospects.TryGetValue(pp.PartnerOf, out her) && her != null && her.Favour == FavourKind.Partner && her.PartnerId == pp.Id)
                return false;
            from.Prospects.Remove(pp.Id);
            ReleaseBody(pp, "the community's own record of the survivor who asked for them was kept at a merge");
            return true;
        }

        /// <summary>
        /// Release's body part, the record already out of its table (Release; ScMembership's merge, a partner whose
        /// favor stayed behind; its disband, a partner record nobody took - the delta review's NIT 1): the escort ends,
        /// the partner mark goes, and the body walks off (unloaded: removed when it loads) unless anyone else holds
        /// them.
        /// </summary>
        internal static void ReleaseBody(Prospect pr, string why)
        {
            if (pr == null) return;
            EntityAlive npc = ScCommunity.FindNpc(pr.Id);
            ScVisit.EndEscort(pr, npc, why);
            lostSince.Remove(pr.Id);
            if (ScRegistry.GetProspect(pr.Id) == null && ScRegistry.GetMember(pr.Id) == null)
            {
                if (npc != null && !npc.IsDead())
                {
                    ScCommunity.ClearSynced(npc, PartnerCvar);
                    ScVisit.WalkOff(npc, pr.Name);
                }
                else if (npc == null) ScRegistry.Doomed.Add(pr.Id);
            }
            released++;
            ScLog.Out(pr.Name + " (entity " + pr.Id + ") is no longer anyone's partner here and leaves - " + why + " (round FV6)");
        }

        // ------------------------------------------------------------------ D36: a death (server) ----

        /// <summary>
        /// ScCommunity.OnMemberDied (a real death, after 0-XNPCCore's downed state), before the dead one's records and
        /// quests go: every community's record of the body (the review of 68f2de84, SF4: not only the global lookup's
        /// first) - OnProspectDied for each.
        /// </summary>
        internal static void OnBodyDied(EntityAlive npc)
        {
            try
            {
                if (npc == null || !ScRegistry.Loaded || !ScCommunity.IsHost) return;
                var hit = new List<Prospect>();
                foreach (Prospect p in ScCommunities.AllProspects())
                    if (p != null && p.Id == npc.entityId && (IsPartner(p) || (p.Favour == FavourKind.Partner && p.PartnerId > 0))) hit.Add(p);
                for (int i = 0; i < hit.Count; i++) OnProspectDied(npc, hit[i]);
            }
            catch (Exception e)
            {
                ScLog.Once("fv6-bodydied", e);
            }
        }

        /// <summary>
        /// D36 for one record: the partner died - her favor fails and she leaves; she died with her partner made - the
        /// partner leaves. The community is told who died and who left (scPartnerDied).
        /// </summary>
        private static void OnProspectDied(EntityAlive npc, Prospect p)
        {
            try
            {
                if (p == null || !ScRegistry.Loaded || !ScCommunity.IsHost) return;
                if (IsPartner(p))
                {
                    using (ScRegistry.Use(p.CommunityId))
                    {
                        Prospect her;
                        if (!ScRegistry.Prospects.TryGetValue(p.PartnerOf, out her) || her == null || her.Favour != FavourKind.Partner) return;
                        EndHer(her, "her partner " + p.Name + " died (D36)");
                        ScPlayers.TellCommunityKey("scPartnerDied", "", p.Name, her.Name);
                        ScLog.Out(p.Name + ", " + her.Name + "'s partner, died - her favor fails and she leaves " + ScRegistry.Current.Label
                                  + " (round FV6, D36)");
                    }
                    return;
                }
                if (p.Favour != FavourKind.Partner || p.PartnerId <= 0) return;
                using (ScRegistry.Use(p.CommunityId))
                {
                    Prospect pr;
                    if (!ScRegistry.Prospects.TryGetValue(p.PartnerId, out pr) || pr == null || pr.PartnerOf != p.Id) return;
                    Release(pr, p.Name + " died (D36)");
                    failed++;
                    ScRegistry.SaveAtomic();
                    ScPlayers.TellCommunityKey("scPartnerDied", "", p.Name, pr.Name);
                }
            }
            catch (Exception e)
            {
                ScLog.Once("fv6-died", e);
            }
        }

        /// <summary>
        /// The review of 68f2de84, SF3: the two can no longer join together - the partner's record is gone while
        /// someone else holds them (a community's member, another record), their body is alive here but no longer
        /// ours, or after the arrival. As D36: her favor fails, she leaves, the community is told
        /// (scPartnerSplit). A partner's body someone else holds is left to them (only its partner mark goes); one
        /// nobody holds any more goes as ReleaseBody's (the delta review's NIT 1). The caller's scope is her community.
        /// </summary>
        private static void Split(Prospect her, EntityAlive partnerBody, string why)
        {
            string partnerName = !string.IsNullOrEmpty(her.PartnerName) ? her.PartnerName : "?";
            int old = her.PartnerId;
            if (partnerBody != null && !partnerBody.IsDead() && !HeldAsPartner(partnerBody.entityId, -1))
                ScCommunity.ClearSynced(partnerBody, PartnerCvar);
            // the delta review's NIT 1: nobody holds the id (the record gone with the body alive here and not ours, or
            // after the arrival) - no pin of ours stays on the body: its escort ends and it walks off (unloaded:
            // removed when it loads), as ReleaseBody's
            if (old > 0 && ScRegistry.GetProspect(old) == null && ScRegistry.GetMember(old) == null)
            {
                lostSince.Remove(old);
                if (partnerBody != null && !partnerBody.IsDead())
                {
                    ScVisit.EndEscort(null, partnerBody, why);
                    ScVisit.WalkOff(partnerBody, partnerName);
                }
                else if (partnerBody == null) ScRegistry.Doomed.Add(old);
                ScLog.Out(her.Name + "'s partner " + partnerName + " (entity " + old + ") is nobody's now and leaves (round FV6, the delta review's NIT 1)");
            }
            EndHer(her, "her partner " + partnerName + " can no longer join with her: " + why);
            ScPlayers.TellCommunityKey("scPartnerSplit", "", partnerName, her.Name);
            ScLog.Out(her.Name + "'s partner " + partnerName + " (entity " + her.PartnerId + "): " + why + " - her favor fails and she leaves "
                      + ScRegistry.Current.Label + " (round FV6, the review's SF3)");
        }

        /// <summary>D36 (and Split): her favor fails - her escort ends, her quest leaves her community's journals
        /// (ScTrust.CloseFavourOfRecord), her record goes and she walks off (unloaded: removed when she loads). The
        /// caller's scope is her community; this saves.</summary>
        private static void EndHer(Prospect her, string why)
        {
            EntityAlive herNpc = ScCommunity.FindNpc(her.Id);
            ScVisit.EndEscort(her, herNpc, why);
            ScTrust.CloseFavourOfRecord(her, false);      // the delta review's SF1: her community's journals only
            ScRegistry.Prospects.Remove(her.Id);
            settledSince.Remove(her.Id);
            viewWaitUntil.Remove(her.Id);
            if (ScRegistry.GetProspect(her.Id) == null && ScRegistry.GetMember(her.Id) == null)
            {
                if (herNpc != null && !herNpc.IsDead()) ScVisit.WalkOff(herNpc, her.Name);
                else if (herNpc == null) ScRegistry.Doomed.Add(her.Id);
            }
            failed++;
            ScRegistry.SaveAtomic();
        }

        // ------------------------------------------------------------------ the requests (server) ----

        /// <summary>
        /// favor.partner npc verb: VerbRescue - "Your partner sent me. Let's get you out of here." on the partner (her
        /// quest in the talker's journal): found, and they come along (party full: they wait); VerbJoin - "You're both
        /// home. Come join my community." on her: both join (JoinRefusal's gates first, then FV3's join for each).
        /// </summary>
        [ScAction("favor.partner", ScActionAccess.Community)]
        private static void Op(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            int npcId = args.Int(0, -1), verb = args.Int(1, 0);
            if (!ScActionsMembers.FavourInReach(sender, npcId)) { reply.Fail(""); return; }
            if (verb == VerbRescue) Rescue(sender, npcId, reply);
            else if (verb == VerbJoin) JoinBoth(sender, npcId, reply);
            else reply.Fail("");
        }

        private static void Rescue(EntityPlayer sender, int npcId, ScActionReply reply)
        {
            EntityAlive npc = ScActionsMembers.TalkNpc(sender, npcId);
            Prospect pr = ScRegistry.OwnProspect(npcId);
            Prospect her = null;
            if (pr != null && IsPartner(pr)) ScRegistry.Prospects.TryGetValue(pr.PartnerOf, out her);
            if (npc == null || her == null || her.Favour != FavourKind.Partner || her.PartnerId != pr.Id || !her.Started || her.Done || pr.Done)
            {
                if (npc != null) ScTalkContext.SendFactsAfter(sender, npc);
                reply.Fail("");
                return;
            }
            // her quest in the talker's journal (a remote player's last report; none yet: let through, as the escort's
            // own test)
            if (ScQuestNet.HoldsFavour(sender, her.Id) == 0) { ScTalkContext.SendFactsAfter(sender, npc); reply.Fail(""); return; }
            string why;
            if (!ScCommunity.CanRecruit(npc, sender, out why, false, true)) { ScTalkContext.SendFactsAfter(sender, npc); reply.Fail(why ?? ""); return; }
            if (!pr.PartnerFound)
            {
                pr.PartnerFound = true;
                her.PartnerFound = true;
                found++;
                ScLog.Out(sender.PlayerDisplayName + " found " + her.Name + "'s partner " + pr.Name + " in " + her.PoiName + " (round FV6)");
            }
            bool full;
            string refused = ScVisit.Resume(pr, npc, sender, out full);
            ScRegistry.SaveAtomic();
            ScTalkContext.SendFactsAfter(sender, npc);
            if (refused != null)
            {
                // found all the same: "Change of plans - come with me." picks them up
                if (refused.Length > 0) reply.Done(refused, "ui_denied");
                else reply.Done();
                return;
            }
            if (full) { reply.Done(ScActionsMembers.Fmt("scEscortPartyFull", pr.Name)); return; }
            reply.Done();
        }

        private static void JoinBoth(EntityPlayer sender, int npcId, ScActionReply reply)
        {
            EntityAlive herNpc = ScActionsMembers.TalkNpc(sender, npcId);
            Prospect her = ScRegistry.OwnProspect(npcId);
            if (herNpc == null || her == null || her.Favour != FavourKind.Partner) { reply.Fail(""); return; }
            if (!her.Done) { reply.Fail("scFavourNotDone"); return; }
            Prospect pr;
            EntityAlive partnerNpc;
            string why = JoinRefusal(her, sender, out pr, out partnerNpc);
            if (why != null) { ScTalkContext.SendFactsAfter(sender, herNpc); reply.Fail(why); return; }
            string herName = her.Name, partnerName = pr.Name;
            string error;
            if (!ScCommunity.Join(herNpc, sender, out error)) { ScTalkContext.SendFactsAfter(sender, herNpc); reply.Fail(error ?? "scInternal"); return; }
            if (!ScCommunity.Join(partnerNpc, sender, out error))
            {
                // she joined; the partner could not (a gate that changed between the two): a guest of the community
                // from now on, no one's partner - their escort ends here, with no tell (the review of 68f2de84, N3: its
                // quest test would read none and tell scEscortFavorGone)
                Prospect left;
                if (ScRegistry.Prospects.TryGetValue(pr.Id, out left) && left != null)
                {
                    ScVisit.EndEscort(left, partnerNpc, "her partner's join failed after hers - a guest of the community now");
                    left.PartnerOf = 0;
                    left.PartnerFound = false;
                    left.Done = false;
                    ScRegistry.SaveAtomic();
                }
                ScCommunity.ClearSynced(partnerNpc, PartnerCvar);
                ScLog.Out(herName + " joined, but her partner " + partnerName + " could not (" + (error ?? "?") + ") - a guest of the community from now on (round FV6)");
                reply.Done(error ?? "");
                return;
            }
            ScCommunity.ClearSynced(partnerNpc, PartnerCvar);
            joined++;
            ScLog.Out(herName + " and her partner " + partnerName + " joined " + ScRegistry.Current.Label + " together (" + sender.PlayerDisplayName + "; round FV6)");
            reply.Done();          // Admit told the sender for each ("joined", or following until home)
        }

        /// <summary>
        /// The join's gates past her own (Join asks those): null when both may join; else the refusal's words - "" when
        /// silent (no partner favor of hers, the partner's record gone). Server.
        /// </summary>
        internal static string JoinRefusal(Prospect her, EntityPlayer player, out Prospect pr, out EntityAlive partnerNpc)
        {
            pr = null;
            partnerNpc = null;
            if (her == null || her.Favour != FavourKind.Partner || !her.Done || her.PartnerId <= 0) return "";
            if (!ScRegistry.Prospects.TryGetValue(her.PartnerId, out pr) || pr == null || pr.PartnerOf != her.Id) { pr = null; return ""; }
            partnerNpc = ScCommunity.FindNpc(pr.Id);
            if (partnerNpc == null || partnerNpc.IsDead() || ScDowned.IsDown(partnerNpc) || player == null
                || ScRunners.XZ(partnerNpc.position, player.position) > PartnerNearMeters)
                return ScActionsMembers.Fmt("scPartnerAway", pr.Name);
            if (NoRoomNow()) return ScActionsMembers.Fmt("scPartnerNoRoom", pr.Name);
            string why;
            if (!ScCommunity.CanRecruit(partnerNpc, player, out why, false, true)) return string.IsNullOrEmpty(why) ? "" : Localization.Get(why);
            return null;
        }

        /// <summary>
        /// The join row's gate on the talking machine (ScPartner value="join" and its grayed words): the host's
        /// JoinRefusal; a client's from its copy - the partner loaded here, alive and within PartnerNearMeters of the
        /// talker, room for two in its copy of the roster. null: the row is open.
        /// </summary>
        internal static string JoinRefusalHere(Prospect her, EntityPlayer player)
        {
            if (ScCommunity.IsHost)
            {
                Prospect pr;
                EntityAlive pn;
                return JoinRefusal(her, player, out pr, out pn);
            }
            if (her == null || her.Favour != FavourKind.Partner || !her.Done || her.PartnerId <= 0) return "";
            World w = ScCommunity.World;
            EntityAlive npc = w != null ? w.GetEntity(her.PartnerId) as EntityAlive : null;
            string name = !string.IsNullOrEmpty(her.PartnerName) ? her.PartnerName : "?";
            if (npc == null || npc.IsDead() || player == null || ScRunners.XZ(npc.position, player.position) > PartnerNearMeters)
                return ScActionsMembers.Fmt("scPartnerAway", name);
            if (ScRegistry.Members.Count + 2 > ScConfig.MaxMembers) return ScActionsMembers.Fmt("scPartnerNoRoom", name);
            return null;
        }

        /// <summary>The partner, not found yet, her quest in this machine's journal: "Your partner sent me."
        /// shows.</summary>
        internal static bool Waiting(Prospect p, EntityPlayer player)
        {
            return IsPartner(p) && p.Stage == VisitStage.Guest && !p.PartnerFound && !p.Done && ScQuests.FindFavour(player, p.PartnerOf) != null;
        }

        /// <summary>
        /// The partner found: "Change of plans - come with me." shows (the escort rows' own gates: nobody leads them,
        /// room in the party) - before the arrival with her quest in this machine's journal; after it (her quest
        /// completed) until the join, for any player of her community (the review of 68f2de84, SF2: the join needs them
        /// near).
        /// </summary>
        internal static bool Lost(Prospect p, EntityPlayer player)
        {
            return IsPartner(p) && p.Stage == VisitStage.Guest && p.PartnerFound && (p.Done || ScQuests.FindFavour(player, p.PartnerOf) != null);
        }

        // ------------------------------------------------------------------ the talk facts (client) ----

        /// <summary>The talk facts' FV6 state (ScTalkFacts.SkillItems): her favor's partner, a partner's
        /// survivor.</summary>
        public static string FactsText(Prospect p)
        {
            if (p == null) return null;
            if (p.Favour == FavourKind.Partner)
                return FactsHer + p.PartnerId.ToString(CultureInfo.InvariantCulture) + "|" + (p.PartnerFound ? "1" : "0") + "|"
                       + ScFavorFv4.Clean(p.PartnerName).Replace("|", "") + "|" + ScFavorFv4.Clean(p.PartnerClass).Replace("|", "");
            if (p.PartnerOf > 0) return FactsPartner + p.PartnerOf.ToString(CultureInfo.InvariantCulture) + "|" + (p.PartnerFound ? "1" : "0");
            return null;
        }

        /// <summary>
        /// ScTalkContext.View: the view's FV6 fields - the copy's, then the facts' (sent for this talk, so newer). The
        /// facts' encoded text never stays in the view's SkillItems.
        /// </summary>
        public static void ViewFill(Prospect v, Prospect mp, ScTalkFacts f)
        {
            if (v == null) return;
            if (mp != null)
            {
                if (mp.Favour == v.Favour)
                {
                    v.PartnerClass = mp.PartnerClass ?? "";
                    v.PartnerName = mp.PartnerName ?? "";
                    v.PartnerId = mp.PartnerId;
                }
                v.PartnerFound = mp.PartnerFound;
                v.PartnerOf = mp.PartnerOf;
            }
            string s = f != null && f.Favour == (int)v.Favour ? f.SkillItems ?? "" : "";
            if (v.Favour == FavourKind.Partner && s.StartsWith(FactsHer, StringComparison.Ordinal))
            {
                string[] a = s.Substring(FactsHer.Length).Split('|');
                if (a.Length == 4)
                {
                    v.PartnerId = Math.Max(0, I(a[0]));
                    v.PartnerFound = a[1] == "1";
                    v.PartnerName = a[2];
                    v.PartnerClass = a[3];
                }
            }
            else if (v.Favour == FavourKind.None && s.StartsWith(FactsPartner, StringComparison.Ordinal))
            {
                string[] a = s.Substring(FactsPartner.Length).Split('|');
                if (a.Length == 2)
                {
                    v.PartnerOf = Math.Max(0, I(a[0]));
                    v.PartnerFound = a[1] == "1";
                }
            }
            if (v.Favour == FavourKind.Partner || v.PartnerOf > 0) v.SkillItems = "";
        }

        // ------------------------------------------------------------------ the journal ----

        /// <summary>The partner favor's journal quest.</summary>
        public static bool IsQuest(Quest q)
        {
            return q != null && string.Equals(q.ID, QuestId, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// The favor's quest into this machine's own journal: "&lt;name&gt;'s partner", one objective line (the
        /// starting player's language), its marker on the building (POIPosition/POISize) until the partner is found,
        /// then on her (MarkerPlace). error: a Localization key.
        /// </summary>
        public static bool StartQuest(EntityPlayerLocal player, Prospect p, out string error)
        {
            error = null;
            try
            {
                if (player == null || p == null || p.Favour != FavourKind.Partner) { error = "scInternal"; return false; }
                if (QuestClass.s_Quests == null || !QuestClass.s_Quests.ContainsKey(QuestId))
                {
                    error = "scQuestUnavailable";
                    ScLog.Err("quest class " + QuestId + " is not loaded - Config/quests.xml did not apply");
                    return false;
                }
                if (ScQuests.FindFavour(player, p.Id) != null) { error = "scQuestAlready"; return false; }
                Quest q = QuestClass.CreateQuest(QuestId);
                if (q == null) { error = "scQuestUnavailable"; return false; }
                string name = ScQuests.SafeName(p.Name ?? "");
                q.DataVariables[ObjectiveScTalkToSurvivor.NameVar] = name;
                q.DataVariables[ScQuests.TitleVar] = string.Format(Localization.Get("scQuestPartnerNameFmt"), name);
                q.DataVariables[ScFavorFv4.TaskVar] = ScQuests.SafeName(string.Format(Localization.Get("scObjectivePartner"),
                                                                          p.PartnerName ?? "", p.PoiName ?? "", name));
                q.SetPositionData(Quest.PositionDataTypes.POIPosition, new Vector3(p.PoiPos.x, p.PoiPos.y, p.PoiPos.z));
                q.SetPositionData(Quest.PositionDataTypes.POISize, new Vector3(Math.Max(1, p.PoiWidth), 1f, Math.Max(1, p.PoiDepth)));
                q.QuestGiverID = p.Id;
                q.SetPositionData(Quest.PositionDataTypes.QuestGiver, ScQuests.GiverPosition(p));
                QuestJournal j = player.QuestJournal;
                GameManager gm = GameManager.Instance;
                if (j == null || gm == null || gm.persistentPlayers == null || gm.persistentPlayers.GetPlayerDataFromEntityID(player.entityId) == null)
                {
                    error = "scQuestFailed";
                    return false;
                }
#if SC_V34
                j.AddQuest(q, Quest.QuestSource.QuestSystem);
#else
                j.AddQuest(q);
#endif
                ScLog.Out("partner favor quest started for " + p.Name + ": " + ConsoleText(p) + " (round FV6)");
                return true;
            }
            catch (Exception e)
            {
                ScLog.Once("fv6-startquest", e);
                error = "scQuestFailed";
                return false;
            }
        }

        /// <summary>
        /// ScQuests.TickMarkers: the partner favor's marker on the building (its middle, at the ground) until the
        /// partner is found; null: on her, as the supplies quest's.
        /// </summary>
        public static Vector3? MarkerPlace(Quest q, Prospect p)
        {
            if (!IsQuest(q) || p == null || p.Favour != FavourKind.Partner || p.PartnerFound) return null;
            Vector3 pos, size;
            if (!q.GetPositionData(out pos, Quest.PositionDataTypes.POIPosition) || !q.GetPositionData(out size, Quest.PositionDataTypes.POISize)) return null;
            World w = ScCommunity.World;
            float cx = pos.x + size.x / 2f, cz = pos.z + size.z / 2f;
            float y = w != null ? (int)w.GetHeightAt(cx, cz) + 0.25f : pos.y;
            return new Vector3(cx + 0.5f, y, cz + 0.5f);
        }

        // ------------------------------------------------------------------ every machine: its own player ----

        private sealed class Local
        {
            public NavObject Marker;
            public Entity On;
        }

        private static readonly Dictionary<int, Local> locals = new Dictionary<int, Local>();     // her id
        private static readonly List<Prospect> localScratch = new List<Prospect>();
        private static readonly HashSet<int> localIds = new HashSet<int>();

        /// <summary>
        /// ScTicker (every machine): this machine's own player and the partner favors of their community - a marker on
        /// the partner (FV4's fetch_container, tracking the body) while the player is inside her building's footprint
        /// with her quest and the partner, loaded here, is not found yet. Its own try.
        /// </summary>
        public static void LocalTick()
        {
            try
            {
                EntityPlayerLocal lp = ScCommunity.LocalPlayer;
                World w = ScCommunity.World;
                if (lp == null || w == null || lp.IsDead() || (!ScRegistry.Loaded && !ScRegistry.Mirrored))
                {
                    if (locals.Count > 0) { foreach (Local l in locals.Values) Unmark(l); locals.Clear(); }
                    return;
                }
                localScratch.Clear();
                if (ScCommunity.IsHost)
                {
                    using (ScRegistry.Use(lp))
                        foreach (Prospect p in ScRegistry.Prospects.Values) if (p.Favour == FavourKind.Partner && p.Started && !p.Done) localScratch.Add(p);
                }
                else foreach (Prospect p in ScRegistry.Prospects.Values) if (p.Favour == FavourKind.Partner && p.Started && !p.Done) localScratch.Add(p);
                localIds.Clear();
                for (int i = 0; i < localScratch.Count; i++)
                {
                    Prospect her = localScratch[i];
                    localIds.Add(her.Id);
                    Local l;
                    if (!locals.TryGetValue(her.Id, out l)) locals[her.Id] = l = new Local();
                    Mark(lp, w, her, l);
                }
                localScratch.Clear();
                if (locals.Count > localIds.Count)
                {
                    var gone = new List<int>();
                    foreach (var kv in locals) if (!localIds.Contains(kv.Key)) gone.Add(kv.Key);
                    foreach (int id in gone) { Unmark(locals[id]); locals.Remove(id); }
                }
            }
            catch (Exception e)
            {
                ScLog.Once("fv6-localtick", e);
            }
        }

        private static void Mark(EntityPlayerLocal lp, World w, Prospect her, Local l)
        {
            Entity on = her.PartnerId > 0 && !her.PartnerFound ? w.GetEntity(her.PartnerId) : null;
            EntityAlive alive = on as EntityAlive;
            bool want = alive != null && !alive.IsDead() && Inside(lp.position, her) && ScQuests.FindFavour(lp, her.Id) != null;
            NavObjectManager nav = NavObjectManager.Instance;
            // a marker no longer on this body (pooled by the manager since, or the body made again) goes first
            if (l.Marker != null && (!want || !ReferenceEquals(l.On, on) || nav == null || !nav.NavObjectList.Contains(l.Marker)
                                     || !ReferenceEquals(l.Marker.TrackedEntity, on)))
                Unmark(l);
            if (!want || l.Marker != null || nav == null || NavObjectClass.GetNavObjectClass("fetch_container") == null) return;
            l.Marker = nav.RegisterNavObject("fetch_container", on);
            l.On = on;
        }

        private static void Unmark(Local l)
        {
            if (l == null || l.Marker == null) return;
            try
            {
                NavObjectManager nav = NavObjectManager.Instance;
                // only the marker this tracks: the manager pools its objects, so a stale one may be another's by now
                if (nav != null && nav.NavObjectList.Contains(l.Marker) && ReferenceEquals(l.Marker.TrackedEntity, l.On)) nav.UnRegisterNavObject(l.Marker);
            }
            catch (Exception e) { ScLog.Once("fv6-unmark", e); }
            l.Marker = null;
            l.On = null;
        }

        /// <summary>Within her building's footprint (a block's margin), any height.</summary>
        private static bool Inside(Vector3 pos, Prospect p)
        {
            return pos.x >= p.PoiPos.x - 1 && pos.x <= p.PoiPos.x + Math.Max(1, p.PoiWidth) + 1
                   && pos.z >= p.PoiPos.z - 1 && pos.z <= p.PoiPos.z + Math.Max(1, p.PoiDepth) + 1;
        }

        // ------------------------------------------------------------------ the brief, the console ----

        /// <summary>The favor's tooltip ("Favor: find Ben in X and bring them home.").</summary>
        public static string Describe(Prospect p)
        {
            if (p == null || p.Favour != FavourKind.Partner) return "";
            return string.Format(Localization.Get("scFavorPartnerText"), p.PartnerName ?? "", p.PoiName ?? "");
        }

        /// <summary>The console's line for a partner favor, or for a partner's own record.</summary>
        public static string ConsoleText(Prospect p)
        {
            if (p == null) return "";
            if (IsPartner(p))
            {
                Prospect her = Record(p.PartnerOf);
                return "partner of " + (her != null ? her.Name : "?") + " (" + p.PartnerOf + ")" + (p.Done ? ", home" : p.PartnerFound ? ", found" : ", waiting to be found")
                       + (p.NpcPos != Vector3i.zero ? ", last at " + p.NpcPos : "");
            }
            if (p.Favour != FavourKind.Partner) return "";
            return "partner " + (string.IsNullOrEmpty(p.PartnerName) ? "?" : p.PartnerName) + " (" + p.PartnerClass + ") in " + p.PoiName + " at " + p.PoiPos
                   + (p.PoiTier > 0 ? " (tier " + p.PoiTier + ")" : "")
                   + (p.PartnerId > 0 ? ", made: entity " + p.PartnerId + (p.Done ? ", home" : p.PartnerFound ? ", found" : ", not found yet") : ", not made yet");
        }

        /// <summary>
        /// sc favor partner [&lt;id|name&gt; [spawn|show|tp|found|despawn|kill [her]]]: the partner favors and
        /// partners of this community; one's state; the partner made now (spawn: no player, view or settle wait); where
        /// both are (show, with vanilla teleport lines); the partner brought to the typing player (tp); found as by the
        /// rescue row (found); the partner's body removed without a death, to test the remake (despawn); the partner
        /// killed for D36 (kill; kill her: her). Server.
        /// </summary>
        public static void ConsoleCmd(List<string> p, Action<string> output)
        {
            const string usage = "[SC] usage: sc favor partner [<id|name> [spawn|show|tp|found|despawn|kill [her]]]";
            if (p.Count < 3)
            {
                int n = 0;
                foreach (Prospect pr in ScRegistry.Prospects.Values)
                {
                    if (pr.Favour != FavourKind.Partner && !IsPartner(pr)) continue;
                    output("[SC] " + pr.Id + " " + pr.Name + ": " + ConsoleText(pr) + (IsPartner(pr) ? "" : (pr.Started ? " - taken on" : " - not taken on") + (pr.Done ? " - DONE" : "")));
                    n++;
                }
                if (n == 0) output("[SC] no partner favor in this community - sc favor <id|name> roll partner gives one");
                output(usage);
                output("[SC] " + Line());
                return;
            }
            Prospect target = ScFavorRoll.Find(p[2]);
            if (target == null) { output("[SC] no prospect '" + p[2] + "' in this community - sc favor lists them"); return; }
            Prospect her = IsPartner(target) ? Record(target.PartnerOf) : target;
            if (her == null || her.Favour != FavourKind.Partner)
            {
                output("[SC] " + target.Name + "'s favor is no partner favor (" + target.Favour + ") - sc favor " + target.Id + " roll partner");
                return;
            }
            Prospect partner = her.PartnerId > 0 ? Record(her.PartnerId) : null;
            World w = ScCommunity.World;
            string sub = p.Count > 3 ? p[3].ToLowerInvariant() : "";
            EntityAlive pnpc = partner != null ? ScCommunity.FindNpc(partner.Id) : null;
            if (sub == "spawn")
            {
                if (!her.Started || her.Done) { output("[SC] no partner is made while the favor is " + (her.Done ? "done" : "not taken on")); return; }
                if (partner != null) { output("[SC] " + partner.Name + " is made already (entity " + partner.Id + ")"); }
                else
                {
                    string why = null;
                    if (w == null || !TryMake(w, her, Time.time, true, out why)) { output("[SC] not made: " + (why ?? "no world") + " - go near " + her.PoiName); return; }
                    partner = Record(her.PartnerId);
                    output("[SC] made " + (partner != null ? partner.Name + " (entity " + partner.Id + ") at " + partner.NpcPos : "?"));
                }
            }
            else if (sub == "show")
            {
                Vector3 c = Center(her);
                output("[SC] " + her.PoiName + ": teleport " + Mathf.FloorToInt(c.x) + " -1 " + Mathf.FloorToInt(c.z));
                if (partner == null) output("[SC] no partner made yet");
                else
                {
                    Vector3 at = pnpc != null ? pnpc.position : new Vector3(partner.NpcPos.x, partner.NpcPos.y, partner.NpcPos.z);
                    output("[SC] " + partner.Name + " (entity " + partner.Id + ", " + (pnpc != null ? "loaded" : "not loaded") + "): teleport "
                           + Mathf.FloorToInt(at.x) + " " + Mathf.CeilToInt(at.y) + " " + Mathf.FloorToInt(at.z));
                }
            }
            else if (sub == "tp")
            {
                EntityPlayer me = ConsoleCmdSc.Typing;
                if (me == null) { output("[SC] tp needs a player (your own console, not the server's)"); return; }
                if (partner == null || pnpc == null || pnpc.IsDead()) { output("[SC] no partner body loaded - sc favor partner " + her.Id + " show"); return; }
                Vector3 to = me.position + Quaternion.Euler(0f, me.rotation.y, 0f) * Vector3.forward * 2f;
                int y;
                if (w == null || !ScCommunity.FindStandable(w, Mathf.FloorToInt(to.x), Mathf.FloorToInt(to.z), Mathf.FloorToInt(me.position.y), out y)) y = Mathf.FloorToInt(me.position.y);
                pnpc.SetPosition(new Vector3(Mathf.Floor(to.x) + 0.5f, y, Mathf.Floor(to.z) + 0.5f), true);
                if (!ScVisit.IsEscortBody(pnpc)) ScEnclavePeople.GuardAt(pnpc, pnpc.position, me.position);
                output("[SC] " + partner.Name + " stands beside you now");
            }
            else if (sub == "found")
            {
                if (partner == null) { output("[SC] no partner made yet - sc favor partner " + her.Id + " spawn"); return; }
                partner.PartnerFound = her.PartnerFound = true;
                ScRegistry.SaveAtomic();
                output("[SC] " + partner.Name + " is found - \"Change of plans - come with me.\" on them takes them along");
            }
            else if (sub == "kill")
            {
                bool herToo = p.Count > 4 && p[4].ToLowerInvariant() == "her";
                EntityAlive victim = herToo ? ScCommunity.FindNpc(her.Id) : pnpc;
                if (victim == null || victim.IsDead()) { output("[SC] " + (herToo ? her.Name : partner != null ? partner.Name : "the partner") + " is not loaded here"); return; }
                victim.DamageEntity(new DamageSource(EnumDamageSource.Internal, EnumDamageTypes.Suicide), 99999, false);
                output("[SC] " + (herToo ? her.Name : partner.Name) + (victim.IsDead() ? " is dead (D36)" : " is not dead - down (0-XNPCCore's downed state while led: send them to wait first)"));
                return;
            }
            else if (sub == "despawn")
            {
                if (partner == null || pnpc == null || pnpc.IsDead()) { output("[SC] no partner body loaded - sc favor partner " + her.Id + " show"); return; }
                if (ScVisit.HasEscort(partner.Id) || ScVisit.IsEscortBody(pnpc)) { output("[SC] " + partner.Name + " is led by a player - \"Wait here.\" first"); return; }
                partner.NpcPos = pnpc.GetBlockPosition();
                ScRegistry.SaveAtomic();
                if (w != null) w.RemoveEntity(pnpc.entityId, EnumRemoveEntityReason.Despawned);
                output("[SC] " + partner.Name + "'s body is gone (no death) - with a player within " + RemakeNearMeters + " m of " + partner.NpcPos
                       + ", they are made again there in about " + RemakeSeconds + " s");
                return;
            }
            else if (sub.Length > 0) { output(usage); return; }
            output("[SC] " + her.Id + " " + her.Name + ": " + ConsoleText(her) + (her.Started ? " - taken on" : " - not taken on") + (her.Done ? " - DONE" : "")
                   + (her.MetPos != Vector3i.zero ? " | met at " + her.MetPos : " | no place she was met on record"));
            if (partner != null) output("[SC] " + partner.Id + " " + partner.Name + ": " + ConsoleText(partner));
        }

        // ------------------------------------------------------------------ helpers ----

        /// <summary>A record of the community in scope.</summary>
        private static Prospect Record(int id)
        {
            Prospect p;
            return id > 0 && ScRegistry.Prospects.TryGetValue(id, out p) ? p : null;
        }

        /// <summary>A record of a given community.</summary>
        private static Prospect RecordIn(int cid, int id)
        {
            if (id <= 0) return null;
            using (ScRegistry.Use(cid)) return Record(id);
        }

        private static Vector3 Center(Prospect her)
        {
            return new Vector3(her.PoiPos.x + Math.Max(1, her.PoiWidth) * 0.5f, her.PoiPos.y, her.PoiPos.z + Math.Max(1, her.PoiDepth) * 0.5f);
        }

        private static bool PlayerNear(World w, Vector3 at, float meters)
        {
            List<EntityPlayer> list = w.Players != null ? w.Players.list : null;
            if (list == null) return false;
            for (int i = 0; i < list.Count; i++)
            {
                EntityPlayer pl = list[i];
                if (pl != null && !pl.IsDead() && ScRunners.XZ(at, pl.position) <= meters) return true;
            }
            return false;
        }

        private static int ClassId(string name)
        {
            if (string.IsNullOrEmpty(name)) return 0;
            int cls = EntityClass.FromString(name);
            return ScCommunity.ClassExists(cls) ? cls : 0;
        }

        private static int I(string s)
        {
            int v;
            return int.TryParse((s ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : 0;
        }
    }
}
