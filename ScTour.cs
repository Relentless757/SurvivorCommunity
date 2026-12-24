using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round TG1 (2026-12-15, the user's decision D3): a visitor shown the home looks around it on a tour before her verdict,
    /// instead of standing VisitLookSeconds beside her leader. Host only (the AI runs there); main thread.
    ///  - When: a prospect coming with a player to see the home (Visiting, ScVisit's escort) inside the claim with her leader
    ///    there, SettleSeconds after both are in (ScVisit.TickLook) - VisitTour on (default). A visitor nobody leads (she was
    ///    inside already, a hired companion) keeps the old look clock.
    ///  - The stops (Gather): what the base has - each facility with a site (kitchen, infirmary, gym, range, lounge, latrine,
    ///    recreation), crops, beds, storage, a member on guard watch - up to StopCount of them, a random kind each, never two of
    ///    one kind, in walking order. Fewer than StopCount: plain spots around her fill the rest (a look around, no line).
    ///    None at all: no tour (the old look clock).
    ///  - The walk: she stops following (the Guard order at a stand spot beside each stop, facing it; her leader stays her
    ///    Leader, so the escort holds) and walks to each stop; a leg with no progress for StallSeconds or longer than LegSeconds
    ///    is skipped (an unreachable stop). At each: her line (tour.&lt;stop&gt;.good, or .bad while the community's morale is below
    ///    the bar her verdict will use - never for a desperate survivor or a held favor) and a gesture (ScGestures' tour pool:
    ///    FreeWhy, the torch rule, never over a clip on her), about DwellSeconds. Then she walks back to her leader, says
    ///    tour.end, follows him again, and has seen the home (ScVisit.TourDone: Seen, today's favor, the player told) - the
    ///    look clock's job, with her leader as the witness.
    ///  - It stops (Abort: she follows her leader again, a new tour RetrySeconds later, at most MaxTries a session - then the
    ///    old look clock) on a fight or an enemy in sight, her leader out of the claim or gone, her down or busy (ScSocial
    ///    .BodyWhy), another order given to her, a talk opened with her; it ends with her escort (ScVisit.Stop, OnDied,
    ///    OnJoined) and with the world (ScVisit.Reset). Stops seen stay seen for the next try this session.
    ///  - The lines go through ScBarks.SayTalk: everyone in earshot hears them (each machine shows the words in its own
    ///    language); her clip where one of her voices has it, else the words alone (they ship as words until recorded).
    /// </summary>
    public static class ScTour
    {
        /// <summary>The stops a tour visits (the user's D3: 4 stops, about two minutes).</summary>
        public const int StopCount = 4;
        /// <summary>She and her leader in the claim this long before the tour starts.</summary>
        public const float SettleSeconds = 3f;
        private const float TickSeconds = 0.25f;
        private const float ArriveMeters = 1.6f, ArriveRise = 2.2f;
        /// <summary>A leg is skipped after this long without StallGain meters closer, or after LegSeconds.</summary>
        private const float StallSeconds = 8f, StallGain = 0.4f, LegSeconds = 25f;
        /// <summary>At a stop at least this long (longer when her line is).</summary>
        private const float DwellSeconds = 7f;
        /// <summary>The start line's time before the first leg (at least).</summary>
        private const float StartSeconds = 2.5f;
        /// <summary>The walk back: re-aimed this often at her leader, done within BackMeters of him, or after BackSeconds.</summary>
        private const float BackResteer = 3f, BackMeters = 3.5f, BackSeconds = 30f;
        /// <summary>A tour longer than this ends where it is (with a stop seen) - a cap, never the plan.</summary>
        private const float MaxSeconds = 210f;
        private const float RetrySeconds = 20f;
        private const int MaxTries = 3;
        /// <summary>A tour that cannot start (busy, the retry wait) for this long gives way to the old look clock.</summary>
        private const float GiveUpSeconds = 90f;
        /// <summary>A remote talk opened with her this recently keeps a tour from starting.</summary>
        private const float TalkSeconds = 10f;
        /// <summary>A plain spot (no stop) lies this far from her.</summary>
        private const float PlainMin = 4f, PlainMax = 10f;
        /// <summary>At most this many storage boxes are looked at for the storage stop.</summary>
        private const int MaxBoxes = 40;

        public const string Kitchen = "kitchen", Infirmary = "infirmary", Gym = "gym", Range = "range", Lounge = "lounge", Latrine = "latrine",
                            Recreation = "recreation", Crops = "crops", Beds = "beds", Storage = "storage", Guard = "guard";
        /// <summary>Every stop kind (the lines' families tour.&lt;kind&gt;.good / .bad).</summary>
        internal static readonly string[] Kinds = { Kitchen, Infirmary, Gym, Range, Lounge, Latrine, Recreation, Crops, Beds, Storage, Guard };

        private const int PhaseStart = 0, PhaseWalk = 1, PhaseDwell = 2, PhaseBack = 3;

        private struct ClipStep
        {
            public string Id;
            public float For;
            public ClipStep(string id, float forSeconds) { Id = id; For = forSeconds; }
        }

        /// <summary>Round EV1: the kind of the stop their story adds.</summary>
        private const string StoryStop = "story";

        private sealed class Stop
        {
            public string Kind;          // null: a plain spot
            /// <summary>Round EV1: the words of their story said here instead of the stop's own (keys, with commas).</summary>
            public string Line;
            public Vector3 At, Stand;
        }

        private sealed class Tour
        {
            public int Id, LeaderId;
            public string Name = "", StartLine;       // StartLine, round EV1: their story's words for the start
            public bool Bad;
            public readonly List<Stop> Stops = new List<Stop>();
            public int Index, Phase, Seen, Skipped;
            public float StartedAt, Until, LegSince, Best, BestAt, SteerAt = -1f, ClipAt, ClipGiveUp;
            public bool ClipPlayed;
            /// <summary>The tour set her look position (Arrive): cleared when the tour ends, however it ends (ClearLook).</summary>
            public bool Looked;
            public readonly Queue<ClipStep> Clips = new Queue<ClipStep>();
        }

        private static readonly Dictionary<int, Tour> tours = new Dictionary<int, Tour>();
        private static readonly Dictionary<int, HashSet<string>> seenKinds = new Dictionary<int, HashSet<string>>();
        private static readonly Dictionary<int, int> tries = new Dictionary<int, int>();
        private static readonly Dictionary<int, float> retryAt = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> talkAt = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> waitSince = new Dictionary<int, float>();
        /// <summary>The TG1 review: the last "not now" per survivor waiting for her tour (sc tour shows it).</summary>
        private static readonly Dictionary<int, string> waitWhy = new Dictionary<int, string>();
        private static readonly List<int> scratch = new List<int>();
        private static readonly System.Random rnd = new System.Random();
        private static float nextTick;
        private static int started, finished, aborted, dropped, legsSkipped, noStops, lines, clips;

        /// <summary>Per world (ScVisit.Reset: game start, the world's end): no tours, tries or memories carry over.</summary>
        public static void Reset()
        {
            tours.Clear();
            seenKinds.Clear();
            tries.Clear();
            retryAt.Clear();
            talkAt.Clear();
            waitSince.Clear();
            waitWhy.Clear();
            nextTick = 0f;
            started = finished = aborted = dropped = legsSkipped = noStops = lines = clips = 0;
        }

        /// <summary>She is on a tour now (ScVisit.TickLook waits for it).</summary>
        internal static bool Touring(int id) { return tours.ContainsKey(id); }

        /// <summary>She is to tour the home (not now, perhaps: Start says): VisitTour on, no tour now, fewer than MaxTries this session.</summary>
        internal static bool Wants(int id)
        {
            if (!ScConfig.VisitTour || tours.ContainsKey(id)) return false;
            int n;
            return !tries.TryGetValue(id, out n) || n < MaxTries;
        }

        /// <summary>
        /// Start's "not now": counted from the first since her last start - after GiveUpSeconds of it she has her look the old
        /// way (a long fight, a ride), "" from then on.
        /// </summary>
        private static string NotNow(int id, string why)
        {
            float since;
            float now = Time.time;
            if (waitWhy.Count > 128) waitWhy.Clear();
            waitWhy[id] = why;
            if (!waitSince.TryGetValue(id, out since)) { waitSince[id] = now; return why; }
            if (now - since < GiveUpSeconds) return why;
            waitSince.Remove(id);
            waitWhy.Remove(id);
            tries[id] = MaxTries;
            ScLog.Out("a visitor's tour could not start for " + GiveUpSeconds + " s (" + why + ") - she has her look the old way (round TG1)");
            return "";
        }

        /// <summary>Server (ScTalkContext): a talk opened with this NPC - a tour of hers stops, and none starts for TalkSeconds.</summary>
        internal static void OnTalkWith(int npcId)
        {
            if (talkAt.Count > 256) talkAt.Clear();
            talkAt[npcId] = Time.time;
        }

        /// <summary>ScVisit (her escort ended, she joined or died): her tour goes, as it is - whatever ended it placed her.</summary>
        internal static void Drop(int id, string why)
        {
            Tour t;
            if (!tours.TryGetValue(id, out t)) return;
            tours.Remove(id);
            dropped++;
            World w = ScCommunity.World;
            ClearLook(t, w != null ? ScNpc.As(ScNpc.Loaded(w, id)) : null);
            ScLog.Out(t.Name + "'s tour of the home ends (" + why + ") (round TG1)");
        }

        /// <summary>
        /// ScVisit (she joined or died) and Finish (the TG1 review's NIT): her tour's bookkeeping goes - the kinds she saw, her
        /// tries, the waits.
        /// </summary>
        internal static void Forget(int id)
        {
            seenKinds.Remove(id);
            tries.Remove(id);
            retryAt.Remove(id);
            waitSince.Remove(id);
            waitWhy.Remove(id);
            talkAt.Remove(id);
        }

        /// <summary>The TG1 review's NIT: the look position the tour gave her goes (vanilla's "none", as its AI tasks clear it).</summary>
        private static void ClearLook(Tour t, EntityAlive npc)
        {
            if (t == null || !t.Looked) return;
            t.Looked = false;
            if (npc != null && !npc.IsDead()) npc.SetLookPosition(Vector3.zero);
        }

        // ------------------------------------------------------------------ the start (ScVisit.TickLook, community in scope) ----

        /// <summary>
        /// Starts her tour with this leader (bad: her stops' bad lines). Null: started; "": she cannot tour (the old look clock
        /// goes on: VisitTour off, no stop in the base, MaxTries reached); anything else: not now (why).
        /// </summary>
        internal static string Start(Prospect p, EntityAlive npc, EntityPlayer leader, bool bad)
        {
            if (!ScConfig.VisitTour || p == null || npc == null || leader == null) return "";
            if (!Wants(npc.entityId)) return tours.ContainsKey(npc.entityId) ? "on a tour" : "";
            World w = ScCommunity.World;
            if (w == null || !ScCommunity.IsHost) return "";
            float at;
            if (retryAt.TryGetValue(npc.entityId, out at) && Time.time < at) return NotNow(npc.entityId, "the wait after a stopped tour");
            // the TG1 review's S1: a tour only while she follows her leader - an order he gave her (stay, guard, wander) stands
            if (EntityUtilities.GetCurrentOrder(npc.entityId) != EntityUtilities.Orders.Follow) return NotNow(npc.entityId, "she is not following (an order she was given)");
            string busy = BusyWhy(npc, leader);
            if (busy != null) return NotNow(npc.entityId, busy);
            waitSince.Remove(npc.entityId);
            waitWhy.Remove(npc.entityId);
            HashSet<string> seen = SeenOf(npc.entityId);
            int need = Math.Max(0, StopCount - seen.Count);
            var t = new Tour { Id = npc.entityId, LeaderId = leader.entityId, Name = p.Name ?? ScCommunity.DisplayName(npc), Bad = bad, StartedAt = Time.time };
            int real = 0;
            if (need > 0)
            {
                Gather(w, npc, seen, need, t.Stops);
#if SC_V34
                // round EV1: something of the home their story looks at (a spike trap): a stop of its own there, else words for the start
                Vector3 spot, by;
                string there;
                if (!seen.Contains(StoryStop) && ScEventStories.TourStop(npc, out spot, out there, out t.StartLine) && FindStand(w, spot, npc.position, out by))
                {
                    if (t.Stops.Count >= need && need > 1) t.Stops.RemoveAt(t.Stops.Count - 1);
                    t.Stops.Add(new Stop { Kind = StoryStop, At = spot, Stand = by, Line = there });
                }
#endif
                real = t.Stops.Count;
                if (real == 0 && seen.Count == 0)
                {
                    noStops++;
                    tries[npc.entityId] = MaxTries;          // nothing to show: the old look clock
                    ScLog.Out(t.Name + " has nothing to tour in " + ScRegistry.Current.Label + "'s home (no facility, crops, beds, storage or guard on watch) - she has her look the old way (round TG1)");
                    string said;
                    float took;
                    if (t.StartLine != null && ScBarks.SayTalk(npc, ScEventDefs.Words(t.StartLine), "nothing to tour, their story's words", leader, out said, out took) != null) lines++;      // round EV1
                    return "";
                }
                while (t.Stops.Count < need)
                {
                    Stop s = PlainSpot(w, npc);
                    if (s == null) break;
                    t.Stops.Add(s);
                }
                Order(t.Stops, npc.position);
            }
            tours[t.Id] = t;
            started++;
            // she stops following for the tour: the Guard order where she stands, facing her leader, while she says it
            ScCommunity.DropPath(npc);
            ScEnclavePeople.GuardAt(npc, npc.position, leader.position);
            float secs = 0f;
            string key;
            if (need == 0) BeginBack(t, Time.time);      // every stop seen on an earlier try: straight back to him, no start line
            else
            {
                if (ScBarks.SayTalk(npc, t.StartLine != null ? (IList<string>)ScEventDefs.Words(t.StartLine) : ScBarks.KeysOf("tour.start"), "the tour starts", leader, out key, out secs) != null) lines++;
                t.Phase = PhaseStart;
                t.Until = Time.time + Math.Max(StartSeconds, secs + 0.5f);
            }
            ScLog.Out(t.Name + " tours " + ScRegistry.Current.Label + "'s home with " + leader.PlayerDisplayName + " (round TG1): " + Describe(t)
                      + (real < need ? " (" + (need - real) + " plain spot(s): fewer stops than " + StopCount + ")" : "") + (bad ? " - morale below her bar: the bad lines" : ""));
            return null;
        }

        /// <summary>Why her tour may not start or go on now (null: free): her leader, the claim, a fight, her body, a talk.</summary>
        private static string BusyWhy(EntityAlive npc, EntityPlayer leader)
        {
            if (leader == null) return "her leader is gone";
            if (leader.IsDead()) return "her leader is dead";
            if (!ScZone.Contains(leader.position)) return "her leader left the claim";
            if (!ScZone.Contains(npc.position)) return "she is outside the claim";
            if (ScDowned.IsDown(npc)) return "she is down";
            if (ScBaseAttack.Open) return "a base attack";
            string why = ScSocial.BodyWhy(npc, false, true);
            if (why != null) return why;
            float at;
            if (talkAt.TryGetValue(npc.entityId, out at) && Time.time - at < TalkSeconds) return "a talk with her";
            bool dialog;
            if (ScWork.TalkOpen(npc, out dialog)) return "a talk with her";
            if (ScTalkContext.RemoteTalkOpen(npc.entityId)) return "a player's talk with her";      // the TG1 review's S3
            return null;
        }

        private static HashSet<string> SeenOf(int id)
        {
            HashSet<string> s;
            if (!seenKinds.TryGetValue(id, out s))
            {
                if (seenKinds.Count > 128) seenKinds.Clear();
                seenKinds[id] = s = new HashSet<string>(StringComparer.Ordinal);
            }
            return s;
        }

        // ------------------------------------------------------------------ the stops ----

        /// <summary>Up to need stops of kinds not seen yet, a random one of each kind the base has, each with a stand spot.</summary>
        private static void Gather(World w, EntityAlive npc, HashSet<string> seen, int need, List<Stop> into)
        {
            var byKind = new Dictionary<string, List<Vector3>>(StringComparer.Ordinal);
            try
            {
                foreach (KeyValuePair<string, FacState> kv in ScFacilityKinds.Derive(ScRegistry.Community))
                {
                    FacState s = kv.Value;
                    string kind = KindOfFacility(kv.Key);
                    if (s == null || kind == null || !s.Anchored) continue;
                    Add(byKind, kind, Center(s.Anchor));
                }
            }
            catch (Exception e) { ScLog.Once("tour-facilities", e); }
            var cells = new List<Vector3i>();
            ScScan.CropCells(cells);
            foreach (Vector3i c in cells) Add(byKind, Crops, Center(c));
            cells.Clear();
            var stations = new List<Vector3i>();
            ScScan.SeedCells(cells, stations);
            foreach (Vector3i c in cells) Add(byKind, Beds, Center(c));
            try
            {
                int n = 0;
                foreach (KeyValuePair<Vector3i, TEFeatureStorage> b in ScStorage.ZoneBoxes())
                {
                    Add(byKind, Storage, Center(b.Key));
                    if (++n >= MaxBoxes) break;
                }
            }
            catch (Exception e) { ScLog.Once("tour-storage", e); }
            foreach (Member m in ScRegistry.Members.Values)
            {
                if (m == null || m.Status != MemberStatus.Resident || !ScWatch.OnWatch(m)) continue;
                EntityAlive body = ScNpc.As(ScNpc.Loaded(w, m.Id));
                if (body == null || body.IsDead() || ScRunners.XZ(body.position, Center(m.WatchPost)) > 6f) continue;
                Add(byKind, Guard, body.position);
            }
            var kinds = new List<string>();
            foreach (string k in byKind.Keys) if (!seen.Contains(k)) kinds.Add(k);
            Shuffle(kinds);
            foreach (string kind in kinds)
            {
                if (into.Count >= need) break;
                List<Vector3> at = byKind[kind];
                for (int tryNo = 0; tryNo < 3 && at.Count > 0; tryNo++)
                {
                    int i = rnd.Next(at.Count);
                    Vector3 stand;
                    if (FindStand(w, at[i], npc.position, out stand) && !NearOther(into, stand))
                    {
                        into.Add(new Stop { Kind = kind, At = at[i], Stand = stand });
                        break;
                    }
                    at.RemoveAt(i);
                }
            }
        }

        private static string KindOfFacility(string id)
        {
            switch (id)
            {
                case ScKitchen.Id: return Kitchen;
                case ScInfirmary.Id: return Infirmary;
                case ScGym.Id: return Gym;
                case ScRange.Id: return Range;
                case ScFacilityKinds.Lounge: return Lounge;
                case ScFacilityKinds.Latrine: return Latrine;
                case ScRecreation.Id: return Recreation;
            }
            return null;
        }

        private static void Add(Dictionary<string, List<Vector3>> byKind, string kind, Vector3 at)
        {
            List<Vector3> l;
            if (!byKind.TryGetValue(kind, out l)) byKind[kind] = l = new List<Vector3>();
            l.Add(at);
        }

        private static Vector3 Center(Vector3i c) { return new Vector3(c.x + 0.5f, c.y, c.z + 0.5f); }

        private static bool NearOther(List<Stop> stops, Vector3 stand)
        {
            foreach (Stop s in stops) if (ScRunners.XZ(s.Stand, stand) < 2f) return true;
            return false;
        }

        /// <summary>
        /// A spot to stand beside at: a standable cell one or two blocks out (plants as room), within two blocks of its height,
        /// inside the claim - of those, the one nearest from (the side she comes from).
        /// </summary>
        private static bool FindStand(World w, Vector3 at, Vector3 from, out Vector3 stand)
        {
            stand = at;
            int bx = Mathf.FloorToInt(at.x), by = Mathf.FloorToInt(at.y), bz = Mathf.FloorToInt(at.z);
            bool found = false;
            float best = float.MaxValue;
            for (int r = 1; r <= 2 && !found; r++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    for (int dz = -r; dz <= r; dz++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dz)) != r) continue;
                        int x = bx + dx, z = bz + dz, y;
                        if (w.GetChunkFromWorldPos(x, by, z) == null) continue;
                        if (!ScCommunity.FindStandableWalk(w, x, z, by, out y) || Math.Abs(y - by) > 2) continue;
                        if (!ScZone.Contains(new Vector3i(x, y, z))) continue;
                        var c = new Vector3(x + 0.5f, y, z + 0.5f);
                        float d = (c - from).sqrMagnitude;
                        if (d < best)
                        {
                            best = d;
                            stand = c;
                            found = true;
                        }
                    }
                }
            }
            return found;
        }

        /// <summary>A plain spot: a standable cell in the claim PlainMin-PlainMax meters from her (a look around, no line).</summary>
        private static Stop PlainSpot(World w, EntityAlive npc)
        {
            Vector3 from = npc.position;
            for (int i = 0; i < 12; i++)
            {
                float a = (float)(rnd.NextDouble() * Math.PI * 2.0), d = PlainMin + (float)rnd.NextDouble() * (PlainMax - PlainMin);
                int x = Mathf.FloorToInt(from.x + Mathf.Cos(a) * d), z = Mathf.FloorToInt(from.z + Mathf.Sin(a) * d), y;
                if (w.GetChunkFromWorldPos(x, Mathf.FloorToInt(from.y), z) == null) continue;
                if (!ScCommunity.FindStandableWalk(w, x, z, Mathf.FloorToInt(from.y), out y) || Math.Abs(y - from.y) > 3f) continue;
                if (!ScZone.Contains(new Vector3i(x, y, z))) continue;
                var at = new Vector3(x + 0.5f, y, z + 0.5f);
                return new Stop { Kind = null, At = at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 4f, Stand = at };
            }
            return null;
        }

        /// <summary>The stops in walking order: the nearest next, from where she stands.</summary>
        private static void Order(List<Stop> stops, Vector3 from)
        {
            var left = new List<Stop>(stops);
            stops.Clear();
            Vector3 at = from;
            while (left.Count > 0)
            {
                int best = 0;
                for (int i = 1; i < left.Count; i++) if (ScRunners.XZ(left[i].Stand, at) < ScRunners.XZ(left[best].Stand, at)) best = i;
                stops.Add(left[best]);
                at = left[best].Stand;
                left.RemoveAt(best);
            }
        }

        private static void Shuffle(List<string> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rnd.Next(i + 1);
                string s = list[i];
                list[i] = list[j];
                list[j] = s;
            }
        }

        /// <summary>
        /// A stop's gesture (the user's draft): its good or bad clip(s), a looping one for a few seconds; a plain spot a look
        /// around.
        /// </summary>
        private static ClipStep[] ClipsOf(string kind, bool bad)
        {
            switch (kind)
            {
                case Kitchen: return bad ? One("shake_thoughtful") : new[] { new ClipStep("craft_use", 3f) };
                case Infirmary: return One(bad ? "nod_long" : "lookaround");
                case Gym: return One(bad ? "shake_thoughtful" : "nod_yes");
                case Range: return One(bad ? "talk_lookaway" : "nod_yes");
                case Lounge: return One(bad ? "lookaround" : "standingidlelookaround");
                case Latrine: return One(bad ? "shake_thoughtful" : "nod1");
                case Recreation: return One(bad ? "shake_thoughtful" : "talk_happy");
                case Crops: return new[] { new ClipStep("gather1", 3f) };
                case Beds: return One(bad ? "nod_long" : "lookaround");
                case Storage: return new[] { new ClipStep("loot_open_in", -1f), new ClipStep("loot_open_loop", 2.5f), new ClipStep("loot_open_out", -1f) };
                case Guard: return One(bad ? "nervouslookaround" : "handwave1");
            }
            return One(rnd.Next(2) == 0 ? "lookaround" : "standingidlelookaround");
        }

        private static ClipStep[] One(string id) { return new[] { new ClipStep(id, -1f) }; }

        // ------------------------------------------------------------------ the tick (ScBarks.Tick, not while paused) ----

        internal static void Tick()
        {
            if (tours.Count == 0) return;
            float now = Time.time;
            if (now < nextTick) return;
            nextTick = now + TickSeconds;
            if (!ScCommunity.IsHost || !ScRegistry.Loaded)
            {
                tours.Clear();
                return;
            }
            World w = ScCommunity.World;
            if (w == null) return;
            scratch.Clear();
            scratch.AddRange(tours.Keys);
            foreach (int id in scratch)
            {
                Tour t;
                if (!tours.TryGetValue(id, out t)) continue;
                try { TickOne(w, t, now); }
                catch (Exception e) { Fail(w, t, e, now); }
            }
            scratch.Clear();
        }

        private static void TickOne(World w, Tour t, float now)
        {
            EntityAlive npc = ScNpc.As(ScNpc.Loaded(w, t.Id));
            if (npc == null || npc.IsDead()) { Drop(t.Id, "her body is gone"); return; }
            int cid;
            bool bad;
            if (ScVisit.TourLeader(t.Id, out cid, out bad) != t.LeaderId) { Drop(t.Id, "her escort ended"); return; }
            EntityPlayer leader = w.GetEntity(t.LeaderId) as EntityPlayer;
            using (ScRegistry.Use(cid))
            {
                // the TG1 review's S1: an order given to her mid-tour stands - the tour stops and leaves her to it
                if ((int)npc.Buffs.GetCustomVar("CurrentOrder") != (int)EntityUtilities.Orders.Guard) { Abort(t, npc, leader, "she was given another order", now, false); return; }
                string why = BusyWhy(npc, leader);
                if (why != null) { Abort(t, npc, leader, why, now, true); return; }
                if (now - t.StartedAt > MaxSeconds && t.Phase != PhaseBack)
                {
                    if (t.Seen == 0) { Abort(t, npc, leader, "the tour took too long", now, true); return; }
                    BeginBack(t, now);
                }
                switch (t.Phase)
                {
                    case PhaseStart:
                        if (now >= t.Until) NextLeg(t, npc, now);
                        break;
                    case PhaseWalk:
                        TickWalk(t, npc, now);
                        break;
                    case PhaseDwell:
                        TickDwell(t, npc, now);
                        break;
                    case PhaseBack:
                        TickBack(t, npc, leader, now);
                        break;
                }
            }
        }

        private static void NextLeg(Tour t, EntityAlive npc, float now)
        {
            if (t.Index >= t.Stops.Count) { BeginBack(t, now); return; }
            Stop s = t.Stops[t.Index];
            ScEnclavePeople.GuardAt(npc, s.Stand, s.At);
            t.Phase = PhaseWalk;
            t.LegSince = now;
            t.Best = ScRunners.XZ(npc.position, s.Stand);
            t.BestAt = now;
        }

        private static void TickWalk(Tour t, EntityAlive npc, float now)
        {
            Stop s = t.Stops[t.Index];
            float d = ScRunners.XZ(npc.position, s.Stand);
            if (d <= ArriveMeters && Math.Abs(npc.position.y - s.Stand.y) <= ArriveRise)
            {
                Arrive(t, npc, s, now);
                return;
            }
            if (d < t.Best - StallGain)
            {
                t.Best = d;
                t.BestAt = now;
            }
            if (now - t.BestAt < StallSeconds && now - t.LegSince < LegSeconds) return;
            legsSkipped++;
            t.Skipped++;
            ScLog.Verbose(t.Name + "'s tour skips " + (s.Kind ?? "a plain spot") + " at " + s.Stand.ToString("0") + " - " + (now - t.LegSince < LegSeconds ? "no way closer" : "the leg took too long") + " (round TG1)");
            t.Index++;
            NextLeg(t, npc, now);
        }

        private static void Arrive(Tour t, EntityAlive npc, Stop s, float now)
        {
            t.Looked = true;
            t.Phase = PhaseDwell;
            t.Seen++;
            float secs = 0f;
            if (s.Kind != null)
            {
                SeenOf(t.Id).Add(s.Kind);
                string key;
                string fam = "tour." + s.Kind + "." + (t.Bad ? "bad" : "good");
                if (ScBarks.SayTalk(npc, s.Line != null ? (IList<string>)ScEventDefs.Words(s.Line) : ScBarks.KeysOf(fam), "a tour stop", null, out key, out secs) != null) lines++;
            }
            npc.SetLookPosition(s.At + Vector3.up * 1.2f);
            t.Clips.Clear();
            foreach (ClipStep c in ClipsOf(s.Kind, t.Bad)) t.Clips.Enqueue(c);
            t.ClipAt = now + 0.6f;
            t.ClipGiveUp = now + 4f;
            t.ClipPlayed = false;
            t.Until = now + Math.Max(DwellSeconds, secs + 1.5f);
        }

        private static void TickDwell(Tour t, EntityAlive npc, float now)
        {
#if SC_V34
            if (t.Clips.Count > 0 && now >= t.ClipAt)
            {
                ClipStep c = t.Clips.Peek();
                float secs;
                string why;
                Stop s = t.Stops[t.Index];
                if (ScGestures.PlayNow(npc, ScGestures.PoolTour, new[] { c.Id }, c.For, "tour " + (s.Kind ?? "look around"), out secs, out why))
                {
                    t.Clips.Dequeue();
                    t.ClipPlayed = true;
                    clips++;
                    t.ClipAt = now + secs + 0.05f;
                }
                // refused: the first step tries again for a few seconds (SCore's guard task may still walk her the last
                // meter to the spot: FreeWhy's "walking"); a later step, or past ClipGiveUp, is dropped with the rest
                else if (!t.ClipPlayed && now < t.ClipGiveUp) t.ClipAt = now + 0.5f;
                else
                {
                    t.Clips.Clear();
                    ScLog.Verbose(t.Name + "'s tour gesture at " + (s.Kind ?? "a plain spot") + " not played (" + why + ") (round TG1)");
                }
            }
#else
            t.Clips.Clear();
#endif
            if (now < t.Until || (t.Clips.Count > 0 && now < t.Until + 6f)) return;
            t.Index++;
            NextLeg(t, npc, now);
        }

        private static void BeginBack(Tour t, float now)
        {
            t.Phase = PhaseBack;
            t.LegSince = now;
            t.SteerAt = -1f;
            t.Clips.Clear();
        }

        private static void TickBack(Tour t, EntityAlive npc, EntityPlayer leader, float now)
        {
            if (ScRunners.XZ(npc.position, leader.position) <= BackMeters || now - t.LegSince >= BackSeconds)
            {
                Finish(t, npc, leader);
                return;
            }
            if (t.SteerAt >= 0f && now - t.SteerAt < BackResteer) return;
            t.SteerAt = now;
            Vector3 d = npc.position - leader.position;
            d.y = 0f;
            Vector3 spot = leader.position + (d.sqrMagnitude > 0.01f ? d.normalized : Vector3.forward) * 2f;
            Vector3 stand;
            if (!FindStand(ScCommunity.World, spot, npc.position, out stand)) stand = leader.position;
            ScEnclavePeople.GuardAt(npc, stand, leader.position);
        }

        /// <summary>Back with her leader: her last line, she follows him again, and she has seen the home (ScVisit.TourDone).</summary>
        private static void Finish(Tour t, EntityAlive npc, EntityPlayer leader)
        {
            tours.Remove(t.Id);
            finished++;
            float secs;
            string key;
            if (ScBarks.SayTalk(npc, ScBarks.KeysOf("tour.end"), "the tour ends", leader, out key, out secs) != null) lines++;
            ClearLook(t, npc);
            Refollow(npc, t.LeaderId);
            ScVisit.TourDone(npc, leader, "a tour: " + t.Seen + " stop(s) this try, " + SeenOf(t.Id).Count + " kind(s) seen in all"
                             + (t.Skipped > 0 ? ", " + t.Skipped + " out of reach" : "") + ", with " + leader.PlayerDisplayName);
            Forget(t.Id);
        }

        /// <summary>
        /// The tour stops: another try RetrySeconds later (at most MaxTries a session). refollow: she follows her leader again -
        /// only while the tour's Guard order is still hers (the TG1 review's S1: an order given to her stands).
        /// </summary>
        private static void Abort(Tour t, EntityAlive npc, EntityPlayer leader, string why, float now, bool refollow)
        {
            tours.Remove(t.Id);
            aborted++;
            int n;
            tries.TryGetValue(t.Id, out n);
            tries[t.Id] = n + 1;
            retryAt[t.Id] = now + RetrySeconds;
            ClearLook(t, npc);
            bool follow = refollow && npc != null && !npc.IsDead() && (int)npc.Buffs.GetCustomVar("CurrentOrder") == (int)EntityUtilities.Orders.Guard;
            if (follow) Refollow(npc, t.LeaderId);
            ScLog.Out(t.Name + "'s tour of the home stops (" + why + ")" + (follow ? " - she follows " + (leader != null ? leader.PlayerDisplayName : "her leader") + " again" : " - her order stands")
                      + (n + 1 < MaxTries ? "; another try once it is calm" : "; no more tries this session - her look goes the old way") + " (round TG1)");
        }

        /// <summary>
        /// The TG1 review's S2: an error in her tour's tick ends it as Abort does (she follows again, the try counts, so MaxTries
        /// holds) - in its own try; failing that too, the try is counted all the same.
        /// </summary>
        private static void Fail(World w, Tour t, Exception e, float now)
        {
            ScLog.Once("tour-tick", e);
            int n;
            tries.TryGetValue(t.Id, out n);
            try
            {
                EntityAlive npc = w != null ? ScNpc.As(ScNpc.Loaded(w, t.Id)) : null;
                EntityPlayer leader = w != null ? w.GetEntity(t.LeaderId) as EntityPlayer : null;
                Abort(t, npc, leader, "an error: " + e.GetType().Name, now, true);
            }
            catch (Exception e2)
            {
                ScLog.Once("tour-fail", e2);
                tours.Remove(t.Id);
                tries[t.Id] = n + 1;                       // once, whether or not Abort got as far as counting it
                retryAt[t.Id] = now + RetrySeconds;
            }
        }

        /// <summary>She follows her leader again (ScVisit.Hire's shape; her Leader never changed).</summary>
        private static void Refollow(EntityAlive npc, int leaderId)
        {
            if (npc == null || npc.IsDead() || leaderId <= 0) return;
            ScCommunity.DropPath(npc);
            if (npc.Buffs.HasBuff("buffOrderGuard")) npc.Buffs.RemoveBuff("buffOrderGuard");
            npc.Buffs.SetCustomVar("CurrentOrder", (float)EntityUtilities.Orders.Follow);
            ScNpc.SetLeaderAndOwner(npc.entityId, leaderId);
        }

        // ------------------------------------------------------------------ the console ----

        private static string Describe(Tour t)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < t.Stops.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                Stop s = t.Stops[i];
                sb.Append(s.Kind ?? "a plain spot").Append(" at ").Append(Mathf.FloorToInt(s.Stand.x)).Append(' ').Append(Mathf.FloorToInt(s.Stand.y)).Append(' ').Append(Mathf.FloorToInt(s.Stand.z));
            }
            return t.Stops.Count == 0 ? "no stops left (straight back)" : sb.ToString();
        }

        /// <summary>The prospect list's visit line ends with this (ScVisit.Line).</summary>
        internal static string Line()
        {
            return "tours (round TG1): " + (ScConfig.VisitTour ? "on" : "off (VisitTour)") + ", now " + tours.Count + "; this session started " + started + ", done " + finished
                   + ", stopped " + aborted + ", ended with the escort " + dropped + ", stops out of reach " + legsSkipped + ", homes with nothing to tour " + noStops
                   + ", lines " + lines + ", gestures " + clips;
        }

        /// <summary>sc tour: every tour now, where it stands.</summary>
        public static string Status()
        {
            var sb = new StringBuilder(Line());
            float now = Time.time;
            foreach (Tour t in tours.Values)
            {
                sb.Append("\n  ").Append(t.Name).Append(" (").Append(t.Id).Append("): ");
                sb.Append(t.Phase == PhaseStart ? "starting" : t.Phase == PhaseWalk ? "walking to stop " + (t.Index + 1) : t.Phase == PhaseDwell ? "at stop " + (t.Index + 1) : "walking back");
                sb.Append(" of ").Append(t.Stops.Count).Append(", ").Append((now - t.StartedAt).ToString("0")).Append(" s in").Append(t.Bad ? ", bad lines" : "").Append(" - ").Append(Describe(t));
            }
            // the TG1 review: a survivor whose tour waits - why, and for how long (90 s of it gives way to the old look)
            foreach (KeyValuePair<int, float> kv in waitSince)
            {
                string why;
                waitWhy.TryGetValue(kv.Key, out why);
                int n;
                tries.TryGetValue(kv.Key, out n);
                sb.Append("\n  ").Append(kv.Key).Append(": waiting to start - ").Append(why ?? "?").Append(", for ").Append((now - kv.Value).ToString("0"))
                  .Append(" s of ").Append(GiveUpSeconds.ToString("0")).Append(", tries ").Append(n).Append(" of ").Append(MaxTries);
            }
            return sb.ToString();
        }
    }
}
