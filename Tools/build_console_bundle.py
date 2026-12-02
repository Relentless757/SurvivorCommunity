"""Build Resources/SCGameConsole.unity3d, the asset bundle holding the video game console block's model (round LG1).

    python -I Tools/build_console_bundle.py --glb <LoungeGameConsole.glb> [--pictures <folder>] [--no-copy]
                                            [--unity <Unity.exe>] [--project <Unity project>]

Each path can come from an environment variable instead (no machine-specific defaults; this repo is public):
    --glb       SC_CONSOLE_GLB       one or the other is required: the console model, a binary glTF kept outside the repo
    --project   SC_UNITY_PROJECT     one or the other is required
    --pictures  SC_CONSOLE_PICTURES  default: the folder the .glb is in
    --unity     SC_UNITY_EXE         default: Unity 2022.3.62f2 in Unity Hub's usual place under Program Files

The shared Unity project has no glTF importer, so this converts the model itself, in order:
 1. Reads the .glb (one mesh, one primitive: positions, normals, one UV set; one material with a base color map, a
    normal map and a metallic-roughness map) and writes Assets/SurvivorCommunity/GameConsole/GameConsole.obj into the
    project - scaled by SCALE, centered on x and z, standing on y = 0, every triangle kept - with the maps as PNGs:
    GameConsole_d.png (base color), GameConsole_n.png (normal) and GameConsole_ms.png, the metallic-roughness map
    repacked for Unity's Standard shader (R metallic from glTF's blue, A smoothness = 1 - glTF's green roughness).
    glTF and OBJ are both right-handed with Y up and the asset's front on +Z. Unity's OBJ importer (bakeAxisConversion)
    maps (x, y, z) to (x, y, -z) - one axis flipped, so a true conversion, not a mirror, but the front ends up on -Z (the
    first build showed it: the gamepad behind the console). So the converter turns the model half round first
    ((x, z) to (-x, -z), a rotation), and the front comes out on +Z. glTF's UV origin is the top left, OBJ's the bottom
    left, so v becomes 1 - v.
 2. Copies art/gameconsole/BuildScGameConsole.cs from this repo into the project's Assets/Editor.
 3. Makes sure the project's tag list starts as the game's does (T_Block is 20004; see build_landclaim_bundle.py).
 4. Runs Unity in batch mode (BuildScGameConsole.Build) and reads its log.
 5. Checks the built bundle with UnityPy: the prefab is in it; the root is T_Block on layer 16 with a LODGroup and no
    collider; the Collision child is T_Block on layer 16 with one BoxCollider and "Assembly-CSharp,
    RootTransformRefParent"; the mesh has every triangle, its bounds are the scaled model's and its winding agrees with
    its normals; the textures decode with mip chains; the Standard shader is compiled for more than Direct3D.
 6. Writes the build's pictures into --pictures: preview_front34.png, preview_front.png, preview_top.png and
    icon_candidate_160.png (the block ships with a vanilla stand-in icon; this one is a candidate, not used).
 7. Copies the bundle to Resources/SCGameConsole.unity3d, unless --no-copy.
The project's ProjectSettings.asset is put back as it was afterwards (the build changes the graphics API list while it
runs). The model is the user's own (generated for this mod), so the bundle is committed; the .glb is not.
"""
import argparse
import io
import json
import os
import shutil
import struct
import subprocess
import sys

REPO = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
UNITY = os.environ.get("SC_UNITY_EXE") or os.path.join(
    os.environ.get("ProgramFiles", "Program Files"), "Unity", "Hub", "Editor", "2022.3.62f2", "Editor", "Unity.exe")
PROJECT = os.environ.get("SC_UNITY_PROJECT")
GLB = os.environ.get("SC_CONSOLE_GLB")
PICTURES = os.environ.get("SC_CONSOLE_PICTURES")
BUNDLE = "scgameconsole"
BUILT = "BuiltScGameConsole"
PREFAB = "SC_GameConsole"
DEPLOYED = os.path.join(REPO, "Resources", "SCGameConsole.unity3d")
ASSET_SUB = "Assets/SurvivorCommunity/GameConsole"
SOURCE = "GameConsole"
LOG_TAG = "[ScGameConsole]"

# The source is 0.956 x 0.208 x 1.0 m with the gamepad and the cord; at 0.6 the console's body is about 0.35 m wide.
SCALE = 0.6

# 7 Days to Die 3.4's tag list, in order (TagManager in the game's data.unity3d). T_Block is 20004.
GAME_TAGS = """Item T_Mesh B_Mesh T_Mesh_B T_Block SB_Prefabs SB_StartPoint SB_EntitySpawner SB_TraderTeleport E_Player
E_BP_Body E_BP_Head E_Car E_BP_LArm E_Animal E_Enemy E_BP_RArm E_BP_LLeg E_BP_RLeg Sky E_BP_Spotlight E_BP_BipedRoot
L_LeftUpperArmGore L_RightUpperArmGore L_HeadGore L_LeftLowerArmGore L_RightLowerArmGore L_LeftUpperLegGore
L_LeftLowerLegGore L_RightUpperLegGore L_RightLowerLegGore E_BP_LLowerArm E_BP_RLowerArm E_BP_LLowerLeg
E_BP_RLowerLeg SB_SleeperVolume SB_SleeperSpawn LargeEntityBlocker T_Deco E_Vehicle TE_PrefabSub Sun Moon Physics
E_BP_Special E_Mesh SupplyLit SupplySmoke E_BP_Eye NoOcclude VisibleOnZoom SB_TriggerVolume SB_InfoVolume
SB_WallVolume LOD E_VehicleStrong E_BP_Temp AudioRigidBody ModMesh ModOn D_Accessory GroundProxy""".split()
T_BLOCK = 20000 + GAME_TAGS.index("T_Block")
BLOCK_LAYER = 16


def say(text):
    print(text, flush=True)


# ---- 1. the conversion --------------------------------------------------------------------------------------------

def read_glb(path):
    data = open(path, "rb").read()
    magic, _version, length = struct.unpack_from("<4sII", data, 0)
    if magic != b"glTF":
        sys.exit("%s is not a binary glTF" % path)
    off, chunks = 12, []
    while off < length:
        clen, _ctype = struct.unpack_from("<I4s", data, off)
        chunks.append(data[off + 8: off + 8 + clen])
        off += 8 + clen
    return json.loads(chunks[0].decode("utf-8")), (chunks[1] if len(chunks) > 1 else b"")


def accessor(js, binc, index):
    import numpy as np
    kinds = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
    widths = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}
    a = js["accessors"][index]
    bv = js["bufferViews"][a["bufferView"]]
    dt = np.dtype(kinds[a["componentType"]])
    n = widths[a["type"]]
    start = bv.get("byteOffset", 0) + a.get("byteOffset", 0)
    stride = bv.get("byteStride", 0) or dt.itemsize * n
    rows = [np.frombuffer(binc, dtype=dt, count=n, offset=start + k * stride) for k in range(a["count"])]
    out = np.array(rows, dtype=dt).reshape(a["count"], n)
    if a.get("normalized"):
        out = out.astype(np.float32) / np.iinfo(dt).max
    return out


def image(js, binc, texture_index):
    from PIL import Image
    im = js["images"][js["textures"][texture_index]["source"]]
    bv = js["bufferViews"][im["bufferView"]]
    raw = binc[bv.get("byteOffset", 0): bv.get("byteOffset", 0) + bv["byteLength"]]
    return Image.open(io.BytesIO(raw))


def convert(glb, dst_dir):
    """The .glb as GameConsole.obj and its three maps in dst_dir. Returns the bounds Unity should see (min, size): the
    source's, scaled and centered (the half turn and the importer's flip cancel out)."""
    import numpy as np
    from PIL import Image
    js, binc = read_glb(glb)
    meshes = js.get("meshes", [])
    if len(meshes) != 1 or len(meshes[0]["primitives"]) != 1:
        sys.exit("expected one mesh with one primitive in %s" % glb)
    for node in js.get("nodes", []):
        if any(k in node for k in ("matrix", "translation", "rotation", "scale")):
            sys.exit("a node of %s carries a transform; this converter takes the vertices as they are" % glb)
    prim = meshes[0]["primitives"][0]
    if prim.get("mode", 4) != 4:
        sys.exit("the primitive is not a triangle list")
    attrs = prim["attributes"]
    for need in ("POSITION", "NORMAL", "TEXCOORD_0"):
        if need not in attrs:
            sys.exit("the mesh has no " + need)
    pos = accessor(js, binc, attrs["POSITION"]).astype(np.float64)
    nrm = accessor(js, binc, attrs["NORMAL"]).astype(np.float64)
    uv = accessor(js, binc, attrs["TEXCOORD_0"]).astype(np.float64)
    idx = accessor(js, binc, prim["indices"]).reshape(-1).astype(np.int64)
    if len(idx) % 3:
        sys.exit("the index count is not a multiple of 3")

    lo, hi = pos.min(0), pos.max(0)
    center = np.array([(lo[0] + hi[0]) / 2.0, lo[1], (lo[2] + hi[2]) / 2.0])
    pos = (pos - center) * SCALE
    nrm = nrm / np.maximum(np.linalg.norm(nrm, axis=1, keepdims=True), 1e-12)
    lo, hi = pos.min(0), pos.max(0)
    # the half turn (see the top): Unity's importer then flips z back, so the front (+Z in the source) is +Z in Unity
    turn = np.array([-1.0, 1.0, -1.0])
    pos = pos * turn
    nrm = nrm * turn

    out = io.StringIO()
    out.write("# SC_GameConsole (round LG1): written by Tools/build_console_bundle.py from the source .glb, scaled %g,\n"
              "# centered on x and z, standing on y = 0; the front (the gamepad) on +Z.\n" % SCALE)
    out.write("o GameConsole\n")
    for p in pos:
        out.write("v %.6f %.6f %.6f\n" % (p[0], p[1], p[2]))
    for t in uv:
        out.write("vt %.6f %.6f\n" % (t[0], 1.0 - t[1]))
    for n in nrm:
        out.write("vn %.6f %.6f %.6f\n" % (n[0], n[1], n[2]))
    tris = idx.reshape(-1, 3) + 1
    for a, b, c in tris:
        out.write("f %d/%d/%d %d/%d/%d %d/%d/%d\n" % (a, a, a, b, b, b, c, c, c))
    write_if_changed(os.path.join(dst_dir, SOURCE + ".obj"), out.getvalue().encode("ascii"))
    say("  model: %d vertices, %d triangles, %.4f x %.4f x %.4f m at %g"
        % (len(pos), len(tris), hi[0] - lo[0], hi[1] - lo[1], hi[2] - lo[2], SCALE))

    mats = js.get("materials", [])
    if len(mats) != 1:
        sys.exit("expected one material")
    pbr = mats[0].get("pbrMetallicRoughness", {})
    for factor in ("baseColorFactor", "metallicFactor", "roughnessFactor"):
        if factor in pbr:
            say("  note: the material sets %s %s (not baked into the maps)" % (factor, pbr[factor]))
    if "occlusionTexture" in mats[0] or "emissiveTexture" in mats[0]:
        say("  note: the material's occlusion / emissive maps are not used")
    if mats[0].get("doubleSided"):
        say("  note: the source is double-sided; Standard draws front faces only")
    base = image(js, binc, pbr["baseColorTexture"]["index"]).convert("RGB")
    normal = image(js, binc, mats[0]["normalTexture"]["index"]).convert("RGB")
    mr = np.asarray(image(js, binc, pbr["metallicRoughnessTexture"]["index"]).convert("RGB"), dtype=np.uint8)
    ms = np.zeros(mr.shape[:2] + (4,), dtype=np.uint8)
    ms[..., 0] = mr[..., 2]                      # glTF blue: metallic -> Standard's red
    ms[..., 3] = 255 - mr[..., 1]                # glTF green: roughness -> Standard's alpha: smoothness
    for name, img in (("_d", base), ("_n", normal), ("_ms", Image.fromarray(ms, "RGBA"))):
        buf = io.BytesIO()
        img.save(buf, "PNG")
        write_if_changed(os.path.join(dst_dir, SOURCE + name + ".png"), buf.getvalue())
        say("  map %s%s.png %dx%d" % (SOURCE, name, img.width, img.height))
    return lo, hi - lo


def write_if_changed(path, data):
    if os.path.isfile(path) and open(path, "rb").read() == data:
        return
    with open(path, "wb") as fh:
        fh.write(data)
    say("  wrote " + os.path.basename(path))


def copy_script(project):
    script = os.path.join(REPO, "art", "gameconsole", "BuildScGameConsole.cs")
    if not os.path.isfile(script):
        sys.exit("missing " + script)
    editor = os.path.join(project, "Assets", "Editor")
    os.makedirs(editor, exist_ok=True)
    write_if_changed(os.path.join(editor, "BuildScGameConsole.cs"), open(script, "rb").read())
    have = []
    for where, _dirs, files in os.walk(os.path.join(project, "Assets")):
        if "RootTransformRefParent.cs" in files:
            have.append(where)
    if not have:
        sys.exit("no RootTransformRefParent stand-in in the project: run Tools/build_landclaim_bundle.py once, which "
                 "writes it, or add the two stub classes it describes")


def ensure_tags(project):
    path = os.path.join(project, "ProjectSettings", "TagManager.asset")
    lines = open(path, encoding="utf-8").read().split("\n")
    at = next(i for i, line in enumerate(lines) if line.startswith("  tags:"))
    have, end = [], at + 1
    if lines[at].strip() != "tags: []":
        while end < len(lines) and lines[end].startswith("  - "):
            have.append(lines[end][4:].strip())
            end += 1
    if have[:len(GAME_TAGS)] == GAME_TAGS:
        say("  the project's tag list starts as the game's does")
        return
    sys.exit("the Unity project's tag list does not start as the game's (%s ...): run Tools/build_landclaim_bundle.py, "
             "which writes it, or put the game's tags first in the game's order" % ", ".join(have[:6]))


# ---- 4. Unity ---------------------------------------------------------------------------------------------------

def run_unity(unity, project):
    log = os.path.join(project, "build_scgameconsole.log")
    settings = os.path.join(project, "ProjectSettings", "ProjectSettings.asset")
    before = open(settings, "rb").read()
    if os.path.exists(log):
        os.remove(log)
    built = os.path.join(project, BUILT)
    out = os.path.join(built, BUNDLE)
    if os.path.exists(out):
        os.remove(out)
    if os.path.isdir(built):
        for name in os.listdir(built):
            if name.endswith(".rgb"):
                os.remove(os.path.join(built, name))
    say("  running Unity (a few minutes the first time)...")
    try:
        code = subprocess.call([unity, "-batchmode", "-quit", "-projectPath", project, "-executeMethod",
                                "BuildScGameConsole.Build", "-buildTarget", "Win64", "-logFile", log])
    finally:
        if open(settings, "rb").read() != before:
            open(settings, "wb").write(before)
            say("  ProjectSettings.asset put back as it was")
    text = open(log, encoding="utf-8", errors="replace").read() if os.path.exists(log) else ""
    ours, seen = [], set()
    for line in text.splitlines():
        if LOG_TAG in line and line not in seen:      # Unity writes each log line twice
            seen.add(line)
            ours.append(line)
            say("    " + line.split(LOG_TAG + " ", 1)[1])
    trouble = [line for line in text.splitlines()
               if "not supported because" in line or "error CS" in line or "is not defined" in line]
    for line in sorted(set(trouble))[:20]:
        say("  LOG: " + line.strip())
    if code != 0 or trouble or not os.path.isfile(out) or not any(line.endswith(" done") for line in ours):
        sys.exit("the Unity build failed (exit code %s): see %s" % (code, log))
    return out


# ---- 5. the checks ------------------------------------------------------------------------------------------------

def check_bundle(path, want_min, want_size, want_tris):
    import UnityPy
    env = UnityPy.load(path)
    kinds = {}
    for obj in env.objects:
        kinds[obj.type.name] = kinds.get(obj.type.name, 0) + 1
    say("  objects: " + ", ".join("%s %d" % kv for kv in sorted(kinds.items())))
    problems = []
    if not kinds.get("AssetBundle"):
        problems.append("no AssetBundle object: the AssetBundle module was missing from the build")
    names = [p.lower() for p in env.container]
    if not any(p.endswith(PREFAB.lower() + ".prefab") for p in names):
        problems.append("%s.prefab is not in the container: %s" % (PREFAB, ", ".join(names)))

    gos, scripts = {}, []
    for obj in env.objects:
        if obj.type.name == "GameObject":
            go = obj.read()
            gos[go.m_Name] = go
        elif obj.type.name == "MonoScript":
            ms = obj.read()
            scripts.append("%s, %s" % (ms.m_AssemblyName, ms.m_ClassName))
    say("  objects: " + ", ".join("%s tag %s layer %s" % (n, g.m_Tag, g.m_Layer) for n, g in sorted(gos.items())))
    say("  scripts: " + ("; ".join(scripts) if scripts else "none"))

    def components(go):
        return [c.component.deref().type.name for c in go.m_Component]

    root, coll, model = gos.get(PREFAB), gos.get("Collision"), gos.get("Model")
    if root is None or root.m_Tag != T_BLOCK or root.m_Layer != BLOCK_LAYER:
        problems.append("the root is not tagged T_Block (%d) on layer %d" % (T_BLOCK, BLOCK_LAYER))
    else:
        on_root = components(root)
        say("  root components: " + ", ".join(on_root))
        if any(n.endswith("Collider") for n in on_root):
            problems.append("a collider sits on the prefab's root (the game would take it for the block's bounds)")
        if "LODGroup" not in on_root:
            problems.append("no LODGroup on the root")
    if coll is None or coll.m_Tag != T_BLOCK or coll.m_Layer != BLOCK_LAYER:
        problems.append("the Collision child is not T_Block on layer %d" % BLOCK_LAYER)
    else:
        on_coll = components(coll)
        say("  Collision components: " + ", ".join(on_coll))
        if on_coll.count("BoxCollider") != 1:
            problems.append("the Collision child should carry one BoxCollider")
    if model is None or model.m_Tag != 0 or model.m_Layer != 0:
        problems.append("the Model child is missing, or is not untagged on layer 0")
    if "Assembly-CSharp, RootTransformRefParent" not in scripts:
        problems.append("no RootTransformRefParent script from Assembly-CSharp")
    if kinds.get("BoxCollider", 0) != 1 or kinds.get("MeshCollider", 0) or kinds.get("CapsuleCollider", 0):
        problems.append("expected exactly one collider, a box")

    shaders = []
    for obj in env.objects:
        if obj.type.name == "BoxCollider":
            b = obj.read()
            say("  box collider center (%.3f, %.3f, %.3f) size (%.3f, %.3f, %.3f)"
                % (b.m_Center.x, b.m_Center.y, b.m_Center.z, b.m_Size.x, b.m_Size.y, b.m_Size.z))
            if abs(b.m_Size.x - want_size[0]) > 0.01 or abs(b.m_Size.y - want_size[1]) > 0.01 or abs(b.m_Size.z - want_size[2]) > 0.01:
                problems.append("the box collider does not fit the model")
        elif obj.type.name == "Texture2D":
            tex = obj.read()
            img = tex.image
            say("  texture %s %dx%d %s, %d mip level(s)" % (tex.m_Name, tex.m_Width, tex.m_Height,
                                                            getattr(tex.m_TextureFormat, "name", tex.m_TextureFormat),
                                                            tex.m_MipCount))
            if max(tex.m_Width, tex.m_Height) > 1024 or img is None or tex.m_MipCount < 8:
                problems.append("texture %s is bigger than 1024 or has no mip chain" % tex.m_Name)
        elif obj.type.name == "Mesh":
            mesh = obj.read()
            tree = obj.read_typetree()
            aabb = mesh.m_LocalAABB
            mn = [aabb.m_Center.x - aabb.m_Extent.x, aabb.m_Center.y - aabb.m_Extent.y, aabb.m_Center.z - aabb.m_Extent.z]
            size = [2 * aabb.m_Extent.x, 2 * aabb.m_Extent.y, 2 * aabb.m_Extent.z]
            tris = triangle_count(obj)
            agree = winding_agrees(obj)
            say("  mesh %s: %d vertices, %d triangles, bounds min (%.4f, %.4f, %.4f) size (%.4f, %.4f, %.4f), winding agrees "
                "with normals %.0f%%" % (tree["m_Name"], tree["m_VertexData"]["m_VertexCount"], tris, mn[0], mn[1], mn[2],
                                          size[0], size[1], size[2], 100.0 * agree))
            if tris != want_tris:
                problems.append("mesh %s has %d triangles, the source %d" % (tree["m_Name"], tris, want_tris))
            if any(abs(size[i] - want_size[i]) > 0.005 for i in range(3)) or any(abs(mn[i] - want_min[i]) > 0.005 for i in range(3)):
                problems.append("mesh %s is not the scaled model standing on y = 0 centered on x and z" % tree["m_Name"])
            if agree < 0.9:
                problems.append("mesh %s is inside-out: its winding agrees with its normals only %.0f%% of the time"
                                % (tree["m_Name"], 100.0 * agree))
        elif obj.type.name == "Material":
            tree = obj.read_typetree()
            say("  material %s: keywords %s" % (tree["m_Name"], tree.get("m_ValidKeywords") or tree.get("m_ShaderKeywords")))
        elif obj.type.name == "Shader":
            tree = obj.read_typetree()
            name = tree["m_ParsedForm"]["m_Name"]
            platforms = tree.get("platforms") or tree.get("m_Platforms") or []
            say("  shader %s, compiled for platform ids %s" % (name, list(platforms)))
            shaders.append(name)
            if len(platforms) < 2:
                problems.append("the shader %s is compiled for one graphics API only" % name)
    if shaders != ["Standard"]:
        problems.append("expected the Standard shader alone, found %s" % shaders)
    for p in problems:
        say("  PROBLEM: " + p)
    return not problems


def triangle_count(mesh_obj):
    from UnityPy.helpers.MeshHelper import MeshHandler
    h = MeshHandler(mesh_obj.read())
    h.process()
    return sum(len(sub) for sub in h.get_triangles())


def winding_agrees(mesh_obj):
    """What fraction of a mesh's triangles wind the same way their stored normals point (see build_landclaim_bundle.py)."""
    import numpy as np
    from UnityPy.helpers.MeshHelper import MeshHandler
    h = MeshHandler(mesh_obj.read())
    h.process()
    if not h.m_Normals:
        return 1.0
    tris = []
    for sub in h.get_triangles():
        for f in sub:
            tris += list(f)
    v = np.asarray(h.m_Vertices, dtype=np.float64)
    t = np.asarray(tris, dtype=np.int64).reshape(-1, 3)
    a, b, c = v[t[:, 0]], v[t[:, 1]], v[t[:, 2]]
    gn = np.cross(b - a, c - a)
    ln = np.linalg.norm(gn, axis=1)
    ok = ln > 1e-12
    if not ok.any():
        return 1.0
    gn = gn[ok] / ln[ok, None]
    sn = np.asarray([n[:3] for n in h.m_Normals], dtype=np.float64)[t[ok, 0]]
    sl = np.linalg.norm(sn, axis=1)
    good = sl > 1e-9
    if not good.any():
        return 1.0
    dots = (gn[good] * (sn[good] / sl[good, None])).sum(axis=1)
    return float((dots > 0).mean())


# ---- 6. the pictures ---------------------------------------------------------------------------------------------

def pictures(project, folder):
    from PIL import Image
    made = []
    built = os.path.join(project, BUILT)
    os.makedirs(folder, exist_ok=True)
    for name in sorted(os.listdir(built)):
        if not name.endswith(".rgb"):
            continue
        stem, size = name[:-4].rsplit("_", 1)
        w, h = (int(v) for v in size.split("x"))
        data = open(os.path.join(built, name), "rb").read()
        if len(data) != w * h * 3:
            say("  picture %s has the wrong size, skipped" % name)
            continue
        img = Image.frombytes("RGB", (w, h), data).transpose(Image.FLIP_TOP_BOTTOM)
        out = os.path.join(folder, "icon_candidate_160.png" if stem == "icon" else stem + ".png")
        (icon(img) if stem == "icon" else img).save(out)
        made.append(out)
    if not made:
        say("  WARN: no pictures came back from the build (look for 'WARN: no preview pictures' in the Unity log)")
    return made


def icon(img, size=160, margin=6):
    """The picture on flat magenta as an item icon: the magenta taken out (and out of the soft edges), cropped to the
    model, fitted into a square with a little room around it (build_landclaim_bundle.py's)."""
    import numpy as np
    from PIL import Image
    a = np.asarray(img, dtype=np.float32) / 255.0
    pink = np.clip(np.minimum(a[..., 0], a[..., 2]) - a[..., 1], 0.0, 1.0)
    alpha = 1.0 - pink
    bg = np.array([1.0, 0.0, 1.0], np.float32)
    rgb = np.clip((a - pink[..., None] * bg) / np.maximum(alpha[..., None], 0.05), 0.0, 1.0)
    rgba = np.dstack([rgb, np.where(alpha > 0.04, alpha, 0.0)])
    ys, xs = np.nonzero(rgba[..., 3] > 0.1)
    cut = Image.fromarray((rgba * 255.0 + 0.5).astype(np.uint8), "RGBA").crop(
        (xs.min(), ys.min(), xs.max() + 1, ys.max() + 1))
    room = size - 2 * margin
    scale = min(room / cut.width, room / cut.height)
    cut = cut.resize((max(1, round(cut.width * scale)), max(1, round(cut.height * scale))), Image.LANCZOS)
    out = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    out.paste(cut, ((size - cut.width) // 2, (size - cut.height) // 2), cut)
    return out


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--glb", default=GLB, help="the console model (not in this repo); default: SC_CONSOLE_GLB")
    ap.add_argument("--pictures", default=PICTURES, help="where the previews and the icon candidate go; default: the .glb's folder")
    ap.add_argument("--no-copy", action="store_true", help="build and check, but leave Resources/ alone")
    ap.add_argument("--unity", default=UNITY, help="Unity.exe; default: SC_UNITY_EXE, else 2022.3.62f2 under Program Files")
    ap.add_argument("--project", default=PROJECT, help="the shared Unity project; default: SC_UNITY_PROJECT")
    args = ap.parse_args()
    if not args.glb:
        ap.error("no model: pass --glb or set SC_CONSOLE_GLB")
    if not args.project:
        ap.error("no Unity project: pass --project or set SC_UNITY_PROJECT")
    if not os.path.isfile(args.glb):
        sys.exit("no model at " + args.glb)
    if not os.path.isfile(args.unity):
        sys.exit("no Unity at " + args.unity)
    if not os.path.isdir(args.project):
        sys.exit("no Unity project at " + args.project)

    say("convert")
    dst = os.path.join(args.project, *ASSET_SUB.split("/"))
    os.makedirs(dst, exist_ok=True)
    want_min, want_size = convert(args.glb, dst)
    js, binc = read_glb(args.glb)
    want_tris = len(accessor(js, binc, js["meshes"][0]["primitives"][0]["indices"])) // 3
    copy_script(args.project)
    say("tags")
    ensure_tags(args.project)
    say("build")
    out = run_unity(args.unity, args.project)
    say("check")
    ok = check_bundle(out, want_min, want_size, want_tris)
    if not ok:
        sys.exit("the bundle has problems (above): it was not copied")
    say("pictures")
    for made in pictures(args.project, args.pictures or os.path.dirname(os.path.abspath(args.glb))):
        say("  wrote " + made)
    if args.no_copy:
        say("built %s (%d bytes); --no-copy, so Resources/ is untouched" % (out, os.path.getsize(out)))
        return
    os.makedirs(os.path.dirname(DEPLOYED), exist_ok=True)
    shutil.copyfile(out, DEPLOYED)
    say("copied -> %s (%d bytes)" % (DEPLOYED, os.path.getsize(DEPLOYED)))


if __name__ == "__main__":     # importable: the round LG1 harness reads the bundle back with check_bundle
    main()
