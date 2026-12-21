"""Fits an AI-generated heroine mesh to the heroine rig and skins it to the rig's joints.

Run with Blender 5.3:
  "C:/Program Files/Blender Foundation/Blender 5.3/blender.exe" -b --factory-startup \
      --python tools/blender/rig_ai_heroine.py -- <textured.glb> <out_dir> [yaw_degrees]

Without a yaw, the script turns the mesh to face +X from the spread of the arms and the direction of the toes.

The generated mesh stands in an A-pose with its own proportions. The script
1. scales it to the height of Heroine.fbx, turns it to face +X and centres it between the legs,
2. finds the shoulders, elbows, wrists, knees, ankles and toes on the mesh and builds an armature there, named after
   the rig's joints (Hips, Spine, Neck, Head, Thigh/Shin/Boot, UpperArm/Forearm/Hand),
3. skins the mesh with Blender's automatic (bone heat) weights, at most four bones a vertex,
4. poses each bone onto the matching joint of Heroine.fbx (stretching it to the joint's length) and applies the pose,
   so the mesh's rest pose is the rig's rest pose: arms straight down, joints exactly where the poser expects them.
Writes HeroineSculpt.fbx (armature and skinned mesh), HeroineSculpt_Albedo.png, fit.json with the landmarks and
length ratios, and rest and test-pose previews.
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


def args():
    a = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if len(a) < 2:
        raise SystemExit("usage: -- <textured.glb> <out_dir> [yaw_degrees]")
    return os.path.abspath(a[0]), os.path.abspath(a[1]), float(a[2]) if len(a) > 2 else None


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


def load_body(path, yaw, bottom, top):
    objects = import_objects(lambda: bpy.ops.import_scene.gltf(filepath=path))
    meshes = [o for o in objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    body = bpy.context.view_layer.objects.active
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    for o in objects:
        if o != body and o.name in bpy.data.objects:
            bpy.data.objects.remove(o, do_unlink=True)
    body.name = "HeroineSculptBody"
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    turn = facing_turn(vertices(body)) if yaw is None else math.radians(yaw)
    # The glTF importer leaves objects in quaternion mode, which ignores rotation_euler.
    body.rotation_mode = "XYZ"
    body.rotation_euler = (0.0, 0.0, turn)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)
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
    v[:, 2] += bottom - v[:, 2].min()
    # Centre between the thighs, which the pouch and the mantle cannot bias.
    band = v[(v[:, 2] > 0.55) & (v[:, 2] < 0.65)]
    left, right = band[band[:, 1] > np.median(band[:, 1])], band[band[:, 1] <= np.median(band[:, 1])]
    centre = (left.mean(axis=0) + right.mean(axis=0)) / 2
    v[:, 0] -= centre[0]
    v[:, 1] -= centre[1]
    body.data.vertices.foreach_set("co", v.ravel())
    body.data.update()
    body["welded_vertices"] = welded
    return body, s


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


def save_albedo(body, out_dir):
    for slot in body.material_slots:
        if slot.material and slot.material.node_tree:
            for node in slot.material.node_tree.nodes:
                if node.type == "TEX_IMAGE" and node.image:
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
    """A stride with bent elbows and a raised sword arm, to check the weights. Cleared afterwards."""
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")
    rot = {"Thigh.L": (-angle, 0, 0), "Shin.L": (angle, 0, 0), "Thigh.R": (angle * 0.6, 0, 0),
           "UpperArm.R": (0, 0, -angle * 1.6), "Forearm.R": (0, 0, -angle * 1.2), "Forearm.L": (0, 0, angle),
           "Spine": (0, 0, 0.15), "Head": (0, 0, -0.2)}
    for name, (x, y, z) in rot.items():
        pb = arm.pose.bones[name]
        pb.rotation_mode = "XYZ"
        pb.rotation_euler = (x, y, z)
    bpy.ops.object.mode_set(mode="OBJECT")


def clear_pose(arm):
    for pb in arm.pose.bones:
        pb.rotation_euler = (0, 0, 0)
        pb.location = (0, 0, 0)
        pb.scale = (1, 1, 1)


def main():
    glb, out_dir, yaw = args()
    os.makedirs(out_dir, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    joints, bottom, top = rig_joints()
    body, scale = load_body(glb, yaw, bottom, top)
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
        "landmarks": {k: [round(c, 3) for c in p] for k, p in marks.items()},
    }
    with open(os.path.join(out_dir, "fit.json"), "w") as f:
        json.dump(report, f, indent=2)
    print("[rig] " + json.dumps({k: report[k] for k in ("triangles", "unweighted_vertices", "max_joint_miss_m", "length_ratios")}))


main()
