"""Build Resources/SCCompostBin.unity3d, the asset bundle holding the Compost Bin block's model (round FB3).

    python -I Tools/build_compostbin_bundle.py --glb <CompostBin.glb> [--pictures <folder>] [--no-copy]
                                               [--unity <Unity.exe>] [--project <Unity project>]

Each path can come from an environment variable instead (no machine-specific defaults; this repo is public):
    --glb       SC_COMPOSTBIN_GLB       one or the other is required: the bin's model, a binary glTF kept outside the repo
    --project   SC_UNITY_PROJECT        one or the other is required
    --pictures  SC_COMPOSTBIN_PICTURES  default: the folder the .glb is in
    --unity     SC_UNITY_EXE            default: Unity 2022.3.62f2 in Unity Hub's usual place under Program Files

The pipeline is the video game console's (Tools/build_console_bundle.py, round LG1; its glTF reader, tag list, mesh checks
and icon cut-out are imported from it, and its own output is not changed by this tool), for a model two blocks tall whose
front faces the source's +X:
 1. Reads the .glb (one mesh, one primitive: positions, normals, one UV set; one material with a base color map, a normal
    map and a metallic-roughness map) and writes Assets/SurvivorCommunity/CompostBin/CompostBin.obj into the project -
    scaled by SCALE, centered on x and z, standing on y = 0, every triangle kept - with the maps as PNGs at MAP_SIZE:
    CompostBin_d.png (base color), CompostBin_n.png (normal, made unit length again after the resize) and CompostBin_ms.png,
    the metallic-roughness map repacked for Unity's Standard shader (R metallic from glTF's blue, A smoothness = 1 - glTF's
    green roughness). The map is an ORM map; its red, occlusion, is all but white in this source and is not used.
    THE TURN: the source's front - the panel with the door outline and the air holes, and the lid's free edge, propped
    open on a stick - faces its +X; the wheels and the lid's hinge are at -X (the editor script and the checks below test
    both). A quarter turn ((x, z) to (-z, x), a rotation) brings the front to +Z, then the console's half turn ((x, z) to
    (-x, -z)) undoes the importer's flip: Unity's OBJ importer (bakeAxisConversion) maps (x, y, z) to (x, y, -z). So the
    OBJ holds (z, y, -x) of the source and Unity sees (z, y, x): the front on +Z, the source's side-to-side z on Unity's
    x - one axis swap, the right-handed glTF made left-handed, not a mirror. glTF's UV origin is the top left, OBJ's the
    bottom left, so v becomes 1 - v.
 2. Copies art/compostbin/BuildScCompostBin.cs from this repo into the project's Assets/Editor.
 3. Makes sure the project's tag list starts as the game's does (T_Block is 20004; see build_landclaim_bundle.py).
 4. Runs Unity in batch mode (BuildScCompostBin.Build) and reads its log.
 5. Checks the built bundle with UnityPy (check_bundle): the prefab is in it; the root is T_Block on layer 16 with a
    LODGroup and no collider; the Collision child is T_Block on layer 16 with one BoxCollider round the model and
    "Assembly-CSharp, RootTransformRefParent"; the Model child is untagged on layer 0; the mesh has every triangle, its
    bounds are the scaled model's, inside the block's 1 x 2 x 1 cells, its front on +Z (the lid's propped edge, the
    highest point, at +Z; the wheels at -Z) and its winding agrees with its normals; the textures are at most 1024 and
    decode with mip chains; the Standard shader is compiled for more than Direct3D. It also reads the block in this tree's
    Config/blocks.xml: its Model names this bundle and prefab, ModelOffset 0,0,0, MultiBlockDim 1,2,1, no TintColor.
 6. Writes the build's pictures into --pictures: preview_front34.png, preview_front.png, preview_side.png,
    preview_back34.png, preview_top.png (each with the bottom cell's 1 x 1 m floor and a 1.8 m post a block to the bin's
    left, for the scale), preview_inside.png (into the open lid from a player's eye height) and icon_candidate_160.png (a
    candidate only: the block's icon is UIAtlases/ItemIconAtlas/scCompostBin.png, made from a picture the user picked).
 7. Copies the bundle to Resources/SCCompostBin.unity3d, unless --no-copy.
The project's ProjectSettings.asset is put back as it was afterwards (the build changes the graphics API list while it
runs). The model is the user's own (generated and decimated for this mod), so the bundle is committed; the .glb is not.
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
GLB = os.environ.get("SC_COMPOSTBIN_GLB")
PICTURES = os.environ.get("SC_COMPOSTBIN_PICTURES")
BUNDLE = "sccompostbin"
BUILT = "BuiltScCompostBin"
PREFAB = "SC_CompostBin"
DEPLOYED = os.path.join(REPO, "Resources", "SCCompostBin.unity3d")
ASSET_SUB = "Assets/SurvivorCommunity/CompostBin"
SOURCE = "CompostBin"
SCRIPT = "BuildScCompostBin"
LOG_TAG = "[ScCompostBin]"
BLOCK = "scCompostBin"
MODEL_VALUE = "#@modfolder:Resources/SCCompostBin.unity3d?" + PREFAB

# The source is 0.681 m front to back (with the lid's lip and the hinge), 1.0 m tall with its lid propped open and 0.576 m
# side to side; its rim is about 0.8 m up, so with the lid shut it would be about 0.82. A real 96-gallon cart is about 1.1
# m to the top of its shut lid: at 1.35 this one is too (1.35 m with the lid open, the rim at about 1.07), 0.92 m front to
# back and 0.78 m side to side - inside one cell's footprint, two cells tall (MultiBlockDim 1,2,1, as vanilla's rolling
# bin). Vanilla's rolling trash bin (binTrashRollingPrerfab, 3.4) is 0.75 x 1.50 x 0.86 m; scaled to its height (1.83) this
# one would be 1.24 m deep, past its cell.
SCALE = 1.35
CELLS = (1, 2, 1)
# The maps' size in the bundle (pixels): the source's are 2048; the console's and Standard's 1024 are plenty for a bin.
MAP_SIZE = 1024
# The front check (m, built): the wheels are the vertices below WHEEL_TOP and out at the sides past WHEEL_SIDE.
WHEEL_TOP = 0.30
WHEEL_SIDE = 0.32
T_BLOCK = shared.T_BLOCK
BLOCK_LAYER = shared.BLOCK_LAYER
say = shared.say
write_if_changed = shared.write_if_changed


# ---- 1. the conversion --------------------------------------------------------------------------------------------

def resized(img, size):
    from PIL import Image
    if img.width == size and img.height == size:
        return img
    return img.resize((size, size), Image.LANCZOS)


def resized_normal(img, size):
    """A tangent-space normal map at size: resampled as vectors and made unit length again (a plain resize shortens them;
    build_punchingbag_bundle.py's)."""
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


def free_edges(pos, tris):
    """How many edges only one triangle has, with the vertices welded by position (to 0.01 mm): an open shell's border,
    where a wall seen from behind would be see-through. A count to report, not a failure."""
    import numpy as np
    key = np.round(pos / 1e-5).astype(np.int64)
    _, weld = np.unique(key, axis=0, return_inverse=True)
    weld = weld.reshape(-1)
    t = weld[tris]
    edges = np.concatenate([t[:, [0, 1]], t[:, [1, 2]], t[:, [2, 0]]])
    edges = edges[edges[:, 0] != edges[:, 1]]
    edges.sort(axis=1)
    _, counts = np.unique(edges, axis=0, return_counts=True)
    return int((counts == 1).sum()), int(len(counts))


def convert(glb, dst_dir):
    """The .glb as CompostBin.obj and its three maps in dst_dir. Returns what the checks want: the bounds Unity should see
    (min, size: the source's, scaled, centered and turned), the triangle count, and the source's facing facts."""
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

    lo, hi = pos.min(0), pos.max(0)
    # the source's facing, before anything moves: the wheels (low, out at the sides) at -X, the highest point at +X
    h = pos[:, 1] - lo[1]
    side = (hi[2] - lo[2]) / 2.0
    wheel = pos[(h < 0.25 * (hi[1] - lo[1])) & (np.abs(pos[:, 2] - (lo[2] + hi[2]) / 2.0) > 0.8 * side)]
    top = pos[pos[:, 1].argmax()]
    say("  source: %.4f x %.4f x %.4f m; %d wheel vertices, their middle at x %+.3f; the highest point at x %+.3f"
        % (hi[0] - lo[0], hi[1] - lo[1], hi[2] - lo[2], len(wheel), wheel[:, 0].mean() if len(wheel) else 0.0, top[0]))
    if not len(wheel) or wheel[:, 0].mean() >= 0.0 or top[0] <= 0.0:
        sys.exit("the source's front is not on +X (the wheels and the hinge on -X): this converter's turn would be wrong")

    center = np.array([(lo[0] + hi[0]) / 2.0, lo[1], (lo[2] + hi[2]) / 2.0])
    pos = (pos - center) * SCALE
    nrm = nrm / np.maximum(np.linalg.norm(nrm, axis=1, keepdims=True), 1e-12)
    open_edges, all_edges = free_edges(pos, tris)
    say("  open edges (one triangle only, welded by position): %d of %d" % (open_edges, all_edges))

    def turned(v):
        # the quarter turn and the half turn (see the top): the OBJ holds (z, y, -x); Unity's importer then flips z
        return np.stack([v[:, 2], v[:, 1], -v[:, 0]], axis=1)

    obj_pos = turned(pos)
    obj_nrm = turned(nrm)
    unity = obj_pos * np.array([1.0, 1.0, -1.0])
    ulo, uhi = unity.min(0), unity.max(0)

    out = io.StringIO()
    out.write("# SC_CompostBin (round FB3): written by Tools/build_compostbin_bundle.py from the source .glb, scaled %g,\n"
              "# centered on x and z, standing on y = 0; the front (the panel with the air holes) on +Z in Unity.\n" % SCALE)
    out.write("o CompostBin\n")
    for p in obj_pos:
        out.write("v %.6f %.6f %.6f\n" % (p[0], p[1], p[2]))
    for t in uv:
        out.write("vt %.6f %.6f\n" % (t[0], 1.0 - t[1]))
    for n in obj_nrm:
        out.write("vn %.6f %.6f %.6f\n" % (n[0], n[1], n[2]))
    for a, b, c in tris + 1:
        out.write("f %d/%d/%d %d/%d/%d %d/%d/%d\n" % (a, a, a, b, b, b, c, c, c))
    write_if_changed(os.path.join(dst_dir, SOURCE + ".obj"), out.getvalue().encode("ascii"))
    say("  model: %d vertices, %d triangles; in Unity %.4f x %.4f x %.4f m at %g"
        % (len(pos), len(tris), uhi[0] - ulo[0], uhi[1] - ulo[1], uhi[2] - ulo[2], SCALE))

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
    base = shared.image(js, binc, pbr["baseColorTexture"]["index"]).convert("RGB")
    normal = shared.image(js, binc, mats[0]["normalTexture"]["index"]).convert("RGB")
    orm = shared.image(js, binc, pbr["metallicRoughnessTexture"]["index"]).convert("RGB")
    say("  source maps: base color %dx%d, normal %dx%d, metallic-roughness %dx%d; written at %d"
        % (base.width, base.height, normal.width, normal.height, orm.width, orm.height, MAP_SIZE))
    mr = np.asarray(resized(orm, MAP_SIZE), dtype=np.uint8)
    ms = np.zeros(mr.shape[:2] + (4,), dtype=np.uint8)
    ms[..., 0] = mr[..., 2]                      # glTF blue: metallic -> Standard's red
    ms[..., 3] = 255 - mr[..., 1]                # glTF green: roughness -> Standard's alpha: smoothness
    say("  mask: metallic mean %.1f, smoothness mean %.1f (of 255)" % (ms[..., 0].mean(), ms[..., 3].mean()))
    for name, img in (("_d", resized(base, MAP_SIZE)), ("_n", resized_normal(normal, MAP_SIZE)),
                      ("_ms", Image.fromarray(ms, "RGBA"))):
        buf = io.BytesIO()
        img.save(buf, "PNG")
        write_if_changed(os.path.join(dst_dir, SOURCE + name + ".png"), buf.getvalue())
        say("  map %s%s.png %dx%d" % (SOURCE, name, img.width, img.height))
    return {"want_min": ulo, "want_size": uhi - ulo, "want_tris": len(tris), "open_edges": open_edges}


def copy_script(project):
    script = os.path.join(REPO, "art", "compostbin", SCRIPT + ".cs")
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
    log = os.path.join(project, "build_sccompostbin.log")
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

def block_properties(blocks_xml):
    """The block's own properties in a blocks.xml as {name: value} (top level only), or None (no file, no block)."""
    if not blocks_xml or not os.path.isfile(blocks_xml):
        return None
    text = open(blocks_xml, encoding="utf-8").read()
    m = re.search(r'<block name="%s">(.*?)</block>' % BLOCK, text, re.S)
    if not m:
        return None
    body = re.sub(r'<property class="[^"]*">.*?</property>', "", m.group(1), flags=re.S)   # its classes hold flat lists
    return dict(re.findall(r'<property name="([^"]+)" value="([^"]*)"', body))


def mesh_vertices(mesh_obj):
    import numpy as np
    from UnityPy.helpers.MeshHelper import MeshHandler
    h = MeshHandler(mesh_obj.read())
    h.process()
    return np.asarray(h.m_Vertices, dtype=np.float64).reshape(-1, 3)


def check_bundle(path, want_min, want_size, want_tris, blocks_xml=None):
    import numpy as np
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

    shaders, facts = [], {}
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
            tris = shared.triangle_count(obj)
            agree = shared.winding_agrees(obj)
            verts = mesh_vertices(obj)
            nverts = tree["m_VertexData"]["m_VertexCount"]
            say("  mesh %s: %d vertices, %d triangles, index format %s, bounds min (%.4f, %.4f, %.4f) size (%.4f, %.4f, "
                "%.4f), winding agrees with normals %.1f%%" % (tree["m_Name"], nverts, tris, tree.get("m_IndexFormat"),
                                                                mn[0], mn[1], mn[2], size[0], size[1], size[2], 100.0 * agree))
            facts.update(tris=tris, verts=nverts, size=size, agree=agree)
            if tris != want_tris:
                problems.append("mesh %s has %d triangles, the source %d" % (tree["m_Name"], tris, want_tris))
            if any(abs(size[i] - want_size[i]) > 0.005 for i in range(3)) or any(abs(mn[i] - want_min[i]) > 0.005 for i in range(3)):
                problems.append("mesh %s is not the scaled model standing on y = 0 centered on x and z" % tree["m_Name"])
            if size[0] > CELLS[0] or size[1] > CELLS[1] or size[2] > CELLS[2]:
                problems.append("mesh %s (%.3f x %.3f x %.3f m) does not fit the block's %d x %d x %d cells"
                                % ((tree["m_Name"],) + tuple(size) + CELLS))
            if agree < 0.9:
                problems.append("mesh %s is inside-out: its winding agrees with its normals only %.0f%% of the time"
                                % (tree["m_Name"], 100.0 * agree))
            # the front: the highest point (the lid's propped edge) on +Z, the wheels (low, out at the sides) on -Z
            top = verts[verts[:, 1].argmax()]
            wheel = verts[(verts[:, 1] < WHEEL_TOP) & (np.abs(verts[:, 0]) > WHEEL_SIDE)]
            wz = wheel[:, 2].mean() if len(wheel) else 0.0
            say("  front: the highest point at z %+.3f, %d wheel vertices with their middle at z %+.3f" % (top[2], len(wheel), wz))
            if top[2] <= 0.0 or not len(wheel) or wz >= 0.0:
                problems.append("mesh %s does not face +Z (the lid's edge at the front, the wheels at the back)" % tree["m_Name"])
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

    if blocks_xml:
        props = block_properties(blocks_xml)
        if props is None:
            problems.append("no block %s in %s" % (BLOCK, blocks_xml))
        else:
            say("  block %s: Model %s, Shape %s, ModelOffset %s, MultiBlockDim %s, TintColor %s"
                % (BLOCK, props.get("Model"), props.get("Shape"), props.get("ModelOffset"), props.get("MultiBlockDim"),
                   props.get("TintColor")))
            if props.get("Model") != MODEL_VALUE:
                problems.append("the block's Model is not %s" % MODEL_VALUE)
            if props.get("Shape") != "ModelEntity":
                problems.append("the block's Shape is not ModelEntity")
            if props.get("ModelOffset") != "0,0,0":
                problems.append("the block's ModelOffset is not 0,0,0 (the model stands on its origin)")
            if props.get("MultiBlockDim") != ",".join(str(c) for c in CELLS):
                problems.append("the block's MultiBlockDim is not %s" % ",".join(str(c) for c in CELLS))
            if "TintColor" in props:
                problems.append("the block has a TintColor (the game would set it as the material's _Color)")
    for p in problems:
        say("  PROBLEM: " + p)
    return not problems, facts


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
    ap.add_argument("--glb", default=GLB, help="the compost bin's model (not in this repo); default: SC_COMPOSTBIN_GLB")
    ap.add_argument("--pictures", default=PICTURES, help="where the previews and the icon candidate go; default: the .glb's folder")
    ap.add_argument("--no-copy", action="store_true", help="build and check, but leave Resources/ alone")
    ap.add_argument("--unity", default=UNITY, help="Unity.exe; default: SC_UNITY_EXE, else 2022.3.62f2 under Program Files")
    ap.add_argument("--project", default=PROJECT, help="the shared Unity project; default: SC_UNITY_PROJECT")
    args = ap.parse_args()
    if not args.glb:
        ap.error("no model: pass --glb or set SC_COMPOSTBIN_GLB")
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
    want = convert(args.glb, dst)
    copy_script(args.project)
    say("tags")
    shared.ensure_tags(args.project)
    say("build")
    out = run_unity(args.unity, args.project)
    say("check")
    ok, _facts = check_bundle(out, want["want_min"], want["want_size"], want["want_tris"],
                              os.path.join(REPO, "Config", "blocks.xml"))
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


if __name__ == "__main__":     # importable: a harness can read the bundle back with check_bundle
    main()
