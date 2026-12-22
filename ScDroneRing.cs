using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round MIL5: the ring the drone strike's aiming mode shows (ScDroneAim) - SC's own client-only mesh on ScAreaOutline's and
    /// ScPostArrow's pattern, for the player who aims and nobody else. It is centered on the real impact point (ScMilDrone.TopOf: the
    /// first thing the missile meets from the sky on that column). Round MIL5a: two circles - a bright one at the radius of the full
    /// damage, and a fainter one (ReachAlpha, a lower curtain) at the blast's reach, where the damage is down to nothing; only the
    /// second when the full radius is under a meter. Each is a flat band lying on what the missile would meet round it (each of the
    /// Segments points at its own column's top, at most DrapeShare of the radius over or under the center), a low
    /// curtain over the band that fades upward (a flat band is a thin line seen from far off; the curtain grows with the distance), and
    /// a cross with a short post at the center. Two looks of the same triangles: solid where in plain view, faint where blocks
    /// hide them. Allowed or refused is the material's color alone, both circles'.
    /// The mesh is made again when the column, its top, a radius or the curtain's height changes, and every RefreshSeconds (blocks
    /// break). Hidden the frame nobody shows it (the keeper's LateUpdate), and gone with the world (Reset). A build that fails logs one
    /// line and stays off until the next world.
    /// </summary>
    public static class ScDroneRing
    {
        private const int Segments = 90;
        private const float Band = 0.35f, Lift = 0.06f, DrapeShare = 0.4f, ReachAlpha = 0.4f, RefreshSeconds = 1f;
        private static readonly Color Allowed = new Color(0.45f, 0.95f, 0.85f, 0.9f), Refused = new Color(1f, 0.24f, 0.18f, 0.95f);

        private static GameObject root;
        private static Material faintMat, solidMat;
        private static Mesh mesh;
        private static bool shown, failed;
        private static int shownFrame = -10;
        private static Vector3 center;

        private static int meshX, meshZ, meshTop;
        private static float meshFull = -1f, meshReach = -1f, meshTall, meshAt;
        private static bool colorAllowed;

        private static readonly List<Vector3> verts = new List<Vector3>();
        private static readonly List<Color> colors = new List<Color>();
        private static readonly List<int> tris = new List<int>();

        /// <summary>Per world (ScDroneAim.Reset).</summary>
        public static void Reset()
        {
            try
            {
                if (faintMat != null) UnityEngine.Object.Destroy(faintMat);
                if (solidMat != null) UnityEngine.Object.Destroy(solidMat);
                if (mesh != null) UnityEngine.Object.Destroy(mesh);
                if (root != null) UnityEngine.Object.Destroy(root);
            }
            catch (Exception e)
            {
                ScLog.Once("drone-ring-reset", e);
            }
            faintMat = solidMat = null;
            mesh = null;
            root = null;
            shown = failed = false;
            meshReach = -1f;
        }

        /// <summary>This frame the ring shows on the column x, z, whose top block is top, seen from distance m away. full, reach: the radii of the full damage and of the blast's end.</summary>
        internal static void Show(World w, int x, int z, int top, float full, float reach, float distance, bool allowed)
        {
            if (failed || w == null) return;
            if (root == null) Build();
            if (root == null) return;
            float tall = Mathf.Clamp(Mathf.Round(distance * 0.06f) * 0.25f, 0.5f, 3f);
            if (x != meshX || z != meshZ || top != meshTop || full != meshFull || reach != meshReach || tall != meshTall || Time.unscaledTime - meshAt > RefreshSeconds)
            {
                try { Fill(w, x, z, top, full, reach, tall); }
                catch (Exception e) { ScLog.Once("drone-ring-mesh", e); Reset(); failed = true; return; }
                meshX = x;
                meshZ = z;
                meshTop = top;
                meshFull = full;
                meshReach = reach;
                meshTall = tall;
                meshAt = Time.unscaledTime;
            }
            if (allowed != colorAllowed)
            {
                colorAllowed = allowed;
                Paint();
            }
            center = new Vector3(x + 0.5f, top + 1f, z + 0.5f);
            shownFrame = Time.frameCount;
            if (!shown)
            {
                shown = true;
                root.SetActive(true);
            }
            root.transform.position = center - Origin.position;
        }

        public static void Hide()
        {
            if (!shown) return;
            shown = false;
            if (root != null) root.SetActive(false);
        }

        /// <summary>The keeper's LateUpdate: on the world's origin (it moves with the player), hidden once nobody showed it this frame or the last.</summary>
        internal static void Tick()
        {
            if (!shown) return;
            if (Time.frameCount - shownFrame > 1) Hide();
            else root.transform.position = center - Origin.position;
        }

        private static void Paint()
        {
            Color c = colorAllowed ? Allowed : Refused;
            solidMat.color = c;
            faintMat.color = new Color(c.r, c.g, c.b, c.a * ScAreaOutline.FaintAlpha);
        }

        private static void Build()
        {
            try
            {
                Shader s = Shader.Find("Hidden/Internal-Colored") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Transparent/Diffuse");
                if (s == null)
                {
                    failed = true;
                    ScLog.Warn("drone ring: no unlit shader found - no ring this game");
                    return;
                }
                bool depthTests = true;
                faintMat = ScAreaOutline.Make(s, ScAreaOutline.FaintTest, ScAreaOutline.FaintQueue, Color.white, "ScDroneRingFaint", ref depthTests);
                solidMat = ScAreaOutline.Make(s, ScAreaOutline.SolidTest, ScAreaOutline.SolidQueue, Color.white, "ScDroneRingSolid", ref depthTests);
                root = new GameObject("ScDroneRing");
                root.AddComponent<ScDroneRingKeeper>();
                var mf = root.AddComponent<MeshFilter>();
                var mr = root.AddComponent<MeshRenderer>();
                mesh = new Mesh { name = "ScDroneRing" };
                mesh.MarkDynamic();
                mf.sharedMesh = mesh;
                mr.sharedMaterials = new[] { faintMat, solidMat };
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                int layer = LayerMask.NameToLayer("NotInReflections");
                if (layer >= 0) root.layer = layer;
                root.SetActive(false);
                shown = false;
                meshReach = -1f;
                colorAllowed = true;
                Paint();
                ScLog.Out("drone ring built (shader " + s.name + (depthTests ? ")" : ", no _ZTest)"));
            }
            catch (Exception e)
            {
                ScLog.Once("drone-ring-build", e);
                Reset();
                failed = true;                 // not built again every frame; the next world tries again
            }
        }

        /// <summary>The mesh round the center (0, 0, 0: the middle of the top block's upper face).</summary>
        private static void Fill(World w, int x, int z, int top, float fullRadius, float reach, float tall)
        {
            verts.Clear();
            colors.Clear();
            tris.Clear();
            Color full = Color.white, none = new Color(1f, 1f, 1f, 0f);
            if (fullRadius >= 1f)
            {
                Circle(w, x, z, top, fullRadius, tall, 1f);
                Circle(w, x, z, top, reach, tall * 0.5f, ReachAlpha);
            }
            else Circle(w, x, z, top, reach, tall, 1f);
            const float arm = 0.9f, half = 0.07f;
            float post = tall * 1.5f;
            Quad(new Vector3(-arm, Lift, -half), new Vector3(arm, Lift, -half), new Vector3(arm, Lift, half), new Vector3(-arm, Lift, half), full, full);
            Quad(new Vector3(-half, Lift, -arm), new Vector3(half, Lift, -arm), new Vector3(half, Lift, arm), new Vector3(-half, Lift, arm), full, full);
            Quad(new Vector3(-half, 0f, 0f), new Vector3(half, 0f, 0f), new Vector3(half, post, 0f), new Vector3(-half, post, 0f), full, none);
            Quad(new Vector3(0f, 0f, -half), new Vector3(0f, 0f, half), new Vector3(0f, post, half), new Vector3(0f, post, -half), full, none);
            mesh.Clear();
            mesh.subMeshCount = 2;
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);              // drawn where blocks hide them, faint
            mesh.SetTriangles(tris, 1);              // drawn where in view
            mesh.RecalculateBounds();
        }

        /// <summary>One circle: its band and its curtain, tall m high, at this share of the color's strength.</summary>
        private static void Circle(World w, int x, int z, int top, float radius, float tall, float alpha)
        {
            Color full = new Color(1f, 1f, 1f, alpha), curtain = new Color(1f, 1f, 1f, 0.5f * alpha), none = new Color(1f, 1f, 1f, 0f);
            float inner = Mathf.Max(0.1f, radius - Band), drape = Mathf.Max(4f, DrapeShare * radius);
            Vector3 up = new Vector3(0f, tall, 0f), a = Vector3.zero, b = Vector3.zero;
            for (int i = 0; i <= Segments; i++)
            {
                float angle = i * 2f * Mathf.PI / Segments;
                Vector3 dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                int y;
                float h = ScMilDrone.TopOf(w, Mathf.FloorToInt(x + 0.5f + dir.x * radius), Mathf.FloorToInt(z + 0.5f + dir.z * radius), out y)
                    ? Mathf.Clamp(y - top, -drape, drape) : 0f;
                Vector3 c = dir * inner + new Vector3(0f, h + Lift, 0f), d = dir * radius + new Vector3(0f, h + Lift, 0f);
                if (i > 0)
                {
                    Quad(a, b, d, c, full, full);                      // the band
                    Quad(b, d, d + up, b + up, curtain, none);         // the curtain
                }
                a = c;
                b = d;
            }
        }

        /// <summary>A quad a-b-c-d: a and b in the color low, c and d in the color high.</summary>
        private static void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color low, Color high)
        {
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            colors.Add(low); colors.Add(low); colors.Add(high); colors.Add(high);
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
        }
    }

    /// <summary>Keeps the drone ring on the world's origin and hides it the frame nothing shows it.</summary>
    public class ScDroneRingKeeper : MonoBehaviour
    {
        private void LateUpdate()
        {
            ScDroneRing.Tick();
        }
    }
}
