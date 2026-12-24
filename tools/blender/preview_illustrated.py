"""Quick Blender previews of the illustrated look, for dress_heroine.py and illustrate_goblins.py.

Copies what AIGC/Heroine Illustrated and AIGC/Heroine Ink do in the game: a lit and a shadow map chosen by a key light in
front of the character, a cool rim and an ink line. It is a sketch for judging shapes and colours. Judge the final look
in the game.
"""
import math
import os

import bpy
from mathutils import Matrix, Vector

YAW = -18.0                   # the turn toward the camera in the game
AXIS = Vector((0, -1, 0))     # positive angles swing a hanging limb forward, like RigMath
INK = (0.012, 0.008, 0.012)


def toon(name, lit_path, shade_path):
    material = bpy.data.materials.new(name)
    tree = material.node_tree
    tree.nodes.clear()
    links = tree.links

    def node(kind, **values):
        n = tree.nodes.new(kind)
        for key, value in values.items():
            setattr(n, key, value)
        return n

    def ramp(source, low, high):
        r = node("ShaderNodeMapRange", interpolation_type="SMOOTHSTEP")
        r.inputs["From Min"].default_value, r.inputs["From Max"].default_value = low, high
        links.new(source, r.inputs["Value"])
        return r.outputs["Result"]

    def dot(direction):
        d = node("ShaderNodeVectorMath", operation="DOT_PRODUCT")
        d.inputs[1].default_value = Vector(direction).normalized()
        links.new(node("ShaderNodeNewGeometry").outputs["Normal"], d.inputs[0])
        return d.outputs["Value"]

    def mix(factor, a, b, blend="MIX"):
        m = node("ShaderNodeMix", data_type="RGBA", blend_type=blend)
        links.new(factor, m.inputs[0])
        links.new(a, m.inputs[6])
        links.new(b, m.inputs[7]) if hasattr(b, "is_output") else setattr(m.inputs[7], "default_value", (*b, 1))
        return m.outputs[2]

    maps, shares = [], []
    for path in (lit_path, shade_path):
        image = node("ShaderNodeTexImage")
        image.image = bpy.data.images.load(path, check_existing=True)
        image.image.alpha_mode = "CHANNEL_PACKED"   # the share of the rim light, not transparency
        maps.append(image.outputs[0])
        shares.append(image.outputs[1])
    colour = mix(ramp(dot((0.62, -0.62, 0.62)), 0.18, 0.30), maps[1], maps[0])
    weight = node("ShaderNodeLayerWeight")
    weight.inputs["Blend"].default_value = 0.5
    edge = node("ShaderNodeMath", operation="MULTIPLY")
    links.new(ramp(weight.outputs["Facing"], 0.42, 0.67), edge.inputs[0])
    links.new(ramp(dot((-0.8, 0.15, 0.6)), 0.10, 0.35), edge.inputs[1])
    share = node("ShaderNodeMath", operation="MULTIPLY")
    links.new(edge.outputs[0], share.inputs[0])
    links.new(shares[0], share.inputs[1])
    colour = mix(share.outputs[0], colour, (0.11, 0.17, 0.24), "ADD")
    emission = node("ShaderNodeEmission")
    links.new(colour, emission.inputs["Color"])
    links.new(emission.outputs[0], node("ShaderNodeOutputMaterial").inputs["Surface"])
    return material


def ink():
    material = bpy.data.materials.new("Ink")
    material.use_backface_culling = True
    tree = material.node_tree
    tree.nodes.clear()
    emission = tree.nodes.new("ShaderNodeEmission")
    emission.inputs[0].default_value = (*INK, 1)
    tree.links.new(emission.outputs[0], tree.nodes.new("ShaderNodeOutputMaterial").inputs["Surface"])
    return material


def dress(obj, material, line, width):
    obj.data.materials.clear()
    obj.data.materials.append(material)
    obj.data.materials.append(line)
    for p in obj.data.polygons:
        p.material_index = 0
    hull = obj.modifiers.new("Outline", "SOLIDIFY")
    hull.thickness, hull.offset = width, 1.0
    hull.use_flip_normals, hull.use_rim, hull.material_offset = True, False, 1


def undress(obj):
    for m in [m for m in obj.modifiers if m.name == "Outline"]:
        obj.modifiers.remove(m)
    obj.data.materials.clear()


def stage(backdrop=(0.030, 0.050, 0.075)):
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.eevee.taa_render_samples = 16
    scene.view_settings.view_transform = "Standard"
    world = bpy.data.worlds.new("Preview")
    scene.world = world
    background = world.node_tree.nodes.get("Background") or world.node_tree.nodes.new("ShaderNodeBackground")
    background.inputs[0].default_value = (*backdrop, 1)
    camera = bpy.data.objects.new("Preview camera", bpy.data.cameras.new("Preview camera"))
    scene.collection.objects.link(camera)
    camera.data.type = "ORTHO"
    scene.camera = camera
    return scene, camera


def pose(rig, angles, hip=(0.0, 0.0)):
    """Turns bones to absolute angles in the plane of the game. Bones without an angle keep the parent's turn."""
    placed, turned = {}, {}
    for bone in rig.data.bones:
        parent = bone.parent
        angle = angles.get(bone.name, turned[parent.name] if parent else 0.0)
        rest = bone.matrix_local
        head = placed[parent.name] @ parent.matrix_local.inverted() @ rest.translation if parent else rest.translation + Vector((hip[0], 0, hip[1]))
        placed[bone.name] = Matrix.Translation(head) @ Matrix.Rotation(math.radians(angle), 4, AXIS) @ rest.to_3x3().to_4x4()
        turned[bone.name] = angle
    for name in placed:
        rig.pose.bones[name].matrix = placed[name]
        bpy.context.view_layer.update()


def clear(rig):
    for bone in rig.pose.bones:
        bone.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()


def shoot(folder, name, scene, camera, centre, span, size, around=0.0):
    """One orthographic picture. around turns the camera about the character, 0 is the view in the game."""
    a = math.radians(-90.0 + around)
    camera.location = (centre[0] + 6 * math.cos(a), 6 * math.sin(a), centre[1])
    camera.rotation_euler = (math.pi / 2, 0, math.radians(around))
    camera.data.ortho_scale = span
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.render.filepath = os.path.join(folder, name + ".png")
    bpy.ops.render.render(write_still=True)


def chain(name, *angles):
    return {f"{name}.{k + 1}": a for k, a in enumerate(angles)}


# Poses of HunterPoser, simplified: absolute angles per bone and the pelvis offset.
HEROINE_POSES = {
    "idle": ({"Spine": 2, "Head": 4, **chain("Mantle", 1, 1, 0, 0, 0), **chain("Hair", 0, 0, 0, 0, 0)}, (0, 0)),
    "run": ({"Hips": -7, "Spine": -25, "Neck": -16, "Head": -2, "UpperArm.R": 25, "Forearm.R": 110, "Hand.R": 114, "UpperArm.L": -34,
             "Forearm.L": 62, "Hand.L": 40, "Thigh.R": -32, "Shin.R": -62, "Boot.R": -40, "Thigh.L": 44, "Shin.L": -20, "Boot.L": 8,
             **chain("Mantle", -52, -62, -70, -66, -76), **chain("Hair", -58, -72, -82, -74, -86)}, (0.05, -0.08)),
    "lunge": ({"Spine": -14, "Neck": -3, "Head": 5, "UpperArm.R": 88, "Forearm.R": 88, "Hand.R": 88, "UpperArm.L": -92, "Forearm.L": -86,
               "Hand.L": -86, "Thigh.R": 78, "Shin.R": 2, "Boot.R": 0, "Thigh.L": -62, "Shin.L": -66, "Boot.L": -24,
               **chain("Mantle", -50, -62, -72, -70, -80), **chain("Hair", -62, -76, -88, -82, -96)}, (0.16, -0.26)),
    "fall": ({"Spine": 2, "Head": 2, "UpperArm.R": 32, "Forearm.R": 76, "UpperArm.L": 38, "Forearm.L": 80, "Thigh.R": 18, "Shin.R": -6,
              "Thigh.L": -10, "Shin.L": -20, **chain("Mantle", -60, -90, -112, -120, -112), **chain("Hair", -90, -125, -140, -145, -140)}, (0, 0)),
}


def heroine(folder, body, part, rig, maps):
    os.makedirs(folder, exist_ok=True)
    scene, camera = stage()
    line = ink()
    pixel = 1.64 / 190
    dress(body, toon("Body", *(os.path.join(maps, f"HeroineIllustrated_{x}.png") for x in ("Lit", "Shade"))), line, 1.1 * pixel)
    dress(part, toon("Trailing", *(os.path.join(maps, f"HeroineTrailing_{x}.png") for x in ("Lit", "Shade"))), line, 1.1 * pixel)
    rig.rotation_mode = "XYZ"
    turned = rig.matrix_world.copy()
    rig.matrix_world = Matrix.Rotation(math.radians(YAW), 4, "Z") @ turned
    for name, (angles, hip) in HEROINE_POSES.items():
        pose(rig, angles, hip)
        shoot(folder, f"heroine_{name}", scene, camera, (-0.15, 0.98 + hip[1] / 2), 2.5, (960, 840))
        shoot(folder, f"heroine_{name}_game", scene, camera, (-0.05, 0.98), 300 * pixel, (300, 260))
    pose(rig, HEROINE_POSES["idle"][0])
    for around in (-60, -100, 60, 120):
        shoot(folder, f"heroine_idle_{around}", scene, camera, (-0.05, 0.95), 1.9, (800, 800), around)
    clear(rig)
    rig.matrix_world = turned
    undress(body)
    undress(part)


GOBLIN_POSES = {
    "guard": {"Spine": -24, "Neck": -10, "Head": 10, "UpperArm.R": 35, "Forearm.R": 90, "Hand.R": 75, "UpperArm.L": 30, "Forearm.L": 75,
              "Thigh.R": 24, "Shin.R": -14, "Foot.R": 0, "Thigh.L": -4, "Shin.L": -34, "Foot.L": 0, "Loincloth.Front": 27, "Loincloth.Back": -7},
    "raise": {"Spine": 10, "Neck": 16, "Head": 28, "UpperArm.R": 200, "Forearm.R": 245, "Hand.R": 205, "UpperArm.L": 75, "Forearm.L": 95,
              "Thigh.R": 28, "Shin.R": 6, "Foot.R": 0, "Thigh.L": -8, "Shin.L": -28, "Foot.L": 0, "Loincloth.Front": 30, "Loincloth.Back": -11},
    "aim": {"Spine": 3, "Neck": 0, "Head": 4, "UpperArm.L": 90, "Forearm.L": 90, "Hand.L": 90, "UpperArm.R": 72, "Forearm.R": 165,
            "Hand.R": 165, "Thigh.R": -8, "Shin.R": -26, "Foot.R": 0, "Thigh.L": 24, "Shin.L": 0, "Foot.L": 0, "Loincloth.Front": 26, "Loincloth.Back": -11},
}


def goblin(folder, name, obj, rig, maps):
    os.makedirs(folder, exist_ok=True)
    scene, camera = stage()
    pixel = 1.64 / 190
    dress(obj, toon(name, *(os.path.join(maps, f"{name}_{x}.png") for x in ("Lit", "Shade"))), ink(), 1.1 * pixel)
    upright = rig.matrix_world.copy()
    shoot(folder, f"{name}_front", scene, camera, (0.0, 0.70), 1.6, (700, 700), 90)
    rig.matrix_world = Matrix.Rotation(math.radians(YAW), 4, "Z") @ upright
    shoot(folder, f"{name}_rest", scene, camera, (0.05, 0.70), 1.6, (700, 700))
    for label in ("guard", "raise") if name == "GoblinBlade" else ("guard", "aim"):
        pose(rig, GOBLIN_POSES[label])
        shoot(folder, f"{name}_{label}", scene, camera, (0.05, 0.70), 1.6, (700, 700))
        shoot(folder, f"{name}_{label}_game", scene, camera, (0.05, 0.80), 240 * pixel, (240, 240))
    clear(rig)
    rig.matrix_world = upright
    undress(obj)
