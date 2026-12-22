"""Fits an AI-generated heroine mesh to the heroine rig and skins it to the rig's joints.

Run with Blender 5.3:
  "C:/Program Files/Blender Foundation/Blender 5.3/blender.exe" -b --factory-startup \
      --python tools/blender/rig_ai_heroine.py -- <textured.glb> <out_dir> [yaw_degrees] [--high <shape_clean.glb>]

Without a yaw, the script turns the mesh to face +X from the spread of the arms and the direction of the toes.
With --high, the full-density shape the painted mesh was reduced from is baked into a tangent-space normal map.

The generated mesh stands in an A-pose with its own proportions. The script
1. scales it to the height of Heroine.fbx, turns it to face +X and centres it between the legs,
2. finds the shoulders, elbows, wrists, knees, ankles and toes on the mesh and builds an armature there, named after
   the rig's joints (Hips, Spine, Neck, Head, Thigh/Shin/Boot, UpperArm/Forearm/Hand),
3. skins the mesh with Blender's automatic (bone heat) weights, at most four bones a vertex,
4. poses each bone onto the matching joint of Heroine.fbx (stretching it to the joint's length) and applies the pose,
   so the mesh's rest pose is the rig's rest pose: arms straight down, joints exactly where the poser expects them,
5. adds the swinging joints of Heroine.fbx (Ponytail, Ponytail.Tip and Mantle.Back) at their own positions and gives
   them the hanging ponytail and the back of the capelet, so HunterPoser's hair and mantle springs move the sculpt.
Writes HeroineSculpt.fbx (armature and skinned mesh), HeroineSculpt_Albedo.png, HeroineSculpt_Normal.png with --high,
fit.json with the landmarks, length ratios and swing weights, and rest and test-pose previews.
"""
import json
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
HEROINE_FBX = os.path.join(REPO, "game", "Assets", "_Project", "Forest", "Heroine", "Models", "Heroine.fbx")
PROPS = {"Saber", "Scabbard", "Saber.Tip", "Saber.Holster"}
SIDES = (("L", 1.0), ("R", -1.0))
MAX_FACES = 60000
NORMAL_IMAGE = "HeroineSculpt_Normal"
# The capelet is fused to the body, so its back swings at most half as far as the mantle joint turns.
MANTLE_MAX_WEIGHT = 0.5


def args():
    a = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    high = None
    if "--high" in a:
        i = a.index("--high")
        high = os.path.abspath(a[i + 1])
        del a[i:i + 2]
    if len(a) < 2:
        raise SystemExit("usage: -- <textured.glb> <out_dir> [yaw_degrees] [--high <shape_clean.glb>]")
    return os.path.abspath(a[0]), os.path.abspath(a[1]), float(a[2]) if len(a) > 2 else None, high


def import_objects(action):
    before = set(bpy.data.objects)
    action()
    return [o for o in bpy.data.objects if o not in before]


def rig_joints():
    """World positions of the heroine's joints and the height span of her body meshes."""
    objects = import_objects(lambda: bpy.ops.import_scene.fbx(filepath=HEROINE_FBX))
    joints = {o.name: o.matrix_world.translation.copy() for o in objects}
    zs = [(o.matrix_world @ Vector(c)).z for o in objects if o.type == "MESH" and o.name not in PROPS for c in o.bound_box]
    for o in objects:
        bpy.data.objects.remove(o, do_unlink=True)
    return joints, min(zs), max(zs)


def import_mesh(path, name):
    """One mesh object from a glTF file, with the import transforms applied."""
    objects = import_objects(lambda: bpy.ops.import_scene.gltf(filepath=path))
    meshes = [o for o in objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    mesh = bpy.context.view_layer.objects.active
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    for o in objects:
        if o != mesh and o.name in bpy.data.objects:
            bpy.data.objects.remove(o, do_unlink=True)
    mesh.name = name
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return mesh


def load_body(path, yaw, bottom, top):
    """The painted mesh fitted to the rig, and the matrix that fitted it (to bring the full-density shape along)."""
    body = import_mesh(path, "HeroineSculptBody")
    turn = facing_turn(vertices(body)) if yaw is None else math.radians(yaw)
    body.data.transform(Matrix.Rotation(turn, 4, "Z"))
    body.data.update()
    # The painted mesh is split along every UV seam. Bone heat needs one connected surface, and Blender keeps UVs per
    # face corner, so welding the seams keeps the texture.
    bm = bmesh.new()
    bm.from_mesh(body.data)
    welded = len(bm.verts)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    welded -= len(bm.verts)
    bm.to_mesh(body.data)
    bm.free()
    body.data.shade_smooth()
    # Bone heat needs a game-density mesh. A painted mesh arrives reduced; a raw shape is reduced here.
    faces = len(body.data.polygons)
    if faces > MAX_FACES:
        decimate = body.modifiers.new("Decimate", "DECIMATE")
        decimate.ratio = MAX_FACES / faces
        bpy.ops.object.modifier_apply(modifier=decimate.name)

    v = vertices(body)
    s = (top - bottom) / (v[:, 2].max() - v[:, 2].min())
    v = v * s
    lift = bottom - v[:, 2].min()
    v[:, 2] += lift
    # Centre between the thighs, which the pouch and the mantle cannot bias.
    band = v[(v[:, 2] > 0.55) & (v[:, 2] < 0.65)]
    left, right = band[band[:, 1] > np.median(band[:, 1])], band[band[:, 1] <= np.median(band[:, 1])]
    centre = (left.mean(axis=0) + right.mean(axis=0)) / 2
    v[:, 0] -= centre[0]
    v[:, 1] -= centre[1]
    body.data.vertices.foreach_set("co", v.ravel())
    body.data.update()
    body["welded_vertices"] = welded
    fit = (Matrix.Translation((-centre[0], -centre[1], lift)) @ Matrix.Diagonal((s, s, s, 1.0))
           @ Matrix.Rotation(turn, 4, "Z"))
    return body, s, fit


def use_gpu():
    """Cycles on the first available GPU backend, or the CPU."""
    prefs = bpy.context.preferences.addons["cycles"].preferences
    for kind in ("OPTIX", "CUDA", "HIP", "ONEAPI", "METAL"):
        try:
            prefs.compute_device_type = kind
        except TypeError:
            continue
        prefs.get_devices()
        if any(d.type == kind for d in prefs.devices):
            for d in prefs.devices:
                d.use = d.type == kind
            bpy.context.scene.cycles.device = "GPU"
            return kind
    bpy.context.scene.cycles.device = "CPU"
    return "CPU"


def bake_normals(body, high_path, fit, out_dir, size=2048):
    """Bakes the full-density shape into a tangent-space (OpenGL, +Y) normal map on the painted mesh's UVs.

    Both meshes are fitted with the same matrix and baked before skinning, while they still overlap. Tangent space
    follows the skin, so the map stays valid after the pose is applied.
    """
    from mathutils.bvhtree import BVHTree

    high = import_mesh(high_path, "HeroineSculptHigh")
    high.data.transform(fit)
    high.data.update()
    depsgraph = bpy.context.evaluated_depsgraph_get()
    tree = BVHTree.FromObject(high, depsgraph)
    gaps = np.array([tree.find_nearest(v.co)[3] for v in body.data.vertices])

    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    device = use_gpu()
    scene.cycles.samples = 4
    image = bpy.data.images.new(NORMAL_IMAGE, size, size, alpha=False, is_data=True)
    image.colorspace_settings.name = "Non-Color"
    nodes = []
    for slot in body.material_slots:
        tree_nodes = slot.material.node_tree.nodes
        node = tree_nodes.new("ShaderNodeTexImage")
        node.image = image
        tree_nodes.active = node
        nodes.append((tree_nodes, node))
    bpy.ops.object.select_all(action="DESELECT")
    high.select_set(True)
    body.select_set(True)
    bpy.context.view_layer.objects.active = body
    bpy.ops.object.bake(type="NORMAL", normal_space="TANGENT", use_selected_to_active=True,
                        cage_extrusion=0.006, max_ray_distance=0.02, margin=8, use_clear=True)
    clamped = clamp_tilt(image)
    path = os.path.join(out_dir, NORMAL_IMAGE + ".png")
    image.filepath_raw = path
    image.file_format = "PNG"
    image.save()
    for tree_nodes, node in nodes:
        tree_nodes.remove(node)
    bpy.data.objects.remove(high, do_unlink=True)
    scene.render.engine = "BLENDER_WORKBENCH"
    return {"normal_map": os.path.basename(path), "normal_size": size, "bake_device": device,
            "high_to_low_gap_mean_m": round(float(gaps.mean()), 5), "high_to_low_gap_max_m": round(float(gaps.max()), 5),
            "normal_texels_clamped": clamped}


MAX_TILT_DEGREES = 50.0


def clamp_tilt(image):
    """Limits baked normals to MAX_TILT_DEGREES from the surface and flattens inverted ones.

    Rays that cross a UV seam or a fold in the shape bake steep, sparkling texels along island borders; the cloth
    folds and seams worth keeping lean far less.
    """
    w, h = image.size
    px = np.empty(w * h * 4, np.float32)
    image.pixels.foreach_get(px)
    px = px.reshape(-1, 4)
    n = px[:, :3] * 2.0 - 1.0
    z_min = math.cos(math.radians(MAX_TILT_DEGREES))
    inverted = n[:, 2] <= 0.0
    n[inverted] = (0.0, 0.0, 1.0)
    steep = n[:, 2] < z_min * np.linalg.norm(n, axis=1)
    xy = n[steep, :2]
    xy *= (math.sqrt(1.0 - z_min * z_min) / np.maximum(np.linalg.norm(xy, axis=1), 1e-6))[:, None]
    n[steep] = np.column_stack((xy, np.full(len(xy), z_min)))
    n /= np.linalg.norm(n, axis=1)[:, None]
    px[:, :3] = n * 0.5 + 0.5
    image.pixels.foreach_set(px.ravel())
    image.update()
    return int(inverted.sum() + steep.sum())


def facing_turn(v):
    """Yaw that turns the mesh to face +X with her left side at +Y.

    The A-posed arms make the lateral axis the widest one at hand height, and the toes point the way she faces.
    """
    h = v[:, 2].max() - v[:, 2].min()
    z = (v[:, 2] - v[:, 2].min()) / h
    hands = v[(z > 0.42) & (z < 0.52)]
    lateral_is_x = np.ptp(hands[:, 0]) > np.ptp(hands[:, 1])
    feet, ankles = v[z < 0.03], v[(z > 0.05) & (z < 0.07)]
    toe = feet.mean(axis=0) - ankles.mean(axis=0)
    if lateral_is_x:
        # Facing +Y or -Y: a +90 degree turn takes -Y to +X.
        return math.radians(90.0 if toe[1] < 0 else -90.0)
    return 0.0 if toe[0] > 0 else math.pi


def vertices(obj):
    v = np.empty(len(obj.data.vertices) * 3)
    obj.data.vertices.foreach_get("co", v)
    return v.reshape(-1, 3)


def slice_centre(v, z0, z1, side=None):
    m = (v[:, 2] > z0) & (v[:, 2] < z1)
    if side is not None:
        m &= side * v[:, 1] > 0.0
    return Vector(v[m].mean(axis=0))


def landmarks(v, joints, top):
    """Joint positions on the A-posed mesh, named like the rig's joints, plus each bone's tail."""
    marks = {}
    for name in ("Hips", "Spine", "Neck", "Head"):
        z = joints[name].z
        c = slice_centre(v, z - 0.02, z + 0.02)
        marks[name] = Vector((c.x, 0.0, z))
    marks["Head.tip"] = Vector((marks["Head"].x, 0.0, top))
    for side, s in SIDES:
        shoulder = joints[f"UpperArm.{side}"].copy()
        arm = v[(s * v[:, 1] > 0.24) & (v[:, 2] > 0.5) & (v[:, 2] < 1.12)]
        d = np.linalg.norm(arm - np.array(shoulder), axis=1)
        tip = Vector(arm[d >= np.percentile(d, 97)].mean(axis=0))
        reach = (tip - shoulder).length
        direction = (tip - shoulder).normalized()
        # Shoulder to fingertip: the elbow sits at about 40 % and the wrist at 75 %.
        marks[f"UpperArm.{side}"] = shoulder
        marks[f"Forearm.{side}"] = shoulder + direction * reach * 0.40
        marks[f"Hand.{side}"] = shoulder + direction * reach * 0.75
        marks[f"Hand.{side}.tip"] = tip
        thigh = joints[f"Thigh.{side}"]
        knee_z, ankle_z = joints[f"Shin.{side}"].z, joints[f"Boot.{side}"].z
        marks[f"Thigh.{side}"] = Vector((slice_centre(v, 0.70, 0.74, s).x, slice_centre(v, 0.70, 0.74, s).y, thigh.z))
        marks[f"Shin.{side}"] = Vector((*slice_centre(v, knee_z - 0.02, knee_z + 0.02, s)[:2], knee_z))
        marks[f"Boot.{side}"] = Vector((*slice_centre(v, ankle_z - 0.02, ankle_z + 0.02, s)[:2], ankle_z))
        foot = v[(s * v[:, 1] > 0.0) & (v[:, 2] < 0.06)]
        toe = foot[foot[:, 0] >= np.percentile(foot[:, 0], 95)].mean(axis=0)
        marks[f"Boot.{side}.tip"] = Vector((toe[0], marks[f"Boot.{side}"].y, 0.03))
    return marks


# Deforming bones: name -> (parent, joint key of the bone's tail).
BONES = {"Hips": (None, "Spine"), "Spine": ("Hips", "Neck"), "Neck": ("Spine", "Head"), "Head": ("Neck", "Head.tip")}
for _side, _ in SIDES:
    BONES.update({
        f"Thigh.{_side}": ("Hips", f"Shin.{_side}"), f"Shin.{_side}": (f"Thigh.{_side}", f"Boot.{_side}"),
        f"Boot.{_side}": (f"Shin.{_side}", f"Boot.{_side}.tip"),
        f"UpperArm.{_side}": ("Spine", f"Forearm.{_side}"), f"Forearm.{_side}": (f"UpperArm.{_side}", f"Hand.{_side}"),
        f"Hand.{_side}": (f"Forearm.{_side}", f"Hand.{_side}.tip")})


def bone_layout(points):
    """(name, parent, head, tail) for every deforming bone, parents first, from a dict of joint positions."""
    return [(name, parent, points[name], points[tail]) for name, (parent, tail) in BONES.items()]


def rig_targets(joints, marks, top):
    """The same bones on Heroine.fbx at rest: arms down, legs straight, joints where the poser expects them."""
    t = {name: joints[name].copy() for name in ("Hips", "Spine", "Neck", "Head")}
    t["Head.tip"] = Vector((0.0, 0.0, top))
    for side, _ in SIDES:
        for joint in ("Thigh", "Shin", "Boot", "UpperArm", "Forearm", "Hand"):
            t[f"{joint}.{side}"] = joints[f"{joint}.{side}"].copy()
        hand = marks[f"Hand.{side}.tip"] - marks[f"Hand.{side}"]
        t[f"Hand.{side}.tip"] = t[f"Hand.{side}"] + Vector((0.0, 0.0, -hand.length))
        t[f"Boot.{side}.tip"] = t[f"Boot.{side}"] + (marks[f"Boot.{side}.tip"] - marks[f"Boot.{side}"])
    return t


def build_armature(layout):
    data = bpy.data.armatures.new("HeroineSculptRig")
    arm = bpy.data.objects.new("HeroineSculptRig", data)
    bpy.context.scene.collection.objects.link(arm)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    for name, parent, head, tail in layout:
        eb = data.edit_bones.new(name)
        eb.head, eb.tail = head, tail
        eb.roll = 0.0
        eb.use_connect = False
        eb.inherit_scale = "NONE"
        if parent:
            eb.parent = data.edit_bones[parent]
    bpy.ops.object.mode_set(mode="OBJECT")
    return arm


def skin(body, arm):
    bpy.ops.object.select_all(action="DESELECT")
    body.select_set(True)
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")
    bpy.context.view_layer.objects.active = body
    bpy.ops.object.select_all(action="DESELECT")
    body.select_set(True)
    bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
    bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)
    unweighted = sum(1 for vert in body.data.vertices if not vert.groups)
    return unweighted


def pose_onto(arm, layout, targets):
    """Moves every bone onto its rig target, in hierarchy order, stretching along its length."""
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")
    ratios = {}
    for name, _, _, _ in layout:
        bone = arm.data.bones[name]
        head, tail = targets[name], targets[BONES[name][1]]
        axis = (tail - head).normalized()
        rest = bone.matrix_local.to_3x3().normalized()
        turn = rest.col[1].rotation_difference(axis).to_matrix()
        ratio = (tail - head).length / bone.length
        ratios[name] = round(ratio, 3)
        arm.pose.bones[name].matrix = Matrix.Translation(head) @ (turn @ rest).to_4x4() @ Matrix.Diagonal((1, ratio, 1, 1))
        bpy.context.view_layer.update()
    bpy.ops.object.mode_set(mode="OBJECT")
    return ratios


def apply_pose_as_rest(body, arm):
    bpy.context.view_layer.objects.active = body
    modifier = next(m for m in body.modifiers if m.type == "ARMATURE")
    bpy.ops.object.modifier_apply(modifier=modifier.name)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")
    bpy.ops.pose.select_all(action="SELECT")
    bpy.ops.pose.armature_apply(selected=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    modifier = body.modifiers.new("Armature", "ARMATURE")
    modifier.object = arm


def albedo_image(body):
    for slot in body.material_slots:
        if slot.material and slot.material.node_tree:
            for node in slot.material.node_tree.nodes:
                if node.type == "TEX_IMAGE" and node.image and node.image.name != NORMAL_IMAGE:
                    return node.image
    return None


def vertex_colours(body):
    """Mean albedo under each vertex, read through its UVs."""
    image = albedo_image(body)
    w, h = image.size
    px = np.empty(w * h * 4, dtype=np.float32)
    image.pixels.foreach_get(px)
    px = px.reshape(h, w, 4)
    mesh = body.data
    uv = np.empty(len(mesh.loops) * 2)
    mesh.uv_layers.active.data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 2)
    index = np.empty(len(mesh.loops), dtype=np.int64)
    mesh.loops.foreach_get("vertex_index", index)
    cols = np.clip((uv[:, 0] % 1.0) * (w - 1), 0, w - 1).astype(int)
    rows = np.clip((uv[:, 1] % 1.0) * (h - 1), 0, h - 1).astype(int)
    total = np.zeros((len(mesh.vertices), 3))
    np.add.at(total, index, px[rows, cols, :3])
    return total / np.maximum(np.bincount(index, minlength=len(mesh.vertices)), 1)[:, None]


def smooth_on_mesh(body, values, rounds):
    """Averages a per-vertex value with its neighbours, so weight borders follow the surface softly."""
    edges = np.empty(len(body.data.edges) * 2, dtype=np.int64)
    body.data.edges.foreach_get("vertices", edges)
    a, b = edges[0::2], edges[1::2]
    count = np.bincount(np.concatenate([a, b]), minlength=len(values)).astype(float)
    for _ in range(rounds):
        total = np.zeros_like(values)
        np.add.at(total, a, values[b])
        np.add.at(total, b, values[a])
        values = 0.5 * values + 0.5 * total / np.maximum(count, 1.0)
    return values


def ramp(x, a, b):
    """Smoothstep from 0 at a to 1 at b (a may be above b)."""
    t = np.clip((x - a) / (b - a), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def swing_weights(body, joints):
    """Weights for the ponytail and the back of the capelet, in the rig's rest pose (faces +X, left +Y, Z up).

    The ponytail hangs behind the skull from its tie at the crown and rests on the capelet below. The capelet is the
    russet surface on the upper back. Each mask fades out where the part meets the skull, the neck or the body, so the
    fused surfaces stretch over a few centimetres instead of tearing.
    """
    v = vertices(body)
    x, y, z = v[:, 0], v[:, 1], v[:, 2]
    tie, tip = joints["Ponytail"], joints["Ponytail.Tip"]
    # Back of the skull and neck, and the capelet's back slope below the shoulders.
    skull = -0.105
    cape = -0.13 - 0.31 * np.clip(1.36 - z, 0.0, None)
    behind = np.where(z > 1.40, skull - x, np.minimum(skull - x, cape - x))
    pony = ramp(behind, 0.0, 0.035) * ramp(z, 1.22, 1.27) * ramp(np.abs(y), 0.13, 0.09)
    pony = smooth_on_mesh(body, pony, 4)
    along = np.clip((tie.z - z) / (tie.z - 1.25), 0.0, 1.0)
    lower = ramp(along, (tie.z - tip.z) / (tie.z - 1.25), 0.75)

    colour = vertex_colours(body)
    red = colour[:, 0] - np.maximum(colour[:, 1], colour[:, 2])
    russet = ((red > 0.10) & (colour[:, 0] > 0.18)).astype(float)
    russet = smooth_on_mesh(body, russet, 6)
    mantle = (MANTLE_MAX_WEIGHT * ramp(russet, 0.35, 0.8) * ramp(x, -0.04, -0.10) * ramp(z, 1.38, 1.16)
              * ramp(np.abs(y), 0.27, 0.15) * (1.0 - ramp(pony, 0.2, 0.6)))
    mantle = smooth_on_mesh(body, mantle, 3)
    return {"Ponytail": pony * (1.0 - lower), "Ponytail.Tip": pony * lower, "Mantle.Back": mantle}


# Swinging joints of Heroine.fbx: name -> (parent, tail offset when the joint has no child joint).
SWING_BONES = {"Ponytail": ("Head", "Ponytail.Tip"), "Ponytail.Tip": ("Ponytail", (-0.02, 0.0, -0.18)),
               "Mantle.Back": ("Spine", "Mantle.Tail")}


def add_swing_bones(body, arm, joints):
    """Adds the swinging joints at their Heroine.fbx positions and moves their share of the weights onto them."""
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    for name, (parent, tail) in SWING_BONES.items():
        eb = arm.data.edit_bones.new(name)
        eb.head = joints[name]
        eb.tail = joints[tail] if isinstance(tail, str) else joints[name] + Vector(tail)
        eb.roll = 0.0
        eb.use_connect = False
        eb.inherit_scale = "NONE"
        eb.parent = arm.data.edit_bones[parent]
    bpy.ops.object.mode_set(mode="OBJECT")

    weights = swing_weights(body, joints)
    share = np.clip(sum(weights.values()), 0.0, 1.0)
    groups = {name: body.vertex_groups.new(name=name) for name in SWING_BONES}
    for vert in body.data.vertices:
        i = vert.index
        if share[i] < 1e-3:
            continue
        for g in vert.groups:
            g.weight *= 1.0 - share[i]
        for name, w in weights.items():
            if w[i] >= 1e-3:
                groups[name].add([i], float(w[i]), "REPLACE")
    bpy.context.view_layer.objects.active = body
    bpy.ops.object.select_all(action="DESELECT")
    body.select_set(True)
    bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
    bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)
    return {name: int((w > 0.05).sum()) for name, w in weights.items()}


def save_albedo(body, out_dir):
    for slot in body.material_slots:
        if slot.material and slot.material.node_tree:
            for node in slot.material.node_tree.nodes:
                if node.type == "TEX_IMAGE" and node.image and node.image.name != NORMAL_IMAGE:
                    path = os.path.join(out_dir, "HeroineSculpt_Albedo.png")
                    image = node.image
                    image.filepath_raw = path
                    image.file_format = "PNG"
                    image.save()
                    return path, tuple(image.size)
    return None, None


def preview(out_dir, arm, label):
    scene = bpy.context.scene
    if scene.world is None:
        scene.world = bpy.data.worlds.new("World")
    scene.world.color = (0.2, 0.21, 0.24)
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "TEXTURE"
    cam = scene.camera
    if cam is None:
        cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
        scene.collection.objects.link(cam)
        cam.data.type = "ORTHO"
        cam.data.ortho_scale = 2.0
        scene.camera = cam
    scene.render.resolution_x, scene.render.resolution_y = 800, 900
    for view, loc, rot in (("front", (6.0, 0.0, 0.86), (math.pi / 2, 0, math.pi / 2)),
                           ("right", (0.0, -6.0, 0.86), (math.pi / 2, 0, 0)),
                           ("threequarter", (4.2, -4.2, 0.86), (math.pi / 2, 0, math.pi / 4))):
        cam.location, cam.rotation_euler = loc, rot
        scene.render.filepath = os.path.join(out_dir, f"{label}_{view}.png")
        bpy.ops.render.render(write_still=True)


def test_pose(arm, angle):
    """A stride with bent elbows and a raised sword arm, with the ponytail and capelet swung back as in a run.
    Checks the weights. Cleared afterwards."""
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")
    rot = {"Thigh.L": (-angle, 0, 0), "Shin.L": (angle, 0, 0), "Thigh.R": (angle * 0.6, 0, 0),
           "UpperArm.R": (0, 0, -angle * 1.6), "Forearm.R": (0, 0, -angle * 1.2), "Forearm.L": (0, 0, angle),
           "Spine": (0, 0, 0.15), "Head": (0, 0, -0.2)}
    for name, (x, y, z) in rot.items():
        pb = arm.pose.bones[name]
        pb.rotation_mode = "XYZ"
        pb.rotation_euler = (x, y, z)
    bpy.context.view_layer.update()
    # HunterPoser's running targets: ponytail 38 and 22 degrees back, mantle 34. A turn about +Y swings back.
    for name, degrees in (("Ponytail", 38.0), ("Ponytail.Tip", 22.0), ("Mantle.Back", 34.0)):
        if name in arm.pose.bones:
            pb = arm.pose.bones[name]
            head = pb.matrix.translation.copy()
            pb.matrix = Matrix.Translation(head) @ Matrix.Rotation(math.radians(degrees), 4, "Y") @ Matrix.Translation(-head) @ pb.matrix
            bpy.context.view_layer.update()
    bpy.ops.object.mode_set(mode="OBJECT")


def clear_pose(arm):
    for pb in arm.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)
        pb.rotation_euler = (0, 0, 0)
        pb.location = (0, 0, 0)
        pb.scale = (1, 1, 1)


def main():
    glb, out_dir, yaw, high = args()
    os.makedirs(out_dir, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    joints, bottom, top = rig_joints()
    body, scale, fit = load_body(glb, yaw, bottom, top)
    baked = bake_normals(body, high, fit, out_dir) if high else {}
    v = vertices(body)
    marks = landmarks(v, joints, top)
    layout = bone_layout(marks)
    targets = rig_targets(joints, marks, top)
    arm = build_armature(layout)
    unweighted = skin(body, arm)
    ratios = pose_onto(arm, layout, targets)
    apply_pose_as_rest(body, arm)

    # Bones now sit on the rig joints. Report the largest miss, which should be zero.
    miss = max((arm.matrix_world @ arm.data.bones[name].head_local - targets[name]).length for name, *_ in layout)
    swing = add_swing_bones(body, arm, joints)
    albedo, size = save_albedo(body, out_dir)
    preview(out_dir, arm, "rest")
    test_pose(arm, 0.6)
    preview(out_dir, arm, "pose")
    clear_pose(arm)
    bpy.context.view_layer.update()

    for m in body.data.materials:
        m.use_backface_culling = True
    bpy.ops.object.select_all(action="DESELECT")
    body.select_set(True)
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    fbx = os.path.join(out_dir, "HeroineSculpt.fbx")
    bpy.ops.export_scene.fbx(filepath=fbx, use_selection=True, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", object_types={"ARMATURE", "MESH"},
                             use_armature_deform_only=True, add_leaf_bones=False, bake_anim=False,
                             mesh_smooth_type="FACE", path_mode="STRIP", embed_textures=False)
    report = {
        "source": os.path.basename(glb), "yaw_override_deg": yaw, "scale": round(scale, 4), "height_m": round(top - bottom, 3),
        "vertices": len(body.data.vertices), "welded_vertices": body["welded_vertices"], "triangles": sum(len(p.vertices) - 2 for p in body.data.polygons),
        "unweighted_vertices": unweighted, "length_ratios": ratios, "max_joint_miss_m": round(miss, 5),
        "albedo": os.path.basename(albedo) if albedo else None, "albedo_size": size,
        "swing_vertices_over_5pct": swing, **baked,
        "landmarks": {k: [round(c, 3) for c in p] for k, p in marks.items()},
    }
    with open(os.path.join(out_dir, "fit.json"), "w") as f:
        json.dump(report, f, indent=2)
    print("[rig] " + json.dumps({k: report.get(k) for k in ("triangles", "unweighted_vertices", "max_joint_miss_m",
                                                              "swing_vertices_over_5pct", "high_to_low_gap_mean_m", "bake_device")}))


main()
