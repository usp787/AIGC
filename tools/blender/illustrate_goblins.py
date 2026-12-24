"""Gives both goblins one drawn skin each, to match the heroine's illustrated look.

Run with Blender 5.3:
  "C:/Program Files/Blender Foundation/Blender 5.3/blender.exe" -b --factory-startup \
      --python tools/blender/illustrate_goblins.py -- [--only GoblinBlade|GoblinArcher] [--out <dir>] [--preview <dir>]

The goblins of art/blender/phase3b_*_goblins.py are separate rigid parts in flat colours, so every joint shows a gap and
the ink line would circle each ball and tube. For each goblin this script
1. imports the game's model and opens the arms a little, so they do not melt into the ribs,
2. fuses the skin parts with some extra muscle, brow and cheek volumes into one smooth surface,
3. skins it to joints with the names and places of the model's own, blending at the knees, elbows and shoulders,
4. adds the clothes, straps, wraps, eyes and teeth as they are, each on its joint, and closes the arms again,
5. unwraps the result and paints a lit and a shadow map: olive skin with warm ears, nose, knuckles and knees, ribs,
   occlusion in the creases and worn cloth edges.
The weapons stay separate in the game, because the attack warning colours them. The strip of flat colours at the bottom
of the maps is for them, in the order of SWATCHES. GoblinIllustrated.cs reads that order from swatches.json.

Colours and forms follow the agy-neon-03 turnarounds, which were looked at only. No image pixels are used.
Writes <name>Illustrated.fbx, <name>_Lit.png and <name>_Shade.png, by default into game/Assets/_Project/Forest/Goblins/.
A second run writes the same pixels and geometry.
"""
import json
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

REPO = paint.REPO
MODELS = os.path.join(REPO, "game", "Assets", "_Project", "Forest", "Models")
OUT = os.path.join(REPO, "game", "Assets", "_Project", "Forest", "Goblins")
SIZE = 1024
VOXEL = 0.0052
SKIN_TRIANGLES = 16000
OPEN_ARMS = 38.0       # degrees the arms open while the skin is fused
STRIP = 0.06           # share of the maps kept for the flat colours of the weapons
SKIN = "GoblinOlive"
GOBLINS = {"GoblinBlade": ("GoblinBladeNeon", ("Cleaver",)), "GoblinArcher": ("GoblinArcherOpus", ("Bow", "NockedArrow"))}

# Linear RGB (lit, shadow) per material of the models. The value order matters: bright skin, mid cloth, dark leather.
COLOURS = {
    "GoblinOlive": ((0.270, 0.305, 0.130), (0.076, 0.108, 0.076)),
    "GoblinWrap": ((0.250, 0.180, 0.115), (0.082, 0.058, 0.056)),
    "GoblinStrap": ((0.160, 0.078, 0.042), (0.052, 0.025, 0.024)),
    "Rope": ((0.340, 0.250, 0.125), (0.118, 0.080, 0.058)),
    "Shade": ((0.070, 0.024, 0.022), (0.030, 0.011, 0.014)),
    "Bone": ((0.660, 0.590, 0.440), (0.270, 0.245, 0.240)),
    "GoblinEye": ((1.000, 0.640, 0.090), (0.900, 0.520, 0.070)),
    "Iron": ((0.150, 0.155, 0.170), (0.046, 0.050, 0.068)),
    "IronEdge": ((0.620, 0.660, 0.690), (0.215, 0.250, 0.320)),
    "Bow": ((0.215, 0.110, 0.048), (0.070, 0.034, 0.026)),
    "String": ((0.560, 0.500, 0.360), (0.260, 0.235, 0.200)),
    "Fletch": ((0.360, 0.062, 0.042), (0.130, 0.020, 0.028)),
    "Flint": ((0.230, 0.225, 0.225), (0.078, 0.080, 0.095)),
}
SWATCHES = list(COLOURS)
WARM = ((0.430, 0.190, 0.105), (0.155, 0.062, 0.066))

# Extra volumes under the skin: joint, offset from it and radii, in metres (forward, left, up). Both sides get the ones
# with a side of 1. They give the two-tone shading something to draw.
VOLUMES = [
    ("Spine", (0.082, 0.058, 0.235), (0.036, 0.056, 0.040), 1), ("Spine", (-0.040, 0.075, 0.300), (0.062, 0.062, 0.046), 1),
    ("Spine", (0.050, 0.000, 0.060), (0.066, 0.095, 0.075), 0), ("Spine", (-0.070, 0.070, 0.190), (0.050, 0.058, 0.075), 1),
    ("UpperArm", (0.020, 0.000, -0.105), (0.032, 0.032, 0.062), 1), ("UpperArm", (-0.022, 0.000, -0.125), (0.030, 0.032, 0.066), 1),
    ("Forearm", (0.006, 0.000, -0.050), (0.046, 0.043, 0.060), 1), ("Thigh", (0.022, 0.000, -0.110), (0.048, 0.050, 0.095), 1),
    ("Shin", (-0.024, 0.000, -0.085), (0.036, 0.038, 0.074), 1), ("Shin", (0.030, 0.000, -0.002), (0.028, 0.034, 0.036), 1),
    ("Head", (0.200, 0.056, 0.086), (0.034, 0.030, 0.022), 1), ("Head", (0.214, 0.036, 0.156), (0.027, 0.044, 0.014), 1),
    ("Head", (0.268, 0.000, 0.092), (0.026, 0.021, 0.024), 0), ("Head", (0.180, 0.000, 0.012), (0.056, 0.058, 0.034), 0),
]


def option(name, default=None):
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    return args[args.index(name) + 1] if name in args else default


def smoothstep(x, a, b):
    t = np.clip((x - a) / (b - a), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


# ----------------------------------------------------------------------------------------------------------------
# Reading the model

def load(model):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.join(MODELS, model + ".fbx"))
    bpy.context.view_layer.update()
    return {o.name: o for o in bpy.data.objects}


def is_under(obj, names):
    while obj is not None:
        if obj.name in names:
            return True
        obj = obj.parent
    return False


def world_faces(obj, keep):
    """Vertices in the world, faces and material names of the faces whose material passes the test."""
    mesh = obj.data
    names = [m.name.split(".")[0] if m else "" for m in mesh.materials] or [""]
    faces = [(tuple(p.vertices), names[p.material_index], p.use_smooth) for p in mesh.polygons if keep(names[p.material_index])]
    used = sorted({i for f, _, _ in faces for i in f})
    index = {v: k for k, v in enumerate(used)}
    points = [obj.matrix_world @ mesh.vertices[i].co for i in used]
    flip = obj.matrix_world.determinant() < 0
    turned = [(tuple(index[i] for i in (f[::-1] if flip else f)), m, s) for f, m, s in faces]
    return points, turned


def ellipsoid(centre, radii, segments=16, rings=10):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segments, v_segments=rings, radius=1.0)
    points = [Vector(centre) + Vector((v.co.x * radii[0], v.co.y * radii[1], v.co.z * radii[2])) for v in bm.verts]
    faces = [tuple(v.index for v in f.verts) for f in bm.faces]
    bm.free()
    return points, faces


def open_arms(objects, degrees):
    for side, sign in (("L", 1.0), ("R", -1.0)):
        arm = objects[f"UpperArm.{side}"]
        pivot = arm.matrix_world.translation.copy()
        turn = Matrix.Translation(pivot) @ Matrix.Rotation(math.radians(sign * degrees), 4, "X") @ Matrix.Translation(-pivot)
        arm.matrix_world = turn @ arm.matrix_world
    bpy.context.view_layer.update()


# ----------------------------------------------------------------------------------------------------------------
# The skin

def fuse_skin(objects, joints):
    """One smooth surface from all skin parts and the extra volumes. Returns its mesh and the source parts by joint."""
    points, faces, parts = [], [], {}

    def add(joint, p, f):
        base = len(points)
        points.extend(p)
        faces.extend(tuple(base + i for i in face) for face in f)
        known = parts.setdefault(joint, ([], []))
        offset = len(known[0])
        known[0].extend(p)
        known[1].extend(tuple(offset + i for i in face) for face in f)

    for joint in joints:
        obj = objects[joint]
        if obj.type == "MESH":
            p, f = world_faces(obj, lambda m: m == SKIN)
            if f:
                add(joint, p, [face for face, _, _ in f])
    for name, offset, radii, both in VOLUMES:
        for side, sign in ((".L", 1.0), (".R", -1.0)) if name in ("UpperArm", "Forearm", "Thigh", "Shin") else (("", 1.0), ("", -1.0)):
            if not both and sign < 0:
                continue
            joint = name + side
            p, f = ellipsoid((offset[0], offset[1] * (1.0 if side else sign), offset[2]), radii)
            # The offset follows the joint, so the volumes of the open arms open with them.
            frame = objects[joint].matrix_world @ joints[joint].inverted()
            origin = joints[joint].translation
            add(joint, [frame @ (origin + q) for q in p], f)

    mesh = bpy.data.meshes.new("Skin")
    mesh.from_pydata(points, [], faces)
    skin = bpy.data.objects.new("Skin", mesh)
    bpy.context.scene.collection.objects.link(skin)
    bpy.context.view_layer.objects.active = skin
    remesh = skin.modifiers.new("Fuse", "REMESH")
    remesh.mode, remesh.voxel_size = "VOXEL", VOXEL
    smooth = skin.modifiers.new("Smooth", "SMOOTH")
    smooth.factor, smooth.iterations = 0.5, 9
    bpy.context.view_layer.update()
    count = len(skin.evaluated_get(bpy.context.evaluated_depsgraph_get()).data.polygons) * 2
    reduce = skin.modifiers.new("Reduce", "DECIMATE")
    reduce.ratio = min(1.0, SKIN_TRIANGLES / count)
    evaluated = skin.evaluated_get(bpy.context.evaluated_depsgraph_get())
    result = bpy.data.meshes.new_from_object(evaluated)
    bpy.data.objects.remove(skin)
    return result, parts


def skin_weights(mesh, parts):
    """Weight of each vertex on each joint, from how close the joint's own part is, softened over the surface."""
    names = list(parts)
    points = [v.co.copy() for v in mesh.vertices]
    distance = np.zeros((len(points), len(names)))
    for k, name in enumerate(names):
        tree = BVHTree.FromPolygons(*parts[name])
        for i, p in enumerate(points):
            distance[i, k] = tree.find_nearest(p)[3]
    closest = distance.min(1, keepdims=True)
    weight = np.exp(-((distance - closest) / 0.014) ** 2)
    weight[weight < 0.02] = 0.0
    weight /= weight.sum(1, keepdims=True)
    edges = np.array([tuple(e.vertices) for e in mesh.edges])
    degree = np.maximum(np.bincount(edges.ravel(), minlength=len(points)), 1)[:, None]
    weight = paint.spread(weight, edges, degree, 0.4, 9)
    # Four bones a vertex, like the import setting.
    weakest = np.argsort(weight, axis=1)[:, :-4]
    np.put_along_axis(weight, weakest, 0.0, axis=1)
    return names, weight / weight.sum(1, keepdims=True)


def occlusion(points, normals, tree, rays=40, reach=0.16):
    """Share of the sky each point sees, from fixed directions, so creases can be painted darker."""
    golden = math.pi * (3.0 - math.sqrt(5.0))
    directions = [Vector((math.cos(golden * k) * math.sqrt(1 - z * z), math.sin(golden * k) * math.sqrt(1 - z * z), z))
                  for k, z in enumerate(np.linspace(0.98, -0.98, rays))]
    out = np.zeros(len(points))
    for i, (p, n) in enumerate(zip(points, normals)):
        start = p + n * 0.004
        total = seen = 0.0
        for d in directions:
            c = d.dot(n)
            if c <= 0.05:
                continue
            total += c
            hit = tree.ray_cast(start, d, reach)[3]
            seen += c if hit is None else c * (hit / reach) ** 1.5
        out[i] = seen / total if total else 1.0
    return out


# ----------------------------------------------------------------------------------------------------------------
# Building the skinned mesh

def build(name, model, weapons):
    objects = load(model)
    body = [n for n, o in objects.items() if not is_under(o, weapons) and n != model]
    rest = {n: objects[n].matrix_world.copy() for n in body}
    parent = {n: objects[n].parent.name if objects[n].parent and objects[n].parent.name in rest else None for n in body}
    open_arms(objects, OPEN_ARMS)
    joints = {n: Matrix.Translation(rest[n].translation) @ rest[n].to_3x3().to_4x4() for n in body}
    skin, parts = fuse_skin(objects, joints)
    names, weight = skin_weights(skin, parts)

    # Close the arms again: every vertex goes back with the joints it follows.
    back = {n: rest[n] @ objects[n].matrix_world.inverted() for n in names}
    points = np.array([v.co for v in skin.vertices])
    closed = np.zeros_like(points)
    for k, n in enumerate(names):
        m = np.array(back[n])
        closed += weight[:, k:k + 1] * (points @ m[:3, :3].T + m[:3, 3])
    all_points = [tuple(p) for p in closed]
    all_faces = [tuple(p.vertices) for p in skin.polygons]
    materials, smooth = [SKIN] * len(all_faces), [True] * len(all_faces)
    table = {n: [(i, w) for i, w in enumerate(weight[:, k]) if w > 1e-3] for k, n in enumerate(names)}

    open_arms(objects, -OPEN_ARMS)
    for n in body:
        if objects[n].type != "MESH":
            continue
        p, f = world_faces(objects[n], lambda m: m != SKIN)
        if not f:
            continue
        base = len(all_points)
        if any(m == "GoblinEye" for _, m, _ in f):
            p = grow_eyes(p, f)
        all_points += [tuple(q) for q in p]
        all_faces += [tuple(base + i for i in face) for face, _, _ in f]
        materials += [m for _, m, _ in f]
        smooth += [s for _, _, s in f]
        table.setdefault(n, []).extend((base + i, 1.0) for i in range(len(p)))

    mesh = bpy.data.meshes.new(name + "Skin")
    mesh.from_pydata(all_points, [], all_faces)
    mesh.polygons.foreach_set("use_smooth", smooth)
    order = sorted(set(materials))
    for m in order:
        mesh.materials.append(bpy.data.materials.new("Paint " + m))
    mesh.polygons.foreach_set("material_index", [order.index(m) for m in materials])
    mesh.update()
    for o in list(objects.values()):
        bpy.data.objects.remove(o)
    obj = bpy.data.objects.new(name + "Skin", mesh)
    bpy.context.scene.collection.objects.link(obj)
    for n, entries in table.items():
        group = obj.vertex_groups.new(name=n)
        for i, w in entries:
            group.add([i], float(w), "REPLACE")
    rig = build_rig(name, body, rest, parent)
    obj.parent = rig
    obj.modifiers.new("Armature", "ARMATURE").object = rig
    unwrap(obj)
    return obj, rig, order, {n: rest[n].translation.copy() for n in body}


def grow_eyes(points, faces):
    """Bigger eyes than the model's, which vanish at the size of the game."""
    points = [p.copy() for p in points]
    eyes = {i for f, m, _ in faces if m == "GoblinEye" for i in f}
    for sign in (1.0, -1.0):
        side = [i for i in eyes if points[i].y * sign > 0]
        centre = sum((points[i] for i in side), Vector()) / len(side)
        for i in side:
            points[i] = centre + Vector((0.004, 0.004 * sign, 0.0)) + (points[i] - centre) * 1.45
    return points


def build_rig(name, body, rest, parent):
    data = bpy.data.armatures.new(name + "Rig")
    rig = bpy.data.objects.new(name + "Rig", data)
    bpy.context.scene.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    for n in body:
        bone = data.edit_bones.new(n)
        bone.head = rest[n].translation
        bone.tail = bone.head + Vector((0.0, 0.0, 0.06))
        bone.roll = 0.0
    for n in body:
        if parent[n]:
            data.edit_bones[n].parent = data.edit_bones[parent[n]]
    bpy.ops.object.mode_set(mode="OBJECT")
    return rig


def unwrap(obj):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66.0), island_margin=0.004, area_weight=0.6)
    bpy.ops.object.mode_set(mode="OBJECT")
    layer = obj.data.uv_layers.active
    uv = np.empty(len(obj.data.loops) * 2, np.float32)
    layer.data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 2)
    uv = uv / max(uv.max(), 1.0)
    uv[:, 1] = STRIP + 0.012 + uv[:, 1] * (1.0 - STRIP - 0.012)
    layer.data.foreach_set("uv", uv.ravel())


# ----------------------------------------------------------------------------------------------------------------
# Painting

def noise(p, scale, seed):
    """Smooth random field in space, from -1 to 1."""
    rng = np.random.default_rng(seed)
    lattice = rng.uniform(-1, 1, (32, 32, 32))
    q = p * scale + 100.0
    i = np.floor(q).astype(int)
    t = q - i
    t = t * t * (3 - 2 * t)
    out = 0.0
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                w = (t[..., 0] if dx else 1 - t[..., 0]) * (t[..., 1] if dy else 1 - t[..., 1]) * (t[..., 2] if dz else 1 - t[..., 2])
                out = out + w * lattice[(i[..., 0] + dx) % 32, (i[..., 1] + dy) % 32, (i[..., 2] + dz) % 32]
    return out


def paint_maps(out_dir, name, obj, order, at):
    mesh = obj.data
    count = len(mesh.vertices)
    normals = [v.normal.copy() for v in mesh.vertices]
    points = [v.co.copy() for v in mesh.vertices]
    tree = BVHTree.FromPolygons(points, [tuple(p.vertices) for p in mesh.polygons])
    light = occlusion(points, normals, tree)
    limb = {n: k for k, n in enumerate(at)}
    owner = np.zeros(count, int)
    for v in mesh.vertices:
        owner[v.index] = limb[obj.vertex_groups[max(v.groups, key=lambda g: g.weight).group].name]
    material = np.zeros(count, int)
    for p in mesh.polygons:
        for i in p.vertices:
            material[i] = p.material_index
    # Parts of different materials never share vertices, so the material of a vertex is that of its texels.
    values = np.concatenate([np.array(points), np.array(normals), light[:, None], material[:, None].astype(float)], axis=1)
    offset = np.array([tuple(at[n]) for n in at])
    values = np.concatenate([values, np.array(points) - offset[owner], np.eye(len(at))[owner]], axis=1)
    full = paint.SIZE
    paint.SIZE = SIZE
    maps, covered = paint.texels(obj, values)
    p, n, sky, material = maps[..., 0:3], maps[..., 3:6], maps[..., 6], np.rint(maps[..., 7]).astype(int)
    local, share = maps[..., 8:11], maps[..., 11:]
    n = n / np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-6)

    def of(*joints):
        return sum(share[..., limb[j]] for j in joints)

    def both(joint):
        return of(joint + ".L", joint + ".R")

    lit, shade = np.zeros((SIZE, SIZE, 3)), np.zeros((SIZE, SIZE, 3))
    for k, m in enumerate(order):
        here = covered & (material == k)
        for image, colour in zip((lit, shade), COLOURS[m]):
            image[here] = colour

    skin = covered & (material == order.index(SKIN))
    head, spine = p - offset[limb["Head"]], p - offset[limb["Spine"]]
    warm = of("Head") * np.maximum(smoothstep(head[..., 0], 0.262, 0.292), 0.85 * smoothstep(np.abs(p[..., 1]), 0.115, 0.19))
    warm = np.maximum(warm, both("Hand") * smoothstep(-local[..., 2], 0.060, 0.12))
    warm = np.maximum(warm, both("Foot") * smoothstep(local[..., 0], 0.10, 0.17))
    knee = np.exp(-(np.linalg.norm(p[..., [0, 2]] - np.array([0.035, at["Shin.R"].z]), axis=2) / 0.045) ** 2)
    warm = np.maximum(warm, 0.75 * (both("Shin") + both("Thigh")) * knee * smoothstep(n[..., 0], 0.1, 0.6))
    elbow = np.exp(-(np.linalg.norm(p[..., [0, 2]] - np.array([-0.045, at["Forearm.R"].z]), axis=2) / 0.045) ** 2)
    warm = np.maximum(warm, 0.70 * (both("Forearm") + both("UpperArm")) * elbow * smoothstep(-n[..., 0], 0.0, 0.5))
    warm = np.clip(warm * 0.72 + 0.10 * noise(p, 16.0, 5), 0, 1)
    for image, colour in zip((lit, shade), WARM):
        image[skin] = image[skin] * (1 - warm[skin, None]) + np.array(colour) * warm[skin, None]

    # Lines a painter would put on a lean body: ribs, the middle of the belly and the back, folds beside the mouth.
    torso = of("Spine")
    ribs = smoothstep(np.cos((spine[..., 2] - 0.55 * np.abs(p[..., 1])) * math.tau / 0.034), 0.45, 1.0)
    ribs = ribs * torso * smoothstep(spine[..., 2], 0.085, 0.115) * smoothstep(-spine[..., 2], -0.215, -0.185)
    ribs = ribs * smoothstep(np.abs(p[..., 1]), 0.045, 0.080)
    middle = np.exp(-(p[..., 1] / 0.006) ** 2) * torso * smoothstep(-spine[..., 2], -0.26, -0.20)
    wrinkle = np.exp(-((head[..., 2] - 0.205 - 0.010 * np.cos(p[..., 1] * 45)) / 0.0045) ** 2)
    wrinkle = np.maximum(wrinkle, np.exp(-((head[..., 2] - 0.232 - 0.010 * np.cos(p[..., 1] * 45)) / 0.0045) ** 2))
    wrinkle = wrinkle * of("Head") * smoothstep(head[..., 0], 0.13, 0.18) * smoothstep(-np.abs(p[..., 1]), -0.085, -0.05)
    socket = 0.0
    for sign in (1.0, -1.0):
        eye = np.array([0.214, 0.044 * sign, 0.127])
        socket = np.maximum(socket, np.exp(-(np.linalg.norm((head - eye) * np.array([0.6, 1.0, 1.25]), axis=2) / 0.026) ** 2))
    socket = socket * of("Head")
    lines = np.clip(0.30 * ribs + 0.32 * middle + 0.42 * wrinkle + 0.62 * socket, 0, 0.7)
    tone = 1.0 + 0.09 * noise(p, 26.0, 1) + 0.07 * noise(p, 70.0, 2) - 0.12 * smoothstep(-n[..., 0], 0.2, 0.9)
    tone = tone + 0.14 * torso * smoothstep(n[..., 0], 0.3, 0.9) + 0.10 * of("Head") * smoothstep(n[..., 2], 0.4, 0.95)
    tone = tone * (1 - lines)

    # Cloth and leather: weave, streaks along the fall and darker worn hems.
    cloth = covered & ~skin
    streak = noise(p * np.array([1.0, 1.0, 0.22]), 70.0, 3)
    plain = 1.0 + 0.13 * streak + 0.08 * noise(p, 34.0, 4)
    flaps = of("Loincloth.Front", "Loincloth.Back")
    plain = plain * (1 - 0.38 * flaps * smoothstep(-(p[..., 2] - at["Loincloth.Front"].z), 0.10, 0.25))
    glow = covered & (material == order.index("GoblinEye"))
    plain[glow] = 1.0
    tone[cloth] = plain[cloth]
    crease = np.clip(sky, 0, 1)
    crease[glow] = 1.0
    lit *= (tone * (0.50 + 0.50 * crease))[..., None]
    shade *= ((0.5 + 0.5 * tone) * (0.58 + 0.42 * crease))[..., None]

    for label, image in (("Lit", lit), ("Shade", shade)):
        filled, _ = paint.grow(image.astype(np.float32) * covered[..., None], covered, 6)
        rows = int(STRIP * SIZE)
        for k, m in enumerate(SWATCHES):
            a, b = int(SIZE * k / len(SWATCHES)), int(SIZE * (k + 1) / len(SWATCHES))
            filled[:rows, a:b] = COLOURS[m][0 if label == "Lit" else 1]
        paint.write(os.path.join(out_dir, f"{name}_{label}.png"), filled)
    paint.SIZE = full


def export(path, obj, rig):
    obj.data.materials.clear()
    obj.data.polygons.foreach_set("material_index", [0] * len(obj.data.polygons))
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", object_types={"ARMATURE", "MESH"},
                             use_armature_deform_only=False, add_leaf_bones=False, bake_anim=False,
                             mesh_smooth_type="FACE", path_mode="STRIP", embed_textures=False)


def main():
    out_dir = os.path.abspath(option("--out", OUT))
    os.makedirs(out_dir, exist_ok=True)
    only, preview = option("--only"), option("--preview")
    for name, (model, weapons) in GOBLINS.items():
        if only and name != only:
            continue
        obj, rig, order, at = build(name, model, weapons)
        paint_maps(out_dir, name, obj, order, at)
        if preview:
            import preview_illustrated
            preview_illustrated.goblin(os.path.abspath(preview), name, obj, rig, out_dir)
        triangles = sum(len(p.vertices) - 2 for p in obj.data.polygons)
        export(os.path.join(out_dir, name + "Illustrated.fbx"), obj, rig)
        print(f"[goblins] {name}: {triangles} triangles, {len(at)} joints")
    with open(os.path.join(out_dir, "swatches.json"), "w", newline="\n") as f:
        json.dump({"names": SWATCHES, "v": STRIP / 2}, f)
        f.write("\n")


if __name__ == "__main__":
    main()
