using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round VS1 (2026-12-19): the Select Vehicle window's live 3D previews - each vehicle on GRANITE's lineup turning slowly
    /// on a turntable, drawn into a RenderTexture the window shows.
    ///
    /// CREDIT: adapted from AshfallUI's 3D view (its src/ModelStage.cs, src/VehicleBuilder.cs and src/ModelView.cs, the same
    /// author's UI mod), copied into SC so SC needs no AshfallUI. What came across unchanged in spirit: the private camera rig
    /// far below the world, inactive except while it renders (deferred lighting ignores a light's culling mask); the deferred,
    /// perspective camera with three lights fixed to it; the sun and moon off and ambient, fog and reflections pinned flat for
    /// the render, so a vehicle looks the same at noon and midnight; the unlit backdrop quad that keeps the picture opaque;
    /// the flat mesh copies read from the Transforms (the right-hand wheels are mirrored, -1 on X), LOD0 only; and the
    /// texture-streaming request for mip 0 while a vehicle is shown (the game streams mips, and this camera is not one it
    /// counts, so the copies would draw from blurry low mips).
    ///
    /// WHAT IS SC'S OWN. GRANITE's vehicles are not in the world, so there is no entity to copy: the copy is made from the
    /// vehicle entity class's own prefab, loaded as the game loads it to spawn one (LoadManager.LoadAsset of the class's
    /// prefabPath, asynchronously) and never instantiated - the asset itself is walked, so none of its scripts' Awake or Start
    /// runs. Only renderers come across (MeshFilter meshes; a skinned mesh's sharedMesh, unposed): colliders, particles,
    /// lights and audio are left behind. vehicles.xml's mod parts are shown as the vehicle comes, without mods: a part's modT
    /// hidden (unless it only turns, modRot), its modHideT shown. Its headlights are off, as the game spawns one
    /// (VPHeadlight.SetMods -> UpdateOn): every Headlight part's transform (the beams) and modOnT left out, and its lens (the
    /// first mesh under its matT, the material whose emission the game blackens) drawn with a black _EmissionColor (a property
    /// block on the copy; the shared material is untouched). Tail lights are left as the paint material has them (the game
    /// only sets them when the lights are switched). Several vehicles live on the rig at once, each under its own
    /// holder, and a render shows only its own. Layer 27 (ScPortraits' stage layer: no game camera draws it) at (3000, -1800,
    /// 0), a place of its own (ScPortraits' stage is at y -1000, AshfallUI's at -1400, RE Inventory's at -1000), named
    /// scVehiclePreviewStage, so all of them can run at once. A wide card is framed by the turntable's circle across and the
    /// vehicle's height up and down, not by a sphere (which leaves a long, low vehicle small in a wide frame).
    ///
    /// LIFETIME. The loaded prefabs are kept for the session (a second opening shows them at once). A page's copies and their
    /// textures' mip requests go when the window leaves that page (Drop: a copy is rebuilt from its loaded prefab in a frame),
    /// so at most one page's vehicles (six) are held at full resolution; the rig, the rest of the copies and their requests
    /// when the window closes (Clear); the prefabs' handles and every preview texture still alive (a window whose OnClose
    /// never came, as on a disconnect) when the world ends (Reset). Main thread only.
    /// </summary>
    internal static class ScVehiclePreview
    {
        public enum State { Missing, Loading, Ready, Failed }

        private const int Layer = 27;                                   // ScPortraits.StageLayer: culled by every game camera
        private static readonly Vector3 RigPos = new Vector3(3000f, -1800f, 0f);
        private const string RigName = "scVehiclePreviewStage";
        private const float Fov = 20f;
        private static readonly Color Backing = new Color(0.047f, 0.043f, 0.039f, 1f);

        /// <summary>A vehicle prefab being loaded or loaded (by entity class name), for the session.</summary>
        private sealed class Load
        {
            public LoadManager.AssetRequestTask<GameObject> Task;
            public bool Failed;
            public string Why = "";
        }

        /// <summary>A vehicle's copy on the rig: its holder (centered on the turntable), its framing and the textures it holds sharp.</summary>
        private sealed class Model
        {
            public Transform Holder;
            public float Across, Up, Reach;                              // the turntable circle's radius, the half height, the bounds' half diagonal
            public bool Failed;
            public string Why = "";
            public readonly List<Texture2D> Streamed = new List<Texture2D>();
        }

        private static readonly Dictionary<string, Load> loads = new Dictionary<string, Load>(StringComparer.Ordinal);
        private static readonly Dictionary<string, Model> models = new Dictionary<string, Model>(StringComparer.Ordinal);
        /// <summary>How many models want each texture at full resolution (two vehicles can share one).</summary>
        private static readonly Dictionary<Texture2D, int> wanted = new Dictionary<Texture2D, int>();
        private static readonly HashSet<string> told = new HashSet<string>(StringComparer.Ordinal);
        /// <summary>Every preview texture made and not yet dropped (Reset destroys what a window left behind).</summary>
        private static readonly HashSet<RenderTexture> textures = new HashSet<RenderTexture>();

        private static GameObject root;
        private static Transform turn;
        private static Camera cam;
        private static Transform backdrop;
        private static Material backdropMat;
        private static Texture2D backdropTex;
        private static Mesh backdropMesh;
        private static Cubemap reflection;
        private static Material opaque;
        private static bool probed;

        // ------------------------------------------------------------ the vehicles

        /// <summary>
        /// Gets a vehicle (its entity class name) ready to render: starts its prefab's load the first time, builds its copy once
        /// the load is in. Loading until then; Failed (logged once) when it has no prefab or nothing to show. Never throws.
        /// </summary>
        public static State Prepare(string vehicle)
        {
            if (string.IsNullOrEmpty(vehicle)) return State.Missing;
            try
            {
                Model m;
                if (models.TryGetValue(vehicle, out m)) return m.Failed ? State.Failed : State.Ready;
                Load l;
                if (!loads.TryGetValue(vehicle, out l))
                {
                    l = new Load();
                    loads[vehicle] = l;
                    EntityClass ec;
                    if (EntityClass.list == null || !EntityClass.list.TryGetValue(EntityClass.FromString(vehicle), out ec) || ec == null)
                    {
                        l.Failed = true;
                        l.Why = "no entity class " + vehicle;
                    }
                    else if (string.IsNullOrEmpty(ec.prefabPath))
                    {
                        l.Failed = true;
                        l.Why = "its entity class names no prefab";
                    }
                    else
                    {
                        try { l.Task = LoadManager.LoadAsset<GameObject>(ec.prefabPath, (Action<GameObject>)null, null, false, false); }   // as EntityInstanceAssets.Load, async
                        catch (Exception)
                        {
                            // A bundle that isn't there (a mod's vehicle whose bundle this machine lacks): AssetBundleManager.GetAsync
                            // gives null, and the task's Complete, run at once, throws a NullReferenceException out of LoadAsset.
                            // The card shows the vehicle symbol and the log one line, not a stack trace.
                            l.Task = null;
                            l.Failed = true;
                            l.Why = "its asset bundle did not load: " + ec.prefabPath;
                        }
                    }
                }
                if (l.Failed) return Fail(vehicle, l.Why);
                if (l.Task == null) return Fail(vehicle, "no load");
                if (!l.Task.IsDone) return State.Loading;
                GameObject asset = l.Task.Asset;
                if (asset == null) { l.Failed = true; l.Why = "its prefab did not load"; return Fail(vehicle, l.Why); }
                m = Build(vehicle, asset);
                models[vehicle] = m;
                if (m.Failed) return Fail(vehicle, m.Why);
                return State.Ready;
            }
            catch (Exception e)
            {
                ScLog.Once("vehicle-preview-prepare", e);
                if (!models.ContainsKey(vehicle)) models[vehicle] = new Model { Failed = true, Why = "an exception" };
                return State.Failed;
            }
        }

        private static State Fail(string vehicle, string why)
        {
            if (told.Add(vehicle)) ScLog.Out("vehicle preview: no 3D preview of " + vehicle + " (" + why + "); its card shows the vehicle symbol");
            return State.Failed;
        }

        /// <summary>The copy of a loaded prefab on the rig (its holder inactive until a render shows it), or a failed model with why.</summary>
        private static Model Build(string vehicle, GameObject asset)
        {
            var m = new Model();
            EnsureRig();
            root.SetActive(true);
            try
            {
                turn.localRotation = Quaternion.identity;
                Transform holder = Child("v_" + vehicle, turn);
                string fail;
                Transform copy = Copy(asset.transform, vehicle, holder, out fail);
                Bounds local;
                if (copy == null || !LocalBounds(copy, out local))
                {
                    UnityEngine.Object.Destroy(holder.gameObject);
                    m.Failed = true;
                    m.Why = copy == null ? fail : "no visible geometry";
                    return m;
                }
                Quaternion r = Quaternion.Euler(0f, 180f, 0f);
                holder.localRotation = r;
                holder.localPosition = -(r * local.center);
                Vector3 e = local.extents;
                m.Holder = holder;
                m.Across = Mathf.Max(0.05f, Mathf.Sqrt(e.x * e.x + e.z * e.z));
                m.Up = Mathf.Max(0.05f, e.y);
                m.Reach = Mathf.Max(0.05f, e.magnitude);
                FullDetail(copy, m);
                holder.gameObject.SetActive(false);
                return m;
            }
            finally
            {
                root.SetActive(false);
            }
        }

        /// <summary>
        /// The visible renderers of the prefab's mesh tree as flat copies under _parent (VehicleBuilder's way), or null with a
        /// reason. The prefab's model is its "GameObject" child (else itself, as EntityFactory takes it) and the meshes its
        /// "Mesh" child (else the model, as Vehicle takes it); the asset is only read.
        /// </summary>
        private static Transform Copy(Transform prefab, string vehicle, Transform parent, out string fail)
        {
            fail = null;
            Transform model = prefab.Find("GameObject");
            if (model == null) model = prefab;
            Transform source = model.Find("Mesh");
            if (source == null) source = model;

            var hide = new HashSet<Transform>();
            var show = new HashSet<Transform>();
            var dark = new HashSet<Renderer>();
            ModParts(vehicle, source, hide, show, dark);
            HashSet<Renderer> lower = LowerLods(source);
            Vector3 rootScale = source.lossyScale;
            if (Mathf.Abs(rootScale.x) < 1e-6f || Mathf.Abs(rootScale.y) < 1e-6f || Mathf.Abs(rootScale.z) < 1e-6f) rootScale = Vector3.one;

            var copyRoot = new GameObject("scVehicle") { layer = Layer };
            copyRoot.transform.SetParent(parent, false);
            int copied = 0;
            Renderer[] renderers = source.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || !r.enabled || lower.Contains(r) || !Shown(r.transform, source, hide, show)) continue;
                Mesh mesh = null;
                if (r is MeshRenderer)
                {
                    MeshFilter f = r.GetComponent<MeshFilter>();
                    if (f != null) mesh = f.sharedMesh;
                }
                else
                {
                    SkinnedMeshRenderer skin = r as SkinnedMeshRenderer;
                    if (skin != null) mesh = skin.sharedMesh;                // unposed: nothing on the asset to bake from
                }
                if (mesh == null) continue;                                  // particles, trails, lines: not the body

                var go = new GameObject(r.name) { layer = Layer };
                Transform t = go.transform;
                t.SetParent(copyRoot.transform, false);
                // From the Transforms, not a matrix: the right-hand wheels are mirrored, and a matrix's rotation and lossyScale
                // don't recompose into a mirrored part (VehicleBuilder's note)
                Transform from = r.transform;
                Vector3 scale = from.lossyScale;
                t.localPosition = source.InverseTransformPoint(from.position);
                t.localRotation = Quaternion.Inverse(source.rotation) * from.rotation;
                t.localScale = new Vector3(scale.x / rootScale.x, scale.y / rootScale.y, scale.z / rootScale.z);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer copy = go.AddComponent<MeshRenderer>();
                copy.sharedMaterials = r.sharedMaterials;
                copy.shadowCastingMode = ShadowCastingMode.Off;
                copy.receiveShadows = false;
                if (dark.Contains(r))
                {
                    // a headlight's lens, off: its first material's emission black, as VPHeadlight.UpdateOn sets it
                    var block = new MaterialPropertyBlock();
                    block.SetColor(EmissionColor, Color.black);
                    copy.SetPropertyBlock(block, 0);
                }
                copied++;
            }
            if (copied == 0)
            {
                UnityEngine.Object.Destroy(copyRoot);
                fail = "nothing of it is showing";
                return null;
            }
            return copyRoot.transform;
        }

        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        /// <summary>
        /// vehicles.xml's parts as the vehicle comes: a mod part's modT hidden (unless it only turns: modRot), its modHideT shown
        /// (VehiclePart.SetMods); a Headlight part off (VPHeadlight.UpdateOn at spawn): its transform and modOnT hidden, its
        /// lens (the first mesh under matT that shows) into dark.
        /// </summary>
        private static void ModParts(string vehicle, Transform source, HashSet<Transform> hide, HashSet<Transform> show, HashSet<Renderer> dark)
        {
            DynamicProperties vp = ScMilVehicles.VehicleProps(vehicle);
            if (vp == null || vp.Classes == null) return;
            foreach (KeyValuePair<string, DynamicProperties> kv in vp.Classes)
            {
                DynamicProperties part = kv.Value;
                if (part != null && string.Equals(Prop(part, "class"), "Headlight", StringComparison.OrdinalIgnoreCase)) Headlight(part, source, hide, dark);
            }
            foreach (KeyValuePair<string, DynamicProperties> kv in vp.Classes)
            {
                DynamicProperties part = kv.Value;
                if (part == null || Prop(part, "mod").Length == 0) continue;
                string modT = Prop(part, "modT"), modHideT = Prop(part, "modHideT");
                if (modT.Length > 0 && Prop(part, "modRot").Length == 0)
                {
                    Transform t = source.Find(modT);
                    if (t != null) hide.Add(t);
                }
                if (modHideT.Length > 0)
                {
                    Transform t = source.Find(modHideT);
                    if (t != null) show.Add(t);
                }
            }
        }

        /// <summary>A headlight off: its beams (transform) and its light mod's (modOnT) hidden, its lens's renderer into dark.</summary>
        private static void Headlight(DynamicProperties part, Transform source, HashSet<Transform> hide, HashSet<Renderer> dark)
        {
            foreach (string key in new[] { "transform", "modOnT" })
            {
                string path = Prop(part, key);
                Transform t = path.Length > 0 ? source.Find(path) : null;
                if (t != null) hide.Add(t);
            }
            string mat = Prop(part, "matT");
            Transform m = mat.Length > 0 ? source.Find(mat) : null;
            if (m == null) return;
            // the game takes matT's first active MeshRenderer (GetComponentInChildren): the asset is in no scene, so "active" is
            // walked by hand (Shown) below matT (matT itself may be a mod's modHideT, shown whatever its flag), with this part's
            // own beams already hidden
            var top = new HashSet<Transform> { m };
            MeshRenderer[] rs = m.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < rs.Length; i++)
            {
                if (rs[i] == null || !Shown(rs[i].transform, m, hide, top)) continue;
                dark.Add(rs[i]);
                return;
            }
        }

        private static string Prop(DynamicProperties p, string key)
        {
            string v;
            return p != null && p.Values.TryGetValue(key, out v) && v != null ? v.Trim() : "";
        }

        /// <summary>
        /// A renderer shows on the vehicle as it comes: every node from it up to the mesh tree's top is active in the asset
        /// (activeInHierarchy is false for an asset that is in no scene, so activeSelf is walked) - a mod part shown or hidden
        /// by ModParts whatever its own flag says.
        /// </summary>
        private static bool Shown(Transform t, Transform top, HashSet<Transform> hide, HashSet<Transform> show)
        {
            for (Transform n = t; n != null; n = n.parent)
            {
                if (show.Contains(n)) { if (n == top) break; continue; }
                if (hide.Contains(n) || !n.gameObject.activeSelf) return false;
                if (n == top) break;
            }
            return true;
        }

        /// <summary>Every renderer below an LOD group's first level (VehicleBuilder's): the copies have no group to pick one.</summary>
        private static HashSet<Renderer> LowerLods(Transform source)
        {
            var lower = new HashSet<Renderer>();
            LODGroup[] groups = source.GetComponentsInChildren<LODGroup>(true);
            for (int g = 0; g < groups.Length; g++)
            {
                LOD[] lods = groups[g].GetLODs();
                for (int l = 1; l < lods.Length; l++)
                {
                    Renderer[] rs = lods[l].renderers;
                    for (int i = 0; rs != null && i < rs.Length; i++) if (rs[i] != null) lower.Add(rs[i]);
                }
            }
            return lower;
        }

        /// <summary>The bounds of every renderer of the copy, in the copy's own space (the rig is active here, so the bounds are real).</summary>
        private static bool LocalBounds(Transform copy, out Bounds b)
        {
            b = new Bounds();
            bool any = false;
            Renderer[] rs = copy.GetComponentsInChildren<Renderer>(false);
            for (int i = 0; i < rs.Length; i++)
            {
                Renderer r = rs[i];
                if (r == null || !r.enabled) continue;
                Bounds wb = r.bounds;
                if (wb.size.sqrMagnitude <= 0f) continue;
                var lb = new Bounds(copy.InverseTransformPoint(wb.min), Vector3.zero);
                lb.Encapsulate(copy.InverseTransformPoint(wb.max));
                if (!any) { b = lb; any = true; }
                else b.Encapsulate(lb);
            }
            return any && b.size.sqrMagnitude > 0f;
        }

        /// <summary>Each texture the copy draws with is asked for mip 0 while it is on the rig (ModelStage.FullDetail; given back in Drop and Clear).</summary>
        private static void FullDetail(Transform copy, Model m)
        {
            m.Streamed.Clear();
            Renderer[] rs = copy.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rs.Length; i++)
            {
                Material[] mats = rs[i].sharedMaterials;
                for (int k = 0; mats != null && k < mats.Length; k++)
                {
                    if (mats[k] == null) continue;
                    int[] ids = mats[k].GetTexturePropertyNameIDs();
                    for (int j = 0; j < ids.Length; j++)
                    {
                        Texture2D t = mats[k].GetTexture(ids[j]) as Texture2D;
                        if (t == null || !t.streamingMipmaps || m.Streamed.Contains(t)) continue;
                        t.requestedMipmapLevel = 0;
                        m.Streamed.Add(t);
                        int n;
                        wanted[t] = (wanted.TryGetValue(t, out n) ? n : 0) + 1;
                    }
                }
            }
        }

        // ------------------------------------------------------------ the render

        /// <summary>
        /// Renders a ready vehicle at the turntable's angles (yaw about the vertical, then pitch: positive looks down on it) into
        /// rt, made or remade at w x h. False when it is not ready or the render failed. Never throws.
        /// </summary>
        public static bool Render(string vehicle, ref RenderTexture rt, int w, int h, float yaw, float pitch, float zoom)
        {
            Model m;
            if (string.IsNullOrEmpty(vehicle) || !models.TryGetValue(vehicle, out m) || m.Failed || m.Holder == null || w < 8 || h < 8) return false;
            EnsureRig();
            EnsureTexture(ref rt, w, h);

            AmbientMode savedMode = RenderSettings.ambientMode;
            Color savedAmbient = RenderSettings.ambientLight;
            float savedIntensity = RenderSettings.ambientIntensity;
            bool savedFog = RenderSettings.fog;
            DefaultReflectionMode savedReflMode = RenderSettings.defaultReflectionMode;
            Texture savedReflTex = RenderSettings.customReflectionTexture;
            float savedReflIntensity = RenderSettings.reflectionIntensity;
            Light sun = SkyManager.sunLight, moon = SkyManager.moonLight;
            bool sunOn = sun != null && sun.enabled, moonOn = moon != null && moon.enabled;

            root.SetActive(true);
            try
            {
                foreach (KeyValuePair<string, Model> kv in models)
                    if (kv.Value.Holder != null) kv.Value.Holder.gameObject.SetActive(ReferenceEquals(kv.Value, m));
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.5f, 0.5f, 0.5f, 1f);
                RenderSettings.ambientIntensity = 1f;
                RenderSettings.fog = false;
                EnsureReflection();
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                RenderSettings.customReflectionTexture = reflection;
                RenderSettings.reflectionIntensity = 1f;
                if (sunOn) sun.enabled = false;
                if (moonOn) moon.enabled = false;

                turn.localRotation = Quaternion.Euler(-pitch, 0f, 0f) * Quaternion.Euler(0f, yaw, 0f);

                // The framing: the turntable's circle across (whatever the yaw) and the height up and down (with what the pitch
                // shows of the top), each at the distance that fits it, the farther one kept
                float aspect = (float)w / h;
                float halfV = Fov * 0.5f * Mathf.Deg2Rad;
                float halfH = Mathf.Atan(Mathf.Tan(halfV) * aspect);
                float p = Mathf.Abs(pitch) * Mathf.Deg2Rad;
                float tall = m.Up * Mathf.Cos(p) + m.Across * Mathf.Sin(p);
                float dist = Mathf.Max(m.Across / Mathf.Sin(halfH), tall / Mathf.Sin(halfV)) * 1.06f / Mathf.Max(0.1f, zoom);
                cam.fieldOfView = Fov;
                cam.aspect = aspect;
                cam.transform.localPosition = new Vector3(0f, 0f, -dist);
                cam.transform.localRotation = Quaternion.identity;

                float back = m.Reach * 1.15f;
                if (backdrop != null)
                {
                    float d = dist + back;
                    float bh = 2f * d * Mathf.Tan(halfV) * 1.04f;
                    backdrop.localPosition = new Vector3(0f, 0f, back);
                    backdrop.localScale = new Vector3(bh * aspect, bh, 1f);
                }
                cam.nearClipPlane = Mathf.Max(0.01f, dist - m.Reach * 1.05f);
                cam.farClipPlane = dist + back + 0.05f;
                cam.targetTexture = rt;
                cam.Render();
                if (!probed)
                {
                    probed = true;
                    ScLog.Out("vehicle preview: first render " + w + "x" + h + " of " + vehicle + ", " + m.Streamed.Count + " texture(s) held at full resolution (mip streaming "
                              + (QualitySettings.streamingMipmapsActive ? "on" : "off") + ")");
                }
                return true;
            }
            catch (Exception e)
            {
                ScLog.Once("vehicle-preview-render", e);
                return false;
            }
            finally
            {
                cam.targetTexture = null;
                RenderSettings.ambientMode = savedMode;
                RenderSettings.ambientLight = savedAmbient;
                RenderSettings.ambientIntensity = savedIntensity;
                RenderSettings.fog = savedFog;
                RenderSettings.defaultReflectionMode = savedReflMode;
                RenderSettings.customReflectionTexture = savedReflTex;
                RenderSettings.reflectionIntensity = savedReflIntensity;
                if (sunOn && sun != null) sun.enabled = true;
                if (moonOn && moon != null) moon.enabled = true;
                root.SetActive(false);
            }
        }

        /// <summary>
        /// The opaque material the window's texture views draw a preview with (ModelView's): the backdrop fills the frame, but
        /// what deferred leaves in alpha is not something to rely on. Null when the build has no unlit shader (the XML's stays).
        /// </summary>
        public static Material OpaqueMaterial()
        {
            if (opaque == null)
            {
                Shader s = Shader.Find("Unlit/Texture");
                if (s == null) return null;
                opaque = new Material(s) { name = "scVehiclePreviewOpaque" };
            }
            return opaque;
        }

        /// <summary>A preview texture at w x h with mips (the deferred camera cannot multisample: the trilinear step down is the anti-aliasing).</summary>
        private static void EnsureTexture(ref RenderTexture rt, int w, int h)
        {
            if (rt != null && rt.width == w && rt.height == h)
            {
                if (!rt.IsCreated()) rt.Create();                            // lost with the device (alt-tab, resize)
                return;
            }
            DropTexture(ref rt);
            rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default)
            {
                name = "scVehiclePreview",
                useMipMap = true,
                autoGenerateMips = true,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4
            };
            rt.Create();
            textures.Add(rt);
        }

        /// <summary>A window's preview texture, released and destroyed.</summary>
        public static void DropTexture(ref RenderTexture rt)
        {
            if (ReferenceEquals(rt, null)) return;
            textures.Remove(rt);
            if (rt != null)                                              // not already destroyed (Reset at a world's end)
            {
                rt.Release();
                UnityEngine.Object.Destroy(rt);
            }
            rt = null;
        }

        // ------------------------------------------------------------ the rig

        private static void EnsureRig()
        {
            if (root != null) return;
            root = new GameObject(RigName) { layer = Layer };
            root.transform.position = RigPos;
            UnityEngine.Object.DontDestroyOnLoad(root);
            turn = Child("turn", root.transform);

            cam = Child("cam", root.transform).gameObject.AddComponent<Camera>();
            cam.enabled = false;                                       // rendered by hand, never per frame; never MainCamera
            cam.orthographic = false;                                  // deferred has no orthographic path
            cam.renderingPath = RenderingPath.DeferredShading;
            cam.cullingMask = 1 << Layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Backing;
            cam.allowHDR = false;
            cam.allowMSAA = false;
            cam.useOcclusionCulling = false;

            // fixed to the camera, so whichever side faces the viewer is lit: a key from the upper left, a soft fill, a rim
            MakeLight("key", Quaternion.Euler(30f, 35f, 0f), 1.2f);
            MakeLight("fill", Quaternion.Euler(15f, -35f, 0f), 0.5f);
            MakeLight("rim", Quaternion.Euler(25f, 200f, 0f), 0.6f);
            MakeBackdrop();
            root.SetActive(false);
        }

        private static Transform Child(string name, Transform parent)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.gameObject.layer = Layer;
            return t;
        }

        private static void MakeLight(string name, Quaternion rot, float intensity)
        {
            Transform t = Child(name, root.transform);
            t.localRotation = rot;
            Light l = t.gameObject.AddComponent<Light>();
            l.type = LightType.Directional;
            l.cullingMask = 1 << Layer;
            l.shadows = LightShadows.None;
            l.bounceIntensity = 0f;
            l.color = Color.white;
            l.intensity = intensity;
        }

        /// <summary>A unit quad facing the camera with a soft spotlight on charcoal (ModelStage's backdrop), on NGUI's unlit shader.</summary>
        private static void MakeBackdrop()
        {
            Shader s = Shader.Find("Unlit/Transparent Colored");
            if (s == null) s = Shader.Find("Unlit/Texture");
            if (s == null) return;                                     // the camera's clear color is the backdrop then
            backdropTex = BackdropTexture(256);
            backdropMat = new Material(s) { mainTexture = backdropTex, color = Color.white, name = "scVehiclePreviewBackdrop" };
            backdropMesh = new Mesh { name = "scVehiclePreviewBackdrop" };
            backdropMesh.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(0.5f, -0.5f, 0f) };
            backdropMesh.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
            backdropMesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            backdropMesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };       // clockwise seen from -Z: faces the camera
            backdropMesh.RecalculateBounds();
            backdrop = Child("backdrop", root.transform);
            backdrop.gameObject.AddComponent<MeshFilter>().sharedMesh = backdropMesh;
            MeshRenderer mr = backdrop.gameObject.AddComponent<MeshRenderer>();
            mr.sharedMaterial = backdropMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        /// <summary>A soft spotlight a little above center, falling off to near-black, over a faint grid.</summary>
        private static Texture2D BackdropTexture(int n)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "scVehiclePreviewBackdrop", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            Color edge = Backing, center = new Color(0.20f, 0.19f, 0.17f, 1f), line = new Color(0.33f, 0.29f, 0.22f, 1f);
            int cell = n / 16;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n - 0.5f, v = (y + 0.5f) / n - 0.56f;
                    float d = Mathf.Sqrt(u * u * 0.8f + v * v);
                    float k = Mathf.Clamp01(1f - d / 0.62f);
                    k = k * k * (3f - 2f * k);
                    Color c = Color.Lerp(edge, center, k);
                    if (x % cell == 0 || y % cell == 0) c = Color.Lerp(c, line, 0.18f * k);
                    px[y * n + x] = c;
                }
            }
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }

        private static void EnsureReflection()
        {
            if (reflection != null) return;
            reflection = new Cubemap(4, TextureFormat.RGBA32, false) { name = "scVehiclePreviewReflection" };
            var px = new Color[16];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(0.5f, 0.5f, 0.5f, 1f);
            for (int f = 0; f < 6; f++) reflection.SetPixels(px, (CubemapFace)f);
            reflection.Apply(false, false);
        }

        // ------------------------------------------------------------ cleanup

        /// <summary>
        /// The window left a page: these vehicles' copies go, with their textures' mip requests (a texture another copy still
        /// draws with keeps its request); their loaded prefabs stay, so going back rebuilds them in a frame. A vehicle with no
        /// preview stays as it is (nothing held, and not tried again). Never throws.
        /// </summary>
        public static void Drop(IEnumerable<string> vehicles)
        {
            if (vehicles == null) return;
            try
            {
                foreach (string v in vehicles)
                {
                    Model m;
                    if (string.IsNullOrEmpty(v) || !models.TryGetValue(v, out m) || m.Failed) continue;
                    GiveBack(m);
                    if (m.Holder != null)
                    {
                        m.Holder.gameObject.SetActive(false);   // Destroy waits for the frame's end: hidden now, or the new page's first render shows it (VS1 delta review LOW 2)
                        UnityEngine.Object.Destroy(m.Holder.gameObject);
                    }
                    m.Holder = null;
                    models.Remove(v);
                }
            }
            catch (Exception e)
            {
                ScLog.Once("vehicle-preview-drop", e);
            }
        }

        /// <summary>A model's full-resolution requests given back: a texture's is cleared when no other model wants it.</summary>
        private static void GiveBack(Model m)
        {
            foreach (Texture2D t in m.Streamed)
            {
                if (t == null) continue;
                int n;
                if (wanted.TryGetValue(t, out n) && n > 1) { wanted[t] = n - 1; continue; }
                wanted.Remove(t);
                t.ClearRequestedMipmapLevel();
            }
            m.Streamed.Clear();
        }

        /// <summary>
        /// The window closed: the copies, the rig (its camera, lights and backdrop) and the textures' mip requests go; the loaded
        /// prefabs stay for the session. Never throws.
        /// </summary>
        public static void Clear()
        {
            try
            {
                foreach (KeyValuePair<string, Model> kv in models) GiveBack(kv.Value);
                models.Clear();
                wanted.Clear();
                if (root != null) UnityEngine.Object.Destroy(root);       // the copies, the camera, the lights, the backdrop's object
                root = null;
                turn = null;
                cam = null;
                backdrop = null;
                if (backdropMat != null) UnityEngine.Object.Destroy(backdropMat);
                if (backdropTex != null) UnityEngine.Object.Destroy(backdropTex);
                if (backdropMesh != null) UnityEngine.Object.Destroy(backdropMesh);
                if (reflection != null) UnityEngine.Object.Destroy(reflection);
                backdropMat = null;
                backdropTex = null;
                backdropMesh = null;
                reflection = null;
            }
            catch (Exception e)
            {
                ScLog.Once("vehicle-preview-clear", e);
            }
        }

        /// <summary>
        /// The world ends (or the game): Clear, the prefabs' load handles given back, and any preview texture a window still
        /// holds destroyed (its OnClose may never have come, as on a disconnect; the window's own field then reads as null).
        /// </summary>
        public static void Reset()
        {
            Clear();
            try
            {
                foreach (KeyValuePair<string, Load> kv in loads)
                    if (kv.Value.Task != null) kv.Value.Task.Release();
            }
            catch (Exception e)
            {
                ScLog.Once("vehicle-preview-reset", e);
            }
            try
            {
                foreach (RenderTexture rt in textures)
                {
                    if (rt == null) continue;
                    rt.Release();
                    UnityEngine.Object.Destroy(rt);
                }
            }
            catch (Exception e)
            {
                ScLog.Once("vehicle-preview-reset-textures", e);
            }
            textures.Clear();
            loads.Clear();
            told.Clear();
            probed = false;
        }
    }
}
