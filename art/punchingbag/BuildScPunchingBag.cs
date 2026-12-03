using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Round PB1: builds scpunchingbag, the asset bundle holding SC_PunchingBag - the Gym's punching bag block (scPunchingBag): a
// red vinyl heavy bag hanging by its chains from a steel boom-arm stand, 2 blocks tall on a 1 x 1 footprint.
//
// Tools/build_punchingbag_bundle.py converts the model (a .glb kept outside the repo) into PunchingBag.obj and three PNG maps
// in Assets/SurvivorCommunity/PunchingBag, copies this script into Assets/Editor, runs
//   Unity.exe -batchmode -quit -projectPath <proj> -executeMethod BuildScPunchingBag.Build
// and checks and copies the result. Nothing here writes into a mod folder.
//
// What the game needs of the block's model (the console's layout - art/gameconsole/BuildScGameConsole.cs - for a two-cell
// multi-block, MultiBlockDim 1,2,1: the parent cell is the lower one, the child the one above it):
//  - The root is at identity, tagged T_Block on layer 16 (TerrainCollision), with the LODGroup.
//  - The collider sits on a tagged child (T_Block, layer 16) carrying RootTransformRefParent, so a ray that hits it is
//    traced to the block (RootTransformRefParent.FindRoot): a melee swing at the bag or the post lands on the parent cell.
//    A box on the root would become the block's custom bounds instead (BlockShapeModelEntity.PoolCreateOnceToAllCallBack).
//  - Tags are stored by number, 20000 + their place in the PROJECT's tag list, and read back against the GAME's list, so
//    the project's list must start as the game's does (T_Block is fifth). The tool sees to that.
//  - The block uses ModelOffset 0,0,0: the game puts the model's origin on the parent cell's floor, in its middle (Chunk's
//    model placement: the block's corner + rotated offset + 0.5, 0, 0.5 for odd dimensions), so the model stands on y = 0
//    centered on x and z, 1.88 m tall, 0.97 x 0.74 m across: inside its 1 x 1 x 2 cells.
//  - Its front is +Z (the source's front view: the post on the left, the bag on the right). With Place
//    TowardsPlacerInverted it faces the player who placed it. In Unity the post is on +X and the bag on -X (glTF's x
//    becomes -x, as every glTF to Unity conversion does); the block's TrainAim (Config/blocks.xml) names the bag's middle in
//    this frame, so a trainee faces the bag and never stands on the post's side (ScTraining.GymStand).
//  - No MeshDamage on the block, so no DMG0 / DMG1 groups.
//
// The prefab:
//   SC_PunchingBag          root: T_Block, layer 16, LODGroup
//     Collision             T_Block, layer 16, RootTransformRefParent, a BoxCollider round the model (the bag and its stand)
//     Model                 layer 0: the one mesh, the one material
public static class BuildScPunchingBag
{
    const string SrcDir = "Assets/SurvivorCommunity/PunchingBag";
    const string GenDir = "Assets/_genscpunchingbag";
    const string OutDir = "BuiltScPunchingBag";
    const string BundleName = "scpunchingbag";
    const string PrefabName = "SC_PunchingBag";
    const string Source = "PunchingBag";
    const string BlockTag = "T_Block";      // Tags.BlocksMeshBlockEntity
    const int BlockLayer = 16;              // TerrainCollision

    // The model as the tool writes it: scaled 1.88 from the source (1 m tall), standing on y = 0, centered on x and z, turned
    // half round so that Unity's OBJ importer (which maps x, y, z to x, y, -z) leaves its front on +Z.
    // 0.515 x 1.0 x 0.392 in the source, so about 0.969 x 1.88 x 0.737 m here.
    static readonly Vector3 WantMin = new Vector3(-0.4845f, 0f, -0.3687f);
    static readonly Vector3 WantSize = new Vector3(0.9689f, 1.88f, 0.7375f);
    const float Tol = 0.01f;
    // Between these heights only the bag has vertices (the post and the arm are long boxes with vertices at their ends).
    const float BagBandLow = 0.45f, BagBandHigh = 1.25f;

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
        // roughness repacked by the tool into Standard's mask (R metallic, A smoothness = 1 - roughness). Standard draws front
        // faces only; the source's double-sided parts (the open shells: straps, tabs, plates, tube ends) were given a second,
        // flipped copy of their faces by the tool instead.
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
        ti.maxTextureSize = 1024;               // the tool's own size (it resamples the source's 2048 maps): nothing is resampled here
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
        // normals, Mikk tangents for the normal map, and welding off, which keeps each corner on its own UV (and the flipped
        // copies of the double-sided parts apart from the originals).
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
        // The handedness and front check: between BagBandLow and BagBandHigh only the bag has vertices, and the bag hangs on
        // the source's +x, so on -X here (the post on +X): the front (+Z) then shows the post on the left and the bag on the
        // right, as the source's front view does. A mirrored or wrongly turned build fails here.
        int inBand = 0, onBagSide = 0;
        Vector3 bandMin = Vector3.positiveInfinity, bandMax = Vector3.negativeInfinity;
        foreach (Vector3 v in mesh.vertices)
        {
            if (v.y < BagBandLow || v.y > BagBandHigh) continue;
            inBand++;
            if (v.x < 0f) onBagSide++;
            bandMin = Vector3.Min(bandMin, v);
            bandMax = Vector3.Max(bandMax, v);
        }
        if (inBand == 0 || onBagSide != inBand)
        {
            Log("ERROR: the bag is not on -X (" + onBagSide + " of " + inBand + " vertices between " + BagBandLow + " and " + BagBandHigh
                + " m): the model is mirrored or faces the wrong way");
            return null;
        }
        Vector3 bagMid = (bandMin + bandMax) * 0.5f;
        Log("the bag (" + inBand + " vertices between " + BagBandLow + " and " + BagBandHigh + " m): x " + bandMin.x.ToString("F3") + " to "
            + bandMax.x.ToString("F3") + ", z " + bandMin.z.ToString("F3") + " to " + bandMax.z.ToString("F3") + ", its middle ("
            + bagMid.x.ToString("F3") + ", " + bagMid.z.ToString("F3") + ")");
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
            Log("ERROR: that is not the punching bag at 1.88 standing on y = 0 centered on x and z (wanted min " + WantMin.ToString("F4")
                + " size " + WantSize.ToString("F4") + ")");
            Object.DestroyImmediate(root);
            return null;
        }
        if (b.min.x < -0.5f || b.max.x > 0.5f || b.min.z < -0.5f || b.max.z > 0.5f || b.max.y > 2f)
        {
            Log("ERROR: the model leaves its 1 x 1 x 2 cells");
            Object.DestroyImmediate(root);
            return null;
        }

        // Collision: one box round the model - the bag and its stand, both cells' height but the top 12 cm - on a tagged child
        // of its own (tvCRTPrefab's layout). A melee swing, a bullet or the crosshair anywhere on the bag or the stand finds it.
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
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 50f;
            var mid = new Vector3(0f, 0.94f, 0f);
            // The front faces +Z, so the viewer stands at +Z looking back. "front" is the straight view the source's own front
            // view shows (the handedness check: the post left, the bag right of the middle).
            Shot(cam, new Vector3(-1.9f, 1.75f, 3.6f), mid, Vector3.up, "preview_front34");
            Shot(cam, new Vector3(0f, 0.94f, 4.4f), mid, Vector3.up, "preview_front");
            // From the bag's free side (-X) and from behind (-Z, the post's side): the flipped copies of the open parts (the
            // straps and tabs on the bag's top, the plates, the tube ends) show from behind as the source does.
            Shot(cam, new Vector3(-4.4f, 0.94f, 0f), mid, Vector3.up, "preview_side");
            Shot(cam, new Vector3(2.2f, 1.6f, -3.5f), mid, Vector3.up, "preview_back34");
            // Straight down with +Z at the top of the picture: a true view from above.
            Shot(cam, new Vector3(0f, 5.2f, 0f), new Vector3(0f, 0f, 0f), Vector3.forward, "preview_top");
            // The bag's top close up from behind and above: the straps and the chain, where single-sided faces would vanish.
            Shot(cam, new Vector3(-0.9f, 2.25f, -1.3f), new Vector3(-0.29f, 1.45f, 0f), Vector3.up, "preview_straps_back");
            // The icon candidate, square, on a flat magenta the tool takes out again, lit harder (an item icon is read at about
            // 40 px against a dark slot).
            cam.backgroundColor = new Color(1f, 0f, 1f);
            cam.fieldOfView = 26f;
            sun.intensity = 1.6f;
            RenderSettings.ambientLight = new Color(0.85f, 0.85f, 0.88f);
            Shot(cam, new Vector3(-1.7f, 1.55f, 3.9f), mid, Vector3.up, "icon", 512, 512);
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

    static void Log(string m) { Debug.Log("[ScPunchingBag] " + m); }
}
