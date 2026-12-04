"""Build Resources/SCDailyLife.unity3d, the asset bundle holding the clips a member plays while she cleans the latrines
(round LT1): AS_DailyLife_Grooming_Mopping_01, AS_DailyLife_Grooming_Mopping_02 and AS_DailyLife_Chores_WipeSurface_Standing_01,
each baked to the survivors' generic rig, plus its humanoid twin (<name>_Humanoid).

    python -I Tools/build_dailylife_bundle.py [--pack <folder>] [--game <7 Days to Die 3.4>] [--no-copy]
                                              [--unity <Unity.exe>] [--project <Unity project>]

Each path can come from an environment variable instead (no machine-specific defaults; this repo is public):
    --pack     SC_DAILYLIFE_PACK   one or the other is required: a folder holding the three FBX files (searched below it),
                                   e.g. the Cocomotion Daily Life pack's Animations folder
    --game     SC_GAME_34          one or the other is required: the game's install (the rig is read from its bundles)
    --project  SC_UNITY_PROJECT    one or the other is required
    --unity    SC_UNITY_EXE        default: Unity 2022.3.62f2 in Unity Hub's usual place under Program Files

LICENSE: the Cocomotion Daily Life pack is a purchased asset and this repo is public. The FBX files, the clips and the built
bundle are NEVER committed: .gitignore keeps Resources/SCDailyLife.unity3d out. The built bundle ships in the release download
(as 0-XNPCCore ships its clip bundles): the deploy script copies it as an untracked file and the release script adds it to the
zip, md5-checked, as Resources/SCLandClaim.unity3d. The raw FBX files and clips never leave the Unity project. Only this tool
and art/dailylife/BuildScDailyLife.cs are in the repo.

What it does, in order:
 1. Copies the three FBX files into the Unity project (Assets/SurvivorCommunity/DailyLife/Source), and
    art/dailylife/BuildScDailyLife.cs into its Assets/Editor.
 2. Runs Unity in batch mode (BuildScDailyLife.Build) and reads its log: each clip is imported as humanoid with root motion
    baked into the pose, played on a humanoid twin of the game's baseRigPrefab and sampled into a generic clip.
 3. Checks the built bundle with UnityPy: the AssetBundle object is there (the module trap), the six clips are in the
    container, each generic clip keys position and rotation on 180 paths and scale on the support bones, loop off, and its
    humanoid twin carries muscle curves; the bundle's CAB name is not another SC bundle's.
 4. Copies the bundle to Resources/SCDailyLife.unity3d, unless --no-copy, and prints its size and md5.
"""
import argparse
import hashlib
import os
import shutil
import subprocess
import sys

REPO = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
UNITY = os.environ.get("SC_UNITY_EXE") or os.path.join(
    os.environ.get("ProgramFiles", "Program Files"), "Unity", "Hub", "Editor", "2022.3.62f2", "Editor", "Unity.exe")
PROJECT = os.environ.get("SC_UNITY_PROJECT")
PACK = os.environ.get("SC_DAILYLIFE_PACK")
GAME = os.environ.get("SC_GAME_34")
BUNDLE = "scdailylife"
BUILT = "BuiltScDailyLife"
DEPLOYED = os.path.join(REPO, "Resources", "SCDailyLife.unity3d")
ASSET_SUB = "Assets/SurvivorCommunity/DailyLife/Source"
CLIPS = ["AS_DailyLife_Grooming_Mopping_01", "AS_DailyLife_Grooming_Mopping_02", "AS_DailyLife_Chores_WipeSurface_Standing_01"]
PATHS = 180         # every rig path but the head's Spotlight and the IKRig branch, as 0-XNPCCore's converted clips
SCALED = 84         # the 80 support bones (*_sup_*) and LeftArm, RightArm, LeftFoot, RightFoot


def say(text):
    print(text, flush=True)


def md5(path):
    h = hashlib.md5()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def copy_inputs(project, pack):
    found = {}
    for where, _dirs, files in os.walk(pack):
        for name in files:
            stem, ext = os.path.splitext(name)
            if ext.lower() == ".fbx" and stem in CLIPS and stem not in found:
                found[stem] = os.path.join(where, name)
    missing = [c for c in CLIPS if c not in found]
    if missing:
        sys.exit("not in %s: %s" % (pack, ", ".join(c + ".fbx" for c in missing)))
    dst_dir = os.path.join(project, *ASSET_SUB.split("/"))
    os.makedirs(dst_dir, exist_ok=True)
    for stem in CLIPS:
        src = found[stem]
        dst = os.path.join(dst_dir, stem + ".fbx")
        if not os.path.isfile(dst) or open(src, "rb").read() != open(dst, "rb").read():
            shutil.copyfile(src, dst)
            say("  copied " + stem + ".fbx")
        else:
            say("  " + stem + ".fbx already there")
    script = os.path.join(REPO, "art", "dailylife", "BuildScDailyLife.cs")
    if not os.path.isfile(script):
        sys.exit("missing " + script)
    editor = os.path.join(project, "Assets", "Editor")
    os.makedirs(editor, exist_ok=True)
    dst = os.path.join(editor, "BuildScDailyLife.cs")
    if not os.path.isfile(dst) or open(script, "rb").read() != open(dst, "rb").read():
        shutil.copyfile(script, dst)
        say("  copied BuildScDailyLife.cs -> Assets/Editor")


def run_unity(unity, project, game):
    standalone = os.path.join(game, "Data", "Addressables", "Standalone")
    if not os.path.isdir(standalone):
        sys.exit("no %s - is --game the game's install folder?" % standalone)
    log = os.path.join(project, "build_scdailylife.log")
    if os.path.exists(log):
        os.remove(log)
    out = os.path.join(project, BUILT, BUNDLE)
    if os.path.exists(out):
        os.remove(out)
    env = dict(os.environ)
    env["SC_DAILYLIFE_STANDALONE"] = standalone
    say("  running Unity (a few minutes the first time)...")
    code = subprocess.call([unity, "-batchmode", "-quit", "-projectPath", project, "-executeMethod",
                            "BuildScDailyLife.Build", "-buildTarget", "Win64", "-logFile", log], env=env)
    text = open(log, encoding="utf-8", errors="replace").read() if os.path.exists(log) else ""
    ours, seen = [], set()
    for line in text.splitlines():
        if "[ScDailyLife]" in line and line not in seen:        # Unity writes each log line twice
            seen.add(line)
            ours.append(line.split("[ScDailyLife] ", 1)[1])
    for line in ours:
        say("    " + line)
    trouble = [line for line in text.splitlines() if "error CS" in line]
    for line in sorted(set(trouble))[:20]:
        say("  LOG: " + line.strip())
    if code != 0 or trouble or not os.path.isfile(out) or "done" not in ours:
        sys.exit("the Unity build failed (exit code %s): see %s" % (code, log))
    return out


def inner_names(env):
    """The CAB-... names inside a loaded bundle (the game refuses a second bundle whose CAB name is already loaded)."""
    names = set()
    for f in env.files.values():
        for inner in getattr(f, "files", {}) or {}:
            if inner.upper().startswith("CAB-") and "." not in inner:
                names.add(inner)
    return names


def check_bundle(path):
    import UnityPy
    env = UnityPy.load(path)
    kinds = {}
    for obj in env.objects:
        kinds[obj.type.name] = kinds.get(obj.type.name, 0) + 1
    say("  objects: " + ", ".join("%s %d" % kv for kv in sorted(kinds.items())))
    problems = []
    if not kinds.get("AssetBundle"):
        problems.append("no AssetBundle object: the AssetBundle module was missing from the build")
    names = sorted(p.lower() for p in env.container)
    for stem in CLIPS:
        for want in (stem, stem + "_Humanoid"):
            if not any(p.endswith("/" + want.lower() + ".anim") for p in names):
                problems.append(want + " is not in the container")
    for obj in env.objects:
        if obj.type.name != "AnimationClip":
            continue
        tree = obj.read_typetree()
        name = tree["m_Name"]
        binds = tree["m_ClipBindingConstant"]["genericBindings"]
        muscle = tree["m_MuscleClip"]
        loop = muscle.get("m_LoopTime")
        by_attr = {}
        for b in binds:
            if b["typeID"] == 4:                     # Transform
                by_attr.setdefault(b["attribute"], set()).add(b["path"])
        animator = sum(1 for b in binds if b["typeID"] == 95)
        pos, rot, scl = (len(by_attr.get(a, ())) for a in (1, 2, 3))
        say("  %s: position %d, rotation %d, scale %d paths, %d muscle binding(s), loop %s, %.3f s"
            % (name, pos, rot, scl, animator, loop, muscle["m_StopTime"] - muscle["m_StartTime"]))
        if loop:
            problems.append(name + " loops (SC plays each clip once, then the next)")
        if name.endswith("_Humanoid"):
            if animator == 0:
                problems.append(name + " has no muscle curves")
        elif (pos, rot, scl) != (PATHS, PATHS, SCALED) or animator:
            problems.append("%s keys %d/%d/%d paths (want %d/%d/%d) and %d muscle binding(s)"
                            % (name, pos, rot, scl, PATHS, PATHS, SCALED, animator))
    cab_names = inner_names(env)
    say("  CAB: " + (", ".join(sorted(cab_names)) or "?"))
    res = os.path.join(REPO, "Resources")
    for other in sorted(os.listdir(res)) if os.path.isdir(res) else []:
        if not other.endswith(".unity3d") or other == os.path.basename(DEPLOYED):
            continue
        clash = cab_names & inner_names(UnityPy.load(os.path.join(res, other)))
        if clash:
            problems.append("the CAB name %s is also in Resources/%s" % (", ".join(sorted(clash)), other))
    for p in problems:
        say("  PROBLEM: " + p)
    return not problems


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--no-copy", action="store_true", help="build and check, but leave Resources/ alone")
    ap.add_argument("--pack", default=PACK, help="a folder holding the three FBX files; default: SC_DAILYLIFE_PACK")
    ap.add_argument("--game", default=GAME, help="the game's 3.4 install; default: SC_GAME_34")
    ap.add_argument("--unity", default=UNITY, help="Unity.exe; default: SC_UNITY_EXE, else 2022.3.62f2 under Program Files")
    ap.add_argument("--project", default=PROJECT, help="the shared Unity project; default: SC_UNITY_PROJECT")
    args = ap.parse_args()
    if not args.pack:
        ap.error("no pack folder: pass --pack or set SC_DAILYLIFE_PACK")
    if not args.game:
        ap.error("no game folder: pass --game or set SC_GAME_34")
    if not args.project:
        ap.error("no Unity project: pass --project or set SC_UNITY_PROJECT")
    if not os.path.isfile(args.unity):
        sys.exit("no Unity at " + args.unity)
    if not os.path.isdir(args.project):
        sys.exit("no Unity project at " + args.project)

    say("inputs")
    copy_inputs(args.project, args.pack)
    say("build")
    out = run_unity(args.unity, args.project, args.game)
    say("check")
    if not check_bundle(out):
        sys.exit("the bundle has problems (above): it was not copied")
    if args.no_copy:
        say("built %s (%d bytes, md5 %s); --no-copy, so Resources/ is untouched" % (out, os.path.getsize(out), md5(out)))
        return
    os.makedirs(os.path.dirname(DEPLOYED), exist_ok=True)
    shutil.copyfile(out, DEPLOYED)
    say("copied -> %s (%d bytes, md5 %s)" % (DEPLOYED, os.path.getsize(DEPLOYED), md5(DEPLOYED)))


main()
