"""Build Resources/SCPunchingBag.unity3d, the asset bundle holding the Gym's punching bag block's model (round PB1).

    python -I Tools/build_punchingbag_bundle.py --glb <SCPunchingBag.glb> [--pictures <folder>] [--no-copy]
                                                [--unity <Unity.exe>] [--project <Unity project>]

Each path can come from an environment variable instead (no machine-specific defaults; this repo is public):
    --glb       SC_PUNCHINGBAG_GLB       one or the other is required: the bag's model, a binary glTF kept outside the repo
    --project   SC_UNITY_PROJECT         one or the other is required
    --pictures  SC_PUNCHINGBAG_PICTURES  default: the folder the .glb is in
    --unity     SC_UNITY_EXE             default: Unity 2022.3.62f2 in Unity Hub's usual place under Program Files

The pipeline is the video game console's (Tools/build_console_bundle.py, round LG1; its glTF reader, tag list, mesh checks
and icon cut-out are imported from it), for a model two blocks tall:
 1. Reads the .glb (one mesh, one primitive: positions, normals, one UV set; one material with a base color map, a
    normal map and a metallic-roughness map) and writes Assets/SurvivorCommunity/PunchingBag/PunchingBag.obj into the
    project - scaled by SCALE (the source is 1 m tall: 1.88 m, inside the block's 1 x 1 x 2 cells), centered on x and z,
    standing on y = 0, every triangle kept, turned half round as the console is (Unity's OBJ importer maps (x, y, z) to
    (x, y, -z); with the turn the source's front, +Z, stays +Z and its x becomes -x: the post ends up on +X, the bag on -X).
    The maps go in as PNGs at MAP_SIZE (the source's are 2048; the console's are 1024): PunchingBag_d.png (base color),
    PunchingBag_n.png (normal, renormalized after the resize) and PunchingBag_ms.png, the metallic-roughness map repacked
    for Unity's Standard shader (R metallic from glTF's blue, A smoothness = 1 - glTF's green roughness).
    DOUBLE-SIDED: the source's material is doubleSided, and Blender draws both sides of every face, but Standard culls back
    faces. The parts that need it are the open shells - every connected part with a free edge: the straps and tabs round
    the bag's top, the tape's end, the bolt plates and base plates, the braces' and tubes' open ends, the bolt heads, some
    chain links (36 parts, 1155 of the 2501 triangles). Those parts alone get a second copy of their faces, wound the other
    way with their normals turned round; the bag's body and the other closed parts are left single-sided.
 2. Copies art/punchingbag/BuildScPunchingBag.cs from this repo into the project's Assets/Editor.
 3. Makes sure the project's tag list starts as the game's does (T_Block is 20004; see build_landclaim_bundle.py).
 4. Runs Unity in batch mode (BuildScPunchingBag.Build) and reads its log.
 5. Checks the built bundle with UnityPy: the prefab is in it; the root is T_Block on layer 16 with a LODGroup and no
    collider; the Collision child is T_Block on layer 16 with one BoxCollider round the model and "Assembly-CSharp,
    RootTransformRefParent"; the mesh has every triangle (the source's plus the flipped copies), its bounds are the scaled
    model's, inside its 1 x 1 x 2 cells, and its winding agrees with its normals; the bag hangs on -X; the textures decode
    at MAP_SIZE with mip chains; the Standard shader is compiled for more than Direct3D. It also reads the block's TrainAim
    in this tree's Config/blocks.xml (the point a trainee faces: the bag's middle) and checks it against the bag in the mesh.
 6. Writes the build's pictures into --pictures: preview_front34.png, preview_front.png, preview_side.png,
    preview_back34.png, preview_top.png, preview_straps_back.png and icon_candidate_160.png (the block ships with the
    user's concept icon; this one is a candidate, not used).
 7. Copies the bundle to Resources/SCPunchingBag.unity3d, unless --no-copy.
The project's ProjectSettings.asset is put back as it was afterwards (the build changes the graphics API list while it
runs). The model is the user's own (made for this mod), so the bundle is committed; the .glb is not.
"""
import argparse
import io
import os
import re
import shutil
import subprocess
import sys

TOOLS = os.path.dirname(os.path.abspath(__file__))
if TOOLS not in sys.path:
    sys.path.insert(0, TOOLS)          # python -I leaves the script's own folder off sys.path
import build_console_bundle as shared  # noqa: E402  (the console's glTF reader, tag list, mesh checks and icon cut-out)

REPO = os.path.dirname(TOOLS)
UNITY = shared.UNITY
PROJECT = os.environ.get("SC_UNITY_PROJECT")
GLB = os.environ.get("SC_PUNCHINGBAG_GLB")
PICTURES = os.environ.get("SC_PUNCHINGBAG_PICTURES")
BUNDLE = "scpunchingbag"
BUILT = "BuiltScPunchingBag"
PREFAB = "SC_PunchingBag"
DEPLOYED = os.path.join(REPO, "Resources", "SCPunchingBag.unity3d")
ASSET_SUB = "Assets/SurvivorCommunity/PunchingBag"
SOURCE = "PunchingBag"
SCRIPT = "BuildScPunchingBag"
LOG_TAG = "[ScPunchingBag]"
BLOCK = "scPunchingBag"

# The source is normalized to 1 m tall (0.515 x 1.0 x 0.392 m); at 1.88 it is 0.969 x 1.88 x 0.737 m: a man-high stand, the
# bag from 0.31 to 1.47 m, inside the block's 1 x 1 x 2 cells with 1.5 cm to spare on each side.
SCALE = 1.88
MAP_SIZE = 1024
# Between these heights (m, built) only the bag has vertices: the post and the arm are long boxes with vertices at their ends.
BAG_BAND = (0.45, 1.25)
T_BLOCK = shared.T_BLOCK
BLOCK_LAYER = shared.BLOCK_LAYER
say = shared.say
write_if_changed = shared.write_if_changed


# ---- 1. the conversion --------------------------------------------------------------------------------------------

def open_parts(pos, tris):
    """The triangles of the source's open shells: each connected part (vertices welded by position) with a free edge, an edge
    only one of its triangles has. Returns (a bool per triangle, the number of such parts, the number of parts)."""
    import numpy as np
    keys = {}
    weld = np.empty(len(pos), np.int64)
    for i, p in enumerate(np.round(pos, 6)):
        weld[i] = keys.setdefault((p[0], p[1], p[2]), len(keys))
    w = weld[tris]
    parent = list(range(len(keys)))

    def find(a):
        while parent[a] != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a

    for a, b, c in w:
        for x, y in ((a, b), (b, c)):
            rx, ry = find(x), find(y)
            if rx != ry:
                parent[rx] = ry
    part = np.array([find(t[0]) for t in w])
    edges = {}
    for t, (a, b, c) in enumerate(w):
        for e in ((a, b), (b, c), (c, a)):
            k = (e[0], e[1]) if e[0] < e[1] else (e[1], e[0])
            edges[k] = edges.get(k, 0) + 1
    free = set()
    for t, (a, b, c) in enumerate(w):
        for e in ((a, b), (b, c), (c, a)):
            k = (e[0], e[1]) if e[0] < e[1] else (e[1], e[0])
            if edges[k] == 1:
                free.add(part[t])
                break
    return np.array([p in free for p in part]), len(free), len(set(part.tolist()))


def resized(img, size):
    from PIL import Image
    if img.width == size and img.height == size:
        return img
    return img.resize((size, size), Image.LANCZOS)


def resized_normal(img, size):
    """A tangent-space normal map at size: resampled as vectors and made unit length again (a plain resize shortens them)."""
    import numpy as np
    from PIL import Image
    if img.width == size and img.height == size:
        return img
    chans = []
    for c in img.split():
        f = Image.fromarray(np.asarray(c, dtype=np.float32) / 127.5 - 1.0, "F")
        chans.append(np.asarray(f.resize((size, size), Image.LANCZOS), dtype=np.float32))
    v = np.dstack(chans)
    v[..., 2] = np.maximum(v[..., 2], 0.0)
    v /= np.maximum(np.linalg.norm(v, axis=2, keepdims=True), 1e-6)
    return Image.fromarray(np.clip((v + 1.0) * 127.5 + 0.5, 0, 255).astype(np.uint8), "RGB")


def convert(glb, dst_dir):
    """The .glb as PunchingBag.obj and its three maps in dst_dir. Returns what the checks need: the bounds Unity should see
    (min, size: the source's, scaled and centered - the half turn and the importer's flip give glTF's -x, y, z), the
    triangle count Unity should see and how many of them are flipped copies."""
    import numpy as np
    from PIL import Image
    js, binc = shared.read_glb(glb)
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
    pos = shared.accessor(js, binc, attrs["POSITION"]).astype(np.float64)
    nrm = shared.accessor(js, binc, attrs["NORMAL"]).astype(np.float64)
    uv = shared.accessor(js, binc, attrs["TEXCOORD_0"]).astype(np.float64)
    idx = shared.accessor(js, binc, prim["indices"]).reshape(-1).astype(np.int64)
    if len(idx) % 3:
        sys.exit("the index count is not a multiple of 3")
    tris = idx.reshape(-1, 3)

    # the double-sided parts: found on the source's own vertices, before anything moves
    open_tri, n_open, n_parts = open_parts(pos, tris)
    say("  %d parts, %d of them open shells (a free edge): %d of %d triangles get a flipped copy"
        % (n_parts, n_open, int(open_tri.sum()), len(tris)))

    lo, hi = pos.min(0), pos.max(0)
    center = np.array([(lo[0] + hi[0]) / 2.0, lo[1], (lo[2] + hi[2]) / 2.0])
    pos = (pos - center) * SCALE
    nrm = nrm / np.maximum(np.linalg.norm(nrm, axis=1, keepdims=True), 1e-12)
    lo, hi = pos.min(0), pos.max(0)
    # the half turn (see the top): Unity's importer then flips z back, so the front (+Z in the source) is +Z in Unity
    turn = np.array([-1.0, 1.0, -1.0])
    pos = pos * turn
    nrm = nrm * turn

    # the flipped copies: their own vertices (the same places and UVs, the normals turned round), each triangle wound the
    # other way
    dup_v = np.unique(tris[open_tri])
    remap = {int(v): len(pos) + k for k, v in enumerate(dup_v)}
    all_pos = np.vstack([pos, pos[dup_v]])
    all_nrm = np.vstack([nrm, -nrm[dup_v]])
    all_uv = np.vstack([uv, uv[dup_v]])
    flipped = np.array([[remap[int(a)], remap[int(c)], remap[int(b)]] for a, b, c in tris[open_tri]], dtype=np.int64)
    all_tris = np.vstack([tris, flipped]) if len(flipped) else tris

    out = io.StringIO()
    out.write("# SC_PunchingBag (round PB1): written by Tools/build_punchingbag_bundle.py from the source .glb, scaled %g,\n"
              "# centered on x and z, standing on y = 0; the front on +Z; the open shells' faces doubled, flipped.\n" % SCALE)
    out.write("o PunchingBag\n")
    for p in all_pos:
        out.write("v %.6f %.6f %.6f\n" % (p[0], p[1], p[2]))
    for t in all_uv:
        out.write("vt %.6f %.6f\n" % (t[0], 1.0 - t[1]))
    for n in all_nrm:
        out.write("vn %.6f %.6f %.6f\n" % (n[0], n[1], n[2]))
    for a, b, c in all_tris + 1:
        out.write("f %d/%d/%d %d/%d/%d %d/%d/%d\n" % (a, a, a, b, b, b, c, c, c))
    write_if_changed(os.path.join(dst_dir, SOURCE + ".obj"), out.getvalue().encode("ascii"))
    say("  model: %d vertices, %d triangles (%d of them flipped copies), %.4f x %.4f x %.4f m at %g"
        % (len(all_pos), len(all_tris), len(flipped), hi[0] - lo[0], hi[1] - lo[1], hi[2] - lo[2], SCALE))

    mats = js.get("materials", [])
    if len(mats) != 1:
        sys.exit("expected one material")
    pbr = mats[0].get("pbrMetallicRoughness", {})
    for factor in ("baseColorFactor", "metallicFactor", "roughnessFactor"):
        if factor in pbr:
            say("  note: the material sets %s %s (not baked into the maps)" % (factor, pbr[factor]))
    if "occlusionTexture" in mats[0] or "emissiveTexture" in mats[0]:
        say("  note: the material's occlusion / emissive maps are not used")
    base = shared.image(js, binc, pbr["baseColorTexture"]["index"]).convert("RGB")
    normal = shared.image(js, binc, mats[0]["normalTexture"]["index"]).convert("RGB")
    mr_img = shared.image(js, binc, pbr["metallicRoughnessTexture"]["index"]).convert("RGB")
    say("  source maps: base color %dx%d, normal %dx%d, metallic-roughness %dx%d; written at %d"
        % (base.width, base.height, normal.width, normal.height, mr_img.width, mr_img.height, MAP_SIZE))
    mr = np.asarray(resized(mr_img, MAP_SIZE), dtype=np.uint8)
    ms = np.zeros(mr.shape[:2] + (4,), dtype=np.uint8)
    ms[..., 0] = mr[..., 2]                      # glTF blue: metallic -> Standard's red
    ms[..., 3] = 255 - mr[..., 1]                # glTF green: roughness -> Standard's alpha: smoothness
    for name, img in (("_d", resized(base, MAP_SIZE)), ("_n", resized_normal(normal, MAP_SIZE)),
                      ("_ms", Image.fromarray(ms, "RGBA"))):
        buf = io.BytesIO()
        img.save(buf, "PNG")
        write_if_changed(os.path.join(dst_dir, SOURCE + name + ".png"), buf.getvalue())
        say("  map %s%s.png %dx%d" % (SOURCE, name, img.width, img.height))
    # Unity sees glTF's (-x, y, z): the turn's (-x, y, -z), then the importer's z flip
    want_min = [-hi[0], lo[1], lo[2]]
    return want_min, hi - lo, len(all_tris), len(flipped)


def copy_script(project):
    script = os.path.join(REPO, "art", "punchingbag", SCRIPT + ".cs")
    if not os.path.isfile(script):
        sys.exit("missing " + script)
    editor = os.path.join(project, "Assets", "Editor")
    os.makedirs(editor, exist_ok=True)
    write_if_changed(os.path.join(editor, SCRIPT + ".cs"), open(script, "rb").read())
    have = []
    for where, _dirs, files in os.walk(os.path.join(project, "Assets")):
        if "RootTransformRefParent.cs" in files:
            have.append(where)
    if not have:
        sys.exit("no RootTransformRefParent stand-in in the project: run Tools/build_landclaim_bundle.py once, which "
                 "writes it, or add the two stub classes it describes")


# ---- 4. Unity ---------------------------------------------------------------------------------------------------

def run_unity(unity, project):
    log = os.path.join(project, "build_scpunchingbag.log")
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
                                SCRIPT + ".Build", "-buildTarget", "Win64", "-logFile", log])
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

def mesh_vertices(mesh_obj):
    import numpy as np
    from UnityPy.helpers.MeshHelper import MeshHandler
    h = MeshHandler(mesh_obj.read())
    h.process()
    return np.asarray(h.m_Vertices, dtype=np.float64).reshape(-1, 3)


def bag_middle(verts):
    """The bag's middle (x, z) and its height (low, high) from a built mesh's vertices: those between BAG_BAND's heights are
    the bag's alone. None when there are none."""
    band = verts[(verts[:, 1] >= BAG_BAND[0]) & (verts[:, 1] <= BAG_BAND[1])]
    if not len(band):
        return None
    lo, hi = band.min(0), band.max(0)
    return (lo[0] + hi[0]) / 2.0, (lo[2] + hi[2]) / 2.0, band


def train_aim(blocks_xml):
    """The block's TrainAim in a blocks.xml (x, y, z), or None."""
    if not os.path.isfile(blocks_xml):
        return None
    text = open(blocks_xml, encoding="utf-8").read()
    m = re.search(r'<block name="%s">(.*?)</block>' % BLOCK, text, re.S)
    if not m:
        return None
    a = re.search(r'<property name="TrainAim" value="([^"]*)"', m.group(1))
    if not a:
        return None
    try:
        return [float(v) for v in a.group(1).split(",")]
    except ValueError:
        return None


def check_bundle(path, want_min, want_size, want_tris, blocks_xml=None):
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

    shaders, bag = [], None
    for obj in env.objects:
        if obj.type.name == "BoxCollider":
            b = obj.read()
            say("  box collider center (%.3f, %.3f, %.3f) size (%.3f, %.3f, %.3f)"
                % (b.m_Center.x, b.m_Center.y, b.m_Center.z, b.m_Size.x, b.m_Size.y, b.m_Size.z))
            if abs(b.m_Size.x - want_size[0]) > 0.01 or abs(b.m_Size.y - want_size[1]) > 0.01 or abs(b.m_Size.z - want_size[2]) > 0.01:
                problems.append("the box collider does not fit the model")
            if abs(b.m_Center.y - want_size[1] / 2.0) > 0.01 or abs(b.m_Center.x) > 0.01 or abs(b.m_Center.z) > 0.01:
                problems.append("the box collider is not round the model standing on y = 0")
        elif obj.type.name == "Texture2D":
            tex = obj.read()
            img = tex.image
            say("  texture %s %dx%d %s, %d mip level(s)" % (tex.m_Name, tex.m_Width, tex.m_Height,
                                                            getattr(tex.m_TextureFormat, "name", tex.m_TextureFormat),
                                                            tex.m_MipCount))
            if tex.m_Width != MAP_SIZE or tex.m_Height != MAP_SIZE or img is None or tex.m_MipCount < 8:
                problems.append("texture %s is not %d square with a mip chain" % (tex.m_Name, MAP_SIZE))
        elif obj.type.name == "Mesh":
            tree = obj.read_typetree()
            mesh = obj.read()
            aabb = mesh.m_LocalAABB
            mn = [aabb.m_Center.x - aabb.m_Extent.x, aabb.m_Center.y - aabb.m_Extent.y, aabb.m_Center.z - aabb.m_Extent.z]
            size = [2 * aabb.m_Extent.x, 2 * aabb.m_Extent.y, 2 * aabb.m_Extent.z]
            tris = shared.triangle_count(obj)
            agree = shared.winding_agrees(obj)
            say("  mesh %s: %d vertices, %d triangles, bounds min (%.4f, %.4f, %.4f) size (%.4f, %.4f, %.4f), winding agrees "
                "with normals %.0f%%" % (tree["m_Name"], tree["m_VertexData"]["m_VertexCount"], tris, mn[0], mn[1], mn[2],
                                          size[0], size[1], size[2], 100.0 * agree))
            if tris != want_tris:
                problems.append("mesh %s has %d triangles, the source and its flipped copies %d" % (tree["m_Name"], tris, want_tris))
            if any(abs(size[i] - want_size[i]) > 0.005 for i in range(3)) or any(abs(mn[i] - want_min[i]) > 0.005 for i in range(3)):
                problems.append("mesh %s is not the scaled model standing on y = 0 centered on x and z" % tree["m_Name"])
            if mn[0] < -0.5 or mn[2] < -0.5 or mn[0] + size[0] > 0.5 or mn[2] + size[2] > 0.5 or mn[1] < -0.001 or mn[1] + size[1] > 2.0:
                problems.append("mesh %s leaves its 1 x 1 x 2 cells" % tree["m_Name"])
            if agree < 0.9:
                problems.append("mesh %s is inside-out: its winding agrees with its normals only %.0f%% of the time"
                                % (tree["m_Name"], 100.0 * agree))
            got = bag_middle(mesh_vertices(obj))
            if got is None:
                problems.append("mesh %s has no vertices between %g and %g m (the bag)" % (tree["m_Name"], BAG_BAND[0], BAG_BAND[1]))
            else:
                bx, bz, band = got
                say("  the bag: %d vertices between %g and %g m, x %.3f to %.3f, its middle (%.3f, %.3f)"
                    % (len(band), BAG_BAND[0], BAG_BAND[1], band[:, 0].min(), band[:, 0].max(), bx, bz))
                if band[:, 0].max() >= 0:
                    problems.append("the bag is not on -X: the model is mirrored or turned")
                bag = (bx, bz)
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
    if blocks_xml and bag is not None:
        aim = train_aim(blocks_xml)
        if aim is None or len(aim) != 3:
            problems.append("no TrainAim x,y,z on %s in %s" % (BLOCK, blocks_xml))
        else:
            say("  %s's TrainAim (%g, %g, %g); the bag's middle (%.3f, %.3f)" % (BLOCK, aim[0], aim[1], aim[2], bag[0], bag[1]))
            if abs(aim[0] - bag[0]) > 0.03 or abs(aim[2] - bag[1]) > 0.03 or not (BAG_BAND[0] <= aim[1] <= BAG_BAND[1]):
                problems.append("%s's TrainAim is not the bag's middle (within 3 cm, at a height on the bag)" % BLOCK)
    for p in problems:
        say("  PROBLEM: " + p)
    return not problems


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
        (shared.icon(img) if stem == "icon" else img).save(out)
        made.append(out)
    if not made:
        say("  WARN: no pictures came back from the build (look for 'WARN: no preview pictures' in the Unity log)")
    return made


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--glb", default=GLB, help="the punching bag's model (not in this repo); default: SC_PUNCHINGBAG_GLB")
    ap.add_argument("--pictures", default=PICTURES, help="where the previews and the icon candidate go; default: the .glb's folder")
    ap.add_argument("--no-copy", action="store_true", help="build and check, but leave Resources/ alone")
    ap.add_argument("--unity", default=UNITY, help="Unity.exe; default: SC_UNITY_EXE, else 2022.3.62f2 under Program Files")
    ap.add_argument("--project", default=PROJECT, help="the shared Unity project; default: SC_UNITY_PROJECT")
    args = ap.parse_args()
    if not args.glb:
        ap.error("no model: pass --glb or set SC_PUNCHINGBAG_GLB")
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
    want_min, want_size, want_tris, _flipped = convert(args.glb, dst)
    copy_script(args.project)
    say("tags")
    shared.ensure_tags(args.project)
    say("build")
    out = run_unity(args.unity, args.project)
    say("check")
    ok = check_bundle(out, want_min, want_size, want_tris, os.path.join(REPO, "Config", "blocks.xml"))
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


if __name__ == "__main__":     # importable: the round PB1 harness reads the bundle back with check_bundle
    main()
