using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Threading;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round PT1 (play-test fixes 1, navigation fix 1): the cells a member's path never goes through in her community's home zone.
    /// The play-test: a hardware store's storefront, a glass door beside broken store windows. The door stood OPEN and the
    /// members still walked into the window frames and stuck there; with the door taken out they went through the opening.
    /// Vanilla's A* grid gives every Door-tagged block a +2000 link cost whether it is open or shut (AstarVoxelGrid), and a
    /// store window's shape has no "Path solid" (vanilla's shapes.xml comments it out on the windowStore shapes), so the grid
    /// scans the broken frame's colliders, finds room for a node and links it: the planner took the frame.
    ///  - Walls: in each community's home zone (its claim's rectangles, ScZone.ClaimRects), every cell of a store-window frame
    ///    (IsWindowFrame: a shape of the windowStore family, Full or Broken, bulletproof or not, in the Windows category, that
    ///    collides with movement and is not Path solid - never a bare pane, an empty frame or any other window shape; the
    ///    review of PT1 (L1) replayed the first, wider rule over vanilla's config: 2437 block types, among them edge-mounted
    ///    plates, baseboards, blinds and arch clocks; this one: 570, all store windows), and the cell under one only where a
    ///    body could stand there with its head in the frame (air over a floor); and every cell of a closed door the
    ///    community's members may not open (ScDoors.MembersCanOpen: a lock its owner has no right to, or a hatch or
    ///    drawbridge with MembersOpenHatches off). ScStuck's planner postfixes refuse them on the
    ///    paths of that community's members (ScStuck.Refuses), through the same snapshot as round nv1's gaps, swapped whole.
    ///    Strangers, prospects, visitors and enclave people are not walled: the fallback below runs from the members' own
    ///    one-second sample, and nobody else has one.
    ///  - The scan: on the main thread, chunk by chunk with a time budget (ScanBudgetMs a second), every column of the zone
    ///    from y 1 to the column's top block; a block's kind comes from a table built once per world (kinds). A block change in
    ///    a zone (ChunkCluster.OnBlockChangedDelegates, the event vanilla's AstarManager uses: no Harmony target) that puts or
    ///    takes a window or a door - a door opened or shut is one - rescans its chunk and the chunks within 2 blocks first; the
    ///    whole zone is scanned again every RescanSeconds (a lock's rights change with no block change).
    ///  - The fallback: a member's fresh path that some wall refused a step of and that comes back partial (ScBaseAreas
    ///    .PartialRoute, on the loaded path grid: OnGrid) plans without the walls for OffSeconds - a base reachable only through
    ///    a window frame still works as before. Logged once per body a session, then verbose. Game time (Time.time): the
    ///    clock stops while the game is paused (the PT1 review, N3). The investigation's far walk asks it first, before it
    ///    gives up on a partial route (CheckRoute's answer; the review's M1). Round PT2 (the PT1 delta review's MEDIUM: it fired on
    ///    nearly every partial route, a window frame anywhere in the base refusing a step): only when a refused cell lay nearer the
    ///    plan's target than the route's end (WallMargin) - a wall in the way, not one across the base; or (the PT2 review's L1)
    ///    on the third walled partial route in a row to one spot (KeptRunMax), whose way in may be a frame far from the spot.
    /// Host only (the planner runs there). ScConfig.NavWalls false: none.
    /// </summary>
    public static class ScWalls
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private const byte KindWindow = 1, KindDoor = 2;
        /// <summary>Real seconds between two looks at the communities' zones (a home moved, a claim upgraded).</summary>
        private const float SyncSeconds = 10f;
        /// <summary>Real seconds between two full scans of a zone (a lock's rights change with no block change).</summary>
        private const float RescanSeconds = 120f;
        /// <summary>Milliseconds of scanning a second at most (at least one chunk).</summary>
        private const double ScanBudgetMs = 2.0;
        /// <summary>How long a member whose walled route came back partial plans without the walls (real seconds).</summary>
        private const float OffSeconds = 120f;
        /// <summary>A body not looked at for this long (real seconds) is forgotten.</summary>
        private const float BodyForgetSeconds = 300f;
        /// <summary>Round PT2: a refused wall this much farther from the target than the route's end (meters) still counts as nearer
        /// (the node grid's spacing: a door's cell beside the route's last node).</summary>
        private const float WallMargin = 0.5f;
        /// <summary>Round PT2: the refused steps' target and the path's (squared meters apart) are one plan's.</summary>
        private const float TargetMatchSq = 2.25f;
        /// <summary>Round PT2 (the review's L1): this many walled partial routes in a row to one spot (TargetMatchSq) that kept their
        /// walls, and the walls go anyway - the only way in may be a window frame far from where she is going.</summary>
        private const int KeptRunMax = 3;

        private static readonly HashSet<long> NoCells = new HashSet<long>();

        /// <summary>One community's zone: its chunks, the walls found in each, the published set.</summary>
        private sealed class BaseWalls
        {
            public int Cid;
            public Vector3i Home;
            public readonly List<int[]> Rects = new List<int[]>();
            public int XMin, XMax, ZMin, ZMax;
            public readonly List<long> Chunks = new List<long>();
            /// <summary>Chunk key -> its wall cells, sorted (Key).</summary>
            public readonly Dictionary<long, long[]> Found = new Dictionary<long, long[]>();
            public readonly Queue<long> Todo = new Queue<long>();
            public readonly HashSet<long> Queued = new HashSet<long>();
            /// <summary>Chunks a block change asked for: scanned before Todo.</summary>
            public readonly List<long> Urgent = new List<long>();
            /// <summary>Chunks not loaded at their last scan: queued again at the next sync.</summary>
            public readonly HashSet<long> Missing = new HashSet<long>();
            /// <summary>The published set: never changed once published (read on the path finder's threads).</summary>
            public HashSet<long> Cells = NoCells;
            public bool Changed;
            public float NextFull;
            public int WindowCells, DoorCells, Scans;
        }

        /// <summary>A member body's state: refused steps (counted on the path finder's threads), the fallback.</summary>
        internal sealed class Body
        {
            public int Refused;
            public GamePath.PathEntity Seen;
            public int RefusedAtSeen;
            public float OffUntil = -1f, LastLook;
            public bool OffApplied;
            /// <summary>
            /// Round PT2 (the PT1 delta review's MEDIUM): what the refused steps of her plans tell CheckRoute - the target of the
            /// plan last refused a step (world), the smallest squared distance from a refused cell to it, whether any was noted
            /// (NearAny), and whether a step was refused on a plan whose target cannot be read (NearOther: a multi-target path).
            /// Written on the path finder's threads, read and cleared on the main thread, all under lock(this).
            /// </summary>
            public Vector3 NearTarget;
            public float NearSq = float.MaxValue;
            public bool NearAny, NearOther;
            /// <summary>Round PT2 (the review's L1): the spot the last walled partial routes that kept their walls went to, and how
            /// many in a row (a route that reaches its end starts again). Main thread.</summary>
            public Vector3 KeptTo;
            public int KeptRun;
        }

        /// <summary>What a body's snapshot entry holds: its community's published set and its own state.</summary>
        internal sealed class Use
        {
            public HashSet<long> Cells;
            public Body Body;
        }

        private static readonly Dictionary<int, BaseWalls> bases = new Dictionary<int, BaseWalls>();
        private static readonly Dictionary<int, Body> bodies = new Dictionary<int, Body>();
        private static readonly HashSet<int> fallbackLogged = new HashSet<int>();
        private static readonly HashSet<int> anywayLogged = new HashSet<int>();   // round PT2 (the review's L1): logged once per body too
        private static readonly List<Vector3i> pending = new List<Vector3i>();
        private static readonly List<Vector3i> drained = new List<Vector3i>();
        private static readonly List<long> found = new List<long>(256);
        private static readonly List<int[]> rectScratch = new List<int[]>();
        private static readonly List<int> idScratch = new List<int>();
        private static readonly Dictionary<long, bool> doorMemo = new Dictionary<long, bool>();
        private static readonly Stopwatch watch = new Stopwatch();
        private static byte[] kinds;
        private static int kindWindows, kindDoors;
        private static ChunkCluster hooked;
        private static float nextSync;
        private static int roundRobin;
        private static int refusedTotal, fallbacks;

        // ------------------------------------------------------------------ the keys ----

        /// <summary>A cell as one number: x and z within a million either way, y 0-1023.</summary>
        internal static long Key(int x, int y, int z)
        {
            return ((long)(x + 1048576) << 31) | ((long)(z + 1048576) << 10) | (long)(y & 1023);
        }

        private static long ChunkKey(int cx, int cz) { return ((long)cx << 32) | (uint)cz; }

        private static Vector3i Cell(long k)
        {
            return new Vector3i((int)(k >> 31) - 1048576, (int)(k & 1023), (int)((k >> 10) & 0x1FFFFF) - 1048576);
        }

        // ------------------------------------------------------------------ the reads (ScStuck) ----

        /// <summary>Community cid has walls published (a body of it changes the planner's list).</summary>
        internal static bool Has(int cid)
        {
            BaseWalls b;
            return cid >= 0 && bases.TryGetValue(cid, out b) && b.Cells.Count > 0;
        }

        /// <summary>Any community has walls published.</summary>
        internal static bool Any
        {
            get
            {
                foreach (var kv in bases) if (kv.Value.Cells.Count > 0) return true;
                return false;
            }
        }

        /// <summary>
        /// ScStuck.RebuildPlanner: the snapshot entry for member body id of community cid - null with no walls there, or while
        /// her route fell back to the unwalled plan (OffUntil). Main thread.
        /// </summary>
        internal static Use UseFor(int id, int cid, float now)
        {
            BaseWalls b;
            if (cid < 0 || !bases.TryGetValue(cid, out b) || b.Cells.Count == 0) return null;
            Body s = BodyOf(id);
            s.OffApplied = Time.time < s.OffUntil;              // game time: paused with the game (the PT1 review, N3)
            if (s.OffApplied) return null;
            return new Use { Cells = b.Cells, Body = s };
        }

        /// <summary>The walls' bounds in graph space (mm, origin o): every zone with walls, x and z.</summary>
        internal static void GraphBounds(Vector3 o, out int minX, out int maxX, out int minZ, out int maxZ)
        {
            int x0 = int.MaxValue, x1 = int.MinValue, z0 = int.MaxValue, z1 = int.MinValue;
            foreach (var kv in bases)
            {
                BaseWalls b = kv.Value;
                if (b.Cells.Count == 0) continue;
                x0 = Math.Min(x0, b.XMin);
                x1 = Math.Max(x1, b.XMax + 1);
                z0 = Math.Min(z0, b.ZMin);
                z1 = Math.Max(z1, b.ZMax + 1);
            }
            if (x0 > x1) { minX = minZ = int.MaxValue; maxX = maxZ = int.MinValue; return; }
            minX = Mathf.FloorToInt((x0 - o.x) * 1000f) - 1;
            maxX = Mathf.CeilToInt((x1 - o.x) * 1000f) + 1;
            minZ = Mathf.FloorToInt((z0 - o.z) * 1000f) - 1;
            maxZ = Mathf.CeilToInt((z1 - o.z) * 1000f) + 1;
        }

        /// <summary>
        /// On the path finder's threads (ScStuck.Refuses): a step into one of her walls - counted on her body. Round PT2: and how near
        /// the refused cell is to the plan's target (path: the planner's own; node: the step's graph position; ox, oy, oz: the
        /// snapshot's origin, which turns both into world positions).
        /// </summary>
        internal static bool Refuses(Use u, int x, int y, int z, Pathfinding.Path path, Pathfinding.Int3 node, float ox, float oy, float oz)
        {
            if (u == null || u.Cells == null || !u.Cells.Contains(Key(x, y, z))) return false;
            Interlocked.Increment(ref u.Body.Refused);
            Interlocked.Increment(ref refusedTotal);
            Note(u.Body, path, node, ox, oy, oz);
            return true;
        }

        /// <summary>
        /// Round PT2: a refused step's distance to its plan's target, kept as the smallest for that target (a plan to a new target
        /// starts again). A single-target plan (ABPath; vanilla's ASPPathFinder.Calculate builds one for every walk to a point)
        /// reads its target from originalEndPoint, as the finder's own OnPathFinished does; any other kind is only flagged.
        /// </summary>
        private static void Note(Body b, Pathfinding.Path path, Pathfinding.Int3 node, float ox, float oy, float oz)
        {
            if (b == null) return;
            Pathfinding.ABPath ab = path as Pathfinding.ABPath;
            if (ab == null || ab is Pathfinding.MultiTargetPath)
            {
                lock (b) b.NearOther = true;
                return;
            }
            Vector3 e = ab.originalEndPoint;
            var t = new Vector3(e.x + ox, e.y + oy, e.z + oz);
            float dx = node.x * 0.001f + ox - t.x, dy = node.y * 0.001f + oy - t.y, dz = node.z * 0.001f + oz - t.z;
            float d = dx * dx + dy * dy + dz * dz;
            lock (b)
            {
                if (!b.NearAny || (b.NearTarget - t).sqrMagnitude > 0.0001f)
                {
                    b.NearAny = true;
                    b.NearTarget = t;
                    b.NearSq = d;
                }
                else if (d < b.NearSq) b.NearSq = d;
            }
        }

        private static Body BodyOf(int id)
        {
            Body s;
            if (!bodies.TryGetValue(id, out s)) bodies[id] = s = new Body();
            s.LastLook = Time.time;
            return s;
        }

        // ------------------------------------------------------------------ the fallback (ScStuck.NoteBody) ----

        /// <summary>
        /// A member body of community cid, once a second (ScStuck.NoteBody): her fresh path, once - when a wall refused a step
        /// while it was planned and it comes back partial on the loaded path grid, she plans without the walls for OffSeconds
        /// (the path dropped, the planner's list built again at once). True when it did (the PT1 review, M1: the investigation's
        /// far walk asks first, ScStuck.WallsFallBack, before it gives up on a partial route). Main thread.
        /// </summary>
        internal static bool CheckRoute(EntityAlive npc, int cid)
        {
            try
            {
                if (npc == null || cid < 0 || !Has(cid)) return false;
                Body s = BodyOf(npc.entityId);
                GamePath.PathNavigate nav = npc.getNavigator();
                GamePath.PathEntity path = nav != null ? nav.getPath() : null;
                if (path == null || path.isFinished() || ReferenceEquals(path, s.Seen) || ScCommunity.PathPending(npc)) return false;
                int refused = Volatile.Read(ref s.Refused);
                bool walled = refused != s.RefusedAtSeen;
                s.Seen = path;
                s.RefusedAtSeen = refused;
                // round PT2: what this plan's refused steps noted, read and cleared (each fresh path is judged once)
                bool nearAny, nearOther;
                Vector3 nearTarget;
                float nearSq;
                lock (s)
                {
                    nearAny = s.NearAny;
                    nearOther = s.NearOther;
                    nearTarget = s.NearTarget;
                    nearSq = s.NearSq;
                    s.NearAny = s.NearOther = false;
                    s.NearSq = float.MaxValue;
                }
                float now = Time.time;                                   // game time (the PT1 review, N3)
                bool partial = ScBaseAreas.PartialRoute(path.toPos, path.toPos, path.rawEndPos);
                if (!partial) s.KeptRun = 0;                              // the review's L1: a route that gets there ends a run
                if (!walled || s.OffApplied || now < s.OffUntil || !ScStuck.Refusable(nav, path)) return false;
                if (!partial) return false;
                if (!ScBaseAreas.OnGrid(npc.position, path.toPos, path.rawEndPos)) return false;
                string anyway = null;
                // round PT2 (the PT1 delta review's MEDIUM): a partial route falls back only when a wall was what stopped it - a
                // refused cell nearer the target than where the route ends (WallMargin for the node grid's spacing). A wall far
                // from the target (a window frame across the base) left the route partial for some other reason: the walls stay.
                // A plan whose target could not be read (NearOther) falls back as before PT2.
                if (!nearOther)
                {
                    float endD = Vector3.Distance(path.rawEndPos, path.toPos);
                    bool ours = nearAny && (nearTarget - path.toPos).sqrMagnitude <= TargetMatchSq;
                    if (!ours || Mathf.Sqrt(nearSq) >= endD + WallMargin)
                    {
                        // the review's L1: walled routes to one spot that keep stopping short - the way in may be a frame far from
                        // the spot (a target by the back wall, the only way in a store window at the front): the third goes anyway
                        if (s.KeptRun > 0 && (s.KeptTo - path.toPos).sqrMagnitude <= TargetMatchSq) s.KeptRun++;
                        else { s.KeptRun = 1; s.KeptTo = path.toPos; }
                        if (s.KeptRun < KeptRunMax)
                        {
                            ScStuck.Count(ours ? "walls: a partial route kept its walls (none refused nearer its target)"
                                               : "walls: a partial route kept its walls (no refused step of this plan)");
                            ScLog.Verbose(ScCommunity.DisplayName(npc) + "'s route ends at " + Where(path.rawEndPos) + ", short of " + Where(path.toPos)
                                          + (ours ? " - the nearest refused wall was " + Mathf.Sqrt(nearSq).ToString("0.#", Inv) + " m from the target, the route's end "
                                                    + endD.ToString("0.#", Inv) + " m" : " - no wall refused a step of this plan")
                                          + ": the walls stay (" + s.KeptRun + " in a row to that spot; round PT2)");
                            return false;
                        }
                        ScStuck.Count("walls: " + KeptRunMax + " walled routes in a row stopped short of one spot - the walls went anyway");
                        anyway = "; " + KeptRunMax + " walled routes in a row stopped short of that spot, no wall in the way near it - round PT2";
                    }
                }
                s.KeptRun = 0;
                s.OffUntil = now + OffSeconds;
                fallbacks++;
                ScStuck.Count("walls: a walled route came back partial");
                string line = ScCommunity.DisplayName(npc) + "'s route with the window frames and the doors " + ScRetreat.She(npc) + " cannot open walled ends at "
                              + Where(path.rawEndPos) + ", short of " + Where(path.toPos) + " - " + ScRetreat.She(npc) + " plans without those walls for "
                              + OffSeconds.ToString("0", Inv) + " s (a way in only through a window frame; round PT1" + (anyway ?? "") + ")";
                if (anyway != null ? anywayLogged.Add(npc.entityId) : fallbackLogged.Add(npc.entityId)) ScLog.Out(line);
                else ScLog.Verbose(line);
                ScStuck.PlannerNow();
                ScCommunity.DropPath(npc);
                return true;
            }
            catch (Exception e)
            {
                ScLog.Once("walls-route", e);
                return false;
            }
        }

        private static string Where(Vector3 p)
        {
            return p.x.ToString("0.#", Inv) + " " + p.y.ToString("0.#", Inv) + " " + p.z.ToString("0.#", Inv);
        }

        // ------------------------------------------------------------------ the scan (ScStuck.GapTick, once a second) ----

        /// <summary>Once a second from ScStuck.GapTick (host): the zones, the block changes, a budget of chunks, the published sets.</summary>
        internal static void Tick(World w)
        {
            try
            {
                if (w == null) return;
                float now = Time.time;                                   // game time: the clocks stop with a pause (the PT1 review, N3)
                if (!ScConfig.NavWalls)
                {
                    if (bases.Count > 0) { bases.Clear(); ScStuck.PlannerDirty(); }
                    return;
                }
                Hook(w);
                if (kinds == null) kinds = BuildKinds();
                if (kinds == null) return;
                if (now >= nextSync) Sync(now);
                Drain();
                Scan(w, now);
                foreach (var kv in bases)
                {
                    BaseWalls b = kv.Value;
                    if (!b.Changed) continue;
                    b.Changed = false;
                    Publish(b);
                    ScStuck.PlannerDirty();
                }
                // a body whose fallback ran out: the walls again (the planner's list built again)
                idScratch.Clear();
                foreach (var kv in bodies)
                {
                    Body s = kv.Value;
                    if (s.OffApplied && now >= s.OffUntil) { s.OffApplied = false; ScStuck.PlannerDirty(); }
                    if (now - s.LastLook > BodyForgetSeconds) idScratch.Add(kv.Key);
                }
                for (int i = 0; i < idScratch.Count; i++) bodies.Remove(idScratch[i]);
                idScratch.Clear();
            }
            catch (Exception e)
            {
                ScLog.Once("walls-tick", e);
            }
        }

        /// <summary>The communities' zones now: a new or moved home (or a changed claim) starts its scan again; one gone goes.</summary>
        private static void Sync(float now)
        {
            nextSync = now + SyncSeconds;
            idScratch.Clear();
            IReadOnlyList<CommunityState> all = ScCommunities.All;
            for (int i = 0; i < all.Count; i++)
            {
                CommunityState cs = all[i];
                Community c = cs != null ? cs.Community : null;
                if (c == null || !c.HasHome) continue;
                idScratch.Add(cs.Id);
                rectScratch.Clear();
                ScZone.ClaimRects(c.Home, rectScratch);
                BaseWalls b;
                if (!bases.TryGetValue(cs.Id, out b) || b.Home != c.Home || !SameRects(b.Rects, rectScratch))
                {
                    bool had = b != null && b.Cells.Count > 0;
                    b = new BaseWalls { Cid = cs.Id, Home = c.Home };
                    b.Rects.AddRange(rectScratch);
                    Bounds(b);
                    bases[cs.Id] = b;
                    for (int k = 0; k < b.Chunks.Count; k++) Enqueue(b, b.Chunks[k]);
                    b.NextFull = now + RescanSeconds;
                    if (had) ScStuck.PlannerDirty();
                    ScLog.Verbose("walls: community " + cs.Id + "'s zone at " + c.Home + " - " + b.Chunks.Count + " chunk(s) to scan for window frames and doors (round PT1)");
                    continue;
                }
                if (now >= b.NextFull)
                {
                    b.NextFull = now + RescanSeconds;
                    for (int k = 0; k < b.Chunks.Count; k++) Enqueue(b, b.Chunks[k]);
                }
                else if (b.Missing.Count > 0)
                {
                    foreach (long ck in b.Missing) Enqueue(b, ck);
                }
            }
            List<int> gone = null;
            foreach (var kv in bases) if (!idScratch.Contains(kv.Key)) (gone ?? (gone = new List<int>())).Add(kv.Key);
            if (gone != null)
            {
                foreach (int id in gone) bases.Remove(id);
                ScStuck.PlannerDirty();
            }
            idScratch.Clear();
            rectScratch.Clear();
        }

        private static bool SameRects(List<int[]> a, List<int[]> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
                for (int k = 0; k < 4; k++)
                    if (a[i][k] != b[i][k]) return false;
            return true;
        }

        private static void Bounds(BaseWalls b)
        {
            b.XMin = b.ZMin = int.MaxValue;
            b.XMax = b.ZMax = int.MinValue;
            foreach (int[] r in b.Rects)
            {
                b.XMin = Math.Min(b.XMin, r[0]);
                b.XMax = Math.Max(b.XMax, r[1]);
                b.ZMin = Math.Min(b.ZMin, r[2]);
                b.ZMax = Math.Max(b.ZMax, r[3]);
            }
            b.Chunks.Clear();
            if (b.XMin > b.XMax) return;
            var seen = new HashSet<long>();
            foreach (int[] r in b.Rects)
                for (int cx = r[0] >> 4; cx <= r[1] >> 4; cx++)
                    for (int cz = r[2] >> 4; cz <= r[3] >> 4; cz++)
                        if (seen.Add(ChunkKey(cx, cz))) b.Chunks.Add(ChunkKey(cx, cz));
        }

        private static void Enqueue(BaseWalls b, long ck)
        {
            if (b.Queued.Add(ck)) b.Todo.Enqueue(ck);
        }

        private static bool InRects(List<int[]> rects, int x, int z)
        {
            for (int i = 0; i < rects.Count; i++)
            {
                int[] r = rects[i];
                if (x >= r[0] && x <= r[1] && z >= r[2] && z <= r[3]) return true;
            }
            return false;
        }

        /// <summary>The block changes since the last tick: each zone that holds one rescans the chunks within 2 blocks of it first.</summary>
        private static void Drain()
        {
            drained.Clear();
            lock (pending)
            {
                if (pending.Count == 0) return;
                drained.AddRange(pending);
                pending.Clear();
            }
            foreach (var kv in bases)
            {
                BaseWalls b = kv.Value;
                for (int i = 0; i < drained.Count; i++)
                {
                    Vector3i p = drained[i];
                    if (p.x < b.XMin - 2 || p.x > b.XMax + 2 || p.z < b.ZMin - 2 || p.z > b.ZMax + 2) continue;
                    for (int dx = -2; dx <= 2; dx += 2)
                        for (int dz = -2; dz <= 2; dz += 2)
                        {
                            long ck = ChunkKey((p.x + dx) >> 4, (p.z + dz) >> 4);
                            if (!b.Urgent.Contains(ck) && b.Chunks.Contains(ck)) b.Urgent.Add(ck);
                        }
                }
            }
            drained.Clear();
        }

        /// <summary>The chunks due, within the budget: every zone's urgent ones first, then one zone after another.</summary>
        private static void Scan(World w, float now)
        {
            watch.Reset();
            watch.Start();
            doorMemo.Clear();
            bool any = false;
            foreach (var kv in bases)
            {
                BaseWalls b = kv.Value;
                while (b.Urgent.Count > 0 && (!any || watch.Elapsed.TotalMilliseconds < ScanBudgetMs))
                {
                    long ck = b.Urgent[0];
                    b.Urgent.RemoveAt(0);
                    ScanChunk(w, b, ck);
                    any = true;
                }
            }
            if (bases.Count == 0) { watch.Stop(); return; }
            var ids = new List<int>(bases.Keys);
            for (int pass = 0; pass < ids.Count; pass++)
            {
                BaseWalls b = bases[ids[(roundRobin + pass) % ids.Count]];
                while (b.Todo.Count > 0 && (!any || watch.Elapsed.TotalMilliseconds < ScanBudgetMs))
                {
                    long ck = b.Todo.Dequeue();
                    b.Queued.Remove(ck);
                    ScanChunk(w, b, ck);
                    any = true;
                }
                if (watch.Elapsed.TotalMilliseconds >= ScanBudgetMs) { roundRobin = (roundRobin + pass) % ids.Count; break; }
            }
            watch.Stop();
            doorMemo.Clear();
        }

        /// <summary>One chunk of a zone: its wall cells now (Found); a change marks the zone (Changed). A chunk not loaded is retried at the next sync.</summary>
        private static void ScanChunk(World w, BaseWalls b, long ck)
        {
            int cx = (int)(ck >> 32), cz = (int)ck;
            Chunk c = w.GetChunkSync(cx, cz) as Chunk;
            if (c == null) { b.Missing.Add(ck); return; }
            b.Missing.Remove(ck);
            b.Scans++;
            found.Clear();
            byte[] k = kinds;
            int x0 = cx << 4, z0 = cz << 4;
            for (int lx = 0; lx < 16; lx++)
            {
                for (int lz = 0; lz < 16; lz++)
                {
                    int wx = x0 + lx, wz = z0 + lz;
                    if (!InRects(b.Rects, wx, wz)) continue;
                    int top = Math.Min(253, c.GetHeight(lx, lz) + 1);
                    for (int y = 1; y <= top; y++)
                    {
                        if ((y & 3) == 0 && c.IsEmptyLayer(y >> 2)) { y += 3; continue; }
                        int id = c.GetBlockId(lx, y, lz);
                        if (id <= 0 || id >= k.Length) continue;
                        byte kind = k[id];
                        if (kind == 0) continue;
                        if (kind == KindWindow)
                        {
                            found.Add(Key(wx, y, wz));
                            // the cell under it only where a body could stand there with its head in the frame: air over a
                            // floor (the PT1 review, L1 - under a frame on a wall or a sill, or under another frame, nothing)
                            if (y >= 2 && c.GetBlockId(lx, y - 1, lz) == 0 && c.GetBlockId(lx, y - 2, lz) != 0) found.Add(Key(wx, y - 1, wz));
                        }
                        else if (DoorWalled(w, b.Cid, new Vector3i(wx, y, wz))) found.Add(Key(wx, y, wz) | DoorBit);
                    }
                }
            }
            long[] arr = found.Count == 0 ? NoKeys : found.ToArray();
            if (arr.Length > 1) Array.Sort(arr);
            found.Clear();
            long[] old;
            if (b.Found.TryGetValue(ck, out old) && SameKeys(old, arr)) return;
            b.Found[ck] = arr;
            b.Changed = true;
        }

        /// <summary>Marks a door's cell in Found (for the counts only; Publish strips it).</summary>
        private const long DoorBit = 1L << 62;
        private static readonly long[] NoKeys = new long[0];

        private static bool SameKeys(long[] a, long[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        /// <summary>A door's cell is a wall: the door is shut and the community's members may not open it (one look per door a scan).</summary>
        private static bool DoorWalled(World w, int cid, Vector3i pos)
        {
            TileEntityComposite te;
            TEFeatureDoor door;
            Vector3i at;
            if (!ScDoors.FindDoor(w, pos, out te, out door, out at)) return false;
            bool walled;
            long key = Key(at.x, at.y, at.z) | ((long)(cid & 1023) << 52);     // a door is looked at once per community and scan
            if (doorMemo.TryGetValue(key, out walled)) return walled;
            walled = !door.IsOpen() && !ScDoors.MembersCanOpen(w, te, door, at, cid);
            doorMemo[key] = walled;
            return walled;
        }

        /// <summary>The zone's published set from its chunks (a new set: the old one may be in use on the path finder's threads).</summary>
        private static void Publish(BaseWalls b)
        {
            var cells = new HashSet<long>();
            int windows = 0, doors = 0;
            foreach (var kv in b.Found)
            {
                long[] arr = kv.Value;
                for (int i = 0; i < arr.Length; i++)
                {
                    long key = arr[i];
                    if ((key & DoorBit) != 0) { doors++; key &= ~DoorBit; }
                    else windows++;
                    cells.Add(key);
                }
            }
            b.WindowCells = windows;
            b.DoorCells = doors;
            b.Cells = cells.Count == 0 ? NoCells : cells;
        }

        // ------------------------------------------------------------------ the block table and the event ----

        /// <summary>Each block id's kind (window frame, door, else 0), built once per world once the blocks are loaded.</summary>
        private static byte[] BuildKinds()
        {
            Block[] list = Block.list;
            if (list == null) return null;
            var k = new byte[list.Length];
            kindWindows = kindDoors = 0;
            for (int i = 1; i < list.Length; i++)
            {
                Block b = list[i];
                if (b == null) continue;
                try
                {
                    if (b.HasTag(BlockTags.Door) && b is BlockCompositeTileEntity) { k[i] = KindDoor; kindDoors++; continue; }
                    if (IsWindowFrame(b)) { k[i] = KindWindow; kindWindows++; }
                }
                catch (Exception e)
                {
                    ScLog.Once("walls-kind", e);
                }
            }
            ScLog.Verbose("walls: " + kindWindows + " window frame block type(s) and " + kindDoors + " door block type(s) known (round PT1)");
            return k;
        }

        /// <summary>
        /// A window frame that stops a body: Windows shape category, or "window" in the block's or its shape's name - never a
        /// trim (they frame doorways), never Path solid (the grid keeps that out already), and it collides with movement (a
        /// curtain does not).
        /// </summary>
        internal static bool IsWindowFrame(Block b)
        {
            if (b == null || b.PathType == 1 || !b.IsCollideMovement || b.HasTag(BlockTags.Door)) return false;
            if (b.shape != null && b.shape.IsTerrain()) return false;
            // the PT1 review (L1): the store-window frames only - a shape helper's windowStore* shape (Full or Broken, bulletproof
            // or not, corner and wedge pieces), never a bare pane (windowStorePane*) or an empty frame (windowStore*Empty*)
            string shape = b.GetAutoShapeShapeName() ?? "";
            if (!shape.StartsWith("windowStore", StringComparison.OrdinalIgnoreCase) || Contains(shape, "Pane") || Contains(shape, "Empty")) return false;
            if (b.ShapeCategories == null) return false;
            foreach (ShapesFromXml.ShapeCategory c in b.ShapeCategories)
                if (c != null && string.Equals(c.Name, "Windows", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static bool Contains(string s, string part)
        {
            return s.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void Hook(World w)
        {
            ChunkCluster cc = w.ChunkCache;
            if (ReferenceEquals(cc, hooked)) return;
            Unhook();
            hooked = cc;
            if (cc != null) cc.OnBlockChangedDelegates += OnBlockChanged;
        }

        private static void Unhook()
        {
            if (hooked == null) return;
            try { hooked.OnBlockChangedDelegates -= OnBlockChanged; }
            catch (Exception e) { ScLog.Once("walls-unhook", e); }
            hooked = null;
        }

        /// <summary>ChunkCluster.OnBlockChangedDelegates: a window or a door put, taken, opened or shut - its chunk is rescanned at the next tick.</summary>
        private static void OnBlockChanged(Vector3i pos, BlockValue bvOld, sbyte densOld, TextureFullArray texOld, BlockValue bvNew)
        {
            try
            {
                byte[] k = kinds;
                if (k == null || bases.Count == 0) return;
                int a = bvOld.type, b = bvNew.type;
                bool relevant = (a > 0 && a < k.Length && k[a] != 0) || (b > 0 && b < k.Length && k[b] != 0);
                if (!relevant) return;
                lock (pending) { if (pending.Count < 4096) pending.Add(pos); }
            }
            catch
            {
                // never throw into the game's block change
            }
        }

        // ------------------------------------------------------------------ console and reset ----

        /// <summary>sc xnpc's and sc stuck's line: the walls now.</summary>
        internal static string Report()
        {
            if (!ScConfig.NavWalls) return "off (NavWalls false)";
            var sb = new StringBuilder();
            foreach (var kv in bases)
            {
                BaseWalls b = kv.Value;
                // the PT1 review (N2): a chunk not loaded is queued again, so Todo and Missing overlap - count the scanned ones
                int done = 0;
                foreach (long ck in b.Chunks) if (b.Found.ContainsKey(ck) && !b.Missing.Contains(ck)) done++;
                sb.Append(sb.Length > 0 ? "; " : "").Append("community ").Append(kv.Key).Append(": ").Append(b.Cells.Count).Append(" cell(s) (")
                  .Append(b.WindowCells).Append(" window frame, ").Append(b.DoorCells).Append(" door), ").Append(done)
                  .Append(" of ").Append(b.Chunks.Count).Append(" chunk(s) scanned").Append(b.Missing.Count > 0 ? ", " + b.Missing.Count + " not loaded" : "");
            }
            int off = 0;
            float now = Time.time;
            foreach (var kv in bodies) if (now < kv.Value.OffUntil) off++;
            return (sb.Length == 0 ? "no community zone scanned yet" : sb.ToString()) + "; steps refused " + Volatile.Read(ref refusedTotal)
                   + ", walled routes that fell back " + fallbacks + (off > 0 ? " (" + off + " body/bodies planning without them now)" : "")
                   + "; block types: " + kindWindows + " window frame, " + kindDoors + " door";
        }

        /// <summary>sc stuck walls: the report, then the wall cells within r meters of p (at most max), nearest first.</summary>
        internal static void ListNear(Vector3 p, float r, int max, List<string> lines)
        {
            lines.Add("walls (round PT1): " + Report());
            var near = new List<KeyValuePair<float, string>>();
            foreach (var kv in bases)
            {
                foreach (var ch in kv.Value.Found)
                {
                    long[] arr = ch.Value;
                    for (int i = 0; i < arr.Length; i++)
                    {
                        bool door = (arr[i] & DoorBit) != 0;
                        Vector3i c = Cell(arr[i] & ~DoorBit);
                        float d = Vector3.Distance(p, new Vector3(c.x + 0.5f, c.y, c.z + 0.5f));
                        if (d > r) continue;
                        BlockValue bv = GameManager.Instance.World.GetBlock(c);
                        string what = door ? "a shut door its members may not open" : bv.isair ? "under a window frame" : "a window frame";
                        Block blk = bv.Block;
                        near.Add(new KeyValuePair<float, string>(d, c + " " + what + (blk != null && !bv.isair ? " (" + blk.GetBlockName() + ")" : "") + ", " + d.ToString("0.0", Inv) + " m"));
                    }
                }
            }
            near.Sort((x, y) => x.Key.CompareTo(y.Key));
            for (int i = 0; i < near.Count && i < max; i++) lines.Add(near[i].Value);
            if (near.Count == 0) lines.Add("no wall cell within " + r.ToString("0", Inv) + " m of you");
            else if (near.Count > max) lines.Add("... " + (near.Count - max) + " more within " + r.ToString("0", Inv) + " m");
        }

        /// <summary>Per world (ScStuck.Reset): every zone, body and count goes; the block table is built again.</summary>
        internal static void Reset()
        {
            Unhook();
            bases.Clear();
            bodies.Clear();
            fallbackLogged.Clear();
            anywayLogged.Clear();
            lock (pending) pending.Clear();
            drained.Clear();
            doorMemo.Clear();
            kinds = null;
            kindWindows = kindDoors = 0;
            nextSync = 0f;
            roundRobin = 0;
            refusedTotal = fallbacks = 0;
        }
    }
}
