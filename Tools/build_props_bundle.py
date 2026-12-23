"""Build the bundles of SC's own block models (round MD1): Resources/SCLandClaim.unity3d (the Land Claim: a command desk, prefab
SC_LandClaim), Resources/SCPackingStation.unity3d (the Packing Station: a packing bench, prefab SC_PackingStation) and, round MIL6b,
Resources/SCPilotWreck.unity3d (the downed pilot's helicopter, prefab SC_ScoutWreck), and their icons.

    python -I Tools/build_props_bundle.py --props <folder> [--only <prefab>,...] [--project <Unity project>] [--unity <Unity.exe>] [--no-copy]

--only: these alone, the other bundles stay as they are.

Each path can come from an environment variable instead (no machine-specific defaults; this repo is public):
    --props    SC_PROPS          required: the folder with the models' Blender scripts and what they export (below)
    --project  SC_PROPS_UNITY    default: <props>/Unity, a small project of its own (Linear color space, the game's tag list)
    --unity    SC_UNITY_EXE      default: Unity 2022.3.62f2 in Unity Hub's usual place under Program Files

The models are SC's own: made in Blender by a script each (every board, bolt and paper is a line of it), with surfaces from an image
model on the maker's computer, baked into one set of maps. So the bundles and icons are in this repo; the scripts' folder is not. It has:
    <Folder>/game/<Source>.fbx          LOD0, LOD1, LOD2 and Solid (the boxes one bumps into); front -Y, up Z, meters
    <Folder>/game/<Source>_d.png        color          _n.png  normal (OpenGL, as Blender and Unity have it)
    <Folder>/game/<Source>_rmom.png     the game's own packing: red roughness, green metal, blue ambient occlusion, alpha 1
    <Folder>/game/<Source>_e.png        what glows (optional)
    <Folder>/game/<Source>_glass.png    panes: color and, in alpha, how dense (only a model with glass: GLASS0, GLASS1, GLASS2 in its fbx)
    <Folder>/preview/icon_big.png       the icon, large, on a clear ground

 1. Copies those and art/props/*.cs into the project. 2. Checks the project's tags and color space. 3. Runs Unity in batch mode
(BuildScProps.Build) and reads its log. 4. Checks each bundle with UnityPy (check). 5. Copies the bundles to Resources/ and writes the
icons (160 x 160) to UIAtlases/ItemIconAtlas/, unless --no-copy.
"""
import argparse
import os
import shutil
import subprocess
import sys

TOOLS = os.path.dirname(os.path.abspath(__file__))
if TOOLS not in sys.path:
    sys.path.insert(0, TOOLS)          # python -I leaves the script's own folder off sys.path
import build_console_bundle as shared  # noqa: E402  (its tag list and winding check)

REPO = os.path.dirname(TOOLS)
BUILT = "BuiltScProps"
SUB = os.path.join("Assets", "SurvivorCommunity", "Props")
say = shared.say

# prefab: the folder and files it is made from, its bundle, where that goes, its icon, its maps' sizes (color, normal, mask), damage groups,
# and one thing whose place shows that nothing is mirrored or turned: (lowest y, highest y, least z) -> about where (x, z) in Unity
PROPS = {
    "SC_LandClaim": dict(folder="CommandDesk", source="SC_CommandDesk", bundle="sclandclaim", to="SCLandClaim.unity3d", icon="scLandClaim.png",
                         sizes=(4096, 2048, 2048), damage=True, mark=((1.52, 1.70, -0.25), (1.01, -0.075), "the strongbox on the locker")),
    "SC_PackingStation": dict(folder="PackingBench", source="SC_PackingStation", bundle="scpackingstation", to="SCPackingStation.unity3d", icon="scPackingStation.png",
                              sizes=(4096, 2048, 1024), damage=False, mark=((1.12, 1.30, -1.0), (0.0, -0.285), "the paper roll")),
    "SC_ScoutWreck": dict(folder="ScoutHelicopter", source="SC_ScoutWreck", bundle="scpilotwreck", to="SCPilotWreck.unity3d", icon="scPilotWreck.png",
                          sizes=(4096, 2048, 1024), damage=False, glass=2048, streams=True, mark=((0.36, 0.44, 1.50), (-0.21, 1.72), "the light under the nose")),
}


def copy_inputs(props, project, wanted):
    dst = os.path.join(project, SUB)
    editor = os.path.join(project, "Assets", "Editor")
    os.makedirs(dst, exist_ok=True)
    os.makedirs(editor, exist_ok=True)
    for p in wanted.values():
        src = os.path.join(props, p["folder"], "game")
        for tail in (".fbx", "_d.png", "_n.png", "_rmom.png", "_e.png") + (("_glass.png",) if p.get("glass") else ()):
            f = os.path.join(src, p["source"] + tail)
            if os.path.isfile(f):
                shared.write_if_changed(os.path.join(dst, p["source"] + tail), open(f, "rb").read())
            elif tail != "_e.png":
                sys.exit("missing " + f)
            else:                                                # a model that stopped glowing: no old glow map stays in the project
                for old in (os.path.join(dst, p["source"] + tail), os.path.join(dst, p["source"] + tail + ".meta")):
                    if os.path.isfile(old):
                        os.remove(old)
    art = os.path.join(REPO, "art", "props")
    shared.write_if_changed(os.path.join(editor, "BuildScProps.cs"), open(os.path.join(art, "BuildScProps.cs"), "rb").read())
    shared.write_if_changed(os.path.join(project, "Assets", "RootTransformRefParent.cs"), open(os.path.join(art, "RootTransformRefParent.cs"), "rb").read())


def run_unity(unity, project, wanted):
    log = os.path.join(project, "build_scprops.log")
    if os.path.exists(log):
        os.remove(log)
    shutil.rmtree(os.path.join(project, BUILT), ignore_errors=True)
    say("  running Unity (a few minutes the first time)...")
    code = subprocess.call([unity, "-batchmode", "-quit", "-projectPath", project, "-executeMethod", "BuildScProps.Build", "-buildTarget", "Win64", "-logFile", log, "-scprops", ",".join(wanted)])
    text = open(log, encoding="utf-8", errors="replace").read() if os.path.exists(log) else ""
    ours, seen = [line.split("[ScProps] ", 1)[1] for line in text.splitlines() if "[ScProps] " in line], set()
    for line in ours:
        if line not in seen:                    # Unity writes each log line twice
            seen.add(line)
            say("    " + line)
    trouble = sorted({line.strip() for line in text.splitlines() if "error CS" in line or "not supported because" in line or "is not defined" in line})
    for line in trouble[:20]:
        say("  LOG: " + line)
    if code != 0 or trouble or "done" not in seen:
        sys.exit("the Unity build failed (exit code %s): see %s" % (code, log))


def check(path, prefab, p):
    """The built bundle, read back: what the game and Patches_BlockModels rely on."""
    import numpy as np
    import UnityPy
    from UnityPy.helpers.MeshHelper import MeshHandler
    env, bad, count, tags, layers, scripts = UnityPy.load(path), [], {}, {}, {}, []
    for obj in env.objects:
        count[obj.type.name] = count.get(obj.type.name, 0) + 1
    say("  %s, %.1f MB: %s" % (os.path.basename(path), os.path.getsize(path) / 1e6, ", ".join("%s %d" % kv for kv in sorted(count.items()))))
    if [os.path.basename(n).lower() for n in env.container] != [prefab.lower() + ".prefab"]:
        bad.append("the bundle's entry is %s" % list(env.container))
    root = None
    for obj in env.objects:
        kind = obj.type.name
        if kind == "GameObject":
            go = obj.read()
            tags.setdefault(go.m_Name, set()).add(go.m_Tag)
            layers.setdefault(go.m_Name, set()).add(go.m_Layer)
            if go.m_Name == prefab:
                root = [c.component.deref().type.name for c in go.m_Component]
        elif kind == "MonoScript":
            ms = obj.read()
            scripts.append("%s, %s" % (ms.m_AssemblyName, ms.m_ClassName))
        elif kind == "Texture2D":
            t = obj.read()
            size, fmt = max(t.m_Width, t.m_Height), getattr(t.m_TextureFormat, "name", str(t.m_TextureFormat))
            tail = t.m_Name.rsplit("_", 1)[1]
            want = dict(d=p["sizes"][0], n=p["sizes"][1], rmom=p["sizes"][2], glass=p.get("glass")).get(tail)
            ignore, streams = obj.read_typetree().get("m_IgnoreMipmapLimit"), bool(obj.read_typetree().get("m_StreamingMipmaps"))
            say("    %s %d %s, %d mips, full size at any Texture Quality: %s, streams: %s" % (t.m_Name, size, fmt, t.m_MipCount, ignore, streams))
            if streams != bool(p.get("streams")) or (want and size != want) or t.m_MipCount < 9 or not ignore or t.image is None:
                bad.append("texture %s is not as wanted (%s)" % (t.m_Name, want))
        elif kind == "Mesh":
            tree, h = obj.read_typetree(), MeshHandler(obj.read())
            h.process()
            v = np.asarray(h.m_Vertices, dtype=float)[:, :3]
            uv = tree["m_VertexData"]["m_Channels"][4]
            agree = shared.winding_agrees(obj)
            tris = sum(len(s) for s in h.get_triangles())
            say("    %s: %d triangles, %s to %s, faces and normals agree %.0f%%" % (tree["m_Name"], tris, v.min(0).round(3).tolist(), v.max(0).round(3).tolist(), 100 * agree))
            if agree < 0.97 and not tree["m_Name"].startswith("GLASS"):       # a pane has two faces back to back
                bad.append("mesh %s is inside out (%.0f%%)" % (tree["m_Name"], 100 * agree))
            if tree["m_Name"] != "Solid" and uv.get("format") != 0:
                bad.append("mesh %s has short UVs" % tree["m_Name"])
            if tree["m_Name"] == "LOD0":
                (lo, hi, z0), (wx, wz), what = p["mark"]
                at = v[(v[:, 1] > lo) & (v[:, 1] < hi) & (v[:, 2] > z0)]
                c = (at.min(0) + at.max(0)) / 2 if len(at) else np.array([9.0, 9, 9])
                say("    %s is at x %.2f, z %.2f" % (what, c[0], c[2]))
                if abs(c[0] - wx) > 0.06 or abs(c[2] - wz) > 0.06:
                    bad.append("%s should be at x %.2f, z %.2f: the model is mirrored or turned" % (what, wx, wz))
        elif kind == "Shader":
            tree = obj.read_typetree()
            if tree["m_ParsedForm"]["m_Name"] != "Standard" or len(tree.get("platforms") or []) < 2:
                bad.append("shader %s for platforms %s" % (tree["m_ParsedForm"]["m_Name"], tree.get("platforms")))
    if tags.get(prefab) != {shared.T_BLOCK} or layers.get(prefab) != {shared.BLOCK_LAYER} or tags.get("Collision") != {shared.T_BLOCK} or layers.get("Collision") != {shared.BLOCK_LAYER}:
        bad.append("the root or the Collision child is not T_Block on layer %d" % shared.BLOCK_LAYER)
    if root is None or "LODGroup" not in root or any(c.endswith("Collider") for c in root):
        bad.append("the root needs a LODGroup and no collider: %s" % root)
    groups = ("DMG0", "DMG1") if p["damage"] else ("Model",)
    if any(tags.get(g) != {0} or layers.get(g) != {0} for g in groups + ("LOD0", "LOD1", "LOD2")):
        bad.append("one of %s is missing, or tagged" % (groups,))
    if "Assembly-CSharp, RootTransformRefParent" not in scripts:
        bad.append("no RootTransformRefParent from Assembly-CSharp")
    panes = 1 if p.get("glass") else 0
    if count.get("MeshCollider") != 1 or count.get("BoxCollider") or count.get("Mesh") != 4 + 3 * panes or count.get("Material") != 1 + panes:
        bad.append("expected one mesh collider, %d meshes and %d material(s)" % (4 + 3 * panes, 1 + panes))
    for b in bad:
        say("  PROBLEM: " + b)
    return not bad


def icon(src, dst, size=160, margin=3):
    from PIL import Image
    a = Image.open(src).convert("RGBA")
    a = a.crop(a.getchannel("A").point(lambda v: 255 if v > 12 else 0).getbbox())
    k = min((size - 2 * margin) / a.width, (size - 2 * margin) / a.height)
    a = a.convert("RGBa").resize((max(1, round(a.width * k)), max(1, round(a.height * k))), Image.LANCZOS).convert("RGBA")      # RGBa: no dark rim
    out = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    out.paste(a, ((size - a.width) // 2, (size - a.height) // 2))
    out.save(dst)
    say("  icon " + os.path.relpath(dst, REPO))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--props", default=os.environ.get("SC_PROPS"))
    ap.add_argument("--project", default=os.environ.get("SC_PROPS_UNITY"))
    ap.add_argument("--unity", default=shared.UNITY)
    ap.add_argument("--no-copy", action="store_true")
    ap.add_argument("--only", default="")
    a = ap.parse_args()
    wanted = {k: v for k, v in PROPS.items() if not a.only or k in a.only.split(",")}
    if not wanted:
        sys.exit("--only names none of " + ", ".join(PROPS))
    if not a.props or not os.path.isdir(a.props):
        sys.exit("--props <folder> (or SC_PROPS): the models' folder")
    project = a.project or os.path.join(a.props, "Unity")
    if not os.path.isfile(a.unity):
        sys.exit("no Unity at " + a.unity)
    copy_inputs(a.props, project, wanted)
    shared.ensure_tags(project)
    if "m_ActiveColorSpace: 1" not in open(os.path.join(project, "ProjectSettings", "ProjectSettings.asset"), encoding="utf-8").read():
        sys.exit("the Unity project is not in Linear color space, and the game is")
    run_unity(a.unity, project, wanted)
    good = [check(os.path.join(project, BUILT, p["bundle"]), name, p) for name, p in wanted.items()]
    if not all(good):
        sys.exit("a bundle is not as it must be: nothing copied")
    if a.no_copy:
        say("checked; not copied")
        return
    for p in wanted.values():
        shutil.copyfile(os.path.join(project, BUILT, p["bundle"]), os.path.join(REPO, "Resources", p["to"]))
        say("  Resources/" + p["to"])
        icon(os.path.join(a.props, p["folder"], "preview", "icon_big.png"), os.path.join(REPO, "UIAtlases", "ItemIconAtlas", p["icon"]))


if __name__ == "__main__":
    main()
