using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Round LG1: builds scgameconsole, the asset bundle holding SC_GameConsole - the Lounge's video game console block
// (scGameConsole), a small console with its gamepad and a coiled power cord.
//
// Tools/build_console_bundle.py converts the model (a .glb kept outside the repo) into GameConsole.obj and three PNG maps
// in Assets/SurvivorCommunity/GameConsole, copies this script into Assets/Editor, runs
//   Unity.exe -batchmode -quit -projectPath <proj> -executeMethod BuildScGameConsole.Build
// and checks and copies the result. Nothing here writes into a mod folder.
//
// What the game needs of a one-cell block model (read off 3.4's own tvCRTPrefab and monitorPrefab, the small powered
// props that sit on a table, and SC's own land claim model):
//  - The root is at identity, tagged T_Block on layer 16 (TerrainCollision), with the LODGroup.
//  - The collider sits on a tagged child (T_Block, layer 16) carrying RootTransformRefParent, so a ray that hits it is
//    traced to the block (RootTransformRefParent.FindRoot). tvCRTPrefab's own box sits on such a child too; a box on the
//    root would become the block's bounds instead.
//  - Tags are stored by number, 20000 + their place in the PROJECT's tag list, and read back against the GAME's list, so
//    the project's list must start as the game's does (T_Block is fifth). The tool sees to that.
//  - The block uses ModelOffset 0,0,0 and GndAlign 1 (Block.GroundAlign puts the model's origin on the surface found
//    below the cell - a table, a TV stand, the floor), as vanilla's TVs and desktop computers do, so the model stands on
//    y = 0 centered on x and z. Its front (the gamepad) faces +Z: with Place TowardsPlacerInverted it faces the player
//    who placed it.
//  - No MeshDamage on the block, so no DMG0 / DMG1 groups.
//
// The prefab:
//   SC_GameConsole          root: T_Block, layer 16, LODGroup
//     Collision             T_Block, layer 16, RootTransformRefParent, a BoxCollider round the model
//     Model                 layer 0: the one mesh, the one material
public static class BuildScGameConsole
{
    const string SrcDir = "Assets/SurvivorCommunity/GameConsole";
    const string GenDir = "Assets/_genscgameconsole";
    const string OutDir = "BuiltScGameConsole";
    const string BundleName = "scgameconsole";
    const string PrefabName = "SC_GameConsole";
    const string Source = "GameConsole";
    const string BlockTag = "T_Block";      // Tags.BlocksMeshBlockEntity
    const int BlockLayer = 16;              // TerrainCollision

    // The model as the tool writes it: scaled 0.6 from the source, standing on y = 0, centered on x and z, turned half round
    // so that Unity's OBJ importer (which maps x, y, z to x, y, -z) leaves its front on +Z.
    // 0.956 x 0.208 x 1.0 in the source, so about 0.574 x 0.125 x 0.6 m here (the console's body is about 0.35 m).
    static readonly Vector3 WantMin = new Vector3(-0.2868f, 0f, -0.3f);
    static readonly Vector3 WantSize = new Vector3(0.5736f, 0.1249f, 0.6f);
    const float Tol = 0.01f;

    public static void Build()
    {
        try
        {
            Run();
        }
        catch (System.Exception e)
        {
            Log("ERROR: " + e);
            Exit(1);
        }
    }

    static void Run()
    {
        Log("start");
        string obj = SrcDir + "/" + Source + ".obj";
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        if (!File.Exists(obj)) { Log("ERROR: missing " + obj); Exit(2); return; }

        if (AssetDatabase.IsValidFolder(GenDir)) AssetDatabase.DeleteAsset(GenDir);
        Directory.CreateDirectory(GenDir);
        AssetDatabase.Refresh();

        SetModel(obj);
        var mat = MakeMaterial();
        if (mat == null) { Exit(3); return; }
        string prefab = MakePrefab(obj, mat);
        if (prefab == null) { Exit(4); return; }

        // CreateAsset alone leaves the data unflushed in batchmode: the bundle then ships a container entry pointing at an
        // empty asset.
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        try { Preview(prefab); }
        catch (System.Exception e) { Log("WARN: no preview pictures: " + e.Message); }

        // The Standard shader goes into the bundle compiled for the graphics APIs of the build target. Left to itself that
        // is Direct3D only, and the model is pink for anyone on Linux. The list is put back afterwards: the project is
        // shared with other mods.
        var target = BuildTarget.StandaloneWindows64;
        bool wasDefault = PlayerSettings.GetUseDefaultGraphicsAPIs(target);
        var wasApis = PlayerSettings.GetGraphicsAPIs(target);
        AssetBundleManifest manifest;
        Directory.CreateDirectory(OutDir);
        try
        {
            PlayerSettings.SetUseDefaultGraphicsAPIs(target, false);
            PlayerSettings.SetGraphicsAPIs(target, new[] { GraphicsDeviceType.Direct3D11, GraphicsDeviceType.Vulkan,
                                                           GraphicsDeviceType.OpenGLCore });
            manifest = BuildPipeline.BuildAssetBundles(OutDir,
                new[] { new AssetBundleBuild { assetBundleName = BundleName, assetNames = new[] { prefab } } },
                BuildAssetBundleOptions.ForceRebuildAssetBundle, target);
        }
        finally
        {
            PlayerSettings.SetGraphicsAPIs(target, wasApis);
            PlayerSettings.SetUseDefaultGraphicsAPIs(target, wasDefault);
        }
        if (manifest == null) { Log("ERROR: BuildAssetBundles returned null"); Exit(5); return; }

        string outFile = Path.GetFullPath(Path.Combine(OutDir, BundleName));
        var check = AssetBundle.LoadFromFile(outFile);
        if (check == null) { Log("ERROR: LOADBACK: the bundle failed to load"); Exit(6); return; }
        var names = check.GetAllAssetNames();
        Log("LOADBACK: " + names.Length + " asset(s): " + string.Join(", ", names));
        var loaded = check.LoadAsset<GameObject>(PrefabName);
        if (loaded == null) { Log("ERROR: LOADBACK: no asset named " + PrefabName); check.Unload(true); Exit(7); return; }
        Describe(loaded.transform, 0);
        check.Unload(true);
        Log("built " + outFile + " (" + new FileInfo(outFile).Length + " bytes)");
        Log("done");
        Exit(0);
    }

    // ---- inputs ----------------------------------------------------------------------------------

    static Material MakeMaterial()
    {
        string albedo = SrcDir + "/" + Source + "_d.png";
        string normal = SrcDir + "/" + Source + "_n.png";
        string ms = SrcDir + "/" + Source + "_ms.png";
        foreach (string p in new[] { albedo, normal, ms })
            if (!File.Exists(p)) { Log("ERROR: missing " + p); return null; }

        SetTexture(albedo, false, true);
        SetTexture(normal, true, false);
        SetTexture(ms, false, false);

        // Standard, as a mod's Unity project has no other: the base color, the normal map, and the source's metallic and
        // roughness repacked by the tool into Standard's mask (R metallic, A smoothness = 1 - roughness).
        var mat = new Material(Shader.Find("Standard")) { name = PrefabName };
        mat.color = Color.white;
        mat.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(albedo));
        mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normal));
        mat.EnableKeyword("_NORMALMAP");
        mat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(ms));
        mat.EnableKeyword("_METALLICGLOSSMAP");
        mat.SetFloat("_GlossMapScale", 1f);
        mat.SetFloat("_SmoothnessTextureChannel", 0f);
        AssetDatabase.CreateAsset(mat, GenDir + "/" + PrefabName + ".mat");
        return mat;
    }

    static void SetTexture(string path, bool normalMap, bool srgb)
    {
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            ti = AssetImporter.GetAtPath(path) as TextureImporter;
        }
        if (ti == null) throw new System.Exception("no texture importer for " + path);
        ti.textureType = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (!normalMap) ti.sRGBTexture = srgb;
        ti.alphaSource = TextureImporterAlphaSource.FromInput;
        ti.alphaIsTransparency = false;
        ti.mipmapEnabled = true;
        ti.maxTextureSize = 1024;               // the source's own size: nothing is resampled
        ti.textureCompression = TextureImporterCompression.Compressed;
        ti.anisoLevel = 16;
        ti.filterMode = FilterMode.Trilinear;
        ti.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
        ti.wrapMode = TextureWrapMode.Repeat;
        ti.SaveAndReimport();
    }

    static void SetModel(string path)
    {
        var mi = AssetImporter.GetAtPath(path) as ModelImporter;
        if (mi == null) throw new System.Exception("no model importer for " + path);
        // The file's values taken as meters (the tool wrote them scaled already), no materials from the file, the file's
        // normals, Mikk tangents for the normal map, and welding off, which keeps each corner on its own UV.
        mi.useFileScale = false;
        mi.globalScale = 1f;
        mi.bakeAxisConversion = true;
        mi.importBlendShapes = false;
        mi.importAnimation = false;
        mi.importCameras = false;
        mi.importLights = false;
        mi.animationType = ModelImporterAnimationType.None;
        mi.materialImportMode = ModelImporterMaterialImportMode.None;
        mi.importNormals = ModelImporterNormals.Import;
        mi.importTangents = ModelImporterTangents.CalculateMikk;
        mi.meshCompression = ModelImporterMeshCompression.Off;
        mi.isReadable = true;
        mi.weldVertices = false;
        mi.SaveAndReimport();
    }

    // ---- the prefab --------------------------------------------------------------------------------

    static string MakePrefab(string objPath, Material mat)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(objPath);
        if (model == null) { Log("ERROR: could not load " + objPath); return null; }
        var tmp = (GameObject)Object.Instantiate(model);
        var filters = tmp.GetComponentsInChildren<MeshFilter>(true);
        if (filters.Length != 1)
        {
            Log("ERROR: the model should hold one mesh, it holds " + filters.Length + ":");
            Describe(tmp.transform, 0);
            Object.DestroyImmediate(tmp);
            return null;
        }
        // Every node from the model's root down to the mesh must be at identity: the mesh is taken out on its own.
        for (Transform t = filters[0].transform; t != null; t = t.parent)
        {
            if (!IsIdentity(t))
            {
                Log("ERROR: " + t.name + " is not at identity: " + Pose(t));
                Object.DestroyImmediate(tmp);
                return null;
            }
        }
        Mesh mesh = filters[0].sharedMesh;
        Object.DestroyImmediate(tmp);
        // The front check: the gamepad is the model's tallest part and sits at the front, so the highest vertices must
        // be on +Z (the source's front). A build that turned the model the wrong way round fails here.
        Vector3 top = Vector3.zero;
        foreach (Vector3 v in mesh.vertices) if (v.y > top.y) top = v;
        Log("highest vertex (the gamepad) at " + top.ToString("F3"));
        if (top.z <= 0f) { Log("ERROR: the gamepad is not on +Z: the model faces the wrong way"); return null; }
        Log("mesh " + mesh.name + ": " + mesh.vertexCount + " vertices, " + mesh.triangles.Length / 3 + " triangles");

        var root = new GameObject(PrefabName) { tag = BlockTag, layer = BlockLayer };
        var body = new GameObject("Model") { layer = 0 };
        body.transform.SetParent(root.transform, false);
        body.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = body.AddComponent<MeshRenderer>();
        mr.sharedMaterials = new[] { mat };
        mr.shadowCastingMode = ShadowCastingMode.On;
        mr.receiveShadows = true;

        Bounds b = mesh.bounds;
        Log("size " + b.size.ToString("F4") + " m, from " + b.min.ToString("F4") + " to " + b.max.ToString("F4"));
        if ((b.min - WantMin).sqrMagnitude > Tol * Tol * 3f || (b.size - WantSize).sqrMagnitude > Tol * Tol * 3f)
        {
            Log("ERROR: that is not the console at 0.6 standing on y = 0 centered on x and z (wanted min " + WantMin.ToString("F4")
                + " size " + WantSize.ToString("F4") + ")");
            Object.DestroyImmediate(root);
            return null;
        }

        // Collision: one box round the model on a tagged child of its own (tvCRTPrefab's layout).
        var collision = new GameObject("Collision") { tag = BlockTag, layer = BlockLayer };
        collision.transform.SetParent(root.transform, false);
        collision.transform.SetAsFirstSibling();
        collision.AddComponent<RootTransformRefParent>().RootTransform = root.transform;
        var box = collision.AddComponent<BoxCollider>();
        box.center = b.center;
        box.size = b.size;
        Log("collider: box " + box.center.ToString("F3") + " size " + box.size.ToString("F3"));

        // One level of detail holding everything: the game sets the distance it is culled at from the group's size
        // (BlockShapeModelEntity.PoolCreateCallBack, the block's LODCullScale).
        var lod = root.AddComponent<LODGroup>();
        lod.SetLODs(new[] { new LOD(0.01f, new Renderer[] { mr }) });
        lod.fadeMode = LODFadeMode.CrossFade;
        lod.animateCrossFading = true;
        lod.RecalculateBounds();

        string path = GenDir + "/" + PrefabName + ".prefab";
        PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        // Force the prefab into the AssetDatabase before bundling, or batchmode writes no container entry for it.
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
        Log("prefab saved: " + path);
        return path;
    }

    // ---- pictures ----------------------------------------------------------------------------------

    static void Preview(string prefabPath)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        bool wasAsync = ShaderUtil.allowAsyncCompilation;
        ShaderUtil.allowAsyncCompilation = false;       // or the first frame is drawn with the placeholder shader
        try
        {
            var inst = (GameObject)Object.Instantiate(prefab);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.3f;
            sun.shadows = LightShadows.Soft;
            // Light travels ALONG this vector: down, and toward -Z, so the front (+Z) the cameras see is lit.
            sun.transform.rotation = Quaternion.LookRotation(new Vector3(0.45f, -0.70f, -0.55f));
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.46f, 0.50f);
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.22f, 0.23f, 0.25f);
            cam.fieldOfView = 30f;
            cam.nearClipPlane = 0.02f;
            cam.farClipPlane = 50f;
            // The front faces +Z, so the viewer stands at +Z looking back. "front" is the straight view the source's own
            // front view shows (the handedness check: the body left, the gamepad right of the middle, the plug far right).
            Shot(cam, new Vector3(-0.62f, 0.52f, 0.95f), new Vector3(0f, 0.04f, 0f), Vector3.up, "preview_front34");
            Shot(cam, new Vector3(0f, 0.07f, 1.45f), new Vector3(0f, 0.07f, 0f), Vector3.up, "preview_front");
            // Straight down with +Z at the top of the picture: a true view from above (the source's "top" plot is drawn
            // with +x to the right, which a view from above with +z up cannot have, so this one reads mirrored beside it).
            Shot(cam, new Vector3(0f, 1.5f, 0f), Vector3.zero, Vector3.forward, "preview_top");
            // The icon candidate, square, on a flat magenta the tool takes out again, lit harder (an item icon is read at
            // about 40 px against a dark slot, and this is a dark plastic box).
            cam.backgroundColor = new Color(1f, 0f, 1f);
            cam.fieldOfView = 26f;
            sun.intensity = 1.8f;
            RenderSettings.ambientLight = new Color(0.90f, 0.90f, 0.94f);
            Shot(cam, new Vector3(-0.75f, 0.70f, 1.15f), new Vector3(0f, 0.03f, 0f), Vector3.up, "icon", 512, 512);
            Object.DestroyImmediate(inst);
        }
        finally
        {
            ShaderUtil.allowAsyncCompilation = wasAsync;
        }
    }

    static void Shot(Camera cam, Vector3 from, Vector3 at, Vector3 up, string name, int w = 1280, int h = 720)
    {
        cam.transform.position = from;
        cam.transform.rotation = Quaternion.LookRotation(at - from, up);
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        rt.antiAliasing = 4;
        cam.targetTexture = rt;
        cam.Render();
        var was = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = was;
        cam.targetTexture = null;
        Directory.CreateDirectory(OutDir);
        File.WriteAllBytes(Path.Combine(OutDir, name + "_" + w + "x" + h + ".rgb"), tex.GetRawTextureData());
        Object.DestroyImmediate(tex);
        rt.Release();
        Log("picture: " + name);
    }

    // ---- reporting ---------------------------------------------------------------------------------

    static bool IsIdentity(Transform t)
    {
        return t.localPosition.sqrMagnitude < 1e-8f
            && Quaternion.Angle(t.localRotation, Quaternion.identity) < 0.01f
            && (t.localScale - Vector3.one).sqrMagnitude < 1e-8f;
    }

    static string Pose(Transform t)
    {
        return t.localPosition.ToString("F4") + " " + t.localEulerAngles.ToString("F2") + " " + t.localScale.ToString("F4");
    }

    static void Describe(Transform t, int depth)
    {
        string pad = new string(' ', depth * 2);
        string s = pad + t.name + "  tag=" + t.gameObject.tag + " layer=" + t.gameObject.layer
                 + (t.gameObject.activeSelf ? "" : " INACTIVE");
        foreach (var c in t.GetComponents<Component>())
        {
            if (c == null) { s += " [(missing script)]"; continue; }
            if (c is Transform) continue;
            s += " [" + c.GetType().Name;
            if (c is BoxCollider) s += " center=" + ((BoxCollider)c).center.ToString("F3") + " size=" + ((BoxCollider)c).size.ToString("F3");
            if (c is LODGroup) s += " lods=" + ((LODGroup)c).lodCount + " size=" + ((LODGroup)c).size.ToString("F2");
            if (c is MeshRenderer) s += " mat=" + ((MeshRenderer)c).sharedMaterial?.name;
            if (c is RootTransformRefParent) s += " root=" + ((RootTransformRefParent)c).RootTransform?.name;
            s += "]";
        }
        Log(s);
        foreach (Transform child in t) Describe(child, depth + 1);
    }

    static void Exit(int code)
    {
        if (Application.isBatchMode) EditorApplication.Exit(code);
    }

    static void Log(string m) { Debug.Log("[ScGameConsole] " + m); }
}
