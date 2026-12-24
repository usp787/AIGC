"""Offline mock-up: how much of the gap to plate C closes with shading, and how much with separate parts?

Renders the existing AI sculpt in Blender 5.3 only. Nothing here is imported by the game.
  blender -b --factory-startup --python docs/character-quality-study/gap_test.py -- <out_dir>
Every step uses the same mesh, albedo, camera and the finisher pose of HunterPoser.StrikePose at full extension:
  s0  control: one soft PBR material with the albedo and normal map, like AIGC/Heroine Surface
  s1  s0 with stylized shading: region colours, smoothed normals, two tones, rim, ink outline
  s2  s1 with a separate mantle and ponytail
Writes s*_game.png at the 1080p gameplay scale and s*_close.png. compare.py builds the figures from them.
"""
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
SCULPT = REPO + "/game/Assets/_Project/Forest/Heroine/Sculpt/HeroineSculpt"
RIG = REPO + "/game/Assets/_Project/Forest/Heroine/Models/Heroine.fbx"
OUT = sys.argv[sys.argv.index("--") + 1]
AXIS = Vector((0, -1, 0))   # positive angles swing a hanging limb toward +X, like RigMath
YAW = -18.0                 # the game's run and strike yaw toward the camera

# Linear RGB region palette, from plate C. The value order is the point: light tunic and skin, mid mantle, dark legs.
PALETTE = {
    "skin": ((0.78, 0.50, 0.38), (0.40, 0.18, 0.17)),
    "hair": ((0.30, 0.085, 0.040), (0.10, 0.024, 0.026)),
    "mantle": ((0.42, 0.068, 0.045), (0.15, 0.019, 0.030)),
    "tunic": ((0.80, 0.70, 0.54), (0.36, 0.30, 0.32)),
    "leather": ((0.22, 0.105, 0.050), (0.075, 0.030, 0.026)),
    "dark": ((0.105, 0.088, 0.088), (0.032, 0.026, 0.040)),
    "boot": ((0.135, 0.070, 0.040), (0.040, 0.018, 0.020)),
}
NAMES = list(PALETTE)


def rot(angle, twist=0.0, roll=0.0):
    return (Matrix.Rotation(math.radians(angle), 3, AXIS) @ Matrix.Rotation(math.radians(twist), 3, "Z")
            @ Matrix.Rotation(math.radians(roll), 3, "X"))


def two_bone(root, target, a, b):
    """Planar IK as in RigMath.TwoBone, with the knee forward. Returns absolute limb angles, 0 hanging down."""
    dx, dz = target[0] - root[0], target[1] - root[1]
    d = min(max(math.hypot(dx, dz), abs(a - b) + 1e-4), a + b - 1e-4)
    line = math.degrees(math.atan2(dx, -dz))
    upper = line + math.degrees(math.acos((a * a + d * d - b * b) / (2 * a * d)))
    u = math.radians(upper)
    k = math.radians(line)
    knee = (math.sin(u) * a, -math.cos(u) * a)
    end = (math.sin(k) * d, -math.cos(k) * d)
    return upper, math.degrees(math.atan2(end[0] - knee[0], -(end[1] - knee[1])))


def lunge():
    """HunterPoser's heroine finisher at full extension, with the pelvis lowered until both feet reach."""
    thigh, shin, ankle = 0.40, 0.39, 0.09
    hip_x, front, back = 0.16, 0.70, -0.58
    reach = (thigh + shin) * 0.995
    z = min(0.92 - 0.22 - 0.04, *(ankle + math.sqrt(reach ** 2 - min(abs(f - hip_x), reach * 0.97) ** 2) for f in (front, back)))
    fr, bl = two_bone((hip_x, z), (front, ankle), thigh, shin), two_bone((hip_x, z), (back, ankle), thigh, shin)
    return {"Hips": 0, "Spine": -14, "Neck": -3, "Head": 5, "UpperArm.R": 88, "Forearm.R": 88, "Hand.R": 88,
            "UpperArm.L": -92, "Forearm.L": -86, "Hand.L": -86, "Thigh.R": fr[0], "Shin.R": fr[1], "Boot.R": 0,
            "Thigh.L": bl[0], "Shin.L": bl[1], "Boot.L": -24, "Ponytail": -48, "Ponytail.Tip": -60, "Mantle.Back": -34}


ORDER = ["Hips", "Spine", "Neck", "Head", "Ponytail", "Ponytail.Tip", "Mantle.Back", "UpperArm.L", "Forearm.L", "Hand.L",
         "UpperArm.R", "Forearm.R", "Hand.R", "Thigh.L", "Shin.L", "Boot.L", "Thigh.R", "Shin.R", "Boot.R"]


def load():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=SCULPT + ".fbx")
    body, arm = bpy.data.objects["HeroineSculptBody"], bpy.data.objects["HeroineSculptRig"]
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=RIG)
    new = [o for o in bpy.data.objects if o not in before]
    saber = next(o for o in new if o.name.split(".0")[0] == "Saber")
    return body, arm, saber, new


def pose(arm, angles):
    bpy.context.view_layer.objects.active = arm
    placed = {}
    for name in ORDER:
        bone = arm.data.bones[name]
        rest = bone.matrix_local
        turn = rot(angles[name], roll=angles.get(name + "/roll", 0)).to_4x4()
        parent = bone.parent
        head = placed[parent.name] @ parent.matrix_local.inverted() @ rest.translation if parent else rest.translation.copy()
        m = Matrix.Translation(head) @ turn @ rest.to_3x3().to_4x4()
        placed[name] = m
        arm.pose.bones[name].matrix = m
        bpy.context.view_layer.update()
    return placed


def region_colours(body):
    """One palette region per vertex, from the albedo, smoothed over the mesh. Kept with the position for the face."""
    mesh = body.data
    img = bpy.data.images.load(SCULPT + "_Albedo.png")
    w, h = img.size
    px = np.empty(w * h * 4, np.float32)
    img.pixels.foreach_get(px)
    px = px.reshape(h, w, 4)[:, :, :3]
    uv = np.empty(len(mesh.loops) * 2, np.float32)
    mesh.uv_layers[0].data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 2)
    li = np.empty(len(mesh.loops), np.int32)
    mesh.loops.foreach_get("vertex_index", li)
    s = px[np.clip((uv[:, 1] * h).astype(int), 0, h - 1), np.clip((uv[:, 0] * w).astype(int), 0, w - 1)]
    n = len(mesh.vertices)
    col, cnt = np.zeros((n, 3)), np.zeros(n)
    np.add.at(col, li, s)
    np.add.at(cnt, li, 1)
    col /= np.maximum(cnt, 1)[:, None]
    v = np.empty(n * 3, np.float32)
    mesh.vertices.foreach_get("co", v)
    v = v.reshape(-1, 3) @ np.array(body.matrix_world.to_3x3()).T
    e = np.empty(len(mesh.edges) * 2, np.int32)
    mesh.edges.foreach_get("vertices", e)
    e = e.reshape(-1, 2)
    # Bone groups say what a vertex can be. The albedo only decides between the candidates.
    groups = {g.index: g.name for g in body.vertex_groups}
    main = [groups[max(x.groups, key=lambda g: g.weight).group] if x.groups else "Spine" for x in mesh.vertices]
    probe = {"skin": (0.55, 0.40, 0.34), "hair": (0.22, 0.10, 0.07), "mantle": (0.30, 0.10, 0.09), "tunic": (0.66, 0.63, 0.55),
             "leather": (0.26, 0.17, 0.12), "dark": (0.12, 0.10, 0.10), "boot": (0.12, 0.10, 0.10)}
    allowed = {"Head": ("skin", "hair"), "Neck": ("skin", "hair", "tunic", "mantle"), "Ponytail": ("hair",), "Ponytail.Tip": ("hair",),
               "Mantle.Back": ("mantle",), "Spine": ("tunic", "mantle"), "Hips": ("tunic", "leather", "dark"),
               "Hand.L": ("skin",), "Hand.R": ("leather",), "Forearm.R": ("leather", "dark"), "Forearm.L": ("dark", "skin"),
               "UpperArm.L": ("dark", "mantle"), "UpperArm.R": ("dark", "mantle"),
               "Thigh.L": ("dark", "tunic"), "Thigh.R": ("dark", "tunic"),
               "Shin.L": ("boot",), "Shin.R": ("boot",), "Boot.L": ("boot",), "Boot.R": ("boot",)}
    score = np.full((n, len(NAMES)), -9.0)
    def chroma(c):
        c = np.asarray(c, float)
        y = c @ np.array([0.3, 0.59, 0.11])
        return np.stack([np.sqrt(np.maximum(y, 0)) * 1.2, (c[..., 0] - y) * 3.0, (c[..., 2] - y) * 3.0], -1)
    cc = chroma(col)
    main = np.array(main)
    # The boot cuff sits just below the knee joint, so height splits trousers from boots.
    leg = np.isin(main, ("Thigh.L", "Thigh.R", "Shin.L", "Shin.R"))
    side = np.where(np.char.endswith(main, ".L"), ".L", ".R")
    main = np.where(leg, np.char.add(np.where(v[:, 2] > 0.455, "Thigh", "Shin"), side), main)
    for k, name in enumerate(NAMES):
        ok = np.isin(main, [b for b, a in allowed.items() if name in a])
        score[ok, k] = -np.linalg.norm(cc[ok] - chroma(probe[name]), axis=1)
    soft = np.exp(score * 9.0)
    soft /= soft.sum(1, keepdims=True)
    deg = np.maximum(np.bincount(e.ravel(), minlength=n), 1)[:, None]
    for _ in range(14):
        acc = np.zeros_like(soft)
        np.add.at(acc, e[:, 0], soft[e[:, 1]])
        np.add.at(acc, e[:, 1], soft[e[:, 0]])
        soft = 0.35 * soft + 0.65 * acc / deg
    region = soft.argmax(1)
    # The belt and pouch: warm brown texels around the hips.
    brown = (cc[:, 1] > 0.10) & (cc[:, 0] < 0.62) & (v[:, 2] > 0.80) & (v[:, 2] < 1.07) & np.isin(main, ("Hips", "Spine"))
    region[brown] = NAMES.index("leather")
    lit = np.array([PALETTE[x][0] for x in NAMES])[region]
    dark = np.array([PALETTE[x][1] for x in NAMES])[region]
    for name, data in (("Lit", lit), ("Dark", dark)):
        a = mesh.color_attributes.new(name, "FLOAT_COLOR", "POINT")
        a.data.foreach_set("color", np.c_[data, np.ones(n)].astype(np.float32).ravel())
    skin = np.array([x in ("skin",) for x in NAMES])[region] & (main == "Head")
    a = mesh.attributes.new("Face", "FLOAT", "POINT")
    a.data.foreach_set("value", skin.astype(np.float32))
    return region, main


def smooth_normals(body):
    """Custom normals from a smoothed copy, so small sculpt noise does not break the shadow edge."""
    copy = body.copy()
    copy.data = body.data.copy()
    bpy.context.scene.collection.objects.link(copy)
    copy.modifiers.clear()
    m = copy.modifiers.new("S", "SMOOTH")
    m.factor, m.iterations = 0.6, 30
    bpy.context.view_layer.update()
    ev = copy.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
    normals = np.empty(len(ev.vertices) * 3, np.float32)
    ev.vertices.foreach_get("normal", normals)
    normals = normals.reshape(-1, 3)
    bpy.data.objects.remove(copy)
    body.data.normals_split_custom_set_from_vertices([tuple(x) for x in normals])


def node(t, kind, **values):
    n = t.nodes.new(kind)
    for k, v in values.items():
        setattr(n, k, v)
    return n


def toon(name, lit=None, dark=None, detail=0.35, stripes=False, back=None):
    """Two tones plus rim, emission only: lit where smoothstep(N.L) says so. Vertex colours unless lit/dark are given."""
    m = bpy.data.materials.new(name)
    t = m.node_tree
    t.nodes.clear()
    L = t.links
    geo = node(t, "ShaderNodeNewGeometry")
    def dot(direction):
        d = node(t, "ShaderNodeVectorMath", operation="DOT_PRODUCT")
        d.inputs[1].default_value = Vector(direction).normalized()
        L.new(geo.outputs["Normal"], d.inputs[0])
        return d.outputs["Value"]
    def ramp(x, a, b):
        r = node(t, "ShaderNodeMapRange", interpolation_type="SMOOTHSTEP")
        r.inputs["From Min"].default_value, r.inputs["From Max"].default_value = a, b
        L.new(x, r.inputs["Value"])
        return r.outputs["Result"]
    def colour(v, attr):
        if v is None:
            return node(t, "ShaderNodeVertexColor", layer_name=attr).outputs["Color"]
        c = node(t, "ShaderNodeRGB")
        c.outputs[0].default_value = (*v, 1)
        return c.outputs[0]
    def mix(f, a, b, blend="MIX"):
        x = node(t, "ShaderNodeMix", data_type="RGBA", blend_type=blend)
        if hasattr(f, "is_output"):
            L.new(f, x.inputs[0])
        else:
            x.inputs[0].default_value = f
        L.new(a, x.inputs[6]) if hasattr(a, "is_output") else setattr(x.inputs[6], "default_value", (*a, 1))
        L.new(b, x.inputs[7]) if hasattr(b, "is_output") else setattr(x.inputs[7], "default_value", (*b, 1))
        return x.outputs[2]
    key = ramp(dot((0.62, -0.62, 0.62)), 0.18, 0.30)
    c = mix(key, colour(dark, "Dark"), colour(lit, "Lit"))
    if lit is None and detail > 0:
        tex = node(t, "ShaderNodeTexImage")
        tex.image = bpy.data.images.load(SCULPT + "_Albedo.png", check_existing=True)
        face = node(t, "ShaderNodeAttribute", attribute_name="Face")
        # The painted face carries the eyes and brows, so it keeps most of its albedo. Elsewhere the albedo is a hint.
        hint = mix(detail, c, mix(1.0, c, mix(1.0, tex.outputs[0], (2.6, 2.6, 2.6), "MULTIPLY"), "MULTIPLY"))
        painted = mix(1.0, tex.outputs[0], mix(key, (0.62, 0.45, 0.50), (1.30, 1.12, 1.0)), "MULTIPLY")
        c = mix(mix(1.0, face.outputs["Color"], (0.75, 0.75, 0.75), "MULTIPLY"), hint, painted)
    rim = node(t, "ShaderNodeMath", operation="MULTIPLY")
    facing = node(t, "ShaderNodeLayerWeight")
    facing.inputs["Blend"].default_value = 0.5
    L.new(ramp(facing.outputs["Facing"], 0.62, 0.74), rim.inputs[0])
    L.new(ramp(dot((-0.8, 0.15, 0.6)), 0.10, 0.35), rim.inputs[1])
    c = mix(rim.outputs[0], c, (0.30, 0.46, 0.62), "ADD")
    if back is not None:
        c = mix(geo.outputs["Backfacing"], c, colour(back, None))
    e = node(t, "ShaderNodeEmission")
    L.new(c, e.inputs["Color"])
    L.new(e.outputs[0], node(t, "ShaderNodeOutputMaterial").inputs["Surface"])
    return m


def plain():
    """Close to the game's present material: soft PBR, full albedo, normal map, low key."""
    m = bpy.data.materials.new("Plain")
    t = m.node_tree
    b = t.nodes.get("Principled BSDF") or node(t, "ShaderNodeBsdfPrincipled")
    if not t.nodes.get("Material Output"):
        t.links.new(b.outputs[0], node(t, "ShaderNodeOutputMaterial").inputs["Surface"])
    tex = node(t, "ShaderNodeTexImage")
    tex.image = bpy.data.images.load(SCULPT + "_Albedo.png", check_existing=True)
    nor = node(t, "ShaderNodeTexImage")
    nor.image = bpy.data.images.load(SCULPT + "_Normal.png")
    nor.image.colorspace_settings.name = "Non-Color"
    nm = node(t, "ShaderNodeNormalMap")
    nm.inputs["Strength"].default_value = 0.85
    t.links.new(nor.outputs[0], nm.inputs["Color"])
    t.links.new(nm.outputs[0], b.inputs["Normal"])
    t.links.new(tex.outputs[0], b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = 0.86
    return m


def ink():
    m = bpy.data.materials.new("Ink")
    m.use_backface_culling = True
    t = m.node_tree
    t.nodes.clear()
    e = node(t, "ShaderNodeEmission")
    e.inputs[0].default_value = (0.012, 0.007, 0.010, 1)
    t.links.new(e.outputs[0], node(t, "ShaderNodeOutputMaterial").inputs["Surface"])
    return m


def outline(o, material, width):
    o.data.materials.append(material)
    m = o.modifiers.new("Outline", "SOLIDIFY")
    m.thickness, m.offset = width, 1.0
    m.use_flip_normals, m.use_rim = True, False
    m.material_offset = len(o.data.materials) - 1


def mantle(anchor, mats, width):
    """A cloth wing from the collar, streaming behind her like plate C. Two-sided, with a torn hem."""
    nu, nv = 40, 60
    v, f = [], []
    for j in range(nv + 1):
        s = j / nv
        for i in range(nu + 1):
            a = i / nu * 2 - 1
            spread = 0.17 + 0.10 * math.sin(s * math.pi * 0.75)
            length = 1.02 * (1.0 - 0.16 * a * a) * (1 + 0.05 * math.sin(a * 11) * (s > 0.9))
            x = -0.05 - length * s * 0.93 + 0.05 * (1 - s) * (1 - abs(a))
            z = 0.06 - 0.44 * s ** 1.25 + 0.055 * math.sin(s * 7.2 + a * 1.4) * s - 0.13 * a * s
            y = a * spread + 0.030 * math.sin(s * 9.0) * s + 0.03 * math.sin(a * 9 + s * 3) * s
            z += 0.024 * math.sin(a * 12.0 + s * 2.0) * (0.3 + s)
            v.append(anchor + Vector((x, y, z)))
    for j in range(nv):
        for i in range(nu):
            k = j * (nu + 1) + i
            f.append((k, k + nu + 1, k + nu + 2, k + 1))
    return part("Mantle part", v, f, mats, width)


def tail(anchor, mats, width):
    """A high ponytail of seven tapered locks that share one S-curve."""
    v, f = [], []
    rng = np.random.default_rng(4)
    for lock in range(9):
        a = lock / 9 * math.tau
        spread = Vector((0, math.cos(a), math.sin(a))) * (0.026 if lock else 0)
        length = rng.uniform(0.40, 0.60)
        fan = rng.uniform(-0.10, 0.14)
        phase = rng.uniform(-0.5, 0.5)
        base = len(v)
        n, k = 26, 8
        for j in range(n + 1):
            s = j / n
            c = anchor + spread * (1 + 1.6 * s) + Vector((-length * s, 0.05 * math.cos(a) * s,
                0.075 * math.sin(s * 5.4 + phase) * (0.4 + s) + fan * s - 0.05 * s * s))
            r = (0.034 * math.sin(min(1, s * 5 + 0.35) * math.pi / 2)) * (1 - s ** 2.2) + 0.001
            for q in range(k):
                b = q / k * math.tau
                v.append(c + Vector((0, math.cos(b) * r, math.sin(b) * r * 0.8)))
        for j in range(n):
            for q in range(k):
                p, r = base + j * k + q, base + j * k + (q + 1) % k
                f.append((p, p + k, r + k, r))
    return part("Tail part", v, f, mats, width)


def part(name, v, f, mats, width):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(v, [], f)
    mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
    mesh.update()
    o = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(o)
    mesh.materials.append(mats[0])
    outline(o, mats[1], width)
    return o


def main():
    os.makedirs(OUT, exist_ok=True)
    body, arm, saber, extra = load()
    region_colours(body)
    for o in extra:
        if o.type == "MESH" and o is not saber:
            o.hide_render = True
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.eevee.taa_render_samples = 32
    scene.view_settings.view_transform = "Standard"
    scene.render.film_transparent = True
    world = bpy.data.worlds.new("W")
    scene.world = world
    bg = world.node_tree.nodes.get("Background") or world.node_tree.nodes.new("ShaderNodeBackground")
    bg.inputs[0].default_value = (0.20, 0.27, 0.38, 1)
    bg.inputs[1].default_value = 0.75
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
    sun.data.energy, sun.data.color = 1.1, (0.80, 0.88, 1.0)
    sun.rotation_euler = Vector((0.5, -0.6, 0.7)).to_track_quat("Z", "Y").to_euler()
    scene.collection.objects.link(sun)
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    cam.data.type = "ORTHO"

    turn = bpy.data.objects.new("Turn", None)
    scene.collection.objects.link(turn)
    arm.parent = turn
    if body.parent is None:
        body.parent = turn
    px = 1.64 / 190
    ink_mat = ink()
    toon_mat, plain_mat = toon("Toon"), plain()
    steel = toon("Steel", (0.72, 0.78, 0.84), (0.20, 0.25, 0.33))
    hair_mat = toon("Hair part", *PALETTE["hair"])
    cloth_mat = toon("Cloth part", *PALETTE["mantle"], back=(0.33, 0.25, 0.20))

    steps = [("s0", False, False), ("s1", True, False), ("s2", True, True)]
    angles = lunge()
    smoothed = False
    parts = []
    for name, is_toon, separate in steps:
        body.data.materials.clear()
        body.modifiers.remove(body.modifiers["Outline"]) if "Outline" in body.modifiers else None
        if is_toon and not smoothed:
            smooth_normals(body)
            smoothed = True
        body.data.materials.append(toon_mat if is_toon else plain_mat)
        if is_toon:
            outline(body, ink_mat, 1.1 * px)
        placed = pose(arm, angles)
        hand = placed["Hand.R"] @ arm.data.bones["Hand.R"].matrix_local.inverted()
        saber.parent = None
        grip = arm.data.bones["Hand.R"].head_local + Vector((0.0, 0.0, -0.085))
        saber.matrix_world = turn.matrix_world @ Matrix.Translation(hand @ grip) @ rot(2, roll=90).to_4x4() @ Matrix.Diagonal((*saber.matrix_world.to_scale(), 1))
        world_saber = saber.matrix_world.copy()
        saber.parent = turn
        saber.matrix_world = world_saber
        if is_toon:
            saber.data.materials.clear()
            saber.data.materials.append(steel)
        for o in parts:
            bpy.data.objects.remove(o)
        parts = []
        if separate:
            m = placed["Spine"] @ arm.data.bones["Spine"].matrix_local.inverted()
            h = placed["Head"] @ arm.data.bones["Head"].matrix_local.inverted()
            parts = [mantle(m @ Vector((-0.02, 0, 1.40)), (cloth_mat, ink_mat), 1.1 * px),
                     tail(h @ Vector((-0.105, 0, 1.655)), (hair_mat, ink_mat), 1.1 * px)]
            for o in parts:
                o.parent = turn
            # The old curl would show under the new tail.
            g = [body.vertex_groups[x].index for x in ("Ponytail", "Ponytail.Tip")]
            hidden = body.vertex_groups.get("Hidden") or body.vertex_groups.new(name="Hidden")
            hidden.add([x.index for x in body.data.vertices if sum(y.weight for y in x.groups if y.group in g) > 0.12], 1.0, "REPLACE")
            mask = body.modifiers.new("Mask", "MASK")
            mask.vertex_group, mask.invert_vertex_group = "Hidden", True
        turn.rotation_euler = (0, 0, math.radians(YAW))
        bpy.context.view_layer.update()
        ev = body.evaluated_get(bpy.context.evaluated_depsgraph_get())
        low = min((ev.matrix_world @ x.co).z for x in ev.data.vertices)
        for kind, w, h, span, cx, cz in (("game", 480, 300, 480 * px, 0.25, 0.86), ("close", 1300, 820, 2.75, 0.22, 0.62)):
            scene.render.resolution_x, scene.render.resolution_y = w, h
            cam.data.ortho_scale = span
            cam.location = (cx, -6, cz + low)
            cam.rotation_euler = (math.radians(90), 0, 0)
            scene.render.filepath = os.path.join(OUT, f"{name}_{kind}.png")
            bpy.ops.render.render(write_still=True)
        print("STEP", name, "ground", round(low, 3))


main()
