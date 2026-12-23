using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Round MD1: builds the bundles of SC's own block models, the Land Claim's command desk (sclandclaim, prefab SC_LandClaim) and the
// Packing Station's packing bench (scpackingstation, prefab SC_PackingStation). Both are modeled for this mod in Blender by script;
// Tools/build_props_bundle.py copies their FBX and maps in, runs
//   Unity.exe -batchmode -quit -projectPath <proj> -executeMethod BuildScProps.Build
// and checks and copies the results. Nothing here writes into a mod folder.
//
// What the game needs of a block model (read off its own prefabs and BlockShapeModelEntity):
//  - The root is at identity, tagged T_Block on layer 16 (TerrainCollision), with the LODGroup. The game sets the distance the last level
//    is culled at from the group's size.
//  - NO collider on the root: a box or capsule there becomes the block's own bounds, on a block of many cells every cell's.
//  - A ray that hits a T_Block collider finds its block through RootTransformRefParent, so the collider child carries one.
//  - keystoneBlock has MeshDamage "DMG0,7000,DMG1,1,", and UpdateDamageState calls Find() on both without a null check: both must sit
//    right under the root. They hold the same meshes here.
//  - The models stand on y = 0, centered on their (parent) cell: ModelOffset 0,0,0 in blocks.xml. Their front is +Z.
//  - The material is Unity's Standard, the only shader a mod project has; Patches_BlockModels moves it onto the game's own block shader
//    at load. _MetallicGlossMap only carries the _rmom map there (red roughness, green metal, blue ambient occlusion): Standard misreads it.
//
// The prefab:
//   <Name>            T_Block, layer 16, LODGroup
//     Collision       T_Block, layer 16, RootTransformRefParent, a MeshCollider of simple boxes
//     DMG0 | Model    LOD0, LOD1, LOD2
//     DMG1            (Land Claim only) the same three again, inactive
public static class BuildScProps
{
    sealed class Prop
    {
        public string Name, Bundle, Source;
        public Vector3 Min, Max;            // its cells: the model must stay inside (Tol)
        public bool Damage;
        public float[] Lods;                // screen heights
    }

    static readonly Prop[] Props =
    {
        new Prop { Name = "SC_LandClaim", Bundle = "sclandclaim", Source = "SC_CommandDesk", Min = new Vector3(-1.5f, 0f, -0.5f), Max = new Vector3(1.5f, 2f, 0.5f), Damage = true, Lods = new[] { 0.30f, 0.12f, 0.02f } },
        // the paper roll stands a hand's breadth above its cell, as a table lamp on a desk does
        new Prop { Name = "SC_PackingStation", Bundle = "scpackingstation", Source = "SC_PackingStation", Min = new Vector3(-0.5f, 0f, -0.5f), Max = new Vector3(0.5f, 1.2f, 0.5f), Damage = false, Lods = new[] { 0.28f, 0.11f, 0.02f } },
    };

    const string SrcDir = "Assets/SurvivorCommunity/Props";
    const string GenDir = "Assets/_genscprops";
    const string OutDir = "BuiltScProps";
    const string BlockTag = "T_Block";
    const int BlockLayer = 16;
    const float Tol = 0.012f;

    public static void Build()
    {
        try { Run(); }
        catch (System.Exception e) { Log("ERROR: " + e); Exit(1); }
    }

    static void Run()
    {
        Log("start, color space " + PlayerSettings.colorSpace);
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        if (AssetDatabase.IsValidFolder(GenDir)) AssetDatabase.DeleteAsset(GenDir);
        Directory.CreateDirectory(GenDir);
        AssetDatabase.Refresh();
        var builds = new List<AssetBundleBuild>();
        foreach (Prop p in Props)
        {
            if (!File.Exists(SrcDir + "/" + p.Source + ".fbx")) { Log(p.Name + ": no model given, skipped"); continue; }
            string prefab = MakePrefab(p, MakeMaterial(p));
            builds.Add(new AssetBundleBuild { assetBundleName = p.Bundle, assetNames = new[] { prefab } });
        }
        if (builds.Count == 0) throw new System.Exception("no model at all in " + SrcDir);
        AssetDatabase.SaveAssets();                     // CreateAsset alone leaves the data unflushed in batch mode
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        // Standard goes in compiled for the graphics APIs of the build target: left alone Direct3D only, pink for anyone on Linux.
        var target = BuildTarget.StandaloneWindows64;
        PlayerSettings.SetUseDefaultGraphicsAPIs(target, false);
        PlayerSettings.SetGraphicsAPIs(target, new[] { GraphicsDeviceType.Direct3D11, GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLCore });
        Directory.CreateDirectory(OutDir);
        var manifest = BuildPipeline.BuildAssetBundles(OutDir, builds.ToArray(), BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.ForceRebuildAssetBundle, target);
        if (manifest == null) throw new System.Exception("BuildAssetBundles returned null");
        foreach (AssetBundleBuild b in builds)
        {
            string file = Path.GetFullPath(Path.Combine(OutDir, b.assetBundleName));
            var check = AssetBundle.LoadFromFile(file);
            if (check == null) throw new System.Exception("LOADBACK: " + file + " failed to load");
            var loaded = check.LoadAsset<GameObject>(Path.GetFileNameWithoutExtension(b.assetNames[0]));
            if (loaded == null) throw new System.Exception("LOADBACK: no prefab in " + file);
            Describe(loaded.transform, 0);
            check.Unload(true);
            Log("built " + file + " (" + new FileInfo(file).Length + " bytes)");
        }
        Log("done");
        Exit(0);
    }

    static Material MakeMaterial(Prop p)
    {
        string path = SrcDir + "/" + p.Source;
        SetTexture(path + "_d.png", false, true, TextureImporterFormat.BC7);
        SetTexture(path + "_n.png", true, false, TextureImporterFormat.DXT5);
        SetTexture(path + "_rmom.png", false, false, TextureImporterFormat.BC7);
        var mat = new Material(Shader.Find("Standard")) { name = p.Name };
        mat.color = Color.white;
        mat.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(path + "_d.png"));
        mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(path + "_n.png"));
        mat.EnableKeyword("_NORMALMAP");
        mat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(path + "_rmom.png"));
        mat.EnableKeyword("_METALLICGLOSSMAP");
        if (File.Exists(path + "_e.png"))
        {
            SetTexture(path + "_e.png", false, true, TextureImporterFormat.DXT1);
            mat.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(path + "_e.png"));
            mat.SetColor("_EmissionColor", Color.white);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
        }
        AssetDatabase.CreateAsset(mat, GenDir + "/" + p.Name + ".mat");
        return mat;
    }

    static void SetTexture(string path, bool normalMap, bool srgb, TextureImporterFormat format)
    {
        if (!File.Exists(path)) throw new System.Exception("missing " + path);
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) throw new System.Exception("no texture importer for " + path);
        ti.textureType = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (!normalMap) ti.sRGBTexture = srgb;
        ti.alphaSource = TextureImporterAlphaSource.FromInput;
        ti.alphaIsTransparency = false;
        ti.mipmapEnabled = true;
        ti.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
        ti.ignoreMipmapLimit = true;            // the game's Texture Quality "Half" would halve one map for a whole desk of small things
        ti.anisoLevel = 8;
        ti.filterMode = FilterMode.Trilinear;
        ti.wrapMode = TextureWrapMode.Clamp;    // every piece has its own place in the map
        ti.maxTextureSize = 4096;
        var s = ti.GetPlatformTextureSettings("Standalone");
        s.overridden = true;
        s.maxTextureSize = 4096;
        s.format = format;
        s.textureCompression = TextureImporterCompression.CompressedHQ;
        ti.SetPlatformTextureSettings(s);
        ti.SaveAndReimport();
    }

    static string MakePrefab(Prop p, Material mat)
    {
        string fbx = SrcDir + "/" + p.Source + ".fbx";
        var mi = (ModelImporter)AssetImporter.GetAtPath(fbx);
        mi.useFileScale = false;                // the file's values are meters
        mi.globalScale = 1f;
        mi.bakeAxisConversion = true;           // the turn from Blender's axes goes into the vertices: every transform stays at identity
        mi.importBlendShapes = mi.importAnimation = mi.importCameras = mi.importLights = false;
        mi.animationType = ModelImporterAnimationType.None;
        mi.materialImportMode = ModelImporterMaterialImportMode.None;
        mi.importNormals = ModelImporterNormals.Import;
        mi.importTangents = ModelImporterTangents.CalculateMikk;
        mi.meshCompression = ModelImporterMeshCompression.Off;
        mi.isReadable = true;                   // or Unity packs the UVs into 16 bits, two pixels off on a 4096 map
        mi.weldVertices = true;
        mi.optimizeMeshPolygons = mi.optimizeMeshVertices = true;
        mi.SaveAndReimport();
        var meshes = new Dictionary<string, Mesh>();
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(fbx)) if (o is Mesh) meshes[o.name] = (Mesh)o;
        foreach (string n in new[] { "LOD0", "LOD1", "LOD2", "Solid" }) if (!meshes.ContainsKey(n)) throw new System.Exception(fbx + " has no mesh " + n);
        foreach (var t in AssetDatabase.LoadAssetAtPath<GameObject>(fbx).GetComponentsInChildren<Transform>(true))
            if (t.localPosition.sqrMagnitude > 1e-8f || Quaternion.Angle(t.localRotation, Quaternion.identity) > 0.01f || (t.localScale - Vector3.one).sqrMagnitude > 1e-8f)
                throw new System.Exception(fbx + ": " + t.name + " is not at identity: " + t.localPosition + " " + t.localEulerAngles + " " + t.localScale);
        Bounds b = meshes["LOD0"].bounds;
        Log(p.Name + ": from " + b.min.ToString("F3") + " to " + b.max.ToString("F3"));
        for (int i = 0; i < 3; i++)
            if (b.min[i] < p.Min[i] - Tol || b.max[i] > p.Max[i] + Tol) throw new System.Exception(p.Name + " leaves its cells (" + p.Min + " to " + p.Max + ")");

        var root = new GameObject(p.Name) { tag = BlockTag, layer = BlockLayer };
        var collision = new GameObject("Collision") { tag = BlockTag, layer = BlockLayer };
        collision.transform.SetParent(root.transform, false);
        collision.AddComponent<RootTransformRefParent>().RootTransform = root.transform;
        var mc = collision.AddComponent<MeshCollider>();
        mc.sharedMesh = meshes["Solid"];
        mc.convex = false;
        var levels = new List<Renderer>[] { new List<Renderer>(), new List<Renderer>(), new List<Renderer>() };
        foreach (string group in p.Damage ? new[] { "DMG0", "DMG1" } : new[] { "Model" })
        {
            var g = new GameObject(group);
            g.transform.SetParent(root.transform, false);
            for (int i = 0; i < 3; i++)
            {
                var o = new GameObject("LOD" + i);
                o.transform.SetParent(g.transform, false);
                o.AddComponent<MeshFilter>().sharedMesh = meshes["LOD" + i];
                var r = o.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                levels[i].Add(r);
            }
            if (group == "DMG1") g.SetActive(false);
        }
        var lod = root.AddComponent<LODGroup>();
        var l = new LOD[3];
        for (int i = 0; i < 3; i++) l[i] = new LOD(p.Lods[i], levels[i].ToArray());
        lod.SetLODs(l);
        lod.fadeMode = LODFadeMode.CrossFade;
        lod.animateCrossFading = true;
        lod.RecalculateBounds();
        string path = GenDir + "/" + p.Name + ".prefab";
        PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);      // or the bundle has no entry for it
        return path;
    }

    static void Describe(Transform t, int depth)
    {
        string s = new string(' ', depth * 2) + t.name + "  tag=" + t.gameObject.tag + " layer=" + t.gameObject.layer + (t.gameObject.activeSelf ? "" : " INACTIVE");
        foreach (var c in t.GetComponents<Component>())
        {
            if (c == null) { s += " [(missing script)]"; continue; }
            if (c is Transform) continue;
            s += " [" + c.GetType().Name;
            if (c is MeshFilter) s += " " + ((MeshFilter)c).sharedMesh.triangles.Length / 3 + " tris";
            if (c is LODGroup) s += " lods=" + ((LODGroup)c).lodCount + " size=" + ((LODGroup)c).size.ToString("F2");
            if (c is RootTransformRefParent) s += " root=" + ((RootTransformRefParent)c).RootTransform?.name;
            s += "]";
        }
        Log(s);
        foreach (Transform child in t) Describe(child, depth + 1);
    }

    static void Exit(int code) { if (Application.isBatchMode) EditorApplication.Exit(code); }

    static void Log(string m) { Debug.Log("[ScProps] " + m); }
}
