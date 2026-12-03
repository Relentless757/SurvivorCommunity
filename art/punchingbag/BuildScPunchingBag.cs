using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Round PB1: builds scpunchingbag, the asset bundle holding SC_PunchingBag - the Gym's punching bag block (scPunchingBag): a
// red heavy bag hanging by its chains from a steel boom-arm stand, 3 blocks tall (round PB2; it was 2) on a 1 x 1 footprint.
//
// Tools/build_punchingbag_bundle.py converts the model (a .glb kept outside the repo) into PunchingBag.obj (the stand),
// PunchingBagSwing_Fabric.obj, _Leather.obj and _Metal.obj (the hanging assembly, round PB1 part 2, split by material in
// round PB2) and five PNG maps in Assets/SurvivorCommunity/PunchingBag, copies this script into Assets/Editor, runs
//   Unity.exe -batchmode -quit -projectPath <proj> -executeMethod BuildScPunchingBag.Build
// and checks and copies the result. Nothing here writes into a mod folder.
//
// What the game needs of the block's model (the console's layout - art/gameconsole/BuildScGameConsole.cs - for a three-cell
// multi-block, MultiBlockDim 1,3,1: the parent cell is the lowest one, the children the two above it):
//  - The root is at identity, tagged T_Block on layer 16 (TerrainCollision), with the LODGroup.
//  - The collider sits on a tagged child (T_Block, layer 16) carrying RootTransformRefParent, so a ray that hits it is
//    traced to the block (RootTransformRefParent.FindRoot): a melee swing at the bag or the post lands on the parent cell.
//    A box on the root would become the block's custom bounds instead (BlockShapeModelEntity.PoolCreateOnceToAllCallBack).
//  - Tags are stored by number, 20000 + their place in the PROJECT's tag list, and read back against the GAME's list, so
//    the project's list must start as the game's does (T_Block is fifth). The tool sees to that.
//  - The block uses ModelOffset 0,0,0: the game puts the model's origin on the parent cell's floor, in its middle (Chunk's
//    model placement: the block's corner + rotated offset + 0.5, 0, 0.5 for odd dimensions), so the model stands on y = 0
//    centered on x and z, 2.35 m tall (round PB2: the post lengthened 0.47 m; it was 1.88), 0.97 x 0.74 m across: inside its
//    1 x 1 x 3 cells.
//  - Its front is +Z (the source's front view: the post on the left, the bag on the right). With Place
//    TowardsPlacerInverted it faces the player who placed it. In Unity the post is on +X and the bag on -X (glTF's x
//    becomes -x, as every glTF to Unity conversion does); the block's TrainAim (Config/blocks.xml) names the bag's middle in
//    this frame, so a trainee faces the bag and never stands on the post's side (ScTraining.GymStand).
//  - No MeshDamage on the block, so no DMG0 / DMG1 groups.
//  - Round PB1 part 2: the hanging assembly (the bag, its straps and tape, the chains, the ring) is a child of its own,
//    Swing, its origin at the pivot - the ring's top, where it hangs on the hook under the boom arm's end - so the mod's
//    ScBagSway can turn it a few degrees when the bag is hit. It is found by name among the root's children, and it sits
//    at rest (no turn) in the prefab. The stand and the collider never move.
//  - Round PB2: three materials (Standard, sharing the base color, normal and mask maps): Metal on the stand and the swing's
//    chains, shackles, D-rings and ring (the source's metallic, its smoothness scaled down to MetalGloss: no shine); Fabric on
//    the bag (no metallic, matte, the tape a little smooth - the tool wrote those into the mask map - and a woven detail
//    normal map, kept off the tape by a detail mask); Leather on the straps (no metallic, low smoothness). The swing's mesh is
//    the tool's three swing files joined, one submesh each, in that order: Fabric, Leather, Metal.
//
// The prefab:
//   SC_PunchingBag          root: T_Block, layer 16, LODGroup (both renderers)
//     Collision             T_Block, layer 16, RootTransformRefParent, a BoxCollider round the model (the bag and its stand)
//     Model                 layer 0: the stand's mesh (post, boom arm, braces, hook, plates, base); material Metal
//     Swing                 layer 0, at the pivot: the hanging assembly's mesh; materials Fabric, Leather, Metal
public static class BuildScPunchingBag
{
    const string SrcDir = "Assets/SurvivorCommunity/PunchingBag";
    const string GenDir = "Assets/_genscpunchingbag";
    const string OutDir = "BuiltScPunchingBag";
    const string BundleName = "scpunchingbag";
    const string PrefabName = "SC_PunchingBag";
    const string Source = "PunchingBag";
    const string SwingSource = "PunchingBagSwing";
    // Round PB2: the swing's three files and materials, in submesh order (the tool's SWING_ORDER and CLASS_NAMES).
    static readonly string[] SwingParts = { "Fabric", "Leather", "Metal" };
    const string SwingName = "Swing";       // SurvivorCommunity.ScBagSway.SwingChild
    const string BlockTag = "T_Block";      // Tags.BlocksMeshBlockEntity
    const int BlockLayer = 16;              // TerrainCollision

    // The model as the tool writes it: scaled 1.88 from the source (1 m tall), standing on y = 0, centered on x and z, turned
    // half round so that Unity's OBJ importer (which maps x, y, z to x, y, -z) leaves its front on +Z, and (round PB2) its
    // post lengthened by Lift (the tool's LIFT): the boom arm, the hook and the whole swing Lift higher.
    // 0.515 x 1.0 x 0.392 in the source, so about 0.969 x (1.88 + 0.47) x 0.737 m here.
    const float Lift = 0.47f;
    const int CellsHigh = 3;
    static readonly Vector3 WantMin = new Vector3(-0.4845f, 0f, -0.3687f);
    static readonly Vector3 WantSize = new Vector3(0.9689f, 1.88f + Lift, 0.7375f);
    const float Tol = 0.01f;
    // Between these heights only the bag has vertices (the post and the arm are long boxes with vertices at their ends): the
    // tool's BUILT_BAG_BAND, its 0.45 to 1.25 m before the lift.
    const float BagBandLow = 0.45f + Lift, BagBandHigh = 1.25f + Lift;
    // Round PB2, the materials (the tool's METAL_GLOSS, WEAVE_TILING, WEAVE_STRENGTH): the metal's smoothness scale; the
    // weave's repeats per UV unit (a 3.9 mm thread on the bag) and its strength.
    const float MetalGloss = 0.25f;
    const float WeaveTiling = 16f;
    const float WeaveStrength = 0.6f;
    // The previews' tilted swing (degrees; the tool's SPLIT_TILT): more than a hit gives, so a part on the wrong side shows.
    const float SplitTilt = 12f;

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
        var swingObjs = new string[SwingParts.Length];
        for (int i = 0; i < SwingParts.Length; i++) swingObjs[i] = SrcDir + "/" + SwingSource + "_" + SwingParts[i] + ".obj";
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        var inputs = new List<string> { obj };
        inputs.AddRange(swingObjs);
        foreach (string p in inputs)
            if (!File.Exists(p)) { Log("ERROR: missing " + p); Exit(2); return; }

        if (AssetDatabase.IsValidFolder(GenDir)) AssetDatabase.DeleteAsset(GenDir);
        Directory.CreateDirectory(GenDir);
        AssetDatabase.Refresh();

        foreach (string p in inputs) SetModel(p);
        var mats = MakeMaterials();
        if (mats == null) { Exit(3); return; }
        string prefab = MakePrefab(obj, swingObjs, mats);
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

    // Round PB2: the three materials, in SwingParts' order (Fabric, Leather, Metal). Null: logged.
    static Material[] MakeMaterials()
    {
        string albedo = SrcDir + "/" + Source + "_d.png";
        string normal = SrcDir + "/" + Source + "_n.png";
        string ms = SrcDir + "/" + Source + "_ms.png";
        string weave = SrcDir + "/" + Source + "_weave_n.png";
        string fabricMask = SrcDir + "/" + Source + "_fabricmask.png";
        foreach (string p in new[] { albedo, normal, ms, weave, fabricMask })
            if (!File.Exists(p)) { Log("ERROR: missing " + p); return null; }

        SetTexture(albedo, false, true);
        SetTexture(normal, true, false);
        SetTexture(ms, false, false);
        SetTexture(weave, true, false);
        SetTexture(fabricMask, false, false);

        // Standard, as a mod's Unity project has no other: the base color, the normal map, and the mask map (R metallic, A
        // smoothness: the tool wrote the source's metallic and roughness there, repacked, on the metal, and each other
        // material's own values on its islands). Standard draws front faces only; the source's double-sided parts (the open
        // shells: straps, D-rings, plates, tube ends) were given a second, flipped copy of their faces by the tool instead.
        var result = new Material[SwingParts.Length];
        for (int i = 0; i < SwingParts.Length; i++)
        {
            string part = SwingParts[i];
            var mat = new Material(Shader.Find("Standard")) { name = PrefabName + "_" + part };
            mat.color = Color.white;
            mat.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(albedo));
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normal));
            mat.EnableKeyword("_NORMALMAP");
            mat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(ms));
            mat.EnableKeyword("_METALLICGLOSSMAP");
            mat.SetFloat("_SmoothnessTextureChannel", 0f);
            // the metal keeps the source's smoothness, scaled down (no shine); fabric and leather take the map's as it is
            mat.SetFloat("_GlossMapScale", part == "Metal" ? MetalGloss : 1f);
            if (part == "Fabric")
            {
                // The weave on Standard's detail slot: its tiling is _DetailAlbedoMap's (no detail albedo is set, so the
                // shader's gray default leaves the color as it is), on the first UV set; the mask's alpha keeps it off the tape.
                mat.SetTexture("_DetailNormalMap", AssetDatabase.LoadAssetAtPath<Texture2D>(weave));
                mat.SetFloat("_DetailNormalMapScale", WeaveStrength);
                mat.SetTextureScale("_DetailAlbedoMap", new Vector2(WeaveTiling, WeaveTiling));
                mat.SetTexture("_DetailMask", AssetDatabase.LoadAssetAtPath<Texture2D>(fabricMask));
                mat.SetFloat("_UVSec", 0f);
                mat.EnableKeyword("_DETAIL_MULX2");
            }
            AssetDatabase.CreateAsset(mat, GenDir + "/" + mat.name + ".mat");
            Log("material " + mat.name + ": _GlossMapScale " + mat.GetFloat("_GlossMapScale")
                + (part == "Fabric" ? ", weave x" + WeaveTiling + " at " + WeaveStrength : ""));
            result[i] = mat;
        }
        return result;
    }

    static Material Find(Material[] mats, string part)
    {
        return mats[System.Array.IndexOf(SwingParts, part)];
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
        ti.maxTextureSize = 8192;               // above any size the tool writes (its --map-size): nothing is resampled here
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

    // One mesh out of an imported OBJ, every node down to it at identity (the mesh is taken out on its own). Null: logged.
    static Mesh OneMesh(string objPath)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(objPath);
        if (model == null) { Log("ERROR: could not load " + objPath); return null; }
        var tmp = (GameObject)Object.Instantiate(model);
        try
        {
            var filters = tmp.GetComponentsInChildren<MeshFilter>(true);
            if (filters.Length != 1)
            {
                Log("ERROR: " + objPath + " should hold one mesh, it holds " + filters.Length + ":");
                Describe(tmp.transform, 0);
                return null;
            }
            for (Transform t = filters[0].transform; t != null; t = t.parent)
            {
                if (!IsIdentity(t))
                {
                    Log("ERROR: " + t.name + " in " + objPath + " is not at identity: " + Pose(t));
                    return null;
                }
            }
            Mesh mesh = filters[0].sharedMesh;
            Log("mesh " + objPath + ": " + mesh.vertexCount + " vertices, " + mesh.triangles.Length / 3 + " triangles");
            return mesh;
        }
        finally
        {
            Object.DestroyImmediate(tmp);
        }
    }

    // The swing's pivot (the block's frame, Unity's axes) from its OBJ's "# pivot x y z" line.
    static bool ReadPivot(string objPath, out Vector3 pivot)
    {
        pivot = Vector3.zero;
        foreach (string line in File.ReadAllLines(objPath))
        {
            if (!line.StartsWith("# pivot ")) { if (line.StartsWith("v ")) break; continue; }
            string[] f = line.Substring(8).Split(' ');
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            float x, y, z;
            if (f.Length == 3 && float.TryParse(f[0], System.Globalization.NumberStyles.Float, ci, out x)
                && float.TryParse(f[1], System.Globalization.NumberStyles.Float, ci, out y)
                && float.TryParse(f[2], System.Globalization.NumberStyles.Float, ci, out z))
            {
                pivot = new Vector3(x, y, z);
                return true;
            }
        }
        return false;
    }

    // Round PB2: the swing's three meshes (one per material, SwingParts' order) joined into one, a submesh each, saved as an asset
    // of its own. Null: logged.
    static Mesh JoinSwing(string[] swingPaths, out Vector3 pivot)
    {
        pivot = Vector3.zero;
        var parts = new CombineInstance[swingPaths.Length];
        int vertices = 0;
        for (int i = 0; i < swingPaths.Length; i++)
        {
            Mesh m = OneMesh(swingPaths[i]);
            if (m == null) return null;
            Vector3 p;
            if (!ReadPivot(swingPaths[i], out p)) { Log("ERROR: no '# pivot x y z' line in " + swingPaths[i]); return null; }
            if (i == 0) pivot = p;
            else if ((p - pivot).sqrMagnitude > 1e-10f) { Log("ERROR: " + swingPaths[i] + "'s pivot " + p.ToString("F4") + " is not " + pivot.ToString("F4")); return null; }
            parts[i] = new CombineInstance { mesh = m, subMeshIndex = 0, transform = Matrix4x4.identity };
            vertices += m.vertexCount;
        }
        var joined = new Mesh { name = SwingSource };
        joined.indexFormat = vertices > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        joined.CombineMeshes(parts, false, false);
        joined.RecalculateBounds();
        var counts = new List<string>();
        for (int i = 0; i < joined.subMeshCount; i++) counts.Add(SwingParts[i] + " " + joined.GetTriangles(i).Length / 3);
        Log("the swing joined: " + joined.vertexCount + " vertices, " + joined.subMeshCount + " submeshes (" + string.Join(", ", counts.ToArray())
            + "), " + joined.tangents.Length + " tangents, " + joined.uv.Length + " UVs");
        if (joined.subMeshCount != swingPaths.Length || joined.tangents.Length != joined.vertexCount || joined.uv.Length != joined.vertexCount)
        {
            Log("ERROR: the joined swing lost its submeshes, tangents or UVs");
            return null;
        }
        AssetDatabase.CreateAsset(joined, GenDir + "/" + SwingSource + ".asset");
        return joined;
    }

    static string MakePrefab(string objPath, string[] swingPaths, Material[] mats)
    {
        Mesh mesh = OneMesh(objPath);
        if (mesh == null) return null;
        Vector3 pivot;
        Mesh swingMesh = JoinSwing(swingPaths, out pivot);
        if (swingMesh == null) return null;
        Log("the swing's pivot " + pivot.ToString("F4"));

        // The split and the handedness check, in the block's frame (the swing's vertices moved to its pivot). Between
        // BagBandLow and BagBandHigh only the bag has vertices, all in the swing, and the bag hangs on the source's +x, so on
        // -X here (the post on +X): the front (+Z) then shows the post on the left and the bag on the right, as the source's
        // front view does. A mirrored or wrongly turned build fails here, and so does a split that left the bag on the stand.
        int standInBand = 0;
        foreach (Vector3 v in mesh.vertices)
            if (v.y >= BagBandLow && v.y <= BagBandHigh) standInBand++;
        int inBand = 0, onBagSide = 0, swingOff = 0;
        Vector3 bandMin = Vector3.positiveInfinity, bandMax = Vector3.negativeInfinity;
        foreach (Vector3 local in swingMesh.vertices)
        {
            Vector3 v = local + pivot;
            if (v.x >= 0f) swingOff++;
            if (v.y < BagBandLow || v.y > BagBandHigh) continue;
            inBand++;
            if (v.x < 0f) onBagSide++;
            bandMin = Vector3.Min(bandMin, v);
            bandMax = Vector3.Max(bandMax, v);
        }
        if (standInBand > 0 || swingOff > 0)
        {
            Log("ERROR: the split is not clean: " + standInBand + " stand vertices at the bag's heights, " + swingOff
                + " swing vertices off the bag's side");
            return null;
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

        var root = new GameObject(PrefabName) { tag = BlockTag, layer = BlockLayer };
        var body = new GameObject("Model") { layer = 0 };
        body.transform.SetParent(root.transform, false);
        body.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = body.AddComponent<MeshRenderer>();
        mr.sharedMaterials = new[] { Find(mats, "Metal") };
        mr.shadowCastingMode = ShadowCastingMode.On;
        mr.receiveShadows = true;

        var swing = new GameObject(SwingName) { layer = 0 };
        swing.transform.SetParent(root.transform, false);
        swing.transform.localPosition = pivot;
        swing.transform.localRotation = Quaternion.identity;
        swing.AddComponent<MeshFilter>().sharedMesh = swingMesh;
        var sr = swing.AddComponent<MeshRenderer>();
        sr.sharedMaterials = mats;          // one per submesh, in SwingParts' order
        sr.shadowCastingMode = ShadowCastingMode.On;
        sr.receiveShadows = true;

        Bounds b = mesh.bounds;
        Bounds sb = swingMesh.bounds;
        b.Encapsulate(new Bounds(sb.center + pivot, sb.size));
        Log("size " + b.size.ToString("F4") + " m, from " + b.min.ToString("F4") + " to " + b.max.ToString("F4") + " (the stand and the swing)");
        if ((b.min - WantMin).sqrMagnitude > Tol * Tol * 3f || (b.size - WantSize).sqrMagnitude > Tol * Tol * 3f)
        {
            Log("ERROR: that is not the punching bag at 1.88, its post lengthened " + Lift + " m, standing on y = 0 centered on x and z (wanted min " + WantMin.ToString("F4")
                + " size " + WantSize.ToString("F4") + ")");
            Object.DestroyImmediate(root);
            return null;
        }
        if (b.min.x < -0.5f || b.max.x > 0.5f || b.min.z < -0.5f || b.max.z > 0.5f || b.max.y > CellsHigh)
        {
            Log("ERROR: the model leaves its 1 x 1 x " + CellsHigh + " cells");
            Object.DestroyImmediate(root);
            return null;
        }

        // Collision: one box round the whole model at rest - the bag and its stand, from the floor to the boom arm's top (2.35 m
        // of the three cells' 3) - on a
        // tagged child of its own (tvCRTPrefab's layout). A melee swing, a bullet or the crosshair anywhere on the bag or the
        // stand finds it. It stays put while the bag sways (a few degrees: the bag never leaves it by more than a few cm).
        var collision = new GameObject("Collision") { tag = BlockTag, layer = BlockLayer };
        collision.transform.SetParent(root.transform, false);
        collision.transform.SetAsFirstSibling();
        collision.AddComponent<RootTransformRefParent>().RootTransform = root.transform;
        var box = collision.AddComponent<BoxCollider>();
        box.center = b.center;
        box.size = b.size;
        Log("collider: box " + box.center.ToString("F3") + " size " + box.size.ToString("F3"));

        // One level of detail holding both: the game sets the distance it is culled at from the group's size
        // (BlockShapeModelEntity.PoolCreateCallBack, the block's LODCullScale).
        var lod = root.AddComponent<LODGroup>();
        lod.SetLODs(new[] { new LOD(0.01f, new Renderer[] { mr, sr }) });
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
            float h = WantSize.y;
            var mid = new Vector3(0f, h * 0.5f, 0f);
            // The front faces +Z, so the viewer stands at +Z looking back. "front" is the straight view the source's own front
            // view shows (the handedness check: the post left, the bag right of the middle). Round PB2: the cameras stand back
            // for the taller model (2.35 m).
            Shot(cam, new Vector3(-2.3f, 2.15f, 4.4f), mid, Vector3.up, "preview_front34");
            Shot(cam, new Vector3(0f, mid.y, 5.4f), mid, Vector3.up, "preview_front");
            // From the bag's free side (-X) and from behind (-Z, the post's side): the flipped copies of the open parts (the
            // straps and D-rings on the bag's top, the plates, the tube ends) show from behind as the source does.
            Shot(cam, new Vector3(-5.4f, mid.y, 0f), mid, Vector3.up, "preview_side");
            Shot(cam, new Vector3(2.7f, 1.95f, -4.3f), mid, Vector3.up, "preview_back34");
            // Straight down with +Z at the top of the picture: a true view from above.
            Shot(cam, new Vector3(0f, 5.6f, 0f), new Vector3(0f, 0f, 0f), Vector3.forward, "preview_top");
            // The bag's top close up from behind and above: the straps and the chain, where single-sided faces would vanish.
            Shot(cam, new Vector3(-0.9f, 2.25f + Lift, -1.3f), new Vector3(-0.29f, 1.45f + Lift, 0f), Vector3.up, "preview_straps_back");
            // Round PB2, the lengthened post: its whole height from the front and the post's side - the stretched middle, the
            // braces and plates at their old sizes, no gap where the post was cut.
            cam.fieldOfView = 36f;
            Shot(cam, new Vector3(1.9f, mid.y, 4.1f), new Vector3(0.2f, mid.y, 0f), Vector3.up, "preview_post");
            cam.fieldOfView = 30f;
            // Round PB1 part 2, the split's proof: the stand alone and the hanging assembly alone (nothing of one left on the
            // other), then the swing turned SplitTilt degrees about its pivot - toward -X seen from the front, toward +Z seen
            // from the bag's side - with the stand, the hook and the ring's top still meeting.
            Transform model = inst.transform.Find("Model"), swingT = inst.transform.Find(SwingName);
            if (model == null || swingT == null) throw new System.Exception("no Model or " + SwingName + " child to picture");
            swingT.gameObject.SetActive(false);
            Shot(cam, new Vector3(-2.3f, 2.15f, 4.4f), mid, Vector3.up, "preview_split_stand");
            swingT.gameObject.SetActive(true);
            model.gameObject.SetActive(false);
            Shot(cam, new Vector3(-2.3f, 2.15f, 4.4f), mid, Vector3.up, "preview_split_swing");
            model.gameObject.SetActive(true);
            // turning by +a about (dir x up) carries what hangs toward dir (ScBagSway.Pose): -X about +Z, +Z about +X
            swingT.localRotation = Quaternion.AngleAxis(SplitTilt, Vector3.Cross(Vector3.left, Vector3.up));
            Shot(cam, new Vector3(0f, 1.3f, 5.6f), new Vector3(-0.1f, mid.y, 0f), Vector3.up, "preview_split_tilt_front");
            swingT.localRotation = Quaternion.AngleAxis(SplitTilt, Vector3.Cross(Vector3.forward, Vector3.up));
            Shot(cam, new Vector3(-5.6f, 1.3f, 0f), new Vector3(-0.1f, mid.y, 0f), Vector3.up, "preview_split_tilt_side");
            swingT.localRotation = Quaternion.identity;

            // Round PB2, the materials up close, as a trainee sees them: a lamp beside the camera (a little above it) as well as
            // the sun, so a shine shows where there is one - the tape's soft sheen, none on the fabric or the stand. The bag at
            // punching distance (0.85 m) with the tape across it, then the weave at 0.4 m above the tape's top edge.
            var lamp = new GameObject("Lamp").AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.range = 4f;
            lamp.intensity = 1.2f;
            var eye = new Vector3(-0.75f, 1.6f, 0.75f);
            lamp.transform.position = eye + new Vector3(0.1f, 0.15f, 0f);
            cam.fieldOfView = 40f;
            Shot(cam, eye, new Vector3(-0.29f, 1.36f, 0.1f), Vector3.up, "preview_closeup_bag");
            var near = new Vector3(-0.36f, 1.62f, 0.58f);
            lamp.transform.position = near + new Vector3(0.08f, 0.1f, 0f);
            cam.fieldOfView = 30f;
            Shot(cam, near, new Vector3(-0.29f, 1.47f, 0.17f), Vector3.up, "preview_closeup_weave");
            // and the post at the same distance under the same lamp: matte metal
            var post = new Vector3(0.95f, 1.45f, 0.75f);
            lamp.transform.position = post + new Vector3(0.1f, 0.15f, 0f);
            cam.fieldOfView = 40f;
            Shot(cam, post, new Vector3(0.31f, 1.2f, 0f), Vector3.up, "preview_closeup_post");
            Object.DestroyImmediate(lamp.gameObject);
            cam.fieldOfView = 30f;

            // Round PB2, the part map: each material drawn in one flat color (Metal blue, Fabric red, Leather yellow) - the whole
            // model, and the bag's top where the straps, D-rings and chains meet.
            var renderers = inst.GetComponentsInChildren<MeshRenderer>(true);
            var kept = new Material[renderers.Length][];
            var flat = new Dictionary<string, Material>();
            var colors = new Dictionary<string, Color> { { "Metal", new Color(0.2f, 0.4f, 0.95f) }, { "Fabric", new Color(0.9f, 0.12f, 0.12f) },
                                                         { "Leather", new Color(0.98f, 0.78f, 0.1f) } };
            foreach (var kv in colors)
            {
                var m = new Material(Shader.Find("Standard")) { name = "flat_" + kv.Key };
                m.color = kv.Value;
                m.SetFloat("_Glossiness", 0f);
                m.SetFloat("_Metallic", 0f);
                flat[kv.Key] = m;
            }
            for (int r = 0; r < renderers.Length; r++)
            {
                kept[r] = renderers[r].sharedMaterials;
                var swapped = new Material[kept[r].Length];
                for (int k = 0; k < swapped.Length; k++)
                {
                    string part = kept[r][k] != null ? kept[r][k].name.Substring(kept[r][k].name.LastIndexOf('_') + 1) : "Metal";
                    swapped[k] = flat.ContainsKey(part) ? flat[part] : flat["Metal"];
                }
                renderers[r].sharedMaterials = swapped;
            }
            Shot(cam, new Vector3(-2.3f, 2.15f, 4.4f), mid, Vector3.up, "preview_partmap");
            Shot(cam, new Vector3(-0.9f, 2.25f + Lift, 1.3f), new Vector3(-0.29f, 1.45f + Lift, 0f), Vector3.up, "preview_partmap_top");
            for (int r = 0; r < renderers.Length; r++) renderers[r].sharedMaterials = kept[r];
            foreach (var m in flat.Values) Object.DestroyImmediate(m);

            // The icon candidate, square, on a flat magenta the tool takes out again, lit harder (an item icon is read at about
            // 40 px against a dark slot).
            cam.backgroundColor = new Color(1f, 0f, 1f);
            cam.fieldOfView = 26f;
            sun.intensity = 1.6f;
            RenderSettings.ambientLight = new Color(0.85f, 0.85f, 0.88f);
            Shot(cam, new Vector3(-2.1f, 1.95f, 4.8f), mid, Vector3.up, "icon", 512, 512);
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
            if (c is MeshRenderer)
            {
                var names = new List<string>();
                foreach (var m in ((MeshRenderer)c).sharedMaterials) names.Add(m != null ? m.name : "null");
                s += " mats=" + string.Join("/", names.ToArray());
            }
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
