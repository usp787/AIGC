"""Phase 3D playable heroine: fully UV-mapped, articulated female protagonist based on Plate C
(art/concepts/royal-incognito/c-first-rustle.png, right-hand woman) and the Gemini H01/H02
reference sheets.

Reuses the exact core skeleton heights, joint names, axes (+X facing, +Y up, -Z camera/right),
identity rest rotations and foot plane (Y = 0) from phase3b_opus_common.py so HunterPoser drives
her compatibly within the 0.8 x 1.64 capsule, while adding heroine-specific articulated joints:
  - Headwear      (hair crown cap, loose copper-auburn forelocks and leather hair tie; no hat)
  - Ponytail      (high crown ponytail base) -> Ponytail.Tip (lower separated cascading locks)
  - Mantle.Back   (upper/mid russet shoulder mantle, dual-face: wool outer / striped inner)
    -> Mantle.Tail (lower asymmetric trailing wing, dual-face: wool outer / striped inner)

Every mesh writes explicit, non-overlapping UV coordinates mapped to the five 1024x1024 texture
sets built by tools/pipeline/build_heroine_textures.py:
  HeroineQuilt, HeroineMantle, HeroineHeadHair, HeroineClothLeather, HeroineMetal.

Run from the repository root with the Unity editor closed:
    "C:/Program Files/Blender Foundation/Blender 5.3/blender.exe" -b --factory-startup --python art/blender/phase3d_heroine.py
Writes:
  - game/Assets/_Project/Forest/Heroine/Models/Heroine.fbx
  - art/characters/heroine/heroine.blend

To render textured orthographic + close-up previews instead of exporting:
    "C:/Program Files/Blender Foundation/Blender 5.3/blender.exe" -b --factory-startup --python art/blender/phase3d_heroine.py -- --preview scratch/art-demo/phase3d-heroine/previews
"""

import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import phase3a_blockout as kit  # noqa: E402
import phase3b_opus_common as common  # noqa: E402
from phase3a_blockout import U, rot  # noqa: E402
from phase3b_opus_common import (COAT_DROP, FORE_LEN, HEAD_UP, HELM_UP, HIPS_Y, NECK_UP, SHIN_LEN,
                                 SHOULDER_UP, SHOULDER_X, SPINE_UP, THIGH_DROP, THIGH_LEN, THIGH_Z,
                                 UPPER_LEN, superellipse)

REPO = kit.REPO
HEROINE_DIR = os.path.join(REPO, "game", "Assets", "_Project", "Forest", "Heroine")
MODELS_DIR = os.path.join(HEROINE_DIR, "Models")
TEX_DIR = os.path.join(HEROINE_DIR, "Textures")
BLEND_OUT = os.path.join(REPO, "art", "characters", "heroine", "heroine.blend")

# Slimmer tailored female shoulders than Duelist (0.205) and Knight (0.23), matching H01.
SHOULDER_Z = 0.185
FRONT_HEM_Y = 0.655
BACK_HEM_Y = 0.640

MAT_NAMES = [
    "HeroineQuilt",
    "HeroineMantle",
    "HeroineHeadHair",
    "HeroineClothLeather",
    "HeroineMetal",
]

MAT_FALLBACK_COLOR = {
    "HeroineQuilt": (0.82, 0.77, 0.66),
    "HeroineMantle": (0.50, 0.21, 0.15),
    "HeroineHeadHair": (0.86, 0.69, 0.57),
    "HeroineClothLeather": (0.27, 0.23, 0.19),
    "HeroineMetal": (0.68, 0.71, 0.75),
}

# UV sub-rectangles (u0, u1, v0, v1) matching tools/pipeline/build_heroine_textures.py
UV_QUILT_BODY = (0.02, 0.70, 0.02, 0.98)
UV_QUILT_PLACKET = (0.755, 0.868, 0.04, 0.96)
UV_QUILT_LINING = (0.905, 0.985, 0.04, 0.96)

UV_MANTLE_OUTER = (0.02, 0.46, 0.02, 0.98)
UV_MANTLE_INNER = (0.54, 0.98, 0.02, 0.98)

UV_NECK = (0.02, 0.22, 0.02, 0.28)
UV_BARE_HAND = (0.26, 0.46, 0.02, 0.28)
UV_HAIR = (0.54, 0.98, 0.16, 0.98)
UV_HAIR_TIE = (0.54, 0.98, 0.02, 0.10)

UV_CLOTH = (0.02, 0.31, 0.04, 0.96)
UV_BOOT = (0.36, 0.65, 0.02, 0.98)
UV_POUCH = (0.70, 0.98, 0.52, 0.98)
UV_GLOVE_BELT = (0.70, 0.98, 0.04, 0.48)

UV_STEEL = (0.02, 0.31, 0.02, 0.98)
UV_BRASS = (0.36, 0.65, 0.04, 0.96)
UV_GRIP = (0.70, 0.98, 0.04, 0.96)


# --------------------------------------------------------------------------------------------------------------
# Textured Blender material helper (used for .blend and textured Blender previews; Unity remaps by slot name)

def heroine_material(name):
    mat = bpy.data.materials.get(name)
    if mat is not None:
        return mat
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    rgb = MAT_FALLBACK_COLOR[name]
    mat.diffuse_color = (*rgb, 1.0)
    tree = mat.node_tree
    bsdf = tree.nodes.get("Principled BSDF")
    if bsdf is None:
        return mat
    bsdf.inputs["Base Color"].default_value = (*rgb, 1.0)
    bsdf.inputs["Roughness"].default_value = 0.38 if name == "HeroineMetal" else 0.78
    bsdf.inputs["Metallic"].default_value = 0.72 if name == "HeroineMetal" else 0.0

    alb_path = os.path.join(TEX_DIR, f"{name}_Albedo.png")
    if os.path.isfile(alb_path):
        tex = tree.nodes.new("ShaderNodeTexImage")
        img = bpy.data.images.load(alb_path, check_existing=True)
        img.colorspace_settings.name = "sRGB"
        tex.image = img
        tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])

    nrm_path = os.path.join(TEX_DIR, f"{name}_Normal.png")
    if os.path.isfile(nrm_path):
        ntex = tree.nodes.new("ShaderNodeTexImage")
        nimg = bpy.data.images.load(nrm_path, check_existing=True)
        nimg.colorspace_settings.name = "Non-Color"
        ntex.image = nimg
        nmap = tree.nodes.new("ShaderNodeNormalMap")
        nmap.inputs["Strength"].default_value = 0.55
        tree.links.new(ntex.outputs["Color"], nmap.inputs["Color"])
        tree.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    return mat


# --------------------------------------------------------------------------------------------------------------
# UV-aware mesh accumulator in Unity local coordinates

def map_uv(u, v, rect):
    u0, u1, v0, v1 = rect
    return (u0 + (u1 - u0) * u, v0 + (v1 - v0) * v)


class UVPart:
    """Accumulates geometry with explicit per-loop UV coordinates and per-face materials."""

    def __init__(self):
        self.verts = []
        self.faces = []
        self.face_uvs = []
        self.mats = []
        self.smooth = []

    def add_uv(self, verts, faces, face_uvs, mat, at=(0.0, 0.0, 0.0), r=None, smooth=True, scale=None):
        base = len(self.verts)
        for v in verts:
            p = Vector(v)
            if scale:
                p = Vector((p.x * scale[0], p.y * scale[1], p.z * scale[2]))
            if r is not None:
                p = r @ p
            self.verts.append(p + Vector(at))
        mats_iter = mat if isinstance(mat, list) else [mat] * len(faces)
        for f, uvs, m in zip(faces, face_uvs, mats_iter):
            self.faces.append([base + i for i in f])
            self.face_uvs.append(uvs)
            self.mats.append(m)
            self.smooth.append(smooth)
        return self

    def to_mesh(self, name):
        mesh = bpy.data.meshes.new(name)
        bm = bmesh.new()
        uv_layer = bm.loops.layers.uv.new("UVMap")
        bverts = [bm.verts.new(U(*v)) for v in self.verts]
        bm.verts.ensure_lookup_table()

        mat_names = []
        for m in self.mats:
            if m not in mat_names:
                mat_names.append(m)

        created_faces = []
        for f_idx, uvs, m, sm in zip(self.faces, self.face_uvs, self.mats, self.smooth):
            verts_f = [bverts[i] for i in f_idx]
            # Deduplicate degenerate adjacent verts if any
            if len(set(verts_f)) < 3:
                continue
            try:
                bf = bm.faces.new(verts_f)
            except ValueError:
                continue
            bf.material_index = mat_names.index(m)
            bf.smooth = sm
            for loop, uv in zip(bf.loops, uvs):
                loop[uv_layer].uv = uv
            created_faces.append(bf)

        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(mesh)
        bm.free()
        for m in mat_names:
            mesh.materials.append(heroine_material(m))
        mesh.update()
        return mesh


def make_joint(name, parent, offset, part=None):
    data = part.to_mesh(name) if part is not None else None
    obj = bpy.data.objects.new(name, data)
    bpy.context.scene.collection.objects.link(obj)
    if parent is None:
        obj.rotation_euler = (math.pi / 2.0, 0.0, 0.0)
        obj.location = Vector((offset[0], -offset[2], offset[1]))
    else:
        obj.parent = parent
        obj.location = U(*offset)
    return obj


# --------------------------------------------------------------------------------------------------------------
# UV-mapped parametric geometry generators

def uv_loft(sections, rect, seg=18, cap_bottom=True, cap_top=True, u_offset=0.0):
    """Loft through horizontal sections (y, front, back, width, xoff, pf, pb) with clean cylindrical UVs."""
    verts, faces, face_uvs, rings = [], [], [], []
    y_min = sections[0][0]
    y_max = sections[-1][0]
    y_span = max(abs(y_max - y_min), 1e-6)
    v_vals = [abs(s[0] - y_min) / y_span for s in sections]

    for y, front, back, width, xoff, pf, pb in sections:
        if width <= 1e-6:
            rings.append([len(verts)])
            verts.append((xoff, y, 0.0))
            continue
        ring = []
        for i in range(seg):
            theta = 2.0 * math.pi * i / seg
            x, z = superellipse(theta, front, back, width, pf, pb)
            ring.append(len(verts))
            verts.append((x + xoff, y, z))
        rings.append(ring)

    for r_i, (a, b) in enumerate(zip(rings, rings[1:])):
        va, vb = v_vals[r_i], v_vals[r_i + 1]
        if len(a) == 1 and len(b) == 1:
            continue
        if len(a) == 1:
            for i in range(seg):
                u0 = (i / seg + u_offset) % 1.0
                u1 = ((i + 1) / seg + u_offset) % 1.0
                if u1 < u0:
                    u1 = 1.0
                faces.append([a[0], b[(i + 1) % seg], b[i]])
                face_uvs.append([map_uv((u0 + u1) * 0.5, va, rect), map_uv(u1, vb, rect), map_uv(u0, vb, rect)])
        elif len(b) == 1:
            for i in range(seg):
                u0 = i / seg
                u1 = (i + 1) / seg
                faces.append([a[i], a[(i + 1) % seg], b[0]])
                face_uvs.append([map_uv(u0, va, rect), map_uv(u1, va, rect), map_uv((u0 + u1) * 0.5, vb, rect)])
        else:
            for i in range(seg):
                u0 = i / seg
                u1 = (i + 1) / seg
                faces.append([a[i], a[(i + 1) % seg], b[(i + 1) % seg], b[i]])
                face_uvs.append([map_uv(u0, va, rect), map_uv(u1, va, rect), map_uv(u1, vb, rect), map_uv(u0, vb, rect)])

    if cap_bottom and len(rings[0]) > 1:
        cap = list(reversed(rings[0]))
        faces.append(cap)
        face_uvs.append([map_uv(0.5 + 0.4 * math.cos(2 * math.pi * i / len(cap)),
                                0.05 + 0.05 * math.sin(2 * math.pi * i / len(cap)), rect) for i in range(len(cap))])
    if cap_top and len(rings[-1]) > 1:
        cap = list(rings[-1])
        faces.append(cap)
        face_uvs.append([map_uv(0.5 + 0.4 * math.cos(2 * math.pi * i / len(cap)),
                                0.95 - 0.05 * math.sin(2 * math.pi * i / len(cap)), rect) for i in range(len(cap))])
    return verts, faces, face_uvs


def uv_lathe(profile, rect, seg=14, sx=1.0, sz=1.0):
    sections = [(y, r * sx, r * sx, r * sz, 0.0, 2.0, 2.0) for r, y in profile]
    return uv_loft(sections, rect, seg=seg)


def uv_ellipsoid(radii, rect, seg=14, rings=8):
    rx, ry, rz = radii
    profile = [(math.sin(math.pi * k / rings), -math.cos(math.pi * k / rings) * ry) for k in range(rings + 1)]
    profile[0] = (0.0, -ry)
    profile[-1] = (0.0, ry)
    return uv_lathe(profile, rect, seg=seg, sx=rx, sz=rz)


def uv_limb(length, r0, r1, rect, seg=14, sx=1.0, sz=1.0):
    profile = [
        (0.0, -length - r1 * 0.48),
        (r1 * 0.8, -length - r1 * 0.25),
        (r1, -length),
        (r0, 0.0),
        (r0 * 0.8, r0 * 0.25),
        (0.0, r0 * 0.48),
    ]
    return uv_lathe(profile, rect, seg=seg, sx=sx, sz=sz)


def uv_box(size, rect):
    sx, sy, sz = (s / 2.0 for s in size)
    verts = [(x, y, z) for x in (-sx, sx) for y in (-sy, sy) for z in (-sz, sz)]
    faces = [[0, 1, 3, 2], [4, 6, 7, 5], [0, 4, 5, 1], [2, 3, 7, 6], [0, 2, 6, 4], [1, 5, 7, 3]]
    quad_uv = [map_uv(0.0, 0.0, rect), map_uv(1.0, 0.0, rect), map_uv(1.0, 1.0, rect), map_uv(0.0, 1.0, rect)]
    return verts, faces, [quad_uv for _ in faces]


def uv_tube(points, radii, rect, seg=8):
    pts = [Vector(p) for p in points]
    if not hasattr(radii, "__len__"):
        radii = [radii] * len(pts)
    verts, faces, face_uvs = [], [], []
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
    steps = max(len(pts) - 1, 1)
    for i in range(len(pts) - 1):
        v0, v1 = i / steps, (i + 1) / steps
        for k in range(seg):
            a0, a1 = i * seg + k, i * seg + (k + 1) % seg
            u0, u1 = k / seg, (k + 1) / seg
            faces.append([a0, a1, a1 + seg, a0 + seg])
            face_uvs.append([map_uv(u0, v0, rect), map_uv(u1, v0, rect), map_uv(u1, v1, rect), map_uv(u0, v1, rect)])
    faces.append(list(reversed(range(seg))))
    face_uvs.append([map_uv(k / seg, 0.02, rect) for k in range(seg)])
    faces.append([(len(pts) - 1) * seg + k for k in range(seg)])
    face_uvs.append([map_uv(k / seg, 0.98, rect) for k in range(seg)])
    return verts, faces, face_uvs


def uv_slab_grid(outer, inner, outer_rect, inner_rect, v_top_to_bottom=True):
    """Closed curved cloth slab with independent outer and inner UV rectangles (ideal for dual-face cloth!)."""
    rows, cols = len(outer), len(outer[0])
    verts = [p for row in outer for p in row] + [p for row in inner for p in row]
    n = rows * cols

    def o(r, c):
        return r * cols + c

    def rv(r):
        t = r / max(rows - 1, 1)
        return 1.0 - t if v_top_to_bottom else t

    faces, face_uvs, tags = [], [], []
    for r in range(rows - 1):
        v0, v1 = rv(r), rv(r + 1)
        for c in range(cols - 1):
            u0, u1 = c / max(cols - 1, 1), (c + 1) / max(cols - 1, 1)
            # Outer face
            faces.append([o(r, c), o(r, c + 1), o(r + 1, c + 1), o(r + 1, c)])
            face_uvs.append([map_uv(u0, v0, outer_rect), map_uv(u1, v0, outer_rect),
                             map_uv(u1, v1, outer_rect), map_uv(u0, v1, outer_rect)])
            tags.append("outer")
            # Inner face (opposite winding)
            faces.append([n + o(r, c), n + o(r + 1, c), n + o(r + 1, c + 1), n + o(r, c + 1)])
            face_uvs.append([map_uv(u0, v0, inner_rect), map_uv(u0, v1, inner_rect),
                             map_uv(u1, v1, inner_rect), map_uv(u1, v0, inner_rect)])
            tags.append("inner")
    for r in range(rows - 1):
        v0, v1 = rv(r), rv(r + 1)
        for c in (0, cols - 1):
            ue = 0.02 if c == 0 else 0.98
            faces.append([o(r, c), o(r + 1, c), n + o(r + 1, c), n + o(r, c)])
            face_uvs.append([map_uv(ue, v0, outer_rect), map_uv(ue, v1, outer_rect),
                             map_uv(ue, v1, outer_rect), map_uv(ue, v0, outer_rect)])
            tags.append("edge")
    for c in range(cols - 1):
        u0, u1 = c / max(cols - 1, 1), (c + 1) / max(cols - 1, 1)
        for r in (0, rows - 1):
            ve = rv(r)
            faces.append([o(r, c), n + o(r, c), n + o(r, c + 1), o(r, c + 1)])
            face_uvs.append([map_uv(u0, ve, outer_rect), map_uv(u0, ve, outer_rect),
                             map_uv(u1, ve, outer_rect), map_uv(u1, ve, outer_rect)])
            tags.append("edge")
    return verts, faces, face_uvs, tags


def uv_hair_lock(points, radii_x, radii_z, rect, seg=10):
    """Tapered sculpted hair lock along a 3D curve with V running tip->root along painted strands."""
    pts = [Vector(p) for p in points]
    verts, faces, face_uvs = [], [], []
    ref = Vector((0.0, 0.0, 1.0))
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        if abs(t.dot(ref)) > 0.92:
            ref = Vector((1.0, 0.0, 0.0))
        n = t.cross(ref).normalized()
        b = t.cross(n).normalized()
        rx, rz = radii_x[i], radii_z[i]
        for k in range(seg):
            a = 2.0 * math.pi * k / seg
            verts.append(tuple(p + math.cos(a) * rx * n + math.sin(a) * rz * b))
    steps = max(len(pts) - 1, 1)
    for i in range(len(pts) - 1):
        v0, v1 = 1.0 - i / steps, 1.0 - (i + 1) / steps
        for k in range(seg):
            a0, a1 = i * seg + k, i * seg + (k + 1) % seg
            u0, u1 = k / seg, (k + 1) / seg
            faces.append([a0, a1, a1 + seg, a0 + seg])
            face_uvs.append([map_uv(u0, v0, rect), map_uv(u1, v0, rect), map_uv(u1, v1, rect), map_uv(u0, v1, rect)])
    faces.append(list(reversed(range(seg))))
    face_uvs.append([map_uv(k / seg, 0.96, rect) for k in range(seg)])
    faces.append([(len(pts) - 1) * seg + k for k in range(seg)])
    face_uvs.append([map_uv(k / seg, 0.04, rect) for k in range(seg)])
    return verts, faces, face_uvs


# --------------------------------------------------------------------------------------------------------------
# Character part builders

# Fitted tailored female torso sections in Spine joint local space
TORSO_SECTIONS = [
    (-0.02, 0.106, 0.114, 0.128, 0.0, 2.0, 2.2),
    (0.05, 0.098, 0.106, 0.115, 0.0, 2.0, 2.2),
    (0.14, 0.106, 0.108, 0.124, 0.0, 2.0, 2.2),
    (0.24, 0.122, 0.112, 0.136, 0.004, 1.9, 2.2),
    (0.32, 0.110, 0.112, 0.140, 0.002, 2.0, 2.2),
    (0.385, 0.084, 0.096, 0.126, -0.004, 2.0, 2.2),
    (0.438, 0.058, 0.066, 0.072, -0.008, 2.0, 2.0),
]


def build_hips():
    """Pelvis trousers, fitted quilted waist base, brown leather belt, brass buckle, angled strap & right-hip pouch."""
    hips = UVPart()
    hips.add_uv(*uv_ellipsoid((0.105, 0.095, 0.142), UV_CLOTH, 14, 8), "HeroineClothLeather", at=(0.0, -0.045, 0.0))

    # Fitted lower waist band of the quilted jacket
    band = [
        (-0.055, 0.124, 0.136, 0.178, 0.0, 2.1, 2.2),
        (0.015, 0.118, 0.128, 0.168, 0.0, 2.1, 2.2),
        (0.075, 0.108, 0.118, 0.148, 0.0, 2.1, 2.2),
        (0.120, 0.102, 0.112, 0.132, 0.0, 2.1, 2.2),
    ]
    hips.add_uv(*uv_loft(band, UV_QUILT_BODY, 22), "HeroineQuilt")

    # Main waist belt (worn brown leather) + compact antique brass rectangular buckle at front
    belt = [
        (0.086, 0.114, 0.124, 0.154, 0.0, 2.2, 2.2),
        (0.134, 0.110, 0.120, 0.146, 0.0, 2.2, 2.2),
    ]
    hips.add_uv(*uv_loft(belt, UV_GLOVE_BELT, 28), "HeroineClothLeather", smooth=True)
    # Compact antique brass buckle + prong + hanging belt tongue (matching H01/H02)
    hips.add_uv(*uv_box((0.018, 0.054, 0.064), UV_BRASS), "HeroineMetal", at=(0.118, 0.110, 0.008), smooth=False)
    hips.add_uv(*uv_box((0.020, 0.032, 0.038), UV_GLOVE_BELT), "HeroineClothLeather", at=(0.121, 0.110, 0.008), smooth=False)
    hips.add_uv(*uv_box((0.012, 0.115, 0.024), UV_GLOVE_BELT), "HeroineClothLeather", at=(0.120, 0.025, 0.052), r=rot(x=-6.0), smooth=False)

    # Secondary angled pouch strap descending to the right hip (-Z camera side!)
    strap_pts = [
        (0.095, 0.082, 0.04),
        (0.112, 0.062, -0.05),
        (0.080, 0.038, -0.145),
        (0.005, 0.022, -0.168),
        (-0.085, 0.042, -0.140),
        (-0.122, 0.078, -0.02),
    ]
    hips.add_uv(*uv_tube(strap_pts, 0.010, UV_GLOVE_BELT, 6), "HeroineClothLeather", smooth=False)

    # Small worn brown leather envelope pouch on right hip (Z = -0.172, camera side!)
    # Sculpted with outer front face oriented toward -Z so the painted V-flap + brass stud read cleanly!
    pouch_w, pouch_h, pouch_t = 0.095, 0.098, 0.036
    px0, px1 = -pouch_w * 0.5, pouch_w * 0.5
    py0, py1 = -pouch_h * 0.5, pouch_h * 0.5
    pz_out, pz_in = -pouch_t * 0.5, pouch_t * 0.5
    p_verts = [
        (px0, py0, pz_out), (px1, py0, pz_out), (px1, py1, pz_out), (px0, py1, pz_out),  # outer (-Z)
        (px0, py0, pz_in),  (px1, py0, pz_in),  (px1, py1, pz_in),  (px0, py1, pz_in),   # inner (+Z)
    ]
    p_faces = [
        [0, 3, 2, 1],  # outer face (-Z, camera facing!)
        [4, 5, 6, 7],  # inner face
        [0, 1, 5, 4],  # bottom
        [3, 7, 6, 2],  # top
        [1, 2, 6, 5],  # front (+X)
        [0, 4, 7, 3],  # back (-X)
    ]
    p_uvs = [
        [map_uv(0.0, 0.0, UV_POUCH), map_uv(0.0, 1.0, UV_POUCH), map_uv(1.0, 1.0, UV_POUCH), map_uv(1.0, 0.0, UV_POUCH)],
        [map_uv(0.0, 0.0, UV_GLOVE_BELT), map_uv(1.0, 0.0, UV_GLOVE_BELT), map_uv(1.0, 1.0, UV_GLOVE_BELT), map_uv(0.0, 1.0, UV_GLOVE_BELT)],
        [map_uv(0.0, 0.0, UV_GLOVE_BELT), map_uv(1.0, 0.0, UV_GLOVE_BELT), map_uv(1.0, 0.2, UV_GLOVE_BELT), map_uv(0.0, 0.2, UV_GLOVE_BELT)],
        [map_uv(0.0, 0.8, UV_GLOVE_BELT), map_uv(1.0, 0.8, UV_GLOVE_BELT), map_uv(1.0, 1.0, UV_GLOVE_BELT), map_uv(0.0, 1.0, UV_GLOVE_BELT)],
        [map_uv(0.0, 0.0, UV_GLOVE_BELT), map_uv(0.2, 0.0, UV_GLOVE_BELT), map_uv(0.2, 1.0, UV_GLOVE_BELT), map_uv(0.0, 1.0, UV_GLOVE_BELT)],
        [map_uv(0.8, 0.0, UV_GLOVE_BELT), map_uv(1.0, 0.0, UV_GLOVE_BELT), map_uv(1.0, 1.0, UV_GLOVE_BELT), map_uv(0.8, 1.0, UV_GLOVE_BELT)],
    ]
    hips.add_uv(p_verts, p_faces, p_uvs, "HeroineClothLeather", at=(0.032, -0.008, -0.172), r=rot(y=10.0, x=6.0), smooth=False)
    return hips


def build_coat(back):
    """Short flaring diamond-quilted hip panels (peplum/tassets) matching Plate C & H01.
    Outer faces use diamond-quilted ivory + hem trim; inner faces use warm oatmeal-tan lining.
    Strictly clears both thighs at rest for ForestAssetTests compliance."""
    tail = UVPart()
    top = 0.038
    hem = (BACK_HEM_Y if back else FRONT_HEM_Y) - (HIPS_Y - COAT_DROP)
    rows = 6
    cols = 9
    for side in (1.0, -1.0):
        outer, inner = [], []
        for r in range(rows):
            t = r / (rows - 1)
            y = top + (hem - top) * t
            # Generous flare so it reads crisp like Plate C/H01 and cleanly clears both thighs!
            w = 0.178 + 0.048 * (t ** 0.9) + (0.008 if back else 0.0)
            d = (0.128 + 0.072 * t) if back else (0.118 + 0.048 * t)
            gap = (0.008 + 0.042 * t * t) if back else (0.018 + 0.045 * t)
            start = math.asin(min(gap / w, 0.88))
            end = math.radians(84.0 if back else 102.0)
            o_row, i_row = [], []
            for c in range(cols):
                a = start + (end - start) * c / (cols - 1)
                ca, sa = math.cos(a), math.sin(a)
                x = (-ca if back else ca) * d
                z = side * sa * w
                n = Vector((x / (d * d), 0.0, z / (w * w))).normalized()
                p = Vector((x, y, z))
                o_row.append(tuple(p))
                i_row.append(tuple(p - n * 0.011))
            outer.append(o_row)
            inner.append(i_row)
        v, f, uvs, _ = uv_slab_grid(outer, inner, UV_QUILT_BODY, UV_QUILT_LINING, v_top_to_bottom=True)
        tail.add_uv(v, f, uvs, "HeroineQuilt", smooth=True)
    return tail


def build_collar():
    """Low open standing band collar of the ivory quilted jacket, showing oatmeal lining inside."""
    rows = [
        (0.422, 0.068, 0.072, 0.076),
        (0.456, 0.074, 0.076, 0.080),
        (0.492, 0.080, 0.078, 0.084),
    ]
    angles = [math.radians(a) for a in range(28, 333, 14)]
    outer, inner = [], []
    for k, (y, front, back, width) in enumerate(rows):
        o_row, i_row = [], []
        for a in angles:
            x, z = superellipse(a, front, back, width)
            n = Vector((x, 0.0, z)).normalized()
            p = Vector((x - 0.007, y, z))
            o_row.append(tuple(p))
            i_row.append(tuple(p - n * 0.010))
        outer.append(o_row)
        inner.append(i_row)
    return uv_slab_grid(outer, inner, UV_QUILT_BODY, UV_QUILT_LINING, v_top_to_bottom=False)


def build_placket():
    """Diagonal offset front fastening placket with 5 painted cord-and-toggle closures (matching H01/H02)."""
    rows = 10
    cols = 4
    outer, inner = [], []
    for r in range(rows):
        t = r / (rows - 1)  # 0 bottom (waist) -> 1 top (collar)
        y = 0.02 + 0.395 * t
        # Offset slightly toward her left chest (+Z) as in H01/H02
        sec = common.interpolate(TORSO_SECTIONS, y)
        _, front, back, width, xoff, pf, pb = sec
        a_center = math.radians(24.0 - 8.0 * t)  # slightly diagonal offset
        o_row, i_row = [], []
        for c in range(cols):
            u_c = (c / (cols - 1)) - 0.5
            a = a_center + u_c * math.radians(22.0)
            x, z = superellipse(a, front, back, width, pf, pb)
            n = Vector((x / max(front, 1e-4) ** 2, 0.0, z / max(width, 1e-4) ** 2)).normalized()
            p = Vector((x + xoff, y, z))
            o_row.append(tuple(p + n * 0.008))
            i_row.append(tuple(p - n * 0.002))
        outer.append(o_row)
        inner.append(i_row)
    return uv_slab_grid(outer, inner, UV_QUILT_PLACKET, UV_QUILT_LINING, v_top_to_bottom=False)


def build_mantle_collar_drape():
    """Upper russet wool shawl draped naturally over the shoulders & front collar with antique brass clasp button.
    Wraps smoothly into Mantle.Back while keeping the ivory quilted chest & offset toggles completely clear."""
    rows = [
        (0.448, 0.074, 0.080, 0.086),
        (0.416, 0.104, 0.116, 0.146),
        (0.372, 0.120, 0.142, 0.194),
        (0.312, 0.108, 0.156, 0.206),
    ]
    angles = [math.radians(a) for a in range(-180, 181, 12)]
    outer, inner = [], []
    for r_i, (y, front, back, width) in enumerate(rows):
        t = r_i / (len(rows) - 1)
        o_row, i_row = [], []
        for a in angles:
            # Smooth curved front V-drape over upper chest, fuller rounded drape across shoulder caps & upper back
            front_lift = max(0.0, math.cos(a)) ** 1.6 * 0.072 * t
            side_drop = max(0.0, math.sin(a)) * 0.022 * t
            x, z = superellipse(a, front, back, width)
            n = Vector((x / max(front if x >= 0 else back, 1e-4) ** 2, 0.0, z / max(width, 1e-4) ** 2)).normalized()
            p = Vector((x - 0.008, y + front_lift - side_drop, z))
            o_row.append(tuple(p))
            i_row.append(tuple(p - n * 0.011))
        outer.append(o_row)
        inner.append(i_row)
    return uv_slab_grid(outer, inner, UV_MANTLE_OUTER, UV_MANTLE_INNER, v_top_to_bottom=True)


def build_spine():
    """Fitted ivory diamond-quilted torso, stand collar, offset toggle placket, russet shawl drape & brass clasp."""
    spine = UVPart()
    spine.add_uv(*uv_loft(TORSO_SECTIONS, UV_QUILT_BODY, 22), "HeroineQuilt")
    v, f, uvs, _ = build_collar()
    spine.add_uv(v, f, uvs, "HeroineQuilt")
    v, f, uvs, _ = build_placket()
    spine.add_uv(v, f, uvs, "HeroineQuilt")
    v, f, uvs, _ = build_mantle_collar_drape()
    spine.add_uv(v, f, uvs, "HeroineMantle")
    # Small antique brass mantle clasp button at upper-front-right collar (matching H01/H02)
    spine.add_uv(*uv_ellipsoid((0.011, 0.014, 0.014), UV_BRASS, 10, 6), "HeroineMetal", at=(0.110, 0.394, -0.020))
    return spine


def build_mantle_back():
    """Upper/mid flowing asymmetric russet shoulder mantle (child of Spine at (-0.085, 0.375, 0)).
    Sculpted with a generous diagonal wing profile in XY so even when billowing backward during runs and the
    Plate C lunge, the side camera reads a broad weathered russet wool shape with the striped inner lining
    curving visibly along its lower underside."""
    part = UVPart()
    rows, cols = 7, 13
    outer, inner = [], []
    for r in range(rows):
        t = r / (rows - 1)  # 0 = shoulder top tucked under shawl, 1 = mid-back transition to Mantle.Tail
        y = 0.02 - 0.32 * t
        x_center = -0.025 - 0.145 * (t ** 1.08)
        half_w = 0.185 + 0.065 * t
        z_shift = 0.028 * t
        o_row, i_row = [], []
        for c in range(cols):
            s = (c / (cols - 1)) * 2.0 - 1.0  # -1 (right/-Z camera side) .. +1 (left/+Z far side)
            # Broad graceful flare: camera side (-1) sweeps slightly higher & further back, while center/far side
            # hangs deeper in -Y so the side view sees a broad cloth plane & open striped underside like Plate C!
            arch = 0.055 * (1.0 - s * s)
            ripple = 0.016 * math.sin(s * math.pi * 2.1) * t
            y_asym = -0.085 * (s + 0.45) * t
            x_sweep = -0.055 * (1.0 - s) * 0.5 * t
            z = z_shift + s * half_w
            x = x_center - arch + ripple + x_sweep
            n = Vector((-0.84, 0.44, s * 0.30)).normalized()
            p = Vector((x, y + y_asym, z))
            o_row.append(tuple(p))
            i_row.append(tuple(p - n * 0.010))
        outer.append(o_row)
        inner.append(i_row)
    v, f, uvs, _ = uv_slab_grid(outer, inner, UV_MANTLE_OUTER, UV_MANTLE_INNER, v_top_to_bottom=True)
    part.add_uv(v, f, uvs, "HeroineMantle", smooth=True)
    return part


def build_mantle_tail():
    """Lower asymmetric trailing wing of the russet mantle (child of Mantle.Back at (-0.140, -0.275, 0.026)).
    Forms Plate C's broad diagonal trailing wool wing with open striped underside visible in side view."""
    part = UVPart()
    rows, cols = 7, 13
    outer, inner = [], []
    for r in range(rows):
        t = r / (rows - 1)  # 0 = flush inside Mantle.Back lower edge, 1 = broad asymmetric diagonal hem tip
        y = 0.015 - 0.31 * t
        x_center = 0.008 - 0.185 * (t ** 1.05)
        half_w = 0.242 * (1.0 - 0.36 * t)
        z_shift = 0.038 * t
        o_row, i_row = [], []
        for c in range(cols):
            s = (c / (cols - 1)) * 2.0 - 1.0
            arch = 0.052 * (1.0 - s * s) * (1.0 - 0.22 * t)
            ripple = 0.020 * math.sin(s * math.pi * 2.1) * (0.85 + 0.35 * t)
            # Strong diagonal Plate C fan: far side (+Z) drops lower while camera side (-Z) lifts slightly,
            # opening a wide diagonal view of both the russet wool top and the striped inner lining!
            y_asym = -0.075 * (s + 0.42) - 0.115 * (s + 0.35) * t - 0.012 * math.sin(s * 8.0) * (t * t)
            x_sweep = -0.048 * (1.0 - s) * 0.5 * (0.6 + 0.4 * t)
            z = z_shift + s * half_w
            x = x_center - arch + ripple + x_sweep
            n = Vector((-0.82, 0.46, s * 0.32)).normalized()
            p = Vector((x, y + y_asym, z))
            o_row.append(tuple(p))
            i_row.append(tuple(p - n * 0.010))
        outer.append(o_row)
        inner.append(i_row)
    v, f, uvs, _ = uv_slab_grid(outer, inner, UV_MANTLE_OUTER, UV_MANTLE_INNER, v_top_to_bottom=True)
    part.add_uv(v, f, uvs, "HeroineMantle", smooth=True)
    return part


def build_neck():
    neck = UVPart()
    neck.add_uv(*uv_lathe([(0.040, -0.04), (0.035, 0.025), (0.036, 0.088)], UV_NECK, 14), "HeroineHeadHair")
    return neck


def build_head():
    """Sculpted distinctly individual female head with exact front-cylindrical UV mapping onto HeroineHeadHair's
    painted face (eyes, brows, nose freckles, sculpted lips, ears). Origin is the Head joint at base of skull."""
    head = UVPart()
    # Sculpted head loft from refined chin (-0.010) to crown (0.188) with slender jawline, cheekbones & brow plane
    sections = [
        (-0.010, 0.000, 0.000, 0.000, 0.032, 2.0, 2.0),  # under-chin apex
        (0.004, 0.044, 0.052, 0.038, 0.026, 1.75, 2.0),  # refined tapered chin & jaw
        (0.028, 0.066, 0.074, 0.056, 0.019, 1.85, 2.0),  # lips level
        (0.058, 0.080, 0.088, 0.068, 0.012, 1.95, 2.0),  # cheeks / nose base
        (0.088, 0.085, 0.095, 0.073, 0.008, 2.0, 2.0),   # eyes level
        (0.114, 0.085, 0.097, 0.074, 0.005, 2.0, 2.0),   # brow / forehead
        (0.148, 0.077, 0.093, 0.070, 0.000, 2.0, 2.0),   # upper forehead
        (0.175, 0.050, 0.068, 0.052, -0.006, 2.0, 2.0),  # upper skull
        (0.190, 0.000, 0.000, 0.000, -0.010, 2.0, 2.0),  # crown
    ]
    seg = 28
    verts, faces, face_uvs, rings = [], [], [], []
    for y, front, back, width, xoff, pf, pb in sections:
        if width <= 1e-6:
            rings.append([len(verts)])
            verts.append((xoff, y, 0.0))
            continue
        ring = []
        for i in range(seg):
            theta = 2.0 * math.pi * i / seg
            x, z = superellipse(theta, front, back, width, pf, pb)
            # Subtle sculptural facial relief: refined nose ridge, subtle eye socket recess, cheek contour
            if x > 0.0:
                ang = abs(math.atan2(z, x))
                # Subtle nose bridge & tip prominence in profile!
                nose_w = math.exp(-((ang / 0.20) ** 2))
                nose_v = math.exp(-(((y - 0.063) / 0.018) ** 2))
                x += 0.017 * nose_w * nose_v
                # Slight brow ridge above eyes
                brow_v = math.exp(-(((y - 0.106) / 0.012) ** 2)) * math.exp(-((ang / 0.65) ** 2))
                x += 0.004 * brow_v
                # Gentle chin point
                chin_v = math.exp(-(((y - 0.008) / 0.012) ** 2)) * math.exp(-((ang / 0.35) ** 2))
                x += 0.007 * chin_v
                # Subtle lip volume
                lip_v = math.exp(-(((y - 0.031) / 0.008) ** 2)) * math.exp(-((ang / 0.30) ** 2))
                x += 0.005 * lip_v
            ring.append(len(verts))
            verts.append((x + xoff, y, z))
        rings.append(ring)

    def face_uv_at(p):
        vx, vy, vz = p
        # Center of head for cylindrical angle
        ang = math.atan2(vz, vx - 0.006)
        # Map +/- 117 deg cleanly across [0.02, 0.46] centered at 0.24 so eyes at +/-26 deg hit exact painted irises!
        u = 0.24 + (ang / (0.65 * math.pi)) * 0.22
        u = max(0.02, min(0.46, u))
        # Map y from -0.010..0.185 onto v = 0.35..0.95 (eyes at y=0.088 -> v=0.652, lips y=0.031 -> v=0.476!)
        v = 0.35 + ((vy + 0.010) / 0.195) * 0.60
        v = max(0.32, min(0.98, v))
        return (u, v)

    for a, b in zip(rings, rings[1:]):
        if len(a) == 1:
            for i in range(seg):
                f = [a[0], b[(i + 1) % seg], b[i]]
                faces.append(f)
                face_uvs.append([face_uv_at(verts[idx]) for idx in f])
        elif len(b) == 1:
            for i in range(seg):
                f = [a[i], a[(i + 1) % seg], b[0]]
                faces.append(f)
                face_uvs.append([face_uv_at(verts[idx]) for idx in f])
        else:
            for i in range(seg):
                f = [a[i], a[(i + 1) % seg], b[(i + 1) % seg], b[i]]
                faces.append(f)
                face_uvs.append([face_uv_at(verts[idx]) for idx in f])

    head.add_uv(verts, faces, face_uvs, "HeroineHeadHair", smooth=True)

    # Small sculpted ears on both sides (UV mapped to warm skin/ear tone)
    ear_uv = (0.08, 0.14, 0.56, 0.66)
    for sz in (1.0, -1.0):
        head.add_uv(*uv_ellipsoid((0.016, 0.024, 0.008), ear_uv, 10, 6), "HeroineHeadHair",
                    at=(-0.002, 0.076, sz * 0.075), r=rot(y=sz * -18.0, z=-10.0))
    return head


def build_headwear_hair():
    """Rich sculpted auburn crown hair cap, parted front waves, loose copper-auburn forelocks framing her face,
    and the dark leather hair tie at the upper-back crown. Attached to Headwear (origin at (0, 0.10, 0) in Head)
    so Headwear has a clean top-of-head renderer with ZERO hat, helmet, or mask!"""
    hair = UVPart()
    # Sculpted volume hair cap covering crown, sides, temples and nape while keeping face & profile crystal clear!
    cap = [
        (-0.075, 0.010, 0.088, 0.072, -0.028, 2.0, 2.0),  # nape
        (-0.035, 0.032, 0.106, 0.085, -0.022, 2.0, 2.0),  # behind ears
        (0.015, 0.068, 0.114, 0.092, -0.014, 2.0, 2.0),   # temples / upper back
        (0.058, 0.092, 0.110, 0.090, -0.008, 2.0, 2.0),   # high forehead line
        (0.092, 0.080, 0.092, 0.076, -0.008, 2.0, 2.0),   # crown top
        (0.112, 0.048, 0.056, 0.048, -0.010, 2.0, 2.0),   # crown crest
        (0.120, 0.000, 0.000, 0.000, -0.012, 2.0, 2.0),   # apex (~1.73m world!)
    ]
    hair.add_uv(*uv_loft(cap, UV_HAIR, 22), "HeroineHeadHair", smooth=True)

    # Soft center-parted front sweeping hair waves hugging forehead & temples naturally (matching H02)
    for sz in (1.0, -1.0):
        # Sleek contoured wave sweeping back from center part over temple toward ponytail tie
        wave_pts = [
            (0.070, 0.084, sz * 0.005),
            (0.074, 0.074, sz * 0.032),
            (0.058, 0.052, sz * 0.062),
            (0.022, 0.028, sz * 0.076),
            (-0.032, 0.024, sz * 0.070),
            (-0.088, 0.028, sz * 0.024),
        ]
        hair.add_uv(*uv_hair_lock(wave_pts,
                                  [0.010, 0.016, 0.017, 0.016, 0.016, 0.012],
                                  [0.012, 0.015, 0.014, 0.013, 0.013, 0.011], UV_HAIR, 10), "HeroineHeadHair")
        # Loose sunlit copper-auburn cheek/temple forelock framing her profile (signature detail from C & H02!)
        forelock = [
            (0.060, 0.054, sz * 0.056),
            (0.058, 0.020, sz * 0.068),
            (0.044, -0.022, sz * 0.070),
            (0.030, -0.058, sz * 0.064),
            (0.020, -0.082, sz * 0.054),
        ]
        hair.add_uv(*uv_hair_lock(forelock,
                                  [0.009, 0.012, 0.011, 0.008, 0.003],
                                  [0.008, 0.009, 0.008, 0.006, 0.002], UV_HAIR, 8), "HeroineHeadHair")
        # Small loose nape wisp tucked behind ear
        nape_wisp = [
            (-0.016, -0.028, sz * 0.062),
            (-0.026, -0.064, sz * 0.056),
            (-0.034, -0.096, sz * 0.042),
        ]
        hair.add_uv(*uv_hair_lock(nape_wisp, [0.010, 0.009, 0.003], [0.008, 0.007, 0.002], UV_HAIR, 7), "HeroineHeadHair")

    # Dark worn leather cord hair tie at upper-back crown (where high Ponytail joins!)
    hair.add_uv(*uv_lathe([(0.026, -0.014), (0.030, 0.0), (0.026, 0.014)], UV_HAIR_TIE, 12),
                "HeroineHeadHair", at=(-0.095, 0.028, 0.0), r=rot(z=-55.0), smooth=False)
    return hair


def build_ponytail_upper():
    """High wind-tousled ponytail upper half (child of Head at (-0.092, 0.125, 0.0)).
    Three smoothly curved separated sculpted wavy locks arching up and back from the high leather tie."""
    tail = UVPart()
    # Smooth 8-point central lush arch
    main_pts = [
        (0.000,  0.000, 0.000),
        (-0.022, 0.018, 0.000),
        (-0.048, 0.024, 0.000),
        (-0.074, 0.012, 0.002),
        (-0.094, -0.016, 0.004),
        (-0.106, -0.056, 0.004),
        (-0.114, -0.098, 0.003),
        (-0.118, -0.138, 0.002),
    ]
    tail.add_uv(*uv_hair_lock(main_pts,
                              [0.022, 0.034, 0.042, 0.046, 0.044, 0.040, 0.036, 0.032],
                              [0.022, 0.032, 0.038, 0.040, 0.038, 0.035, 0.032, 0.028], UV_HAIR, 12), "HeroineHeadHair")
    # Separated upper buoyant lock (gives Plate C's airy separated-locks silhouette!)
    upper_pts = [
        (-0.004, 0.006, -0.006),
        (-0.028, 0.032, -0.012),
        (-0.060, 0.046, -0.018),
        (-0.096, 0.042, -0.022),
        (-0.130, 0.022, -0.022),
        (-0.158, -0.012, -0.018),
        (-0.180, -0.052, -0.014),
    ]
    tail.add_uv(*uv_hair_lock(upper_pts,
                              [0.012, 0.019, 0.024, 0.025, 0.022, 0.016, 0.007],
                              [0.010, 0.016, 0.018, 0.018, 0.016, 0.012, 0.005], UV_HAIR, 10), "HeroineHeadHair")
    # Separated side lock on far side (+Z)
    side_pts = [
        (-0.004, 0.000, 0.008),
        (-0.028, 0.014, 0.020),
        (-0.058, 0.012, 0.030),
        (-0.088, -0.010, 0.036),
        (-0.114, -0.048, 0.035),
        (-0.134, -0.098, 0.028),
        (-0.146, -0.150, 0.018),
    ]
    tail.add_uv(*uv_hair_lock(side_pts,
                              [0.012, 0.018, 0.023, 0.024, 0.020, 0.014, 0.006],
                              [0.010, 0.015, 0.018, 0.018, 0.015, 0.010, 0.004], UV_HAIR, 10), "HeroineHeadHair")
    return tail


def build_ponytail_tip():
    """Lower cascading wavy separated locks of the high ponytail (child of Ponytail at (-0.115, -0.130, 0.0))."""
    tip = UVPart()
    # Smooth central cascading wavy S-tail
    c_pts = [
        (0.000,  0.018,  0.000),
        (-0.012, -0.028, -0.004),
        (-0.032, -0.076, -0.009),
        (-0.052, -0.126, -0.012),
        (-0.048, -0.172, -0.010),
        (-0.042, -0.214, -0.007),
        (-0.062, -0.254, -0.004),
    ]
    tip.add_uv(*uv_hair_lock(c_pts,
                             [0.030, 0.034, 0.032, 0.026, 0.020, 0.014, 0.004],
                             [0.026, 0.028, 0.026, 0.022, 0.016, 0.011, 0.003], UV_HAIR, 10), "HeroineHeadHair")
    # Trailing windswept curl
    w_pts = [
        (-0.006, 0.012, -0.012),
        (-0.032, -0.022, -0.019),
        (-0.062, -0.064, -0.024),
        (-0.092, -0.112, -0.024),
        (-0.118, -0.162, -0.016),
    ]
    tip.add_uv(*uv_hair_lock(w_pts,
                             [0.016, 0.020, 0.018, 0.013, 0.004],
                             [0.013, 0.016, 0.015, 0.010, 0.003], UV_HAIR, 9), "HeroineHeadHair")
    # Secondary inner wavy lock (+Z)
    i_pts = [
        (0.004,  0.008, 0.014),
        (-0.010, -0.040, 0.022),
        (-0.030, -0.090, 0.026),
        (-0.044, -0.142, 0.022),
        (-0.034, -0.198, 0.013),
    ]
    tip.add_uv(*uv_hair_lock(i_pts,
                             [0.016, 0.019, 0.017, 0.012, 0.004],
                             [0.013, 0.015, 0.014, 0.010, 0.003], UV_HAIR, 9), "HeroineHeadHair")
    return tip


def build_upper_arm(side):
    """Dark charcoal-umber fitted long undersleeve, tucked cleanly into the sleeveless quilted armhole."""
    upper = UVPart()
    upper.add_uv(*uv_limb(UPPER_LEN, 0.046, 0.039, UV_CLOTH, 14), "HeroineClothLeather")
    # Small quilted armhole shoulder flange cap so the arm-to-vest seam looks tailored
    upper.add_uv(*uv_ellipsoid((0.056, 0.036, 0.046), UV_QUILT_BODY, 12, 6), "HeroineQuilt",
                 at=(-0.004, 0.008, -side * 0.014))
    return upper


def build_forearm(side):
    """Asymmetric forearms:
    - RIGHT (side < 0, sword hand): dark charcoal upper forearm + worn brown leather fencing glove gauntlet cuff.
    - LEFT  (side > 0, free hand):  dark charcoal fitted long sleeve all the way to the wrist."""
    fore = UVPart()
    if side < 0.0:
        # Upper forearm charcoal sleeve
        fore.add_uv(*uv_limb(FORE_LEN * 0.56, 0.039, 0.035, UV_CLOTH, 14), "HeroineClothLeather")
        # Flared worn brown leather fencing glove gauntlet cuff from mid-forearm to wrist
        cuff = [
            (-FORE_LEN - 0.008, 0.038, 0.040, 0.038, 0.0, 2.0, 2.0),
            (-FORE_LEN * 0.68, 0.044, 0.046, 0.044, 0.0, 2.0, 2.0),
            (-FORE_LEN * 0.44, 0.052, 0.056, 0.052, -0.002, 2.0, 2.0),
        ]
        fore.add_uv(*uv_loft(cuff, UV_GLOVE_BELT, 14), "HeroineClothLeather", smooth=False)
    else:
        # Full charcoal fitted sleeve to wrist with subtle rolled wrist edge
        fore.add_uv(*uv_limb(FORE_LEN, 0.039, 0.032, UV_CLOTH, 14), "HeroineClothLeather")
        wrist = [
            (-FORE_LEN - 0.004, 0.035, 0.036, 0.035, 0.0, 2.0, 2.0),
            (-FORE_LEN + 0.022, 0.036, 0.037, 0.036, 0.0, 2.0, 2.0),
        ]
        fore.add_uv(*uv_loft(wrist, UV_CLOTH, 12), "HeroineClothLeather", smooth=False)
    return fore


def build_hand(side):
    """Asymmetric hands matching Plate C & H01:
    - RIGHT (side < 0): worn dark brown leather fencing glove gripping the saber hilt.
    - LEFT  (side > 0): BARE skin expressive open female hand with thumb & separated fingers (for Plate C counterweight & mantle catch!)."""
    hand = UVPart()
    if side < 0.0:
        hand.add_uv(*uv_lathe([(0.039, 0.004), (0.044, -0.025), (0.038, -0.042)], UV_GLOVE_BELT, 12),
                    "HeroineClothLeather", smooth=False)
        hand.add_uv(*uv_ellipsoid((0.042, 0.048, 0.038), UV_GLOVE_BELT, 12, 7),
                    "HeroineClothLeather", at=(0.008, -0.052, 0.0))
        hand.add_uv(*uv_ellipsoid((0.017, 0.032, 0.017), UV_GLOVE_BELT, 8, 5),
                    "HeroineClothLeather", at=(0.038, -0.038, -0.026), r=rot(z=-35.0))
    else:
        # Bare slender female hand: palm + 4 gracefully tapered fingers + thumb
        hand.add_uv(*uv_ellipsoid((0.032, 0.044, 0.018), UV_BARE_HAND, 12, 7),
                    "HeroineHeadHair", at=(0.004, -0.040, 0.0))
        # Thumb
        hand.add_uv(*uv_limb(0.040, 0.010, 0.007, UV_BARE_HAND, 8), "HeroineHeadHair",
                    at=(0.024, -0.026, 0.010), r=rot(z=32.0, x=14.0))
        # Four slightly fanned expressive fingers (readable in Plate C counterweight & mantle catch!)
        for k, (fx, flen, spread) in enumerate((
            (0.022, 0.054, 14.0),
            (0.008, 0.060, 4.0),
            (-0.006, 0.056, -5.0),
            (-0.019, 0.046, -14.0),
        )):
            hand.add_uv(*uv_limb(flen, 0.0085, 0.0055, UV_BARE_HAND, 8), "HeroineHeadHair",
                        at=(fx, -0.072, 0.002 * (k - 1.5)), r=rot(z=spread))
    return hand


def build_thigh(side):
    """Fitted dark charcoal-brown traveling trousers (lean athletic female taper)."""
    return UVPart().add_uv(*uv_limb(THIGH_LEN, 0.074, 0.054, UV_CLOTH, 14, sx=1.04), "HeroineClothLeather")


def build_shin(side):
    """Charcoal trousers tucked into tall worn dark charcoal-brown flat leather boots with folded top cuff."""
    shin = UVPart()
    shin.add_uv(*uv_limb(SHIN_LEN, 0.052, 0.040, UV_CLOTH, 14), "HeroineClothLeather")
    # Tall boot shaft reaching just below knee (Y_local = -0.10 to -0.39)
    shaft = [
        (-SHIN_LEN - 0.008, 0.050, 0.054, 0.048, 0.0, 2.0, 2.0),
        (-0.26, 0.055, 0.059, 0.053, 0.0, 2.0, 2.0),
        (-0.13, 0.062, 0.066, 0.060, 0.0, 2.0, 2.0),
    ]
    shin.add_uv(*uv_loft(shaft, UV_BOOT, 16), "HeroineClothLeather")
    # Folded soft leather cuff just below the knee (matching H01)
    cuff = [
        (-0.145, 0.068, 0.073, 0.068, 0.0, 2.0, 2.0),
        (-0.045, 0.076, 0.082, 0.076, 0.0, 2.0, 2.0),
    ]
    shin.add_uv(*uv_loft(cuff, UV_BOOT, 16), "HeroineClothLeather", smooth=False)
    return shin


def build_boot(side):
    """Worn flat practical leather boot foot resting cleanly on Y = 0 (ankle joint is at Y = 0.09)."""
    boot = UVPart()
    # Ankle-to-heel + flat sole + subtly tapered toe
    foot_sections = [
        (-0.090, 0.145, 0.072, 0.050, 0.032, 2.1, 2.1),  # sole bottom at world Y = 0.000!
        (-0.072, 0.148, 0.074, 0.051, 0.034, 2.1, 2.1),  # sole welt
        (-0.035, 0.125, 0.068, 0.050, 0.025, 2.0, 2.0),  # instep
        (0.012, 0.060, 0.062, 0.052, 0.002, 2.0, 2.0),   # ankle
    ]
    boot.add_uv(*uv_loft(foot_sections, UV_BOOT, 16), "HeroineClothLeather")
    return boot


def build_saber(hand_obj):
    """Light, practical, gently curved single-edged fencing saber matching Plate C & H01:
    wrapped dark leather grip, compact antique brass D-guard knuckle bow & oval guard disc,
    slender fullered steel blade (0.80 m length, edge facing -Y, curving gently upward along +Y).
    Creates Saber and Saber.Tip joints under hand_obj."""
    saber = UVPart()
    # Wrapped dark leather grip
    saber.add_uv(*uv_tube([(-0.068, 0.0, 0.0), (0.0, 0.0, 0.0), (0.056, 0.0, 0.0)],
                          [0.014, 0.017, 0.015], UV_GRIP, 10), "HeroineMetal")
    # Compact antique brass pommel, oval guard disc & subtle rear quillon
    saber.add_uv(*uv_ellipsoid((0.020, 0.018, 0.018), UV_BRASS, 10, 6), "HeroineMetal", at=(-0.080, 0.0, 0.0))
    saber.add_uv(*uv_ellipsoid((0.012, 0.044, 0.028), UV_BRASS, 12, 6), "HeroineMetal", at=(0.064, -0.004, 0.0))
    saber.add_uv(*uv_tube([(0.064, 0.032, 0.0), (0.048, 0.048, 0.0), (0.032, 0.045, 0.0)],
                          0.006, UV_BRASS, 6), "HeroineMetal")
    # Compact antique brass D-guard knuckle bow (graceful slim fencing guard like Plate C & H01)
    bow_pts = [
        (0.062, -0.042, 0.0),
        (0.038, -0.075, 0.0),
        (-0.010, -0.086, 0.0),
        (-0.054, -0.070, 0.0),
        (-0.078, -0.028, 0.0),
        (-0.080, -0.010, 0.0),
    ]
    saber.add_uv(*uv_tube(bow_pts, [0.008, 0.007, 0.007, 0.007, 0.006, 0.006], UV_BRASS, 8), "HeroineMetal")

    # Slender gently curved single-edged steel blade with explicit U (edge->spine) & V (hilt->tip) UVs!
    n = 16
    length = 0.80
    verts, faces, face_uvs = [], [], []
    thick = 0.009
    for k in range(n + 1):
        t = k / n
        x = 0.074 + length * t
        y = 0.082 * t * t  # gentle upward saber curve
        # Tangent and normal in XY
        dx = length
        dy = 0.164 * t
        mag = math.hypot(dx, dy)
        nx, ny = -dy / mag, dx / mag  # points toward +Y (spine)
        w = 0.034 - 0.011 * t if k < n - 1 else (0.018 if k == n - 1 else 0.0015)
        # 4 cross-section vertices: cutting edge (-n, z=0), right flat (+z/2), spine (+n, z=0), left flat (-z/2)
        p = Vector((x, y, 0.0))
        nv = Vector((nx, ny, 0.0))
        verts.append(tuple(p - nv * (w * 0.55)))                       # 0: honed edge (-Y)
        verts.append(tuple(p + nv * (w * 0.10) + Vector((0, 0, -thick * 0.5))))  # 1: camera-side bevel
        verts.append(tuple(p + nv * (w * 0.45)))                       # 2: spine (+Y)
        verts.append(tuple(p + nv * (w * 0.10) + Vector((0, 0, thick * 0.5))))   # 3: far-side bevel

    for k in range(n):
        v0, v1 = k / n, (k + 1) / n
        a, b = 4 * k, 4 * (k + 1)
        # 4 longitudinal faces around blade diamond cross-section, U=0 at sharp edge, U=1 at spine!
        quads = [
            ([a + 0, b + 0, b + 1, a + 1], (0.0, 0.5)),
            ([a + 1, b + 1, b + 2, a + 2], (0.5, 1.0)),
            ([a + 2, b + 2, b + 3, a + 3], (1.0, 0.5)),
            ([a + 3, b + 3, b + 0, a + 0], (0.5, 0.0)),
        ]
        for q, (ua, ub) in quads:
            faces.append(q)
            face_uvs.append([map_uv(ua, v0, UV_STEEL), map_uv(ua, v1, UV_STEEL),
                             map_uv(ub, v1, UV_STEEL), map_uv(ub, v0, UV_STEEL)])
    saber.add_uv(verts, faces, face_uvs, "HeroineMetal", smooth=False)

    saber_obj = make_joint("Saber", hand_obj, (0.015, -0.055, 0.0), saber)
    make_joint("Saber.Tip", saber_obj, (0.074 + length, 0.082, 0.0))
    return saber_obj


# --------------------------------------------------------------------------------------------------------------
# Assemble full Heroine hierarchy

# Left-waist scabbard hang angle (blade extends backward & downward at -148 deg from +X)
SCABBARD_ANGLE_DEG = -148.0
SCABBARD_OFFSET = (0.115, 0.045, 0.205)


def build_scabbard():
    """Tailored worn dark leather saber scabbard with antique brass locket (mouth), middle suspension band,
    pointed brass chape (tip) and two short leather belt hanger straps. Built in Scabbard local space with
    identity rest rotation along SCABBARD_ANGLE_DEG so Saber placed at child Saber.Holster with Z=-148 deg
    seats cleanly inside while its brass D-guard and ribbed grip protrude forward-up at the left waist."""
    scab = UVPart()
    ang = math.radians(SCABBARD_ANGLE_DEG)
    r_scab = rot(z=SCABBARD_ANGLE_DEG)

    # Curved scabbard profile matching build_saber (blade x in [0.074, 0.874], y = 0.082 * t^2)
    # with generous clearance so the steel blade never clips through the leather walls.
    n = 16
    length = 0.825
    start_x = 0.068

    def add_sheath_segment(k_start, k_end, half_w_scale, half_t, mat, uv_rect, cap_start=False, cap_end=False):
        verts, faces, face_uvs = [], [], []
        seg_ring = 8
        count = k_end - k_start + 1
        for idx in range(count):
            k = k_start + idx
            t = k / n
            x = start_x + length * t
            y = 0.082 * (min(t, 1.0) ** 2)
            dx = length
            dy = 0.164 * min(t, 1.0)
            mag = math.hypot(dx, dy)
            nx, ny = -dy / mag, dx / mag
            # Taper softly toward the tip chape
            w = (0.046 - 0.016 * t) * half_w_scale
            th = half_t * (1.0 - 0.22 * t)
            if k == n:
                w *= 0.35
                th *= 0.45
            center = Vector((x, y, 0.0))
            nv = Vector((nx, ny, 0.0))
            for s in range(seg_ring):
                a = 2.0 * math.pi * s / seg_ring
                # Oval cross-section in (nv, Z)
                p = center + nv * (math.cos(a) * w * 0.5) + Vector((0.0, 0.0, math.sin(a) * th * 0.5))
                verts.append(tuple(p))
        for idx in range(count - 1):
            v0 = idx / max(count - 1, 1)
            v1 = (idx + 1) / max(count - 1, 1)
            r0 = idx * seg_ring
            r1 = (idx + 1) * seg_ring
            for s in range(seg_ring):
                s1 = (s + 1) % seg_ring
                u0, u1 = s / seg_ring, (s + 1) / seg_ring
                faces.append([r0 + s, r0 + s1, r1 + s1, r1 + s])
                face_uvs.append([map_uv(u0, v0, uv_rect), map_uv(u1, v0, uv_rect),
                                 map_uv(u1, v1, uv_rect), map_uv(u0, v1, uv_rect)])
        if cap_start:
            cap = list(reversed(range(seg_ring)))
            faces.append(cap)
            face_uvs.append([map_uv(0.5 + 0.3 * math.cos(2 * math.pi * s / seg_ring),
                                    0.06, uv_rect) for s in range(seg_ring)])
        if cap_end:
            r_last = (count - 1) * seg_ring
            cap = [r_last + s for s in range(seg_ring)]
            faces.append(cap)
            face_uvs.append([map_uv(0.5 + 0.3 * math.cos(2 * math.pi * s / seg_ring),
                                    0.94, uv_rect) for s in range(seg_ring)])
        scab.add_uv(verts, faces, face_uvs, mat, r=r_scab, smooth=True)

    # Main dark worn leather scabbard body
    add_sheath_segment(0, n, 1.0, 0.022, "HeroineClothLeather", UV_BOOT, cap_start=True, cap_end=True)
    # Antique brass locket collar at the mouth (k=0..2)
    add_sheath_segment(0, 2, 1.16, 0.027, "HeroineMetal", UV_BRASS, cap_start=True, cap_end=False)
    # Antique brass middle suspension band (k=5..6)
    add_sheath_segment(5, 6, 1.15, 0.026, "HeroineMetal", UV_BRASS)
    # Antique brass chape tip protector (k=13..16)
    add_sheath_segment(13, n, 1.14, 0.025, "HeroineMetal", UV_BRASS, cap_start=False, cap_end=True)

    # Two short worn brown leather hanger straps connecting the scabbard up to her left waist belt
    # Mouth strap (near x_local = -0.07, y_local = -0.04) up to belt (x = -0.04, y = +0.065, z = -0.055)
    mouth_pt = tuple(r_scab @ Vector((0.12, 0.005, 0.0)))
    mid_pt = tuple(r_scab @ Vector((0.35, 0.015, 0.0)))
    scab.add_uv(*uv_tube([mouth_pt, (-0.06, 0.015, -0.025), (-0.045, 0.065, -0.058)],
                         0.0085, UV_GLOVE_BELT, 6), "HeroineClothLeather", smooth=False)
    scab.add_uv(*uv_tube([mid_pt, (-0.23, -0.045, -0.025), (-0.17, 0.065, -0.062)],
                         0.0085, UV_GLOVE_BELT, 6), "HeroineClothLeather", smooth=False)
    return scab


def build_heroine():
    kit.reset()
    joints = {}

    def add(name, parent, offset, part=None):
        joints[name] = make_joint(name, parent, offset, part)
        return joints[name]

    root = add("Heroine", None, (0.0, 0.0, 0.0))
    hips = add("Hips", root, (0.0, HIPS_Y, 0.0), build_hips())
    scabbard = add("Scabbard", hips, SCABBARD_OFFSET, build_scabbard())
    add("Saber.Holster", scabbard, (0.0, 0.0, 0.0))
    for side, z in (("L", THIGH_Z), ("R", -THIGH_Z)):
        sign = 1.0 if side == "L" else -1.0
        thigh = add(f"Thigh.{side}", hips, (0.0, -THIGH_DROP, z), build_thigh(sign))
        shin = add(f"Shin.{side}", thigh, (0.0, -THIGH_LEN, 0.0), build_shin(sign))
        add(f"Boot.{side}", shin, (0.0, -SHIN_LEN, 0.0), build_boot(sign))
    for tail, back in (("CoatTail.Front", False), ("CoatTail.Back", True)):
        add(tail, hips, (0.0, -COAT_DROP, 0.0), build_coat(back))

    spine = add("Spine", hips, (0.0, SPINE_UP, 0.0), build_spine())
    mantle_back = add("Mantle.Back", spine, (-0.085, 0.375, 0.0), build_mantle_back())
    add("Mantle.Tail", mantle_back, (-0.140, -0.275, 0.026), build_mantle_tail())

    neck = add("Neck", spine, (0.0, NECK_UP, 0.0), build_neck())
    head = add("Head", neck, (0.0, HEAD_UP, 0.0), build_head())
    add("Headwear", head, (0.0, HELM_UP, 0.0), build_headwear_hair())
    ponytail = add("Ponytail", head, (-0.092, 0.125, 0.0), build_ponytail_upper())
    add("Ponytail.Tip", ponytail, (-0.115, -0.130, 0.0), build_ponytail_tip())

    for side, z in (("L", SHOULDER_Z), ("R", -SHOULDER_Z)):
        sign = 1.0 if side == "L" else -1.0
        upper = add(f"UpperArm.{side}", spine, (SHOULDER_X, SHOULDER_UP, z), build_upper_arm(sign))
        fore = add(f"Forearm.{side}", upper, (0.0, -UPPER_LEN, 0.0), build_forearm(sign))
        hand = add(f"Hand.{side}", fore, (0.0, -FORE_LEN, 0.0), build_hand(sign))
        if side == "R":
            build_saber(hand)

    return root, joints


# --------------------------------------------------------------------------------------------------------------
# Textured preview rendering & FBX/.blend export

def render_textured_previews(folder):
    """Renders textured orthographic right, front, back, plus close-up face/torso and mantle-reverse views."""
    folder = os.path.abspath(folder)
    os.makedirs(folder, exist_ok=True)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "TEXTURE"
    scene.display.shading.show_object_outline = False
    scene.render.film_transparent = False
    if scene.world is None:
        scene.world = bpy.data.worlds.new("PreviewWorld")
    scene.world.color = (0.76, 0.75, 0.72)

    cam_data = bpy.data.cameras.new("PreviewCam")
    cam_data.type = "ORTHO"
    cam_data.sensor_fit = "VERTICAL"
    cam = bpy.data.objects.new("PreviewCam", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam

    # Full-body orthographic turnaround views (Blender axes: X=Unity X, Y=Unity Z, Z=Unity Y)
    views = [
        ("heroine_right",   (0.0, -5.0, 0.94),   (math.pi / 2, 0.0, 0.0),           1.96, 800, 1080),
        ("heroine_front",   (5.0, 0.0, 0.94),    (math.pi / 2, 0.0, math.pi / 2),   1.96, 800, 1080),
        ("heroine_back",    (-5.0, 0.0, 0.94),   (math.pi / 2, 0.0, -math.pi / 2),  1.96, 800, 1080),
        ("heroine_closeup", (3.2, -1.6, 1.38),   (math.pi / 2, 0.0, 1.12),          0.78, 960, 960),
        ("heroine_face",    (3.0, -0.35, 1.57),  (math.pi / 2, 0.0, 1.45),          0.36, 768, 768),
        ("heroine_mantle_in", (2.6, -2.6, 0.85), (math.pi / 2 - 0.16, 0.0, 0.78),   0.88, 800, 800),
    ]
    for name, loc, rot_e, ortho, rx, ry in views:
        cam_data.ortho_scale = ortho
        scene.render.resolution_x = rx
        scene.render.resolution_y = ry
        scene.render.resolution_percentage = 100
        cam.location = loc
        cam.rotation_euler = rot_e
        scene.render.filepath = os.path.join(folder, f"{name}.png")
        bpy.ops.render.render(write_still=True)

    bpy.data.objects.remove(cam)
    print(f"[phase3d] previews saved to {folder}, {common.triangle_count()} triangles")


def export_heroine(root):
    os.makedirs(MODELS_DIR, exist_ok=True)
    os.makedirs(os.path.dirname(BLEND_OUT), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    bpy.ops.object.select_all(action="DESELECT")

    def select_tree(obj):
        obj.select_set(True)
        for child in obj.children:
            select_tree(child)

    select_tree(root)
    fbx_path = os.path.join(MODELS_DIR, "Heroine.fbx")
    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        object_types={"EMPTY", "MESH"},
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        bake_anim=False,
        path_mode="RELATIVE",
    )
    print(f"[phase3d] exported {os.path.relpath(fbx_path, REPO)} & {os.path.relpath(BLEND_OUT, REPO)}: {common.triangle_count()} triangles")


def main():
    root, _ = build_heroine()
    folder = common.option("--preview")
    if folder:
        render_textured_previews(folder)
        return
    export_heroine(root)


if __name__ == "__main__":
    main()
