using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FV3 (2026-12-11; research favors_v2 DESIGN.md 2.7, section 3 A-C, D25-D32, D37): the favor a survivor asks once she
    /// has seen your home (ScVisit: rolled at her look, or at her yes when none was; Refresh: at a talk's open), server only:
    ///   the kind   by her tier's weights (FavorKindWeights, D25): T1 clear or supplies, T2 and T3 clear or a skill ask
    ///              (rounds FV4 and FV5: a keepsake, raiders or a debt too; round FV6: a partner too - every kind is
    ///              built now). A kind with no target here is skipped, and the next is drawn from the rest.
    ///   clear      (D26, D27) the nearest building around your home of her tiers (FavorPoiTiers: T1 1-2, T2 3-4, T3 4-5) with
    ///              sleepers, within PoiFavourRange, twice that, then PoiFavorMaxRange (300 / 600 / 1000 m) - none a favor never
    ///              sends anyone to (ScSecurity.FavorExcluded), none another task holds (ScGates.AddTakenPois), none known
    ///              cleared (vanilla's quest would move on at once, or the saved sleeper volumes read clear). None of her tiers:
    ///              another kind.
    ///   supplies   today's supplies favor (SuppliesFavours), unchanged (D37: T1's).
    ///   skill      (D32) two items (T2) or three (T3) of her specialty's SkillFavors row, picked at random among those the
    ///              game has (an overhaul may rename an item); no row, or too few items: the supplies favor instead, with the
    ///              skill ask's weight.
    ///   raiders    round FV5 (D35): a building of her tiers around your home, at least the bands' despawn range from
    ///              it, for a raider crew holed up there (ScFavorRaiders.PickBuilding); the crew itself is made when
    ///              she is taken on. Bands off, or no such building: another kind.
    /// Prospect.FavorRound = Round marks it: FV3's rows (the escort's "Mark it. Come with me.", the skill ask's) are for these
    /// favors only. An older roll - an FV2 guest's favor asked after her yes, D38's held favor, a legacy favor - keeps its
    /// flow (D17).
    /// The skill ask's items travel as "name:count,name:count" (Prospect.SkillItems, the registry's skill=, the talk facts and the
    /// hand-over's hint): vanilla item names, counted and taken by name from the bag and the toolbelt.
    /// </summary>
    public static class ScFavorRoll
    {
        /// <summary>Prospect.FavorRound of a favor rolled here.</summary>
        public const int Round = 3;
        public const string Clear = "clear", Supplies = "supplies", Skill = "skill", Keepsake = "keepsake", Raiders = "raiders",
                            Partner = "partner", Debt = "debt";
        /// <summary>Every kind FavorKindWeights may name (the design's seven; FV3 builds the first three).</summary>
        public static readonly string[] KindNames = { Clear, Supplies, Skill, Keepsake, Raiders, Partner, Debt };
        /// <summary>The hand-over's hint: a skill ask's items (favour.items' answer).</summary>
        public const string HintItems = "fitems";

        private static readonly List<PoiEntry> near = new List<PoiEntry>();
        private static readonly HashSet<Vector3i> taken = new HashSet<Vector3i>();
        /// <summary>Refresh's last look per prospect id (Time.time), and how long it holds.</summary>
        private static readonly Dictionary<int, float> lastRefresh = new Dictionary<int, float>();
        private const float RefreshSeconds = 3f;
        private static int rolled, clears, supplies, skills, again, noBuilding, noSkill;
        private static int raiders, noRaiders;          // round FV5

        /// <summary>Game start (ScConfig.ResetFavor): this session's counters.</summary>
        public static void Reset()
        {
            rolled = clears = supplies = skills = again = noBuilding = noSkill = 0;
            raiders = noRaiders = 0;                    // round FV5
            near.Clear();
            taken.Clear();
            lastRefresh.Clear();
        }

        /// <summary>A kind this build can ask (FV3: clear, supplies, skill; round FV4: keepsake and debt; round FV5:
        /// raiders; round FV6: partner).</summary>
        public static bool Built(string kind) { return kind == Clear || kind == Supplies || kind == Skill || kind == Keepsake || kind == Raiders || kind == Debt || kind == Partner; }

        /// <summary>Her favor was rolled by FV3's rules (its rows: the escort, the skill ask).</summary>
        public static bool IsNew(Prospect p) { return p != null && p.FavorRound >= Round; }

        /// <summary>The search rings, "300/600/1000".</summary>
        internal static string Rings()
        {
            int a, b, c;
            RingsOf(out a, out b, out c);
            return a + "/" + b + "/" + c;
        }

        internal static void RingsOf(out int r1, out int r2, out int r3)          // round FV5: ScFavorRaiders' pick too
        {
            r3 = Math.Max(20, ScConfig.PoiFavorMaxRange);
            r1 = Math.Max(1, Math.Min(ScConfig.PoiFavourRange, r3));
            r2 = Math.Min(r1 * 2, r3);
        }

        private static int TierOf(Prospect p, EntityAlive npc)
        {
            int t = p != null ? p.Tier : 0;
            if (t <= 0) t = ScSkills.RecruitTier(npc) + 1;
            return Math.Max(1, Math.Min(3, t));
        }

        // ------------------------------------------------------------------ the roll (server) ----

        /// <summary>
        /// Her favor by FV3's rules (server; the community in scope): the old one's fields cleared, the kind drawn by her tier's
        /// weights, each kind's target found or the kind skipped. force: one kind only ("clear", "supplies", "skill": sc favor;
        /// a clear with no building, a skill ask with no items fall back to supplies). asSpec: the skill ask's row for this
        /// specialty instead of hers (sc favor ... as). The caller saves and re-marks sc_favour. Returns how it went (the log's).
        /// </summary>
        internal static string Roll(Prospect p, EntityAlive npc, GameRandom rnd, string force = null, Specialty? asSpec = null)
        {
            if (p == null) return "";
            ScConfig.EnsureParsed();
            int tier = TierOf(p, npc);
            Wipe(p);
            var cand = new List<KeyValuePair<string, int>>();
            if (force != null) cand.Add(new KeyValuePair<string, int>(force, 1));
            else
            {
                Dictionary<string, int> w = ScConfig.FavorKindWeights[tier - 1];
                foreach (string k in KindNames)
                {
                    int v;
                    if (Built(k) && w.TryGetValue(k, out v) && v > 0) cand.Add(new KeyValuePair<string, int>(k, v));
                }
            }
            var how = new StringBuilder();
            while (cand.Count > 0 && p.Favour == FavourKind.None)
            {
                int i = Pick(cand, rnd);
                string kind = cand[i].Key;
                int weight = cand[i].Value;
                cand.RemoveAt(i);
                if (kind == Clear)
                {
                    int ring;
                    float dist;
                    PoiEntry e = PickPoi(tier, how, out ring, out dist);
                    if (e != null)
                    {
                        SetPoi(p, e);
                        clears++;
                        how.Append("clear: ").Append(e.Display).Append(" (tier ").Append(e.Tier).Append(", ").Append(Mathf.RoundToInt(dist))
                           .Append(" m from home, the ").Append(ring).Append(" m ring)");
                        continue;
                    }
                    noBuilding++;
                    if (force == Clear) cand.Add(new KeyValuePair<string, int>(Supplies, 1));
                    continue;
                }
                if (kind == Raiders)
                {
                    // round FV5 (D35): the crew's building (the crew is made when she is taken on:
                    // ScFavorRaiders.TakeOn)
                    int ring;
                    float dist;
                    PoiEntry e = ScFavorRaiders.PickBuilding(tier, how, out ring, out dist);
                    if (e != null)
                    {
                        SetPoi(p, e);
                        p.Favour = FavourKind.Raiders;
                        raiders++;
                        how.Append("raiders: a crew of ").Append(ScFavorRaiders.CrewSize(tier)).Append(" at ").Append(e.Display).Append(" (tier ").Append(e.Tier)
                           .Append(", ").Append(Mathf.RoundToInt(dist)).Append(" m from home, the ").Append(ring).Append(" m ring)");
                        continue;
                    }
                    noRaiders++;
                    if (force == Raiders) cand.Add(new KeyValuePair<string, int>(Supplies, 1));
                    continue;
                }
                if (kind == Skill)
                {
                    string items = PickSkill(npc, tier, rnd, asSpec, how);
                    if (items != null)
                    {
                        p.Favour = FavourKind.Skill;
                        p.SkillItems = items;
                        skills++;
                        how.Append("skill: ").Append(items);
                        continue;
                    }
                    noSkill++;
                    AddWeight(cand, Supplies, weight);     // D32: the supplies favor instead, with the skill ask's weight
                    continue;
                }
                // round FV4: a keepsake in a building near where you met her, a debt to an enclave near your base (none
                // here: skipped)
                if (kind == Keepsake)
                {
                    if (ScFavorKeepsake.TryRoll(p, tier, rnd, how)) continue;
                    if (force == Keepsake) cand.Add(new KeyValuePair<string, int>(Supplies, 1));
                    continue;
                }
                if (kind == Debt)
                {
                    if (ScFavorDebt.TryRoll(p, tier, rnd, how)) continue;
                    if (force == Debt) cand.Add(new KeyValuePair<string, int>(Supplies, 1));
                    continue;
                }
                // round FV6: her partner in a building near where you met her (no room for two, no building: skipped)
                if (kind == Partner)
                {
                    if (ScFavorPartner.TryRoll(p, tier, rnd, how)) continue;
                    if (force == Partner) cand.Add(new KeyValuePair<string, int>(Supplies, 1));
                    continue;
                }
                if (kind == Supplies)
                {
                    SetSupplies(p, rnd);
                    supplies++;
                    how.Append("supplies: ").Append(p.ItemCount).Append(" ").Append(p.ItemCategory);
                }
            }
            if (p.Favour == FavourKind.None)
            {
                // nothing her weights allow was possible here: the supplies favor
                SetSupplies(p, rnd);
                supplies++;
                how.Append("supplies (nothing else possible): ").Append(p.ItemCount).Append(" ").Append(p.ItemCategory);
            }
            p.FavorRound = Round;
            rolled++;
            return "tier " + tier + " - " + how;
        }

        /// <summary>
        /// ScVisit.Judge, a yes (server): her favor for the guest she becomes now, when her look rolled none. A favor rolled
        /// already stays (D17: only new rolls follow these rules - an FV2 save's favor rolled at her look keeps today's flow;
        /// a client's "Go on." rows were chosen by it at the talk's open). True when it rolled.
        /// </summary>
        internal static bool AtYes(Prospect p, EntityAlive npc)
        {
            if (p == null || p.Favour != FavourKind.None || p.Started || p.Done || p.Held) return false;
            World w = ScCommunity.World;
            string how = Roll(p, npc, npc != null ? npc.rand ?? (w != null ? w.GetGameRandom() : null) : null);
            ScLog.Out(p.Name + "'s favor at her yes: " + how + " (round FV3)");
            return true;
        }

        /// <summary>
        /// ScVisit.Touch, a talk's open (server; before the rows are chosen, a client's too: the facts follow): a clear of these
        /// rules not taken on yet whose building another task took since her look, or a favor no longer allows (an outpost,
        /// an enclave's), is rolled again. Before her yes (Seen: nobody has heard it) a building that reads cleared since is
        /// rolled again too; after it the player may say so ("Actually, I've already cleared that."). True when it rolled.
        /// The FV3 review:
        ///  - - N5: a guest's clear (heard: she asked it after her yes) rolled again is told to the talker
        ///    (scFavorRerolled).
        ///  - - N6: a guest, a refused guest or one who has looked with no favor at all is rolled one (an older build
        ///    wrote a skill ask back as favour=none: she was stuck with no favor rows); a quest of the lost favor goes.
        ///  - - N9: a favor of the older rules nobody has heard yet (Seen or Refused: it is asked after the yes) is
        ///    rolled again by FV3's: the building around your home, the escort, the skill asks. A guest's (heard) keeps
        ///    its flow (D17).
        /// Never a held favor (D38), a legacy one (no visit), an enclave person's, one taken on or done.
        /// </summary>
        internal static bool Refresh(Prospect p, EntityAlive npc, EntityPlayer player)
        {
            // round FV6: never a partner's own record (a guest with no favor of its own: her favor is the one)
            if (p == null || p.Done || p.Held || p.EncPersonId > 0 || ScFavorPartner.IsPartner(p)) return false;
            // round FV6 (the review of 68f2de84, N2): nor a partner favor whose partner is made (no longer taken on
            // after a member left, a mode switch or a disband: the partner waits, and the favor may be taken on again)
            if (p.Favour == FavourKind.Partner && p.PartnerId > 0) return false;
            if (p.Stage != VisitStage.Seen && p.Stage != VisitStage.Guest && p.Stage != VisitStage.Refused) return false;
            bool none = p.Favour == FavourKind.None;
            bool older = !none && !IsNew(p) && p.Stage != VisitStage.Guest;
            // round FV5: a raider crew's favor is looked at as a clear is - its building before it is taken on, and
            // once taken on its crew, which may have ended some other way than destroyed (the console, Bands off:
            // ScFavorRaiders.LostWhy). Round FV4: a keepsake's building too; round FV6: a partner's
            bool raid = !none && IsNew(p) && p.Favour == FavourKind.Raiders;
            if (!none && !older && !raid && (!IsNew(p) || (p.Favour != FavourKind.Poi && p.Favour != FavourKind.Keepsake && p.Favour != FavourKind.Partner))) return false;
            string lost = raid && p.Started ? ScFavorRaiders.LostWhy(p) : null;
            if (!none && p.Started && lost == null) return false;
            // the host's rows ask once per row: one look every RefreshSeconds per survivor is enough
            float now = Time.time, last;
            if (lastRefresh.TryGetValue(p.Id, out last) && now - last < RefreshSeconds && now >= last) return false;
            lastRefresh[p.Id] = now;
            bool heard = p.Stage == VisitStage.Guest;
            string why = none ? "no favor at all - an older build dropped it (the FV3 review's N6)"
                       : older ? "a favor of the older rules nobody has heard yet (the FV3 review's N9)"
                       // round FV4: a keepsake's building may read cleared; round FV5: a crew's building is never
                       // judged cleared
                       : lost ?? Stale(p, !heard && p.Favour == FavourKind.Poi)
                         // round FV6: before her yes, a roster with no room for two
                         ?? (!heard ? ScFavorPartner.NoRoom(p) : null);
            if (why == null) return false;
            World w = ScCommunity.World;
            string old = ScFavours.Describe(p), oldBuilding = p.PoiName ?? "";
            // N5: the guest's clear she asked after her yes. Round FV5: a crew that ended some other way was told then
            // (ScFavorRaiders.OnBandEnded) - not again
            bool tell = heard && !none && !older && !(lost != null && ScFavorRaiders.WithdrawTold(p));
            // round FV5: her crew's record goes, the favor is no longer taken on
            if (lost != null) ScFavorRaiders.Withdraw(p, why);
            if (none && p.Started)
            {
                // N6: the lost favor's quest (a skill ask's supplies quest) goes with it - the new favor is taken on
                // afresh
                p.Started = false;
                if (ScCommunity.LocalPlayer != null) ScQuests.CloseFavour(ScCommunity.LocalPlayer, p.Id, false);
                ScTalkContext.CloseFavourForOthers(p.Id, false, ScCommunity.LocalPlayer);
            }
            string how = Roll(p, npc, npc != null ? npc.rand ?? (w != null ? w.GetGameRandom() : null) : null);
            again++;
            ScLog.Out(p.Name + "'s favor rolled again at a talk's open (" + why + (none ? "" : ", was: " + old) + "): " + how + " (round FV3)");
            if (tell && player != null) ScCommunity.TellKey(player, "scFavorRerolled", "", p.Name ?? "", oldBuilding);
            return true;
        }

        /// <summary>
        /// Why a clear's building is no longer hers to ask (null: still free) - taken, excluded, or (cleared) read clear.
        /// </summary>
        private static string Stale(Prospect p, bool cleared)
        {
            World w = ScCommunity.World;
            PrefabInstance pi = ScSecurity.PoiByKey(p.PoiPos);
            if (w == null || pi == null) return null;          // no POI read here (the world's decorator): nothing to judge, she keeps it
            taken.Clear();
            Vector3i keep = p.PoiPos;
            FavourKind kind = p.Favour;              // round FV4: a clear's or a keepsake's; round FV5: a crew's too
            p.Favour = FavourKind.None;              // her own target is not "taken" by her
            try { ScGates.AddTakenPois(taken); }
            finally { p.Favour = kind; }
            bool held = taken.Contains(keep);
            taken.Clear();
            if (held) return "another task took her building";
            if (ScSecurity.FavorExcluded(pi.boundingBoxPosition, pi.boundingBoxSize)) return "her building is an outpost's, an enclave's, by a home or in a player's land claim now";
            // round FV5: infested, claimed, a band's
            if (kind == FavourKind.Raiders) return ScFavorRaiders.Refused(w, pi);
            if (cleared && KnownCleared(w, pi)) return "her building reads cleared since her look";
            return null;
        }

        private static bool KnownCleared(World w, PrefabInstance pi)
        {
            string why;
            return ScSecurity.QuestWouldClear(w, pi) || ScSecurity.IsCleared(w, pi, out why, false);
        }

        private static void Wipe(Prospect p)
        {
            p.Favour = FavourKind.None;
            p.PoiPos = Vector3i.zero;
            p.PoiName = "";
            p.PoiWidth = p.PoiDepth = 0;
            p.PoiTier = 0;
            p.ItemCategory = Resource.Food;
            p.ItemCount = 0;
            p.SkillItems = "";
            p.ClearedTogether = false;
            p.ClearedWith = "";
            p.ClearedBeforeTaken = false;      // the FV3 delta review's NIT3
            p.FavorRound = 0;
            ScFavorFv4.Wipe(p);                 // round FV4: the keepsake's and the debt's fields (a box left behind goes)
            // round FV5 (a crew taken on is ended before a roll: ScFavorRaiders.Withdraw)
            p.RaidBand = 0;
            ScFavorPartner.Wipe(p);             // round FV6: the partner's fields (a partner made already goes)
        }

        private static int Pick(List<KeyValuePair<string, int>> cand, GameRandom rnd)
        {
            int total = 0;
            for (int i = 0; i < cand.Count; i++) total += Math.Max(0, cand[i].Value);
            if (total <= 0) return 0;
            int roll = rnd != null ? rnd.RandomRange(0, total) : UnityEngine.Random.Range(0, total);
            for (int i = 0; i < cand.Count; i++)
            {
                roll -= Math.Max(0, cand[i].Value);
                if (roll < 0) return i;
            }
            return cand.Count - 1;
        }

        private static void AddWeight(List<KeyValuePair<string, int>> cand, string kind, int weight)
        {
            for (int i = 0; i < cand.Count; i++)
            {
                if (cand[i].Key != kind) continue;
                cand[i] = new KeyValuePair<string, int>(kind, cand[i].Value + Math.Max(1, weight));
                return;
            }
            cand.Add(new KeyValuePair<string, int>(kind, Math.Max(1, weight)));
        }

        private static void SetPoi(Prospect p, PoiEntry e)
        {
            p.Favour = FavourKind.Poi;
            p.PoiPos = e.Key;
            p.PoiName = e.Display ?? "";
            p.PoiWidth = e.Size.x;
            p.PoiDepth = e.Size.z;
            p.PoiTier = e.Tier;
        }

        /// <summary>Today's supplies favor (ScFavours.Roll's supplies half): one of SuppliesFavours.</summary>
        private static void SetSupplies(Prospect p, GameRandom rnd)
        {
            p.Favour = FavourKind.Supplies;
            var choices = ScConfig.SuppliesFavours;
            var pick = choices.Count > 0 ? choices[rnd != null ? rnd.RandomRange(0, choices.Count) : 0] : new KeyValuePair<Resource, int>(Resource.Food, 10);
            p.ItemCategory = pick.Key;
            p.ItemCount = Math.Max(1, pick.Value);
        }

        /// <summary>
        /// D27: the nearest building around the home of this tier's building tiers with sleepers, free and not known cleared, within
        /// PoiFavorMaxRange (the rings are nearest first anyway: the first hit is the 300 m ring's when it has one). how: what was
        /// skipped. Null: none (or no home, no POI index).
        /// </summary>
        internal static PoiEntry PickPoi(int tier, StringBuilder how, out int ring, out float dist)
        {
            ring = 0;
            dist = 0f;
            if (ScCommunity.World == null || !ScZone.HasHome) { how.Append("clear: no home; "); return null; }
            return PickPoiAround(ScZone.Home, tier, true, "clear", how, out ring, out dist);
        }

        /// <summary>
        /// Round FV4: PickPoi around any spot (a keepsake's: where you met her, ScFavorKeepsake) - the same tiers,
        /// rings and exclusions; skipCleared false: a building that reads cleared may be picked too. label: the log's
        /// kind. dist is from center.
        /// </summary>
        internal static PoiEntry PickPoiAround(Vector3i center, int tier, bool skipCleared, string label, StringBuilder how, out int ring, out float dist)
        {
            ring = 0;
            dist = 0f;
            World w = ScCommunity.World;
            if (w == null) { how.Append(label).Append(": no world; "); return null; }
            if (!ScPoiIndex.EnsureBuilt()) { how.Append(label).Append(": no POI index; "); return null; }
            int r1, r2, r3;
            RingsOf(out r1, out r2, out r3);
            int min = ScConfig.FavorPoiTierMin[tier - 1], max = ScConfig.FavorPoiTierMax[tier - 1];
            Vector3i h = center;
            float hx = h.x + 0.5f, hz = h.z + 0.5f;
            ScPoiIndex.Near(hx, hz, r3, near);
            taken.Clear();
            ScGates.AddTakenPois(taken);
            int wrongTier = 0, noSleepers = 0, held = 0, excluded = 0, cleared = 0;
            PoiEntry hit = null;
            for (int i = 0; i < near.Count && hit == null; i++)
            {
                PoiEntry e = near[i];
                if (e == null || e.Pi == null) continue;
                if (e.Tier < min || e.Tier > max) { wrongTier++; continue; }
                if (e.Sleepers <= 0) { noSleepers++; continue; }
                if (taken.Contains(e.Key)) { held++; continue; }
                if (ScSecurity.FavorExcluded(e.Key, e.Size)) { excluded++; continue; }
                if (skipCleared && KnownCleared(w, e.Pi)) { cleared++; continue; }
                hit = e;
            }
            int seen = near.Count;
            near.Clear();
            taken.Clear();
            if (hit == null)
            {
                how.Append(label).Append(": no building of tiers ").Append(min).Append("-").Append(max).Append(" within ").Append(r3).Append(" m (")
                   .Append(seen).Append(" near: ").Append(wrongTier).Append(" other tiers, ").Append(noSleepers).Append(" no sleepers, ")
                   .Append(held).Append(" taken, ").Append(excluded).Append(" excluded, ").Append(cleared).Append(" cleared); ");
                return null;
            }
            dist = Mathf.Sqrt((hit.X - hx) * (hit.X - hx) + (hit.Z - hz) * (hit.Z - hz));
            ring = dist <= r1 ? r1 : dist <= r2 ? r2 : r3;
            return hit;
        }

        /// <summary>Her specialty (her profile's: ScProfile, rolled at the talk's open), None when she has none.</summary>
        internal static Specialty SpecialtyOf(EntityAlive npc)
        {
            if (npc == null) return Specialty.None;
            ScProfile.Ensure(npc);
            Member m = ScProfile.Read(npc);
            return m != null ? m.Specialty : Specialty.None;
        }

        /// <summary>
        /// Round FV3 (option H2): the specialties whose skill ask has a line of its own (Config/dialogs.xml
        /// scVisitFavourSkill&lt;Specialty&gt;); one added later says the generic line until it gets one.
        /// </summary>
        private static readonly HashSet<Specialty> AskLines = new HashSet<Specialty>
        {
            Specialty.Medicine, Specialty.Cooking, Specialty.Mechanics, Specialty.Gardening, Specialty.Chemistry, Specialty.Craftsmanship,
            Specialty.Construction, Specialty.Logistics, Specialty.Bartering, Specialty.Recon, Specialty.Fitness,
            Specialty.FirearmsInstructor, Specialty.Entertainment
        };

        /// <summary>
        /// Round FV3 (option H2), any machine: the specialty whose line asks her skill ask - hers, when it has a line
        /// of its own and its SkillFavors row holds every item asked; else None, the generic line: a survivor with no
        /// specialty (none can have none today; a later round may let one start without and learn it from books), a
        /// specialty with no line, or an ask rolled from another specialty's row (sc favor ... roll skill as
        /// &lt;Specialty&gt;).
        /// </summary>
        internal static Specialty AskSpecialty(EntityAlive npc, Prospect p)
        {
            if (p == null || p.Favour != FavourKind.Skill) return Specialty.None;
            Specialty s = SpecialtyOf(npc);
            if (s == Specialty.None || !AskLines.Contains(s)) return Specialty.None;
            ScConfig.EnsureParsed();
            List<KeyValuePair<string, int>> row;
            if (!ScConfig.SkillFavors.TryGetValue(s, out row) || row == null || row.Count == 0) return Specialty.None;
            foreach (var kv in Items(p.SkillItems))
            {
                bool inRow = false;
                foreach (var r in row)
                {
                    ItemClass ic = Resolve(r.Key);
                    if (string.Equals(ic != null ? ic.Name : r.Key, kv.Key, StringComparison.OrdinalIgnoreCase)) { inRow = true; break; }
                }
                if (!inRow) return Specialty.None;
            }
            return s;
        }

        /// <summary>
        /// D32: two (T2) or three (T3) distinct items of her specialty's SkillFavors row, random, among those the game has
        /// ("name:count,..."). Null: no row, or too few of its items exist here (how says which).
        /// </summary>
        private static string PickSkill(EntityAlive npc, int tier, GameRandom rnd, Specialty? asSpec, StringBuilder how)
        {
            if (tier < 2) { how.Append("skill: tier 1 never asks one; "); return null; }
            Specialty spec = asSpec ?? SpecialtyOf(npc);
            List<KeyValuePair<string, int>> row;
            if (spec == Specialty.None || !ScConfig.SkillFavors.TryGetValue(spec, out row) || row.Count == 0)
            {
                how.Append("skill: no SkillFavors row for ").Append(spec).Append("; ");
                return null;
            }
            int need = tier >= 3 ? 3 : 2;
            var ok = new List<KeyValuePair<string, int>>();
            var missing = new List<string>();
            foreach (var kv in row)
            {
                ItemClass ic = Resolve(kv.Key);
                if (ic != null) ok.Add(new KeyValuePair<string, int>(ic.Name, kv.Value));
                else missing.Add(kv.Key);
            }
            if (missing.Count > 0) ScLog.Once("fv3-skill-missing-" + spec, "favors: SkillFavors " + spec + " names item(s) this game does not have: " + string.Join(", ", missing.ToArray()) + " (round FV3)");
            if (ok.Count < need)
            {
                how.Append("skill: ").Append(spec).Append(" has ").Append(ok.Count).Append(" of ").Append(need).Append(" items here; ");
                return null;
            }
            // a random 'need' of them, in the table's order
            var pickIdx = new List<int>();
            for (int i = 0; i < ok.Count; i++) pickIdx.Add(i);
            while (pickIdx.Count > need) pickIdx.RemoveAt(rnd != null ? rnd.RandomRange(0, pickIdx.Count) : UnityEngine.Random.Range(0, pickIdx.Count));
            var sb = new StringBuilder();
            foreach (int i in pickIdx)
            {
                if (sb.Length > 0) sb.Append(',');
                sb.Append(ok[i].Key).Append(':').Append(ok[i].Value.ToString(CultureInfo.InvariantCulture));
            }
            how.Append("(").Append(spec).Append(") ");
            return sb.ToString();
        }

        private static ItemClass Resolve(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            try { return ItemClass.GetItemClass(name) ?? ItemClass.GetItemClass(name, true); }
            catch (Exception) { return null; }
        }

        // ------------------------------------------------------------------ the items (any machine) ----

        /// <summary>
        /// A skill ask's items, "name:count,name:count" read back (a count left out or bad: 1). The FV3 review's N7: a
        /// name given twice is one item, its counts summed (an ask rolled from a row with a duplicate before the fix).
        /// </summary>
        internal static List<KeyValuePair<string, int>> Items(string s)
        {
            var list = new List<KeyValuePair<string, int>>();
            foreach (string part in (s ?? "").Split(','))
            {
                string t = part.Trim();
                if (t.Length == 0) continue;
                int colon = t.LastIndexOf(':');
                int n = 1;
                string name = colon > 0 ? t.Substring(0, colon).Trim() : t;
                if (colon > 0 && !int.TryParse(t.Substring(colon + 1).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) n = 1;
                if (name.Length == 0) continue;
                int at = list.FindIndex(e => string.Equals(e.Key, name, StringComparison.OrdinalIgnoreCase));
                if (at >= 0) list[at] = new KeyValuePair<string, int>(list[at].Key, list[at].Value + Math.Max(1, n));
                else list.Add(new KeyValuePair<string, int>(name, Math.Max(1, n)));
            }
            return list;
        }

        /// <summary>
        /// The items for the tooltip and the quest: "2x Antibiotics, 2x First Aid Kit" (scFavorSkillItem, this machine's
        /// language).
        /// </summary>
        internal static string ItemsText(string s)
        {
            var sb = new StringBuilder();
            string fmt = Localization.Get("scFavorSkillItem");
            foreach (var kv in Items(s))
            {
                ItemClass ic = Resolve(kv.Key);
                string name = ic != null ? ic.GetLocalizedItemName() : null;
                if (string.IsNullOrEmpty(name)) name = kv.Key;
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(string.Format(fmt, kv.Value, name));
            }
            return sb.ToString();
        }

        /// <summary>The total count asked (the hand-over's log).</summary>
        internal static int Total(string s)
        {
            int n = 0;
            foreach (var kv in Items(s)) n += kv.Value;
            return n;
        }

        /// <summary>
        /// This stack is the item, plain - no mod fitted (vanilla's own rule, ItemValue.HasMods) and, since the FV3
        /// review's S1, no cosmetic either (a dyed tool is the player's own). Counted (HasAll) and taken (TakeAll) by
        /// the same rule.
        /// </summary>
        private static bool Is(ItemStack s, string name)
        {
            return s != null && !s.IsEmpty() && s.itemValue != null && s.itemValue.ItemClass != null
                   && string.Equals(s.itemValue.ItemClass.Name, name, StringComparison.OrdinalIgnoreCase)
                   && !(s.itemValue.HasModSlots && s.itemValue.HasMods()) && !HasCosmetic(s.itemValue);
        }

        /// <summary>S1: a cosmetic is fitted (a dye, a default cosmetic from loot).</summary>
        private static bool HasCosmetic(ItemValue v)
        {
            for (int i = 0; i < v.CosmeticModCount; i++)
            {
                ItemValue c = v.GetCosmeticMod(i);
                if (c != null && !c.IsEmpty()) return true;
            }
            return false;
        }

        /// <summary>How many of this item the player carries (bag and toolbelt).</summary>
        internal static int CountInPlayer(EntityPlayer player, string name)
        {
            int n = 0;
            try
            {
                if (player == null) return 0;
                ItemStack[] bag = player.bag != null ? player.bag.ItemGrid.items : null;
                if (bag != null) for (int i = 0; i < bag.Length; i++) if (Is(bag[i], name)) n += bag[i].count;
                ItemStack[] belt = player.inventory != null ? player.inventory.ItemGrid.items : null;
                if (belt != null) for (int i = 0; i < belt.Length; i++) if (Is(belt[i], name)) n += belt[i].count;
            }
            catch (Exception e)
            {
                ScLog.Once("fv3-count-player", e);
            }
            return n;
        }

        /// <summary>The player carries every item of the ask, each at its count.</summary>
        internal static bool HasAll(EntityPlayer player, string s)
        {
            var items = Items(s);
            if (items.Count == 0) return false;
            foreach (var kv in items) if (CountInPlayer(player, kv.Key) < kv.Value) return false;
            return true;
        }

        /// <summary>S1: one slot a skill ask's item leaves from, and how many (TakeAll's plan).</summary>
        private sealed class TakeStep
        {
            public string Name;
            public bool Belt, Held;
            public int Index, Quality, Count;
        }

        /// <summary>
        /// The FV3 review's S1: the ask's items leave this machine's player's bag and toolbelt from slots chosen here,
        /// never through XUiM_PlayerInventory.RemoveItems (0-SCore replaces it, and vanilla's DecItem takes the first
        /// slot of a type whatever its quality). The whole take is planned before anything leaves: for each item its
        /// plain stacks (Is: no mod, no cosmetic), the held toolbelt slot last, then the lowest quality first, then the
        /// bag before the toolbelt, then slot order. Short of any item: nothing leaves (false, why says which). Each
        /// step then leaves through vanilla's own slot calls (ItemStackGrid.ChangeCount for the bag,
        /// Inventory.ChangeSlotCount for the toolbelt), its exact stack recorded in removed; a slot that no longer
        /// holds what was planned stops the take (false: the caller gives back what left). The machine that runs this
        /// owns the inventory (a client its own; the server reaches no remote bag).
        /// </summary>
        internal static bool TakeAll(EntityPlayerLocal player, string s, List<ItemStack> removed, out string why)
        {
            why = null;
            var items = Items(s);
            if (player == null || player.bag == null || player.inventory == null || items.Count == 0) { why = "no player or no items"; return false; }
            try
            {
                ItemStackGrid bag = player.bag.ItemGrid, belt = player.inventory.ItemGrid;
                int held = player.inventory.holdingItemIdx;
                var plan = new List<TakeStep>();
                var planned = new Dictionary<int, int>();         // slot key (belt: + 100000) -> count already planned from it
                foreach (var kv in items)
                {
                    var cand = new List<TakeStep>();
                    for (int i = 0; i < bag.Length; i++)
                        if (Is(bag[i], kv.Key)) cand.Add(new TakeStep { Name = kv.Key, Index = i, Quality = bag[i].itemValue.Quality });
                    for (int i = 0; i < belt.Length; i++)
                        if (Is(belt[i], kv.Key)) cand.Add(new TakeStep { Name = kv.Key, Belt = true, Index = i, Quality = belt[i].itemValue.Quality, Held = i == held });
                    cand.Sort(TakeOrder);
                    int need = kv.Value;
                    foreach (TakeStep c in cand)
                    {
                        if (need <= 0) break;
                        int key = c.Index + (c.Belt ? 100000 : 0), used;
                        planned.TryGetValue(key, out used);
                        int k = Math.Min((c.Belt ? belt[c.Index] : bag[c.Index]).count - used, need);
                        if (k <= 0) continue;
                        c.Count = k;
                        plan.Add(c);
                        planned[key] = used + k;
                        need -= k;
                    }
                    if (need > 0) { why = "short of " + need + " " + kv.Key; return false; }     // nothing has left yet
                }
                foreach (TakeStep st in plan)
                {
                    ItemStack slot = st.Belt ? belt[st.Index] : bag[st.Index];
                    if (!Is(slot, st.Name) || slot.count < st.Count) { why = "the " + (st.Belt ? "toolbelt" : "bag") + " slot " + st.Index + " changed"; return false; }
                    var copy = new ItemStack(slot.itemValue.Clone(), st.Count);
                    int left = -(st.Belt ? player.inventory.ChangeSlotCount(st.Index, -st.Count) : bag.ChangeCount(st.Index, -st.Count));
                    if (left > 0) removed.Add(new ItemStack(copy.itemValue, left));
                    if (left != st.Count) { why = "the " + (st.Belt ? "toolbelt" : "bag") + " slot " + st.Index + " gave " + left + " of " + st.Count; return false; }
                }
                ScLog.Verbose("skill favor: took " + Total(s) + " item(s) from " + plan.Count + " slot(s): " + PlanText(plan) + " (the FV3 review's S1)");
                return true;
            }
            catch (Exception e)
            {
                ScLog.Once("fv3-take-items", e);
                why = "an error (" + e.GetType().Name + ")";
                return false;
            }
        }

        /// <summary>
        /// S1: the take's order - the held slot last, the lowest quality first, the bag before the toolbelt, slot
        /// order.
        /// </summary>
        private static int TakeOrder(TakeStep a, TakeStep b)
        {
            if (a.Held != b.Held) return a.Held ? 1 : -1;
            if (a.Quality != b.Quality) return a.Quality.CompareTo(b.Quality);
            if (a.Belt != b.Belt) return a.Belt ? 1 : -1;
            return a.Index.CompareTo(b.Index);
        }

        /// <summary>S1: the log's "carBattery x1 (bag 3, quality 2), ..." of a take.</summary>
        private static string PlanText(List<TakeStep> plan)
        {
            var sb = new StringBuilder();
            foreach (TakeStep st in plan)
            {
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(st.Name).Append(" x").Append(st.Count).Append(" (").Append(st.Belt ? "toolbelt " : "bag ").Append(st.Index)
                  .Append(st.Held ? ", held" : "").Append(st.Quality > 0 ? ", quality " + st.Quality : "").Append(')');
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------------ the console ----

        /// <summary>The console's prospect list ends with this line: this session's rolls.</summary>
        public static string Line()
        {
            return "favors (round FV3): rolled " + rolled + " (clear " + clears + ", supplies " + supplies + ", skill " + skills
                   + ", raiders " + raiders + "), rolled again at a talk's open " + again + ", no building " + noBuilding + ", no skill items " + noSkill
                   + ", no raider building " + noRaiders + "; " + ScFavorRaiders.Line();          // round FV5
        }

        /// <summary>
        /// sc favor - the community's prospects' favors and this session's rolls; sc favor pick [tier] - the building each tier
        /// (or this one) would be sent to now, nothing changed; sc favor items - each specialty's SkillFavors row as this game
        /// has it; sc favor &lt;id|name&gt; roll [clear|supplies|skill] [as &lt;Specialty&gt;] - her favor rolled again by
        /// FV3's rules (once she has seen your home; not one taken on, done, held or of the old flow).
        /// </summary>
        public static void ConsoleCmd(List<string> p, Action<string> output)
        {
            try
            {
                ScConfig.EnsureParsed();
                // AWAITING APPROVAL (round FV6): the usage reply's partner and sc favor partner ...
                const string usage = "[SC] usage: sc favor | sc favor pick [raiders] [1-3] | sc favor items | sc favor <id|name> roll [clear|supplies|skill|keepsake|raiders|debt|partner] [as <Specialty>]"
                                     + " | sc favor <id|name> crew [kill|end] | sc favor keepsake ... | sc favor debt ... | sc favor partner ...";
                if (!ScRegistry.Loaded) { output("[SC] the community data is not loaded here (sc favor runs on the server)"); return; }
                if (p.Count < 2)
                {
                    foreach (Prospect pr in ScRegistry.Prospects.Values) output("[SC] " + Describe(pr));
                    if (ScRegistry.Prospects.Count == 0) output("[SC] no prospects");
                    output("[SC] " + Line());
                    output("[SC] " + ScFavorFv4.Line());          // the FV4 review's A4: the FV4 counts
                    output("[SC] " + ScFavorPartner.Line());      // round FV6: the partner counts
                    output("[SC] config: " + ScConfig.FavorLine());
                    return;
                }
                string verb = p[1].ToLowerInvariant();
                // round FV4: the keepsake's and the debt's own steps (ScFavorFv4.ConsoleCmd)
                if (verb == Keepsake || verb == Debt) { ScFavorFv4.ConsoleCmd(p, output); return; }
                // round FV6: the partner's steps
                if (verb == Partner) { ScFavorPartner.ConsoleCmd(p, output); return; }
                if (verb == "pick")
                {
                    int only = 0;
                    // round FV5: sc favor pick raiders [1-3] - the raider crews' buildings instead
                    bool raid = p.Count >= 3 && p[2].Equals(Raiders, StringComparison.OrdinalIgnoreCase);
                    int at = raid ? 3 : 2;
                    if (p.Count > at && (!int.TryParse(p[at], out only) || only < 1 || only > 3)) { output(usage); return; }
                    if (raid)
                    {
                        for (int t = 1; t <= 3; t++) if (only == 0 || t == only) output("[SC] " + ScFavorRaiders.PickText(t));
                        return;
                    }
                    for (int t = 1; t <= 3; t++)
                    {
                        if (only > 0 && t != only) continue;
                        var how = new StringBuilder();
                        int ring;
                        float dist;
                        PoiEntry e = PickPoi(t, how, out ring, out dist);
                        output("[SC] tier " + t + " (buildings " + ScConfig.FavorPoiTierMin[t - 1] + "-" + ScConfig.FavorPoiTierMax[t - 1] + "): "
                               + (e != null ? e.Display + " (" + e.Prefab + ", tier " + e.Tier + ", " + e.Sleepers + " sleeper volumes) at " + e.Key + ", "
                                              + Mathf.RoundToInt(dist) + " m from home - the " + ring + " m ring"
                                            : how.ToString().TrimEnd(' ', ';')));
                    }
                    return;
                }
                if (verb == "items")
                {
                    foreach (Specialty s in Enum.GetValues(typeof(Specialty)))
                    {
                        if (s == Specialty.None) continue;
                        List<KeyValuePair<string, int>> row;
                        if (!ScConfig.SkillFavors.TryGetValue(s, out row) || row.Count == 0) { output("[SC] " + s + ": no row - the supplies favor instead"); continue; }
                        var parts = new List<string>();
                        int have = 0;
                        foreach (var kv in row)
                        {
                            ItemClass ic = Resolve(kv.Key);
                            if (ic != null) have++;
                            parts.Add(kv.Key + " x" + kv.Value + (ic != null ? " (" + ic.GetLocalizedItemName() + ")" : " (MISSING)"));
                        }
                        output("[SC] " + s + ": " + have + " of " + row.Count + " here (T2 needs 2, T3 3) - " + string.Join(", ", parts.ToArray()));
                    }
                    return;
                }
                bool crew = p.Count >= 3 && p[2].Equals("crew", StringComparison.OrdinalIgnoreCase);       // round FV5
                if (p.Count < 3 || (!crew && !p[2].Equals("roll", StringComparison.OrdinalIgnoreCase))) { output(usage); return; }
                Prospect target = Find(p[1]);
                if (target == null) { output("[SC] no prospect '" + p[1] + "' in this community - sc favor lists them"); return; }
                if (crew)
                {
                    ScFavorRaiders.ConsoleCrew(target, p.Count > 3 ? p[3] : null, output);
                    return;
                }
                if (target.Stage == VisitStage.Legacy || target.Held || target.Started || target.Done || target.EncPersonId > 0 || ScFavorPartner.IsPartner(target))
                {
                    // round FV6: a partner has no favor of its own (AWAITING APPROVAL (round FV6): "a partner's")
                    output("[SC] " + target.Name + "'s favor stays as it is (" + (target.Stage == VisitStage.Legacy ? "the old flow" : target.Held ? "held" : target.Done ? "done" : target.Started ? "taken on"
                           : ScFavorPartner.IsPartner(target) ? "a partner's" : "an enclave person's") + ")");
                    return;
                }
                if (target.Stage == VisitStage.Met || target.Stage == VisitStage.Visiting)
                {
                    output("[SC] " + target.Name + " has not seen your home yet - her favor is rolled when she has (" + ScVisit.StageWord(target.Stage) + ")");
                    return;
                }
                string force = null;
                Specialty? asSpec = null;
                for (int i = 3; i < p.Count; i++)
                {
                    string a = p[i].ToLowerInvariant();
                    // round FV4: keepsake, debt; round FV5: raiders; round FV6: partner
                    if (a == Clear || a == Supplies || a == Skill || a == Keepsake || a == Raiders || a == Debt || a == Partner) { force = a; continue; }
                    Specialty sp;
                    if (a == "as" && i + 1 < p.Count && (p[i + 1].Equals("none", StringComparison.OrdinalIgnoreCase) || ScNames.TrySpecialty(p[i + 1], out sp)))
                    {
                        asSpec = p[i + 1].Equals("none", StringComparison.OrdinalIgnoreCase) ? Specialty.None : (Specialty)Enum.Parse(typeof(Specialty), p[i + 1], true);
                        i++;
                        continue;
                    }
                    output(usage);
                    return;
                }
                World w = ScCommunity.World;
                EntityAlive npc = ScCommunity.FindNpc(target.Id);
                string result = Roll(target, npc, npc != null ? npc.rand ?? (w != null ? w.GetGameRandom() : null) : null, force, asSpec);
                if (npc != null) ScCommunity.SetSynced(npc, "sc_favour", ScVisit.FavourMark(target));
                ScRegistry.SaveAtomic();
                ScLog.Out(target.Name + "'s favor rolled again (sc favor): " + result + " (round FV3)");
                output("[SC] " + target.Name + ": " + result);
                output("[SC] " + Describe(target));
            }
            catch (Exception e)
            {
                output("[SC] favor failed: " + e.Message);
                ScLog.Once("fv3-console", e);
            }
        }

        internal static Prospect Find(string key)
        {
            int id;
            if (int.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out id))
            {
                Prospect byId;
                if (ScRegistry.Prospects.TryGetValue(id, out byId)) return byId;
            }
            foreach (Prospect pr in ScRegistry.Prospects.Values)
                if (pr.Name != null && pr.Name.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0) return pr;
            return null;
        }

        /// <summary>One prospect's favor, for the console.</summary>
        private static string Describe(Prospect p)
        {
            string what = p.Favour == FavourKind.Poi ? "clear " + p.PoiName + " at " + p.PoiPos + (p.PoiTier > 0 ? " (tier " + p.PoiTier + ")" : "")
                        : p.Favour == FavourKind.Supplies ? "supplies " + p.ItemCount + " " + p.ItemCategory
                        : p.Favour == FavourKind.Skill ? "skill " + p.SkillItems
                        : p.Favour == FavourKind.Keepsake || p.Favour == FavourKind.Debt ? ScFavorFv4.ConsoleText(p)     // round FV4
                        // round FV5
                        : p.Favour == FavourKind.Raiders ? "raiders at " + p.PoiName + " " + p.PoiPos + " (tier " + p.PoiTier + ")"
                                                           + (p.RaidBand > 0 ? ", band " + p.RaidBand : "")
                        // round FV6
                        : p.Favour == FavourKind.Partner || ScFavorPartner.IsPartner(p) ? ScFavorPartner.ConsoleText(p)
                        : "none yet";
            return p.Id + " " + p.Name + " - " + ScVisit.StageWord(p.Stage) + (p.Tier > 0 ? " tier " + p.Tier : "") + ": " + what
                   + (IsNew(p) ? " (FV3 rules)" : p.Favour != FavourKind.None ? " (older rules)" : "")
                   + (p.Started ? ", taken on" : "") + (p.Done ? ", done" : "") + (p.Held ? ", held" : "") + (p.ClearedTogether ? ", cleared together" : "");
        }
    }
}
