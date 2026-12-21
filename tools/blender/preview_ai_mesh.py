"""Renders an AI-generated character mesh beside the current heroine for review.

Run with Blender 5.3:
  "C:/Program Files/Blender Foundation/Blender 5.3/blender.exe" -b --factory-startup \
      --python tools/blender/preview_ai_mesh.py -- <mesh.glb> <out_dir> [label]

Both models are scaled to the heroine's 1.64 m height with their feet on the ground. The current heroine stands on
the left. Set AI_MESH_YAW (degrees) if the candidate does not face the camera in the front view.
Writes <label>_<view>_{clay,tex}.png for the front, right, back and three-quarter views, and
<label>_game_{front,threequarter}.png at the size the heroine has on a 1080p screen (about 190 px tall).
"""
import math
import os
import sys

import bpy
from mathutils import Vector

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
HEROINE_FBX = os.path.join(REPO, "game", "Assets", "_Project", "Forest", "Heroine", "Models", "Heroine.fbx")
HEIGHT = 1.64
GAME_PX = 190
FRAME_M = 3.8


def argv():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if len(args) < 2:
        raise SystemExit("usage: -- <mesh.glb> <out_dir> [label]")
    return args[0], args[1], args[2] if len(args) > 2 else os.path.splitext(os.path.basename(args[0]))[0]


def imported(action):
    before = set(bpy.data.objects)
    action()
    return [o for o in bpy.data.objects if o not in before]


def bounds(objects):
    lo, hi = Vector((1e9,) * 3), Vector((-1e9,) * 3)
    for o in objects:
        if o.type != "MESH":
            continue
        for c in o.bound_box:
            w = o.matrix_world @ Vector(c)
            lo = Vector(map(min, lo, w))
            hi = Vector(map(max, hi, w))
    return lo, hi


def place(objects, y):
    """Parents the group to a pivot so it stands 1.64 m tall on z = 0, centred at (0, y)."""
    pivot = bpy.data.objects.new("Pivot", None)
    bpy.context.scene.collection.objects.link(pivot)
    holder = bpy.data.objects.new("Holder", None)
    bpy.context.scene.collection.objects.link(holder)
    holder.parent = pivot
    for o in objects:
        if o.parent is None:
            o.parent = holder
    bpy.context.view_layer.update()
    lo, hi = bounds(objects)
    s = HEIGHT / max(hi.z - lo.z, 1e-6)
    holder.scale = (s,) * 3
    holder.location = (-(lo.x + hi.x) / 2 * s, -(lo.y + hi.y) / 2 * s, -lo.z * s)
    pivot.location = (0.0, y, 0.0)
    bpy.context.view_layer.update()
    return pivot


def render(path, size, textured):
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    shading = scene.display.shading
    shading.light = "STUDIO"
    shading.color_type = "TEXTURE" if textured else "SINGLE"
    shading.single_color = (0.72, 0.70, 0.66)
    shading.show_cavity = not textured
    shading.cavity_type = "BOTH"
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.render.resolution_percentage = 100
    scene.world.color = (0.20, 0.21, 0.24)
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def main():
    mesh_path, out_dir, label = argv()
    mesh_path, out_dir = os.path.abspath(mesh_path), os.path.abspath(out_dir)
    os.makedirs(out_dir, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    if scene.world is None:
        scene.world = bpy.data.worlds.new("World")

    current = imported(lambda: bpy.ops.import_scene.fbx(filepath=HEROINE_FBX))
    candidate = imported(lambda: bpy.ops.import_scene.gltf(filepath=mesh_path))
    # The camera looks down -X, so world +Y is screen right: the current heroine stands on the left.
    pivots = {"current": place(current, -0.9), "candidate": place(candidate, 0.9)}
    # The heroine faces +X. glTF fronts face -Y after import, so the candidate turns 90 degrees unless told otherwise.
    base = {"current": 0.0, "candidate": math.radians(float(os.environ.get("AI_MESH_YAW", "90")))}

    cam_data = bpy.data.cameras.new("Cam")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = FRAME_M
    cam = bpy.data.objects.new("Cam", cam_data)
    scene.collection.objects.link(cam)
    cam.location = (8.0, 0.0, 0.86)
    cam.rotation_euler = (math.pi / 2, 0.0, math.pi / 2)
    scene.camera = cam

    def turn(yaw):
        for key, pivot in pivots.items():
            pivot.rotation_euler = (0.0, 0.0, base[key] + math.radians(yaw))
        bpy.context.view_layer.update()

    count = 0
    for name, yaw in (("front", 0), ("right", 90), ("back", 180), ("threequarter", 35)):
        turn(yaw)
        for textured in (False, True):
            render(os.path.join(out_dir, f"{label}_{name}_{'tex' if textured else 'clay'}.png"), (1000, 1000), textured)
            count += 1
    # Game size: the frame is FRAME_M metres wide, so this resolution makes 1.64 m about GAME_PX pixels.
    px = int(GAME_PX * FRAME_M / HEIGHT)
    for name, yaw in (("front", 0), ("threequarter", 35)):
        turn(yaw)
        render(os.path.join(out_dir, f"{label}_game_{name}.png"), (px, px), True)
        count += 1
    print(f"[preview] wrote {count} frames to {out_dir}")


main()
