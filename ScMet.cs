using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round TG1 (2026-12-15; research tg1 TG1_DRAFT.md, decisions D1 and D2): who has met whom. Before this round a wild
    /// survivor became a prospect at the first talk while the player had a home (ScTalkContext.Build: ScFavours.Ensure), and a
    /// prospect greets with greet.recruit - "You again. Still thinking about that offer?" to someone she had never seen. Now
    /// each player has a record per survivor:
    ///   the record  ScMetRecord, per player (ScPlayers.IdOf; "local" for a platform-less own player) and per survivor:
    ///               "e&lt;entity id&gt;" for a wild survivor or a prospect, "b&lt;band id&gt;" for a drifter band's person - a band's
    ///               trust is the band's, its bodies are built again with new ids, and its lines speak for the group, so
    ///               meeting one of them is meeting the band. Talked: the last talk (world time); Seen: the last time the
    ///               player was within NearMeters (horizontal) of her; Away: the gap before the time together going on now;
    ///               Offered: the player picked a join row with her at least once (DialogActionScMetOffer).
    ///   when        a record starts at a talk (OnTalkOpened on the talker's machine, NoteTalk on the server for a remote
    ///               talker), never by walking past; members (any community's), enclave people and raiders never get one.
    ///   the gate    State: Never (no record), Recent (met, and apart less than ScMetAwayHours), Back (met, apart that long
    ///               or more), Off (ScMetAwayHours 0, or no answer here). ScGreetings and ScOpeners read it for a stranger,
    ///               a prospect (not a guest waiting at the home) and a trusted band's person.
    ///   presence    Tick, every TickSeconds on the server for every online player and on a client for its own: the
    ///               survivors within NearMeters of the player (one bounds query) that have a record are "seen" (Observe);
    ///               a time together starts again after PresenceGapSeconds out of range, and its Away is the gap before it.
    ///   the save    server only: ScWorldState.Met, written as [world] met= lines (WriteWorld / ParseWorld) - an older build
    ///               ignores and drops them. Pruned every PruneSeconds: a loaded body that is dead or became a member, a
    ///               band that is gone or turned raider, and anyone not seen for ForgetDays game days unless she is still
    ///               a prospect somewhere; MaxRecords at most (the oldest go).
    ///   a client    keeps its own player's records (mine): the server sends them once per session (NetPackageScTalkContext
    ///               kind 5, Met) and the client keeps them in step itself - its own talks, its own offers, its own
    ///               presence ticks - as the server does for it. Its talk opener is decided at once, so it never waits.
    /// Main thread only.
    /// </summary>
    public sealed class ScMetRecord
    {
        public string Player = "";
        public string Who = "";
        public ulong Talked, Seen, Away;
        public bool Offered;
        /// <summary>Session only: the last proximity look that found her near (real time, Time.unscaledTime); below 0 never.</summary>
        public float LastNear = -1f;
        /// <summary>
        /// The TG1 review's NIT (sc met on a server): how a client takes this record from kind 5 - 0 merged (the session's send),
        /// ScMet.SyncReplace taken as it is, ScMet.SyncForget dropped. Never saved.
        /// </summary>
        public byte Sync;

        public string Key { get { return ScMet.KeyOf(Player, Who); } }
    }

    public static class ScMet
    {
        /// <summary>State's answers.</summary>
        public const int Off = -1, Never = 0, Recent = 1, Back = 2;
        /// <summary>ScMetRecord.Sync's bits (kind 5's per-record flags, bits 1 and 2).</summary>
        public const byte SyncReplace = 2, SyncForget = 4;
        /// <summary>The player counts as with her within this many meters (horizontal).</summary>
        public const float NearMeters = 20f;
        /// <summary>The proximity look runs this often (real seconds), on the server and on a client.</summary>
        private const float TickSeconds = 3f;
        /// <summary>A time together ends after this long out of range (real seconds); the next one measures its gap.</summary>
        private const float PresenceGapSeconds = 12f;
        private const float PruneSeconds = 60f;
        /// <summary>A record nobody saw for this many game days is forgotten (unless she is still a prospect somewhere).</summary>
        private const int ForgetDays = 3;
        private const int MaxRecords = 3000;
        /// <summary>At most this many records go to a client at once (its newest).</summary>
        internal const int MaxSync = 400;
        private const ulong TicksPerHour = 1000UL, TicksPerDay = 24000UL;

        /// <summary>Client: this machine's own player's records, by Who.</summary>
        private static readonly Dictionary<string, ScMetRecord> mine = new Dictionary<string, ScMetRecord>(StringComparer.Ordinal);
        /// <summary>Server: the remote players (entity id) sent their records this session.</summary>
        private static readonly HashSet<int> synced = new HashSet<int>();
        private static readonly List<Entity> near = new List<Entity>();
        private static readonly HashSet<string> stale = new HashSet<string>(StringComparer.Ordinal);
        private static float nextTick, nextPrune;
        /// <summary>The talker's machine: the state at the last talk's open, before that talk counted (ScOpeners reads it).</summary>
        private static int snapNpc = -1, snapState = Off;
        private static bool snapOffered;
        private static float snapAt;
        private static int talksNoted, offersNoted, observed, sentRecords, gotRecords, pruned;

        /// <summary>Every machine, at world start and shutdown (ScTalkContext.Reset): the session's state (the saved records are the registry's).</summary>
        public static void Reset()
        {
            mine.Clear();
            synced.Clear();
            near.Clear();
            nextTick = nextPrune = 0f;
            snapNpc = -1;
            snapState = Off;
            snapOffered = false;
            talksNoted = offersNoted = observed = sentRecords = gotRecords = pruned = 0;
        }

        /// <summary>
        /// Server (the TG1 review's M1): this remote player left, or said hello again - his records go to him again at the next
        /// tick (7DTD keeps his entity id on a rejoin, and his game's copy started empty).
        /// </summary>
        internal static void ForgetPlayer(int entityId)
        {
            synced.Remove(entityId);
        }

        // ------------------------------------------------------------------ keys ----

        internal static string KeyOf(string player, string who) { return player + "|" + who; }

        /// <summary>The record's player key: the platform id, "local" for this machine's own player without one; "" none.</summary>
        internal static string PlayerKey(EntityPlayer p)
        {
            if (p == null) return "";
            string id = ScPlayers.IdOf(p);
            if (string.IsNullOrEmpty(id) && p is EntityPlayerLocal) id = ScPlayers.LocalKey;
            return id ?? "";
        }

        /// <summary>Who the record is about: "b&lt;band id&gt;" for a drifter band's person, "e&lt;entity id&gt;" for anyone else; null for nobody.</summary>
        internal static string WhoOf(EntityAlive npc)
        {
            if (npc == null) return null;
            if (ScBands.IsBandNpc(npc))
            {
                int b = (int)npc.Buffs.GetCustomVar(ScBands.BandCvar);
                return b > 0 ? "b" + b.ToString(CultureInfo.InvariantCulture) : null;
            }
            return "e" + npc.entityId.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Someone a record may be kept about: a survivor body that is no community's member and none of an enclave's people.</summary>
        internal static bool Eligible(EntityAlive npc, EntityPlayer player)
        {
            if (npc == null || player == null || npc.IsDead() || !ScXnpc.IsSurvivorBody(npc)) return false;
            if (ScEvents.IsEventBody(npc)) return false;                                               // round EV1: gone with their event
            if (ScMilitary.IsPatrolBody(npc) || ScMilPilot.IsPilotBody(npc)) return false;            // round MIL6: a GRANITE patrol's greetings are the soldiers' own; round MIL6b: a downed pilot's too
            if (ScGates.IsOwnMember(npc, player) || ScGates.IsForeignMember(npc, player)) return false;
            if (ScRegistry.Loaded && ScRegistry.GetMember(npc.entityId) != null) return false;
            if (ScEnclavePeople.IsEnclaveNpc(npc)) return false;
            return true;
        }

        /// <summary>Round NB1, server: some player has talked to this survivor (a record of theirs is kept while they are a prospect).</summary>
        internal static bool AnyoneTalkedTo(int entityId)
        {
            if (!ScRegistry.Loaded) return false;
            string who = "e" + entityId.ToString(CultureInfo.InvariantCulture);
            foreach (ScMetRecord r in ScRegistry.WorldState.Met.Values) if (r.Who == who) return true;
            return false;
        }

        private static ulong Now { get { World w = ScCommunity.World; return w != null ? w.worldTime : 0UL; } }

        private static ulong AwayTicks { get { return (ulong)Math.Max(1.0, Math.Round(ScConfig.ScMetAwayHours * TicksPerHour)); } }

        /// <summary>This machine answers for this player: the server for anyone, a client for its own player (a matched server).</summary>
        private static bool Answers(EntityPlayer player)
        {
            if (player == null) return false;
            if (ScCommunity.IsHost) return ScRegistry.Loaded;
            return player is EntityPlayerLocal && ScNet.IsClient && ScNet.ServerMatches;
        }

        /// <summary>The record for this player and survivor on this machine, or null (create: make one).</summary>
        private static ScMetRecord Find(EntityPlayer player, string who, bool create)
        {
            if (player == null || who == null) return null;
            ScMetRecord r;
            if (ScCommunity.IsHost)
            {
                if (!ScRegistry.Loaded) return null;
                string pk = PlayerKey(player);
                if (pk.Length == 0) return null;
                Dictionary<string, ScMetRecord> all = ScRegistry.WorldState.Met;
                string key = KeyOf(pk, who);
                if (all.TryGetValue(key, out r)) return r;
                if (!create) return null;
                all[key] = r = new ScMetRecord { Player = pk, Who = who };
                return r;
            }
            if (!(player is EntityPlayerLocal)) return null;
            if (mine.TryGetValue(who, out r)) return r;
            if (!create) return null;
            mine[who] = r = new ScMetRecord { Player = ScPlayers.LocalKey, Who = who };
            return r;
        }

        // ------------------------------------------------------------------ the state ----

        /// <summary>
        /// Met or not, and how long apart (any machine that answers for the player: see Answers). offered: the player made her an
        /// offer once. Off with ScMetAwayHours 0, for anyone a record is never kept about, or where this machine cannot tell.
        /// </summary>
        public static int State(EntityAlive npc, EntityPlayer player, out bool offered)
        {
            offered = false;
            if (ScConfig.ScMetAwayHours <= 0f || !Answers(player) || !Eligible(npc, player)) return Off;
            string who = WhoOf(npc);
            if (who == null) return Off;
            ScMetRecord r = Find(player, who, false);
            if (r == null) return Never;
            offered = r.Offered;
            return StateOf(r, Now, Time.unscaledTime);
        }

        /// <summary>A record's state now: the gap before the time together going on now, else the time since she last saw him.</summary>
        internal static int StateOf(ScMetRecord r, ulong now, float realNow)
        {
            if (r == null) return Never;
            return Absence(r, now, realNow) >= AwayTicks ? Back : Recent;
        }

        private static ulong Absence(ScMetRecord r, ulong now, float realNow)
        {
            Clamp(r, now);
            bool together = r.LastNear >= 0f && realNow - r.LastNear <= PresenceGapSeconds;
            if (together) return r.Away;
            ulong last = Math.Max(r.Seen, r.Talked);
            return now > last ? now - last : 0UL;
        }

        /// <summary>
        /// The TG1 review's NIT: the world time set back (settime) - a time in the future becomes now, so the gaps count from
        /// here instead of staying 0 until the clock catches up.
        /// </summary>
        private static void Clamp(ScMetRecord r, ulong now)
        {
            if (r.Seen > now) r.Seen = now;
            if (r.Talked > now) r.Talked = now;
        }

        /// <summary>
        /// The talker's machine, for a talk open now with her: the state before this talk counted (OnTalkOpened's snapshot), else
        /// State. ScOpeners' gate.
        /// </summary>
        internal static int TalkState(EntityAlive npc, EntityPlayer player, out bool offered)
        {
            if (npc != null && snapNpc == npc.entityId && Time.unscaledTime - snapAt < 600f)
            {
                offered = snapOffered;
                return snapState;
            }
            return State(npc, player, out offered);
        }

        /// <summary>The state's word (logs, the console).</summary>
        public static string Word(int state)
        {
            return state == Never ? "never met" : state == Recent ? "met lately" : state == Back ? "met, back after a while" : "off";
        }

        // ------------------------------------------------------------------ what counts ----

        /// <summary>She was near the player now: a time together starts (its Away the gap before it) or goes on.</summary>
        private static void Observe(ScMetRecord r, ulong now, float realNow)
        {
            Clamp(r, now);
            bool together = r.LastNear >= 0f && realNow - r.LastNear <= PresenceGapSeconds;
            if (!together)
            {
                ulong last = Math.Max(r.Seen, r.Talked);
                r.Away = now > last ? now - last : 0UL;
            }
            if (now > r.Seen) r.Seen = now;
            r.LastNear = realNow;
            observed++;
        }

        /// <summary>A talk with her: they are together now, with no gap.</summary>
        private static void Talk(ScMetRecord r, ulong now, float realNow)
        {
            Clamp(r, now);
            r.Talked = Math.Max(r.Talked, now);
            if (now > r.Seen) r.Seen = now;
            r.Away = 0UL;
            r.LastNear = realNow;
            talksNoted++;
        }

        /// <summary>
        /// Patch_TalkOpen (XUiC_DialogWindowGroup.OnOpen), every machine: a talk opened with her on this machine - the state before
        /// it is kept for this talk's opener (TalkState), then the talk counts here (the server's record for the host's own player;
        /// a client's own copy - the server counts it at the talk's Open: NoteTalk).
        /// </summary>
        internal static void OnTalkOpened(EntityAlive npc, EntityPlayer lp)
        {
            try
            {
                if (npc == null || lp == null) return;
                bool offered;
                int state = State(npc, lp, out offered);
                snapNpc = npc.entityId;
                snapState = state;
                snapOffered = offered;
                snapAt = Time.unscaledTime;
                if (state == Off) return;
                ScMetRecord r = Find(lp, WhoOf(npc), true);
                if (r != null) Talk(r, Now, Time.unscaledTime);
                if (ScConfig.Verbose) ScLog.Verbose("met: a talk with " + Who(npc) + " - " + Word(state) + (offered ? " (an offer made)" : "") + " before it");
            }
            catch (Exception e)
            {
                ScLog.Once("met-talk-open", e);
            }
        }

        /// <summary>Server (ScTalkContext.OnTalkOpen): a remote player opened a talk with her - the server's record counts it.</summary>
        internal static void NoteTalk(EntityPlayer p, EntityAlive npc)
        {
            try
            {
                if (p == null || npc == null || p is EntityPlayerLocal || !ScCommunity.IsHost || ScConfig.ScMetAwayHours <= 0f || !Eligible(npc, p)) return;
                ScMetRecord r = Find(p, WhoOf(npc), true);
                if (r != null) Talk(r, Now, Time.unscaledTime);
            }
            catch (Exception e)
            {
                ScLog.Once("met-talk-server", e);
            }
        }

        /// <summary>
        /// DialogActionScMetOffer (the talker's machine): the player picked a join row with her - this machine's record, and the
        /// server's through met.offer (a client).
        /// </summary>
        internal static void NoteOffer(EntityPlayer player, EntityAlive npc)
        {
            if (player == null || npc == null || ScConfig.ScMetAwayHours <= 0f || !Eligible(npc, player)) return;
            ScMetRecord r = Find(player, WhoOf(npc), true);
            if (r != null && !r.Offered) { r.Offered = true; offersNoted++; }
            if (!ScCommunity.IsHost) ScActions.Request("met.offer", reply => { }, npc.entityId);
        }

        /// <summary>met.offer (server): a remote talker's offer.</summary>
        [ScAction("met.offer", ScActionAccess.Anyone, Quiet = true)]
        private static void OfferOp(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            EntityAlive npc = ScActionsMembers.TalkNpc(sender, args.Int(0, -1));
            if (npc == null || sender == null || ScConfig.ScMetAwayHours <= 0f || !Eligible(npc, sender)) { reply.Fail(""); return; }
            ScMetRecord r = Find(sender, WhoOf(npc), true);
            if (r != null && !r.Offered) { r.Offered = true; offersNoted++; }
            reply.Done();
        }

        // ------------------------------------------------------------------ the tick ----

        /// <summary>ScTicker (every machine, about once a second): the proximity look, the first send to a client, the pruning.</summary>
        internal static void Tick()
        {
            if (ScConfig.ScMetAwayHours <= 0f) return;
            float realNow = Time.unscaledTime;
            if (realNow < nextTick) return;
            nextTick = realNow + TickSeconds;
            World w = ScCommunity.World;
            if (w == null) return;
            ulong now = w.worldTime;
            if (ScCommunity.IsHost)
            {
                if (!ScRegistry.Loaded) return;
                List<EntityPlayer> players = ScPlayers.All;
                for (int i = 0; i < players.Count; i++)
                {
                    EntityPlayer p = players[i];
                    if (p == null) continue;
                    string pk = PlayerKey(p);
                    if (pk.Length == 0) continue;
                    if (!(p is EntityPlayerLocal) && !synced.Contains(p.entityId) && ScNet.ClientMatches(p)) Send(p, pk);
                    Look(w, p, pk, now, realNow);
                }
                if (realNow >= nextPrune)
                {
                    nextPrune = realNow + PruneSeconds;
                    Prune(w, now);
                }
                return;
            }
            EntityPlayer lp = ScCommunity.LocalPlayer;
            if (lp == null || mine.Count == 0 || !ScNet.ServerMatches) return;
            Look(w, lp, null, now, realNow);
            if (realNow >= nextPrune)
            {
                nextPrune = realNow + PruneSeconds;
                PruneMine(w, now);
            }
        }

        /// <summary>The survivors near this player with a record: seen now. pk null: this client's own records.</summary>
        private static void Look(World w, EntityPlayer p, string pk, ulong now, float realNow)
        {
            if (p.IsDead()) return;
            near.Clear();
            w.GetEntitiesInBounds(typeof(EntityAlive), new Bounds(p.position, new Vector3(2f * NearMeters, 2f * NearMeters, 2f * NearMeters)), near);
            for (int i = 0; i < near.Count; i++)
            {
                EntityAlive e = near[i] as EntityAlive;
                if (e == null || e is EntityPlayer || e.IsDead()) continue;
                float dx = e.position.x - p.position.x, dz = e.position.z - p.position.z;
                if (dx * dx + dz * dz > NearMeters * NearMeters || !ScXnpc.IsSurvivorBody(e)) continue;
                string who = WhoOf(e);
                if (who == null) continue;
                ScMetRecord r;
                if (pk == null) { if (!mine.TryGetValue(who, out r)) continue; }
                else if (!ScRegistry.WorldState.Met.TryGetValue(KeyOf(pk, who), out r)) continue;
                Observe(r, now, realNow);
            }
            near.Clear();
        }

        /// <summary>Server: a remote player's records go to them once per session (their newest MaxSync).</summary>
        private static void Send(EntityPlayer p, string pk)
        {
            synced.Add(p.entityId);
            var list = new List<ScMetRecord>();
            foreach (ScMetRecord r in ScRegistry.WorldState.Met.Values) if (r.Player == pk) list.Add(r);
            if (list.Count == 0) return;
            list.Sort((a, b) => Math.Max(b.Seen, b.Talked).CompareTo(Math.Max(a.Seen, a.Talked)));
            if (list.Count > MaxSync) list.RemoveRange(MaxSync, list.Count - MaxSync);
            ClientInfo ci = ScNet.Cm != null && ScNet.Cm.Clients != null ? ScNet.Cm.Clients.ForEntityId(p.entityId) : null;
            if (ci == null) { synced.Remove(p.entityId); return; }
            ci.SendPackage(NetPackageManager.GetPackage<NetPackageScTalkContext>().SetupMet(list));
            sentRecords += list.Count;
        }

        /// <summary>Client (NetPackageScTalkContext kind 5): the server's records for this machine's player, merged into its own.</summary>
        internal static void OnMet(List<ScMetRecord> list)
        {
            if (list == null || ScCommunity.IsHost) return;
            foreach (ScMetRecord s in list)
            {
                if (s == null || string.IsNullOrEmpty(s.Who)) continue;
                ScMetRecord r;
                // the TG1 review's NIT: sc met forget / away / offer on the server reach this player's copy as they are
                if ((s.Sync & SyncForget) != 0) { mine.Remove(s.Who); gotRecords++; continue; }
                if (!mine.TryGetValue(s.Who, out r)) { mine[s.Who] = r = new ScMetRecord { Player = ScPlayers.LocalKey, Who = s.Who }; }
                if ((s.Sync & SyncReplace) != 0)
                {
                    r.Talked = s.Talked;
                    r.Seen = s.Seen;
                    r.Away = s.Away;
                    r.Offered = s.Offered;
                    r.LastNear = -1f;
                    gotRecords++;
                    continue;
                }
                r.Talked = Math.Max(r.Talked, s.Talked);
                if (s.Seen > r.Seen) { r.Seen = s.Seen; if (r.LastNear < 0f) r.Away = s.Away; }
                r.Offered |= s.Offered;
                gotRecords++;
            }
            if (ScConfig.Verbose) ScLog.Verbose("met: " + list.Count + " record(s) from the server, " + mine.Count + " kept here");
        }

        /// <summary>Server: the records of the gone, the forgotten and the over-many go.</summary>
        private static void Prune(World w, ulong now)
        {
            Dictionary<string, ScMetRecord> all = ScRegistry.WorldState.Met;
            if (all.Count == 0) return;
            stale.Clear();
            foreach (KeyValuePair<string, ScMetRecord> kv in all) if (Gone(w, kv.Value, now, true)) stale.Add(kv.Key);
            if (all.Count - stale.Count > MaxRecords)
            {
                // the TG1 review's NIT: the oldest go, never a survivor still courted somewhere
                var rest = new List<ScMetRecord>();
                foreach (KeyValuePair<string, ScMetRecord> kv in all) if (!stale.Contains(kv.Key) && !Courted(kv.Value)) rest.Add(kv.Value);
                rest.Sort((a, b) => Math.Max(a.Seen, a.Talked).CompareTo(Math.Max(b.Seen, b.Talked)));
                int over = all.Count - stale.Count - MaxRecords;
                for (int i = 0; i < rest.Count && i < over; i++) stale.Add(rest[i].Key);
            }
            foreach (string k in stale) all.Remove(k);
            pruned += stale.Count;
            if (stale.Count > 0) ScLog.Verbose("met: " + stale.Count + " record(s) forgotten, " + all.Count + " kept");
            stale.Clear();
        }

        /// <summary>
        /// Client: its own records, as far as it can tell - a dead body or a member now. Never by age (the TG1 review's S4: a
        /// client cannot tell a prospect the server keeps; the server ages its records and sends them again each session).
        /// </summary>
        private static void PruneMine(World w, ulong now)
        {
            stale.Clear();
            foreach (KeyValuePair<string, ScMetRecord> kv in mine) if (Gone(w, kv.Value, now, false)) stale.Add(kv.Key);
            foreach (string k in stale) mine.Remove(k);
            stale.Clear();
        }

        /// <summary>A record to forget: her body loaded and dead or a member now; a band gone or raiders (server); not seen for ForgetDays unless a prospect (server).</summary>
        private static bool Gone(World w, ScMetRecord r, ulong now, bool server)
        {
            if (r == null || string.IsNullOrEmpty(r.Who) || r.Who.Length < 2) return true;
            int id;
            if (!int.TryParse(r.Who.Substring(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out id)) return true;
            bool prospect = false;
            if (r.Who[0] == 'e')
            {
                // round SP1: never forces a body the game is still building (World.GetEntity would build it in this frame);
                // one still being built reads as not loaded, so the record is not gone
                EntityAlive e = ScNpc.Loaded(w, id) as EntityAlive;
                if (e != null && (e.IsDead() || (e.Buffs != null && e.Buffs.GetCustomVar(ScGates.MemberCvar) > 0f))) return true;
                if (server && ScRegistry.GetMember(id) != null) return true;
                prospect = server && ScRegistry.GetProspect(id) != null;
            }
            else if (r.Who[0] == 'b')
            {
                if (server)
                {
                    Band b = ScBands.ById(id);
                    if (b == null || b.IsRaiders) return true;
                }
            }
            else return true;
            if (!server) return false;                                    // the TG1 review's S4: a client never ages a record
            Clamp(r, now);
            ulong last = Math.Max(r.Seen, r.Talked);
            return !prospect && now > last && now - last > (ulong)ForgetDays * TicksPerDay;
        }

        /// <summary>Server: a wild survivor's record whose survivor is still a prospect of some community (never pruned for room).</summary>
        private static bool Courted(ScMetRecord r)
        {
            int id;
            return r != null && r.Who != null && r.Who.Length > 1 && r.Who[0] == 'e'
                   && int.TryParse(r.Who.Substring(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out id) && ScRegistry.GetProspect(id) != null;
        }

        // ------------------------------------------------------------------ the save ----

        /// <summary>ScRegistry's [world] met= lines, one per record: player:who:talked:seen:away:flags (the player %-escaped).</summary>
        internal static void WriteWorld(StringBuilder sb, ScWorldState ws)
        {
            if (sb == null || ws == null || ws.Met.Count == 0) return;
            foreach (ScMetRecord r in ws.Met.Values)
            {
                if (string.IsNullOrEmpty(r.Player) || string.IsNullOrEmpty(r.Who)) continue;
                sb.Append("met=").Append(ScInfluence.Esc(r.Player)).Append(':').Append(r.Who).Append(':')
                  .Append(r.Talked.ToString(CultureInfo.InvariantCulture)).Append(':').Append(r.Seen.ToString(CultureInfo.InvariantCulture)).Append(':')
                  .Append(r.Away.ToString(CultureInfo.InvariantCulture)).Append(':').Append(r.Offered ? '1' : '0').AppendLine();
            }
        }

        /// <summary>ScRegistry's [world] met= line read back (a line it cannot read is skipped).</summary>
        internal static void ParseWorld(ScWorldState ws, string val)
        {
            if (ws == null || string.IsNullOrEmpty(val)) return;
            string[] f = val.Split(':');
            if (f.Length < 6) return;
            ulong talked, seen, away;
            if (!ulong.TryParse(f[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out talked)
                || !ulong.TryParse(f[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out seen)
                || !ulong.TryParse(f[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out away)) return;
            string player = ScInfluence.Unesc(f[0]), who = f[1].Trim();
            if (string.IsNullOrEmpty(player) || who.Length < 2 || (who[0] != 'e' && who[0] != 'b')) return;
            var r = new ScMetRecord { Player = player, Who = who, Talked = talked, Seen = seen, Away = away, Offered = f[5].Trim() == "1" };
            ws.Met[r.Key] = r;
        }

        // ------------------------------------------------------------------ console ----

        private static string Who(EntityAlive npc)
        {
            return ScCommunity.DisplayName(npc) + " (" + npc.entityId + ")";
        }

        private static string Hours(ulong ticks)
        {
            return (ticks / (double)TicksPerHour).ToString("0.#", CultureInfo.InvariantCulture) + " h";
        }

        /// <summary>
        /// sc met [id|name] [forget | offer | away &lt;hours&gt;]: this machine's record of the sender and that survivor (the nearest
        /// within NearMeters with none named) - its state, its times and her gate; forget drops it, offer marks an offer made, away
        /// moves the last time together that many game hours back (a test aid).
        /// </summary>
        internal static string Console(EntityAlive npc, EntityPlayer player, string verb, string arg)
        {
            if (ScConfig.ScMetAwayHours <= 0f) return "off (ScMetAwayHours 0): strangers, prospects and trusted bands greet as before round TG1";
            if (player == null) return "no player to ask about";
            if (npc == null) return Line();
            string who = WhoOf(npc);
            if (!Answers(player)) return "this machine keeps no record for " + player.PlayerDisplayName;
            if (!Eligible(npc, player) || who == null) return Who(npc) + " is no one a record is kept about (a member, an enclave's person or no survivor)";
            ScMetRecord r = Find(player, who, verb == "offer" || verb == "away");
            ulong now = Now;
            switch (verb)
            {
                case "forget":
                    if (r == null) return Who(npc) + ": no record to forget";
                    if (ScCommunity.IsHost) ScRegistry.WorldState.Met.Remove(r.Key);
                    else mine.Remove(who);
                    return Who(npc) + ": forgotten - never met" + SendOne(player, new ScMetRecord { Player = r.Player, Who = who }, SyncForget);
                case "offer":
                    if (r == null) break;
                    r.Offered = true;
                    break;
                case "away":
                {
                    if (r == null) break;
                    float h;
                    if (!float.TryParse(arg ?? "", NumberStyles.Float, CultureInfo.InvariantCulture, out h) || h < 0f) return "sc met [id|name] away <hours>";
                    ulong back = (ulong)Math.Round(h * TicksPerHour);
                    ulong at = now > back ? now - back : 0UL;
                    r.Seen = at;
                    r.Talked = Math.Min(r.Talked, at);
                    r.Away = back;
                    r.LastNear = -1f;
                    break;
                }
            }
            if (r == null) return Who(npc) + " (" + who + "): never met - a talk starts the record";
            string sent = verb == "offer" || verb == "away" ? SendOne(player, r, SyncReplace) : "";
            float realNow = Time.unscaledTime;
            bool together = r.LastNear >= 0f && realNow - r.LastNear <= PresenceGapSeconds;
            return Who(npc) + " (" + who + "): " + Word(StateOf(r, now, realNow)) + " - last talk " + (r.Talked > 0UL ? Hours(now > r.Talked ? now - r.Talked : 0UL) + " ago" : "never")
                   + ", last seen " + Hours(now > r.Seen ? now - r.Seen : 0UL) + " ago" + (together ? ", together now after " + Hours(r.Away) + " apart" : "")
                   + (r.Offered ? ", an offer made" : ", no offer made") + "; back lines after " + ScConfig.ScMetAwayHours.ToString("0.#", CultureInfo.InvariantCulture) + " game hours apart"
                   + sent;
        }

        /// <summary>
        /// Server, sc met forget / offer / away for a remote player (the TG1 review's NIT): that record goes to his game's copy at
        /// once (kind 5, taken as it is or dropped), which decides his greetings and openers. "" for anyone else.
        /// </summary>
        private static string SendOne(EntityPlayer player, ScMetRecord r, byte sync)
        {
            if (!ScCommunity.IsHost || player == null || player is EntityPlayerLocal || r == null) return "";
            if (!ScNet.ClientMatches(player)) return " (not sent: " + player.PlayerDisplayName + "'s game has no SC of this version)";
            ClientInfo ci = ScNet.Cm != null && ScNet.Cm.Clients != null ? ScNet.Cm.Clients.ForEntityId(player.entityId) : null;
            if (ci == null) return " (not sent: " + player.PlayerDisplayName + " is not connected)";
            var copy = new ScMetRecord { Player = r.Player, Who = r.Who, Talked = r.Talked, Seen = r.Seen, Away = r.Away, Offered = r.Offered, Sync = sync };
            ci.SendPackage(NetPackageManager.GetPackage<NetPackageScTalkContext>().SetupMet(new List<ScMetRecord> { copy }));
            return "; sent to " + player.PlayerDisplayName + "'s game";
        }

        /// <summary>sc met: the counts.</summary>
        public static string Line()
        {
            int n = ScCommunity.IsHost && ScRegistry.Loaded ? ScRegistry.WorldState.Met.Count : mine.Count;
            return "met records (round TG1): " + n + (ScCommunity.IsHost ? " in the save" : " kept for you here") + "; this session: talks " + talksNoted + ", offers "
                   + offersNoted + ", seen near " + observed + ", sent to players " + sentRecords + ", from the server " + gotRecords + ", forgotten " + pruned
                   + "; away " + ScConfig.ScMetAwayHours.ToString("0.#", CultureInfo.InvariantCulture) + " game hours";
        }
    }
}
