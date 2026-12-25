#if SC_V34
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using GamePath;
using Pathfinding;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>Round EV3: a home's gate, as a stranger on foot finds it (ScEventGate).</summary>
    internal sealed class EvGate
    {
        /// <summary>The land claim it was looked for, and when (real time).</summary>
        public Vector3i Home;
        public float At;
        /// <summary>Somebody can walk in; else why not.</summary>
        public bool Found;
        public string Why = "";
        /// <summary>The door there (its parent block). HasDoor false: an open home, with nothing to knock at.</summary>
        public bool HasDoor;
        public Vector3i Door;
        /// <summary>The doorway, and the spots right before and right behind it.</summary>
        public Vector3 DoorAt, Outer, Inner;
        /// <summary>Where a stranger comes from, outside the home; where they call from; where a guest spends the night.</summary>
        public Vector3 From, Call, Floor;
        /// <summary>The whole way: From, the doorway, a spot in the middle of the home.</summary>
        public List<Vector3> Way = new List<Vector3>();
        /// <summary>The last step of the way that is still outside.</summary>
        public int Edge;
        /// <summary>How many of the ways in lead through it, of how many.</summary>
        public int Through, Ways;
    }

    /// <summary>
    /// Round EV3 (research/events/R3_KNOCK.md): where a stranger comes to a home. SC knows no "gate", and a home has no sign that says
    /// which of its doors people use - so the game's own path finder is asked: from twelve spots all round, beyond the zone, to a spot
    /// in the middle of the home, through doors that stand open or that the community may open (ScDoors.MembersCanOpen), breaking
    /// nothing, climbing nothing. The door most of these ways lead through first is the gate. No way in at all (a sealed base, a ladder):
    /// no gate, and nobody comes. A few seconds' work, done when an event asks for it, and good for ten minutes.
    /// Per community, in its scope; host only, main thread (the path finder answers there).
    /// </summary>
    internal static class ScEventGate
    {
        private const float FreshSeconds = 600f, AgainSeconds = 90f, ReadySeconds = 5f, GiveUpSeconds = 60f;
        /// <summary>The spots all round: how many, and how far beyond the zone.</summary>
        private const int Spots = 12;
        private const float Beyond = 7f;
        /// <summary>The path grid it needs is its own, centered on the claim: larger than a player's (76), so the game never merges the two.</summary>
        private const int LeastGrid = 80, MostGrid = 112, AskedAtOnce = 3;
        /// <summary>What a shut door costs a search is what it would take to break it - a vault door as much as a hundred meters. Not so here: a stronger door is no farther.</summary>
        private const float DoorCost = 0.2f;
        /// <summary>They call from this far before the door; a guest's floor is this far behind it.</summary>
        private const float CallFrom = 3f, CallTo = 8f, FloorFrom = 3.5f, FloorTo = 10f;
        /// <summary>A roof over so many steps before a door is a porch; over more, with walls in so many of the eight directions, it is a room.</summary>
        private const int Porch = 5, RoomWalls = 4;

        private sealed class Route
        {
            public List<Vector3> Way;
            public float Length;
            public int DoorIndex = -1;
            public Vector3i Door;
            /// <summary>So many steps lead through the home already before its door - in by a hole in the wall, an open garage: that is no front door. 0: the door is one (a porch before it is none).</summary>
            public int Inside;
        }

        private sealed class State
        {
            public EvGate Gate;
            public bool Looking;
            public float Since;
            public int Turn, Size, In, Next, Out;
            public List<Vector3> Outs, Ins;
            /// <summary>The cells of the doors the community may open, and of those without a lock on: what a guest may open as well.</summary>
            public HashSet<Vector3i> Doors, Free;
            public readonly List<Route> Routes = new List<Route>();
            /// <summary>The gate found, while the guest's floor is still looked for.</summary>
            public EvGate Nearly;
            public List<Vector3> Floors;
        }

        private static readonly ScHomeState<State> homes = new ScHomeState<State>();

        internal static void Reset() { homes.Reset(); }

        /// <summary>The gate of the home of the community in scope, or null: not looked for yet, too long ago (walls come and go: an event wants one it has just seen), or its door is gone.</summary>
        internal static EvGate Known(float fresh = FreshSeconds)
        {
            EvGate g = homes.Current.Gate;
            World w = ScCommunity.World;
            if (g == null || w == null || !ScZone.HasHome || g.Home != ScZone.Home) return null;
            float age = Time.unscaledTime - g.At;
            if (age < 0f || age > (g.Found ? fresh : AgainSeconds)) return null;
            TileEntityComposite te;
            TEFeatureDoor door;
            Vector3i at;
            if (g.HasDoor && ScZone.IsLoaded(g.Door) && (!ScDoors.FindDoor(w, g.Door, out te, out door, out at) || at != g.Door)) return null;
            return g;
        }

        /// <summary>Look for it, unless it is known or being looked for.</summary>
        internal static void Want(bool again = false, float fresh = FreshSeconds)
        {
            State s = homes.Current;
            if (s.Looking || !ScZone.HasHome || (!again && Known(fresh) != null)) return;
            s.Looking = true;
            s.Since = Time.unscaledTime;
            s.Turn++;
            s.In = s.Next = s.Out = 0;
            s.Outs = s.Ins = s.Floors = null;
            s.Doors = s.Free = null;
            s.Nearly = null;
            s.Routes.Clear();
        }

        internal static bool Looking { get { return homes.Current.Looking; } }

        /// <summary>Is this the community's own door, or one anybody may open - and no hatch or drawbridge? The gate's, now.</summary>
        internal static bool Opens(EvGate g)
        {
            if (g == null || !g.HasDoor) return false;
            TileEntityComposite te;
            TEFeatureDoor door;
            Vector3i at;
            World w = ScCommunity.World;
            return w != null && ScDoors.FindDoor(w, g.Door, out te, out door, out at) && ScDoors.CommunityDoor(w, te, door, at, ScRegistry.CurrentId);
        }

        // ------------------------------------------------------------------ looking for it ----

        /// <summary>Once a second for each community with a player online, in its scope (ScEvents.Tick).</summary>
        internal static void Tick(World w)
        {
            State s = homes.Current;
            if (!s.Looking) return;
            float t = Time.unscaledTime;
            if (!ScZone.HasHome || !ScZone.HomeLoaded || AstarManager.Instance == null || AstarPath.active == null) { Done(s, None("the home is not loaded")); return; }
            if (GameManager.Instance.IsPaused()) { s.Since += 1f; return; }
            if (t - s.Since > GiveUpSeconds) { Done(s, s.Nearly ?? None("the path finder gave no answer")); return; }
            Vector3 c = ScZone.Home.ToVector3Center();
            if (s.Outs == null)
            {
                s.Size = GridSize();
                s.Outs = Around(w, c, s.Size * 0.5f - 3f);
                s.Ins = Middle(w);
                s.Doors = OpenDoors(w, out s.Free);
                if (s.Outs.Count == 0) { Done(s, None("no open ground round the home")); return; }
                if (s.Ins.Count == 0) { Done(s, None("nowhere to stand in the home")); return; }
            }
            AstarManager.Instance.AddLocation(c, s.Size);
            if (t - s.Since < ReadySeconds) return;                                    // the grid is made in the meantime
            if (s.Nearly != null) { FloorTurn(w, s); return; }
            while (s.Out < AskedAtOnce && s.Next < s.Outs.Count)
            {
                Vector3 from = s.Outs[s.Next++], to = s.Ins[s.In];
                int turn = s.Turn;
                s.Out++;
                Ask(s.Doors, from, to, way =>
                {
                    if (turn != s.Turn || !s.Looking) return;
                    s.Out--;
                    if (way != null) s.Routes.Add(Read(way, s.Doors));
                });
            }
            if (s.Out > 0 || s.Next < s.Outs.Count) return;
            if (s.Routes.Count == 0)
            {
                if (++s.In < s.Ins.Count) { s.Next = 0; return; }                        // that spot may be a sealed room: another one
                Done(s, None("nobody can walk in from outside"));
                return;
            }
            s.Nearly = Make(w, s);
            s.Floors = Floors(w, s.Nearly);
        }

        private static int GridSize()
        {
            int x0, x1, z0, z1;
            ScZone.Bounds(out x0, out x1, out z0, out z1);
            int far = Math.Max(Math.Max(ScZone.Home.x - x0, x1 - ScZone.Home.x), Math.Max(ScZone.Home.z - z0, z1 - ScZone.Home.z));
            return Mathf.Clamp(2 * (far + Mathf.CeilToInt(Beyond) + 4), LeastGrid, MostGrid);
        }

        /// <summary>The home is on the path grid from now on, for a few seconds: asked again every second by whoever has to find ways there. A player's own grid ends 38 m from them, and they may be out.</summary>
        internal static void KeepGrid()
        {
            if (ScZone.HasHome && AstarManager.Instance != null) AstarManager.Instance.AddLocation(ScZone.Home.ToVector3Center(), GridSize());
        }

        /// <summary>Is the ground from here to there on a path grid now? If not, a search would find no way where there may be one.</summary>
        internal static bool OnGrid(Vector3 from, Vector3 to) { return GraphOf(from, to) >= 0; }

        private static EvGate None(string why) { return new EvGate { Home = ScZone.Home, At = Time.unscaledTime, Why = why }; }

        private static void Done(State s, EvGate g)
        {
            g.At = Time.unscaledTime;
            s.Gate = g;
            s.Looking = false;
            s.Turn++;
            ScLog.Out("gate of " + ScRegistry.Current.Label + ": " + Text(g));
        }

        /// <summary>For the log and the console.</summary>
        internal static string Text(EvGate g)
        {
            if (!g.Found) return "none - " + g.Why;
            return (g.HasDoor ? "the door at " + g.Door : "no door, an open way in at " + World.worldToBlockPos(g.DoorAt)) + " (" + g.Through + " of " + g.Ways + " ways lead through it); a stranger comes from "
                   + World.worldToBlockPos(g.From) + " and calls from " + World.worldToBlockPos(g.Call) + ", a guest sleeps at " + World.worldToBlockPos(g.Floor);
        }

        /// <summary>The spots all round the home: open ground, Beyond meters outside the zone, or as far out as the grid reaches.</summary>
        private static List<Vector3> Around(World w, Vector3 c, float reach)
        {
            var l = new List<Vector3>();
            for (int k = 0; k < Spots; k++)
            {
                Vector3 dir = Quaternion.Euler(0f, k * 360f / Spots, 0f) * Vector3.forward;
                float most = reach / Mathf.Max(Mathf.Abs(dir.x), Mathf.Abs(dir.z)), d = 4f;
                while (d < most && ScZone.DistanceOutside(c + dir * d) < Beyond) d += 1f;
                for (float back = 0f; back <= 6f; back += 2f)
                {
                    Vector3 p = c + dir * Mathf.Min(d, most) - dir * back;
                    int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.z), y;
                    if (!ScRunners.GroundSpotFirm(w, x, z, out y) || !w.IsOpenSkyAbove(x, y, z)) continue;
                    l.Add(new Vector3(x + 0.5f, y, z + 0.5f));
                    break;
                }
            }
            return l;
        }

        /// <summary>Spots in the middle of the home, the best first: closed rooms (ScShelter's scan) near the claim, beside the claim, the members' posts, a player who is in.</summary>
        private static List<Vector3> Middle(World w)
        {
            var l = new List<Vector3>();
            Vector3i h = ScZone.Home;
            foreach (ScShelter.Room r in ScShelter.Rooms().OrderBy(q => ScRunners.XZ(q.At, h.ToVector3Center())).Take(2)) l.Add(r.At);
            for (int r = 1; r <= 2; r++)
            {
                Vector3? best = null;
                for (int dx = -r; dx <= r && best == null; dx++)
                    for (int dz = -r; dz <= r && best == null; dz++)
                        for (int dy = 0; dy >= -1 && best == null; dy--)
                            if (Math.Max(Math.Abs(dx), Math.Abs(dz)) == r && ScCommunity.StandableWalk(w, h.x + dx, h.y + dy, h.z + dz)) best = new Vector3(h.x + dx + 0.5f, h.y + dy, h.z + dz + 0.5f);
                if (best != null) { l.Add(best.Value); break; }
            }
            foreach (Member m in ScRegistry.Members.Values)
                if (l.Count < 5 && m.Post != Vector3i.zero && ScZone.Contains(m.Post) && ScCommunity.StandableWalk(w, m.Post.x, m.Post.y, m.Post.z)) l.Add(new Vector3(m.Post.x + 0.5f, m.Post.y, m.Post.z + 0.5f));
            foreach (EntityPlayer p in ScPlayers.Community(ScRegistry.CurrentId))
            {
                Vector3i b = p != null ? World.worldToBlockPos(p.position + Vector3.up * 0.1f) : Vector3i.zero;
                if (l.Count < 6 && p != null && ScZone.Contains(b) && ScCommunity.StandableWalk(w, b.x, b.y, b.z)) l.Add(new Vector3(b.x + 0.5f, b.y, b.z + 0.5f));
            }
            return l;
        }

        /// <summary>Every cell of every door of the home the community may open; free: of those with no lock on. Read here: the path finder asks from other threads.</summary>
        private static HashSet<Vector3i> OpenDoors(World w, out HashSet<Vector3i> free)
        {
            var cells = new HashSet<Vector3i>();
            free = new HashSet<Vector3i>();
            int x0, x1, z0, z1, cid = ScRegistry.CurrentId;
            ScZone.Bounds(out x0, out x1, out z0, out z1);
            for (int cx = World.toChunkXZ(x0); cx <= World.toChunkXZ(x1); cx++)
                for (int cz = World.toChunkXZ(z0); cz <= World.toChunkXZ(z1); cz++)
                {
                    Chunk chunk = w.GetChunkSync(cx, cz) as Chunk;
                    if (chunk == null || chunk.tileEntities == null || chunk.tileEntities.list == null) continue;
                    for (int i = 0; i < chunk.tileEntities.list.Count; i++)
                    {
                        TileEntityComposite tc = chunk.tileEntities.list[i] as TileEntityComposite, te;
                        TEFeatureDoor door;
                        Vector3i at;
                        if (tc == null || tc.GetFeature<TEFeatureDoor>() == null || !ScDoors.FindDoor(w, tc.ToWorldPos(), out te, out door, out at)) continue;
                        if (!ScZone.Contains(at) || !ScDoors.CommunityDoor(w, te, door, at, cid)) continue;
                        List<Vector3i> all = CellsOf(w, at);
                        cells.UnionWith(all);
                        if (!Locked(te)) free.UnionWith(all);
                    }
                }
            return cells;
        }

        private static bool Locked(TileEntityComposite te) { TEFeatureLockable lk = te.GetFeature<TEFeatureLockable>(); return lk != null && lk.IsLocked(); }

        private static List<Vector3i> CellsOf(World w, Vector3i door)
        {
            var l = new List<Vector3i> { door };
            BlockValue bv = w.GetBlock(door);
            Block b = bv.Block;
            if (b != null && b.isMultiBlock && b.multiBlockPos != null) for (int k = 0; k < b.multiBlockPos.Length; k++) l.Add(door + b.multiBlockPos.Get(k, bv.type, bv.rotation));
            return l;
        }

        /// <summary>What somebody let in may open: the gate they came by, locked or not, and any door of the home that has no lock on. A room you lock stays yours.</summary>
        internal static bool GuestOpens(World w, EvGate g, TileEntityComposite te, Vector3i door) { return (g != null && g.HasDoor && door == g.Door) || !Locked(te); }

        /// <summary>The cells of the doors a guest may open.</summary>
        private static HashSet<Vector3i> ForGuest(World w, EvGate g, HashSet<Vector3i> free)
        {
            var l = new HashSet<Vector3i>(free);
            if (g != null && g.HasDoor) l.UnionWith(CellsOf(w, g.Door));
            return l;
        }

        // ------------------------------------------------------------------ the path finder ----

        /// <summary>A search that knows which node it is at: a link only tells where it leads.</summary>
        internal sealed class Walk : ABPath
        {
            internal GraphNode Here { get { return currentR != null ? currentR.node : startNode; } }

            internal static Walk Between(Vector3 from, Vector3 to, OnPathDelegate done)
            {
                Walk p = PathPool.GetPath<Walk>();
                p.Setup(from - Origin.position, to - Origin.position, done);
                return p;
            }
        }

        /// <summary>
        /// The game's own way without breaking blocks (TraversalProviderNoBreak), but for two things. The doors: through those that stand
        /// open, and those of these cells - the community's own locked ones too, which the game would refuse. Never through a door of
        /// another kind (a powered one: only power opens it). And what is thin - a window, a fence, a wall of plates: the game links the
        /// cells on both sides of it, at the price of breaking it (tag 1), and its rule without breaking lets that pass. Not here. A shut
        /// door's own panel is such a link too: into the door's cell or out of it. Null cells: the game's rule for doors (AskWay).
        /// Asked on the path finder's threads: reads only.
        /// </summary>
        internal sealed class Walker : ITraversalProvider
        {
            private readonly HashSet<Vector3i> opens;
            private readonly TraversalProviderNoBreak rest = new TraversalProviderNoBreak();

            internal Walker(HashSet<Vector3i> opens) { this.opens = opens; }

            public bool CanTraverseConnection(Path path, Connection conn)
            {
                if (conn.tag == AstarVoxelGrid.cTagBreak)
                {
                    if (!rest.CanTraverseConnection(path, conn)) return false;
                    var walk = path as Walk;
                    GraphNode here = walk != null ? walk.Here : null;
                    return OfDoor(conn.node) || (here != null && (OfDoor(here) || OnSteps(here, conn)));
                }
                if (conn.tag != AstarVoxelGrid.cTagDoor || opens == null) return rest.CanTraverseConnection(path, conn);
                if (!conn.node.Walkable) return false;
                var door = conn.payload as TEFeatureDoor;
                return (door != null && door.IsOpen()) || opens.Contains(Cell(conn.node));
            }

            /// <summary>
            /// A few stairs (a spiral one) have such links between their steps. 0-XNPCCore's own rule, by which its people walk, tells them
            /// from a barrier. Only from one height to another, and never at a door's cell: those have their own rule.
            /// </summary>
            private static bool OnSteps(GraphNode here, Connection conn)
            {
                if (noRule || here.Tag == AstarVoxelGrid.cTagDoor || conn.node.Tag == AstarVoxelGrid.cTagDoor || Math.Abs(here.position.y - conn.node.position.y) < StepHeight) return false;
                try { return !ScRoute.ThinBarrier(here, conn.node, conn.tag); }
                catch (Exception e)                                                 // another 0-XNPCCore without it: once, not for every link
                {
                    noRule = true;
                    ScLog.Once("gate-steps", e);
                    return false;
                }
            }
            private static volatile bool noRule;
            /// <summary>In the path grid's own unit: a millimeter.</summary>
            private const int StepHeight = 200;

            private bool OfDoor(GraphNode n) { return opens != null ? opens.Contains(Cell(n)) : n.Tag == AstarVoxelGrid.cTagDoor; }

            public bool CanTraverse(Path path, GraphNode node, int gridDirection) { return rest.CanTraverse(path, node, gridDirection); }
            public uint GetTraversalCost(Path path, GraphNode node) { return rest.GetTraversalCost(path, node); }
        }

        private static Vector3i Cell(GraphNode n) { return World.worldToBlockPos((Vector3)n.position + Origin.position + Vector3.up * 0.05f); }

        /// <summary>A path graph that holds both spots, well inside (the game keeps several, and they overlap; a search never leaves the one it begins in); -1: none.</summary>
        internal static int GraphOf(Vector3 a, Vector3 b)
        {
            AstarPath astar = AstarPath.active;
            if (astar == null || astar.data == null || astar.graphs == null) return -1;
            for (int i = 0; i < astar.graphs.Length; i++) if (astar.graphs[i] != null && ScRoute.OnGraph(i, a, b)) return i;
            return -1;
        }

        /// <summary>The way from here to there, or null: there is none, or it only leads near (the other side of a wall is near).</summary>
        private static void Ask(HashSet<Vector3i> doors, Vector3 from, Vector3 to, Action<List<Vector3>> done)
        {
            int graph = GraphOf(from, to);
            if (graph < 0) { done(null); return; }
            try
            {
                Walk p = Walk.Between(from, to, r => done(Points(r, to)));
                p.calculatePartial = true;
                p.enabledTags = 265;
                p.CanBreakBlocks = false;
                p.traversalProvider = new Walker(doors);
                p.CostScale = DoorCost;
                p.PartialPathHeightScale = 0f;
                p.nnConstraint = new PathNNConstraint { constrainArea = false, graphMask = 1 << graph };
                AstarPath.StartPath(p);
            }
            catch (Exception e)
            {
                ScLog.Once("gate-way", e);
                done(null);
            }
        }

        /// <summary>Can somebody let in by this gate walk from here to there? The answer comes a moment later, on the main thread.</summary>
        internal static void Walkable(EvGate g, Vector3 from, Vector3 to, Action<bool> done)
        {
            World w = ScCommunity.World;
            if (w == null) { done(false); return; }
            Vector3i b = World.worldToBlockPos(from + Vector3.up * 0.1f);
            HashSet<Vector3i> free;
            OpenDoors(w, out free);
            Ask(ForGuest(w, g, free), new Vector3(b.x + 0.5f, b.y, b.z + 0.5f), to, way => done(way != null));
        }

        private static List<Vector3> Points(Path p, Vector3 to)
        {
            try
            {
                if (p == null || p.error || p.path == null || p.path.Count == 0) return null;
                var l = new List<Vector3>(p.path.Count);
                foreach (GraphNode n in p.path) l.Add((Vector3)n.position + Origin.position);
                Vector3 end = l[l.Count - 1];
                return ScRunners.XZ(end, to) <= 0.8f && Mathf.Abs(end.y - to.y) <= 1.2f ? l : null;
            }
            catch (Exception e)
            {
                ScLog.Once("gate-way-read", e);
                return null;
            }
        }

        private static Route Read(List<Vector3> way, HashSet<Vector3i> doors)
        {
            var r = new Route { Way = way };
            for (int i = 1; i < way.Count; i++) r.Length += Vector3.Distance(way[i - 1], way[i]);
            for (int i = 0; i < way.Count && r.DoorIndex < 0; i++)
            {
                Vector3i cell = World.worldToBlockPos(way[i] + Vector3.up * 0.05f), at;
                TileEntityComposite te;
                TEFeatureDoor door;
                if (!doors.Contains(cell) || !ScDoors.FindDoor(ScCommunity.World, cell, out te, out door, out at)) continue;
                r.DoorIndex = i;
                r.Door = at;
                r.Inside = InsideBefore(ScCommunity.World, way, i, at);
            }
            return r;
        }

        /// <summary>How many steps right before this door are under the home's roof already, if that is more than a porch; else 0.</summary>
        private static int InsideBefore(World w, List<Vector3> way, int door, Vector3i at)
        {
            int i = door, n = 0;
            while (i > 0 && OfDoor(w, way[i], at)) i--;
            for (int k = i; k >= 0 && ScShelter.Roofed(w, Step(way[k])); k--) n++;
            return n > Porch && ScShelter.Walls(w, Step(way[i - Porch / 2])) >= RoomWalls ? door - i + n : 0;
        }

        private static Vector3i Step(Vector3 p) { return World.worldToBlockPos(p + Vector3.up * 0.05f); }

        // ------------------------------------------------------------------ what was found ----

        private static EvGate Make(World w, State s)
        {
            List<IGrouping<Vector3i, Route>> by = s.Routes.GroupBy(r => r.DoorIndex >= 0 ? r.Door : Vector3i.zero).OrderByDescending(q => q.Count()).ThenBy(q => q.Min(r => r.Length)).ToList();
            IGrouping<Vector3i, Route> pick = by[0], front = by.Find(q => q.Key != Vector3i.zero && q.All(r => r.Inside == 0));
            if (front != null && front.Count() * 2 >= pick.Count()) pick = front;                       // half in by a hole, half through a front door: the door, where somebody would knock
            Route r0 = pick.OrderBy(r => r.Length).First();
            List<Vector3> way = r0.Way;
            var g = new EvGate { Home = ScZone.Home, At = Time.unscaledTime, Found = true, HasDoor = r0.DoorIndex >= 0, Door = r0.Door, Way = way, From = way[0], Through = pick.Count(), Ways = s.Routes.Count };
            int before, behind;
            if (g.HasDoor)
            {
                before = behind = r0.DoorIndex;
                g.DoorAt = way[before];
                while (before > 0 && OfDoor(w, way[before], g.Door)) before--;
                while (behind < way.Count - 1 && OfDoor(w, way[behind], g.Door)) behind++;
            }
            else
            {
                int e = way.FindIndex(p => ScZone.Contains(p) && ScShelter.Roofed(w, World.worldToBlockPos(p + Vector3.up * 0.05f)));
                if (e < 0) e = way.FindIndex(p => ScZone.Contains(p));
                if (e < 0) e = way.Count / 2;
                g.DoorAt = way[e];
                before = Math.Max(0, e - 1);
                behind = Math.Min(way.Count - 1, e + 1);
            }
            g.Outer = way[before];
            g.Inner = way[behind];
            g.Call = g.Outer;
            g.Edge = r0.Inside > 0 ? Math.Max(0, r0.DoorIndex - r0.Inside) : before;
            Vector3 face = g.Outer;
            bool straight = r0.Inside == 0 && Before(w, g, out face);
            if (straight) g.Call = face;                                               // face to face with whoever opens; else along the way they came
            else
            {
                Vector3 edge = r0.Inside > 0 ? way[Math.Min(way.Count - 1, g.Edge + 1)] : g.DoorAt;      // an inner door: from outside, before the way in
                g.Call = way[g.Edge];
                for (int i = g.Edge; i >= 0; i--)
                {
                    float d = ScRunners.XZ(way[i], edge);
                    if (d > CallTo) break;
                    if (d < CallFrom || !Stands(w, way[i])) continue;
                    g.Call = way[i];
                    break;
                }
            }
            // the guest's floor if no room of the home will do: some way in, on the way itself
            g.Floor = g.Inner;
            HashSet<Vector3i> theirs = ForGuest(w, g, s.Free);
            for (int i = behind; i < way.Count; i++)
            {
                float d = ScRunners.XZ(way[i], g.DoorAt);
                Vector3i cell = World.worldToBlockPos(way[i] + Vector3.up * 0.05f);
                if (d > FloorTo || (s.Doors.Contains(cell) && !theirs.Contains(cell))) break;           // no farther than a door that is locked to them
                if (d >= FloorFrom && Stands(w, way[i])) g.Floor = way[i];
            }
            return g;
        }

        /// <summary>A spot straight before the doorway, on its level or a step off it, with nothing between.</summary>
        private static bool Before(World w, EvGate g, out Vector3 at)
        {
            at = Vector3.zero;
            Vector3 n = g.Outer - g.Inner;
            n.y = 0f;
            if (n.sqrMagnitude < 0.01f) return false;
            n.Normalize();
            foreach (float d in new[] { 3f, 2.5f, 3.5f, 4f })
            {
                Vector3 p = g.DoorAt + n * d;
                int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.z), y0 = Mathf.FloorToInt(g.Outer.y + 0.05f);
                foreach (int y in new[] { y0, y0 - 1, y0 + 1 })
                {
                    var q = new Vector3(x + 0.5f, y, z + 0.5f);
                    if (!Stands(w, q) || !ScShelter.ClearLine(w, q + Vector3.up * 1.5f, g.Outer + Vector3.up * 1.5f, false) || !ScShelter.ClearLine(w, q + Vector3.up * 1.1f, g.Outer + Vector3.up * 1.1f, false)) continue;
                    at = q;
                    return true;
                }
            }
            return false;
        }

        private static bool OfDoor(World w, Vector3 p, Vector3i door)
        {
            TileEntityComposite te;
            TEFeatureDoor d;
            Vector3i at;
            return ScDoors.FindDoor(w, World.worldToBlockPos(p + Vector3.up * 0.05f), out te, out d, out at) && at == door;
        }

        /// <summary>Somebody can stand there for a while: a real floor, room for a body, no door beside it.</summary>
        private static bool Stands(World w, Vector3 p)
        {
            string why;
            Vector3i b = World.worldToBlockPos(p + Vector3.up * 0.05f);
            return ScCommunity.GoodPostWalk(w, b, false, out why) && ScCommunity.BodyFits(w, b, out why);
        }

        /// <summary>Where a guest could sleep: closed rooms, not by a door, a bed or a post, the nearest to the gate first.</summary>
        private static List<Vector3> Floors(World w, EvGate g)
        {
            var not = new List<Vector3>();
            foreach (Member m in ScRegistry.Members.Values) if (m.Post != Vector3i.zero) not.Add(m.Post.ToVector3Center());
            return ScShelter.Rooms().Where(r => !r.NearDoor && !r.BesideBed && ScRunners.XZ(r.At, g.DoorAt) >= FloorFrom && !not.Any(q => ScRunners.XZ(q, r.At) < 2f && Mathf.Abs(q.y - r.At.y) < 3f) && Stands(w, r.At))
                            .OrderBy(r => ScRunners.XZ(r.At, g.DoorAt) + 3f * Mathf.Abs(r.At.y - g.DoorAt.y)).Take(5).Select(r => r.At).ToList();
        }

        /// <summary>One room after the other, until there is a way to it from the gate; none: the spot on the way in stays.</summary>
        private static void FloorTurn(World w, State s)
        {
            if (s.Out > 0) return;
            if (s.Floors.Count == 0) { Done(s, s.Nearly); return; }
            Vector3 to = s.Floors[0];
            int turn = s.Turn;
            s.Floors.RemoveAt(0);
            s.Out++;
            Ask(ForGuest(w, s.Nearly, s.Free), s.Nearly.Inner, to, way =>
            {
                if (turn != s.Turn || !s.Looking) return;
                s.Out--;
                if (way == null) return;
                s.Nearly.Floor = to;
                s.Floors.Clear();
            });
        }
    }
}
#endif
