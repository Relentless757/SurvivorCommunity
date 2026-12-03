using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round BX1 (decision 94; research section C): the facility area editor's outline in the world - SC's own client-only mesh on
    /// ScPostArrow's pattern. Its 12 edges are thin bars; only the side changed last gets a pane, faint amber, with its edges in
    /// amber (round ox1: 6 panes drawn through walls looked like an opaque box). It draws through walls: Hidden/Internal-Colored
    /// (Unity's built-in "unity default resources" shader, the one ScPostArrow uses; its _ZTest property was read from the 3.4
    /// build's resources) with _ZTest Always and no depth write.
    /// Shown only while this player's own editor draft is open (XUiC_ScFacilityArea.FrameTick calls Show every frame; the
    /// keeper's LateUpdate hides it the frame nobody did), so other players see nothing. Never on a dedicated server, never
    /// without a local player; a build that fails logs one line and stays off until the next world (Reset).
    /// </summary>
    public static class ScAreaOutline
    {
        private const float EdgeWidth = 0.06f;

        private static GameObject root;
        private static Material mat;
        private static Mesh mesh;
        private static bool shown, failed;
        private static int shownFrame = -10;
        private static FacBox meshBox;
        private static int meshSide = -2;
        private static Vector3 worldMin;

        private static readonly Color Edge = new Color(1f, 0.92f, 0.45f, 0.95f);
        private static readonly Color HotEdge = new Color(1f, 0.6f, 0.12f, 1f);
        private static readonly Color HotPane = new Color(1f, 0.6f, 0.12f, 0.08f);

        public static void Reset()
        {
            try
            {
                if (mat != null) UnityEngine.Object.Destroy(mat);
                if (mesh != null) UnityEngine.Object.Destroy(mesh);
                if (root != null) UnityEngine.Object.Destroy(root);
            }
            catch (Exception e)
            {
                ScLog.Once("area-outline-reset", e);
            }
            mat = null;
            mesh = null;
            root = null;
            shown = false;
            failed = false;
            meshSide = -2;
        }

        /// <summary>
        /// This frame the outline shows box (inclusive cells: it covers X1..X2+1 and so on in world meters), side (0-5, -1 none) in
        /// amber. Client only: nothing on a dedicated server or without the local player.
        /// </summary>
        internal static void Show(FacBox box, int side)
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
            Place();
        }

        public static void Hide()
        {
            if (!shown) return;
            shown = false;
            if (root != null) root.SetActive(false);
        }

        /// <summary>The keeper's LateUpdate: kept on the world's origin (it moves with the player), hidden once nobody showed it this frame or the last.</summary>
        internal static void Tick()
        {
            if (shown && Time.frameCount - shownFrame > 1) { Hide(); return; }
            if (shown) Place();
        }

        private static void Place()
        {
            if (root != null) root.transform.position = worldMin - Origin.position;
        }

        private static void Fail(string why)
        {
            failed = true;
            ScLog.Warn("area outline: " + why + " - no outline this game");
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
                mat = new Material(s);
                mat.color = Color.white;                 // the vertex colors carry the tints
                if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                if (mat.HasProperty("_Cull")) mat.SetInt("_Cull", (int)CullMode.Off);
                if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
                bool through = mat.HasProperty("_ZTest");
                if (through) mat.SetInt("_ZTest", (int)CompareFunction.Always);     // through walls
                mat.renderQueue = 3100;

                root = new GameObject("ScAreaOutline");
                root.AddComponent<ScAreaOutlineKeeper>();
                var mf = root.AddComponent<MeshFilter>();
                var mr = root.AddComponent<MeshRenderer>();
                mesh = new Mesh { name = "ScAreaOutline" };
                mesh.MarkDynamic();
                mf.sharedMesh = mesh;
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                int layer = LayerMask.NameToLayer("NotInReflections");
                if (layer >= 0) root.layer = layer;
                root.SetActive(false);
                shown = false;
                meshSide = -2;
                ScLog.Out("area outline built (shader " + s.name + (through ? ", drawn through walls" : ", no _ZTest: hidden behind walls") + ")");
            }
            catch (Exception e)
            {
                ScLog.Once("area-outline-build", e);
                Reset();
                failed = true;   // not rebuilt every frame after a failure; a new game tries again
            }
        }

        /// <summary>
        /// The mesh for box with its min corner at the origin: 12 edge bars, plus one faint amber pane on the side changed last,
        /// whose 4 edges are amber too.
        /// Pure but for m.
        /// </summary>
        internal static void Fill(Mesh m, FacBox box, int side)
        {
            float sx = box.SizeX, sy = box.SizeY, sz = box.SizeZ;
            var v = new List<Vector3>(320);
            var c = new List<Color>(320);
            var t = new List<int>(480);
            // the one pane, on the hot side only (round ox1: 6 panes through walls read as an opaque box): North z=sz, South z=0,
            // East x=sx, West x=0, Up y=sy, Down y=0 (ScFacilityArea's side numbers); none while no side is hot
            if (side == ScFacilityArea.North) Quad(v, c, t, new Vector3(0, 0, sz), new Vector3(sx, 0, sz), new Vector3(sx, sy, sz), new Vector3(0, sy, sz), HotPane);
            else if (side == ScFacilityArea.South) Quad(v, c, t, new Vector3(0, 0, 0), new Vector3(sx, 0, 0), new Vector3(sx, sy, 0), new Vector3(0, sy, 0), HotPane);
            else if (side == ScFacilityArea.East) Quad(v, c, t, new Vector3(sx, 0, 0), new Vector3(sx, 0, sz), new Vector3(sx, sy, sz), new Vector3(sx, sy, 0), HotPane);
            else if (side == ScFacilityArea.West) Quad(v, c, t, new Vector3(0, 0, 0), new Vector3(0, 0, sz), new Vector3(0, sy, sz), new Vector3(0, sy, 0), HotPane);
            else if (side == ScFacilityArea.Up) Quad(v, c, t, new Vector3(0, sy, 0), new Vector3(sx, sy, 0), new Vector3(sx, sy, sz), new Vector3(0, sy, sz), HotPane);
            else if (side == ScFacilityArea.Down) Quad(v, c, t, new Vector3(0, 0, 0), new Vector3(sx, 0, 0), new Vector3(sx, 0, sz), new Vector3(0, 0, sz), HotPane);
            // the edges: 4 along each axis, each a thin bar; an edge is hot when it bounds the hot side
            float[] xs = { 0f, sx }, ys = { 0f, sy }, zs = { 0f, sz };
            foreach (float y in ys) foreach (float z in zs)
                Bar(v, c, t, new Vector3(0, y, z), new Vector3(sx, y, z), Hot(side, -1, y == sy ? 1 : 0, z == sz ? 1 : 0));
            foreach (float x in xs) foreach (float z in zs)
                Bar(v, c, t, new Vector3(x, 0, z), new Vector3(x, sy, z), Hot(side, x == sx ? 1 : 0, -1, z == sz ? 1 : 0));
            foreach (float x in xs) foreach (float y in ys)
                Bar(v, c, t, new Vector3(x, y, 0), new Vector3(x, y, sz), Hot(side, x == sx ? 1 : 0, y == sy ? 1 : 0, -1));
            m.Clear();
            m.SetVertices(v);
            m.SetColors(c);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
        }

        /// <summary>An edge's color: amber when it lies on the hot side (hx/hy/hz: which end of that axis the edge sits at, -1 along it).</summary>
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

        /// <summary>A bar EdgeWidth square around the segment a-b (along one axis): its 4 long faces (both sides drawn: _Cull Off).</summary>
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
