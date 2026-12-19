"""Phase 3A blockout models: the Neon V1 hunter, two goblins, an arrow and forest props.

Every mesh is generated from code so the blockout can be regenerated or edited by hand in the saved .blend
files. Characters are articulated, not skinned: each joint is a mesh or empty whose origin is the pivot, with
identity rest rotation. Unity drives the joints by name (see HunterPoser and GoblinPoser), so a replacement
model keeps working when it keeps the joint names, pivots, scale and facing.

Conventions, written in Unity coordinates (metres): +X is the character's facing, +Y is up and -Z points at the
gameplay camera, which is the character's right side. Feet rest on Y = 0.

Axes: the FBX export (forward -Z, up Y) rotates root objects by -90 degrees about X, and Unity's import then
negates Z. Each root object therefore carries +90 degrees about X in Blender, which cancels the export rotation,
and everything below a root is authored in Y-up local axes with Z negated (U()). Unity then imports every node
with identity rotation and the coordinates written here. The model stands upright in Blender as well.
ForestAssetTests checks the result.

Run from the repository root:
    blender -b --factory-startup --python art/blender/phase3a_blockout.py
Outputs: art/characters/*/..._blockout.blend, art/environments/forest/forest_props_blockout.blend and FBX files
in game/Assets/_Project/Forest/Models/. To rewrite only some of them, list the models after `--`:
    blender -b --factory-startup --python art/blender/phase3a_blockout.py -- --only Arrow,GoblinArcher
Model names: Hunter, GoblinBlade, GoblinArcher, Arrow and ForestProps. A new material name also needs a Unity
material: run Tools > AIGC > Forest > Refresh Model Materials afterwards.
"""

import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector, noise

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
MODELS = os.path.join(REPO, "game", "Assets", "_Project", "Forest", "Models")

# Preview colours only. Unity remaps these material names to its own URP materials.
COLOURS = {
    "Coat": (0.16, 0.18, 0.27), "Lining": (0.46, 0.08, 0.07), "Trousers": (0.12, 0.12, 0.13),
    "Leather": (0.32, 0.19, 0.11), "Boot": (0.24, 0.14, 0.09), "Brass": (0.80, 0.60, 0.26),
    "Scarf": (0.66, 0.12, 0.08), "Cuff": (0.56, 0.14, 0.10), "Hat": (0.17, 0.15, 0.23),
    "Shade": (0.16, 0.11, 0.10), "Hair": (0.09, 0.07, 0.06), "Steel": (0.74, 0.78, 0.82),
    "GoblinSkin": (0.38, 0.44, 0.27), "GoblinRag": (0.36, 0.25, 0.15), "GoblinLeather": (0.22, 0.15, 0.10),
    "GoblinEye": (0.95, 0.78, 0.22), "Iron": (0.38, 0.38, 0.40), "IronEdge": (0.70, 0.72, 0.74),
    "Hood": (0.25, 0.23, 0.15), "Bow": (0.40, 0.27, 0.15), "String": (0.82, 0.78, 0.66),
    "Fletch": (0.70, 0.16, 0.12), "Bark": (0.24, 0.17, 0.12), "BarkDark": (0.13, 0.10, 0.08),
    "Needles": (0.13, 0.21, 0.17), "Rock": (0.42, 0.43, 0.41), "Moss": (0.25, 0.33, 0.16),
    "Grass": (0.27, 0.36, 0.17), "Root": (0.26, 0.18, 0.12), "Ceramic": (0.78, 0.80, 0.80),
    "Rope": (0.46, 0.38, 0.26), "LanternIron": (0.12, 0.11, 0.10), "Bone": (0.90, 0.87, 0.78),
}


def U(x, y, z):
    """Unity position to Blender local position below a root object. See the module notes on axes."""
    return Vector((x, y, -z))


# --------------------------------------------------------------------------------------------------------------
# Geometry in Unity space. Each generator returns (verts, faces). Winding is fixed later by recalculating normals.

def lathe(profile, seg=16, sx=1.0, sz=1.0, rfun=None, phase=0.0):
    """Surface of revolution about +Y. profile: (radius, y) pairs from bottom to top."""
    verts, faces, rings = [], [], []
    for j, (r, y) in enumerate(profile):
        if r <= 1e-6:
            rings.append([len(verts)])
            verts.append((0.0, y, 0.0))
            continue
        ring = []
        for i in range(seg):
            a = 2.0 * math.pi * i / seg + phase
            rr = r * (rfun(j, i, a) if rfun else 1.0)
            ring.append(len(verts))
            verts.append((math.cos(a) * rr * sx, y, math.sin(a) * rr * sz))
        rings.append(ring)
    for a_ring, b_ring in zip(rings, rings[1:]):
        if len(a_ring) == 1 and len(b_ring) == 1:
            continue
        if len(a_ring) == 1:
            faces += [[a_ring[0], b_ring[(i + 1) % seg], b_ring[i]] for i in range(seg)]
        elif len(b_ring) == 1:
            faces += [[a_ring[i], a_ring[(i + 1) % seg], b_ring[0]] for i in range(seg)]
        else:
            faces += [[a_ring[i], a_ring[(i + 1) % seg], b_ring[(i + 1) % seg], b_ring[i]] for i in range(seg)]
    if len(rings[0]) > 1:
        faces.append(list(reversed(rings[0])))
    if len(rings[-1]) > 1:
        faces.append(list(rings[-1]))
    return verts, faces


def ellipsoid(r, seg=12, rings=8):
    rx, ry, rz = r
    profile = [(math.sin(math.pi * k / rings), -math.cos(math.pi * k / rings) * ry) for k in range(rings + 1)]
    profile[0] = (0.0, -ry)
    profile[-1] = (0.0, ry)
    return lathe(profile, seg, rx, rz)


def box(size):
    sx, sy, sz = (s / 2.0 for s in size)
    verts = [(x, y, z) for x in (-sx, sx) for y in (-sy, sy) for z in (-sz, sz)]
    faces = [[0, 1, 3, 2], [4, 6, 7, 5], [0, 4, 5, 1], [2, 3, 7, 6], [0, 2, 6, 4], [1, 5, 7, 3]]
    return verts, faces


def limb(length, r0, r1, seg=10, sx=1.0, sz=1.0):
    """Tapered capsule from the origin down to (0, -length, 0)."""
    profile = [(0.0, r0 * 0.55), (r0 * 0.8, r0 * 0.3), (r0, 0.0), (r1, -length), (r1 * 0.8, -length - r1 * 0.3),
               (0.0, -length - r1 * 0.55)]
    return lathe(list(reversed(profile)), seg, sx, sz)


def tube(points, radii, seg=8):
    """Closed tube swept through 3D points."""
    pts = [Vector(p) for p in points]
    if not hasattr(radii, "__len__"):
        radii = [radii] * len(pts)
    verts, faces = [], []
    ref = Vector((0.0, 0.0, 1.0))
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        if abs(t.dot(ref)) > 0.95:
            ref = Vector((1.0, 0.0, 0.0))
        n = t.cross(ref).normalized()
        b = t.cross(n).normalized()
        for k in range(seg):
            a = 2.0 * math.pi * k / seg
            verts.append(tuple(p + radii[i] * (math.cos(a) * n + math.sin(a) * b)))
    for i in range(len(pts) - 1):
        for k in range(seg):
            a0, a1 = i * seg + k, i * seg + (k + 1) % seg
            faces.append([a0, a1, a1 + seg, a0 + seg])
    faces.append(list(reversed(range(seg))))
    faces.append([(len(pts) - 1) * seg + k for k in range(seg)])
    return verts, faces


def strip(points, widths, thick):
    """Flat blade in the XY plane: width across the path, thickness along Z."""
    pts = [Vector((p[0], p[1], 0.0)) for p in points]
    verts, faces = [], []
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        n = Vector((-t.y, t.x, 0.0))
        w = max(widths[i], 0.002) / 2.0
        for side in (w, -w):
            for z in (thick / 2.0, -thick / 2.0):
                verts.append(tuple(p + n * side + Vector((0.0, 0.0, z))))
    for i in range(len(pts) - 1):
        a, b = 4 * i, 4 * (i + 1)
        faces += [[a, b, b + 2, a + 2], [a + 1, a + 3, b + 3, b + 1], [a, a + 1, b + 1, b], [a + 2, b + 2, b + 3, a + 3]]
    last = 4 * (len(pts) - 1)
    faces += [[0, 2, 3, 1], [last, last + 1, last + 3, last + 2]]
    return verts, faces


def slab(corners, axis, thick):
    """Quad (four corners in order) extruded along an axis by a thickness, centred on the quad."""
    a = Vector(axis).normalized() * (thick / 2.0)
    verts = [tuple(Vector(c) + a) for c in corners] + [tuple(Vector(c) - a) for c in corners]
    faces = [[0, 1, 2, 3], [7, 6, 5, 4], [0, 4, 5, 1], [1, 5, 6, 2], [2, 6, 7, 3], [3, 7, 4, 0]]
    return verts, faces


def rock(r, seed, seg=9, rings=6, rough=0.22):
    verts, faces = ellipsoid(r, seg, rings)
    offset = Vector((seed * 7.31, seed * 3.17, seed * 5.53))
    out = []
    for v in verts:
        vv = Vector(v)
        d = vv.normalized() if vv.length > 1e-6 else Vector((0.0, 1.0, 0.0))
        k = 1.0 + rough * noise.noise(d * 1.7 + offset)
        out.append(tuple(vv * k))
    return out, faces


def lumpy_box(size, seed, rough=0.12, cuts=2):
    """Subdivided box with smooth noise, for stones and moss slabs."""
    sx, sy, sz = size
    verts, faces, index = [], [], {}
    n = cuts + 1

    def vid(x, y, z):
        key = (x, y, z)
        if key not in index:
            p = Vector(((x / n - 0.5) * sx, (y / n - 0.5) * sy, (z / n - 0.5) * sz))
            d = Vector((p.x / sx, p.y / sy, p.z / sz))
            # Pull corners in for a rounded block, then add noise.
            p *= 1.0 - 0.18 * (abs(d.x) * abs(d.y) + abs(d.y) * abs(d.z) + abs(d.x) * abs(d.z))
            p += d.normalized() * rough * min(size) * noise.noise(d * 2.3 + Vector((seed, seed * 1.7, seed * 0.3)))
            index[key] = len(verts)
            verts.append(tuple(p))
        return index[key]

    for a in range(n):
        for b in range(n):
            faces.append([vid(a, b, 0), vid(a + 1, b, 0), vid(a + 1, b + 1, 0), vid(a, b + 1, 0)])
            faces.append([vid(a, b, n), vid(a, b + 1, n), vid(a + 1, b + 1, n), vid(a + 1, b, n)])
            faces.append([vid(a, 0, b), vid(a, 0, b + 1), vid(a + 1, 0, b + 1), vid(a + 1, 0, b)])
            faces.append([vid(a, n, b), vid(a + 1, n, b), vid(a + 1, n, b + 1), vid(a, n, b + 1)])
            faces.append([vid(0, a, b), vid(0, a + 1, b), vid(0, a + 1, b + 1), vid(0, a, b + 1)])
            faces.append([vid(n, a, b), vid(n, a, b + 1), vid(n, a + 1, b + 1), vid(n, a + 1, b)])
    return verts, faces


def rot(x=0.0, y=0.0, z=0.0):
    """Rotation in Unity's Euler order (Z, then X, then Y), degrees. Applied to Unity-space points."""
    # As functions on coordinate triples, Unity's axis rotations match the standard rotation matrices.
    rx, ry, rz = (math.radians(v) for v in (x, y, z))
    return Matrix.Rotation(ry, 3, "Y") @ Matrix.Rotation(rx, 3, "X") @ Matrix.Rotation(rz, 3, "Z")


class Part:
    """Accumulates pieces for one joint mesh, in the joint's local Unity space."""

    def __init__(self):
        self.verts, self.faces, self.mats, self.smooth = [], [], [], []

    def add(self, geo, mat, at=(0.0, 0.0, 0.0), r=None, smooth=True, scale=None):
        verts, faces = geo
        base = len(self.verts)
        for v in verts:
            p = Vector(v)
            if scale:
                p = Vector((p.x * scale[0], p.y * scale[1], p.z * scale[2]))
            if r is not None:
                p = r @ p
            self.verts.append(p + Vector(at))
        for f in faces:
            self.faces.append([base + i for i in f])
            self.mats.append(mat)
            self.smooth.append(smooth)
        return self

    def to_mesh(self, name):
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata([U(*v) for v in self.verts], [], self.faces)
        names = []
        for m in self.mats:
            if m not in names:
                names.append(m)
        for m in names:
            mesh.materials.append(material(m))
        for poly, m, s in zip(mesh.polygons, self.mats, self.smooth):
            poly.material_index = names.index(m)
            poly.use_smooth = s
        bm = bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(mesh)
        bm.free()
        mesh.update()
        return mesh


def material(name):
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name)
        rgb = COLOURS[name]
        mat.diffuse_color = (*rgb, 1.0)
        tree = getattr(mat, "node_tree", None)
        if tree is not None:
            bsdf = tree.nodes.get("Principled BSDF")
            if bsdf is not None:
                bsdf.inputs["Base Color"].default_value = (*rgb, 1.0)
    return mat


# --------------------------------------------------------------------------------------------------------------
# Scene helpers

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0


def joint(name, parent, offset, part=None):
    """Creates a joint: a mesh object when the part has geometry, otherwise an empty."""
    data = part.to_mesh(name) if part is not None and part.verts else None
    obj = bpy.data.objects.new(name, data)
    if data is None:
        obj.empty_display_size = 0.04
    bpy.context.scene.collection.objects.link(obj)
    obj.parent = parent
    if parent is None:
        # Cancels the export's root rotation. A root's location is in Blender world axes.
        obj.rotation_euler = (math.pi / 2.0, 0.0, 0.0)
        obj.location = Vector((offset[0], offset[2], offset[1]))
    else:
        obj.location = U(*offset)
    return obj


def export(roots, filename, blend):
    bpy.ops.object.select_all(action="DESELECT")

    def select(obj):
        obj.select_set(True)
        for child in obj.children:
            select(child)

    for root in roots:
        select(root)
    bpy.context.view_layer.objects.active = roots[0]
    os.makedirs(MODELS, exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(MODELS, filename), use_selection=True, object_types={"EMPTY", "MESH"},
        use_mesh_modifiers=True, mesh_smooth_type="FACE", add_leaf_bones=False, bake_anim=False,
        axis_forward="-Z", axis_up="Y", bake_space_transform=False, apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        use_custom_props=False, path_mode="STRIP", embed_textures=False)
    os.makedirs(os.path.dirname(blend), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=blend, compress=True)
    print(f"[phase3a] wrote {filename} and {os.path.relpath(blend, REPO)}")


# --------------------------------------------------------------------------------------------------------------
# Hunter: collider 0.8 x 1.64. Broad brim, red scarf, brass pauldron, split coat, curved saber.

def build_hunter():
    reset()
    root = joint("Hunter", None, (0.0, 0.0, 0.0))

    hips = Part()
    hips.add(ellipsoid((0.125, 0.10, 0.155)), "Trousers")
    hips.add(lathe([(0.168, -0.11), (0.172, -0.02), (0.158, 0.08)], 16, 0.86, 1.0), "Coat")
    hips.add(lathe([(0.163, 0.035), (0.163, 0.085)], 16, 0.88, 1.0), "Leather", smooth=False)
    hips.add(box((0.035, 0.055, 0.07)), "Brass", at=(0.142, 0.06, 0.0), smooth=False)
    hips.add(tube([(-0.06, 0.0, 0.0), (0.12, 0.03, 0.0)], 0.036, 10), "Brass", at=(0.0, -0.04, -0.185))
    hips.add(ellipsoid((0.02, 0.038, 0.038), 8, 5), "Cuff", at=(0.125, -0.008, -0.185))
    hips.add(box((0.10, 0.09, 0.05)), "Leather", at=(-0.10, -0.03, -0.14), smooth=False)
    j_hips = joint("Hips", root, (0.0, 0.90, 0.0), hips)

    for side, z in (("L", 0.085), ("R", -0.085)):
        thigh = Part().add(limb(0.40, 0.078, 0.06), "Trousers")
        thigh.add(ellipsoid((0.05, 0.055, 0.058), 10, 6), "Leather", at=(0.045, -0.39, 0.0))
        j_thigh = joint(f"Thigh.{side}", j_hips, (0.0, -0.05, z), thigh)
        shin = Part().add(limb(0.36, 0.058, 0.05), "Trousers")
        shin.add(lathe([(0.066, -0.35), (0.07, -0.16), (0.082, -0.15), (0.084, -0.09), (0.07, -0.085)], 12), "Boot")
        j_shin = joint(f"Shin.{side}", j_thigh, (0.0, -0.40, 0.0), shin)
        boot = Part()
        boot.add(box((0.20, 0.085, 0.10)), "Boot", at=(0.045, -0.045, 0.0), smooth=False)
        boot.add(ellipsoid((0.065, 0.045, 0.052), 10, 6), "Boot", at=(0.135, -0.048, 0.0))
        boot.add(box((0.235, 0.02, 0.104)), "Leather", at=(0.06, -0.081, 0.0), smooth=False)
        boot.add(box((0.03, 0.03, 0.11)), "Brass", at=(0.02, -0.01, 0.0), smooth=False)
        joint(f"Boot.{side}", j_shin, (0.0, -0.36, 0.0), boot)

    # Split coat. Side plates sit outside the legs (|z| > 0.165), so legs swing between them without clipping.
    # The front pair opens at the chest line and the back pair has a centre vent. Red lining shows at the edges.
    z_out = 0.18
    front = Part()
    back = Part()
    for z in (z_out, -z_out):
        front.add(slab([(-0.03, 0.0, z), (0.15, 0.0, z), (0.19, -0.33, z), (-0.01, -0.33, z)], (0, 0, 1), 0.02), "Coat", smooth=False)
        front.add(slab([(0.15, 0.0, z * 0.97), (0.165, 0.0, z * 0.97), (0.205, -0.335, z * 0.97), (0.19, -0.335, z * 0.97)],
                       (0, 0, 1), 0.024), "Lining", smooth=False)
        front.add(slab([(-0.01, -0.315, z * 0.97), (0.19, -0.315, z * 0.97), (0.19, -0.345, z * 0.97), (-0.01, -0.345, z * 0.97)],
                       (0, 0, 1), 0.022), "Lining", smooth=False)
        back.add(slab([(-0.17, 0.0, z), (0.02, 0.0, z), (0.0, -0.42, z), (-0.24, -0.42, z)], (0, 0, 1), 0.02), "Coat", smooth=False)
        back.add(slab([(-0.24, -0.405, z * 0.97), (0.0, -0.405, z * 0.97), (0.0, -0.435, z * 0.97), (-0.24, -0.435, z * 0.97)],
                      (0, 0, 1), 0.022), "Lining", smooth=False)
        s = 1.0 if z > 0 else -1.0
        back.add(slab([(-0.17, 0.0, s * 0.02), (-0.17, 0.0, z), (-0.24, -0.42, z), (-0.24, -0.42, s * 0.02)], (1, 0, -0.17), 0.02),
                 "Coat", smooth=False)
        back.add(slab([(-0.175, 0.0, s * 0.012), (-0.175, 0.0, s * 0.03), (-0.245, -0.43, s * 0.03), (-0.245, -0.43, s * 0.012)],
                      (1, 0, -0.17), 0.02), "Lining", smooth=False)
    joint("CoatTail.Front", j_hips, (0.0, -0.06, 0.0), front)
    joint("CoatTail.Back", j_hips, (0.0, -0.06, 0.0), back)

    spine = Part()
    spine.add(lathe([(0.0, -0.02), (0.135, 0.0), (0.142, 0.14), (0.15, 0.30), (0.12, 0.39), (0.06, 0.43), (0.0, 0.44)],
                    16, 0.95, 1.28), "Coat")
    # Lapels and a diagonal strap across the chest.
    spine.add(box((0.02, 0.26, 0.05)), "Leather", at=(0.138, 0.24, -0.045), r=rot(x=14.0), smooth=False)
    spine.add(box((0.02, 0.26, 0.05)), "Leather", at=(0.138, 0.24, 0.045), r=rot(x=-14.0), smooth=False)
    spine.add(box((0.30, 0.04, 0.39)), "Leather", at=(0.0, 0.2, 0.0), r=rot(x=38.0), scale=(1.0, 1.0, 1.0), smooth=False)
    for k in range(3):
        spine.add(ellipsoid((0.012, 0.012, 0.012), 6, 4), "Brass", at=(0.15, 0.10 + 0.07 * k, 0.0))
    spine.add(lathe([(0.075, 0.38), (0.088, 0.46), (0.096, 0.50)], 14, 1.0, 1.1), "Coat")
    j_spine = joint("Spine", j_hips, (0.0, 0.07, 0.0), spine)

    neck = Part().add(lathe([(0.046, 0.0), (0.044, 0.09)], 10), "Shade")
    j_neck = joint("Neck", j_spine, (0.0, 0.42, 0.0), neck)
    head = Part()
    head.add(ellipsoid((0.096, 0.115, 0.086), 14, 9), "Shade", at=(0.012, 0.10, 0.0))
    head.add(ellipsoid((0.085, 0.08, 0.088), 12, 7), "Hair", at=(-0.022, 0.125, 0.0))
    head.add(ellipsoid((0.022, 0.03, 0.02), 6, 4), "Shade", at=(0.105, 0.085, 0.0))
    j_head = joint("Head", j_neck, (0.0, 0.08, 0.0), head)

    # Broad brim, sides cocked up, front dipping slightly. Separate joint so a helmet can replace it.
    brim_profile = [(0.0, -0.004), (0.10, -0.006), (0.20, -0.004), (0.272, 0.0), (0.27, 0.012), (0.19, 0.01),
                    (0.10, 0.012), (0.0, 0.014)]
    bv, bf = lathe(brim_profile, 24)
    brim = []
    for x, y, z in bv:
        rr = math.hypot(x, z) / 0.27
        brim.append((x, y + 0.055 * (z / 0.27) ** 2 * rr - 0.022 * max(x, 0.0) / 0.27 + 0.03 * max(-x, 0.0) / 0.27, z))
    hat = Part()
    hat.add((brim, bf), "Hat", at=(0.012, 0.0, 0.0), scale=(1.0, 1.0, 1.04))
    hat.add(lathe([(0.112, 0.0), (0.108, 0.07), (0.098, 0.115), (0.07, 0.135), (0.0, 0.14)], 16, 1.0, 0.9), "Hat")
    hat.add(lathe([(0.115, 0.005), (0.115, 0.03)], 16, 1.0, 0.92), "Leather", smooth=False)
    hat.add(box((0.012, 0.045, 0.034)), "Brass", at=(0.102, 0.06, -0.03), r=rot(y=-25.0), smooth=False)
    joint("Headwear", j_head, (0.0, 0.165, 0.0), hat)

    scarf = Part()
    scarf.add(lathe([(0.09, -0.04), (0.105, 0.0), (0.098, 0.05), (0.08, 0.07)], 14, 1.0, 1.1), "Scarf")
    scarf.add(ellipsoid((0.05, 0.075, 0.06), 10, 6), "Scarf", at=(0.095, -0.05, -0.02))
    j_scarf = joint("Scarf", j_spine, (0.02, 0.39, 0.0), scarf)
    tail = Part().add(strip([(0.0, 0.0), (-0.1, -0.02), (-0.2, -0.05), (-0.27, -0.09)], [0.075, 0.07, 0.06, 0.035], 0.016),
                      "Scarf", smooth=False)
    joint("ScarfTail", j_scarf, (-0.07, 0.0, -0.05), tail)

    for side, z in (("L", 0.19), ("R", -0.19)):
        upper = Part().add(limb(0.27, 0.058, 0.048), "Coat")
        if side == "R":
            upper.add(ellipsoid((0.105, 0.075, 0.105), 12, 6), "Brass", at=(0.0, 0.01, -0.012))
            upper.add(ellipsoid((0.095, 0.045, 0.1), 12, 5), "Leather", at=(0.0, -0.055, -0.01))
            upper.add(ellipsoid((0.088, 0.035, 0.094), 12, 5), "Brass", at=(0.0, -0.095, -0.008))
        else:
            upper.add(ellipsoid((0.09, 0.06, 0.09), 12, 6), "Leather", at=(0.0, 0.01, 0.01))
        j_upper = joint(f"UpperArm.{side}", j_spine, (0.0, 0.355, z), upper)
        fore = Part().add(limb(0.24, 0.047, 0.04), "Coat")
        fore.add(lathe([(0.057, -0.245), (0.062, -0.15), (0.05, -0.14)], 12), "Cuff")
        j_fore = joint(f"Forearm.{side}", j_upper, (0.0, -0.27, 0.0), fore)
        hand = Part().add(ellipsoid((0.045, 0.058, 0.04), 10, 6), "Leather", at=(0.008, -0.045, 0.0))
        j_hand = joint(f"Hand.{side}", j_fore, (0.0, -0.24, 0.0), hand)
        if side == "R":
            build_saber(j_hand)


def build_saber(hand):
    """Curved saber gripped in the fist. Blade along +X with the edge facing -Y, so it points forward when the
    arm hangs. The tip curves up toward the back edge."""
    saber = Part()
    saber.add(tube([(-0.065, 0.0, 0.0), (0.055, 0.0, 0.0)], [0.017, 0.019], 8), "Leather")
    saber.add(ellipsoid((0.02, 0.02, 0.02), 8, 5), "Brass", at=(-0.078, 0.0, 0.0))
    saber.add(box((0.016, 0.075, 0.034)), "Brass", at=(0.065, -0.008, 0.0), smooth=False)
    saber.add(tube([(0.063, -0.04, 0.0), (0.035, -0.075, 0.0), (-0.02, -0.082, 0.0), (-0.065, -0.05, 0.0),
                    (-0.078, -0.012, 0.0)], 0.0075, 6), "Brass")
    n = 12
    length = 0.80
    path = [(0.072 + length * t, 0.085 * t * t) for t in (k / n for k in range(n + 1))]
    widths = [0.04 - 0.012 * (k / n) if k < n - 1 else (0.022 if k == n - 1 else 0.002) for k in range(n + 1)]
    saber.add(strip(path, widths, 0.008), "Steel", smooth=False)
    j_saber = joint("Saber", hand, (0.0, -0.055, 0.0), saber)
    joint("Saber.Tip", j_saber, (0.072 + length, 0.085, 0.0))


# --------------------------------------------------------------------------------------------------------------
# Goblins. Shared skeleton names: Hips, Thigh/Shin/Foot.L/R, Spine, Neck, Head, UpperArm/Forearm/Hand.L/R.

def goblin_body(root, hip_y, thigh, shin, torso, scale, skin="GoblinSkin"):
    hips = Part()
    hips.add(ellipsoid((0.12 * scale, 0.09, 0.14 * scale)), "GoblinRag")
    hips.add(lathe([(0.14 * scale, 0.02), (0.14 * scale, 0.06)], 14, 0.9, 1.0), "GoblinLeather", smooth=False)
    # Ragged loincloth strips.
    for k, (x, z, length) in enumerate(((0.1, -0.05, 0.25), (0.11, 0.05, 0.21), (-0.11, -0.04, 0.27), (-0.1, 0.06, 0.22))):
        hang = [(0.0, 0.0), (0.0, -length * 0.6), (0.01 * (k % 2), -length)]
        # Width across the body, flaring away from the legs.
        hips.add(strip(hang, [0.12, 0.11, 0.06], 0.02), "GoblinRag", at=(x, 0.02, z),
                 r=rot(z=8.0 if x > 0 else -8.0) @ rot(y=90.0), smooth=False)
    j_hips = joint("Hips", root, (0.0, hip_y, 0.0), hips)
    for side, z in (("L", 0.08 * scale), ("R", -0.08 * scale)):
        j_thigh = joint(f"Thigh.{side}", j_hips, (0.0, -0.03, z), Part().add(limb(thigh, 0.055, 0.04), skin))
        shin_part = Part().add(limb(shin, 0.042, 0.032), skin)
        shin_part.add(lathe([(0.05, -shin * 0.85), (0.052, -shin * 0.45)], 10), "GoblinLeather")
        j_shin = joint(f"Shin.{side}", j_thigh, (0.0, -thigh, 0.0), shin_part)
        foot = Part()
        foot.add(ellipsoid((0.1, 0.035, 0.05), 10, 6), skin, at=(0.06, -0.03, 0.0))
        for t in (-0.025, 0.0, 0.025):
            foot.add(ellipsoid((0.025, 0.018, 0.015), 6, 4), skin, at=(0.155, -0.045, t))
        joint(f"Foot.{side}", j_shin, (0.0, -shin, 0.0), foot)
    spine = Part()
    spine.add(lathe([(0.0, -0.02), (0.12 * scale, 0.0), (0.15 * scale, torso * 0.55), (0.14 * scale, torso * 0.85),
                     (0.08 * scale, torso), (0.0, torso + 0.02)], 14, 0.85, 1.25), skin)
    spine.add(box((0.26 * scale, 0.035, 0.34 * scale)), "GoblinLeather", at=(0.0, torso * 0.5, 0.0), r=rot(x=40.0), smooth=False)
    j_spine = joint("Spine", j_hips, (0.0, 0.06, 0.0), spine)
    j_neck = joint("Neck", j_spine, (0.02, torso, 0.0), Part().add(lathe([(0.045, 0.0), (0.04, 0.06)], 8), skin))
    arms = {}
    for side, z in (("L", 0.17 * scale), ("R", -0.17 * scale)):
        upper = Part().add(limb(0.24, 0.045, 0.035), skin)
        upper.add(ellipsoid((0.06, 0.05, 0.065), 10, 6), "GoblinLeather", at=(0.0, 0.0, 0.0))
        j_upper = joint(f"UpperArm.{side}", j_spine, (0.0, torso * 0.88, z), upper)
        fore = Part().add(limb(0.23, 0.036, 0.03), skin)
        fore.add(lathe([(0.045, -0.2), (0.048, -0.08)], 10), "GoblinLeather")
        j_fore = joint(f"Forearm.{side}", j_upper, (0.0, -0.24, 0.0), fore)
        hand = Part().add(ellipsoid((0.045, 0.05, 0.04), 10, 6), skin, at=(0.01, -0.04, 0.0))
        for t in (-0.02, 0.0, 0.02):
            hand.add(limb(0.04, 0.01, 0.006, 6), skin, at=(0.03, -0.07, t), r=rot(z=30.0))
        arms[side] = joint(f"Hand.{side}", j_fore, (0.0, -0.23, 0.0), hand)
    return j_hips, j_spine, j_neck, arms


def goblin_head(neck, size, ear, hooded=False):
    head = Part()
    rx, ry, rz = size
    head.add(ellipsoid(size, 14, 9), "GoblinSkin", at=(0.02, ry * 0.9, 0.0))
    head.add(ellipsoid((rx * 0.75, ry * 0.45, rz * 0.8), 12, 6), "GoblinSkin", at=(0.07, ry * 0.35, 0.0))
    head.add(lathe([(0.032, 0.0), (0.0, 0.09)], 8), "GoblinSkin", at=(rx + 0.0, ry * 0.75, 0.0), r=rot(z=-110.0))
    for z in (0.045, -0.045):
        head.add(ellipsoid((0.018, 0.016, 0.016), 6, 4), "GoblinEye", at=(rx * 0.86, ry * 1.05, z * size[2] / 0.11))
        head.add(box((0.05, 0.012, 0.03)), "GoblinSkin", at=(rx * 0.8, ry * 1.25, z * size[2] / 0.11),
                 r=rot(z=-18.0 if z > 0 else -18.0), smooth=False)
    for z in (1.0, -1.0):
        length, lift = ear
        pts = [(0.0, 0.0), (-length * 0.45, lift * 0.5), (-length, lift)]
        head.add(strip(pts, [0.075, 0.05, 0.004], 0.018), "GoblinSkin",
                 at=(-0.01, ry * 1.0, z * rz * 0.85), r=rot(y=z * 28.0), smooth=False)
    if hooded:
        hood = [(0.0, -0.02), (rx * 1.25, 0.0), (rx * 1.3, ry * 0.9), (rx * 1.15, ry * 1.6), (rx * 0.6, ry * 2.2),
                (0.0, ry * 2.6)]
        hv, hf = lathe(hood, 14, 1.0, 1.05)
        bent = [(x - 0.12 * max(y - ry, 0.0) / ry * 0.6, y, z) for x, y, z in hv]
        head.add((bent, hf), "Hood", at=(-0.065, 0.0, 0.0))
        head.add(lathe([(0.11, -0.07), (0.145, -0.03), (0.12, 0.02), (0.09, 0.04)], 14, 1.0, 1.25), "Hood", at=(-0.03, -0.02, 0.0))
    return joint("Head", neck, (0.0, 0.05, 0.0), head)


def build_goblin_blade():
    reset()
    root = joint("GoblinBlade", None, (0.0, 0.0, 0.0))
    _, _, neck, hands = goblin_body(root, 0.60, 0.26, 0.25, 0.36, 1.15)
    goblin_head(neck, (0.13, 0.12, 0.11), (0.26, 0.09))
    cleaver = Part()
    cleaver.add(tube([(-0.05, 0.0, 0.0), (0.1, 0.0, 0.0)], 0.02, 8), "GoblinLeather")
    blade = [(0.1, -0.03), (0.52, -0.06), (0.55, 0.02), (0.53, 0.07), (0.42, 0.08), (0.38, 0.05), (0.33, 0.08), (0.1, 0.035)]
    bv, bf = [], []
    for z in (0.012, -0.012):
        bv += [(x, y, z) for x, y in blade]
    m = len(blade)
    bf.append(list(range(m)))
    bf.append(list(reversed(range(m, 2 * m))))
    for k in range(m):
        bf.append([k, (k + 1) % m, m + (k + 1) % m, m + k])
    cleaver.add((bv, bf), "Iron", at=(0.0, -0.05, 0.0), smooth=False)
    cleaver.add(strip([(0.12, -0.085), (0.52, -0.115)], [0.025, 0.03], 0.03), "IronEdge", smooth=False)
    j_cleaver = joint("Cleaver", hands["R"], (0.0, -0.05, 0.0), cleaver)
    joint("Cleaver.Tip", j_cleaver, (0.54, -0.04, 0.0))
    return root


def build_goblin_archer():
    reset()
    root = joint("GoblinArcher", None, (0.0, 0.0, 0.0))
    _, spine, neck, hands = goblin_body(root, 0.70, 0.30, 0.30, 0.38, 0.95)
    goblin_head(neck, (0.11, 0.11, 0.10), (0.16, 0.05), hooded=True)
    quiver = Part()
    lean = rot(z=22.0)
    quiver.add(tube([(0.0, 0.0, 0.0), (0.0, 0.42, 0.0)], 0.05, 10), "GoblinLeather", r=lean)
    for k, (x, z) in enumerate(((0.015, 0.02), (-0.02, -0.01), (0.0, -0.03), (-0.01, 0.025))):
        quiver.add(tube([(x, 0.4, z), (x, 0.52, z)], 0.006, 5), "Bow", r=lean)
        quiver.add(box((0.05, 0.07, 0.006)), "Fletch", at=lean @ Vector((x - 0.01, 0.5, z)), r=lean @ rot(y=45.0 * k),
                   smooth=False)
    joint("Quiver", spine, (-0.12, 0.04, 0.07), quiver)

    # Bow in the left hand. Limbs pivot at the grip so they can flex while drawing.
    bow = Part().add(tube([(0.0, -0.07, 0.0), (0.0, 0.07, 0.0)], 0.024, 8), "GoblinLeather")
    j_bow = joint("Bow", hands["L"], (0.02, -0.05, 0.0), bow)
    for name, sign in (("Upper", 1.0), ("Lower", -1.0)):
        pts = [(0.0, 0.0, 0.0), (-0.012, 0.18 * sign, 0.0), (-0.05, 0.34 * sign, 0.0), (-0.11, 0.46 * sign, 0.0),
               (-0.15, 0.52 * sign, 0.0)]
        limb_part = Part().add(tube(pts, [0.02, 0.019, 0.016, 0.013, 0.01], 6), "Bow")
        j_limb = joint(f"BowLimb.{name}", j_bow, (0.0, 0.0, 0.0), limb_part)
        joint(f"BowTip.{name}", j_limb, (-0.15, 0.52 * sign, 0.0))
        # Each string half hangs from its tip to the nock point at rest. The poser aims and stretches it.
        joint(f"String.{name}", j_bow, (-0.15, 0.52 * sign, 0.0),
              Part().add(box((0.006, 0.52, 0.006)), "String", at=(0.0, -0.26 * sign, 0.0), smooth=False))
    joint("NockedArrow", hands["R"], (0.0, -0.05, 0.0), arrow_part(0.0))
    return root


def arrow_part(nock):
    """Bone arrow along +X starting at the nock: a knuckled joint end, a thick pale shaft, a dark binding and a
    sharpened point. A thin wooden arrow vanished against the forest at gameplay scale, so this one is about
    0.15 units tall at the knuckle and 0.06 along the shaft."""
    arrow = Part()
    # Two condyles side by side in the gameplay plane give the bone outline in side view.
    for y in (0.034, -0.034):
        arrow.add(ellipsoid((0.05, 0.046, 0.042), 12, 8), "Bone", at=(nock + 0.045, y, 0.0))
    arrow.add(tube([(nock + 0.05, 0.0, 0.0), (nock + 0.2, 0.0, 0.0), (nock + 0.42, 0.0, 0.0), (nock + 0.56, 0.0, 0.0)],
                   [0.04, 0.03, 0.03, 0.036], 10), "Bone")
    arrow.add(tube([(nock + 0.53, 0.0, 0.0), (nock + 0.59, 0.0, 0.0)], 0.041, 10), "GoblinLeather")
    arrow.add(lathe([(0.036, 0.0), (0.014, 0.14), (0.0, 0.2)], 10), "Bone", at=(nock + 0.58, 0.0, 0.0), r=rot(z=-90.0))
    return arrow


def build_arrow():
    reset()
    root = joint("Arrow", None, (0.0, 0.0, 0.0))
    # Centred so the head leads the hit circle slightly.
    joint("ArrowBody", root, (-0.42, 0.0, 0.0), arrow_part(0.0))
    return root


# --------------------------------------------------------------------------------------------------------------
# Forest props. Each prop is a root object at its base.

def pine(name, height, tiers, base_radius, seed, trunk_r):
    rnd = random.Random(seed)
    part = Part()
    part.add(lathe([(trunk_r * 1.6, -0.3), (trunk_r * 1.35, 0.0), (trunk_r, 0.6), (trunk_r * 0.45, height * 0.85),
                    (0.0, height)], 10, rfun=lambda j, i, a: 1.0 + 0.08 * math.sin(a * 5.0 + j)), "Bark")
    # Bare trunks up to here keep the gameplay band clear of dark foliage, as in the forest reference.
    start = height * 0.42
    for k in range(tiers):
        t = k / max(tiers - 1, 1)
        y = start + (height - start) * (t ** 0.9) * 0.93
        r = base_radius * (1.0 - t) ** 0.85 + 0.35
        h = 0.55 + 1.1 * (1.0 - t)
        seg = 11
        jag = [rnd.uniform(0.7, 1.18) * (1.12 if i % 2 == 0 else 0.86) for i in range(seg)]
        drop = [rnd.uniform(0.5, 1.0) for _ in range(seg)]
        verts = [(0.0, y + h, 0.0)]
        for i in range(seg):
            a = 2.0 * math.pi * i / seg + k * 0.7
            rr = r * jag[i]
            verts.append((math.cos(a) * rr, y - drop[i] * 0.35 * (0.6 + rr / max(r, 0.01)), math.sin(a) * rr))
        for i in range(seg):
            a = 2.0 * math.pi * (i + 0.5) / seg + k * 0.7
            verts.append((math.cos(a) * r * 0.32, y + h * 0.08, math.sin(a) * r * 0.32))
        verts.append((0.0, y + h * 0.02, 0.0))
        faces = [[0, 1 + (i + 1) % seg, 1 + i] for i in range(seg)]
        faces += [[1 + i, 1 + (i + 1) % seg, 1 + seg + i] for i in range(seg)]
        faces += [[1 + seg + i, 1 + (i + 1) % seg, 1 + seg + (i + 1) % seg] for i in range(seg)]
        last = 1 + 2 * seg
        faces += [[1 + seg + i, 1 + seg + (i + 1) % seg, last] for i in range(seg)]
        part.add((verts, faces), "Needles", smooth=False)
    for i in range(5):
        a = rnd.uniform(0.0, 6.28)
        y = rnd.uniform(1.2, start)
        length = rnd.uniform(0.5, 1.2)
        d = Vector((math.cos(a), -0.35, math.sin(a)))
        part.add(tube([(0.0, y, 0.0), tuple(Vector((0.0, y, 0.0)) + d * length)], [trunk_r * 0.25, 0.015], 5), "BarkDark")
    return joint(name, None, (0.0, 0.0, 0.0), part)


def trunk_near(name, height, radius, seed):
    rnd = random.Random(seed)
    part = Part()
    part.add(lathe([(radius * 1.9, -4.0), (radius * 1.5, -0.6), (radius * 1.15, 0.4), (radius, 2.0), (radius * 0.8, height)],
                   14, rfun=lambda j, i, a: 1.0 + 0.1 * math.sin(a * 7.0 + seed) + 0.05 * math.sin(a * 13.0)), "BarkDark")
    for i in range(4):
        a = rnd.uniform(-1.2, 1.2) + (math.pi if i % 2 else 0.0)
        y = rnd.uniform(3.0, height * 0.8)
        d = Vector((math.cos(a), rnd.uniform(-0.4, 0.1), math.sin(a) * 0.4))
        part.add(tube([(0.0, y, 0.0), tuple(Vector((0.0, y, 0.0)) + d * rnd.uniform(0.6, 1.6))],
                      [radius * 0.22, 0.03], 6), "BarkDark")
    return joint(name, None, (0.0, 0.0, 0.0), part)


def build_forest_props():
    reset()
    roots = [
        pine("PineA", 15.0, 9, 2.7, 3, 0.3),
        pine("PineB", 13.0, 8, 2.3, 11, 0.26),
        pine("PineSmall", 5.0, 6, 1.4, 21, 0.12),
        trunk_near("TrunkNear", 18.0, 0.55, 5),
    ]
    for k, (name, r) in enumerate((("RockA", (0.6, 0.4, 0.5)), ("RockB", (0.45, 0.32, 0.4)), ("RockC", (0.9, 0.5, 0.7)))):
        roots.append(joint(name, None, (0.0, 0.0, 0.0), Part().add(rock(r, k + 1), "Rock", at=(0.0, r[1] * 0.55, 0.0),
                                                                      smooth=False)))
    for k, size in enumerate(((0.9, 0.55, 0.7), (0.7, 0.45, 0.65), (1.1, 0.5, 0.8))):
        roots.append(joint(f"StoneBlock{'ABC'[k]}", None, (0.0, 0.0, 0.0),
                           Part().add(lumpy_box(size, k * 3.1 + 1.0), "Rock", smooth=False)))
    roots.append(joint("MossSlab", None, (0.0, 0.0, 0.0),
                       Part().add(lumpy_box((1.6, 0.16, 1.2), 7.0, 0.25, 3), "Moss", smooth=False)))
    tuft = Part()
    rnd = random.Random(4)
    for i in range(9):
        a = math.radians(-60.0 + 120.0 * i / 8.0)
        length = rnd.uniform(0.14, 0.26)
        z = rnd.uniform(-0.06, 0.06)
        pts = [(0.0, 0.0), (math.sin(a) * length * 0.5, length * 0.55), (math.sin(a) * length, length)]
        tuft.add(strip(pts, [0.03, 0.02, 0.003], 0.006), "Grass", at=(0.0, 0.0, z), r=rot(y=rnd.uniform(-40, 40)), smooth=False)
    roots.append(joint("GrassTuft", None, (0.0, 0.0, 0.0), tuft))
    bush = Part()
    for k, (x, y, z, s) in enumerate(((0.0, 0.25, 0.0, 0.42), (0.35, 0.2, 0.1, 0.32), (-0.32, 0.18, -0.05, 0.3), (0.1, 0.42, 0.0, 0.28))):
        bush.add(rock((s, s * 0.8, s * 0.9), k + 9, 8, 6, 0.3), "Needles", at=(x, y, z), smooth=False)
    roots.append(joint("Bush", None, (0.0, 0.0, 0.0), bush))
    root_part = Part().add(tube([(0.0, 0.0, 0.0), (0.15, -0.3, 0.02), (0.22, -0.7, 0.0), (0.18, -1.1, 0.05), (0.26, -1.4, 0.0)],
                                [0.07, 0.055, 0.04, 0.03, 0.012], 6), "Root", smooth=False)
    root_part.add(tube([(0.17, -0.55, 0.0), (0.38, -0.8, 0.02), (0.45, -1.0, 0.0)], [0.03, 0.02, 0.008], 5), "Root", smooth=False)
    roots.append(joint("Root", None, (0.0, 0.0, 0.0), root_part))
    pitcher = Part()
    pitcher.add(lathe([(0.0, -0.3), (0.06, -0.3), (0.09, -0.24), (0.1, -0.18), (0.075, -0.1), (0.05, -0.07), (0.062, -0.04),
                       (0.05, -0.04), (0.0, -0.05)], 14), "Ceramic")
    pitcher.add(tube([(0.05, -0.08, 0.0), (0.12, -0.11, 0.0), (0.12, -0.18, 0.0), (0.08, -0.22, 0.0)], 0.01, 6), "Ceramic")
    pitcher.add(tube([(0.0, -0.04, 0.0), (0.0, 0.0, 0.0)], 0.006, 5), "Rope")
    roots.append(joint("Pitcher", None, (0.0, 0.0, 0.0), pitcher))
    roots.append(joint("Rope", None, (0.0, 0.0, 0.0), Part().add(tube([(0.0, 0.0, 0.0), (1.0, 0.0, 0.0)], 0.022, 6), "Rope")))
    lantern = Part()
    lantern.add(box((0.14, 2.3, 0.14)), "LanternIron", at=(0.0, 1.15, 0.0), smooth=False)
    lantern.add(box((0.55, 0.06, 0.06)), "LanternIron", at=(0.22, 2.2, 0.0), smooth=False)
    lantern.add(box((0.2, 0.04, 0.2)), "LanternIron", at=(0.42, 1.92, 0.0), smooth=False)
    lantern.add(box((0.24, 0.05, 0.24)), "LanternIron", at=(0.42, 1.62, 0.0), smooth=False)
    lantern.add(lathe([(0.03, 0.0), (0.0, 0.06)], 6), "LanternIron", at=(0.42, 1.94, 0.0))
    for x, z in ((0.33, 0.09), (0.51, 0.09), (0.33, -0.09), (0.51, -0.09)):
        lantern.add(box((0.02, 0.28, 0.02)), "LanternIron", at=(x, 1.78, z), smooth=False)
    roots.append(joint("LanternPost", None, (0.0, 0.0, 0.0), lantern))
    return roots


def requested_models():
    """Model names given after `-- --only` on the command line, or None to export every model."""
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if "--only" not in args or args.index("--only") + 1 >= len(args):
        return None
    return {name.strip() for name in args[args.index("--only") + 1].split(",") if name.strip()}


def main():
    only = requested_models()

    def wanted(model):
        return only is None or model in only

    goblin_dir = os.path.join(REPO, "art", "characters", "goblins")
    if wanted("Hunter"):
        hunter_blend = os.path.join(REPO, "art", "characters", "hunter", "hunter_blockout.blend")
        build_hunter()
        export([bpy.data.objects["Hunter"]], "Hunter.fbx", hunter_blend)
    if wanted("GoblinBlade"):
        export([build_goblin_blade()], "GoblinBlade.fbx", os.path.join(goblin_dir, "goblin_blade_blockout.blend"))
    if wanted("GoblinArcher"):
        export([build_goblin_archer()], "GoblinArcher.fbx", os.path.join(goblin_dir, "goblin_archer_blockout.blend"))
    if wanted("Arrow"):
        export([build_arrow()], "Arrow.fbx", os.path.join(goblin_dir, "arrow_blockout.blend"))
    if wanted("ForestProps"):
        props = build_forest_props()
        export(props, "ForestProps.fbx", os.path.join(REPO, "art", "environments", "forest", "forest_props_blockout.blend"))


main()
