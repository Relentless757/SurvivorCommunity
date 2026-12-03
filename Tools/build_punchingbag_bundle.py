"""Build Resources/SCPunchingBag.unity3d, the asset bundle holding the Gym's punching bag block's model (rounds PB1, PB2), and
its item icon, UIAtlases/ItemIconAtlas/scPunchingBag.png.

    python -I Tools/build_punchingbag_bundle.py --glb <SCPunchingBag.glb> [--pictures <folder>] [--no-copy]
                                                [--map-size <pixels>] [--unity <Unity.exe>] [--project <Unity project>]

Each path can come from an environment variable instead (no machine-specific defaults; this repo is public):
    --glb       SC_PUNCHINGBAG_GLB       one or the other is required: the bag's model, a binary glTF kept outside the repo
    --project   SC_UNITY_PROJECT         one or the other is required
    --pictures  SC_PUNCHINGBAG_PICTURES  default: the folder the .glb is in
    --unity     SC_UNITY_EXE             default: Unity 2022.3.62f2 in Unity Hub's usual place under Program Files
--map-size is the maps' size in pixels (default MAP_SIZE, 2048: the source's own, so nothing is resampled).

The pipeline is the video game console's (Tools/build_console_bundle.py, round LG1; its glTF reader, tag list, mesh checks
and icon cut-out are imported from it; its own output is not changed by this tool), for a model three blocks tall (round
PB2; it was two) whose hanging part sways (round PB1 part 2), in three materials (round PB2):
 1. Reads the .glb (one mesh, one primitive: positions, normals, one UV set; one material with a base color map, a
    normal map and a metallic-roughness map), scaled by SCALE (the source is 1 m tall: 1.88 m), centered on x and z,
    standing on y = 0, every triangle kept, turned half round as the console is (Unity's OBJ importer maps (x, y, z) to
    (x, y, -z); with the turn the source's front, +Z, stays +Z and its x becomes -x: the post ends up on +X, the bag on -X).
    THE SPLIT: the model is cut into its connected parts (vertices welded by position); a part lies in the hanging assembly
    when it is wholly on the bag's side (x < HANG_X), above the base (y > HANG_LOW) and below the hook (y < HANG_TOP) -
    the bag, its straps, the D-rings, the chain links and shackles, and the ring (23 parts). Everything else - the post,
    the boom arm and its braces, the hook, the plates, bolts, base and feet - is the stand. The pivot is the ring's top in
    its middle, where it hangs on the hook under the boom arm's end.
    THE MATERIALS (round PB2, classify): Fabric (the bag: its body and top cap; the tape is painted on it), Leather (the four
    straps) and Metal (the whole stand, the hook, the chains, shackles, D-rings and ring).
    THE LIFT (round PB2, lift): the post is lengthened - every stand vertex above CUT and the whole hanging assembly go up
    LIFT (0.47 m); only the post's long faces cross CUT, so only they stretch. The model is then 0.969 x 2.35 x 0.737 m,
    inside the block's 1 x 1 x 3 cells; the pivot goes up LIFT with the swing.
    Four models are written into the project's Assets/SurvivorCommunity/PunchingBag: PunchingBag.obj (the stand, all metal,
    in the block's frame) and PunchingBagSwing_Fabric.obj, _Leather.obj and _Metal.obj (the hanging assembly by material,
    their vertices relative to the pivot; their "# pivot x y z" line gives the pivot in Unity's frame). The editor script
    joins the three into the Swing's mesh, one submesh each.
    The maps go in as PNGs: at the map size PunchingBag_d.png (base color), PunchingBag_n.png (normal, renormalized when
    resized) and PunchingBag_ms.png, the mask map for Unity's Standard shader (R metallic, A smoothness), shared by the three
    materials and rewritten by material where each one's UV islands lie (label_map, material_maps): the metal keeps the
    source's metallic and smoothness (glTF's blue, 1 - green roughness; its material scales the smoothness by METAL_GLOSS),
    the fabric, the tape on it and the leather get no metallic and their own smoothness (FABRIC_SMOOTH, TAPE_SMOOTH,
    LEATHER_SMOOTH, varied by the source's wear); PunchingBag_weave_n.png (WEAVE_SIZE: a tileable plain weave's normal map,
    the fabric's detail) and PunchingBag_fabricmask.png (MASK_SIZE: alpha 1 on the fabric, 0 on the tape and everything
    else, the fabric's detail mask).
    DOUBLE-SIDED: the source's material is doubleSided, and Blender draws both sides of every face, but Standard culls back
    faces. The parts that need it are the open shells - every connected part with a free edge: the straps and D-rings round
    the bag's top, the bolt plates and base plates, the braces' and tubes' open ends, the bolt heads, some chain links (36
    parts, 1155 of the 2501 triangles). Those parts alone get a second copy of their faces, wound the other way with their
    normals turned round, in whichever model they belong to; the bag's body and the other closed parts are left
    single-sided.
 2. Copies art/punchingbag/BuildScPunchingBag.cs from this repo into the project's Assets/Editor.
 3. Makes sure the project's tag list starts as the game's does (T_Block is 20004; see build_landclaim_bundle.py).
 4. Runs Unity in batch mode (BuildScPunchingBag.Build) and reads its log.
 5. Checks the built bundle with UnityPy (check_bundle): the prefab is in it; the root is T_Block on layer 16 with a
    LODGroup holding both renderers and no collider; the Collision child is T_Block on layer 16 with one BoxCollider round
    the whole model and "Assembly-CSharp, RootTransformRefParent"; the Model child (the stand: one submesh, Metal) and the
    Swing child (the hanging assembly, at the lifted pivot, at rest: no turn; submeshes Fabric, Leather, Metal) are
    untagged on layer 0, each with its own mesh holding every triangle of its parts (the source's plus the flipped copies);
    the stand has no vertex at the bag's heights and the swing has none off the bag's side; together their bounds are the
    scaled, lengthened model's, inside its 1 x 1 x 3 cells and taller than two; each mesh's winding agrees with its normals;
    the three materials share the three maps, the metal's smoothness scaled to METAL_GLOSS, the fabric's weave set (the
    detail normal map and mask, WEAVE_TILING, WEAVE_STRENGTH); under each material's triangles the maps hold what they
    should (the bag red and matte, the tape gray and a little smooth, the straps low, none of them metallic, the weave on
    the fabric alone, the metal without a shine); the textures decode at their sizes with mip chains; the Standard shader
    is compiled for more than Direct3D. It also reads the block's MultiBlockDim (1,3,1) and TrainAim in this tree's
    Config/blocks.xml (the point a trainee faces: the bag's middle) and checks the aim against the bag in the swing's mesh.
 6. Writes the build's pictures into --pictures: preview_front34.png, preview_front.png, preview_side.png,
    preview_back34.png, preview_top.png, preview_straps_back.png; the split's proof: preview_split_stand.png (the stand
    alone), preview_split_swing.png (the hanging assembly alone), preview_split_tilt_front.png and
    preview_split_tilt_side.png (the swing turned SPLIT_TILT degrees about the pivot, seen from the front and from the
    bag's side); round PB2's: preview_post.png (the lengthened post), preview_closeup_bag.png, preview_closeup_weave.png
    and preview_closeup_post.png (the materials at a trainee's distance under a lamp by the camera), preview_partmap.png and
    preview_partmap_top.png (each material in one flat color: Metal blue, Fabric red, Leather yellow); and
    icon_candidate_160.png, the item icon.
 7. Copies the bundle to Resources/SCPunchingBag.unity3d and the icon to UIAtlases/ItemIconAtlas/scPunchingBag.png,
    unless --no-copy.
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

# The source is normalized to 1 m tall (0.515 x 1.0 x 0.392 m); at 1.88 it is 0.969 x 1.88 x 0.737 m before the lift below.
SCALE = 1.88
# The maps' size (pixels): the source's own 2048, so nothing is resampled (round PB1 part 2; it was 1024). --map-size changes it.
MAP_SIZE = 2048
# Round PB2, a block taller (the user: "about 1 block taller"; the longer post, the same bag): every stand vertex above CUT (m,
# built) and the whole hanging assembly go up LIFT m. Between the lower brace's top (0.362 m) and the upper brace's bottom
# (1.482 m) the stand has no vertex, so only the post's long faces cross CUT and only they stretch (1.78 m of post becomes
# 2.25: x1.26); the braces, the boom arm, the hook, the base and the bag keep their sizes. The model is then 0.969 x 2.35 x
# 0.737 m, the bag from 0.78 to 1.94 m, inside the block's 1 x 1 x 3 cells (MultiBlockDim 1,3,1).
CUT = 0.922
LIFT = 0.47
CELLS_HIGH = 3
# Before the lift (the split's frame), between these heights (m, built) only the bag has vertices: the post and the arm are
# long boxes with vertices at their ends. BUILT_BAG_BAND is the same band in the built model, after the lift.
BAG_BAND = (0.45, 1.25)
BUILT_BAG_BAND = (BAG_BAND[0] + LIFT, BAG_BAND[1] + LIFT)
# The split (m, built before the lift, Unity's frame): a connected part belongs to the hanging assembly when all of it is at
# x < HANG_X (the bag's side: the post stands on +X), above HANG_LOW (the base and feet) and below HANG_TOP (the hook, on the
# bag's side too, reaches 1.781 m; the ring hanging on it 1.754; the boom arm is higher still). After the lift the swing lies
# between HANG_LOW + LIFT and HANG_TOP + LIFT.
HANG_X = -0.05
HANG_LOW = 0.25
HANG_TOP = 1.765
# The previews' tilted swing (degrees): more than a hit gives (ScBagSway.MaxDeg is 8), so a part left on the wrong side shows.
SPLIT_TILT = 12
# Round PB2, the materials (the user: the stand "more rough so there isn't a shine", the bag "its own material layers to look
# like fabric", the tape "a bit of shine"). Each triangle is one of three (classify):
#   FABRIC   the bag: the hanging part with the most triangles (its body and top cap; the tape is painted on it, not a part);
#   LEATHER  the four straps: the hanging UV islands other than the bag's that start below the bag's top and are taller than
#            STRAP_MIN_H (the straps are 17.5 cm; the D-rings and other bits beside them 7.4 cm or less; the chains, up to
#            13 cm, start above the bag's top);
#   METAL    the rest: the whole stand, the hook, the chains, shackles, D-rings and the ring.
# The stand's mesh is all METAL (one submesh); the swing's has three submeshes in SWING_ORDER, one material each.
METAL, FABRIC, LEATHER = 0, 1, 2
CLASS_NAMES = ("Metal", "Fabric", "Leather")
SWING_ORDER = (FABRIC, LEATHER, METAL)
STRAP_MIN_H = 0.12
# The mask map (Standard's R metallic, A smoothness), shared by the three materials, is rewritten per material where its UV
# islands lie (a label map of the triangles, spread LABEL_PAD pixels into the padding round them so the mips keep each value):
# the metal keeps the source's metallic and smoothness, and its material scales the smoothness down (METAL_GLOSS, Standard's
# _GlossMapScale: no shine left); the bag's fabric, the tape and the straps' leather get no metallic and their own smoothness,
# each varied by the source's own wear (SMOOTH_VARY times the source's departure from its median over that material).
METAL_GLOSS = 0.25
FABRIC_SMOOTH = 0.13
TAPE_SMOOTH = 0.5
LEATHER_SMOOTH = 0.25
SMOOTH_VARY = 0.3
LABEL_PAD = 8
# The tape: the bag's texels that are light and gray (saturation under TAPE_SAT, value over TAPE_VAL), cleaned of specks and
# softened at its edges.
TAPE_SAT = 0.3
TAPE_VAL = 0.4
# The fabric's weave: a plain weave, WEAVE_THREADS threads each way in a tileable WEAVE_SIZE square detail normal map on the
# fabric's detail slot, repeated WEAVE_TILING times per UV unit (the bag's UVs run about 1.99 m per unit at the built scale, so
# a thread is 1.99 / (WEAVE_TILING x WEAVE_THREADS) = 3.9 mm: readable at arm's length, no finer than the mips can carry), at
# WEAVE_STRENGTH (Standard's _DetailNormalMapScale). The detail mask (MASK_SIZE square, alpha) keeps it off the tape.
WEAVE_SIZE = 512
WEAVE_THREADS = 32
WEAVE_TILING = 16
WEAVE_STRENGTH = 0.6
MASK_SIZE = 1024
SWING = SOURCE + "Swing"
ICON = os.path.join(REPO, "UIAtlases", "ItemIconAtlas", "scPunchingBag.png")
T_BLOCK = shared.T_BLOCK
BLOCK_LAYER = shared.BLOCK_LAYER
say = shared.say
write_if_changed = shared.write_if_changed


# ---- 1. the conversion --------------------------------------------------------------------------------------------

def parts_of(pos, tris):
    """Each triangle's connected part (vertices welded by position) and the set of parts with a free edge (an edge only one
    of the part's triangles has)."""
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
    return part, free


def open_parts(pos, tris):
    """The triangles of the source's open shells: each connected part with a free edge. Returns (a bool per triangle, the
    number of such parts, the number of parts)."""
    import numpy as np
    part, free = parts_of(pos, tris)
    return np.array([p in free for p in part]), len(free), len(set(part.tolist()))


def split(unity_pos, tris, part):
    """The hanging assembly (round PB1 part 2): a bool per triangle, the pivot in Unity's frame (the ring's top, in its
    middle: the topmost hanging part's), and a line per hanging part for the log. unity_pos: the built vertices in Unity's
    frame. Exits when the rule finds no hanging part or leaves the bag on the stand."""
    import numpy as np
    hang = np.zeros(len(tris), bool)
    rows, top = [], None
    for pid in sorted(set(part.tolist())):
        sel = part == pid
        v = unity_pos[np.unique(tris[sel])]
        lo, hi = v.min(0), v.max(0)
        if hi[0] < HANG_X and lo[1] > HANG_LOW and hi[1] < HANG_TOP:
            hang |= sel
            rows.append("part of %4d triangles: x %.3f to %.3f, y %.3f to %.3f, z %.3f to %.3f"
                        % (int(sel.sum()), lo[0], hi[0], lo[1], hi[1], lo[2], hi[2]))
            if top is None or hi[1] > top[1][1]:
                top = (lo, hi)
    if top is None:
        sys.exit("the split found no hanging part")
    lo, hi = top
    pivot = np.array([(lo[0] + hi[0]) / 2.0, hi[1], (lo[2] + hi[2]) / 2.0])
    band = unity_pos[np.unique(tris[~hang])]
    band = band[(band[:, 1] >= BAG_BAND[0]) & (band[:, 1] <= BAG_BAND[1])]
    if len(band):
        sys.exit("the split left %d stand vertices at the bag's heights (%g to %g m): the bag is not wholly in the swing"
                 % (len(band), BAG_BAND[0], BAG_BAND[1]))
    return hang, pivot, rows


def lift(unity_pos, tris, part, hang):
    """Round PB2: which vertices go up LIFT (a bool per vertex) - the stand's above CUT and the whole hanging assembly's - and a
    line for the log. unity_pos: the built vertices before the lift. Exits unless CUT falls where the stand has no vertex for
    0.3 m either way and the only faces crossing it are one part's (the post's), all upright (so the stretch keeps their
    normals)."""
    import numpy as np
    stand = tris[~hang]
    sv = np.unique(stand)
    y = unity_pos[:, 1]
    near = sv[np.abs(y[sv] - CUT) < 0.3]
    if len(near):
        sys.exit("the stand has %d vertices within 0.3 m of the cut at %g m: the lift would bend more than the post" % (len(near), CUT))
    ty = y[stand]
    cross = (ty.min(1) < CUT) & (ty.max(1) > CUT)
    parts = set(part[~hang][cross].tolist())
    a, b, c = (unity_pos[stand[cross][:, k]] for k in range(3))
    n = np.cross(b - a, c - a)
    n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
    if not cross.any() or len(parts) != 1 or float(np.abs(n[:, 1]).max()) > 0.02:
        sys.exit("the cut at %g m is crossed by %d stand triangles of %d part(s), the steepest %.3f off upright: not the post alone"
                 % (CUT, int(cross.sum()), len(parts), float(np.abs(n[:, 1]).max()) if cross.any() else 0.0))
    up = np.zeros(len(unity_pos), bool)
    up[sv[y[sv] > CUT]] = True
    up[np.unique(tris[hang])] = True
    span = y[np.unique(stand[cross])]
    row = ("the cut at %g m: %d upright triangles of one part (the post, %.3f to %.3f m) cross it and stretch x%.3f; %d stand and %d"
           " swing vertices go up %g m" % (CUT, int(cross.sum()), span.min(), span.max(),
                                           (span.max() - span.min() + LIFT) / (span.max() - span.min()),
                                           int(up[sv].sum()), len(np.unique(tris[hang])), LIFT))
    return up, row


def islands_of(tris):
    """Each triangle's UV island: triangles joined by a shared vertex index (glTF splits vertices along UV seams)."""
    import numpy as np
    parent = list(range(int(tris.max()) + 1))

    def find(a):
        while parent[a] != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a

    for a, b, c in tris:
        for x, y in ((a, b), (b, c)):
            rx, ry = find(int(x)), find(int(y))
            if rx != ry:
                parent[rx] = ry
    return np.array([find(int(t[0])) for t in tris])


def classify(unity_pos, tris, part, hang):
    """Round PB2: each triangle's material (METAL, FABRIC or LEATHER; see the top) and a line per strap for the log. unity_pos:
    the built vertices (before or after the lift: only the swing's heights are compared, and it moves as one)."""
    import numpy as np
    cls = np.full(len(tris), METAL, np.int64)
    hanging = sorted(set(part[hang].tolist()))
    bag = max(hanging, key=lambda p: int((part == p).sum()))
    cls[part == bag] = FABRIC
    bag_top = unity_pos[np.unique(tris[part == bag]), 1].max()
    isl = islands_of(tris)
    rows = []
    for i in sorted(set(isl[hang & (part != bag)].tolist())):
        sel = isl == i
        v = unity_pos[np.unique(tris[sel])]
        if v[:, 1].min() < bag_top and v[:, 1].max() - v[:, 1].min() > STRAP_MIN_H:
            cls[sel] = LEATHER
            rows.append("strap of %d triangles: x %.3f to %.3f, y %.3f to %.3f, z %.3f to %.3f"
                        % (int(sel.sum()), v[:, 0].min(), v[:, 0].max(), v[:, 1].min(), v[:, 1].max(), v[:, 2].min(), v[:, 2].max()))
    if (cls[~hang] != METAL).any():
        sys.exit("classify put a stand triangle in the fabric or the leather")
    return cls, rows


def label_map(uv, tris, cls, size):
    """Round PB2: which material each texel of the shared maps belongs to (0: none; 1 + METAL, FABRIC or LEATHER), the triangles
    drawn in UV space (the metal first, then the leather, the fabric last: where islands touch, the bag wins), then spread
    LABEL_PAD pixels into the padding round them."""
    import numpy as np
    from PIL import Image, ImageDraw
    img = Image.new("L", (size, size), 0)
    draw = ImageDraw.Draw(img)
    for c in (METAL, LEATHER, FABRIC):
        for t in tris[cls == c]:
            draw.polygon([(float(uv[v, 0]) * size, float(uv[v, 1]) * size) for v in t], fill=c + 1)
    lab = np.asarray(img, dtype=np.uint8).copy()
    for _ in range(LABEL_PAD):
        for shift, axis in ((1, 0), (-1, 0), (1, 1), (-1, 1)):
            src = np.roll(lab, shift, axis)
            fill = (lab == 0) & (src != 0)
            lab[fill] = src[fill]
    return lab


def tape_mask(base, fabric):
    """Round PB2: the tape on the bag, 0 to 1 per texel - the fabric's light gray texels (base: the base color map as an RGB
    array; fabric: a bool per texel), specks of up to a few texels dropped, the edges softened."""
    import numpy as np
    from PIL import Image, ImageFilter
    rgb = base.astype(np.float32) / 255.0
    hi, lo = rgb.max(2), rgb.min(2)
    sat = (hi - lo) / np.maximum(hi, 1e-6)
    raw = fabric & (sat < TAPE_SAT) & (hi > TAPE_VAL)
    img = Image.fromarray((raw * 255).astype(np.uint8), "L")
    img = img.filter(ImageFilter.MaxFilter(7)).filter(ImageFilter.MinFilter(7))      # a closing: the tape's own creases filled
    img = img.filter(ImageFilter.MinFilter(5)).filter(ImageFilter.MaxFilter(5))      # an opening: gray specks on the fabric dropped
    img = img.filter(ImageFilter.GaussianBlur(1.5))
    return (np.asarray(img, dtype=np.float32) / 255.0) * fabric


def material_maps(mr, base, lab):
    """Round PB2: the shared mask map (RGBA: R metallic, A smoothness) and the fabric's detail mask (0 to 1 per texel) from the
    source's metallic-roughness map (mr, RGB array: glTF's blue metallic, green roughness), the base color (RGB array) and the
    label map. Returns (ms, detail, tape, stats): stats has each material's smoothness range for the log and the checks."""
    import numpy as np
    src_s = 1.0 - mr[..., 1].astype(np.float32) / 255.0
    metal = mr[..., 2].astype(np.float32) / 255.0
    smooth = src_s.copy()
    fab, lea = lab == 1 + FABRIC, lab == 1 + LEATHER
    tape = tape_mask(base, fab)
    stats = {}
    for name, sel, want in (("fabric", fab & (tape < 0.5), FABRIC_SMOOTH), ("leather", lea, LEATHER_SMOOTH)):
        med = float(np.median(src_s[sel])) if sel.any() else 0.0
        sel = fab if name == "fabric" else sel
        smooth[sel] = want + SMOOTH_VARY * (src_s[sel] - med)
        metal[sel] = 0.0
    on_tape = fab & (tape > 0.5)
    if on_tape.any():
        med = float(np.median(src_s[on_tape]))
        taped = TAPE_SMOOTH + SMOOTH_VARY * (src_s[fab] - med)
        smooth[fab] = smooth[fab] * (1.0 - tape[fab]) + taped * tape[fab]
    smooth = np.clip(smooth, 0.02, 0.95)
    ms = np.zeros(mr.shape[:2] + (4,), dtype=np.uint8)
    ms[..., 0] = np.round(metal * 255.0).astype(np.uint8)
    ms[..., 3] = np.round(smooth * 255.0).astype(np.uint8)
    detail = fab.astype(np.float32) * (1.0 - tape)
    for name, sel in (("metal", lab == 1 + METAL), ("fabric", fab & (tape < 0.1)), ("tape", fab & (tape > 0.9)), ("leather", lea)):
        stats[name] = (int(sel.sum()), float(np.median(smooth[sel])) if sel.any() else 0.0,
                       float(np.median(metal[sel])) if sel.any() else 0.0)
    return ms, detail, tape, stats


def weave_normal(size=WEAVE_SIZE, threads=WEAVE_THREADS):
    """Round PB2: a plain weave's tangent-space normal map (RGB, tileable: size a multiple of 2 x threads). The threads run along
    both axes, over and under by turns, a narrow gap between neighbors, fine fibers along each (seeded noise, so the map is the
    same each build). Unity's convention: +X right, +Y up the texture (the PNG's rows run down)."""
    import numpy as np
    if size % (2 * threads):
        sys.exit("the weave map's size %d is not a multiple of %d" % (size, 2 * threads))
    cell = size // threads
    x = (np.arange(size) + 0.5) / cell
    u, v = np.meshgrid(x, x)                     # u along the columns, v down the rows
    iu, iv = np.floor(u).astype(np.int64), np.floor(v).astype(np.int64)
    fu, fv = u - iu, v - iv
    over = (iu + iv) % 2 == 0                    # the warp (along v) on top here, the weft (along u) on top in the others

    def section(f):                              # a thread's rounded section, a gap at its sides
        return np.sqrt(np.clip(1.0 - ((f - 0.5) / 0.44) ** 2, 0.0, 1.0))

    rng = np.random.default_rng(20261203)

    def fibers(axis):                            # tileable noise drawn out along one axis: fibers running that way
        n = rng.standard_normal((size, size))
        for _ in range(24):
            n = (n + np.roll(n, 1, axis) + np.roll(n, -1, axis)) / 3.0
        n = (2.0 * n + np.roll(n, 1, 1 - axis) + np.roll(n, -1, 1 - axis)) / 4.0
        return n / max(float(n.std()), 1e-9)

    warp = section(fu) * np.where(over, 0.6 + 0.4 * np.sin(np.pi * fv), 0.6 - 0.4 * np.sin(np.pi * fv))
    weft = section(fv) * np.where(over, 0.6 - 0.4 * np.sin(np.pi * fu), 0.6 + 0.4 * np.sin(np.pi * fu))
    warp = warp + 0.05 * fibers(0) * (warp > 0)
    weft = weft + 0.05 * fibers(1) * (weft > 0)
    h = np.maximum(warp, weft)
    h = (2.0 * h + np.roll(h, 1, 0) + np.roll(h, -1, 0) + np.roll(h, 1, 1) + np.roll(h, -1, 1)) / 6.0     # no hard steps
    amp = cell * 0.3                              # the height in pixels: a thread rises under a third of its width
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5 * amp
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.5 * amp
    n = np.dstack([-dx, dy, np.ones_like(h)])     # +Y up the texture: a slope down the rows is a slope down in v
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return np.clip((n + 1.0) * 127.5 + 0.5, 0, 255).astype(np.uint8)


def obj_text(name, header, pos, nrm, uv, tris, open_tri, offset):
    """One OBJ: these triangles (indices into pos / nrm / uv, the half-turned frame), their open shells' flipped copies after
    them on vertices of their own (the same places and UVs, the normals turned round, wound the other way), every vertex
    less offset. Returns (the text, vertices, triangles, flipped copies)."""
    import numpy as np
    used = np.unique(tris)
    dup = np.unique(tris[open_tri]) if open_tri.any() else np.zeros(0, np.int64)
    own = {int(v): k for k, v in enumerate(used)}
    copy = {int(v): len(used) + k for k, v in enumerate(dup)}
    P = np.vstack([pos[used], pos[dup]]) - offset
    N = np.vstack([nrm[used], -nrm[dup]])
    T = np.vstack([uv[used], uv[dup]])
    faces = [(own[int(a)], own[int(b)], own[int(c)]) for a, b, c in tris]
    faces += [(copy[int(a)], copy[int(c)], copy[int(b)]) for a, b, c in tris[open_tri]]
    out = io.StringIO()
    out.write(header)
    out.write("o %s\n" % name)
    for p in P:
        out.write("v %.6f %.6f %.6f\n" % (p[0], p[1], p[2]))
    for t in T:
        out.write("vt %.6f %.6f\n" % (t[0], 1.0 - t[1]))
    for n in N:
        out.write("vn %.6f %.6f %.6f\n" % (n[0], n[1], n[2]))
    for a, b, c in faces:
        a, b, c = a + 1, b + 1, c + 1
        out.write("f %d/%d/%d %d/%d/%d %d/%d/%d\n" % (a, a, a, b, b, b, c, c, c))
    return out.getvalue(), len(P), len(faces), int(open_tri.sum())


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


def convert(glb, dst_dir, map_size=MAP_SIZE):
    """The .glb as PunchingBag.obj (the stand), PunchingBagSwing.obj (the hanging assembly) and the three maps in dst_dir.
    Returns what the checks need: a dict with want_min and want_size (the whole model's bounds as Unity should see them: the
    source's, scaled and centered - the half turn and the importer's flip give glTF's -x, y, z), want_tris (both meshes'
    triangles), stand_tris, swing_tris, pivot (Unity's frame) and flipped (the flipped copies)."""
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

    # the parts and the double-sided ones: found on the source's own vertices, before anything moves
    part, free = parts_of(pos, tris)
    open_tri = np.array([p in free for p in part])
    say("  %d parts, %d of them open shells (a free edge): %d of %d triangles get a flipped copy"
        % (len(set(part.tolist())), len(free), int(open_tri.sum()), len(tris)))

    lo, hi = pos.min(0), pos.max(0)
    center = np.array([(lo[0] + hi[0]) / 2.0, lo[1], (lo[2] + hi[2]) / 2.0])
    pos = (pos - center) * SCALE
    nrm = nrm / np.maximum(np.linalg.norm(nrm, axis=1, keepdims=True), 1e-12)
    # the split, in Unity's frame (glTF's -x, y, z), before the lift
    unity = pos * np.array([-1.0, 1.0, 1.0])
    hang, pivot, rows = split(unity, tris, part)
    say("  the split: %d hanging part(s), %d of %d triangles; the pivot (the ring's top) at (%.4f, %.4f, %.4f) before the lift"
        % (len(rows), int(hang.sum()), len(tris), pivot[0], pivot[1], pivot[2]))
    for row in rows:
        say("    " + row)
    # round PB2: the materials, then the lift (the post lengthened; the arm, the hook and the whole swing go up LIFT)
    cls, strap_rows = classify(unity, tris, part, hang)
    say("  the materials: %s triangles; %d strap(s)" % (", ".join("%s %d" % (CLASS_NAMES[c], int((cls == c).sum())) for c in (METAL, FABRIC, LEATHER)),
                                                        len(strap_rows)))
    for row in strap_rows:
        say("    " + row)
    up, lift_row = lift(unity, tris, part, hang)
    say("  " + lift_row)
    pos[up, 1] += LIFT
    pivot = pivot + np.array([0.0, LIFT, 0.0])
    lo, hi = pos.min(0), pos.max(0)
    say("  after the lift: the pivot at (%.4f, %.4f, %.4f), the model %.4f m tall" % (pivot[0], pivot[1], pivot[2], hi[1] - lo[1]))
    # the half turn (see the top): Unity's importer then flips z back, so the front (+Z in the source) is +Z in Unity
    turn = np.array([-1.0, 1.0, -1.0])
    pos = pos * turn
    nrm = nrm * turn
    pivot_obj = np.array([pivot[0], pivot[1], -pivot[2]])        # the pivot in the file's frame (the importer flips z)

    head = ("# SC_PunchingBag (rounds PB1, PB2): written by Tools/build_punchingbag_bundle.py from the source .glb, scaled %g,\n"
            "# centered on x and z, standing on y = 0, the post lengthened %g m above %g m; the front on +Z; the open shells'\n"
            "# faces doubled, flipped.\n" % (SCALE, LIFT, CUT))
    stand_text, stand_v, stand_tris, stand_flip = obj_text(
        SOURCE, head + "# The stand: everything but the hanging assembly (the PunchingBagSwing_*.obj files), all metal.\n",
        pos, nrm, uv, tris[~hang], open_tri[~hang], np.zeros(3))
    write_if_changed(os.path.join(dst_dir, SOURCE + ".obj"), stand_text.encode("ascii"))
    swing_v = swing_tris = swing_flip = 0
    swing_sub = []
    for c in SWING_ORDER:
        sel = hang & (cls == c)
        text, nv, nt, nf = obj_text(
            SWING + "_" + CLASS_NAMES[c],
            head + "# The hanging assembly's %s (rounds PB1 part 2, PB2): its vertices relative to the pivot below; the editor\n"
            "# script joins the three files into the Swing child's mesh, one submesh each, and puts it there.\n"
            "# pivot %.6f %.6f %.6f\n" % (CLASS_NAMES[c].lower(), pivot[0], pivot[1], pivot[2]),
            pos, nrm, uv, tris[sel], open_tri[sel], pivot_obj)
        write_if_changed(os.path.join(dst_dir, SWING + "_" + CLASS_NAMES[c] + ".obj"), text.encode("ascii"))
        swing_v += nv
        swing_tris += nt
        swing_flip += nf
        swing_sub.append(nt)
    for stale in (SWING + ".obj", SWING + ".obj.meta"):         # round PB1's one swing model, now three
        if os.path.exists(os.path.join(dst_dir, stale)):
            os.remove(os.path.join(dst_dir, stale))
            say("  removed the stale " + stale)
    say("  the stand: %d vertices, %d triangles (%d flipped copies); the swing: %d vertices, %d triangles (%d flipped copies)"
        " in submeshes %s %s; %.4f x %.4f x %.4f m" % (stand_v, stand_tris, stand_flip, swing_v, swing_tris, swing_flip,
                                                       "/".join(CLASS_NAMES[c] for c in SWING_ORDER), swing_sub,
                                                       hi[0] - lo[0], hi[1] - lo[1], hi[2] - lo[2]))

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
        % (base.width, base.height, normal.width, normal.height, mr_img.width, mr_img.height, map_size))
    mr = np.asarray(resized(mr_img, map_size), dtype=np.uint8)
    base_map = resized(base, map_size)
    # round PB2: the mask map rewritten per material (R metallic from glTF's blue and A smoothness = 1 - glTF's green roughness
    # on the metal, as before; the fabric, tape and leather values on the rest), the fabric's detail mask and weave
    lab = label_map(uv, tris, cls, map_size)
    ms, detail, tape, stats = material_maps(mr, np.asarray(base_map, dtype=np.uint8), lab)
    for name in ("metal", "fabric", "tape", "leather"):
        n, s, m = stats[name]
        say("  mask map, %s: %d texels, smoothness %.3f, metallic %.3f (medians)%s"
            % (name, n, s, m, "; its material scales the smoothness by %g" % METAL_GLOSS if name == "metal" else ""))
    mask = np.zeros((map_size, map_size, 4), dtype=np.uint8)
    mask[..., :3] = 255
    mask[..., 3] = np.round(detail * 255.0).astype(np.uint8)
    mask_img = resized(Image.fromarray(mask, "RGBA"), MASK_SIZE)
    for name, img in (("_d", base_map), ("_n", resized_normal(normal, map_size)), ("_ms", Image.fromarray(ms, "RGBA")),
                      ("_weave_n", Image.fromarray(weave_normal(), "RGB")), ("_fabricmask", mask_img)):
        buf = io.BytesIO()
        img.save(buf, "PNG")
        write_if_changed(os.path.join(dst_dir, SOURCE + name + ".png"), buf.getvalue())
        say("  map %s%s.png %dx%d" % (SOURCE, name, img.width, img.height))
    # Unity sees glTF's (-x, y, z): the turn's (-x, y, -z), then the importer's z flip
    return {"want_min": [-hi[0], lo[1], lo[2]], "want_size": hi - lo, "want_tris": stand_tris + swing_tris,
            "stand_tris": stand_tris, "swing_tris": swing_tris, "pivot": [float(v) for v in pivot],
            "flipped": stand_flip + swing_flip, "swing_sub": swing_sub, "stand_sub": [stand_tris],
            "classes": {CLASS_NAMES[c]: int((cls == c).sum()) for c in (METAL, FABRIC, LEATHER)}, "mask_stats": stats,
            "labels": lab, "tape": tape}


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


def mesh_data(mesh_obj):
    """Round PB2: a built mesh's vertices, first UV set (Unity's: v up) and its submeshes' triangles (one index array each)."""
    import numpy as np
    from UnityPy.helpers.MeshHelper import MeshHandler
    h = MeshHandler(mesh_obj.read())
    h.process()
    verts = np.asarray(h.m_Vertices, dtype=np.float64).reshape(-1, 3)
    uv = np.asarray(h.m_UV0, dtype=np.float64).reshape(-1, 2) if h.m_UV0 else None
    subs = [np.asarray([i for f in sub for i in f], dtype=np.int64).reshape(-1, 3) for sub in h.get_triangles()]
    return verts, uv, subs


def sample(img, uv, tris):
    """Round PB2: a decoded texture (PIL, as UnityPy gives it: its top row is Unity's v = 1) at each triangle's UV middle, as an
    array of RGBA rows (0 to 1)."""
    import numpy as np
    a = np.asarray(img.convert("RGBA"), dtype=np.float64) / 255.0
    c = uv[tris].mean(1)
    col = np.clip((c[:, 0] % 1.0) * a.shape[1], 0, a.shape[1] - 1).astype(np.int64)
    row = np.clip((1.0 - c[:, 1] % 1.0) * a.shape[0], 0, a.shape[0] - 1).astype(np.int64)
    return a[row, col]


def bag_middle(verts, band=BUILT_BAG_BAND):
    """The bag's middle (x, z) and its vertices from a built mesh's vertices: those between band's heights (by default the built
    model's, after the lift) are the bag's alone. None when there are none."""
    sel = verts[(verts[:, 1] >= band[0]) & (verts[:, 1] <= band[1])]
    if not len(sel):
        return None
    lo, hi = sel.min(0), sel.max(0)
    return (lo[0] + hi[0]) / 2.0, (lo[2] + hi[2]) / 2.0, sel


def train_aim(blocks_xml):
    """The block's TrainAim in a blocks.xml (x, y, z), or None."""
    text = block_property(blocks_xml, "TrainAim")
    if not text:
        return None
    try:
        return [float(v) for v in text.split(",")]
    except ValueError:
        return None


def block_property(blocks_xml, name):
    """Round PB2: one of the block's properties in a blocks.xml as text, or None (no file, no block, no such property)."""
    if not blocks_xml or not os.path.isfile(blocks_xml):
        return None
    text = open(blocks_xml, encoding="utf-8").read()
    m = re.search(r'<block name="%s">(.*?)</block>' % BLOCK, text, re.S)
    if not m:
        return None
    a = re.search(r'<property name="%s" value="([^"]*)"' % name, m.group(1))
    return a.group(1) if a else None


def material_props(tree):
    """Round PB2: a Material's typetree as (textures {name: (path id, scale x, scale y)}, floats {name: value}, keywords)."""
    saved = tree.get("m_SavedProperties", {})

    def pairs(v):
        if isinstance(v, dict):
            return list(v.items())
        return [(p[0], p[1]) if isinstance(p, (list, tuple)) else (p.get("first"), p.get("second")) for p in v]

    tex = {}
    for k, v in pairs(saved.get("m_TexEnvs", [])):
        t = v.get("m_Texture", {})
        sc = v.get("m_Scale", {})
        tex[k] = (t.get("m_PathID", 0), sc.get("x", 1.0), sc.get("y", 1.0))
    floats = {k: v for k, v in pairs(saved.get("m_Floats", []))}
    kw = tree.get("m_ValidKeywords")
    if kw is None:
        kw = (tree.get("m_ShaderKeywords") or "").split()
    return tex, floats, set(kw)


def check_bundle(path, want_min, want_size, want_tris, blocks_xml=None, map_size=MAP_SIZE, want_split=None):
    """The checks of step 5 on a built bundle; True when it passes. want_tris is both meshes' triangles together; want_split
    (convert's dict, optional) adds each mesh's own count, the swing's submeshes and the pivot the tool worked out. Prints each
    problem."""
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

    gos, scripts, xforms, meshes, renderers, rmats, materials, textures = {}, [], {}, {}, {}, {}, {}, {}
    for obj in env.objects:
        if obj.type.name == "GameObject":
            go = obj.read()
            gos[go.m_Name] = go
        elif obj.type.name == "MonoScript":
            ms = obj.read()
            scripts.append("%s, %s" % (ms.m_AssemblyName, ms.m_ClassName))
        elif obj.type.name == "Transform":
            t = obj.read()
            xforms[t.m_GameObject.deref().read().m_Name] = (obj.path_id, t)
        elif obj.type.name == "MeshFilter":
            mf = obj.read()
            meshes[mf.m_GameObject.deref().read().m_Name] = mf.m_Mesh.deref()
        elif obj.type.name == "MeshRenderer":
            r = obj.read()
            renderers[obj.path_id] = r.m_GameObject.deref().read().m_Name
            rmats[renderers[obj.path_id]] = [m.m_PathID for m in r.m_Materials]
        elif obj.type.name == "Material":
            materials[obj.path_id] = obj.read_typetree()
        elif obj.type.name == "Texture2D":
            textures[obj.path_id] = obj.read()
    say("  objects: " + ", ".join("%s tag %s layer %s" % (n, g.m_Tag, g.m_Layer) for n, g in sorted(gos.items())))
    say("  scripts: " + ("; ".join(scripts) if scripts else "none"))

    def components(go):
        return [c.component.deref().type.name for c in go.m_Component]

    root, coll, model, swing = gos.get(PREFAB), gos.get("Collision"), gos.get("Model"), gos.get("Swing")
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
    for name, go in (("Model", model), ("Swing", swing)):
        if go is None or go.m_Tag != 0 or go.m_Layer != 0:
            problems.append("the %s child is missing, or is not untagged on layer 0" % name)
        elif "MeshFilter" not in components(go) or "MeshRenderer" not in components(go):
            problems.append("the %s child has no mesh to draw" % name)
    if "Assembly-CSharp, RootTransformRefParent" not in scripts:
        problems.append("no RootTransformRefParent script from Assembly-CSharp")
    if kinds.get("BoxCollider", 0) != 1 or kinds.get("MeshCollider", 0) or kinds.get("CapsuleCollider", 0):
        problems.append("expected exactly one collider, a box")
    if kinds.get("Mesh", 0) != 2:
        problems.append("expected two meshes (the stand and the swing), found %d" % kinds.get("Mesh", 0))

    # the Swing: a child of the root itself (ScBagSway finds it by name there), at the pivot, at rest
    pivot = None
    if PREFAB in xforms and "Swing" in xforms:
        root_id = xforms[PREFAB][0]
        t = xforms["Swing"][1]
        p, q = t.m_LocalPosition, t.m_LocalRotation
        pivot = np.array([p.x, p.y, p.z])
        say("  Swing at (%.4f, %.4f, %.4f), turned (%.4f, %.4f, %.4f, %.4f)" % (p.x, p.y, p.z, q.x, q.y, q.z, q.w))
        if t.m_Father.m_PathID != root_id:
            problems.append("the Swing is not a child of the root (ScBagSway looks it up there by name)")
        if abs(q.x) > 1e-4 or abs(q.y) > 1e-4 or abs(q.z) > 1e-4 or abs(abs(q.w) - 1.0) > 1e-4:
            problems.append("the Swing is not at rest (its local rotation is not identity)")
        if want_split is not None and float(np.abs(pivot - np.array(want_split["pivot"])).max()) > 0.001:
            problems.append("the Swing is not at the pivot the tool worked out (%s)" % (want_split["pivot"],))
        for name in ("Model", "Collision"):
            if name in xforms:
                tt = xforms[name][1]
                lp, lq = tt.m_LocalPosition, tt.m_LocalRotation
                if abs(lp.x) + abs(lp.y) + abs(lp.z) > 1e-5 or abs(lq.x) + abs(lq.y) + abs(lq.z) > 1e-5:
                    problems.append("the %s child is not at the root's identity" % name)
    else:
        problems.append("no Transform for the root or the Swing")

    # the LODGroup draws both
    for obj in env.objects:
        if obj.type.name == "LODGroup":
            lods = obj.read_typetree()["m_LODs"]
            drawn = sorted(renderers.get(r["renderer"]["m_PathID"], "?") for lod in lods for r in lod["renderers"])
            say("  LODGroup: %d level(s), renderers %s" % (len(lods), drawn))
            if drawn != ["Model", "Swing"]:
                problems.append("the LODGroup does not hold both renderers (the stand's and the swing's)")

    # round PB2, the materials: three Standard materials sharing the base color, normal and mask maps; the stand draws with
    # Metal, the swing's submeshes with Fabric, Leather, Metal (SWING_ORDER)
    by_name = {tree["m_Name"]: (pid, material_props(tree)) for pid, tree in materials.items()}
    tex_name = {pid: t.m_Name for pid, t in textures.items()}
    want_mats = [PREFAB + "_" + CLASS_NAMES[c] for c in (METAL, FABRIC, LEATHER)]
    if sorted(by_name) != sorted(want_mats):
        problems.append("expected the materials %s, found %s" % (want_mats, sorted(by_name)))
    shared_maps = None
    for name, (pid, (tex, floats, kw)) in sorted(by_name.items()):
        used = {k: tex_name.get(v[0], "-") for k, v in tex.items() if v[0]}
        say("  material %s: textures %s; _GlossMapScale %s, _DetailNormalMapScale %s; keywords %s"
            % (name, ", ".join("%s %s" % kv for kv in sorted(used.items())), floats.get("_GlossMapScale"),
               floats.get("_DetailNormalMapScale"), sorted(kw)))
        maps = (used.get("_MainTex"), used.get("_BumpMap"), used.get("_MetallicGlossMap"))
        if maps != (SOURCE + "_d", SOURCE + "_n", SOURCE + "_ms"):
            problems.append("%s does not draw with the base color, normal and mask maps (%s)" % (name, maps))
        if shared_maps is None:
            shared_maps = tuple(tex[k][0] for k in ("_MainTex", "_BumpMap", "_MetallicGlossMap") if k in tex)
        elif tuple(tex[k][0] for k in ("_MainTex", "_BumpMap", "_MetallicGlossMap") if k in tex) != shared_maps:
            problems.append("%s does not share the other materials' maps" % name)
        if not {"_NORMALMAP", "_METALLICGLOSSMAP"} <= kw:
            problems.append("%s lacks _NORMALMAP or _METALLICGLOSSMAP" % name)
        gloss = floats.get("_GlossMapScale", -1.0)
        if name.endswith("_Metal"):
            if abs(gloss - METAL_GLOSS) > 1e-4 or not 0.2 <= gloss <= 0.3:
                problems.append("%s's _GlossMapScale is %s, not %g" % (name, gloss, METAL_GLOSS))
        elif abs(gloss - 1.0) > 1e-4:
            problems.append("%s's _GlossMapScale is %s, not 1 (its smoothness is in the mask map)" % (name, gloss))
        if name.endswith("_Fabric"):
            ok = ("_DETAIL_MULX2" in kw and used.get("_DetailNormalMap") == SOURCE + "_weave_n"
                  and used.get("_DetailMask") == SOURCE + "_fabricmask" and "_DetailAlbedoMap" not in used
                  and abs(floats.get("_DetailNormalMapScale", -1.0) - WEAVE_STRENGTH) < 1e-4 and floats.get("_UVSec", -1.0) == 0.0
                  and "_DetailAlbedoMap" in tex and abs(tex["_DetailAlbedoMap"][1] - WEAVE_TILING) < 1e-4
                  and abs(tex["_DetailAlbedoMap"][2] - WEAVE_TILING) < 1e-4)
            if not ok:
                problems.append("%s's weave is not set: _DETAIL_MULX2, the weave and the fabric mask on the detail slots, "
                                "_DetailNormalMapScale %g, the tiling %g on the first UV set, no detail albedo" % (name, WEAVE_STRENGTH, WEAVE_TILING))
        elif "_DETAIL_MULX2" in kw or "_DetailNormalMap" in used:
            problems.append("%s has a detail map (only the fabric should)" % name)
    want_model = [by_name.get(PREFAB + "_Metal", (None,))[0]]
    want_swing = [by_name.get(PREFAB + "_" + CLASS_NAMES[c], (None,))[0] for c in SWING_ORDER]
    say("  renderer materials: Model %s, Swing %s" % (rmats.get("Model"), rmats.get("Swing")))
    if rmats.get("Model") != want_model:
        problems.append("the stand does not draw with the Metal material alone")
    if rmats.get("Swing") != want_swing:
        problems.append("the swing does not draw with Fabric, Leather, Metal in its submeshes' order")

    # the meshes: vertices in the block's frame (the swing's moved to its pivot)
    every, stand_v, swing_v = [], None, None
    data = {}
    total = 0
    for name, want_key in (("Model", "stand_tris"), ("Swing", "swing_tris")):
        obj = meshes.get(name)
        if obj is None:
            problems.append("no mesh on the %s child" % name)
            continue
        verts, uv, subs = mesh_data(obj)
        data[name] = (uv, subs)
        if name == "Swing" and pivot is not None:
            verts = verts + pivot
        tris = sum(len(s) for s in subs)
        agree = shared.winding_agrees(obj)
        total += tris
        vmin, vmax = verts.min(0), verts.max(0)
        say("  %s mesh: %d vertices, %d triangles in %d submesh(es) %s, from (%.4f, %.4f, %.4f) to (%.4f, %.4f, %.4f) in the block's"
            " frame, winding agrees with normals %.0f%%" % (name, len(verts), tris, len(subs), [len(s) for s in subs], vmin[0], vmin[1],
                                                           vmin[2], vmax[0], vmax[1], vmax[2], 100.0 * agree))
        if want_split is not None and tris != want_split[want_key]:
            problems.append("the %s mesh has %d triangles, its parts and their flipped copies %d" % (name, tris, want_split[want_key]))
        want_sub = (want_split or {}).get("stand_sub" if name == "Model" else "swing_sub")
        if want_sub is not None and [len(s) for s in subs] != list(want_sub):
            problems.append("the %s mesh's submeshes hold %s triangles, the tool wrote %s" % (name, [len(s) for s in subs], list(want_sub)))
        if len(subs) != (1 if name == "Model" else len(SWING_ORDER)):
            problems.append("the %s mesh has %d submeshes" % (name, len(subs)))
        if uv is None or len(uv) != len(verts):
            problems.append("the %s mesh has no UVs" % name)
        if agree < 0.9:
            problems.append("the %s mesh is inside-out: its winding agrees with its normals only %.0f%% of the time"
                            % (name, 100.0 * agree))
        every.append(verts)
        if name == "Model":
            stand_v = verts
        else:
            swing_v = verts
    if total != want_tris:
        problems.append("the meshes have %d triangles together, the source and its flipped copies %d" % (total, want_tris))
    if stand_v is not None:
        n = int(((stand_v[:, 1] >= BUILT_BAG_BAND[0]) & (stand_v[:, 1] <= BUILT_BAG_BAND[1])).sum())
        if n:
            problems.append("the stand has %d vertices at the bag's heights (%g to %g m): the bag is not wholly in the swing"
                            % (n, BUILT_BAG_BAND[0], BUILT_BAG_BAND[1]))
    if swing_v is not None:
        smin, smax = swing_v.min(0), swing_v.max(0)
        if smax[0] >= HANG_X or smin[1] <= HANG_LOW + LIFT or smax[1] >= HANG_TOP + LIFT:
            problems.append("the swing reaches off the bag's side or past its heights: x to %.3f, y %.3f to %.3f" % (smax[0], smin[1], smax[1]))
    bag = None
    if every:
        allv = np.vstack(every)
        mn, mx = allv.min(0), allv.max(0)
        size = mx - mn
        say("  the whole model: from (%.4f, %.4f, %.4f), size (%.4f, %.4f, %.4f)" % (mn[0], mn[1], mn[2], size[0], size[1], size[2]))
        if any(abs(size[i] - want_size[i]) > 0.005 for i in range(3)) or any(abs(mn[i] - want_min[i]) > 0.005 for i in range(3)):
            problems.append("the stand and the swing together are not the scaled, lengthened model standing on y = 0 centered on x and z")
        if mn[0] < -0.5 or mn[2] < -0.5 or mx[0] > 0.5 or mx[2] > 0.5 or mn[1] < -0.001 or mx[1] > CELLS_HIGH:
            problems.append("the model leaves its 1 x 1 x %d cells" % CELLS_HIGH)
        if mx[1] <= CELLS_HIGH - 1:
            problems.append("the model (%.3f m) fits in %d cells: the block's %d would leave an empty one" % (mx[1], CELLS_HIGH - 1, CELLS_HIGH))
        got = bag_middle(swing_v) if swing_v is not None else None
        if got is None:
            problems.append("the swing has no vertices between %g and %g m (the bag)" % BUILT_BAG_BAND)
        else:
            bx, bz, band = got
            say("  the bag: %d vertices between %g and %g m, x %.3f to %.3f, its middle (%.3f, %.3f)"
                % (len(band), BUILT_BAG_BAND[0], BUILT_BAG_BAND[1], band[:, 0].min(), band[:, 0].max(), bx, bz))
            if band[:, 0].max() >= 0:
                problems.append("the bag is not on -X: the model is mirrored or turned")
            bag = (bx, bz)

    shaders = []
    decoded = {}
    want_tex = {SOURCE + "_d": map_size, SOURCE + "_n": map_size, SOURCE + "_ms": map_size, SOURCE + "_weave_n": WEAVE_SIZE,
                SOURCE + "_fabricmask": MASK_SIZE}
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
            decoded[tex.m_Name] = img
            want = want_tex.get(tex.m_Name)
            say("  texture %s %dx%d %s, %d mip level(s)" % (tex.m_Name, tex.m_Width, tex.m_Height,
                                                            getattr(tex.m_TextureFormat, "name", tex.m_TextureFormat),
                                                            tex.m_MipCount))
            if want is None:
                problems.append("texture %s is not one of %s" % (tex.m_Name, sorted(want_tex)))
            elif tex.m_Width != want or tex.m_Height != want or img is None or img.size != (want, want) or tex.m_MipCount < 8:
                problems.append("texture %s is not %d square with a mip chain" % (tex.m_Name, want))
        elif obj.type.name == "Shader":
            tree = obj.read_typetree()
            name = tree["m_ParsedForm"]["m_Name"]
            platforms = tree.get("platforms") or tree.get("m_Platforms") or []
            say("  shader %s, compiled for platform ids %s" % (name, list(platforms)))
            shaders.append(name)
            if len(platforms) < 2:
                problems.append("the shader %s is compiled for one graphics API only" % name)
    if kinds.get("Texture2D", 0) != len(want_tex):
        problems.append("expected %d textures (base color, normal, mask, the weave and the fabric mask), found %d"
                        % (len(want_tex), kinds.get("Texture2D", 0)))
    if kinds.get("Material", 0) != 3:
        problems.append("expected three materials (metal, fabric, leather), found %d" % kinds.get("Material", 0))
    if shaders != ["Standard"]:
        problems.append("expected the Standard shader alone, found %s" % shaders)

    # round PB2, what the maps hold under each material's triangles (sampled at their UV middles): the bag red, its fabric matte
    # and the tape on it a little smooth, the straps' leather low, none of them metallic; the weave only on the fabric
    ms_img, d_img, mask_img = decoded.get(SOURCE + "_ms"), decoded.get(SOURCE + "_d"), decoded.get(SOURCE + "_fabricmask")
    if ms_img is not None and d_img is not None and mask_img is not None and "Swing" in data and "Model" in data:
        uv, subs = data["Swing"]
        got = {}
        for c, sub in zip(SWING_ORDER, subs):
            got[CLASS_NAMES[c]] = (sample(ms_img, uv, sub), sample(d_img, uv, sub), sample(mask_img, uv, sub))
        suv, ssubs = data["Model"]
        got["Stand"] = (sample(ms_img, suv, ssubs[0]), sample(d_img, suv, ssubs[0]), sample(mask_img, suv, ssubs[0]))
        for name, (ms_s, d_s, m_s) in got.items():
            say("  under the %s triangles: smoothness p10/p50/p90 %.2f/%.2f/%.2f, metallic p50/max %.2f/%.2f, detail mask p50 %.2f, "
                "base color p50 (%.2f, %.2f, %.2f)" % (name, *np.percentile(ms_s[:, 3], [10, 50, 90]), np.median(ms_s[:, 0]),
                                                       ms_s[:, 0].max(), np.median(m_s[:, 3]), *np.median(d_s[:, :3], 0)))
        fab_s = got["Fabric"][0][:, 3]
        fab_d = got["Fabric"][1]
        taped = fab_s > 0.35
        if not (0.08 <= float(np.median(fab_s[~taped])) <= 0.2):
            problems.append("the bag's fabric is not matte (median smoothness %.2f, want about %g)" % (float(np.median(fab_s[~taped])), FABRIC_SMOOTH))
        if not (0.05 <= float(taped.mean()) <= 0.4) or not (0.4 <= float(np.median(fab_s[taped])) <= 0.6):
            problems.append("the tape (%.0f%% of the bag's triangles, smoothness %.2f) is not a band at about %g"
                            % (100.0 * float(taped.mean()), float(np.median(fab_s[taped])) if taped.any() else 0.0, TAPE_SMOOTH))
        elif float(np.median(fab_d[~taped][:, 0] - fab_d[~taped][:, 1])) < 0.2 or float(np.median(np.ptp(fab_d[taped][:, :3], 1))) > 0.12:
            problems.append("the matte texels are not the red fabric and the smooth ones not the gray tape: the maps are misaligned")
        if float(np.median(got["Fabric"][2][~taped, 3])) < 0.9 or float(np.median(got["Fabric"][2][taped, 3])) > 0.1:
            problems.append("the detail mask does not keep the weave on the fabric and off the tape")
        lea = got["Leather"][0][:, 3]
        if not (0.18 <= float(np.median(lea)) <= 0.32):
            problems.append("the straps' leather smoothness is %.2f, not about %g" % (float(np.median(lea)), LEATHER_SMOOTH))
        for name in ("Fabric", "Leather"):
            if float(got[name][0][:, 0].max()) > 0.02:
                problems.append("the %s is metallic in places (%.2f)" % (name.lower(), float(got[name][0][:, 0].max())))
        for name in ("Metal", "Stand"):
            eff = float(np.percentile(got[name][0][:, 3], 90)) * METAL_GLOSS
            if eff > 0.2:
                problems.append("the %s still shines: its 90th percentile smoothness after the material's scale is %.2f" % (name.lower(), eff))
    else:
        problems.append("the mask, base color or fabric mask texture, or a mesh, is missing: the maps were not checked")

    if blocks_xml and bag is not None:
        aim = train_aim(blocks_xml)
        dim = block_property(blocks_xml, "MultiBlockDim")
        if dim != "1,%d,1" % CELLS_HIGH:
            problems.append("%s's MultiBlockDim is %s, not 1,%d,1" % (BLOCK, dim, CELLS_HIGH))
        if aim is None or len(aim) != 3:
            problems.append("no TrainAim x,y,z on %s in %s" % (BLOCK, blocks_xml))
        else:
            say("  %s's TrainAim (%g, %g, %g); the bag's middle (%.3f, %.3f)" % (BLOCK, aim[0], aim[1], aim[2], bag[0], bag[1]))
            if abs(aim[0] - bag[0]) > 0.03 or abs(aim[2] - bag[1]) > 0.03 or not (BUILT_BAG_BAND[0] <= aim[1] <= BUILT_BAG_BAND[1]):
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
    ap.add_argument("--pictures", default=PICTURES, help="where the previews and the icon go; default: the .glb's folder")
    ap.add_argument("--no-copy", action="store_true", help="build and check, but leave Resources/ and UIAtlases/ alone")
    ap.add_argument("--map-size", type=int, default=MAP_SIZE, help="the maps' size in pixels; default %d" % MAP_SIZE)
    ap.add_argument("--unity", default=UNITY, help="Unity.exe; default: SC_UNITY_EXE, else 2022.3.62f2 under Program Files")
    ap.add_argument("--project", default=PROJECT, help="the shared Unity project; default: SC_UNITY_PROJECT")
    args = ap.parse_args()
    if not args.glb:
        ap.error("no model: pass --glb or set SC_PUNCHINGBAG_GLB")
    if not args.project:
        ap.error("no Unity project: pass --project or set SC_UNITY_PROJECT")
    if args.map_size < 64 or args.map_size > 8192 or args.map_size & (args.map_size - 1):
        ap.error("--map-size must be a power of two from 64 to 8192")
    if not os.path.isfile(args.glb):
        sys.exit("no model at " + args.glb)
    if not os.path.isfile(args.unity):
        sys.exit("no Unity at " + args.unity)
    if not os.path.isdir(args.project):
        sys.exit("no Unity project at " + args.project)

    say("convert")
    dst = os.path.join(args.project, *ASSET_SUB.split("/"))
    os.makedirs(dst, exist_ok=True)
    want = convert(args.glb, dst, args.map_size)
    copy_script(args.project)
    say("tags")
    shared.ensure_tags(args.project)
    say("build")
    out = run_unity(args.unity, args.project)
    say("check")
    ok = check_bundle(out, want["want_min"], want["want_size"], want["want_tris"], os.path.join(REPO, "Config", "blocks.xml"),
                      args.map_size, want)
    if not ok:
        sys.exit("the bundle has problems (above): it was not copied")
    say("pictures")
    icon = None
    for made in pictures(args.project, args.pictures or os.path.dirname(os.path.abspath(args.glb))):
        say("  wrote " + made)
        if os.path.basename(made) == "icon_candidate_160.png":
            icon = made
    if args.no_copy:
        say("built %s (%d bytes); --no-copy, so Resources/ and UIAtlases/ are untouched" % (out, os.path.getsize(out)))
        return
    os.makedirs(os.path.dirname(DEPLOYED), exist_ok=True)
    shutil.copyfile(out, DEPLOYED)
    say("copied -> %s (%d bytes)" % (DEPLOYED, os.path.getsize(DEPLOYED)))
    if icon is None:
        sys.exit("no icon came back from the build: %s was not replaced" % ICON)
    shutil.copyfile(icon, ICON)
    say("copied -> %s" % ICON)


if __name__ == "__main__":     # importable: the round PB1 harness reads the bundle back with check_bundle
    main()
