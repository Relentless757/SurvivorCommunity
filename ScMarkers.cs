using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round MP4 (part K, multiplayer Stage 1): every SC map marker reaches every community player.
    /// - Each subsystem still draws its markers for this machine's own player exactly as before (AddMarker / RemoveMarker,
    ///   owner = the host's own EntityPlayerLocal). Single player and the listen host's own map are untouched; a dedicated
    ///   server registers nothing (those AddMarkers return for a player that is not this machine's own).
    /// - The server keeps one replicated set beside them. Once a second, while a remote client that said hello with SC's
    ///   protocol is online, each subsystem's CollectMarkers lists its markers as its AddMarker draws them (kind, key, nav
    ///   class, position, label), from the server's own state - so a dedicated server, which never draws one, has them too.
    ///   Position changes are published throttled per kind (Entry.MoveMin / MoveEvery: bands every 5 s once they walked
    ///   10 m, as the host's own band markers move).
    /// - A client gets the whole set at the server's first tick after its hello (NetPackageScMarkers, full), then deltas:
    ///   put (new, or a new class or label), move, drop. It registers each marker in its own NavObjectManager with its own
    ///   EntityPlayerLocal as the owner, so the IsOwner nav classes (Config/nav_objects.xml) show them unchanged.
    /// - Stage 1 (Shared mode): what the community knows goes to every community player. The one rule that depends on the
    ///   viewer keeps its form, per viewer: the watch posts' horde marker shows to a player within BaseAttackLeaveRange of the
    ///   home zone, as the host's own does.
    /// - Labels are composed on the server, in its language (an enclave's standing word, an outpost's yield).
    /// - While remote players are on, the listen host's own map follows the server's set for the kinds a remote player can
    ///   change (HostFollow): any player's outpost upgrade, repair, mode or staffing re-labels the host's marker too (MP3's
    ///   known gap; until now only the verbs that call ScOutposts.HostMarkersFollow did), and an enclave or infestation a
    ///   client's console revealed shows there.
    /// - Round MP6 (part N), several communities: one published set per community. The clients are grouped by their community
    ///   (ScPlayers.CommunityOf) and every CollectMarkers runs inside that community's scope (ScRegistry.Use), so each lists that
    ///   community's outposts, contacts, scouted sites, runners' calls and attacks, and the enclaves, infestations and bands it
    ///   knows (with its standing in the label and class). The package names the community; a client whose community changed
    ///   gets its new community's whole set. The listen host's own map follows its own community's set only (HostFollow, in
    ///   the host's community's scope; HostOwner for a subsystem's own AddMarker). With one community, exactly as before.
    /// Main thread only (the ticker, ProcessPackage).
    /// </summary>
    public static class ScMarkers
    {
        // the kinds (the first half of a marker's id; the second is the subsystem's own key)
        public const string KindEnclave = "enclave", KindContact = "contact", KindInfestation = "infest", KindBand = "band",
                            KindOutpost = "outpost", KindOutpostAttack = "opattack", KindScout = "scout", KindRunnerCall = "runner",
                            KindWatch = "watch", KindMilIntro = "mili";        // round MILi: the stranded soldier's distress call

        /// <summary>Vanilla's quest map object class (a runner's call for help, ScRunnerCall.MarkerClass): its recycled fields are cleared.</summary>
        private const string QuestClass = "quest";
        /// <summary>Client: every this many real seconds the registered markers are checked against the server's set (one removed by someone else comes back).</summary>
        private const float HealSeconds = 10f;

        /// <summary>One marker of the replicated set. Server: never changed once published (a change publishes a new one).</summary>
        public sealed class Entry
        {
            public readonly string Kind, Key, Id, Cls, Label;
            public readonly Vector3 Pos;
            /// <summary>Server: a move shorter than this (meters) is not published, nor one sooner than MoveEvery real seconds after the last.</summary>
            public float MoveMin = 0.5f, MoveEvery;
            /// <summary>Server: shown only to a viewer within BaseAttackLeaveRange of the home zone (the watch posts' horde marker).</summary>
            public bool NearBase;
            internal float Published;

            public Entry(string kind, string key, string cls, Vector3 pos, string label)
            {
                Kind = kind ?? "";
                Key = key ?? "";
                Id = Kind + ":" + Key;
                Cls = cls ?? "";
                Pos = pos;
                Label = label ?? "";
            }

            public Entry(string kind, int key, string cls, Vector3 pos, string label)
                : this(kind, key.ToString(CultureInfo.InvariantCulture), cls, pos, label) { }
        }

        /// <summary>One change on the wire (NetPackageScMarkers).</summary>
        public struct Op
        {
            public const byte Put = 0, Move = 1, Drop = 2;
            public byte Code;
            public string Kind, Key, Cls, Label;
            public Vector3 Pos;

            public static Op PutOf(Entry e) { return new Op { Code = Put, Kind = e.Kind, Key = e.Key, Cls = e.Cls, Label = e.Label, Pos = e.Pos }; }
            public static Op MoveOf(Entry e) { return new Op { Code = Move, Kind = e.Kind, Key = e.Key, Cls = "", Label = "", Pos = e.Pos }; }
            public static Op DropOf(Entry e) { return new Op { Code = Drop, Kind = e.Kind, Key = e.Key, Cls = "", Label = "", Pos = Vector3.zero }; }
        }

        // ------------------------------------------------------------------ the server ----

        /// <summary>
        /// Round MP6 (part N): one community's published set - the markers as last published (id -> entry), whether it was built
        /// since its first client came (a first Publish is no change for HostFollow), and the kinds that changed in its last
        /// Publish. One per community with a client online.
        /// </summary>
        private sealed class MarkerSet
        {
            public readonly Dictionary<string, Entry> Published = new Dictionary<string, Entry>();
            /// <summary>The kinds whose markers came, went or changed class or label in the last Publish (moves are not changes here).</summary>
            public readonly HashSet<string> ChangedKinds = new HashSet<string>();
            public bool Built;
        }

        /// <summary>Round MP6 (part N): each community's published set, by community id.</summary>
        private static readonly Dictionary<int, MarkerSet> sets = new Dictionary<int, MarkerSet>();
        /// <summary>Per remote client (its connection, so a new connection under a reused entity id starts over): what it was sent.</summary>
        private static readonly Dictionary<ClientInfo, Dictionary<string, Entry>> sent = new Dictionary<ClientInfo, Dictionary<string, Entry>>();
        /// <summary>Round MP6 (part N): the community each client's sent markers are of (another now: it gets its new community's whole set).</summary>
        private static readonly Dictionary<ClientInfo, int> sentCommunity = new Dictionary<ClientInfo, int>();
        private static readonly List<Entry> fresh = new List<Entry>();
        private static readonly List<ClientInfo> targets = new List<ClientInfo>();
        /// <summary>Round MP6 (part N): the tick's clients by community, lowest id first (reused).</summary>
        private static readonly SortedDictionary<int, List<ClientInfo>> groups = new SortedDictionary<int, List<ClientInfo>>();
        private static readonly List<int> goneSets = new List<int>();
        private static readonly HashSet<string> seen = new HashSet<string>();
        private static readonly List<string> gone = new List<string>();
        private static readonly List<ClientInfo> leftClients = new List<ClientInfo>();
        private static readonly List<Op> ops = new List<Op>();
        private static readonly List<Entry> commitPut = new List<Entry>();
        private static readonly List<string> commitDrop = new List<string>();
        private static World serverWorld;
        private static float nextHostFollow;
        /// <summary>The kinds the listen host's own map is to be drawn again for (HostFollow): its own community's set's.</summary>
        private static readonly HashSet<string> followDue = new HashSet<string>();
        /// <summary>The listen host's own markers of a kind that Follows are drawn again at most this often (real seconds).</summary>
        private const float HostFollowSeconds = 3f;

        /// <summary>
        /// Server, ScTicker (once a second, registry loaded): the set collected and published, and each matching remote
        /// client sent what changed for it (the whole set at its first tick). Nothing is built or sent with no such client:
        /// single player and a host alone do no work here.
        /// Round MP6 (part N): per community - the clients grouped by their community, each community's set collected, published
        /// and sent inside its scope. The listen host's map follows its own community's set. With one community, the old tick.
        /// </summary>
        public static void ServerTick()
        {
            try
            {
                if (!ScCommunity.IsHost || !ScRegistry.Loaded) return;
                World w = ScCommunity.World;
                if (w == null) return;
                Targets(targets);
                if (targets.Count == 0 || w != serverWorld)
                {
                    // a client joining later gets the whole set then
                    sets.Clear();
                    sent.Clear();
                    sentCommunity.Clear();
                    followDue.Clear();
                    serverWorld = w;
                    if (targets.Count == 0) return;
                }
                float now = Time.unscaledTime;
                // clients gone since (a disconnect, a rejoin under a new connection)
                leftClients.Clear();
                foreach (ClientInfo ci in sent.Keys) if (!targets.Contains(ci)) leftClients.Add(ci);
                for (int i = 0; i < leftClients.Count; i++) { sent.Remove(leftClients[i]); sentCommunity.Remove(leftClients[i]); }
                leftClients.Clear();
                Group(targets);
                int hostCid = HostCommunity();
                foreach (KeyValuePair<int, List<ClientInfo>> g in groups)
                {
                    try
                    {
                        using (ScRegistry.Use(g.Key)) TickCommunity(g.Key, g.Value, now, g.Key == hostCid);
                    }
                    catch (Exception e) { ScLog.Once("markers-tick-community", e); }     // one community's fault never stops the others'
                }
                // a community with no client online any more: its set goes (a client of it later gets the whole set then)
                goneSets.Clear();
                foreach (int cid in sets.Keys) if (!groups.ContainsKey(cid)) goneSets.Add(cid);
                for (int i = 0; i < goneSets.Count; i++) sets.Remove(goneSets[i]);
                goneSets.Clear();
                if (followDue.Count > 0 && now >= nextHostFollow)
                {
                    // at most every HostFollowSeconds: a scavenge outpost's yield follows the stock, which can move often
                    nextHostFollow = now + HostFollowSeconds;
                    HostFollow();
                }
            }
            catch (Exception e)
            {
                ScLog.Once("markers-tick", e);
            }
        }

        /// <summary>
        /// Round MP6 (part N): one community's set, inside its scope (the caller's Use) - the old tick's body: collected,
        /// published, and each of its clients sent what changed for it. host: the listen host's own player is in this community,
        /// so the kinds that Follows that changed are drawn again on the host's map (HostFollow).
        /// </summary>
        private static void TickCommunity(int cid, List<ClientInfo> clients, float now, bool host)
        {
            MarkerSet set;
            if (!sets.TryGetValue(cid, out set)) sets[cid] = set = new MarkerSet();
            Collect(fresh, set);
            bool first = !set.Built;
            set.Built = true;
            Publish(set, fresh, now);
            fresh.Clear();
            for (int i = 0; i < clients.Count; i++)
            {
                try { SendTo(clients[i], cid, set); }
                catch (Exception e) { ScLog.Once("markers-send", e); }      // one client's fault never stops the others
            }
            if (!first && host) foreach (string k in set.ChangedKinds) if (Follows(k)) followDue.Add(k);
            set.ChangedKinds.Clear();
        }

        /// <summary>Round MP6 (part N): the targets into groups by community (the server's membership map, from each client's platform id).</summary>
        private static void Group(List<ClientInfo> list)
        {
            foreach (List<ClientInfo> l in groups.Values) l.Clear();
            for (int i = 0; i < list.Count; i++)
            {
                int cid = ScPlayers.CommunityOf(list[i]);
                List<ClientInfo> l;
                if (!groups.TryGetValue(cid, out l)) groups[cid] = l = new List<ClientInfo>();
                l.Add(list[i]);
            }
            goneSets.Clear();
            foreach (KeyValuePair<int, List<ClientInfo>> g in groups) if (g.Value.Count == 0) goneSets.Add(g.Key);
            for (int i = 0; i < goneSets.Count; i++) groups.Remove(goneSets[i]);
            goneSets.Clear();
        }

        /// <summary>Round MP6 (part N): the listen host's own player's community, or -1 (a dedicated server, or no player yet).</summary>
        private static int HostCommunity()
        {
            EntityPlayerLocal host = ScCommunity.LocalPlayer;
            int c;
            return host != null && ScPlayers.TryCommunityOf(host, out c) ? c : -1;
        }

        /// <summary>
        /// Round MP6 (part N), server: the owner for a subsystem's own map marker (AddMarker) - the host's own player when they
        /// belong to the community in scope, else null (a dedicated server; a listen host whose player is in another community -
        /// their map shows their own community's markers only). With one community: ScCommunity.LocalPlayer, as before.
        /// </summary>
        public static EntityPlayerLocal HostOwner()
        {
            EntityPlayerLocal host = ScCommunity.LocalPlayer;
            return host != null && ScPlayers.InCommunity(host) ? host : null;
        }

        /// <summary>The remote clients that said hello with SC's protocol (never the host's own player: it has no ClientInfo).</summary>
        private static void Targets(List<ClientInfo> into)
        {
            into.Clear();
            ConnectionManager cm = ScNet.Cm;
            if (cm == null || cm.Clients == null) return;
            foreach (ClientInfo ci in cm.Clients.List)
                if (ci != null && ci.entityId != -1 && ScNet.ClientMatches(ci.entityId)) into.Add(ci);
        }

        /// <summary>
        /// Every subsystem's markers, each in its own try: one that throws keeps its kind's last published markers (no flicker).
        /// Round MP6 (part N): in the scope of the set's community (the caller's Use) - each collector reads that community's
        /// records, and the world's enclaves, infestations and bands as it knows them.
        /// </summary>
        private static void Collect(List<Entry> into, MarkerSet set)
        {
            into.Clear();
            Each(into, set, KindEnclave, ScEnclaves.CollectMarkers);
            Each(into, set, KindContact, ScRadio.CollectMarkers);
            Each(into, set, KindInfestation, ScInfestations.CollectMarkers);
            Each(into, set, KindBand, ScBands.CollectMarkers);
            Each(into, set, KindOutpost, ScOutposts.CollectMarkers);
            Each(into, set, KindOutpostAttack, ScOutpostRisk.CollectMarkers);
            Each(into, set, KindScout, ScScouting.CollectMarkers);
            Each(into, set, KindRunnerCall, ScRunnerCall.CollectMarkers);
            Each(into, set, KindWatch, ScWatch.CollectMarkers);
            Each(into, set, KindMilIntro, ScMilIntro.CollectMarkers);       // round MILi
        }

        private static void Each(List<Entry> into, MarkerSet set, string kind, Action<List<Entry>> collect)
        {
            int start = into.Count;
            try
            {
                collect(into);
            }
            catch (Exception e)
            {
                into.RemoveRange(start, into.Count - start);
                foreach (Entry old in set.Published.Values) if (old.Kind == kind) into.Add(old);
                ScLog.Once("markers-collect-" + kind, e);
            }
        }

        /// <summary>
        /// The collected list into the published set: a new marker, or a new class or label, at once; a move once it is at least
        /// MoveMin from the published spot and MoveEvery seconds after it was published; a marker no longer listed goes. The
        /// kinds that saw anything but a move go into changedKinds (the listen host's map follows some).
        /// Round MP6 (part N): into the given community's set (its Published and ChangedKinds).
        /// </summary>
        private static void Publish(MarkerSet set, List<Entry> list, float now)
        {
            Dictionary<string, Entry> published = set.Published;
            HashSet<string> changedKinds = set.ChangedKinds;
            changedKinds.Clear();
            seen.Clear();
            for (int i = 0; i < list.Count; i++)
            {
                Entry e = list[i];
                if (!seen.Add(e.Id)) continue;            // a key listed twice: the first wins
                Entry old;
                if (published.TryGetValue(e.Id, out old))
                {
                    if (ReferenceEquals(old, e)) continue;     // a kind kept as it was (its collector threw)
                    if (old.Cls == e.Cls && old.Label == e.Label && old.NearBase == e.NearBase)
                    {
                        float d = Vector3.Distance(old.Pos, e.Pos);
                        if (d < 0.01f || d < e.MoveMin || now - old.Published < e.MoveEvery) continue;
                    }
                    else changedKinds.Add(e.Kind);
                }
                else changedKinds.Add(e.Kind);
                e.Published = now;
                published[e.Id] = e;
            }
            gone.Clear();
            foreach (KeyValuePair<string, Entry> kv in published) if (!seen.Contains(kv.Key)) gone.Add(kv.Key);
            for (int i = 0; i < gone.Count; i++)
            {
                changedKinds.Add(published[gone[i]].Kind);
                published.Remove(gone[i]);
            }
            gone.Clear();
            seen.Clear();
        }

        /// <summary>
        /// One client: the published markers it may see that it was not sent as they are now (put, or move when only the
        /// position changed), and the ones it was sent that it may no longer see (drop). The whole set the first time. Its
        /// record changes only once the package went out.
        /// Round MP6 (part N): the set of the client's community (cid; the caller's scope is that community's, so the home zone of
        /// a NearBase marker is its own). A client last sent another community's markers gets this one's whole set: the full
        /// package makes it forget the others.
        /// </summary>
        private static void SendTo(ClientInfo ci, int cid, MarkerSet set)
        {
            EntityPlayer viewer = ScPlayers.ByEntity(ci.entityId);
            if (viewer == null) return;                   // not spawned yet: the whole set once it is
            Dictionary<string, Entry> published = set.Published;
            Dictionary<string, Entry> had;
            int hadCid;
            if (sentCommunity.TryGetValue(ci, out hadCid) && hadCid != cid) sent.Remove(ci);    // round MP6 (part N): a community change
            bool full = !sent.TryGetValue(ci, out had);
            bool member = ScPlayers.InCommunity(viewer, cid);
            int nearState = -1;                           // -1 not worked out yet, 0 away, 1 near the home zone
            ops.Clear();
            commitPut.Clear();
            commitDrop.Clear();
            if (member)
            {
                foreach (KeyValuePair<string, Entry> kv in published)
                {
                    Entry e = kv.Value;
                    if (e.NearBase && !Near(viewer, ref nearState)) continue;
                    Entry was = null;
                    if (had != null && had.TryGetValue(kv.Key, out was) && ReferenceEquals(was, e)) continue;
                    ops.Add(was != null && was.Cls == e.Cls && was.Label == e.Label ? Op.MoveOf(e) : Op.PutOf(e));
                    commitPut.Add(e);
                }
            }
            if (had != null)
            {
                foreach (KeyValuePair<string, Entry> kv in had)
                {
                    Entry e;
                    bool visible = member && published.TryGetValue(kv.Key, out e) && (!e.NearBase || Near(viewer, ref nearState));
                    if (visible) continue;
                    ops.Add(Op.DropOf(kv.Value));
                    commitDrop.Add(kv.Key);
                }
            }
            if (!full && ops.Count == 0) return;
            // round MP6 (part N): the community the set is of - the server's truth (the client keeps one community's set)
            NetPackageScMarkers pkg = NetPackageManager.GetPackage<NetPackageScMarkers>().Setup(cid, full, ops);
            ops.Clear();
            if (!ScNet.ToPlayer(viewer, () => pkg, null)) return;    // gone between the list and now: nothing recorded
            sentCommunity[ci] = cid;
            if (had == null) { had = new Dictionary<string, Entry>(); sent[ci] = had; }
            for (int i = 0; i < commitDrop.Count; i++) had.Remove(commitDrop[i]);
            for (int i = 0; i < commitPut.Count; i++) had[commitPut[i].Id] = commitPut[i];
            commitPut.Clear();
            commitDrop.Clear();
            if (full) ScLog.Verbose("markers: the whole set (" + had.Count + ") to " + ci.playerName);
        }

        /// <summary>The viewer is within BaseAttackLeaveRange of the home zone (the host's own rule for the watch posts' horde marker), worked out once per send.</summary>
        private static bool Near(EntityPlayer viewer, ref int state)
        {
            if (state < 0) state = ScBaseAttack.OutsideZone(viewer.position) <= ScConfig.BaseAttackLeaveRange ? 1 : 0;
            return state == 1;
        }

        /// <summary>
        /// The kinds a remote player can change today whose host-side markers have a RefreshMarkers: outposts (the MP2 ops:
        /// establish, upgrade, repair, mode, staffing, disband) and enclaves and infestations (a client's sc enclave|infest
        /// reveal|hide). The rest change only from the server's own ticks, which draw the host's markers themselves.
        /// </summary>
        private static bool Follows(string kind)
        {
            return kind == KindOutpost || kind == KindEnclave || kind == KindInfestation;
        }

        /// <summary>
        /// MP3's known gap, made general: a marker of a kind that Follows changed in the server's set (an outpost's yield after
        /// anyone's upgrade, repair, mode or staffing; one established or gone; an enclave or infestation a client revealed) -
        /// the listen host's own map is drawn again from the records, as the host's own verbs do (RefreshMarkers). Only while
        /// remote clients are on (ServerTick builds nothing otherwise): single player and a host alone are untouched.
        /// Round MP6 (part N): the host's own community's set only (ServerTick), drawn in its scope - its outposts, and the
        /// enclaves and infestations as it knows them.
        /// </summary>
        private static void HostFollow()
        {
            try
            {
                EntityPlayerLocal host = ScCommunity.LocalPlayer;
                if (host == null) { followDue.Clear(); return; }      // a dedicated server has no map of its own
                using (ScRegistry.Use(host))                            // round MP6 (part N): the host's community
                {
                    if (followDue.Contains(KindOutpost)) ScOutposts.RefreshMarkers(host);
                    if (followDue.Contains(KindEnclave)) ScEnclaves.RefreshMarkers(host);
                    if (followDue.Contains(KindInfestation)) ScInfestations.RefreshMarkers(host);
                }
            }
            catch (Exception e)
            {
                ScLog.Once("markers-host-follow", e);
            }
            followDue.Clear();
        }

        // ------------------------------------------------------------------ the client ----

        /// <summary>Client: what this machine registered for one marker of the server's set.</summary>
        private sealed class Shown
        {
            public NavObject Obj;
            public EntityPlayerLocal Owner;
            public string Cls, Label;
            public Vector3 Pos, Offset;
        }

        /// <summary>Client: the server's set as received (id -> entry).</summary>
        private static readonly Dictionary<string, Entry> wanted = new Dictionary<string, Entry>();
        /// <summary>Round MP6 (part N), client: the community the set held is of (the last whole set's); -1 before the first.</summary>
        private static int wantedCommunity = -1;
        /// <summary>Client: the markers registered for it (id -> map object).</summary>
        private static readonly Dictionary<string, Shown> shown = new Dictionary<string, Shown>();
        private static readonly List<string> drops = new List<string>();
        private static World clientWorld;
        private static bool clientDirty, clientTold;
        private static float nextHeal;

        /// <summary>Client: the number of markers the server listed and the number registered here (the log).</summary>
        public static int ClientWanted { get { return wanted.Count; } }
        public static int ClientShown { get { return shown.Count; } }

        /// <summary>
        /// Client (NetPackageScMarkers.ProcessPackage, main thread): the server's set (full) or its changes, then this machine's
        /// map objects squared with it. Never on a server or in single player.
        /// Round MP6 (part N): community is the server's word - a whole set is of this client's community and replaces any other;
        /// changes to another community's set than the one held (sent before a community change) are dropped.
        /// </summary>
        internal static void Receive(int community, bool full, Op[] list)
        {
            try
            {
                if (!ScNet.IsClient) return;          // a server draws its own (its subsystems' AddMarker): a package never lands there
                if (ScCommunity.World == null) return;     // a late package after the world closed
                ClientWorld();
                if (!full && community != wantedCommunity) return;    // round MP6 (part N): changes to a set this client no longer holds
                if (full) { wanted.Clear(); wantedCommunity = community; }
                int puts = 0, moves = 0, dropped = 0;
                if (list != null)
                {
                    for (int i = 0; i < list.Length; i++)
                    {
                        Op op = list[i];
                        string id = (op.Kind ?? "") + ":" + (op.Key ?? "");
                        Entry was;
                        switch (op.Code)
                        {
                            case Op.Put:
                                wanted[id] = new Entry(op.Kind, op.Key, op.Cls, op.Pos, op.Label);
                                puts++;
                                break;
                            case Op.Move:
                                if (wanted.TryGetValue(id, out was)) { wanted[id] = new Entry(was.Kind, was.Key, was.Cls, op.Pos, was.Label); moves++; }
                                break;
                            case Op.Drop:
                                if (wanted.Remove(id)) dropped++;
                                break;
                        }
                    }
                }
                clientDirty = true;
                Sync();
                if (full && !clientTold)
                {
                    clientTold = true;
                    ScLog.Out("map markers from the server: " + wanted.Count + " (" + KindCounts() + "), " + shown.Count + " on this map");
                }
                else if (full || puts > 0 || dropped > 0)     // moves alone (a band walking) are not logged
                    ScLog.Verbose("map markers from the server: " + (full ? "the whole set, " : "") + puts + " put, " + moves + " moved, " + dropped
                                  + " dropped - " + wanted.Count + " listed, " + shown.Count + " on this map");
            }
            catch (Exception e)
            {
                ScLog.Once("markers-receive", e);
            }
        }

        /// <summary>
        /// Client, ScTicker (once a second, before its server-only part): the map squared with the server's set when a package
        /// could not be applied yet (no local player), and every HealSeconds (a marker removed by someone else comes back).
        /// </summary>
        public static void ClientTick()
        {
            try
            {
                if (!ScNet.IsClient) return;
                ClientWorld();
                if (wanted.Count == 0 && shown.Count == 0) return;
                if (!clientDirty && Time.unscaledTime < nextHeal) return;
                Sync();
            }
            catch (Exception e)
            {
                ScLog.Once("markers-client-tick", e);
            }
        }

        /// <summary>Client: a new world (a new session) forgets the old set; the server sends the whole new one after the hello.</summary>
        private static void ClientWorld()
        {
            World w = ScCommunity.World;
            if (w == clientWorld) return;
            clientWorld = w;
            if (NavObjectManager.HasInstance) foreach (Shown s in shown.Values) Unshow(NavObjectManager.Instance, s);
            wanted.Clear();
            wantedCommunity = -1;                 // round MP6 (part N)
            shown.Clear();
            clientDirty = false;
            clientTold = false;
            nextHeal = 0f;
        }

        /// <summary>Client: this machine's map objects squared with the server's set (registered, moved, re-labeled, removed).</summary>
        private static void Sync()
        {
            World w = ScCommunity.World;
            EntityPlayerLocal me = w != null ? w.GetPrimaryPlayer() : null;
            if (me == null) return;                       // stays dirty: the next tick tries again
            NavObjectManager nav = NavObjectManager.Instance;
            drops.Clear();
            foreach (KeyValuePair<string, Shown> kv in shown) if (!wanted.ContainsKey(kv.Key)) drops.Add(kv.Key);
            for (int i = 0; i < drops.Count; i++)
            {
                Unshow(nav, shown[drops[i]]);
                shown.Remove(drops[i]);
            }
            drops.Clear();
            foreach (KeyValuePair<string, Entry> kv in wanted)
            {
                Entry e = kv.Value;
                Shown s;
                if (shown.TryGetValue(kv.Key, out s))
                {
                    if (s.Owner == me && s.Cls == e.Cls && s.Label == e.Label && Ours(nav, s))
                    {
                        if ((s.Pos - e.Pos).sqrMagnitude > 0.0001f)
                        {
                            s.Obj.TrackedPosition = e.Pos + s.Offset;
                            s.Pos = e.Pos;
                        }
                        continue;
                    }
                    Unshow(nav, s);
                    shown.Remove(kv.Key);
                }
                s = Show(nav, me, e);
                if (s != null) shown[kv.Key] = s;
            }
            clientDirty = false;
            nextHeal = Time.unscaledTime + HealSeconds;
        }

        /// <summary>
        /// Client: the marker registered as the subsystems register theirs (by position, owner = this machine's player, the label
        /// as its name). RegisterNavObject hands back an existing object of the same class and owner at the same spot: one held
        /// by a quest or another of these markers is never taken over - the marker goes 1 cm aside (ScRunnerCall's rule).
        /// </summary>
        private static Shown Show(NavObjectManager nav, EntityPlayerLocal me, Entry e)
        {
            try
            {
                if (nav == null || NavObjectClass.GetNavObjectClass(e.Cls) == null) return null;      // a class this game lacks
                Vector3 off = Vector3.zero;
                NavObject obj = nav.RegisterNavObject(e.Cls, e.Pos, "", false, -1, me);
                if (obj != null && HeldElsewhere(obj, me))
                {
                    off = new Vector3(0.01f, 0f, 0f);
                    obj = nav.RegisterNavObject(e.Cls, e.Pos + off, "", false, -1, me);
                    if (obj != null && HeldElsewhere(obj, me)) obj = null;
                }
                if (obj == null) return null;
                if (e.Cls == QuestClass)
                {
                    // the fields Quest.HandleMapObject fills, plus the ones NavObject.Reset leaves on a recycled object (ScRunnerCall.AddMarker)
                    obj.ExtraData = -1f;
                    obj.hiddenOnMap = false;
                    obj.HiddenDisplayName = null;
                    obj.UseOverrideFontColor = false;
                }
                obj.name = e.Label;
                obj.IsActive = true;
                return new Shown { Obj = obj, Owner = me, Cls = e.Cls, Label = e.Label, Pos = e.Pos, Offset = off };
            }
            catch (Exception ex)
            {
                ScLog.Once("markers-show", ex);
                return null;
            }
        }

        /// <summary>The object is a quest's own (the local journal) or another marker of the set: never ours to take over.</summary>
        private static bool HeldElsewhere(NavObject obj, EntityPlayerLocal me)
        {
            foreach (Shown s in shown.Values) if (s.Obj == obj) return true;
            QuestJournal j = me != null ? me.QuestJournal : null;
            if (j == null || j.quests == null) return false;
            for (int i = 0; i < j.quests.Count; i++) if (j.quests[i] != null && j.quests[i].NavObject == obj) return true;
            return false;
        }

        /// <summary>Still the object this registered: in the manager, the same class, owner and name (the manager pools and reuses removed ones).</summary>
        private static bool Ours(NavObjectManager nav, Shown s)
        {
            NavObject o = s != null ? s.Obj : null;
            return o != null && nav != null && nav.NavObjectList.Contains(o) && o.OwnerEntity == s.Owner && o.NavObjectClass != null
                   && o.NavObjectClass.NavObjectClassName == s.Cls && o.name == s.Label;
        }

        private static void Unshow(NavObjectManager nav, Shown s)
        {
            try
            {
                if (Ours(nav, s)) nav.UnRegisterNavObject(s.Obj);
            }
            catch (Exception e)
            {
                ScLog.Once("markers-unshow", e);
            }
            if (s != null) s.Obj = null;
        }

        /// <summary>"3 enclave, 1 band" for the log.</summary>
        private static string KindCounts()
        {
            var n = new SortedDictionary<string, int>(StringComparer.Ordinal);
            foreach (Entry e in wanted.Values)
            {
                int c;
                n.TryGetValue(e.Kind, out c);
                n[e.Kind] = c + 1;
            }
            var parts = new List<string>();
            foreach (KeyValuePair<string, int> kv in n) parts.Add(kv.Value.ToString(CultureInfo.InvariantCulture) + " " + kv.Key);
            return parts.Count > 0 ? string.Join(", ", parts.ToArray()) : "none";
        }
    }

#if SC_V34
    /// <summary>
    /// Round nc4 (the user's decision Q7): 0-XNPCCore 3.4.07's hire arrows on SC's people.
    ///  - Its own rule (SdcsHireMarker.Frame, every body's Update on each machine) shows the pale-blue arrow with the name for any
    ///    body whose Leader or Owner is the local player and whose order is not Follow (1) or Loot (7). A resident in a work
    ///    shift or a talk hold has Owner = you and her Guard order (9), so she got one for the length of the shift or talk and
    ///    lost it after. Patch_NoResidentArrow keeps it off a member who is not following (sc_member, no sc_following) and an
    ///    outpost stand-in: 0-XNPCCore's Remove for her, its frame skipped. Followers and hires keep 0-XNPCCore's rule.
    ///  - A member on a physical supply or mining run, or walking to an outpost (ScRunners.IsPhysical), whose body is loaded here
    ///    gets the same arrow from SC (Frame: X7's Update postfix): no leader, so 0-XNPCCore never shows one. SC registers its own
    ///    nav object of 0-XNPCCore's class with the runner's id and position (refreshed every 0.25 s), for the local player of the
    ///    runner's community, and unregisters exactly that object (by class and id, never all of the body's) when the run ends,
    ///    the body unloads or dies. Without 0-XNPCCore's class (before 3.4.07) the game registers nothing.
    /// RunnerMapArrows switches the runners' arrows off; 0-XNPCCore's are always kept off residents (round FV1 gives them SC's own
    /// arrow, ScResidentArrows below, of SC's own classes).
    /// Round FV1: Wants and Patch_NoResidentArrow read the registry or a client's copy (Ready; it was Loaded, the server's alone,
    /// so no multiplayer client ever saw a runner arrow), and Tick sweeps once a second from ScTicker as well.
    /// </summary>
    public static class ScHireArrows
    {
        public const string NavClass = "sdcs_hire_marker";
        private const float FrameSeconds = 0.25f, SweepSeconds = 1f;

        private static readonly HashSet<int> shown = new HashSet<int>();
        private static readonly Dictionary<int, float> nextAt = new Dictionary<int, float>();
        private static float nextSweep;
        private static int placed, removed, residentsHidden;
        /// <summary>The nc4 review (m3): 0 not looked yet, 1 0-XNPCCore's nav class is there, -1 it is not (before 3.4.07: no runner arrows).</summary>
        private static int navClassState;
        /// <summary>The nc4 review: the residents whose 0-XNPCCore arrow is kept off now, and when its Remove is called again.</summary>
        private static readonly Dictionary<int, float> hiddenUntil = new Dictionary<int, float>();
        private const float HiddenRemoveSeconds = 2f;

        public static void Reset()
        {
            shown.Clear();
            nextAt.Clear();
            nextSweep = 0f;
            placed = removed = residentsHidden = 0;
            navClassState = 0;
            hiddenUntil.Clear();
        }

        /// <summary>
        /// The nc4 review (m3): is 0-XNPCCore's nav class (sdcs_hire_marker, 3.4.07) loaded? Looked up once a world: without it
        /// (an older 0-XNPCCore) the game cannot register the arrow and would throw on every try - runner arrows are off, said once.
        /// </summary>
        private static bool NavClassReady()
        {
            if (navClassState != 0) return navClassState > 0;
            navClassState = NavObjectClass.GetNavObjectClass(NavClass) != null ? 1 : -1;
            if (navClassState < 0)
                ScLog.Out("hire arrows (round nc4): 0-XNPCCore's nav class " + NavClass + " is not loaded (0-XNPCCore before 3.4.07?) - no map arrows for runners");
            return navClassState > 0;
        }

        /// <summary>sc xnpc: the counters.</summary>
        public static string Report()
        {
            return "hire arrows (round nc4): " + (navClassState < 0 ? "runners' OFF (0-XNPCCore's nav class missing)" : "runners shown now " + shown.Count)
                   + ", placed " + placed + ", removed " + removed + "; residents' kept off " + residentsHidden + " time(s), " + hiddenUntil.Count + " now";
        }

        /// <summary>
        /// A member of the local player's community on the runner legs, alive, here (the registry or its client copy).
        /// Round FV1 (the bug fix): Ready, not Loaded. Loaded is the server's alone, so a multiplayer client never showed a runner
        /// arrow. A client's copy (ScMirror, BuildText(true)) carries what IsPhysical reads: status=OnRun with leg= on a run, and
        /// for a journey to or from an outpost transit= (the leg) with postsnap= (the stub "-": a snapshot is there), which
        /// ScRegistry.Commit turns back into Transit - so it answers there as on the server.
        /// </summary>
        private static bool Wants(EntityAlive e, EntityPlayerLocal me)
        {
            if (!ScConfig.RunnerMapArrows || e == null || me == null || e.IsDead() || !ScRegistry.Ready) return false;
            Member m = ScRegistry.GetMember(e.entityId);
            return m != null && ScRunners.IsPhysical(m) && !ScGates.IsForeignMember(e, me);
        }

        /// <summary>X7's Update postfix, each SC body on this machine: the runner's arrow placed, moved or taken off (every 0.25 s).</summary>
        public static void Frame(EntityAlive e)
        {
            try
            {
                if (e == null || GameManager.IsDedicatedServer) return;
                float now = Time.time;
                int id = e.entityId;
                float at;
                if (nextAt.TryGetValue(id, out at) && now < at) return;
                if (nextAt.Count > 512) nextAt.Clear();
                nextAt[id] = now + FrameSeconds;
                World w = ScCommunity.World;
                if (w == null || !NavObjectManager.HasInstance) return;       // the FV1 review (N2): never the lazy Instance without a world
                NavObjectManager nav = NavObjectManager.Instance;
                EntityPlayerLocal me = w.GetPrimaryPlayer();
                if (me == null) return;
                if (Wants(e, me) && NavClassReady())
                {
                    NavObject obj = nav.RegisterNavObject(NavClass, e.position, "", false, id);
                    if (obj != null)
                    {
                        obj.TrackedPosition = e.position;
                        // the FV1 review (N1): a pooled nav object keeps hiddenOnMap (a waypoint's; NavObject.Reset leaves it)
                        if (obj.hiddenOnMap) obj.hiddenOnMap = false;
                        string name = ScCommunity.DisplayName(e);
                        if (obj.name != name) obj.name = name;
                        if (shown.Add(id))
                        {
                            placed++;
                            // round FV1: the client fix's proof in this machine's own log, once a world
                            ScLog.OnceOut("hire-arrows-first", "hire arrows (round FV1): the first runner arrow here - " + name + " (" + id + "), from "
                                          + (ScRegistry.Loaded ? "the registry" : "this client's copy of the registry"));
                        }
                    }
                }
                else if (shown.Contains(id)) Unplace(id, nav);
                if (now >= nextSweep) Sweep(now, nav, w, me);
            }
            catch (Exception ex)
            {
                ScLog.Once("hire-arrows", ex);
            }
        }

        /// <summary>
        /// Round FV1: ScTicker, once a second on every machine - the sweep without a body's Update. Frame only runs from a loaded SC
        /// body, so a runner who was the last one loaded here kept her arrow where she unloaded until another SC body updated.
        /// </summary>
        public static void Tick()
        {
            try
            {
                if (GameManager.IsDedicatedServer || shown.Count == 0) return;
                World w = ScCommunity.World;
                // the FV1 review (N2): no world (or its manager gone - NavObjectManager.Cleanup dropped the objects): forget them
                // without touching the lazily creating Instance
                if (w == null || !NavObjectManager.HasInstance) { shown.Clear(); return; }
                float now = Time.time;
                if (now < nextSweep) return;
                NavObjectManager nav = NavObjectManager.Instance;
                EntityPlayerLocal me = w.GetPrimaryPlayer();
                if (me == null) return;
                Sweep(now, nav, w, me);
            }
            catch (Exception ex)
            {
                ScLog.Once("hire-arrows-tick", ex);
            }
        }

        /// <summary>A runner whose body unloaded or died, or whose run ended out of sight of Frame: the arrow goes.</summary>
        private static void Sweep(float now, NavObjectManager nav, World w, EntityPlayerLocal me)
        {
            nextSweep = now + SweepSeconds;
            if (shown.Count == 0) return;
            foreach (int id in new List<int>(shown))
            {
                EntityAlive e = w.GetEntity(id) as EntityAlive;
                if (e == null || !Wants(e, me)) Unplace(id, nav);
            }
        }

        /// <summary>Unregisters SC's own arrow for this id - only the object of 0-XNPCCore's class with that id, nothing else of the body's.</summary>
        private static void Unplace(int id, NavObjectManager nav)
        {
            shown.Remove(id);
            removed++;
            List<NavObject> list = nav.NavObjectList;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                NavObject o = list[i];
                if (o != null && o.EntityID == id && o.NavObjectClass != null && o.NavObjectClass.NavObjectClassName == NavClass)
                {
                    nav.UnRegisterNavObject(o);
                    break;
                }
            }
        }

        /// <summary>Is 0-XNPCCore's arrow kept off this body? A member who is not following, or an outpost stand-in (their cvars, any machine).</summary>
        internal static bool KeptOff(EntityAlive e)
        {
            if (e == null || e.Buffs == null) return false;
            if (e.Buffs.HasCustomVar(ScRadio.StandInCvar)) return true;
            return e.Buffs.GetCustomVar("sc_member") > 0f && e.Buffs.GetCustomVar("sc_following") <= 0f;
        }

        /// <summary>SdcsHireMarker.Frame(EntityAlive), internal static (0-XNPCCore 3.4.07).</summary>
        public static System.Reflection.MethodBase FrameTarget()
        {
            Type t = typeof(AvatarSdcsNpcController).Assembly.GetType("SdcsHireMarker", false);
            System.Reflection.MethodInfo m = t != null ? HarmonyLib.AccessTools.DeclaredMethod(t, "Frame", new[] { typeof(EntityAlive) }) : null;
            return m != null && m.IsStatic && m.ReturnType == typeof(void) ? m : null;
        }

        /// <summary>
        /// Round nc4 (Q7): no 0-XNPCCore hire arrow on a member who is not following (a resident in a shift or a talk hold) or on
        /// a stand-in - its Remove for the body (its own marker set and nav object), its frame skipped. A runner's arrow is SC's
        /// own (Frame above) and 0-XNPCCore's frame never had one for her: this does not touch it (a runner is neither).
        /// </summary>
        [HarmonyLib.HarmonyPatch]
        public static class Patch_NoResidentArrow
        {
            private static Action<int, string> remove;

            [HarmonyLib.HarmonyPrepare]
            public static bool Prepare()
            {
                System.Reflection.MethodBase m = FrameTarget();
                if (m == null)
                {
                    ScLog.Warn("0-XNPCCore's SdcsHireMarker.Frame not found (0-XNPCCore before 3.4.07?) - nothing to keep off residents");
                    return false;
                }
                System.Reflection.MethodInfo r = HarmonyLib.AccessTools.DeclaredMethod(m.DeclaringType, "Remove", new[] { typeof(int), typeof(string) });
                if (r == null || !r.IsStatic)
                {
                    ScLog.Warn("0-XNPCCore's SdcsHireMarker.Remove(int, string) not found (0-XNPCCore update?) - its arrow is not kept off residents in a shift or talk hold");
                    return false;
                }
                remove = (Action<int, string>)Delegate.CreateDelegate(typeof(Action<int, string>), r);
                return true;
            }

            [HarmonyLib.HarmonyTargetMethod]
            public static System.Reflection.MethodBase TargetMethod() { return FrameTarget(); }

            [HarmonyLib.HarmonyPrefix]
            public static bool Prefix(EntityAlive __0)
            {
                try
                {
                    if (__0 == null) return true;
                    int id = __0.entityId;
                    if (!KeptOff(__0) || ScRunnerOnLegs(__0))
                    {
                        hiddenUntil.Remove(id);
                        return true;
                    }
                    // the nc4 review: counted once per hide (not per frame); its Remove on the hide and every HiddenRemoveSeconds after
                    float now = Time.time, until;
                    bool was = hiddenUntil.TryGetValue(id, out until);
                    if (!was || now >= until)
                    {
                        if (!was) residentsHidden++;
                        if (hiddenUntil.Count > 512) hiddenUntil.Clear();
                        hiddenUntil[id] = now + HiddenRemoveSeconds;
                        remove(id, "SurvivorCommunity: a resident");
                    }
                    return false;
                }
                catch (Exception ex)
                {
                    ScLog.Once("hire-arrows-resident", ex);
                    return true;
                }
            }

            /// <summary>
            /// A runner on the legs is SC's arrow (Frame): 0-XNPCCore's frame runs as it would (no leader: no arrow of its own).
            /// Round FV1: the registry or a client's copy (Ready), as Wants - host and client decide alike.
            /// </summary>
            private static bool ScRunnerOnLegs(EntityAlive e)
            {
                Member m = ScRegistry.Ready ? ScRegistry.GetMember(e.entityId) : null;
                return m != null && ScRunners.IsPhysical(m);
            }
        }
    }

    /// <summary>
    /// Round FV1 (2026-12-11; the user's request "icons on compass/map for all residents (the same icon the runners get)", the
    /// favors design study's section 1 with its defaults D1-D6): the runners' pale-blue arrow with the name, for residents.
    ///  - Who (WantedClass): alive, a member of the local player's community (D5: ScGates.IsOwnMember - the synced sc_member
    ///    cvar's community against the player's; a client's own is its mirrored one), following nobody (sc_following, synced:
    ///    a follower keeps 0-XNPCCore's own arrow rule, so a body never shows two), not an outpost stand-in (sc_standin), not
    ///    hidden (SCore's onMission, a disabled entity), and her record (the registry, or a client's copy: ScRegistry.Ready)
    ///    says Resident. That last test is what the cvars cannot say: a physical runner (OnRun, or Transit on the legs) has
    ///    ScHireArrows' arrow instead, and a member on a hidden run, posted to an outpost or parked on a journey has a body
    ///    hidden at home (whether SCore's onMission reaches a client is not known: SCore's bodies are not read). A client's
    ///    copy carries the status (ScRegistry.Commit restores Transit and Garrison), so host and client agree. Without a copy
    ///    (a client in no community, or before the server's first snapshot) nobody is shown. One on the way from an enclave
    ///    (Arriving) has no body under her member id, so she never shows.
    ///  - Where: SC's own nav classes (Config/nav_objects.xml), 0-XNPCCore's sdcs_hire_marker sprite and color, owner-only as
    ///    all of SC's: sc_resident (Both: the map at any distance, the compass within 150 m, one icon size at any distance as
    ///    the runners') and sc_resident_map (Map: no compass_settings; registered not hidden on the compass, so the map icon
    ///    is not grayed). ResidentMapArrows picks one; Off shows none. A downed resident (D6) has sc_resident_map whatever the
    ///    mode (but Off): 0-XNPCCore's red sdcs_downed marker is on the compass and on screen only, so the map keeps her arrow
    ///    and the compass shows the red one alone (the FV1 review, S2). A class the game lacks (an older Config) is said once a
    ///    world and shows nothing.
    ///  - When (D4): only while her body is loaded here. Frame (X7's Update postfix, each SC body, every machine but a
    ///    dedicated server) every 0.25 s per body: placed (RegisterNavObject by position with her entity id, owner = the local
    ///    player), moved and named, or taken off; a class change takes the old class's object off first. Tick (ScTicker, once
    ///    a second, every machine): each shown arrow checked again from its body - gone (unloaded), dead or no longer wanted:
    ///    off; still wanted: moved - so no arrow outlives its body once no SC body is loaded here (you walked away from home);
    ///    and (the FV1 review, S1) every Resident of the local player's community whose body is loaded here, which places the
    ///    arrow of a member whose class X7's postfix does not reach (a hired character-pack companion who joined), moved once
    ///    a second.
    ///  - Unplace takes off only the object of that class with that entity id, never anything else of the body's.
    /// </summary>
    public static class ScResidentArrows
    {
        public const string NavClass = "sc_resident", NavClassMap = "sc_resident_map";
        private const float FrameSeconds = 0.25f;

        /// <summary>The bodies with an arrow here: entity id -> the class it is registered with.</summary>
        private static readonly Dictionary<int, string> shown = new Dictionary<int, string>();
        private static readonly Dictionary<int, float> nextAt = new Dictionary<int, float>();
        private static readonly List<int> scratch = new List<int>();
        private static int placed, removed, classChanges;
        /// <summary>Per class: 0 not looked up yet, 1 loaded, -1 missing (said once a world).</summary>
        private static int stateBoth, stateMap;

        public static void Reset()
        {
            shown.Clear();
            nextAt.Clear();
            scratch.Clear();
            placed = removed = classChanges = 0;
            stateBoth = stateMap = 0;
        }

        /// <summary>sc xnpc: the setting, the arrows shown now and the counters.</summary>
        public static string Report()
        {
            string cls = ClassName();
            int state = cls == NavClass ? stateBoth : cls == NavClassMap ? stateMap : 0;
            return "resident arrows (round FV1): " + ScConfig.ResidentArrowsText()
                   + (cls == null ? "" : " (" + cls + (state < 0 ? ": missing from Config/nav_objects.xml, none shown" : "") + ")")
                   + (cls == NavClass && stateMap < 0 ? " (" + NavClassMap + " missing: no map arrow for a downed resident)" : "")
                   + ", shown now " + shown.Count + ", placed " + placed + ", removed " + removed + ", class changes " + classChanges;
        }

        /// <summary>The class ResidentMapArrows names (null: Off).</summary>
        private static string ClassName()
        {
            return ScConfig.ResidentMapArrows == ScConfig.ResidentArrowsBoth ? NavClass
                 : ScConfig.ResidentMapArrows == ScConfig.ResidentArrowsMap ? NavClassMap : null;
        }

        /// <summary>This class when the game has it (looked up once a world; a missing one is said once), else null.</summary>
        private static string Loaded(string cls)
        {
            if (cls == null) return null;
            bool both = cls == NavClass;
            int state = both ? stateBoth : stateMap;
            if (state == 0)
            {
                state = NavObjectClass.GetNavObjectClass(cls) != null ? 1 : -1;
                if (state < 0) ScLog.Warn("resident arrows (round FV1): the nav class " + cls + " is not loaded (an older Config/nav_objects.xml?) - "
                                         + (both ? "no resident arrows" : "no map-only arrows (with Map none at all, with Both none for a downed resident)"));
                if (both) stateBoth = state; else stateMap = state;
            }
            return state > 0 ? cls : null;
        }

        /// <summary>
        /// The class this body's arrow should have now (the class header's list), or null for none. Any machine. A downed resident
        /// (D6) has the map-only class whatever the mode (the FV1 review, S2).
        /// </summary>
        internal static string WantedClass(EntityAlive e, EntityPlayerLocal me)
        {
            if (ScConfig.ResidentMapArrows == ScConfig.ResidentArrowsOff || e == null || me == null || e.Buffs == null || e.IsDead()) return null;
            if (!ScRegistry.Ready || e.Buffs.GetCustomVar("sc_following") > 0f || e.Buffs.HasCustomVar(ScRadio.StandInCvar)) return null;
            if (!ScGates.IsOwnMember(e, me) || !e.enabled || ScNpc.IsOnMission(e)) return null;
            Member m = ScRegistry.GetMember(e.entityId);
            if (m == null || m.Status != MemberStatus.Resident) return null;
            return Loaded(ScDowned.IsDown(e) ? NavClassMap : ClassName());
        }

        /// <summary>X7's Update postfix, each SC body on this machine: her arrow placed, moved or taken off (every 0.25 s).</summary>
        public static void Frame(EntityAlive e)
        {
            try
            {
                if (e == null || GameManager.IsDedicatedServer) return;
                float now = Time.time;
                int id = e.entityId;
                float at;
                if (nextAt.TryGetValue(id, out at) && now < at) return;
                if (nextAt.Count > 512) nextAt.Clear();
                nextAt[id] = now + FrameSeconds;
                World w = ScCommunity.World;
                if (w == null || !NavObjectManager.HasInstance) return;       // the FV1 review (N2): never the lazy Instance without a world
                EntityPlayerLocal me = w.GetPrimaryPlayer();
                if (me == null) return;
                Apply(e, NavObjectManager.Instance, me);
            }
            catch (Exception ex)
            {
                ScLog.Once("resident-arrows", ex);
            }
        }

        /// <summary>
        /// ScTicker, once a second on every machine: each shown arrow checked again from its body, and (the FV1 review, S1) every
        /// Resident of the local player's community whose body is loaded here (the class header). At most the shown arrows plus
        /// the community's residents, one entity lookup each.
        /// </summary>
        public static void Tick()
        {
            try
            {
                if (GameManager.IsDedicatedServer) return;
                World w = ScCommunity.World;
                // the FV1 review (N2): no world (or its manager gone - NavObjectManager.Cleanup dropped the objects): forget them
                // without touching the lazily creating Instance
                if (w == null || !NavObjectManager.HasInstance) { shown.Clear(); nextAt.Clear(); return; }
                bool on = ScConfig.ResidentMapArrows != ScConfig.ResidentArrowsOff;
                if (!on && shown.Count == 0) return;
                EntityPlayerLocal me = w.GetPrimaryPlayer();
                if (me == null) return;
                NavObjectManager nav = NavObjectManager.Instance;
                scratch.Clear();
                scratch.AddRange(shown.Keys);
                int cid;
                CommunityState cs = on && ScRegistry.Ready && ScPlayers.TryCommunityOf(me, out cid) ? ScCommunities.ById(cid) : null;
                if (cs != null)
                    foreach (Member m in cs.Members.Values)
                        if (m != null && m.Status == MemberStatus.Resident && !shown.ContainsKey(m.Id)) scratch.Add(m.Id);
                for (int i = 0; i < scratch.Count; i++)
                {
                    int id = scratch[i];
                    EntityAlive e = w.GetEntity(id) as EntityAlive;
                    if (e != null) Apply(e, nav, me);
                    else if (shown.ContainsKey(id)) Unplace(id, nav);
                }
                scratch.Clear();
            }
            catch (Exception ex)
            {
                ScLog.Once("resident-arrows-tick", ex);
            }
        }

        /// <summary>The arrow this body should have now: placed or moved under the wanted class, or taken off.</summary>
        private static void Apply(EntityAlive e, NavObjectManager nav, EntityPlayerLocal me)
        {
            int id = e.entityId;
            string cls = WantedClass(e, me);
            string had;
            if (shown.TryGetValue(id, out had) && had != cls)
            {
                if (cls != null) classChanges++;
                Unplace(id, nav);                          // a class change (downed and up again too): the old class's object off first
            }
            if (cls == null) return;
            NavObject obj = nav.RegisterNavObject(cls, e.position, "", false, id, me);
            // the manager hands back the object of this class and owner with her id, else one at the very same spot: another
            // body's (two at one float position) is never taken over - she waits for her next frame
            if (obj == null || obj.EntityID != id) return;
            obj.TrackedPosition = e.position;
            // the FV1 review (N1): a pooled nav object keeps hiddenOnMap (a waypoint's; NavObject.Reset leaves it)
            if (obj.hiddenOnMap) obj.hiddenOnMap = false;
            string name = ScCommunity.DisplayName(e);
            if (obj.name != name) obj.name = name;
            if (!shown.ContainsKey(id))
            {
                placed++;
                // this machine's own log, once a world (a client's arrows are its own: sc xnpc runs on the server)
                ScLog.OnceOut("resident-arrows-first", "resident arrows (round FV1): the first one here - " + name + " (" + id + "), " + cls + ", from "
                              + (ScRegistry.Loaded ? "the registry" : "this client's copy of the registry"));
            }
            shown[id] = cls;
        }

        /// <summary>Takes off this body's arrow: the object of the class it was shown with and her entity id, nothing else of hers.</summary>
        private static void Unplace(int id, NavObjectManager nav)
        {
            string cls;
            if (!shown.TryGetValue(id, out cls)) return;
            shown.Remove(id);
            removed++;
            List<NavObject> list = nav.NavObjectList;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                NavObject o = list[i];
                if (o != null && o.EntityID == id && ClassOf(o) == cls)
                {
                    nav.UnRegisterNavObject(o);
                    break;
                }
            }
        }

        /// <summary>The object's class: its active one, else the first it was made with (an owner-only class not valid for this player has none active).</summary>
        private static string ClassOf(NavObject o)
        {
            if (o.NavObjectClass != null) return o.NavObjectClass.NavObjectClassName;
            List<NavObjectClass> l = o.NavObjectClassList;
            return l != null && l.Count > 0 && l[0] != null ? l[0].NavObjectClassName : null;
        }
    }
#endif
}
