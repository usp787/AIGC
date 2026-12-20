"""Shared code for the Phase 3B Opus character models: section lofts, slabs, surface ribbons, the split coat
panel, the hunter skeleton shared by the knight and the duelist, and orthographic previews. Importing this
module builds nothing.

The models are made by phase3b_opus_knight.py, phase3b_opus_duelist.py and phase3b_opus_goblins.py, written
with Claude Opus. Their outputs carry "Opus" in the file names, so they can sit next to other versions of the
same characters. Geometry is written in Unity coordinates, as in phase3a_blockout.py: +X is the facing, +Y is
up and -Z points at the gameplay camera, which is the character's right side.
"""

import math
import os
import random
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import phase3a_blockout as kit  # noqa: E402
from phase3a_blockout import Part, joint, lathe  # noqa: E402

REPO = kit.REPO


# --------------------------------------------------------------------------------------------------------------
# Geometry helpers in joint-local Unity space.

def superellipse(theta, front, back, width, p_front=2.0, p_back=2.0):
    """Point on a closed section at angle theta (0 = +X, 90 degrees = +Z) with separate front and back depths."""
    c, s = math.cos(theta), math.sin(theta)
    p = p_front if c >= 0.0 else p_back
    depth = front if c >= 0.0 else back
    x = math.copysign(abs(c) ** (2.0 / p), c) * depth
    z = math.copysign(abs(s) ** (2.0 / p), s) * width
    return x, z


def interpolate(sections, y):
    """Linear interpolation of section tuples (y, ...) at height y."""
    if y <= sections[0][0]:
        return sections[0]
    for a, b in zip(sections, sections[1:]):
        if y <= b[0]:
            t = (y - a[0]) / max(b[0] - a[0], 1e-9)
            return tuple(av + (bv - av) * t for av, bv in zip(a, b))
    return sections[-1]


def loft(sections, seg=16, cap_bottom=True, cap_top=True):
    """Closed surface through horizontal sections (y, front, back, width, x_offset, p_front, p_back), bottom to
    top. A section with zero width collapses to a point."""
    verts, faces, rings = [], [], []
    for y, front, back, width, xoff, pf, pb in sections:
        if width <= 1e-6:
            rings.append([len(verts)])
            verts.append((xoff, y, 0.0))
            continue
        ring = []
        for i in range(seg):
            x, z = superellipse(2.0 * math.pi * i / seg, front, back, width, pf, pb)
            ring.append(len(verts))
            verts.append((x + xoff, y, z))
        rings.append(ring)
    for a, b in zip(rings, rings[1:]):
        if len(a) == 1:
            faces += [[a[0], b[(i + 1) % seg], b[i]] for i in range(seg)]
        elif len(b) == 1:
            faces += [[a[i], a[(i + 1) % seg], b[0]] for i in range(seg)]
        else:
            faces += [[a[i], a[(i + 1) % seg], b[(i + 1) % seg], b[i]] for i in range(seg)]
    if cap_bottom and len(rings[0]) > 1:
        faces.append(list(reversed(rings[0])))
    if cap_top and len(rings[-1]) > 1:
        faces.append(list(rings[-1]))
    return verts, faces


def tube_loft(points, radii, seg=10):
    """Loft along a polyline in the XY plane with round sections, for bent limbs. points: (x, y) bottom to top."""
    verts, faces = [], []
    pts = [Vector((p[0], p[1], 0.0)) for p in points]
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        n = Vector((-t.y, t.x, 0.0))
        for k in range(seg):
            a = 2.0 * math.pi * k / seg
            verts.append(tuple(p + radii[i] * (math.cos(a) * n + math.sin(a) * Vector((0.0, 0.0, 1.0)))))
    for i in range(len(pts) - 1):
        for k in range(seg):
            a0, a1 = i * seg + k, i * seg + (k + 1) % seg
            faces.append([a0, a1, a1 + seg, a0 + seg])
    faces.append(list(reversed(range(seg))))
    faces.append([(len(pts) - 1) * seg + k for k in range(seg)])
    return verts, faces


def slab_grid(outer, inner):
    """Closed slab between two matching grids of points (rows x columns): outer face, inner face and four edges.
    Returns verts, faces and a tag per face: 'outer', 'inner' or 'edge', plus the row and column of grid faces."""
    rows, cols = len(outer), len(outer[0])
    verts = [p for row in outer for p in row] + [p for row in inner for p in row]
    n = rows * cols

    def o(r, c):
        return r * cols + c

    faces, tags = [], []
    for r in range(rows - 1):
        for c in range(cols - 1):
            faces.append([o(r, c), o(r, c + 1), o(r + 1, c + 1), o(r + 1, c)])
            tags.append(("outer", r, c))
            faces.append([n + o(r, c), n + o(r + 1, c), n + o(r + 1, c + 1), n + o(r, c + 1)])
            tags.append(("inner", r, c))
    for r in range(rows - 1):
        for c in (0, cols - 1):
            faces.append([o(r, c), o(r + 1, c), n + o(r + 1, c), n + o(r, c)])
            tags.append(("edge", r, c))
    for c in range(cols - 1):
        for r in (0, rows - 1):
            faces.append([o(r, c), n + o(r, c), n + o(r, c + 1), o(r, c + 1)])
            tags.append(("edge", r, c))
    return verts, faces, tags


def add_tagged(part, verts, faces, mats, smooth=True):
    """Adds one mesh with per-face materials to a part, sharing its vertices."""
    base = len(part.verts)
    part.verts += [Vector(v) for v in verts]
    for f, m in zip(faces, mats):
        part.faces.append([base + i for i in f])
        part.mats.append(m)
        part.smooth.append(smooth)


def add_painted(part, geo, rule, smooth=True, at=(0.0, 0.0, 0.0)):
    """Adds a mesh whose face materials come from rule(centroid), a function of the face centre."""
    verts, faces = geo
    shifted = [tuple(Vector(v) + Vector(at)) for v in verts]
    mats = [rule(sum((Vector(shifted[i]) for i in f), Vector()) / len(f)) for f in faces]
    add_tagged(part, shifted, faces, mats, smooth)


def surface_point(sections, y, theta, out=0.0):
    """Point on a lofted surface at a height and angle, pushed out along the section normal."""
    sec = interpolate(sections, y)
    _, front, back, width, xoff, pf, pb = sec
    x, z = superellipse(theta, front, back, width, pf, pb)
    if out:
        n = Vector((x / max(front if x >= 0 else back, 1e-4) ** 2, 0.0, z / max(width, 1e-4) ** 2)).normalized()
        return Vector((x + xoff, y, z)) + n * out
    return Vector((x + xoff, y, z))


def surface_patch(sections, y0, y1, a0, a1, rows=3, cols=6, lift=0.004):
    """Thin closed slab on a lofted surface between two heights and two angles, such as a visor slot."""
    outer = [[tuple(surface_point(sections, y0 + (y1 - y0) * r / rows, a0 + (a1 - a0) * c / cols, lift))
              for c in range(cols + 1)] for r in range(rows + 1)]
    inner = [[tuple(surface_point(sections, y0 + (y1 - y0) * r / rows, a0 + (a1 - a0) * c / cols, -lift))
              for c in range(cols + 1)] for r in range(rows + 1)]
    verts, faces, _ = slab_grid(outer, inner)
    return verts, faces


def surface_ribbon(sections, path, width, thick, out=0.004):
    """Strap lying on a lofted surface. path: (y, theta) pairs. The strap's width runs across the path along the
    surface and its thickness along the surface normal."""
    outer, inner = [], []
    pts = [surface_point(sections, y, a, out) for y, a in path]
    for i, (y, a) in enumerate(path):
        p = pts[i]
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        n = (surface_point(sections, y, a, out + 0.01) - p).normalized()
        across = t.cross(n).normalized() * (width / 2.0)
        outer.append([tuple(p + across + n * thick), tuple(p - across + n * thick)])
        inner.append([tuple(p + across), tuple(p - across)])
    verts, faces, _ = slab_grid(outer, inner)
    return verts, faces


def ragged(seed, amount):
    """Deterministic jitter in [-amount, amount] for a column or vertex index."""
    rnd = random.Random(seed)
    return lambda: rnd.uniform(-amount, amount)


def skirt_panel(angles, top, hems, depth, width, thick, xflip=False, flare=None):
    """Curved cloth panel around a vertical axis, as a closed slab. angles: column angles (0 = +X, 90 degrees =
    +Z). top: y of the top edge. hems: bottom y per column, so the hem can be ragged. depth and width: functions of
    t (0 at the top, 1 at the hem) giving the section's X and Z radii. Rows run evenly from top to each hem.
    Returns verts, faces and tags as slab_grid does."""
    rows = 6
    outer, inner = [], []
    for r in range(rows):
        t = r / (rows - 1)
        o_row, i_row = [], []
        for c, a in enumerate(angles):
            y = top + (hems[c] - top) * t
            d, w = depth(t), width(t)
            x = math.cos(a) * d
            z = math.sin(a) * w
            if flare:
                x, z = flare(x, z, t)
            normal = Vector((x / max(d, 1e-4) ** 2, 0.0, z / max(w, 1e-4) ** 2)).normalized()
            p = Vector((x, y, z))
            o_row.append(tuple(p))
            i_row.append(tuple(p - normal * thick))
        outer.append(o_row)
        inner.append(i_row)
    return slab_grid(outer, inner)


# --------------------------------------------------------------------------------------------------------------
# The hunter skeleton, shared by the knight and the duelist so HunterPoser drives both the same way. Heights in
# metres, measured from the knight sheet at 379 px per metre and checked against the duelist sheet.

HIPS_Y = 0.92
THIGH_DROP = 0.04
THIGH_Z = 0.095
THIGH_LEN = 0.40
SHIN_LEN = 0.39
SPINE_UP = 0.07
NECK_UP = 0.45
HEAD_UP = 0.07
SHOULDER_UP = 0.36
SHOULDER_X = -0.03
SHOULDER_Z = 0.23
UPPER_LEN = 0.27
FORE_LEN = 0.24
HELM_UP = 0.10
COAT_DROP = THIGH_DROP
HEADWEAR_Y = HIPS_Y + SPINE_UP + NECK_UP + HEAD_UP + HELM_UP


def coat_panel(side, back, top, hem, width, depth, gap, end_deg, thick, outer_mat, trim_mat, trim_rows):
    """One quarter of a split coat skirt in the coat joint's space. side is +1 (left, +Z) or -1 (right). Front
    panels run from the centre split around past the side and back panels overlap them there. width, depth and
    gap are functions of t (0 at the top, 1 at the hem); gap is half the centre split. The inside and the edges
    use trim_mat, as do the split column and the rows listed in trim_rows (counted from the top)."""
    ys = [top, top - 0.08, top - 0.16, hem + 0.06, hem + 0.025, hem]
    cols = 9
    rows_outer, rows_inner = [], []
    for y in ys:
        t = (top - y) / (top - hem)
        w, d = width(t), depth(t)
        start = math.asin(min(gap(t) / w, 0.9))
        end = math.radians(end_deg)
        trim = start + 0.016 / w
        angles = [start] + [trim + (end - trim) * k / (cols - 2) for k in range(cols - 1)]
        outer, inner = [], []
        for a in angles:
            c, s = math.cos(a), math.sin(a)
            x = (-c if back else c) * d
            z = side * s * w
            normal = Vector((x / d ** 2, 0.0, z / w ** 2)).normalized()
            p = Vector((x, y, z))
            outer.append(tuple(p))
            inner.append(tuple(p - normal * thick))
        rows_outer.append(outer)
        rows_inner.append(inner)
    verts, faces, tags = slab_grid(rows_outer, rows_inner)
    mats = []
    for kind, r, c in tags:
        trimmed = r in trim_rows or c == 0
        mats.append(outer_mat if kind == "outer" and not trimmed else trim_mat)
    return verts, faces, mats


def assemble_hunter(name, build, shoulder_z=SHOULDER_Z):
    """Builds the shared hunter hierarchy. build maps part names to functions that return a Part (or None for an
    empty joint): hips, thigh(side), shin(side), boot(side), coat(back), spine, neck, head, headwear,
    upper(side), fore(side), hand(side) and saber(hand joint). side is +1 for left and -1 for right. shoulder_z
    may narrow the shoulders: the poser measures every limb from the model, but not the shoulder width.
    Returns the root and a dictionary of the joints by name."""
    kit.reset()
    joints = {}

    def add(joint_name, parent, offset, part=None):
        joints[joint_name] = joint(joint_name, parent, offset, part)
        return joints[joint_name]

    root = add(name, None, (0.0, 0.0, 0.0))
    hips = add("Hips", root, (0.0, HIPS_Y, 0.0), build["hips"]())
    for side, z in (("L", THIGH_Z), ("R", -THIGH_Z)):
        sign = 1.0 if side == "L" else -1.0
        thigh = add(f"Thigh.{side}", hips, (0.0, -THIGH_DROP, z), build["thigh"](sign))
        shin = add(f"Shin.{side}", thigh, (0.0, -THIGH_LEN, 0.0), build["shin"](sign))
        add(f"Boot.{side}", shin, (0.0, -SHIN_LEN, 0.0), build["boot"](sign))
    for tail, back in (("CoatTail.Front", False), ("CoatTail.Back", True)):
        add(tail, hips, (0.0, -COAT_DROP, 0.0), build["coat"](back))
    spine = add("Spine", hips, (0.0, SPINE_UP, 0.0), build["spine"]())
    neck = add("Neck", spine, (0.0, NECK_UP, 0.0), build["neck"]())
    head = add("Head", neck, (0.0, HEAD_UP, 0.0), build["head"]())
    add("Headwear", head, (0.0, HELM_UP, 0.0), build["headwear"]())
    for side, z in (("L", shoulder_z), ("R", -shoulder_z)):
        sign = 1.0 if side == "L" else -1.0
        upper = add(f"UpperArm.{side}", spine, (SHOULDER_X, SHOULDER_UP, z), build["upper"](sign))
        fore = add(f"Forearm.{side}", upper, (0.0, -UPPER_LEN, 0.0), build["fore"](sign))
        hand = add(f"Hand.{side}", fore, (0.0, -FORE_LEN, 0.0), build["hand"](sign))
        if side == "R":
            build["saber"](hand)
    return root, joints


# --------------------------------------------------------------------------------------------------------------
# Output

def triangle_count():
    total = 0
    for obj in bpy.data.objects:
        if obj.type == "MESH":
            total += sum(len(p.vertices) - 2 for p in obj.data.polygons)
    return total


def render_previews(folder, prefix, px_per_m, width=1.4, height=2.0):
    """Orthographic right, front and back renders at a reference scale, feet at the bottom centre."""
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "MATERIAL"
    scene.display.shading.show_object_outline = True
    scene.display.shading.show_cavity = True
    scene.render.film_transparent = True
    scene.render.resolution_x = round(width * px_per_m)
    scene.render.resolution_y = round(height * px_per_m)
    scene.render.resolution_percentage = 100
    cam_data = bpy.data.cameras.new("Preview")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = height
    cam_data.sensor_fit = "VERTICAL"
    cam = bpy.data.objects.new("Preview", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam
    os.makedirs(folder, exist_ok=True)
    # Blender axes: Unity X is Blender X, Unity Z (character's left) is Blender Y and up is Blender Z.
    views = {
        "right": ((0.0, -5.0, height / 2), (math.pi / 2, 0.0, 0.0)),
        "front": ((5.0, 0.0, height / 2), (math.pi / 2, 0.0, math.pi / 2)),
        "back": ((-5.0, 0.0, height / 2), (math.pi / 2, 0.0, -math.pi / 2)),
    }
    for view, (location, rotation) in views.items():
        cam.location = location
        cam.rotation_euler = rotation
        scene.render.filepath = os.path.join(folder, f"{prefix}_{view}.png")
        bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam)
    print(f"[phase3b] {prefix} previews in {folder}, {triangle_count()} triangles")


def option(flag):
    """Value after a flag in the arguments that follow `--`, or None."""
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if flag in args and args.index(flag) + 1 < len(args):
        return args[args.index(flag) + 1]
    return None


def export(root, fbx_name, blend_path):
    kit.export([root], fbx_name, os.path.join(REPO, blend_path))
    print(f"[phase3b] {fbx_name}: {triangle_count()} triangles")


