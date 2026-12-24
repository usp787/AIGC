"""Gives the illustrated heroine a separate mantle and ponytail.

Run with Blender 5.3:
  "C:/Program Files/Blender Foundation/Blender 5.3/blender.exe" -b --factory-startup \
      --python tools/blender/dress_heroine.py -- [--out <dir>] [--preview <dir>]

The AI sculpt fused a short capelet and a curl of hair to the body, so neither can stream behind her as in plate C. This
script takes HeroineSculpt.fbx and
1. cuts the fused ponytail off and closes the skull behind it,
2. makes the costume the same on both sides: below the collar, her right half replaces a mirror image on her left. That
   half carries the glove and the pouch and faces the camera. The generated left hand was a bare lump. The head keeps
   its own two sides, because its paint was fitted to them,
3. drapes a long mantle over the capelet: a bell-shaped sheet pushed outside the body and smoothed, with fluted folds, a
   worn hem and a striped lining, the same on both sides,
4. hangs a high ponytail of overlapping locks from a tie at the crown,
5. adds two chains of joints, Mantle.1 to Mantle.5 under the spine and Hair.1 to Hair.5 under the head, and skins the new
   parts to them. The top of the mantle takes the body's own weights, so it stays on the shoulders.
HunterPoser swings both chains through SwingChain. The old swing joints lose their weights here.

Writes HeroineIllustrated.fbx (the body, one mesh for mantle and hair, and the armature), HeroineTrailing_Lit.png and
HeroineTrailing_Shade.png, by default into game/Assets/_Project/Forest/Heroine/Illustrated/. The body keeps the UVs of
the sculpt, so the maps of paint_heroine_regions.py still fit. The alpha of the lit maps is the share of the rim light:
none on the cloth, because the side of a mantle that hangs behind her counts as one long edge. A second run writes the
same pixels and geometry.
"""
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import paint_heroine_regions as paint  # noqa: E402

OUT = os.path.join(paint.HEROINE, "Illustrated")
SIZE = 1024
LINKS = 5
OLD_SWING = ("Ponytail", "Ponytail.Tip", "Mantle.Back")
COLLAR = 1.452         # her two sides match below this height, just under the shirt collar
BLEND = 0.045          # height over which the neck eases from the mirrored shape into its own

# The mantle, in metres with her facing +X and her left at +Y. The camera looks at her right side, at -Y.
COLUMNS, ROWS = 56, 48
THICKNESS = 0.007
CLEARANCE = 0.012      # between the lining and the body
NECKLINE = 1.425       # above this height the sheet goes under the hair and the collar
HINGE = 1.30           # below this height the cloth leaves the shoulders and follows its joints
MANTLE_HEM = 0.66
# Height, depth behind her, half width, and the angle of both edges, measured from straight back.
BELL = ((1.475, 0.085, 0.085, 84), (1.440, 0.115, 0.140, 85), (1.390, 0.135, 0.195, 85), (1.300, 0.155, 0.220, 80),
        (1.200, 0.205, 0.225, 76), (1.080, 0.262, 0.230, 75), (0.900, 0.315, 0.245, 78), (MANTLE_HEM, 0.375, 0.265, 82))
SKULL = -0.062         # the back of the head behind the fused ponytail
TIE = Vector((-0.072, 0.0, 1.650))
HAIR_LENGTH = 0.58

# Linear RGB (lit, shadow), next to the palette of paint_heroine_regions.py.
LINING = {"cream": ((0.36, 0.285, 0.20), (0.165, 0.125, 0.130)), "red": ((0.23, 0.050, 0.036), (0.095, 0.018, 0.026)),
          "slate": ((0.100, 0.108, 0.130), (0.040, 0.043, 0.065))}
TIE_COLOUR = ((0.17, 0.080, 0.040), (0.056, 0.024, 0.022))
# Where each part lies in the texture: u from, u to, v from, v to.
CLOTH, INNER, HAIR = (0.02, 0.48, 0.42, 0.98), (0.52, 0.98, 0.42, 0.98), (0.02, 0.98, 0.09, 0.38)
BAND = (0.02, 0.98, 0.02, 0.06)


def option(name, default=None):
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    return os.path.abspath(args[args.index(name) + 1]) if name in args else default


def smoothstep(x, a, b):
    t = np.clip((x - a) / (b - a), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def load():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=paint.SCULPT + ".fbx")
    body = next(o for o in bpy.data.objects if o.type == "MESH")
    rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    return body, rig


def weights_of(body):
    """Bone names and the weight of each vertex on each bone."""
    names = [g.name for g in body.vertex_groups]
    table = np.zeros((len(body.data.vertices), len(names)))
    for v in body.data.vertices:
        for g in v.groups:
            table[v.index, g.group] = g.weight
    return names, table


def world(body):
    return np.array([body.matrix_world @ v.co for v in body.data.vertices])


# ----------------------------------------------------------------------------------------------------------------
# The body

def cut_ponytail(body):
    """Deletes the fused ponytail, closes the holes and moves the weight of the old swing joints to their parents."""
    names, table = weights_of(body)
    tail = table[:, names.index("Ponytail")] + table[:, names.index("Ponytail.Tip")]
    mesh = body.data
    uv_name = mesh.uv_layers[0].name
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bm.verts.ensure_lookup_table()
    # The lump hangs in front of a finished skull and neck, so everything behind them goes, whatever its weight.
    gone = set()
    for v in bm.verts:
        x, y, z = body.matrix_world @ v.co
        behind = x < SKULL and abs(y) < 0.12 and 1.42 < z < 1.66
        if tail[v.index] > 0.10 or (behind and tail[v.index] + table[v.index, names.index("Head")] > 0.3):
            gone.add(v.index)
    # A patch of the skull's own hair colours the caps.
    uv = bm.loops.layers.uv[uv_name]
    crown = min((v for v in bm.verts if v.index not in gone), key=lambda v: (body.matrix_world @ v.co - Vector((-0.09, 0.0, 1.70))).length)
    patch = crown.link_loops[0][uv].uv.copy()
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.index in gone], context="VERTS")
    # Drop crumbs that only the ponytail held.
    seen, parts = set(), []
    for v in bm.verts:
        if v in seen:
            continue
        part, stack = [], [v]
        seen.add(v)
        while stack:
            a = stack.pop()
            part.append(a)
            for e in a.link_edges:
                b = e.other_vert(a)
                if b not in seen:
                    seen.add(b)
                    stack.append(b)
        parts.append(part)
    largest = max(parts, key=len)
    crumbs = [v for part in parts if part is not largest and len(part) < 60 for v in part]
    bmesh.ops.delete(bm, geom=crumbs, context="VERTS")
    old = set(bm.faces)
    bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary], sides=0)
    caps = [f for f in bm.faces if f not in old]
    caps = bmesh.ops.triangulate(bm, faces=caps)["faces"]
    for f in caps:
        f.smooth = True
        for loop in f.loops:
            loop[uv].uv = patch
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    for name, parent in (("Ponytail", "Head"), ("Ponytail.Tip", "Head"), ("Mantle.Back", "Spine")):
        source, target = body.vertex_groups[name], body.vertex_groups[parent]
        for v in mesh.vertices:
            w = next((g.weight for g in v.groups if g.group == source.index), 0.0)
            if w > 0.0:
                target.add([v.index], w, "ADD")
        body.vertex_groups.remove(source)
    return len(gone), len(caps)


def mirror_costume(body):
    """Replaces her left half below the collar with a mirror image of the right one: shape, weights and paint."""
    mesh = body.data
    to_local, to_world = body.matrix_world.inverted(), body.matrix_world.copy()
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bm.transform(to_world)
    deform = bm.verts.layers.deform.verify()
    names = [g.name for g in body.vertex_groups]
    other = {k: names.index(n[:-2] + (".R" if n.endswith(".L") else ".L")) for k, n in enumerate(names) if n[-2:] in (".L", ".R")}

    def cut(at, normal):
        geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
        bmesh.ops.bisect_plane(bm, geom=geom, dist=1e-5, plane_co=at, plane_no=normal)

    cut((0, 0, 0), (0, 1, 0))
    cut((0, 0, COLLAR), (0, 0, 1))
    below = [f for f in bm.faces if f.calc_center_median().z < COLLAR]
    left = [f for f in below if f.calc_center_median().y > 0]
    right = [f for f in below if f.calc_center_median().y <= 0]
    bmesh.ops.delete(bm, geom=left, context="FACES")
    # Both halves meet in one line down the middle.
    for v in {v for f in right for v in f.verts}:
        if abs(v.co.y) < 1e-3:
            v.co.y = 0.0
    copy = bmesh.ops.duplicate(bm, geom=right + list({e for f in right for e in f.edges}) + list({v for f in right for v in f.verts}))["geom"]
    faces = [g for g in copy if isinstance(g, bmesh.types.BMFace)]
    verts = [g for g in copy if isinstance(g, bmesh.types.BMVert)]
    for v in verts:
        v.co.y = -v.co.y
        weights = dict(v[deform].items())
        v[deform].clear()
        for k, w in weights.items():
            v[deform][other.get(k, k)] = w
    bmesh.ops.reverse_faces(bm, faces=faces)
    # The left side of the neck above the cut eases into the mirrored shape under it.
    ring = sorted({v for v in verts if abs(v.co.z - COLLAR) < 1e-4}, key=lambda v: v.index)
    points = np.array([v.co for v in ring])
    new = set(verts)
    for v in bm.verts:
        if v in new or v.co.y <= 1e-4 or not COLLAR - 1e-4 <= v.co.z < COLLAR + BLEND:
            continue
        gap = points - np.array(v.co)
        gap[:, 2] = 0.0
        near = gap[np.linalg.norm(gap, axis=1).argmin()]
        if np.linalg.norm(near) < 0.03:
            v.co += Vector(near) * (1.0 - float(smoothstep(np.array(v.co.z), COLLAR, COLLAR + BLEND)))
    bmesh.ops.remove_doubles(bm, verts=[v for v in bm.verts if v.is_boundary], dist=2.5e-3)
    bm.transform(to_local)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
    for f in bm.faces:
        f.smooth = True
    left_open = sum(1 for e in bm.edges if e.is_boundary)
    bm.normal_update()
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    return len(faces), left_open


# ----------------------------------------------------------------------------------------------------------------
# The mantle

def bell(column, z):
    """Point of the undraped bell at a column from 0 (near edge) to 1 (far edge) and a height, and its angle."""
    heights = [b[0] for b in BELL][::-1]
    depth, width, edge = (np.interp(z, heights, [b[k] for b in BELL][::-1]) for k in range(1, 4))
    a = math.radians(edge * (2.0 * column - 1.0))
    return np.array([-0.02 - depth * math.cos(a), width * math.sin(a), z]), a


def flute(column, drop):
    """Height of the folds across the cloth, -1 to 1, the same on both sides of the middle."""
    side = np.abs(np.asarray(column) - 0.5)
    return 0.62 * np.cos(side * 27.0 + 0.5) + 0.38 * np.cos(side * 43.0 + 2.0 + np.asarray(drop) * 1.6)


def folds(column, drop):
    """Outward push of the fluted folds. They start at the shoulder blades and deepen toward the hem."""
    return 0.034 * float(smoothstep(np.array(drop), 0.10, 1.0)) * float(flute(column, drop))


def drape(body):
    """The outer face of the mantle as a grid of points, rows from the neck down."""
    grid = np.zeros((ROWS + 1, COLUMNS + 1, 3))
    outward = np.zeros_like(grid)
    rng = np.random.default_rng(11)
    ragged = np.convolve(rng.uniform(-1, 1, COLUMNS + 9), np.ones(3) / 3, "same")[4:4 + COLUMNS + 1]
    ragged = (ragged + ragged[::-1]) * 0.75
    for i in range(COLUMNS + 1):
        c = i / COLUMNS
        _, a = bell(c, MANTLE_HEM)
        hem = MANTLE_HEM - 0.03 + 0.10 * abs(math.sin(a)) ** 3 + 0.022 * ragged[i]
        # A short tear on each side, as in the plate.
        hem += 0.05 * max(0.0, 1.0 - abs(abs(c - 0.5) - 0.205) / 0.032)
        top = BELL[0][0] - 0.012 * abs(math.sin(a))
        for j in range(ROWS + 1):
            s = j / ROWS
            z = top + (hem - top) * (0.55 * s + 0.45 * s * s)
            point, a = bell(c, z)
            drop = np.clip((HINGE + 0.06 - z) / (HINGE - MANTLE_HEM), 0.0, 1.0)
            out = np.array([-math.cos(a), math.sin(a), 0.0])
            grid[j, i] = point + out * folds(c, drop)
            outward[j, i] = out

    # Keep the sheet outside the torso, the capelet and the hips. The arms and legs move out of the way, so they do
    # not count, except where the capelet lies over the shoulders.
    names, table = weights_of(body)
    points = world(body)
    limb = table[:, [k for k, n in enumerate(names) if n.startswith(("Forearm", "Hand", "Shin", "Boot"))]].sum(1)
    arm = table[:, [k for k, n in enumerate(names) if n.startswith("UpperArm")]].sum(1)
    loose = (limb > 0.2) | ((arm > 0.2) & (points[:, 2] < 1.30)) | ((np.abs(points[:, 1]) > 0.17) & (points[:, 2] < 1.27))
    faces = [tuple(p.vertices) for p in body.data.polygons if not loose[list(p.vertices)].any()]
    tree = BVHTree.FromPolygons([Vector(p) for p in points], faces)
    needed = np.zeros(grid.shape[:2])
    for j in range(ROWS + 1):
        for i in range(COLUMNS + 1):
            # The neckline tucks in between the collar and the capelet, so it is not pushed over the shoulder.
            if grid[j, i, 2] > NECKLINE:
                continue
            out = Vector(outward[j, i])
            hit = tree.ray_cast(Vector(grid[j, i]) + out * 0.30, -out, 0.30)[0]
            if hit is not None:
                needed[j, i] = max(0.0, 0.30 - (Vector(grid[j, i]) + out * 0.30 - hit).length + CLEARANCE)
    # Spread each push over its neighbours, so the sheet bridges bumps instead of copying them.
    push = needed.copy()
    for _ in range(40):
        smooth = push.copy()
        smooth[1:-1] = (push[:-2] + 2 * push[1:-1] + push[2:]) / 4
        smooth[:, 1:-1] = (smooth[:, :-2] + 2 * smooth[:, 1:-1] + smooth[:, 2:]) / 4
        push = np.maximum(smooth, needed)
    push = np.maximum(push, push[:, ::-1])
    return grid + outward * push[:, :, None]


def sheet(grid, region_out, region_in):
    """A closed thin shell from a grid: outer face, lining and edges. Returns vertices, faces and one UV per corner."""
    rows, columns = grid.shape[0], grid.shape[1]
    du = np.gradient(grid, axis=1)
    dv = np.gradient(grid, axis=0)
    normal = np.cross(dv, du)
    normal /= np.maximum(np.linalg.norm(normal, axis=2, keepdims=True), 1e-9)
    # Rows run down and columns from the near side to the far one, so this points away from her.
    back = grid[rows // 2, columns // 2]
    if np.dot(normal[rows // 2, columns // 2], back - np.array([0, 0, back[2]])) < 0:
        normal = -normal
    verts = np.concatenate([grid.reshape(-1, 3), (grid - normal * THICKNESS).reshape(-1, 3)])
    n = rows * columns

    def place(region, i, j):
        u0, u1, v0, v1 = region
        return u0 + (u1 - u0) * i / (columns - 1), v1 - (v1 - v0) * j / (rows - 1)

    faces, uvs = [], []

    def add(corners, region):
        faces.append(tuple(side * n + j * columns + i for side, i, j in corners))
        uvs.append([place(region, i, j) for _, i, j in corners])

    for j in range(rows - 1):
        for i in range(columns - 1):
            add([(0, i, j), (0, i, j + 1), (0, i + 1, j + 1), (0, i + 1, j)], region_out)
            add([(1, i, j), (1, i + 1, j), (1, i + 1, j + 1), (1, i, j + 1)], region_in)
    for j in range(rows - 1):
        for i, flip in ((0, False), (columns - 1, True)):
            corners = [(0, i, j), (1, i, j), (1, i, j + 1), (0, i, j + 1)]
            add(corners[::-1] if flip else corners, region_out)
    for i in range(columns - 1):
        for j, flip in ((0, True), (rows - 1, False)):
            corners = [(0, i, j), (1, i, j), (1, i + 1, j), (0, i + 1, j)]
            add(corners[::-1] if flip else corners, region_out)
    return verts, faces, uvs


# ----------------------------------------------------------------------------------------------------------------
# The ponytail

def hair_spine(s):
    """Centre line of the hanging ponytail: out from the tie, over in an arc and down, with a flick at the end."""
    out = 0.115 * float(smoothstep(np.array(s), 0.0, 0.34)) + 0.020 * math.sin(s * 6.0) * s
    down = 0.030 * math.sin(min(s / 0.22, 1.0) * math.pi) - (HAIR_LENGTH - 0.07) * max(0.0, s - 0.06) ** 1.05
    flick = 0.075 * max(0.0, s - 0.62) ** 1.5 / 0.38 ** 1.5
    return TIE + Vector((-out - flick - 0.045 * s, 0.0, down))


def locks():
    """The ponytail: one full lock in the middle and tapering ones around it that leave it toward the end."""
    verts, faces, uvs = [], [], []
    rng = np.random.default_rng(4)
    u0, u1, v0, v1 = HAIR
    specs = [(0.0, 0.0, 1.0, 0.052, 0.0)]
    for k in range(9):
        a = math.tau * k / 9 + 0.3
        specs.append((math.cos(a) * 0.030, math.sin(a) * 0.030, rng.uniform(0.70, 1.06), rng.uniform(0.024, 0.036), rng.uniform(-0.5, 0.5)))
    around, along = 9, 30
    for index, (dx, dy, length, radius, phase) in enumerate(specs):
        base = len(verts)
        for j in range(along + 1):
            s = j / along
            t = s * length
            centre = hair_spine(t)
            ahead, behind = hair_spine(t + 0.02), hair_spine(max(t - 0.02, 0.0))
            tangent = (ahead - behind).normalized()
            across = Vector((0.0, 1.0, 0.0))
            over = tangent.cross(across).normalized()
            spread = float(smoothstep(np.array(s), 0.0, 0.25)) * (1.0 + 0.7 * s) + 0.25
            wave = 0.016 * math.sin(s * 9.0 + phase * 6.0) * s
            centre = centre + over * (dx * spread + wave) + across * (dy * spread * 1.1 + 0.012 * math.sin(s * 7.0 + phase * 9.0) * s)
            swell = math.sin(min(1.0, s / 0.35 * 0.72 + 0.28) * math.pi / 2)
            r = radius * swell * (1.0 - s ** 2.2) ** 0.8 + 0.0015
            for q in range(around):
                b = math.tau * q / around
                ridge = 1.0 + 0.10 * math.cos(3 * b + index)
                verts.append(centre + across * (math.cos(b) * r * ridge) + over * (math.sin(b) * r * 0.86 * ridge))
        u_at, u_wide = u0 + (u1 - u0) * index / len(specs), (u1 - u0) / len(specs)
        for j in range(along):
            for q in range(around):
                n = (q + 1) % around
                faces.append((base + j * around + q, base + j * around + n, base + (j + 1) * around + n, base + (j + 1) * around + q))
                strip = [(q, j), (q + 1, j), (q + 1, j + 1), (q, j + 1)]
                uvs.append([(u_at + u_wide * (0.06 + 0.88 * a / around), v1 - (v1 - v0) * b / along) for a, b in strip])
        for ring, centre_uv in ((0, v1), (along, v0)):  # flat ends, hidden in the tie and too small to see
            loop = [base + ring * around + q for q in range(around)]
            faces.append(tuple(loop[::-1] if ring == 0 else loop))
            uvs.append([(u_at + u_wide * 0.5, centre_uv)] * around)
    # A leather tie holds the locks at the crown.
    base = len(verts)
    around, along = 14, 6
    axis = (hair_spine(0.10) - hair_spine(0.0)).normalized()
    across = Vector((0.0, 1.0, 0.0))
    over = axis.cross(across).normalized()
    for j in range(along + 1):
        s = j / along
        r = 0.038 + 0.009 * math.sin(s * math.pi)
        centre = TIE + axis * (-0.012 + 0.036 * s)
        for q in range(around):
            b = math.tau * q / around
            verts.append(centre + across * math.cos(b) * r + over * math.sin(b) * r)
    for j in range(along):
        for q in range(around):
            n = (q + 1) % around
            faces.append((base + j * around + q, base + j * around + n, base + (j + 1) * around + n, base + (j + 1) * around + q))
            uvs.append([(BAND[0] + (BAND[1] - BAND[0]) * a / around, BAND[2] + (BAND[3] - BAND[2]) * b / along)
                        for a, b in ((q, j), (q + 1, j), (q + 1, j + 1), (q, j + 1))])
    for ring in (0, along):
        loop = [base + ring * around + q for q in range(around)]
        faces.append(tuple(loop[::-1] if ring == 0 else loop))
        uvs.append([(BAND[0], BAND[2])] * around)
    return np.array([tuple(v) for v in verts]), faces, uvs


# ----------------------------------------------------------------------------------------------------------------
# Joints, weights and the combined mesh

def chain_points():
    """Head of every joint in both chains, and the end of the last one."""
    step = (HINGE - MANTLE_HEM) / LINKS
    mantle = [Vector((-0.115 - 0.20 * (k / LINKS) ** 0.9, 0.0, HINGE - step * k)) for k in range(LINKS + 1)]
    hair = [hair_spine(k / LINKS) for k in range(LINKS + 1)]
    return {"Mantle": mantle, "Hair": hair}


def add_chains(rig, chains):
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    bones = rig.data.edit_bones
    for name in OLD_SWING:
        bones.remove(bones[name])
    to_rig = rig.matrix_world.inverted()
    for chain, parent in (("Mantle", "Spine"), ("Hair", "Head")):
        for k in range(LINKS):
            b = bones.new(f"{chain}.{k + 1}")
            b.head, b.tail = to_rig @ chains[chain][k], to_rig @ chains[chain][k + 1]
            b.roll, b.use_connect, b.parent = 0.0, False, bones[parent]
            parent = b.name
    bpy.ops.object.mode_set(mode="OBJECT")


def link_weights(position):
    """Weights on the links of a chain for a position along it, where 0 is the first joint and LINKS the end."""
    p = np.clip(position - 0.5, 0.0, LINKS - 1.0)
    low = np.minimum(p.astype(int), LINKS - 2)
    blend = p - low
    table = np.zeros((len(position), LINKS))
    table[np.arange(len(position)), low] = 1.0 - blend
    table[np.arange(len(position)), low + 1] = blend
    return table


def mantle_weights(verts, body):
    """The mantle's top moves with the body surface under it, and below the hinge its joints take over."""
    names, table = weights_of(body)
    points = world(body)
    # Average over a patch of the capelet, so single vertices of the arm do not pull creases into the sheet.
    near = np.zeros((len(verts), len(names)))
    for i, v in enumerate(verts):
        d = np.linalg.norm(points - v, axis=1)
        close = np.argpartition(d, 40)[:40]
        w = np.exp(-(d[close] / 0.05) ** 2) + 1e-9
        near[i] = (table[close] * w[:, None]).sum(0) / w.sum()
    keep = np.array([n in ("Spine", "Neck", "UpperArm.L", "UpperArm.R") for n in names])
    near *= keep
    # The arms may lift the shoulders of the mantle a little, but not carry it away.
    for k, n in enumerate(names):
        if n.startswith("UpperArm"):
            near[:, k] *= 0.45
    near[:, names.index("Spine")] += np.maximum(1.0 - near.sum(1), 0.0)
    near /= near.sum(1, keepdims=True)
    free = smoothstep(HINGE + 0.05 - verts[:, 2], 0.0, 0.11)[:, None]
    links = link_weights((HINGE - verts[:, 2]) / (HINGE - MANTLE_HEM) * LINKS)
    out = {n: near[:, k] * (1.0 - free[:, 0]) for k, n in enumerate(names) if keep[k]}
    out.update({f"Mantle.{k + 1}": links[:, k] * free[:, 0] for k in range(LINKS)})
    return out


def hair_weights(verts):
    samples = np.array([tuple(hair_spine(s)) for s in np.linspace(0, 1, 201)])
    along = np.array([np.linalg.norm(samples - v, axis=1).argmin() / 200 for v in verts])
    free = smoothstep(along, 0.02, 0.16)
    links = link_weights(along * LINKS)
    out = {f"Hair.{k + 1}": links[:, k] * free for k in range(LINKS)}
    out["Head"] = 1.0 - free
    return out


def build_parts(rig, pieces):
    """One mesh from (vertices, faces, UVs, weights) pieces, skinned to the rig."""
    verts, faces, uvs, weights = [], [], [], {}
    for v, f, uv, w in pieces:
        base = len(verts)
        verts += [tuple(p) for p in v]
        faces += [tuple(base + i for i in face) for face in f]
        uvs += uv
        for name, values in w.items():
            weights.setdefault(name, []).extend((base + i, x) for i, x in enumerate(values) if x > 1e-3)
    mesh = bpy.data.meshes.new("HeroineTrailing")
    mesh.from_pydata(verts, [], faces)
    layer = mesh.uv_layers.new(name="UVMap")
    layer.data.foreach_set("uv", np.array([c for face in uvs for c in face], np.float32).ravel())
    mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
    part = bpy.data.objects.new("HeroineTrailing", mesh)
    bpy.context.scene.collection.objects.link(part)
    bm = bmesh.new()
    bm.from_mesh(mesh)
    # The locks and the tie are separate closed shells, so each can be turned the right way round.
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    for name, entries in weights.items():
        group = part.vertex_groups.new(name=name)
        for i, w in entries:
            group.add([i], float(w), "REPLACE")
    part.parent = rig
    part.matrix_parent_inverse = rig.matrix_world.inverted()
    part.modifiers.new("Armature", "ARMATURE").object = rig
    bpy.ops.object.select_all(action="DESELECT")
    part.select_set(True)
    bpy.context.view_layer.objects.active = part
    bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
    bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)
    return part


# ----------------------------------------------------------------------------------------------------------------
# Textures

def paint_maps(out_dir):
    """Flat drawn colours: red cloth with darker valleys and a worn edge, a striped lining and hair with strands."""
    y, x = np.mgrid[0:SIZE, 0:SIZE]
    u, v = (x + 0.5) / SIZE, (y + 0.5) / SIZE
    rng = np.random.default_rng(23)
    lit, shade = np.zeros((SIZE, SIZE, 3)), np.zeros((SIZE, SIZE, 3))

    def fill(mask, colours, value):
        for image, colour in zip((lit, shade), colours):
            image[mask] = np.array(colour) * value[mask][:, None]

    def inside(region, pad=0.018):
        return (u > region[0] - pad) & (u < region[1] + pad) & (v > region[2] - pad) & (v < region[3] + pad)

    def local(region):
        return (u - region[0]) / (region[1] - region[0]), (region[3] - v) / (region[3] - region[2])

    def noise(scale_x, scale_y, seed):
        """Smooth random field over the texture, stretched along v."""
        coarse = np.random.default_rng(seed).uniform(-1, 1, (scale_y + 3, scale_x + 3))
        fx, fy = u * scale_x, v * scale_y
        ix, iy = fx.astype(int), fy.astype(int)
        tx, ty = smoothstep(fx - ix, 0, 1), smoothstep(fy - iy, 0, 1)
        a = coarse[iy, ix] * (1 - tx) + coarse[iy, ix + 1] * tx
        b = coarse[iy + 1, ix] * (1 - tx) + coarse[iy + 1, ix + 1] * tx
        return a * (1 - ty) + b * ty

    # Valleys of the folds are darker, as a painter would place them, and brush marks run down the cloth.
    c, d = local(CLOTH)
    wave = flute(c, d)
    valley = smoothstep(-wave, 0.25, 0.95) * smoothstep(d, 0.18, 0.75)
    value = 1.0 - 0.30 * valley + 0.05 * noise(90, 9, 1) + 0.05 * noise(14, 10, 2)
    value *= 1.0 - 0.24 * smoothstep(d + 0.03 * noise(60, 6, 3), 0.90, 0.99)
    fill(inside(CLOTH), paint.PALETTE["mantle"], value)

    c, d = local(INNER)
    stripes = (c * 26.0) % 4.0
    value = 0.96 + 0.05 * noise(90, 9, 4) - 0.20 * smoothstep(-wave, 0.25, 0.95)
    region = inside(INNER)
    for name, low, high in (("cream", 0.0, 1.5), ("red", 1.5, 2.3), ("cream", 2.3, 3.2), ("slate", 3.2, 4.0)):
        fill(region & (stripes >= low) & (stripes < high), LINING[name], value)

    c, d = local(HAIR)
    strands = 0.10 * noise(260, 5, 5) + 0.09 * noise(90, 4, 6) + 0.05 * noise(30, 6, 7)
    value = 1.02 + strands - 0.16 * smoothstep(d, 0.0, -0.02) + 0.18 * smoothstep(d, 0.55, 1.0)
    fill(inside(HAIR), paint.PALETTE["hair"], value)
    fill(inside(BAND, 0.012), TIE_COLOUR, 1.0 + 0.10 * noise(120, 4, 8))
    rim = np.where(v < (HAIR[3] + CLOTH[2]) / 2, 1.0, 0.0)
    paint.write(os.path.join(out_dir, "HeroineTrailing_Lit.png"), lit, rim)
    paint.write(os.path.join(out_dir, "HeroineTrailing_Shade.png"), shade)


def export(path, objects, rig):
    for o in objects:
        o.data.materials.clear()
    bpy.ops.object.select_all(action="DESELECT")
    for o in (*objects, rig):
        o.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", object_types={"ARMATURE", "MESH"},
                             use_armature_deform_only=True, add_leaf_bones=False, bake_anim=False,
                             mesh_smooth_type="FACE", path_mode="STRIP", embed_textures=False)


def main():
    out_dir = option("--out", OUT)
    os.makedirs(out_dir, exist_ok=True)
    body, rig = load()
    gone, caps = cut_ponytail(body)
    mirrored, loose = mirror_costume(body)
    body.name = body.data.name = "HeroineIllustratedBody"
    grid = drape(body)
    verts, faces, uvs = sheet(grid, CLOTH, INNER)
    cloth = (verts, faces, uvs, mantle_weights(verts, body))
    verts, faces, uvs = locks()
    hair = (verts, faces, uvs, hair_weights(verts))
    chains = chain_points()
    add_chains(rig, chains)
    part = build_parts(rig, (cloth, hair))
    paint_maps(out_dir)
    preview = option("--preview")
    if preview:
        import preview_illustrated
        preview_illustrated.heroine(preview, body, part, rig, out_dir)
    export(os.path.join(out_dir, "HeroineIllustrated.fbx"), (body, part), rig)
    print(f"[dress] ponytail vertices cut {gone}, cap triangles {caps}, mirrored faces {mirrored}, open edges {loose}, "
          f"mantle and hair {sum(len(p.vertices) - 2 for p in part.data.polygons)} triangles, "
          f"body {sum(len(p.vertices) - 2 for p in body.data.polygons)} triangles")


if __name__ == "__main__":
    main()
