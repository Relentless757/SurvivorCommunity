#if SC_V34
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using Pathfinding;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round PF1 (2026-12-03): a training walk never follows a route that stops short.
    ///  - The trap: EntityAlive.FindPath asks for a PathInfoSingleTarget with calculatePartial on. A spot she cannot reach gives a
    ///    PARTIAL route to the explored node nearest to it (no height bias for 0-XNPCCore's AIPathCostScale 1,1) - under a raised
    ///    plate deck that is the dirt right below her spot. A spot in another area of the graph gives a "Complete" route to the
    ///    nearest node of her own area (ABPath's constrainArea). Either way the route's real end (its last node) is far from the
    ///    spot, so that is the test (RouteShort), never CompleteState alone. OnPathFinished puts a complete route's own target
    ///    in place of its last point (at the last node's height), so a complete route counts as short only when it ends a block
    ///    or more up or down, or farther off than a neighbor cell (CompleteFlatMeters; round FX10: a diagonal one counts as
    ///    short - that last step would cut a corner between two blocked cells).
    ///  - Watch hooks her own queued request (ASPPathFinderThread.finishedPaths, the same PathInfo her navigator gets) with
    ///    OnPathResult, which ASPPathFinder.OnPathFinished calls on the main thread BEFORE it builds the route. A short route's
    ///    vectorPath is emptied there: OnPathFinished then builds no PathEntity, so she never walks it. The callback copies what
    ///    it needs at once (A* pools the path right after).
    ///  - Review fix 1: the game's path grid is 76 m around each player (AstarManager.cGridXZSize; separate graphs). A spot or
    ///    a start off it (or on another player's graph) is clamped to a graph's edge node, so the route ends at the edge, far
    ///    from the spot, and says nothing about the spot. Such a route is left alone (OnGraph: she walks it as before PF1),
    ///    and the next request, once a player is near, is judged. Round FX10 (review): the graph tested is the one the route
    ///    was planned on (PlanGraph: its start node's), so overlapping graphs of players apart can't pass a route planned on
    ///    a graph that does not hold the spot.
    ///  - Review fix 3: the gym's walk toward a piece with no spot to stand (piece) is watched too: a route that ends a block or
    ///    more below the piece's floor, or farther than PieceFlatMeters off, is dropped - no wait and no placement.
    ///  - Step, from the training tasks (the gym's walk to her spot, an assigned range string's walk to her spot and to her
    ///    target): she stands still and the spot is checked once a second - still hers (the task's own stand check), no body on
    ///    it, and nobody looking (ScStuck.UnseenByAll: her and the spot out of every player's view cone). Then she is placed on
    ///    it facing the piece (as ScCommunity.Unstick moves a body: DropPath, SetPosition, the stuck counters reset) and the
    ///    task arrives. Seen for TrainingPlaceWaitSeconds: the spot is given up (the task's own way). TrainingPlaceUnseen false:
    ///    given up at once. One log line per event.
    ///  - Diagnose, once a short route is seen: two more requests, asynchronous (their callbacks on the main thread), one log
    ///    line when both are back - her own planner from the spot back to her (0-XNPCCore's provider and SC's gaps apply, as on
    ///    her real request: the flood fill that makes A*'s areas is undirected, but drops are one-way, so a spot she cannot
    ///    climb to is often reachable FROM it), and the game's own rules forward (vanilla's provider, no 0-XNPCCore swap, no SC
    ///    gaps). On the way back: the first step over AstarVoxelGrid.cClimbMaxHeight, and walking it her way, the first step
    ///    with no link she may use. sc route does the same at once (BlockUntilCalculated) and prints the waypoints.
    ///  - Round INT10: round LT1's latrine walk (UAITaskLatrineCleanSC, to her cleaning spot beside a porta potty or the claim)
    ///    gets the same Watch, Step and Forget as the gym's; its lines start "latrine: " (OnLatrine). A give-up there leaves the
    ///    spot out, and with none left beside that latrine GymStand's NoReach sends her to the next one (ScLatrine.TickJob).
    ///  - Round PL1: a patient's walk to the floor beside her Infirmary bed (UAITaskPatientSC) gets the same Watch, Step and
    ///    Forget; its lines start "patients: "; a give-up lets her go (ScPatients.RouteGaveUp), and her no-gain end asks for
    ///    the same diagnosis (DiagnoseFor). A latrine job's spot at a porta potty is never placed: its stand check gives a
    ///    short route up at once so the next spot is tried (ScLatrine.StandProblem); only a spot at the land claim block (the
    ///    pit latrines' place, or the fallback) waits to be placed.
    /// Host only (the AI runs there). Per body, keyed by entity id. Main thread.
    /// </summary>
    public static class ScRoute
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>A partial route ending farther than this flat from the spot is short: OnPathFinished keeps a partial route's
        /// last node, so from a neighbor cell's middle (1 m) the tasks' ArriveMeters (0.9) is never reached.</summary>
        public const float ShortFlatMeters = 0.95f;
        /// <summary>Review fix 2: a complete route ending farther than this flat is short. OnPathFinished walks a complete route's
        /// last step to the target itself, so a neighbor cell (1 m) still gets her there. Round FX10 (review): not a diagonal one
        /// (1.41 m) - a complete route ends there only when both cells between are blocked, and that last step cuts the corner
        /// through them; such a route counts as short (she waits and is placed).</summary>
        public const float CompleteFlatMeters = 1.2f;
        /// <summary>A route ending more than this above or below the spot is short (a node is its floor + 0.05).</summary>
        public const float ShortHeightMeters = 1f;
        /// <summary>Review fix 3: the walk toward a piece - a route ending more than this below the piece's floor (under a deck),
        /// or farther than PieceFlatMeters flat from the piece's cell, is dropped.</summary>
        public const float PieceBelowMeters = 1f, PieceFlatMeters = 3f;
        /// <summary>Review fix 1: her start and the spot must lie at least this many cells inside the edge of the graph her route
        /// is planned on (round FX10: PlanGraph).</summary>
        public const float GridMarginCells = 2f;
        /// <summary>Review fix 4: a short route not taken by the task within this many seconds is stale.</summary>
        public const float ShortKeepSeconds = 2f;
        /// <summary>Review fix 5: a wait whose last Step is older than this (the task no longer ran) is dropped.</summary>
        public const float StaleWaitSeconds = 3f;
        /// <summary>While she waits, the spot and the players' view are checked this often.</summary>
        public const float CheckSeconds = 1f;
        /// <summary>A body standing within this flat of the spot (and within a body's height) takes it.</summary>
        public const float OccupiedMeters = 0.7f;
        /// <summary>One diagnosis per body at most this often.</summary>
        public const float DiagnoseEverySeconds = 20f;
        /// <summary>The highest step the game's grid links (AstarVoxelGrid.cClimbMaxHeight).</summary>
        public const float ClimbMax = AstarVoxelGrid.cClimbMaxHeight;

        /// <summary>
        /// Step's results: nothing to do (walk on), waiting (the task returns), placed (the task arrives), given up.
        /// </summary>
        public const int StepNone = 0, StepWait = 1, StepPlaced = 2, StepGiveUp = 3;
        /// <summary>PlaceVerdict's results.</summary>
        public const int VerdictWait = 0, VerdictPlace = 1, VerdictGiveUp = 2;

        // ------------------------------------------------------------------ pure ----

        /// <summary>
        /// Pure: does a route ending at end stop short of spot - more than ShortHeightMeters up or down, or farther flat than
        /// ShortFlatMeters (a partial route) or CompleteFlatMeters (a complete one: its last step goes to the target itself)?
        /// </summary>
        public static bool RouteShort(Vector3 end, Vector3 spot, bool complete, out float flat, out float dy)
        {
            float dx = end.x - spot.x, dz = end.z - spot.z;
            flat = Mathf.Sqrt(dx * dx + dz * dz);
            dy = end.y - spot.y;
            return flat > (complete ? CompleteFlatMeters : ShortFlatMeters) || Mathf.Abs(dy) > ShortHeightMeters;
        }

        /// <summary>
        /// Pure, review fix 3: does a walk toward a piece (piece: its cell's floor middle) end under it - more than
        /// PieceBelowMeters below its floor - or farther than PieceFlatMeters off flat? Beside it or on top of it is fine.
        /// </summary>
        public static bool PieceRouteShort(Vector3 end, Vector3 piece, out float flat, out float dy)
        {
            float dx = end.x - piece.x, dz = end.z - piece.z;
            flat = Mathf.Sqrt(dx * dx + dz * dz);
            dy = end.y - piece.y;
            return dy < -PieceBelowMeters || flat > PieceFlatMeters;
        }

        /// <summary>
        /// Pure, review fix 1: a point (graph space, in cells) at least margin cells inside a width x depth grid.
        /// </summary>
        public static bool InsideGrid(float x, float z, int width, int depth, float margin)
        {
            return x >= margin && z >= margin && x <= width - margin && z <= depth - margin;
        }

        /// <summary>Pure, review fix 4: a short route seen at "at" is still fresh at now.</summary>
        public static bool Fresh(float at, float now)
        {
            return now - at <= ShortKeepSeconds;
        }

        /// <summary>Pure, review fix 5: a wait last stepped at lastStep is stale at now (the task no longer ran).</summary>
        public static bool StaleWait(float lastStep, float now)
        {
            return now - lastStep > StaleWaitSeconds;
        }

        /// <summary>
        /// Pure, review fix 6: what "this session" is for the once-only lines - a training session's day and its count that day
        /// (each session start counts one up), else the day (an automatic range bout).
        /// </summary>
        public static long SessionToken(bool session, int day, int count, int today)
        {
            return session ? day * 1000L + count : -(today + 1L);
        }

        /// <summary>
        /// Pure: while she waits at a short route - placed when nobody looks and the spot is free; given up once she has waited
        /// waitSeconds (0: at the first check that cannot place her); else she waits on.
        /// </summary>
        public static int PlaceVerdict(bool unseen, bool free, float waited, float waitSeconds)
        {
            if (unseen && free) return VerdictPlace;
            return waited >= waitSeconds ? VerdictGiveUp : VerdictWait;
        }

        /// <summary>
        /// Pure: the first step (index i, from pts[i] to pts[i + 1]) whose height change is more than climb; -1 for none.
        /// </summary>
        public static int FirstDrop(IList<Vector3> pts, float climb)
        {
            if (pts == null) return -1;
            for (int i = 0; i + 1 < pts.Count; i++)
                if (Mathf.Abs(pts[i + 1].y - pts[i].y) > climb) return i;
            return -1;
        }

        /// <summary>
        /// Pure: the cell a route point stands in (a node is its floor + 0.05; a hair below a floor still counts).
        /// </summary>
        public static Vector3i Cell(Vector3 p)
        {
            return new Vector3i(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y + 0.1f), Mathf.FloorToInt(p.z));
        }

        /// <summary>Pure: a cell as "x,y,z".</summary>
        public static string CellText(Vector3i c)
        {
            return c.x.ToString(Inv) + "," + c.y.ToString(Inv) + "," + c.z.ToString(Inv);
        }

        /// <summary>
        /// Pure: a route's waypoints, compact - the cells where it turns or changes height (and its ends), "a > b"; a height
        /// change shows as "^1.0" (up) or "v2.0" (down) before the cell it lands in. At most max cells (then "... n more").
        /// </summary>
        public static string Waypoints(IList<Vector3> pts, int max)
        {
            if (pts == null || pts.Count == 0) return "none";
            var keep = new List<int> { 0 };
            for (int i = 1; i + 1 < pts.Count; i++)
            {
                Vector3i a = Cell(pts[i - 1]), b = Cell(pts[i]), c = Cell(pts[i + 1]);
                bool turn = (b.x - a.x) != (c.x - b.x) || (b.z - a.z) != (c.z - b.z);
                bool step = Mathf.Abs(pts[i].y - pts[i - 1].y) >= 0.5f || Mathf.Abs(pts[i + 1].y - pts[i].y) >= 0.5f;
                if (turn || step) keep.Add(i);
            }
            if (pts.Count > 1) keep.Add(pts.Count - 1);
            var sb = new StringBuilder();
            int shown = 0;
            for (int k = 0; k < keep.Count; k++)
            {
                if (shown >= max) { sb.Append(" > ... ").Append(keep.Count - shown).Append(" more"); break; }
                int i = keep[k];
                if (k > 0) sb.Append(" > ");
                float dy = i > 0 ? pts[i].y - pts[i - 1].y : 0f;
                if (dy >= 0.5f) sb.Append('^').Append(dy.ToString("0.0", Inv)).Append(' ');
                else if (dy <= -0.5f) sb.Append('v').Append((-dy).ToString("0.0", Inv)).Append(' ');
                sb.Append(CellText(Cell(pts[i])));
                shown++;
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------------ watching her own request ----

        /// <summary>
        /// A short route seen by Watch: where it was for, where it ended, its A* state, and when (review fix 4).
        /// </summary>
        private struct Short
        {
            public Vector3 Spot, End;
            public string State;
            public float At;
        }

        /// <summary>Her wait at a short route (Step). LastStep: the last Step call (review fix 5: an old one is stale).</summary>
        private sealed class Wait
        {
            public Vector3 Spot, End;
            public string State, What;
            public float Since, NextCheck, LastStep;
            public bool ToldSeen, ToldTaken;
        }

        /// <summary>Review fix 6: per body, the session (SessionToken) and the spots whose give-up line, diagnosis or dropped
        /// walk it already had (Key: the spot's cell and what).</summary>
        private sealed class Told
        {
            public long Token;
            public readonly HashSet<long> Keys = new HashSet<long>();
        }

        /// <summary>Told's kinds.</summary>
        private const int ToldGiveUp = 0, ToldDiagnose = 1, ToldPiece = 2;

        private static readonly Dictionary<int, GamePath.PathInfo> hooked = new Dictionary<int, GamePath.PathInfo>();
        private static readonly Dictionary<int, Short> shorts = new Dictionary<int, Short>();
        private static readonly Dictionary<int, Wait> waits = new Dictionary<int, Wait>();
        private static readonly Dictionary<int, float> diagnosedAt = new Dictionary<int, float>();
        private static readonly Dictionary<int, Told> told = new Dictionary<int, Told>();
        /// <summary>Round FX10 (review): the once-a-day notes (no live session: an automatic bout, the console), apart from the
        /// session's, so a session of hers ending (Forget(int)) or starting leaves them; a new day replaces them (its token), and
        /// the body's own forget (ForgetBody) or a new world clears them.</summary>
        private static readonly Dictionary<int, Told> toldDay = new Dictionary<int, Told>();
        private static readonly List<EntityAlive> scratch = new List<EntityAlive>();
        private static int watched, cut, placed, waited, gaveUp, diagnosed, offGrid, pieceDropped, stale;

        /// <summary>World load: nothing carries over.</summary>
        public static void ResetForNewWorld()
        {
            hooked.Clear();
            shorts.Clear();
            waits.Clear();
            diagnosedAt.Clear();
            told.Clear();
            toldDay.Clear();
            watched = cut = placed = waited = gaveUp = diagnosed = offGrid = pieceDropped = stale = 0;
        }

        /// <summary>
        /// Pure: the key of a spot's cell and a kind in Told (x, y and z each in 20 bits: a 7 Days world is far smaller).
        /// </summary>
        public static long ToldKey(Vector3i c, int kind)
        {
            return ((long)(c.x & 0xFFFFF) << 42) | ((long)(c.y & 0xFFFFF) << 22) | ((long)(c.z & 0xFFFFF) << 2) | (long)(kind & 3);
        }

        /// <summary>Review fix 6: true the first time this body has this (spot, kind) in this session (and notes it).</summary>
        private static bool FirstTime(EntityAlive self, Vector3 spot, int kind)
        {
            bool live;
            long token = TokenOf(self, out live);
            return ToldOf(self.entityId, live, token, true).Keys.Add(ToldKey(Cell(spot), kind));
        }

        /// <summary>Round FX10 (review): this body had this (spot, kind) already in this session - only read, nothing
        /// noted.</summary>
        private static bool AlreadyTold(EntityAlive self, Vector3 spot, int kind)
        {
            bool live;
            long token = TokenOf(self, out live);
            Told t = ToldOf(self.entityId, live, token, false);
            return t != null && t.Keys.Contains(ToldKey(Cell(spot), kind));
        }

        /// <summary>Round FX10 (review): notes (spot, kind) for the session (live, token) taken earlier - nothing when that
        /// session is no longer hers (a newer one, a new day).</summary>
        private static void Note(int id, bool live, long token, Vector3 spot, int kind)
        {
            Told t = ToldOf(id, live, token, false);
            if (t != null) t.Keys.Add(ToldKey(Cell(spot), kind));
        }

        /// <summary>Round FX10 (review): her notes for that token - a live session's (told) or the day's (toldDay); make:
        /// start them when missing or another token's, else null then.</summary>
        private static Told ToldOf(int id, bool live, long token, bool make)
        {
            Dictionary<int, Told> map = live ? told : toldDay;
            Told t;
            if (map.TryGetValue(id, out t) && t.Token == token) return t;
            if (!make) return null;
            t = new Told { Token = token };
            map[id] = t;
            return t;
        }

        /// <summary>Her session's token: a member's live training session, else today (an automatic bout, the console). live:
        /// the former.</summary>
        private static long TokenOf(EntityAlive self, out bool live)
        {
            Member m = ScRegistry.Ready ? ScRegistry.GetMember(self.entityId) : null;
            ScTraining.Session s = m != null ? m.Train : null;
            live = s != null && s.Kind != ScTraining.KindNone;
            return SessionToken(live, live ? s.Day : 0, live ? s.Count : 0, ScCommunity.Today);
        }

        /// <summary>
        /// Her route request to spot (queued or being planned, from the task's FindPath or a straight walk handed to the route)
        /// gets the short-route test, once per request. Safe to call each update: anything else is left alone. piece (review fix
        /// 3): the gym's walk toward a piece with no spot to stand - a short route is only dropped (PieceRouteShort; no wait).
        /// </summary>
        public static void Watch(EntityAlive self, Vector3 spot, bool piece = false)
        {
            try
            {
                if (self == null) return;
                var th = GamePath.PathFinderThread.Instance as GamePath.ASPPathFinderThread;
                GamePath.PathInfo pi;
                if (th == null || !th.finishedPaths.TryGetValue(self.entityId, out pi) || pi == null) return;
                var st = pi as GamePath.PathInfoSingleTarget;
                if (st == null || st.endingCondition != null || st.state == GamePath.PathInfo.State.Done) return;
                Vector3 d = st.targetPos - spot;
                if (d.x * d.x + d.z * d.z > 1f || Mathf.Abs(d.y) > 1f) return;
                GamePath.PathInfo was;
                if (hooked.TryGetValue(self.entityId, out was) && ReferenceEquals(was, pi)) return;
                hooked[self.entityId] = pi;
                int id = self.entityId;
                st.OnPathResult += p => OnResult(id, st, spot, piece, p);
                watched++;
            }
            catch (Exception e)
            {
                ScLog.Once("route-watch", e);
            }
        }

        /// <summary>
        /// Her request's result, on the main thread before ASPPathFinder builds the route: a short one is emptied. Only the
        /// request hooked last and still her navigator's (a stopped task's Forget, or a newer request, leaves it alone), and only
        /// when her start and the spot lie on one graph (review fix 1: else the route ends at a graph's edge and is left alone) -
        /// round FX10 (review): the graph the route was planned on (PlanGraph), not any graph holding both.
        /// </summary>
        private static void OnResult(int id, GamePath.PathInfoSingleTarget st, Vector3 spot, bool piece, Path p)
        {
            try
            {
                GamePath.PathInfo was;
                if (!hooked.TryGetValue(id, out was) || !ReferenceEquals(was, st)) return;
                hooked.Remove(id);
                EntityAlive self = st.entity;
                if (self == null || self.getNavigator() == null || !ReferenceEquals(self.getNavigator().pathInfo, st)) return;
                var ab = p as ABPath;
                if (ab == null || ab.error || ab.vectorPath == null || ab.vectorPath.Count == 0) return;
                if (!OnGraph(PlanGraph(ab), ab.originalStartPoint + Origin.position, spot)) { offGrid++; return; }
                Vector3 end = ab.vectorPath[ab.vectorPath.Count - 1] + Origin.position;
                float flat, dy;
                if (piece)
                {
                    if (!PieceRouteShort(end, spot, out flat, out dy)) return;
                    ab.vectorPath.Clear();    // never walked; the task asks again in 2 s (no wait, no placement)
                    pieceDropped++;
                    if (FirstTime(self, spot, ToldPiece))
                        ScLog.Out((OnLatrine(self) ? "latrine: " : "training: ") + self.EntityName + "'s route toward her "
                                  + (OnLatrine(self) ? "latrine" : "piece") + " at " + CellText(Cell(spot))
                                  + " ends " + flat.ToString("0.0", Inv) + " m off at " + CellText(Cell(end)) + ", "
                                  + Mathf.Abs(dy).ToString("0.0", Inv) + (dy < 0f ? " m below" : " m above") + " its floor ("
                                  + StateText(ab) + ") - not walked (no spot beside the "
                                  + (OnLatrine(self) ? "latrine" : "piece") + " now)");     // round FX10 (review nit): a latrine's
                    return;
                }
                if (!RouteShort(end, spot, ab.CompleteState == PathCompleteState.Complete, out flat, out dy)) return;
                ab.vectorPath.Clear();        // never walked: OnPathFinished builds no PathEntity from an empty route
                shorts[id] = new Short { Spot = spot, End = end, State = StateText(ab), At = Time.time };
                cut++;
            }
            catch (Exception e)
            {
                ScLog.Once("route-result", e);
            }
        }

        /// <summary>
        /// Round FX10 (review): the graph a route was planned on - its start node's (ABPath.Prepare takes the node nearest to
        /// the start from AstarPath.GetNearest, which keeps the lowest graph index on a tie, and the search never leaves that
        /// graph); -1: none (no ABPath, no start node). Read in the path's callback, before A* pools it.
        /// </summary>
        public static int PlanGraph(Path p)
        {
            var ab = p as ABPath;
            return ab != null && ab.startNode != null ? (int)ab.startNode.GraphIndex : -1;
        }

        /// <summary>
        /// Review fix 1: a and b (world positions) both lie at least GridMarginCells inside the path graph at index (the game
        /// builds one 76 m across around each player, AstarManager.cGridXZSize, and for a horde's or a run's line; players
        /// more than 19 m apart get graphs of their own that overlap). Round FX10 (review): only the graph the route was
        /// planned on (PlanGraph) - another graph holding both says nothing about her route. A graph's own footprint, read off
        /// its transform: no node lookup (LayerGridGraph.GetNearest reads a null node in an empty column).
        /// </summary>
        public static bool OnGraph(int index, Vector3 a, Vector3 b)
        {
            AstarPath astar = AstarPath.active;
            NavGraph[] graphs = astar != null && astar.data != null ? astar.graphs : null;
            if (graphs == null || index < 0 || index >= graphs.Length) return false;
            var g = graphs[index] as GridGraph;
            if (g == null || g.transform == null) return false;
            Vector3 ga = g.transform.InverseTransform(a - Origin.position), gb = g.transform.InverseTransform(b - Origin.position);
            return InsideGrid(ga.x, ga.z, g.width, g.depth, GridMarginCells)
                   && InsideGrid(gb.x, gb.z, g.width, g.depth, GridMarginCells);
        }

        private static string StateText(Path p)
        {
            if (p == null) return "no route";
            switch (p.CompleteState)
            {
                case PathCompleteState.Complete: return "complete";
                case PathCompleteState.Partial: return "partial";
                case PathCompleteState.Error: return "error";
                default: return "not calculated";
            }
        }

        /// <summary>A short route to this spot seen in the last ShortKeepSeconds (taken once); another spot's or an older one is
        /// dropped (review fix 4: a task that did not run when it came in walks on and asks again).</summary>
        private static bool TakeShort(int id, Vector3 spot, out Short s)
        {
            if (!shorts.TryGetValue(id, out s)) return false;
            shorts.Remove(id);
            return Same(s.Spot, spot) && Fresh(s.At, Time.time);
        }

        private static bool Same(Vector3 a, Vector3 b)
        {
            return (a - b).sqrMagnitude < 0.25f;
        }

        /// <summary>The task stopped: her wait, a short route not taken yet and the hook go.</summary>
        public static void Forget(EntityAlive self)
        {
            if (self == null) return;
            waits.Remove(self.entityId);
            shorts.Remove(self.entityId);
            hooked.Remove(self.entityId);
        }

        /// <summary>
        /// Review fix 5: a body's state goes whole - her training session ended (ScTraining.Finish: done, stopped, death, leaving,
        /// a dropped record) or the body was forgotten (ForgetBody). Round FX10 (review): her once-a-day notes stay (toldDay),
        /// so an automatic bout's line comes once a day whatever sessions of hers end in between.
        /// </summary>
        public static void Forget(int entityId)
        {
            waits.Remove(entityId);
            shorts.Remove(entityId);
            hooked.Remove(entityId);
            diagnosedAt.Remove(entityId);
            told.Remove(entityId);
        }

        /// <summary>
        /// Round FX10 (review): the body was forgotten (ScLooks.Forget: despawned or purged, its entity id free for reuse) -
        /// Forget, and her once-a-day notes too.
        /// </summary>
        public static void ForgetBody(int entityId)
        {
            Forget(entityId);
            toldDay.Remove(entityId);
        }

        // ------------------------------------------------------------------ the wait and the placement ----

        /// <summary>
        /// The task's walk to spot, each update before its own clocks: StepNone - no short route (walk on); StepWait - she waits
        /// at a short route (she stands still; the task returns); StepPlaced - she was put on the spot facing face (the task
        /// arrives); StepGiveUp - the spot is given up (the task's own way). problem(self, state): the task's stand check (a
        /// cached delegate, so an update allocates nothing) - null fine, "" not known now (no placement this check), else why
        /// the spot is no longer hers (given up). what: "her spot" and the like.
        /// </summary>
        public static int Step(EntityAlive self, Vector3 spot, Vector3 face, string what,
                               Func<EntityAlive, object, string> problem, object state)
        {
            if (self == null) return StepNone;
            int id = self.entityId;
            float now = Time.time;
            Wait w;
            if (waits.TryGetValue(id, out w) && !Same(w.Spot, spot)) { waits.Remove(id); w = null; }
            // review fix 5: a wait the task left without its Stop (an unload, a pause) - she walks on, and a new request is judged
            if (w != null && StaleWait(w.LastStep, now)) { waits.Remove(id); w = null; stale++; return StepNone; }
            if (w == null)
            {
                Short s;
                if (!TakeShort(id, spot, out s)) return StepNone;
                ScCommunity.DropPath(self);
                // review fix 6: once a spot a session; round FX10 (review): noted only once its "route:" line is written
                // (Diagnose), so a spot whose diagnosis the 20 s limit held back gets it the next time
                if (!AlreadyTold(self, spot, ToldDiagnose)) Diagnose(self, spot, what);
                w = new Wait { Spot = spot, End = s.End, State = s.State, What = what, Since = now, NextCheck = 0f };
                if (!ScConfig.TrainingPlaceUnseen)
                {
                    gaveUp++;
                    if (FirstTime(self, spot, ToldGiveUp)) Say(self, w, "given up (TrainingPlaceUnseen is off)");
                    return StepGiveUp;
                }
                waits[id] = w;
                waited++;
            }
            w.LastStep = now;
            if (self.moveHelper != null && self.moveHelper.IsActive) self.moveHelper.Stop();
            self.SetLookPosition(spot);
            if (now < w.NextCheck) return StepWait;
            w.NextCheck = now + CheckSeconds;
            string bad = null;
            try { bad = problem != null ? problem(self, state) : null; }
            catch (Exception e) { ScLog.Once("route-stand-check", e); bad = ""; }
            if (!string.IsNullOrEmpty(bad))
            {
                waits.Remove(id);
                gaveUp++;
                if (FirstTime(self, spot, ToldGiveUp)) Say(self, w, "given up (" + bad + ")");
                return StepGiveUp;
            }
            bool known = bad == null;                 // "": a cell of it not readable now - no placement this check
            bool unseen = ScStuck.UnseenByAll(self.position, spot);
            bool free = !Occupied(self, spot);
            float waitSeconds = Mathf.Max(0f, ScConfig.TrainingPlaceWaitSeconds);
            int v = PlaceVerdict(unseen && known, free, now - w.Since, waitSeconds);
            if (v == VerdictPlace)
            {
                waits.Remove(id);
                Place(self, spot, face);
                placed++;
                Say(self, w, "placed there, nobody looking");
                return StepPlaced;
            }
            if (v == VerdictGiveUp)
            {
                waits.Remove(id);
                gaveUp++;
                if (FirstTime(self, spot, ToldGiveUp))
                    Say(self, w, "given up (" + (!known ? "the spot not readable" : !free ? "the spot stayed taken" : "in view")
                                 + " for " + waitSeconds.ToString("0", Inv) + " s)");
                return StepGiveUp;
            }
            if (!known) return StepWait;
            if (!unseen && !w.ToldSeen) { w.ToldSeen = true; Say(self, w, "waiting for you to look away"); }
            else if (unseen && !free && !w.ToldTaken) { w.ToldTaken = true; Say(self, w, "waiting for the spot to clear"); }
            return StepWait;
        }

        /// <summary>
        /// One log line: "training: &lt;name&gt;'s route to her spot at x,y,z stops d m short at x,y,z (partial) - what happened".
        /// </summary>
        private static void Say(EntityAlive self, Wait w, string tail)
        {
            // round PL1: a patient's walk to her Infirmary bed (ScPatients.Held) says "patients: "
            ScLog.Out((OnLatrine(self) ? "latrine: " : ScPatients.Held(self) ? "patients: " : "training: ") + self.EntityName + "'s route to "
                      + w.What + " at "
                      + CellText(Cell(w.Spot)) + " stops "
                      + Vector3.Distance(w.End, w.Spot).ToString("0.0", Inv) + " m short at " + CellText(Cell(w.End)) + " ("
                      + w.State + ") - " + tail);
        }

        /// <summary>
        /// Round PL1: a walk given up with no short route seen (a patient's no-gain end, ScPatients) gets the same diagnosis as a
        /// short one - her way back from the spot and the game's rules forward, one "route:" line once both are in (Diagnose; at
        /// most once per DiagnoseEverySeconds a body).
        /// </summary>
        public static void DiagnoseFor(EntityAlive self, Vector3 spot, string what)
        {
            Diagnose(self, spot, what);
        }

        /// <summary>
        /// Round INT10: her walk is round LT1's latrine job (UAITaskLatrineCleanSC), not training - its log lines start
        /// "latrine: " (a read of her train=).
        /// </summary>
        private static bool OnLatrine(EntityAlive self)
        {
            return self != null && ScTraining.LatrineOf(self.entityId) != null;
        }

        /// <summary>Another living body stands on the spot (within OccupiedMeters flat, a body's height).</summary>
        private static bool Occupied(EntityAlive self, Vector3 spot)
        {
            World world = self.world;
            if (world == null) return false;
            var box = new Bounds(spot + new Vector3(0f, 0.9f, 0f), new Vector3(1.4f, 1.8f, 1.4f));
            List<EntityAlive> near = world.GetLivingEntitiesInBounds(self, box);
            scratch.Clear();
            if (near != null) scratch.AddRange(near);
            foreach (EntityAlive e in scratch)
            {
                if (e == null || e == self || e.IsDead()) continue;
                Vector3 d = e.position - spot;
                if (d.x * d.x + d.z * d.z <= OccupiedMeters * OccupiedMeters && Mathf.Abs(d.y) < 1.8f) return true;
            }
            return false;
        }

        /// <summary>
        /// She is put on her spot facing face, as ScCommunity.Unstick moves a body: her route and move dropped, SetPosition, and
        /// the stuck rules' counters started again (a teleport is not a stall). The host moves her; clients follow by the
        /// entity's own sync.
        /// </summary>
        private static void Place(EntityAlive self, Vector3 spot, Vector3 face)
        {
            ScCommunity.DropPath(self);
            self.SetPosition(spot, true);
            float yaw = Mathf.Atan2(face.x - spot.x, face.z - spot.z) * Mathf.Rad2Deg;
            self.SetRotation(new Vector3(0f, yaw, 0f));
            self.SetLookPosition(face);
            Member m = ScRegistry.GetMember(self.entityId);
            if (m != null)
            {
                m.LastPos = spot;
                ScCommunity.ResetStill(m);
                ScStuck.ResetGain(m);
            }
        }

        // ------------------------------------------------------------------ diagnostics ----

        /// <summary>What one route said: its state, its node points (world), its length, and the steps worth naming.</summary>
        public sealed class Facts
        {
            public string State = "not asked";
            /// <summary>Review fix 2: A* called it complete (OnPathFinished then walks its last step to the target).</summary>
            public bool Complete;
            public readonly List<Vector3> Points = new List<Vector3>();
            public float Length;
            /// <summary>The first step over ClimbMax ("a -> b (down 2.0 m)"), null for none.</summary>
            public string Drop;
            /// <summary>Walking a way-back route her way: the first step she has no usable link for, null for none.</summary>
            public string Link;
            public Vector3 End { get { return Points.Count > 0 ? Points[Points.Count - 1] : Vector3.zero; } }
            /// <summary>Round FX10 (review): the graph it was planned on (PlanGraph; -1 none).</summary>
            public int Graph = -1;
        }

        /// <summary>
        /// A route's facts, read in its callback (A* pools the path right after). herWay: a way-back route (spot to her) - its
        /// steps are also checked in her direction (LinkVerdict), from her end on.
        /// </summary>
        private static Facts Read(Path p, EntityAlive self, bool herWay)
        {
            var f = new Facts
            {
                State = StateText(p), Complete = p != null && p.CompleteState == PathCompleteState.Complete, Graph = PlanGraph(p)
            };
            try
            {
                if (p == null || p.path == null) return f;
                List<GraphNode> nodes = p.path;
                for (int i = 0; i < nodes.Count; i++) f.Points.Add((Vector3)nodes[i].position + Origin.position);
                for (int i = 0; i + 1 < f.Points.Count; i++) f.Length += Vector3.Distance(f.Points[i], f.Points[i + 1]);
                int k = FirstDrop(f.Points, ClimbMax);
                if (k >= 0)
                {
                    float dy = f.Points[k + 1].y - f.Points[k].y;
                    f.Drop = CellText(Cell(f.Points[k])) + " -> " + CellText(Cell(f.Points[k + 1])) + " ("
                             + (dy < 0f ? "down " : "up ")
                             + Mathf.Abs(dy).ToString("0.0", Inv) + " m)";
                }
                if (herWay)
                {
                    for (int i = nodes.Count - 2; i >= 0; i--)
                    {
                        string why = LinkVerdict(nodes[i + 1], nodes[i], p.enabledTags, self);
                        if (why == null) continue;
                        f.Link = CellText(Cell(f.Points[i + 1])) + " -> " + CellText(Cell(f.Points[i])) + " (" + why + ")";
                        break;
                    }
                }
            }
            catch (Exception e)
            {
                ScLog.Once("route-read", e);
            }
            return f;
        }

        /// <summary>
        /// Can she step from a into b (the reverse of a way-back route's step)? null: yes by the game's own rules; else why not -
        /// no grid or extra link that way (an extra link only back: one way), the cell not walkable, its tag off for her (a
        /// break-only cell), a blocked face (vanilla's TraversalProvider), 0-XNPCCore's thin-barrier rule on a break link (when
        /// its path rules are on), or a remembered gap of her base (round nv1).
        /// </summary>
        private static string LinkVerdict(GraphNode a, GraphNode b, int enabledTags, EntityAlive self)
        {
            if (a == null || b == null) return "no node";
            int dir = -1;
            var la = a as LevelGridNode;
            if (la != null)
                for (int d = 0; d < 4; d++)
                    if (ReferenceEquals(la.GetNeighbourAlongDirection(d), b)) { dir = d; break; }
            bool extra = false, onlyBack = false;
            uint linkTag = 0;
            var ga = a as GridNodeBase;
            if (dir < 0 && ga != null && ga.connections != null)
                foreach (Connection c in ga.connections)
                {
                    if (!ReferenceEquals(c.node, b)) continue;
                    if (c.cost == uint.MaxValue) onlyBack = true;
                    else { extra = true; linkTag = c.tag; }
                }
            if (dir < 0 && !extra) return onlyBack ? "one way: only a link back" : "no link this way";
            if (!b.Walkable) return "not walkable";
            if (((enabledTags >> (int)b.Tag) & 1) == 0) return "tag " + b.Tag + " is off for her";
            var vb = b as AstarVoxelGrid.VoxelNode;
            if (dir >= 0 && vb != null && (vb.BlockerFlags & (17 << dir)) != 0)
                return "a blocked face, flags " + vb.BlockerFlags.ToString(Inv);
            if (extra && linkTag == 1)
            {
                try { if (ThinBarrier(a, b, linkTag)) return "0-XNPCCore refuses a break link across a thin barrier"; }
                catch (Exception e) { ScLog.Once("route-thin-barrier", e); }
            }
            if (ScStuck.GapAt(self, (Vector3)b.position + Origin.position)) return "a remembered gap of her base";
            return null;
        }

        /// <summary>0-XNPCCore's own pure rule (NpcPathRules) for a break link across a thin barrier. Its own method: a 0-XNPCCore
        /// without it fails here, caught by the caller.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool ThinBarrier(GraphNode a, GraphNode b, uint tag)
        {
            var va = a as AstarVoxelGrid.VoxelNode;
            var vb = b as AstarVoxelGrid.VoxelNode;
            if (va == null || vb == null) return false;
            int dir = NPCSdcsCharacters.Pure.NpcPathRules.GridDirection(vb.position.x - va.position.x,
                                                                        vb.position.z - va.position.z);
            bool floorA = NPCSdcsCharacters.Pure.NpcPathRules.StandsOnCellFloor(va.position.y);
            bool floorB = NPCSdcsCharacters.Pure.NpcPathRules.StandsOnCellFloor(vb.position.y);
            return NPCSdcsCharacters.Pure.NpcPathRules.ThinBarrierCrossing(tag, va.BlockerFlags, vb.BlockerFlags, dir,
                                                                          vb.position.y - va.position.y, floorA, floorB);
        }

        /// <summary>
        /// Round EV3 (ScEventGate.Walker): a link that would have to be broken, but between two steps of some stairs: nothing stands high
        /// between the two cells, and 0-XNPCCore's rule calls it no barrier. The rule alone is too wide: downhill it overlooks a wall that stands
        /// at the lower cell. As ThinBarrier: its own method.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool StepLink(GraphNode a, GraphNode b, uint tag)
        {
            var va = a as AstarVoxelGrid.VoxelNode;
            var vb = b as AstarVoxelGrid.VoxelNode;
            if (va == null || vb == null) return false;
            int dir = NPCSdcsCharacters.Pure.NpcPathRules.GridDirection(vb.position.x - va.position.x, vb.position.z - va.position.z);
            if (dir < 0 || dir > 3 || (va.BlockerFlags & (16 << dir)) != 0 || (vb.BlockerFlags & (16 << (dir ^ 2))) != 0) return false;
            return !ThinBarrier(a, b, tag);
        }

        /// <summary>
        /// Her own planner (ASPPathFinder, as her navigator's: 0-XNPCCore's provider swap and SC's gap postfixes apply), from from
        /// to to; done gets the facts in the callback. Not her navigator's request, so OnPathFinished leaves her route alone.
        /// Calculate nudges aiManager.partialPathHeightScale down a little each call - put back. The started path (for a block).
        /// </summary>
        private static Path AskHer(EntityAlive self, Vector3 from, Vector3 to, bool herWay, Action<Facts> done)
        {
            var pi = new GamePath.PathInfoSingleTarget(self, to, false, self.GetMoveSpeed(), null);
            var finder = new GamePath.ASPPathFinder(pi, false, self.bCanClimbLadders, self.bCanClimbVertical);
            pi.OnPathResult = p => done(Read(p, self, herWay));
            float keep = self.aiManager != null ? self.aiManager.partialPathHeightScale : 0f;
            try
            {
                finder.Calculate(from);
            }
            finally
            {
                if (self.aiManager != null) self.aiManager.partialPathHeightScale = keep;
            }
            return finder.path;
        }

        /// <summary>
        /// The game's own rules from from to to: an ABPath set up as ASPPathFinder.Calculate sets hers (tags, costs, vanilla's
        /// provider), started straight on AstarPath - no 0-XNPCCore swap (its entity is only set inside Calculate) and no SC gaps
        /// (its callback is no ASPPathFinder).
        /// </summary>
        private static Path AskGame(EntityAlive self, Vector3 from, Vector3 to, Action<Facts> done)
        {
            ABPath p = ABPath.Construct(from - Origin.position, to - Origin.position, r => done(Read(r, self, false)));
            p.calculatePartial = true;
            p.enabledTags = 265 | (self.bCanClimbLadders ? 16 : 0) | (self.height <= 1f ? 4 : 0);
            p.CanBreakBlocks = false;
            if (self.aiManager != null && self.aiManager.pathCostScale <= 99f)
            {
                p.traversalProvider = new GamePath.TraversalProvider();
                p.CostScale = self.aiManager.pathCostScale;
                p.PartialPathHeightScale = self.aiManager.partialPathHeightScale * 0.3f;
            }
            else
            {
                p.traversalProvider = new GamePath.TraversalProviderNoBreak();
                p.CostScale = 1f;
                p.PartialPathHeightScale = 0f;
            }
            AstarPath.StartPath(p);
            return p;
        }

        /// <summary>
        /// A short route was seen: her way back from the spot and the game's rules forward, asked for now; one "route:" log line
        /// when both are back (their callbacks, main thread). At most once per DiagnoseEverySeconds a body. Round FX10 (review):
        /// the line written, the spot is noted for her session as it was when asked (Note), so it is not diagnosed again.
        /// </summary>
        private static void Diagnose(EntityAlive self, Vector3 spot, string what)
        {
            try
            {
                if (self == null || AstarPath.active == null) return;
                float now = Time.time, at;
                if (diagnosedAt.TryGetValue(self.entityId, out at) && now - at < DiagnoseEverySeconds) return;
                diagnosedAt[self.entityId] = now;
                diagnosed++;
                string name = self.EntityName;
                Vector3 her = self.position;
                int id = self.entityId;
                bool live;
                long token = TokenOf(self, out live);
                Facts back = null, game = null;
                Action both = () =>
                {
                    if (back == null || game == null) return;
                    ScLog.Out("route: " + name + "'s way back from " + what + " at " + CellText(Cell(spot)) + " to her at "
                              + CellText(Cell(her))
                              + ": " + BackLine(back, her) + "; the game's rules forward: " + ForwardLine(game, spot));
                    Note(id, live, token, spot, ToldDiagnose);
                };
                AskHer(self, spot, her, true, f => { back = f; both(); });
                AskGame(self, her, spot, f => { game = f; both(); });
            }
            catch (Exception e)
            {
                ScLog.Once("route-diagnose", e);
            }
        }

        private static string BackLine(Facts f, Vector3 her)
        {
            float flat, dy;
            string ends = f.Points.Count > 0 && RouteShort(f.End, her, f.Complete, out flat, out dy)
                ? ", ends " + Vector3.Distance(f.End, her).ToString("0.0", Inv) + " m short of her at " + CellText(Cell(f.End))
                : "";
            return f.State + ", " + f.Points.Count + " nodes, " + f.Length.ToString("0.0", Inv) + " m" + ends
                   + ", first step over " + ClimbMax.ToString("0.00", Inv) + " m: " + (f.Drop ?? "none")
                   + ", walked her way the first step she has no link for: " + (f.Link ?? "none");
        }

        private static string ForwardLine(Facts f, Vector3 spot)
        {
            float flat, dy;
            string ends = f.Points.Count == 0 ? "" : RouteShort(f.End, spot, f.Complete, out flat, out dy)
                ? ", ends " + Vector3.Distance(f.End, spot).ToString("0.0", Inv) + " m short at " + CellText(Cell(f.End))
                : ", reaches the spot";
            return f.State + ", " + f.Points.Count + " nodes, " + f.Length.ToString("0.0", Inv) + " m" + ends;
        }

        // ------------------------------------------------------------------ sc route ----

        /// <summary>The counters, for sc route with no member.</summary>
        public static string Report()
        {
            return "requests watched " + watched + ", short routes dropped " + cut + ", waits " + waited + ", placed " + placed
                   + ", given up " + gaveUp + ", diagnosed " + diagnosed + ", off the path grid (not judged) " + offGrid
                   + ", walks toward a piece dropped " + pieceDropped + ", stale waits " + stale + "; waiting now " + waits.Count;
        }

        /// <summary>
        /// sc route: her own planner forward and back, and the game's rules forward, between her and spot - at once
        /// (AstarPath.BlockUntilCalculated, from the console only: never from a path callback). Lines for the console.
        /// </summary>
        public static void Explain(EntityAlive self, Vector3 spot, List<string> lines)
        {
            if (self == null || AstarPath.active == null) { lines.Add("no body or no path finder"); return; }
            Vector3 her = self.position;
            Facts fwd = null, back = null, game = null;
            AstarPath.BlockUntilCalculated(AskHer(self, her, spot, false, f => fwd = f));
            AstarPath.BlockUntilCalculated(AskHer(self, spot, her, true, f => back = f));
            AstarPath.BlockUntilCalculated(AskGame(self, her, spot, f => game = f));
            Vector3 d = spot - her;
            lines.Add(self.EntityName + " (" + self.entityId + ") at " + CellText(Cell(her)) + " to " + CellText(Cell(spot))
                      + " (flat "
                      + new Vector2(d.x, d.z).magnitude.ToString("0.0", Inv) + " m, " + (d.y >= 0f ? "up " : "down ")
                      + Mathf.Abs(d.y).ToString("0.0", Inv) + " m)");
            if (fwd != null)
            {
                lines.Add("  her planner, forward: " + ForwardLine(fwd, spot));
                lines.Add("    waypoints: " + Waypoints(fwd.Points, 40));
            }
            else lines.Add("  her planner, forward: no answer");
            if (back != null)
            {
                lines.Add("  her planner, back from the spot: " + BackLine(back, her));
                lines.Add("    waypoints: " + Waypoints(back.Points, 40));
            }
            else lines.Add("  her planner, back from the spot: no answer");
            lines.Add("  the game's rules, forward (no 0-XNPCCore rules, no SC gaps): "
                      + (game != null ? ForwardLine(game, spot) : "no answer"));
            if (game != null && game.Points.Count > 0) lines.Add("    waypoints: " + Waypoints(game.Points, 40));
            lines.Add("  her base's gaps (round nv1): " + ScStuck.GapLine(self));
            // round FX10 (review): the graph her forward route was planned on, as OnResult judges it
            int graph = fwd != null ? fwd.Graph : -1;
            lines.Add("  the path grid: " + (OnGraph(graph, her, spot)
                      ? "her and the spot on the graph her route is planned on (graph " + graph
                        + ") - a training walk's route is judged"
                      : "her and the spot not both on the graph her route is planned on (graph " + graph
                        + "; the game builds one 76 m across around each player) - not judged, walked as is"));
        }
    }
}
#endif
