using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round BX1 (decision 94; research section C): the area editor's outline in the world - SC's own client-only mesh on
    /// ScPostArrow's pattern. Its 12 edges are thin bars; only the side changed last gets a pane, faint amber, with its edges in
    /// amber (round ox1: 6 panes drawn through walls looked like an opaque box). Hidden/Internal-Colored (Unity's built-in
    /// "unity default resources" shader, the one ScPostArrow uses; its _ZTest, _ZWrite, _Cull and blend properties were read from
    /// the 3.4 build's resources; its color is the vertex color times _Color), no depth write.
    /// Round AE1 (the user: "the box shows through blocks"): the outline you can read -
    ///  - the edges in two looks, the same triangles in two submeshes: drawn solid where in plain view (_ZTest LessEqual: today's
    ///    colors) and faint where blocks hide them (_ZTest Greater: _Color's alpha FaintAlpha, a third). Where an edge runs into a
    ///    wall the solid look stops at the wall's face.
    ///  - the pane on the side changed last stays through walls (_ZTest Always, as before): a box side lies in a block face's
    ///    plane, where a depth test would flicker.
    ///  - floor tiles: a faint tint over every standable cell's floor inside the box (ScAreaFloor: not on model shapes such as
    ///    beds and chairs, nor on thin pieces such as fences and poles), depth-tested (walls hide them) and lifted TileLift
    ///    over the floor's top (a slab's, smoothed terrain's: ScAreaFloor.Heights). Worked out over frames
    ///    (ScAreaFloor.CellsPerFrame cells a frame) whenever the box changes and again every FloorRefreshSeconds while it
    ///    shows (a block placed or broken, a chunk loaded), capped at ScAreaFloor.MaxTiles; the old tiles stay until the new
    ///    ones are ready, except that a box made smaller drops the ones now outside it at once (fix round 1, review N4). A
    ///    tile mesh past 65,000 vertices gets 32-bit indices.
    ///  - render order inside the transparent queue: tiles, pane, faint edges, solid edges (each its own renderQueue).
    /// The 3.4 player cameras render deferred (GameOptionsManager.ApplyCameraOptions sets RenderingPath.DeferredShading); Unity
    /// draws the transparent queue in a forward pass after the deferred opaque pass, against the depth that pass wrote, and
    /// vanilla's own transparent overlays rely on it (SelectionBox sets _ZTest 4, LessEqual, on its materials).
    /// Shown only while this player's own editor draft is open (XUiC_ScFacilityArea.FrameTick calls Show every frame; the
    /// keeper's LateUpdate hides it the frame nobody did), so other players see nothing. Never on a dedicated server, never
    /// without a local player; a build that fails logs one line and stays off until the next world (Reset).
    /// No facility lookups: a box and a hot side in. Rounds RA1 and SA1: and the tiles' rule (Show's rule: RuleFacility, AE1's
    /// standable cells; RuleRoam, the cells roaming can use - ScCommunity.Standable over SolidFloor, no roof; RuleSafe, the
    /// cells the safe pick can use - the same with roofs). A new rule starts the tiles afresh.
    /// </summary>
    public static class ScAreaOutline
    {
        private const float EdgeWidth = 0.06f;
        internal const float FaintAlpha = 0.33f;
        internal const float TileInset = 0.06f;
        internal const float TileLift = 0.02f;
        internal const float FloorRefreshSeconds = 2f;

        // the passes: their depth tests and their places in the transparent queue (the outline mesh's submeshes 0-2, then the
        // tiles)
        internal const CompareFunction PaneTest = CompareFunction.Always;
        internal const CompareFunction FaintTest = CompareFunction.Greater;
        internal const CompareFunction SolidTest = CompareFunction.LessEqual;
        internal const CompareFunction TileTest = CompareFunction.LessEqual;
        internal const int TileQueue = 3097, PaneQueue = 3098, FaintQueue = 3099, SolidQueue = 3100;
        internal const int SubPane = 0, SubFaint = 1, SubSolid = 2, SubMeshes = 3;
        /// <summary>Rounds RA1 and SA1: the floor tiles' rules (Show's rule).</summary>
        internal const int RuleFacility = 0, RuleRoam = 1, RuleSafe = 2;

        private static GameObject root, tilesGo;
        private static Material paneMat, faintMat, solidMat, tileMat;
        private static Mesh mesh, tileMesh;
        private static bool shown, failed;
        private static int shownFrame = -10;
        private static FacBox meshBox;
        private static int meshSide = -2;
        private static Vector3 worldMin, tilesMin;

        private static ScAreaFloor floor;
        private static int floorRule = -1;        // rounds RA1 and SA1: the rule floor was made with (-1: none yet)
        private static int tilesRule = -1;        // the rule of the tiles the mesh holds
        private static bool floorWanted;          // a scan is under way (or due)
        private static FacBox floorBox;           // the box the tiles are (being) worked out for
        private static bool floorHave;            // floorBox has a scan started
        private static float floorAt = -1f;       // when the last scan finished (the refresh counts from here)
        private static FacBox tilesBox;           // the box, cells and heights the tile mesh holds now (a refresh that finds the
        private static readonly List<Vector3i> tilesShown = new List<Vector3i>();     // same ones keeps the mesh)
        private static readonly List<float> tilesHeights = new List<float>();
        private static readonly List<Vector3i> clipCells = new List<Vector3i>();      // N4's scratch lists
        private static readonly List<float> clipHeights = new List<float>();
        private static readonly List<Vector3> tileVerts = new List<Vector3>();       // FillTiles' buffers, kept (fix round 3,
        private static readonly List<Color> tileColors = new List<Color>();          // review N-c: a rebuild allocates nothing
        private static readonly List<int> tileTris = new List<int>();                // once they have grown)
        private static bool tilesValid;

        private static readonly Color Edge = new Color(1f, 0.92f, 0.45f, 0.95f);
        private static readonly Color HotEdge = new Color(1f, 0.6f, 0.12f, 1f);
        private static readonly Color HotPane = new Color(1f, 0.6f, 0.12f, 0.08f);
        internal static readonly Color Tile = new Color(0.45f, 0.95f, 0.85f, 0.2f);

        public static void Reset()
        {
            try
            {
                foreach (Material m in new[] { paneMat, faintMat, solidMat, tileMat })
                    if (m != null) UnityEngine.Object.Destroy(m);
                if (mesh != null) UnityEngine.Object.Destroy(mesh);
                if (tileMesh != null) UnityEngine.Object.Destroy(tileMesh);
                if (root != null) UnityEngine.Object.Destroy(root);
            }
            catch (Exception e)
            {
                ScLog.Once("area-outline-reset", e);
            }
            paneMat = faintMat = solidMat = tileMat = null;
            mesh = tileMesh = null;
            root = tilesGo = null;
            shown = false;
            failed = false;
            meshSide = -2;
            floor = null;
            floorRule = -1;
            tilesRule = -1;
            floorWanted = false;
            floorHave = false;
            floorAt = -1f;
            tilesValid = false;
            tilesShown.Clear();
            tilesHeights.Clear();
            ScAreaFloor.GameWorld.Forget();
        }

        /// <summary>
        /// This frame the outline shows box (inclusive cells: it covers X1..X2+1 and so on in world meters), side (0-5, -1 none)
        /// in amber, and the box's floor tiles. Client only: nothing on a dedicated server or without the local player.
        /// </summary>
        internal static void Show(FacBox box, int side)
        {
            Show(box, side, RuleFacility);
        }

        /// <summary>Rounds RA1 and SA1: Show with the floor tiles' rule (RuleFacility, RuleRoam, RuleSafe).</summary>
        internal static void Show(FacBox box, int side, int rule)
        {
            if (failed) return;
            if (GameManager.IsDedicatedServer) { Fail("a dedicated server has no screen"); return; }
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.World == null || gm.World.GetPrimaryPlayer() == null) return;
            if (root == null) Build();
            if (root == null) return;
            if (!box.Equals(meshBox) || side != meshSide)
            {
                try { Fill(mesh, box, side); }
                catch (Exception e) { ScLog.Once("area-outline-mesh", e); Reset(); failed = true; return; }
                meshBox = box;
                meshSide = side;
            }
            worldMin = new Vector3(box.X1, box.Y1, box.Z1);
            shownFrame = Time.frameCount;
            if (!shown)
            {
                shown = true;
                root.SetActive(true);
            }
            try { UseRule(rule); Floor(box); }
            catch (Exception e) { ScLog.Once("area-outline-floor", e); floorWanted = false; ScAreaFloor.GameWorld.Forget(); }
            Place();
        }

        public static void Hide()
        {
            if (!shown) return;
            shown = false;
            if (root != null) root.SetActive(false);
            // the next showing starts the tiles afresh (blocks may have changed meanwhile; it may be another box elsewhere)
            floorWanted = false;
            floorHave = false;
            ScAreaFloor.GameWorld.Forget();
            if (tileMesh != null) tileMesh.Clear();
            tilesValid = false;
            tilesShown.Clear();
            tilesHeights.Clear();
        }

        /// <summary>
        /// The keeper's LateUpdate: kept on the world's origin (it moves with the player), hidden once nobody showed it this frame
        /// or the last.
        /// </summary>
        internal static void Tick()
        {
            if (shown && Time.frameCount - shownFrame > 1) { Hide(); return; }
            if (shown) Place();
        }

        private static void Place()
        {
            if (root == null) return;
            root.transform.position = worldMin - Origin.position;
            if (tilesGo != null) tilesGo.transform.localPosition = tilesMin - worldMin;
        }

        private static void Fail(string why)
        {
            failed = true;
            ScLog.Warn("area outline: " + why + " - no outline this game");
        }

        /// <summary>
        /// One of the outline's materials: Hidden/Internal-Colored blending by alpha, both sides, no depth write, test zt (round MIL5:
        /// and the drone ring's, ScDroneRing).
        /// </summary>
        internal static Material Make(Shader s, CompareFunction zt, int queue, Color tint, string name, ref bool depthTests)
        {
            var m = new Material(s) { name = name };
            m.color = tint;                          // _Color, times the vertex colors
            if (m.HasProperty("_SrcBlend")) m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_Cull")) m.SetInt("_Cull", (int)CullMode.Off);
            if (m.HasProperty("_ZWrite")) m.SetInt("_ZWrite", 0);
            if (m.HasProperty("_ZTest")) m.SetInt("_ZTest", (int)zt);
            else depthTests = false;
            m.renderQueue = queue;
            return m;
        }

        private static void Build()
        {
            try
            {
                Shader s = Shader.Find("Hidden/Internal-Colored") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Transparent/Diffuse");
                if (s == null)
                {
                    Fail("no unlit shader found");
                    return;
                }
                bool depthTests = true;
                paneMat = Make(s, PaneTest, PaneQueue, Color.white, "ScAreaOutlinePane", ref depthTests);
                faintMat = Make(s, FaintTest, FaintQueue, new Color(1f, 1f, 1f, FaintAlpha), "ScAreaOutlineFaint", ref depthTests);
                solidMat = Make(s, SolidTest, SolidQueue, Color.white, "ScAreaOutlineSolid", ref depthTests);
                tileMat = Make(s, TileTest, TileQueue, Color.white, "ScAreaOutlineTiles", ref depthTests);

                root = new GameObject("ScAreaOutline");
                root.AddComponent<ScAreaOutlineKeeper>();
                var mf = root.AddComponent<MeshFilter>();
                var mr = root.AddComponent<MeshRenderer>();
                mesh = new Mesh { name = "ScAreaOutline" };
                mesh.MarkDynamic();
                mf.sharedMesh = mesh;
                mr.sharedMaterials = new[] { paneMat, faintMat, solidMat };     // SubPane, SubFaint, SubSolid
                Quiet(mr);

                tilesGo = new GameObject("ScAreaOutlineTiles");
                tilesGo.transform.SetParent(root.transform, false);
                var tf = tilesGo.AddComponent<MeshFilter>();
                var tr = tilesGo.AddComponent<MeshRenderer>();
                tileMesh = new Mesh { name = "ScAreaOutlineTiles" };
                tileMesh.MarkDynamic();
                tf.sharedMesh = tileMesh;
                tr.sharedMaterial = tileMat;
                Quiet(tr);

                int layer = LayerMask.NameToLayer("NotInReflections");
                if (layer >= 0) root.layer = tilesGo.layer = layer;
                root.SetActive(false);
                shown = false;
                meshSide = -2;
                floor = null;                    // rounds RA1 and SA1: made by UseRule, for the rule Show asks for
                floorRule = -1;
                floorWanted = false;
                floorHave = false;
                ScLog.Out("area outline built (shader " + s.name + (depthTests
                    ? ": edges solid in view, faint behind blocks; floor tiles depth-tested; the hot pane through walls)"
                    : ", no _ZTest: every pass at the shader's own depth test)"));
            }
            catch (Exception e)
            {
                ScLog.Once("area-outline-build", e);
                Reset();
                failed = true;   // not rebuilt every frame after a failure; a new game tries again
            }
        }

        private static void Quiet(MeshRenderer r)
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        /// <summary>
        /// Rounds RA1 and SA1: the finder for rule (a new one when the rule changes: the scan starts afresh and the old rule's
        /// tiles go at once).
        /// </summary>
        private static void UseRule(int rule)
        {
            if (rule != RuleRoam && rule != RuleSafe) rule = RuleFacility;
            if (floor != null && floorRule == rule) return;
            floor = rule == RuleFacility
                ? new ScAreaFloor(ScAreaFloor.GameWorld.Loaded, ScAreaFloor.GameWorld.Cell, ScAreaFloor.GameWorld.Top)
                : new ScAreaFloor(ScAreaFloor.GameWorld.Loaded, ScAreaFloor.GameWorld.StandCell, ScAreaFloor.GameWorld.Top,
                                  rule == RuleRoam ? ScAreaFloor.GameWorld.RoamKeep : ScAreaFloor.GameWorld.StandRange);
            floorRule = rule;
            floorWanted = false;
            floorHave = false;
            ScAreaFloor.GameWorld.Forget();
            if (tilesValid && tilesRule != rule)
            {
                if (tileMesh != null) tileMesh.Clear();
                tilesValid = false;
                tilesShown.Clear();
                tilesHeights.Clear();
            }
        }

        /// <summary>
        /// Rounds RA1 and SA1, the editor's preview for the roam and safe kinds: the tiles shown now when they are box's under
        /// rule (a finished scan): how many, on how many levels (distinct cell heights), and whether the cap cut them.
        /// </summary>
        internal static bool FloorResult(FacBox box, int rule, out int tiles, out int levels, out bool capped)
        {
            tiles = levels = 0;
            capped = false;
            if (!tilesValid || tilesRule != rule || !tilesBox.Equals(box)) return false;
            tiles = tilesShown.Count;
            levels = Levels(tilesShown);
            capped = tiles >= ScAreaFloor.MaxTiles;
            return true;
        }

        /// <summary>How many different cell heights cells has (pure).</summary>
        internal static int Levels(List<Vector3i> cells)
        {
            var ys = new HashSet<int>();
            for (int i = 0; i < cells.Count; i++) ys.Add(cells[i].y);
            return ys.Count;
        }

        /// <summary>
        /// The floor tiles' share of a frame: a new box starts a scan, a finished one starts again after FloorRefreshSeconds; a
        /// scan under way reads ScAreaFloor.CellsPerFrame cells, and the tiles' mesh is rebuilt when it finishes with cells or
        /// heights other than the mesh holds (a refresh that found the same ones keeps it: no garbage, no upload). A new box
        /// first drops the shown tiles now outside it (fix round 1, review N4: a side pulled in no longer leaves tiles beyond it
        /// until the scan ends); a box that only grew keeps the mesh as it is.
        /// </summary>
        private static void Floor(FacBox box)
        {
            if (floor == null || tileMesh == null) return;
            float now = Time.unscaledTime;
            if (!floorHave || !box.Equals(floorBox))
            {
                floorBox = box;
                floorHave = true;
                floorWanted = true;
                floor.Start(box);
                if (tilesValid && ScAreaFloor.Clip(box, tilesShown, tilesHeights, clipCells, clipHeights)) ShowTiles(box, clipCells, clipHeights);
            }
            else if (!floorWanted && now - floorAt >= FloorRefreshSeconds)
            {
                floorWanted = true;
                floor.Start(box);
            }
            if (!floorWanted) return;
            if (!floor.Step(ScAreaFloor.CellsPerFrame)) return;
            floorWanted = false;
            floorAt = now;
            ScAreaFloor.GameWorld.Forget();
            if (tilesValid && tilesBox.Equals(floor.Box) && ScAreaFloor.Same(tilesShown, tilesHeights, floor.Tiles, floor.Heights)) return;
            ShowTiles(floor.Box, floor.Tiles, floor.Heights);
            if (!ScConfig.Verbose) return;          // fix round 3 (review N-c): the line's string only when it is logged
            ScLog.Verbose("area outline: " + floor.Tiles.Count + " floor tiles" + (floor.Capped ? " (capped at " + ScAreaFloor.MaxTiles + ")" : "")
                          + " in " + floor.Box.SizeX + "x" + floor.Box.SizeZ + "x" + floor.Box.SizeY + ": " + floor.Cells + " cells, "
                          + floor.SkippedColumns + " columns not loaded, " + floor.Frames + " frames, "
                          + floor.Ms.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " ms (longest frame "
                          + floor.WorstMs.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " ms)");
        }

        /// <summary>The tile mesh shows cells (at heights) for box: rebuilt, and remembered for the next comparison.</summary>
        private static void ShowTiles(FacBox box, List<Vector3i> cells, List<float> cellHeights)
        {
            tilesMin = new Vector3(box.X1, box.Y1, box.Z1);
            FillTiles(tileMesh, box, cells, cellHeights);
            tilesBox = box;
            tilesRule = floorRule;
            if (!ReferenceEquals(cells, tilesShown))
            {
                tilesShown.Clear();
                tilesShown.AddRange(cells);
                tilesHeights.Clear();
                tilesHeights.AddRange(cellHeights);
            }
            tilesValid = true;
            Place();
        }

        /// <summary>
        /// The tiles' mesh, its origin at box's min corner: one quad per cell, TileInset in from the cell's sides, TileLift over
        /// its floor's top (the cell's bottom plus its height, ScAreaFloor.Heights; none given: 0). 32-bit indices past 65,000
        /// vertices (ScAreaFloor.NeedsUInt32). Pure but for m and the three buffers it refills (fix round 3, review N-c: it
        /// made three new lists a rebuild, megabytes a second at the cap with a shrink key held; Mesh.SetVertices, SetColors
        /// and SetTriangles copy out of a List without allocating).
        /// </summary>
        internal static void FillTiles(Mesh m, FacBox box, List<Vector3i> cells, List<float> cellHeights)
        {
            int n = cells.Count;
            List<Vector3> v = tileVerts;
            List<Color> c = tileColors;
            List<int> t = tileTris;
            v.Clear();
            c.Clear();
            t.Clear();
            if (v.Capacity < n * 4) v.Capacity = n * 4;
            if (c.Capacity < n * 4) c.Capacity = n * 4;
            if (t.Capacity < n * 6) t.Capacity = n * 6;
            float lo = TileInset, hi = 1f - TileInset;
            for (int i = 0; i < n; i++)
            {
                Vector3i p = cells[i];
                float h = cellHeights != null && i < cellHeights.Count ? cellHeights[i] : 0f;
                float x = p.x - box.X1, y = p.y - box.Y1 + h + TileLift, z = p.z - box.Z1;
                Quad(v, c, t, new Vector3(x + lo, y, z + lo), new Vector3(x + hi, y, z + lo), new Vector3(x + hi, y, z + hi), new Vector3(x + lo, y, z + hi), Tile);
            }
            m.Clear();
            m.indexFormat = ScAreaFloor.NeedsUInt32(v.Count) ? IndexFormat.UInt32 : IndexFormat.UInt16;
            m.SetVertices(v);
            m.SetColors(c);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
        }

        /// <summary>
        /// The outline mesh for box with its min corner at the origin: submesh SubPane holds one faint amber pane on the side
        /// changed last (none while no side is hot); SubFaint and SubSolid hold the same 12 edge bars (the faint and the solid
        /// pass), those of the hot side in amber. Pure but for m.
        /// </summary>
        internal static void Fill(Mesh m, FacBox box, int side)
        {
            float sx = box.SizeX, sy = box.SizeY, sz = box.SizeZ;
            var v = new List<Vector3>(320);
            var c = new List<Color>(320);
            var pane = new List<int>(6);
            var edges = new List<int>(480);
            // the one pane, on the hot side only (round ox1: 6 panes through walls read as an opaque box): North z=sz, South z=0,
            // East x=sx, West x=0, Up y=sy, Down y=0 (ScFacilityArea's side numbers); none while no side is hot
            if (side == ScFacilityArea.North) Quad(v, c, pane, new Vector3(0, 0, sz), new Vector3(sx, 0, sz), new Vector3(sx, sy, sz), new Vector3(0, sy, sz), HotPane);
            else if (side == ScFacilityArea.South) Quad(v, c, pane, new Vector3(0, 0, 0), new Vector3(sx, 0, 0), new Vector3(sx, sy, 0), new Vector3(0, sy, 0), HotPane);
            else if (side == ScFacilityArea.East) Quad(v, c, pane, new Vector3(sx, 0, 0), new Vector3(sx, 0, sz), new Vector3(sx, sy, sz), new Vector3(sx, sy, 0), HotPane);
            else if (side == ScFacilityArea.West) Quad(v, c, pane, new Vector3(0, 0, 0), new Vector3(0, 0, sz), new Vector3(0, sy, sz), new Vector3(0, sy, 0), HotPane);
            else if (side == ScFacilityArea.Up) Quad(v, c, pane, new Vector3(0, sy, 0), new Vector3(sx, sy, 0), new Vector3(sx, sy, sz), new Vector3(0, sy, sz), HotPane);
            else if (side == ScFacilityArea.Down) Quad(v, c, pane, new Vector3(0, 0, 0), new Vector3(sx, 0, 0), new Vector3(sx, 0, sz), new Vector3(0, 0, sz), HotPane);
            // the edges: 4 along each axis, each a thin bar; an edge is hot when it bounds the hot side
            float[] xs = { 0f, sx }, ys = { 0f, sy }, zs = { 0f, sz };
            foreach (float y in ys) foreach (float z in zs)
                Bar(v, c, edges, new Vector3(0, y, z), new Vector3(sx, y, z), Hot(side, -1, y == sy ? 1 : 0, z == sz ? 1 : 0));
            foreach (float x in xs) foreach (float z in zs)
                Bar(v, c, edges, new Vector3(x, 0, z), new Vector3(x, sy, z), Hot(side, x == sx ? 1 : 0, -1, z == sz ? 1 : 0));
            foreach (float x in xs) foreach (float y in ys)
                Bar(v, c, edges, new Vector3(x, y, 0), new Vector3(x, y, sz), Hot(side, x == sx ? 1 : 0, y == sy ? 1 : 0, -1));
            m.Clear();
            m.subMeshCount = SubMeshes;
            m.SetVertices(v);
            m.SetColors(c);
            m.SetTriangles(pane, SubPane);
            m.SetTriangles(edges, SubFaint);     // drawn where blocks hide them (FaintTest), at FaintAlpha
            m.SetTriangles(edges, SubSolid);     // drawn where in view (SolidTest)
            m.RecalculateBounds();
        }

        /// <summary>
        /// An edge's color: amber when it lies on the hot side (hx/hy/hz: which end of that axis the edge sits at, -1 along it).
        /// </summary>
        private static Color Hot(int side, int hx, int hy, int hz)
        {
            bool hot = (side == ScFacilityArea.East && hx == 1) || (side == ScFacilityArea.West && hx == 0)
                       || (side == ScFacilityArea.Up && hy == 1) || (side == ScFacilityArea.Down && hy == 0)
                       || (side == ScFacilityArea.North && hz == 1) || (side == ScFacilityArea.South && hz == 0);
            return hot ? HotEdge : Edge;
        }

        private static void Quad(List<Vector3> v, List<Color> c, List<int> t, Vector3 a, Vector3 b, Vector3 d, Vector3 e, Color col)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(d); v.Add(e);
            c.Add(col); c.Add(col); c.Add(col); c.Add(col);
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
            t.Add(i); t.Add(i + 2); t.Add(i + 3);
        }

        /// <summary>
        /// A bar EdgeWidth square around the segment a-b (along one axis): its 4 long faces (both sides drawn: _Cull Off).
        /// </summary>
        private static void Bar(List<Vector3> v, List<Color> c, List<int> t, Vector3 a, Vector3 b, Color col)
        {
            float h = EdgeWidth * 0.5f;
            Vector3 dir = b - a;
            Vector3 u, w;
            if (Mathf.Abs(dir.x) > 0.001f) { u = new Vector3(0, h, 0); w = new Vector3(0, 0, h); }
            else if (Mathf.Abs(dir.y) > 0.001f) { u = new Vector3(h, 0, 0); w = new Vector3(0, 0, h); }
            else { u = new Vector3(h, 0, 0); w = new Vector3(0, h, 0); }
            Vector3 a0 = a - u - w, a1 = a + u - w, a2 = a + u + w, a3 = a - u + w;
            Vector3 b0 = b - u - w, b1 = b + u - w, b2 = b + u + w, b3 = b - u + w;
            Quad(v, c, t, a0, a1, b1, b0, col);
            Quad(v, c, t, a1, a2, b2, b1, col);
            Quad(v, c, t, a2, a3, b3, b2, col);
            Quad(v, c, t, a3, a0, b0, b3, col);
        }
    }

    /// <summary>Keeps the area outline on the world's origin and hides it the frame nothing shows it.</summary>
    public class ScAreaOutlineKeeper : MonoBehaviour
    {
        private void LateUpdate()
        {
            ScAreaOutline.Tick();
        }
    }
}
