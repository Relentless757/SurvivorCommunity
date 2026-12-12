using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using SurvivorCommunity;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FV5 (2026-12-12; research favors_v2 DESIGN.md 3 F, D26, D29, D35): Raider trouble - a guest's favor (FV3's
    /// rules, FavorKindWeights' raiders) to destroy a raider crew holed up in a building of her tiers around your home.
    /// Server only but the dialog's two classes at the end.
    ///   the roll    ScFavorRoll.Roll: PickBuilding - FV3's clear pick (her tiers, FavorPoiTiers; the same rings,
    ///               nearest first; never a building another task holds or a favor never sends anyone to), but no
    ///               sleeper rule and no "known cleared" rule: the crew is the target, and a cleared building is a fine
    ///               hideout (no quest completes on it). At least BandDespawnRange from every community's home point
    ///               (a player at home never brings their bodies, they never see a base), never infested, claimed by a
    ///               player or a band's end. Bands off or no such building: another kind.
    ///   taken on    favor.raiders ("Come with me." / "I'll handle it myself."): the crew is made now - a raider band
    ///               holed up at the building (ScBands.NewHeld; RaiderTroubleSize: 3 / 4 / 5 people by her tier), known
    ///               at once to her community (its red map marker). Taken on before the crew exists, so the death that
    ///               ends it is always an earned event after the favor was taken (the kept rule); "Come with me." is
    ///               FV3's escort (ScVisit).
    ///   the crew    a band like any (ScBandsHeld.cs): records saved (a save and reload or a restart keeps it, the
    ///               dead stay dead), bodies made only near a player (a listen host's client, a dedicated server's
    ///               player too), raiders that attack any player they see, RV1's raider voices; but it never travels,
    ///               and its fight is on a leash (ScBandsHeld.cs: OffLeash) - they give up a chase at it.
    ///   done        the last of them dies, whoever killed them (a player, her, zombies, another community, the
    ///               console's sc favor ... crew kill): ScBands.Destroyed -> OnDestroyed - her favor done
    ///               (ScFavours.MarkDone: FV3's "together" when her body was within 60 m of her escort leader or hirer,
    ///               EscortBondBonus Bond at the join), the killer's Influence when they are of her community, else her
    ///               leader's. "Those raiders won't bother anyone again." then joins her (FV3's join).
    ///   withdrawn   the crew ended any other way (sc band clear, sc favor ... crew end, Bands off): her community is
    ///               told (OnBandEnded: scRaidersGone; Bands off: at her next talk), her escort ends quietly, and her
    ///               next talk rolls her another favor (ScFavorRoll.Refresh: LostWhy).
    ///   orphaned    her favor gone (she joined, left or died, it was rolled again): the crew ends quietly - at once
    ///               with no body out, else once nobody sees them (ScBands.TickBand), never in a player's view.
    /// </summary>
    public static class ScFavorRaiders
    {
        private static readonly List<PoiEntry> near = new List<PoiEntry>();
        private static readonly HashSet<Vector3i> taken = new HashSet<Vector3i>();
        private static int made, destroyed, withdrawn;

        /// <summary>Game start (ScConfig.ResetRaiders): this session's counters.</summary>
        internal static void Reset()
        {
            near.Clear();
            taken.Clear();
            made = destroyed = withdrawn = 0;
        }

        /// <summary>Her crew's size by her tier (RaiderTroubleSize).</summary>
        internal static int CrewSize(int tier) { return Math.Max(1, ScConfig.RaiderTroubleSize[Mathf.Clamp(tier, 1, 3) - 1]); }

        /// <summary>The crew's building is at least this far from the home point (meters): the bands' despawn
        /// range.</summary>
        internal static float MinFromHome { get { return Mathf.Max(ScConfig.BandSpawnRange, ScConfig.BandDespawnRange); } }

        // ------------------------------------------------------------------ the roll ----

        /// <summary>
        /// ScFavorRoll.Roll's raiders: the nearest building around the home of her tier's building tiers, at least
        /// MinFromHome from it and from every other community's home (NearAHome), free (not another task's, not one a
        /// favor never sends anyone to, not infested, claimed or a band's end). how: what was skipped. Null: none
        /// (Bands off, no home, no POI index, nothing fits).
        /// </summary>
        internal static PoiEntry PickBuilding(int tier, StringBuilder how, out int ring, out float dist)
        {
            ring = 0;
            dist = 0f;
            World w = ScCommunity.World;
            if (!ScConfig.Bands) { how.Append("raiders: bands are off (Bands=false); "); return null; }
            if (w == null || !ScZone.HasHome) { how.Append("raiders: no home; "); return null; }
            if (!ScPoiIndex.EnsureBuilt()) { how.Append("raiders: no POI index; "); return null; }
            int r1, r2, r3;
            ScFavorRoll.RingsOf(out r1, out r2, out r3);
            tier = Mathf.Clamp(tier, 1, 3);
            int min = ScConfig.FavorPoiTierMin[tier - 1], max = ScConfig.FavorPoiTierMax[tier - 1];
            Vector3i h = ScZone.Home;
            float hx = h.x + 0.5f, hz = h.z + 0.5f, from = MinFromHome;
            ScPoiIndex.Near(hx, hz, r3, near);
            taken.Clear();
            ScGates.AddTakenPois(taken);
            int wrongTier = 0, tooNear = 0, held = 0, excluded = 0, refused = 0;
            PoiEntry hit = null;
            for (int i = 0; i < near.Count && hit == null; i++)
            {
                PoiEntry e = near[i];
                if (e == null || e.Pi == null) continue;
                if (e.Tier < min || e.Tier > max) { wrongTier++; continue; }
                float d = Mathf.Sqrt((e.X - hx) * (e.X - hx) + (e.Z - hz) * (e.Z - hz));
                if (d < from || NearAHome(e.X, e.Z) != null) { tooNear++; continue; }
                if (taken.Contains(e.Key)) { held++; continue; }
                if (ScSecurity.FavorExcluded(e.Key, e.Size)) { excluded++; continue; }
                if (Refused(w, e.Pi) != null) { refused++; continue; }
                hit = e;
                dist = d;
            }
            int seen = near.Count;
            near.Clear();
            taken.Clear();
            if (hit == null)
            {
                how.Append("raiders: no building of tiers ").Append(min).Append("-").Append(max).Append(" from ").Append(Mathf.RoundToInt(from)).Append(" to ").Append(r3)
                   .Append(" m (").Append(seen).Append(" near: ").Append(wrongTier).Append(" other tiers, ").Append(tooNear).Append(" too near a home, ")
                   .Append(held).Append(" taken, ").Append(excluded).Append(" excluded, ").Append(refused).Append(" infested, claimed or a band's); ");
                return null;
            }
            ring = dist <= r1 ? r1 : dist <= r2 ? r2 : r3;
            return hit;
        }

        /// <summary>
        /// Why this building can no longer hide her crew (null: it can) - the pick's own rules beyond FV3's taken and
        /// excluded: Bands off, infested, a player's claim in it, a band's end, nearer than MinFromHome to any
        /// community's home (NearAHome). ScFavorRoll.Stale asks it of a crew's favor not taken on.
        /// </summary>
        internal static string Refused(World w, PrefabInstance pi)
        {
            if (!ScConfig.Bands) return "bands are off (Bands=false)";
            if (pi == null) return null;
            Vector3i key = pi.boundingBoxPosition;
            if (ScInfestations.IsInfestedPoiKey(key)) return "her building is infested";
            if (w != null && pi.CheckForAnyPlayerHome(w) != GameUtils.EPlayerHomeType.None) return "a player claimed her building";
            if (ScBands.BandAt(key) != null) return "a band heads for her building";
            // round FV5 (the review's S2): every community's home, not only hers (one settled near since her look)
            string home = NearAHome(key.x + pi.boundingBoxSize.x * 0.5f, key.z + pi.boundingBoxSize.z * 0.5f);
            if (home != null) return "her building is " + home;
            return null;
        }

        /// <summary>
        /// Round FV5 (the review's S2): a building's center (x, z) nearer than MinFromHome to any community's home
        /// point - why (null: none is): PickBuilding measures its rings from her community's home, and the rule holds
        /// for every home.
        /// </summary>
        private static string NearAHome(float x, float z)
        {
            float from = MinFromHome;
            foreach (CommunityState cs in ScCommunities.All)
            {
                if (cs == null || cs.Community == null || !cs.Community.HasHome) continue;
                Vector3i h = cs.Community.Home;
                float dx = x - (h.x + 0.5f), dz = z - (h.z + 0.5f);
                if (dx * dx + dz * dz < from * from)
                    return Mathf.RoundToInt(Mathf.Sqrt(dx * dx + dz * dz)) + " m from " + cs.Label + "'s home (" + Mathf.RoundToInt(from) + " m at least)";
            }
            return null;
        }

        /// <summary>
        /// Round FV5 (the review's N3): every raider crew's building - a crew holed up there, or a raider favor's not
        /// done (taken on or not) in any community - for ScBands.PickTrip: a road band never sets out from one or heads
        /// for one.
        /// </summary>
        internal static void AddCrewBuildings(HashSet<Vector3i> into)
        {
            foreach (Band b in ScRegistry.Bands) if (b != null && b.Holed) into.Add(b.To);
            foreach (CommunityState cs in ScCommunities.All)
                foreach (Prospect p in cs.Prospects.Values)
                    if (p != null && p.Favour == FavourKind.Raiders && !p.Done) into.Add(p.PoiPos);
        }

        /// <summary>sc favor pick raiders [tier]: the building this tier's crew would hold now, nothing
        /// changed.</summary>
        internal static string PickText(int tier)
        {
            // AWAITING APPROVAL (round FV5): console text (sc favor pick raiders)
            var how = new StringBuilder();
            int ring;
            float dist;
            PoiEntry e = PickBuilding(tier, how, out ring, out dist);
            return "raiders, tier " + tier + " (buildings " + ScConfig.FavorPoiTierMin[tier - 1] + "-" + ScConfig.FavorPoiTierMax[tier - 1] + ", a crew of " + CrewSize(tier) + "): "
                   + (e != null ? e.Display + " (" + e.Prefab + ", tier " + e.Tier + ") at " + e.Key + ", " + Mathf.RoundToInt(dist) + " m from home - the " + ring + " m ring"
                                : how.ToString().TrimEnd(' ', ';'));
        }

        // ------------------------------------------------------------------ taken on ----

        /// <summary>
        /// "Come with me." / "I'll handle it myself." (args: her npc id, escort 0/1): her crew is made and the favor
        /// taken on; with escort she comes along (FV3's escort; 0-XNPCCore's party full: she waits). The sender's
        /// community in scope.
        /// </summary>
        [ScAction("favor.raiders", ScActionAccess.Community)]
        private static void TakeOnOp(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            int npcId = args.Int(0, -1);
            Prospect p = ScRegistry.OwnProspect(npcId);
            if (p == null || p.Favour != FavourKind.Raiders || p.Done) { reply.Fail("scFavourGone"); return; }
            if (!ScRegistry.Current.Personal && ScVisit.BeforeYes(p)) { reply.Fail(""); return; }      // asked after her yes (FV2)
            if (!ScActionsMembers.FavourInReach(sender, npcId)) { reply.Fail(""); return; }
            EntityAlive npc = ScActionsMembers.TalkNpc(sender, npcId);
            string refused = TakeOn(p, sender);
            if (refused != null)
            {
                if (npc != null) ScTalkContext.SendFactsAfter(sender, npc);
                reply.Fail(refused);
                return;
            }
            if (args.Int(1, 0) != 0)
            {
                bool full = false;
                string no = npc != null ? ScVisit.StartFavor(p, npc, sender, out full) : "";
                if (npc != null) ScTalkContext.SendFactsAfter(sender, npc);
                if (no != null) { if (no.Length > 0) reply.Done(no, "ui_denied"); else reply.Done(); return; }
                if (full) { reply.Done(ScActionsMembers.Fmt("scEscortPartyFull", p.Name)); return; }
                reply.Done();
                return;
            }
            if (npc != null) ScTalkContext.SendFactsAfter(sender, npc);
            reply.Done();
        }

        /// <summary>
        /// Her crew made and the favor taken on (server, her community in scope); taken on already with its crew
        /// standing: nothing new. Null when it went ahead, else the refusal's key. Saves.
        /// </summary>
        internal static string TakeOn(Prospect p, EntityPlayer by)
        {
            if (p == null || p.Favour != FavourKind.Raiders || p.Done) return "scFavourGone";
            if (p.Started && CrewStands(p)) return null;
            // round FV5 (the review's N2): her crew still stands while the favor reads not taken on (an older switch
            // freed it): taken on again with the same crew - never a new one, so the dead stay dead
            Band cur = p.RaidBand > 0 ? ScBands.ById(p.RaidBand) : null;
            if (!p.Started && cur != null && cur.Holed && cur.FavorPid == p.Id && cur.FavorCid == ScRegistry.CurrentId && ScConfig.Bands)
            {
                ScFavourStart.Mark(p);
                ScLog.Out(p.Name + "'s raider favor taken on again by " + (by != null ? by.PlayerDisplayName : "a player") + ": her crew (band " + cur.Id + " at " + cur.ToName
                          + ") still stands (round FV5)");
                return null;
            }
            World w = ScCommunity.World;
            PrefabInstance pi = ScSecurity.PoiByKey(p.PoiPos);
            if (!ScConfig.Bands || w == null || pi == null)
            {
                ScLog.Out(p.Name + "'s raider favor could not be taken on: " + (!ScConfig.Bands ? "bands are off (Bands=false)" : "her building " + p.PoiName + " " + p.PoiPos + " is not in the world") + " (round FV5)");
                return "scFavourGone";
            }
            // rounds FV4 and FV5 together (FV4's review A2): never a crew in a building a player's land claim overlaps
            // (claimed since the roll; her next talk rolls another favor: ScFavorRoll.Stale)
            if (ScSecurity.AnyClaimOverlaps(pi.boundingBoxPosition, pi.boundingBoxSize))
            {
                ScLog.Out(p.Name + "'s raider favor could not be taken on: her building " + p.PoiName + " " + p.PoiPos + " overlaps a player's land claim now (rounds FV4, FV5)");
                return "scFavourGone";
            }
            if (p.RaidBand > 0)
            {
                // a crew of an earlier take-on still standing (never in a normal flow): it goes first
                Band old = ScBands.ById(p.RaidBand);
                p.RaidBand = 0;
                if (old != null) ScBands.EndHeld(old, "replaced by a new crew for the same favor");
            }
            int tier = Mathf.Clamp(p.Tier > 0 ? p.Tier : 1, 1, 3);
            Band b = ScBands.NewHeld(p, pi, string.IsNullOrEmpty(p.PoiName) ? ScSecurity.DisplayName(pi) : p.PoiName, CrewSize(tier), ScRegistry.CurrentId);
            p.RaidBand = b.Id;
            ScFavourStart.Mark(p);         // Started, and saves
            made++;
            ScRegistry.SaveAtomic();
            // AWAITING APPROVAL (round FV5): scRaidersMarked
            if (by != null) ScCommunity.TellKey(by, "scRaidersMarked", "", b.ToName);
            ScLog.Out(p.Name + "'s raider favor taken on by " + (by != null ? by.PlayerDisplayName : "a player") + ": band " + b.Id + ", " + b.Size + " raiders holed up at " + b.ToName
                      + " (tier " + p.PoiTier + ") (round FV5)");
            return null;
        }

        // ------------------------------------------------------------------ her crew ----

        /// <summary>The prospect a crew holed up was made for, while her favor is still a crew's (else null).</summary>
        private static Prospect FavorOf(Band b)
        {
            if (b == null || !b.Holed || b.FavorPid <= 0) return null;
            CommunityState cs = ScCommunities.ById(b.FavorCid);
            Prospect p;
            return cs != null && cs.Prospects.TryGetValue(b.FavorPid, out p) && p != null && p.Favour == FavourKind.Raiders ? p : null;
        }

        /// <summary>
        /// Round FV5 (the delta review's N2): her favor moved to community cid's record (ScMembership: a merge's
        /// MergeFavour, a disband's hand-over, community 0's reset in place) - her crew goes with it: its FavorCid
        /// follows and the new community knows it (KnowHeld), so it is not orphaned and its kill still completes the
        /// moved favor. how: the move, for the log. Nothing for any other favor, or a crew that is not hers.
        /// </summary>
        internal static void MovedTo(Prospect p, int cid, string how)
        {
            if (p == null || p.Favour != FavourKind.Raiders || p.Done || p.RaidBand <= 0) return;
            Band b = ScBands.ById(p.RaidBand);
            if (b == null || !b.Holed || b.FavorPid != p.Id || b.FavorCid == cid) return;
            int from = b.FavorCid;
            b.FavorCid = cid;
            ScBands.KnowHeld(b, cid);
            ScLog.Out(p.Name + "'s raider crew (band " + b.Id + " at " + b.ToName + ") goes with her favor from community " + from + " to community " + cid
                      + " (" + how + ") (round FV5)");
        }

        /// <summary>
        /// ScBands.TickBand: why a crew holed up has no favor holding it any more (null: it has) - she joined, left or
        /// died, her favor was rolled again or withdrawn, an older build dropped the favor. The band then ends quietly:
        /// at once with no body out, else once nobody sees them (never in a player's view; the review's S1).
        /// </summary>
        internal static string Orphaned(Band b)
        {
            if (b.FavorPid <= 0) return "a crew holed up for no favor";
            CommunityState cs = ScCommunities.ById(b.FavorCid);
            Prospect p = null;
            if (cs == null || !cs.Prospects.TryGetValue(b.FavorPid, out p) || p == null)
                return "its favor is gone (she joined, left or died, or her community is gone) (round FV5)";
            if (p.Favour != FavourKind.Raiders || p.RaidBand != b.Id) return "its favor no longer holds it (rolled again or withdrawn) (round FV5)";
            return null;
        }

        /// <summary>
        /// Why her crew's favor, taken on, can no longer be done (null: it can, or it is not one): Bands off, or the
        /// crew ended some other way than destroyed (OnBandEnded), or its record is gone. Server.
        /// </summary>
        internal static string LostWhy(Prospect p)
        {
            if (p == null || p.Favour != FavourKind.Raiders || !p.Started || p.Done) return null;
            if (!ScConfig.Bands) return "bands are off (Bands=false) - her crew cannot be fought";
            if (p.RaidBand <= 0) return "her raider crew ended some other way than destroyed";
            Band b = ScBands.ById(p.RaidBand);
            if (b == null || !b.Holed || b.FavorPid != p.Id) return "her raider crew's record is gone";
            return null;
        }

        /// <summary>Her crew's favor is taken on and its crew stands (ScVisit.TickEscort: her escort goes
        /// on).</summary>
        internal static bool CrewStands(Prospect p)
        {
            return p != null && p.Favour == FavourKind.Raiders && p.Started && !p.Done && LostWhy(p) == null;
        }

        /// <summary>Her crew ended some other way and her community was told then (OnBandEnded): Refresh tells nothing
        /// more.</summary>
        internal static bool WithdrawTold(Prospect p) { return p != null && p.RaidBand <= 0; }

        /// <summary>
        /// ScFavorRoll.Refresh, her crew lost (LostWhy): the favor is no longer taken on, and a crew still on record
        /// (Bands off) ends - quietly, as its favor no longer holds it. The roll that follows wipes the rest.
        /// </summary>
        internal static void Withdraw(Prospect p, string why)
        {
            if (p == null) return;
            int id = p.RaidBand;
            p.RaidBand = 0;
            p.Started = false;
            withdrawn++;
            Band b = id > 0 ? ScBands.ById(id) : null;
            if (b != null) ScBands.EndHeld(b, "its favor was withdrawn: " + why);
            ScLog.Out(p.Name + "'s raider favor is withdrawn (" + why + ") - she asks another (round FV5)");
        }

        /// <summary>
        /// ScBands.Destroyed (server): her crew's last one died - her favor is done (FV3's MarkDone: together when her
        /// body was within 60 m of her escort leader or hirer), paid to the killer when they are of her community, else
        /// to her leader, else nobody (logged); her community is told. Any community's kill counts: the favor is "the
        /// crew is gone", and the crew only exists since she was taken on.
        /// </summary>
        internal static void OnDestroyed(Band b, EntityPlayer by)
        {
            Prospect p = FavorOf(b);
            if (p == null || p.Done || p.RaidBand != b.Id) return;
            using (ScRegistry.Use(b.FavorCid))
            {
                EntityAlive npc = ScCommunity.FindNpc(p.Id);
                if (npc != null && npc.IsDead()) npc = null;
                EntityPlayer payee = by != null && ScPlayers.InCommunity(by, b.FavorCid) ? by : null;
                if (payee == null && npc != null)
                {
                    int leader = ScVisit.EscortLeader(npc);
                    if (leader <= 0) leader = ScCommunity.HiredBy(npc);
                    EntityPlayer lp = leader > 0 ? ScPlayers.ByEntity(leader) : null;
                    if (lp != null && ScPlayers.InCommunity(lp, b.FavorCid)) payee = lp;
                }
                ScFavours.MarkDone(npc, p, payee, true);
                if (!p.Done)
                {
                    ScLog.Out(p.Name + "'s raider crew (band " + b.Id + ") is destroyed, but her favor may not count (round FV5)");
                    return;
                }
                destroyed++;
                // AWAITING APPROVAL (round FV5): scRaidersFavorDone
                ScPlayers.TellCommunityKey("scRaidersFavorDone", "", b.ToName, p.Name ?? "");
                ScLog.Out(p.Name + "'s favor is done: her raider crew at " + b.ToName + " (band " + b.Id + ") is destroyed"
                          + (by != null ? ", the last killed by " + by.PlayerDisplayName : "") + (payee != null ? " - " + payee.PlayerDisplayName + " earns it" : " - nobody of her community earns it")
                          + (p.ClearedTogether ? ", done together with " + p.ClearedWith : "") + " (round FV5)");
                ScRegistry.SaveAtomic();
            }
        }

        /// <summary>
        /// ScBands.End (server), for every band: her crew ended any other way than destroyed (sc band clear, sc favor
        /// ... crew end, an older build's...) while her favor waits on it - withdrawn: her community is told, her next
        /// talk rolls her another favor (ScFavorRoll.Refresh), her escort ends quietly (ScVisit.TickEscort). Destroyed
        /// (done), withdrawn already or no favor: nothing.
        /// </summary>
        internal static void OnBandEnded(Band b, string cause)
        {
            Prospect p = FavorOf(b);
            if (p == null || p.Done || p.RaidBand != b.Id) return;
            p.RaidBand = 0;
            withdrawn++;
            using (ScRegistry.Use(b.FavorCid))
                // AWAITING APPROVAL (round FV5): scRaidersGone
                ScPlayers.TellCommunityKey("scRaidersGone", "ui_denied", b.ToName, p.Name ?? "");
            ScLog.Out(p.Name + "'s raider crew (band " + b.Id + " at " + b.ToName + ") ended without being destroyed (" + cause + ") - her favor is withdrawn, her next talk rolls another (round FV5)");
        }

        // ------------------------------------------------------------------ the console ----

        /// <summary>sc favor's line: this session's crews.</summary>
        internal static string Line()
        {
            // AWAITING APPROVAL (round FV5): console text (sc favor)
            return "raider crews (round FV5): made " + made + ", destroyed " + destroyed + ", withdrawn " + withdrawn + ", holed up now " + ScBands.HeldCount();
        }

        /// <summary>
        /// sc favor &lt;id|name&gt; crew [kill|end]: her crew's state; kill - every living one dies (the favor is
        /// done); end - it ends without being destroyed (the favor is withdrawn).
        /// </summary>
        internal static void ConsoleCrew(Prospect p, string arg, Action<string> output)
        {
            // AWAITING APPROVAL (round FV5): the replies of sc favor ... crew
            if (p.Favour != FavourKind.Raiders) { output("[SC] " + p.Name + "'s favor is no raider crew (" + p.Favour + ") - sc favor " + p.Id + " roll raiders asks one"); return; }
            Band b = p.RaidBand > 0 ? ScBands.ById(p.RaidBand) : null;
            if (b == null)
            {
                output("[SC] " + p.Name + ": " + (p.Done ? "her crew was destroyed - her favor is done"
                                                  : p.Started ? "her crew is gone (" + (LostWhy(p) ?? "withdrawn") + ") - her next talk rolls another favor"
                                                  : "no crew yet - it is made when her favor is taken on (\"Come with me.\" or \"I'll handle it myself.\"); its building: "
                                                    + p.PoiName + " at " + p.PoiPos + " (tier " + p.PoiTier + ")"));
                return;
            }
            string a = (arg ?? "").Trim().ToLowerInvariant();
            if (a.Length == 0) { output("[SC] " + ScBands.HeldLine(b)); return; }
            if (a == "kill") { output("[SC] " + ScBands.ConsoleDestroy(b)); return; }
            if (a == "end")
            {
                ScBands.EndHeld(b, "ended (the console)");
                output("[SC] band " + b.Id + " ended without being destroyed - " + p.Name + "'s favor is withdrawn; her next talk rolls another");
                return;
            }
            output("[SC] usage: sc favor <id|name> crew [kill|end]");
        }
    }

    public static partial class ScConfig
    {
        /// <summary>
        /// Round FV5 (D35, DESIGN.md 6): a raider crew's size by the tier (1 to 3) of the survivor who asks
        /// (RaiderTroubleSize, "tier:size" split by '|').
        /// </summary>
        public static readonly int[] RaiderTroubleSize = { 3, 4, 5 };

        private static void ResetRaiders()
        {
            RaiderTroubleSize[0] = 3;
            RaiderTroubleSize[1] = 4;
            RaiderTroubleSize[2] = 5;
            ScFavorRaiders.Reset();
        }

        private static void ParseRaiders(DynamicProperties p)
        {
            string v;
            if (!p.Values.TryGetValue("RaiderTroubleSize", out v) || string.IsNullOrEmpty(v)) return;
            foreach (string part in v.Split('|'))
            {
                string[] kv = part.Split(':');
                int tier, size;
                if (kv.Length == 2 && int.TryParse(kv[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out tier) && tier >= 1 && tier <= 3
                    && int.TryParse(kv[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out size) && size >= 1 && size <= 8)
                    RaiderTroubleSize[tier - 1] = size;
                else if (part.Trim().Length > 0) ScLog.Warn("config RaiderTroubleSize: cannot parse '" + part + "' (tier:size, tier 1 to 3, size 1 to 8)");
            }
        }

        /// <summary>The config line's FV5 part.</summary>
        internal static string RaidersLine()
        {
            // AWAITING APPROVAL (round FV5): console text (the config line)
            return "raider crews " + RaiderTroubleSize[0] + "/" + RaiderTroubleSize[1] + "/" + RaiderTroubleSize[2];
        }
    }
}

// ---------------------------------------------------------------- the dialog (round FV5) ----

/// <summary>
/// Round FV5: her favor is taken on (Prospect.Started) - value="not" inverts. The raider crew's "Come with me." / "I'll
/// handle it myself." show until it is (its favor has no journal quest to ask, as ScFavourQuestOpen does for a clear).
/// A client reads ScTalkContext.View (the copy's, the facts', and an answer's Note).
/// </summary>
public class DialogRequirementScFavorTaken : BaseDialogRequirement
{
    public override bool CheckRequirement(EntityPlayer player, EntityNPC talkingTo)
    {
        try
        {
            Prospect p = ScFavours.Lookup(ScFavours.CurrentNpc(player));
            bool taken = p != null && p.Started;
            return (Value ?? "").Trim().Equals("not", StringComparison.OrdinalIgnoreCase) ? !taken : taken;
        }
        catch (Exception e) { ScLog.Once("req-favortaken", e); return false; }
    }
}

/// <summary>
/// Round FV5: "Come with me." (value="escort") / "I'll handle it myself." - her raider crew's favor taken on
/// (favor.raiders, on the server: the crew is made, marked on her community's maps), and with escort she comes along. A
/// client notes it taken on once the server says so.
/// </summary>
public class DialogActionScStartRaiders : BaseDialogAction
{
    public override void PerformAction(EntityPlayer player)
    {
        try
        {
            EntityAlive npc = ScFavours.CurrentNpc(player);
            if (npc == null) return;
            int npcId = npc.entityId;
            int escort = (Value ?? "").Trim().Equals("escort", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            ScActions.Request("favor.raiders", r =>
            {
                if (r.Ok && !ScCommunity.IsHost) ScTalkContext.Note(npcId, true, false);
                ScTalkContext.Tell(player, r, true);
            }, npcId, escort);
        }
        catch (Exception e) { ScLog.Once("act-startraiders", e); }
    }
}
