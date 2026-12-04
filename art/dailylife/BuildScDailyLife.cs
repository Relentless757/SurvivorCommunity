using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// Builds scdailylife, the asset bundle holding the clips a member plays while she cleans the latrines (round LT1):
// AS_DailyLife_Grooming_Mopping_01, AS_DailyLife_Grooming_Mopping_02 and AS_DailyLife_Chores_WipeSurface_Standing_01.
//
// LICENSE: the clips come from the Cocomotion Daily Life pack, a PURCHASED asset. The FBX files, the clips and the bundle
// built from them are never committed (this repo is public; .gitignore keeps Resources/SCDailyLife.unity3d out). The built
// bundle ships in the release download (an untracked file the release script adds, md5-checked); the raw FBX files and
// clips never leave the Unity project.
// Tools/build_dailylife_bundle.py copies the FBX files from the pack into the Unity project, runs
//   Unity.exe -batchmode -quit -projectPath <proj> -executeMethod BuildScDailyLife.Build
// with SC_DAILYLIFE_STANDALONE set to the game's Data/Addressables/Standalone folder, and checks and copies the result.
// Nothing here writes into a mod folder or the game.
//
// Why the clips are baked: the pack's clips are HUMANOID (Mecanim muscle curves), and a survivor's SDCS body runs on the
// player's third-person rig, baseRigPrefab (player_assets_entities/player/common.bundle), whose avatar is GENERIC. A
// humanoid clip does nothing on a generic avatar. So each clip is played here on a humanoid twin of baseRigPrefab (an avatar
// built over the rig's own hierarchy, human-bone names copied from ZJoe's avatar, the rig's rest pose as the skeleton) and
// sampled at 30 fps into a GENERIC clip on the rig's "Origin/..." paths - what 0-XNPCCore's own converted clips are:
//  - position and rotation on every path under the root but Origin/.../Head/Spotlight and the IKRig branch (180 paths);
//  - scale on the support bones (*_sup_*) and LeftArm, RightArm, LeftFoot, RightFoot, at their sampled (rest) values;
//  - linear tangents, quaternion sign continuity on the samples, loop off (SC plays each clip once, then the next).
// The import bakes root motion into the pose (rotation, Y from the feet, XZ kept from the original), so the clip moves her
// body but never her entity; any root motion left is folded into the Origin track and logged. The humanoid clips go into the
// bundle too as "<name>_Humanoid", for a body whose avatar is humanoid (0-XNPCCore picks such a twin the same way).
//
// Logged per clip: frames, length, root travel, hips drift (start to end, and the most from the start, across the floor)
// and the loop seam (the largest bone angle between the first and last frames); then the seam of each cut the rotation can
// make (one clip's last frame to another's first) - the numbers the rotation's cuts depend on.
public static class BuildScDailyLife
{
    const string SrcDir = "Assets/SurvivorCommunity/DailyLife/Source";
    const string GenDir = "Assets/_genscdailylife";
    const string OutDir = "BuiltScDailyLife";
    const string BundleName = "scdailylife";
    const string RigPath = "Assets/AssetBundles/Player/Common/BaseRigs/baseRigPrefab.prefab";
    const string ZJoePath = "Assets/AssetBundles/Zombies/Joe/ZJoe.prefab";
    const float Fps = 30f;

    public static readonly string[] Clips =
    {
        "AS_DailyLife_Grooming_Mopping_01",
        "AS_DailyLife_Grooming_Mopping_02",
        "AS_DailyLife_Chores_WipeSurface_Standing_01",
    };

    static readonly string[] ScaledBones = { "LeftArm", "RightArm", "LeftFoot", "RightFoot" };

    public static void Build()
    {
        int code;
        try { code = BuildInner(); }
        catch (System.Exception e) { Log("ERROR: " + e); code = 9; }
        Exit(code);
    }

    static int BuildInner()
    {
        string standalone = System.Environment.GetEnvironmentVariable("SC_DAILYLIFE_STANDALONE");
        if (string.IsNullOrEmpty(standalone) || !Directory.Exists(standalone))
        {
            Log("ERROR: SC_DAILYLIFE_STANDALONE must name the game's Data/Addressables/Standalone folder");
            return 2;
        }

        // 1. the import settings: humanoid, an avatar of its own, root motion baked into the pose
        var sources = new List<AnimationClip>();
        foreach (string name in Clips)
        {
            string fbx = SrcDir + "/" + name + ".fbx";
            var importer = AssetImporter.GetAtPath(fbx) as ModelImporter;
            if (importer == null) { Log("ERROR: missing " + fbx); return 3; }
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            var takes = importer.defaultClipAnimations;
            if (takes == null || takes.Length == 0) { Log("ERROR: no take in " + fbx); return 3; }
            var take = takes[0];
            take.name = name;
            take.loopTime = false;
            take.lockRootRotation = true;          // bake into pose: rotation
            take.keepOriginalOrientation = true;
            take.lockRootHeightY = true;           // bake into pose: Y, from the feet
            take.keepOriginalPositionY = false;
            take.heightFromFeet = true;
            take.lockRootPositionXZ = true;        // bake into pose: XZ, as in the original
            take.keepOriginalPositionXZ = true;
            importer.clipAnimations = new[] { take };
            importer.SaveAndReimport();
            var clip = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (clip == null || !clip.humanMotion) { Log("ERROR: no humanoid clip in " + fbx); return 3; }
            Log(string.Format(CultureInfo.InvariantCulture, "source {0}: {1:0.000} s at {2} fps, humanoid", name, clip.length, clip.frameRate));
            sources.Add(clip);
        }

        // 2. the game's rig and a humanoid twin of it
        var loaded = new List<AssetBundle>();
        var assets = new List<string>();
        try
        {
            AssetBundle.UnloadAllAssetBundles(true);
            var player = Load(Path.Combine(standalone, "player_assets_entities", "player", "common.bundle"), loaded);
            Load(Path.Combine(standalone, "zombies_assets_entities", "zombies", "common.bundle"), loaded);
            var joe = Load(Path.Combine(standalone, "zombies_assets_entities", "zombies", "joe.bundle"), loaded);
            if (player == null || joe == null) { Log("ERROR: could not load the game's bundles"); return 4; }
            var rig = player.LoadAsset<GameObject>(RigPath);
            var zjoe = joe.LoadAsset<GameObject>(ZJoePath);
            if (rig == null || zjoe == null) { Log("ERROR: baseRigPrefab or ZJoe not found"); return 4; }
            var rigAnim = rig.GetComponent<Animator>();
            Log("game rig " + rig.name + ": avatar " + (rigAnim != null && rigAnim.avatar != null
                ? rigAnim.avatar.name + " isHuman=" + rigAnim.avatar.isHuman : "none"));

            var twin = Spawn(rig, "scdailylife_twin");
            var avatar = BuildHumanoid(twin, zjoe);
            if (avatar == null) { Object.DestroyImmediate(twin); return 4; }
            var animator = twin.GetComponent<Animator>();
            animator.avatar = avatar;
            animator.runtimeAnimatorController = null;
            animator.Rebind();

            if (AssetDatabase.IsValidFolder(GenDir)) AssetDatabase.DeleteAsset(GenDir);
            Directory.CreateDirectory(GenDir);
            AssetDatabase.Refresh();

            // 3. each clip: baked to the generic rig, and its humanoid twin as it is
            ends.Clear();
            foreach (var src in sources)
            {
                ResetPose(twin, rig);
                var generic = Bake(twin, animator, src);
                if (generic == null) { Object.DestroyImmediate(twin); return 5; }
                string gpath = GenDir + "/" + src.name + ".anim";
                AssetDatabase.CreateAsset(generic, gpath);
                assets.Add(gpath);

                var human = new AnimationClip();
                EditorUtility.CopySerialized(src, human);
                human.name = src.name + "_Humanoid";
                string hpath = GenDir + "/" + human.name + ".anim";
                AssetDatabase.CreateAsset(human, hpath);
                assets.Add(hpath);
            }
            Object.DestroyImmediate(twin);
            foreach (var a in sources)
                foreach (var b in sources)
                {
                    if (a == b) continue;
                    float seam = 0f;
                    string bone = "-";
                    var last = ends[a.name].Value;
                    var first = ends[b.name].Key;
                    foreach (var kv in last)
                    {
                        Quaternion q;
                        if (!first.TryGetValue(kv.Key, out q)) continue;
                        float d = Quaternion.Angle(kv.Value, q);
                        if (d > seam) { seam = d; bone = kv.Key.Substring(kv.Key.LastIndexOf('/') + 1); }
                    }
                    Log(string.Format(CultureInfo.InvariantCulture, "cut {0} -> {1}: {2:0.0} deg at most ({3})", a.name, b.name, seam, bone));
                }
        }
        finally
        {
            foreach (var b in loaded)
                if (b != null) b.Unload(true);
        }

        // CreateAsset alone leaves the clip data unflushed in batch mode: the bundle would ship a container entry pointing at
        // an empty asset.
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        // 4. the bundle, and a load-back
        Directory.CreateDirectory(OutDir);
        var manifest = BuildPipeline.BuildAssetBundles(OutDir,
            new[] { new AssetBundleBuild { assetBundleName = BundleName, assetNames = assets.ToArray() } },
            BuildAssetBundleOptions.ForceRebuildAssetBundle, BuildTarget.StandaloneWindows64);
        if (manifest == null) { Log("ERROR: BuildAssetBundles returned null"); return 6; }
        string outFile = Path.GetFullPath(Path.Combine(OutDir, BundleName));
        var check = AssetBundle.LoadFromFile(outFile);
        if (check == null) { Log("ERROR: LOADBACK: the bundle failed to load"); return 7; }
        try
        {
            foreach (string name in Clips)
            {
                foreach (string want in new[] { name, name + "_Humanoid" })
                {
                    var c = check.LoadAsset<AnimationClip>(want);
                    if (c == null) { Log("ERROR: LOADBACK: no clip named " + want); return 7; }
                    Log(string.Format(CultureInfo.InvariantCulture, "LOADBACK {0}: {1:0.000} s, humanoid {2}, loop {3}, legacy {4}",
                        c.name, c.length, c.humanMotion, c.isLooping, c.legacy));
                }
            }
        }
        finally { check.Unload(true); }
        Log("built " + outFile + " (" + new FileInfo(outFile).Length + " bytes)");
        Log("done");
        return 0;
    }

    // ---- the bake --------------------------------------------------------------------------------------------------------

    /// <summary>Each baked clip's first and last frame rotations by path, for the cuts' seams.</summary>
    static readonly Dictionary<string, KeyValuePair<Dictionary<string, Quaternion>, Dictionary<string, Quaternion>>> ends =
        new Dictionary<string, KeyValuePair<Dictionary<string, Quaternion>, Dictionary<string, Quaternion>>>();

    static AnimationClip Bake(GameObject go, Animator animator, AnimationClip src)
    {
        var origin = FindDeep(go.transform, "Origin");
        if (origin == null) { Log("ERROR: the rig has no Origin"); return null; }
        var bones = new List<Transform>();
        Collect(origin, bones);
        bones = bones.Where(b => Keyed(PathFrom(go.transform, b))).ToList();
        var hips = bones.FirstOrDefault(b => b.name == "Hips");
        int frames = Mathf.RoundToInt(src.length * Fps) + 1;

        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        animator.applyRootMotion = true;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;   // or bones never update in batch mode
        animator.enabled = true;
        var graph = PlayableGraph.Create("bake_scdailylife");
        graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        var output = AnimationPlayableOutput.Create(graph, "out", animator);
        var cp = AnimationClipPlayable.Create(graph, src);
        cp.SetApplyFootIK(false);
        output.SetSourcePlayable(cp);
        graph.Play();

        var pos = bones.ToDictionary(b => b, b => new Vector3[frames]);
        var rot = bones.ToDictionary(b => b, b => new Quaternion[frames]);
        var scl = bones.ToDictionary(b => b, b => new Vector3[frames]);
        var hipsXZ = new Vector3[frames];
        float dt = 1f / Fps;
        for (int f = 0; f < frames; f++)
        {
            if (f == 0) { cp.SetTime(0); cp.SetTime(0); graph.Evaluate(0f); }
            else graph.Evaluate(dt);
            var rootM = Matrix4x4.TRS(go.transform.position, go.transform.rotation, Vector3.one);
            foreach (var b in bones)
            {
                Vector3 p = b.localPosition;
                Quaternion q = b.localRotation;
                if (b == origin)
                {
                    var m = rootM * Matrix4x4.TRS(p, q, Vector3.one);
                    p = m.GetColumn(3);
                    q = m.rotation;
                }
                pos[b][f] = p;
                rot[b][f] = q;
                scl[b][f] = b.localScale;
            }
            if (hips != null) { var w = hips.position; hipsXZ[f] = new Vector3(w.x, 0f, w.z); }
        }
        Vector3 travel = go.transform.position;
        float yaw = go.transform.rotation.eulerAngles.y;
        graph.Destroy();

        var clip = new AnimationClip { name = src.name, frameRate = Fps };
        var firstRot = new Dictionary<string, Quaternion>();
        var lastRot = new Dictionary<string, Quaternion>();
        ends[src.name] = new KeyValuePair<Dictionary<string, Quaternion>, Dictionary<string, Quaternion>>(firstRot, lastRot);
        int scaled = 0;
        float seam = 0f;
        string seamBone = "-";
        foreach (var b in bones)
        {
            string path = PathFrom(go.transform, b);
            var q = rot[b];
            for (int f = 1; f < frames; f++)
                if (Quaternion.Dot(q[f], q[f - 1]) < 0f) q[f] = new Quaternion(-q[f].x, -q[f].y, -q[f].z, -q[f].w);
            firstRot[path] = q[0];
            lastRot[path] = q[frames - 1];
            float a = Quaternion.Angle(q[0], q[frames - 1]);
            if (a > seam) { seam = a; seamBone = b.name; }
            Set(clip, path, "localPosition.x", pos[b].Select(v => v.x).ToArray());
            Set(clip, path, "localPosition.y", pos[b].Select(v => v.y).ToArray());
            Set(clip, path, "localPosition.z", pos[b].Select(v => v.z).ToArray());
            Set(clip, path, "localRotation.x", q.Select(v => v.x).ToArray());
            Set(clip, path, "localRotation.y", q.Select(v => v.y).ToArray());
            Set(clip, path, "localRotation.z", q.Select(v => v.z).ToArray());
            Set(clip, path, "localRotation.w", q.Select(v => v.w).ToArray());
            if (b.name.Contains("_sup_") || ScaledBones.Contains(b.name))
            {
                Set(clip, path, "localScale.x", scl[b].Select(v => v.x).ToArray());
                Set(clip, path, "localScale.y", scl[b].Select(v => v.y).ToArray());
                Set(clip, path, "localScale.z", scl[b].Select(v => v.z).ToArray());
                scaled++;
            }
        }
        clip.EnsureQuaternionContinuity();
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = false;
        AnimationUtility.SetAnimationClipSettings(clip, settings);

        float drift = (hipsXZ[frames - 1] - hipsXZ[0]).magnitude, most = 0f;
        for (int f = 0; f < frames; f++) most = Mathf.Max(most, (hipsXZ[f] - hipsXZ[0]).magnitude);
        Log(string.Format(CultureInfo.InvariantCulture,
            "baked {0}: {1} frames = {2:0.000} s, {3} paths ({4} with scale), root travel {5:0.000} m yaw {6:0.0} deg, hips drift "
            + "{7:0.000} m start to end, {8:0.000} m at most, loop seam {9:0.0} deg ({10})",
            src.name, frames, (frames - 1) / Fps, bones.Count, scaled, travel.magnitude, yaw, drift, most, seam, seamBone));
        return clip;
    }

    /// <summary>0-XNPCCore's converted clips key every path but the head's Spotlight and the IKRig branch.</summary>
    static bool Keyed(string path)
    {
        if (path.EndsWith("/Spotlight") || path == "Spotlight") return false;
        if (path == "IKRig" || path.StartsWith("IKRig/") || path.Contains("/IKRig")) return false;
        return true;
    }

    static void Set(AnimationClip clip, string path, string prop, float[] v)
    {
        float dt = 1f / Fps;
        var keys = new Keyframe[v.Length];
        for (int f = 0; f < v.Length; f++)
        {
            float outT = f < v.Length - 1 ? (v[f + 1] - v[f]) / dt : 0f;
            float inT = f > 0 ? (v[f] - v[f - 1]) / dt : outT;
            if (f == v.Length - 1) outT = inT;
            keys[f] = new Keyframe(f * dt, v[f], inT, outT);
        }
        clip.SetCurve(path, typeof(Transform), prop, new AnimationCurve(keys));
    }

    // ---- the rig ---------------------------------------------------------------------------------------------------------

    static GameObject Spawn(GameObject prefab, string name)
    {
        var go = Object.Instantiate(prefab);
        go.name = name;
        foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
            if (mb != null) mb.enabled = false;
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        return go;
    }

    static void ResetPose(GameObject go, GameObject prefab)
    {
        var src = prefab.GetComponentsInChildren<Transform>(true);
        var dst = go.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < src.Length && i < dst.Length; i++)
        {
            dst[i].localPosition = src[i].localPosition;
            dst[i].localRotation = src[i].localRotation;
            dst[i].localScale = src[i].localScale;
        }
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
    }

    /// <summary>A humanoid avatar over the rig: human-bone names from ZJoe's avatar (the same naming), the rig's rest
    /// pose.</summary>
    static Avatar BuildHumanoid(GameObject go, GameObject zjoe)
    {
        var za = zjoe.GetComponent<Animator>() ?? zjoe.GetComponentInChildren<Animator>();
        if (za == null || za.avatar == null || !za.avatar.isHuman) { Log("ERROR: ZJoe has no humanoid avatar"); return null; }
        var zd = za.avatar.humanDescription;
        var names = new HashSet<string>(go.GetComponentsInChildren<Transform>(true).Select(t => t.name));
        var human = new List<HumanBone>();
        var missing = new StringBuilder();
        foreach (var hb in zd.human)
        {
            if (!names.Contains(hb.boneName)) { missing.Append(' ').Append(hb.humanName); continue; }
            var nb = hb;
            nb.limit = new HumanLimit { useDefaultValues = true };
            human.Add(nb);
        }
        Log("humanoid twin: " + human.Count + " human bones" + (missing.Length > 0 ? ", not on the rig:" + missing : ""));
        var hd = new HumanDescription
        {
            human = human.ToArray(),
            skeleton = go.GetComponentsInChildren<Transform>(true)
                .Select(t => new SkeletonBone { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale })
                .ToArray(),
            upperArmTwist = zd.upperArmTwist,
            lowerArmTwist = zd.lowerArmTwist,
            upperLegTwist = zd.upperLegTwist,
            lowerLegTwist = zd.lowerLegTwist,
            armStretch = zd.armStretch,
            legStretch = zd.legStretch,
            feetSpacing = zd.feetSpacing,
            hasTranslationDoF = false,
        };
        var av = AvatarBuilder.BuildHumanAvatar(go, hd);
        if (av == null || !av.isValid || !av.isHuman) { Log("ERROR: BuildHumanAvatar failed"); return null; }
        av.name = "scDailyLifeTwin";
        return av;
    }

    static AssetBundle Load(string path, List<AssetBundle> loaded)
    {
        var b = AssetBundle.LoadFromFile(path);
        if (b != null) loaded.Add(b);
        else Log("could not load " + path);
        return b;
    }

    static void Collect(Transform t, List<Transform> into)
    {
        into.Add(t);
        for (int i = 0; i < t.childCount; i++) Collect(t.GetChild(i), into);
    }

    static Transform FindDeep(Transform t, string name)
    {
        if (t.name == name) return t;
        for (int i = 0; i < t.childCount; i++)
        {
            var r = FindDeep(t.GetChild(i), name);
            if (r != null) return r;
        }
        return null;
    }

    static string PathFrom(Transform root, Transform t)
    {
        var parts = new List<string>();
        for (var c = t; c != null && c != root; c = c.parent) parts.Insert(0, c.name);
        return string.Join("/", parts);
    }

    static void Exit(int code)
    {
        if (Application.isBatchMode) EditorApplication.Exit(code);
    }

    static void Log(string m) { Debug.Log("[ScDailyLife] " + m); }
}
