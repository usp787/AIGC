"""Phase 3B hunter: the male knight from the agy-neon-03 turnaround, as an articulated model.

The design follows the local reference sheets in scratch/art-demo/agy-neon-03 (closed helm with a T visor and a
swept vermilion crest, fur collar, steel cuirass, pauldrons and vambraces, a slate-teal split surcoat with
vermilion lining, cuffed riding boots and a curved saber with a brass knuckle bow). Proportions were measured
from the sheets at 379 px per metre, feet on Y = 0. No image pixels are used.

The rig keeps the Phase 3A hunter contract that HunterPoser relies on: the same joint names, identity rest
rotations, arms and legs hanging straight down, +X facing and the right side toward -Z. CoatTail.Front and
CoatTail.Back pivot at the thigh joints and sit outside the legs, so the poser can swing them with the thighs.
Headwear holds the helmet and Crest holds the plume, which the poser sways.

Run from the repository root with the Unity editor closed:
    blender -b --factory-startup --python art/blender/phase3b_knight.py
Writes game/Assets/_Project/Forest/Models/Hunter.fbx and art/characters/hunter/hunter_knight.blend. Then run
Tools > AIGC > Forest > Refresh Model Materials, which also creates any new Knight material.
To render orthographic side, front and back previews at the reference scale instead of exporting:
    blender -b --factory-startup --python art/blender/phase3b_knight.py -- --preview <folder>
"""

import math
import os
import random
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import phase3a_blockout as kit  # noqa: E402
from phase3a_blockout import Part, box, ellipsoid, joint, lathe, limb, rot, strip, tube  # noqa: E402

# Preview colours only. Unity remaps these names to the Forest materials of the same name.
kit.COLOURS.update({
    "KnightSteel": (0.29, 0.31, 0.35), "KnightVisor": (0.03, 0.03, 0.035), "KnightFur": (0.35, 0.26, 0.19),
    "KnightSurcoat": (0.27, 0.35, 0.37), "KnightSleeve": (0.23, 0.22, 0.2), "Vermilion": (0.65, 0.23, 0.18),
})

PREVIEW_PX_PER_M = 379.121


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


# --------------------------------------------------------------------------------------------------------------
# Measured heights (metres, from the reference at 379 px per metre).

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
HEM_Y = 0.60


def build_hips():
    """Pelvis, the fixed top of the surcoat, belt, buckle, hanging strap and the pouch on the right hip.
    Local origin is the hips joint."""
    hips = Part()
    hips.add(ellipsoid((0.12, 0.11, 0.155), 14, 8), "Trousers", at=(0.0, -0.05, 0.0))
    # The surcoat between the belt and the coat tail pivots. The tails tuck under its lower edge, so it must be
    # wider than their tops (coat_panel).
    band = [
        (-0.07, 0.138, 0.158, 0.206, 0.0, 2.2, 2.2),
        (0.0, 0.132, 0.148, 0.198, 0.0, 2.2, 2.2),
        (0.07, 0.122, 0.136, 0.178, 0.0, 2.2, 2.2),
    ]
    hips.add(loft(band, 20), "KnightSurcoat")
    belt = [
        (0.05, 0.134, 0.148, 0.188, 0.0, 2.3, 2.3),
        (0.115, 0.13, 0.144, 0.182, 0.0, 2.3, 2.3),
    ]
    hips.add(loft(belt, 20), "Leather", smooth=False)
    hips.add(box((0.02, 0.055, 0.07)), "Brass", at=(0.138, 0.083, 0.0), smooth=False)
    hips.add(box((0.022, 0.03, 0.04)), "Leather", at=(0.141, 0.083, 0.0), smooth=False)
    # Hanging strap end with a brass tip, on the left of the buckle.
    hips.add(box((0.012, 0.15, 0.036)), "Leather", at=(0.138, -0.005, 0.07), r=rot(x=4.0), smooth=False)
    hips.add(box((0.014, 0.028, 0.038)), "Brass", at=(0.14, -0.085, 0.072), smooth=False)
    # Pouch on the right hip, toward the front: seen in all three views.
    hips.add(box((0.085, 0.12, 0.05)), "Leather", at=(0.06, 0.0, -0.205), smooth=False)
    hips.add(box((0.09, 0.045, 0.056)), "Leather", at=(0.06, 0.045, -0.206), r=rot(z=-4.0), smooth=False)
    hips.add(box((0.016, 0.022, 0.01)), "Brass", at=(0.085, 0.03, -0.236), smooth=False)
    return hips


def coat_panel(side, back):
    """One quarter of the split surcoat skirt, in the coat joint's space. side is +1 (left, +Z) or -1 (right).
    Front panels run from the centre split around to just past the side; back panels overlap them there.
    The inside and the edges are vermilion, and so are the bottom row (the hem band) and the split column."""
    top, hem = 0.04, HEM_Y - (HIPS_Y - COAT_DROP)
    ys = [top, top - 0.08, top - 0.16, hem + 0.06, hem + 0.025, hem]
    cols = 9
    rows_outer, rows_inner = [], []
    for y in ys:
        t = (top - y) / (top - hem)
        width = 0.192 + (0.236 - 0.192) * t ** 0.9 + (0.008 if back else 0.0)
        depth = (0.135 + (0.215 - 0.135) * t) if back else (0.122 + (0.158 - 0.122) * t)
        # The split opens toward the hem: half a gap of 1 cm at the top and 3 cm at the hem.
        gap = 0.01 + 0.02 * t
        start = math.asin(min(gap / width, 0.9))
        # Front panels reach just past the side seam and back panels overlap them there, a little further out.
        end = math.radians(104.0 if not back else 86.0)
        trim = start + 0.016 / width
        angles = [start] + [trim + (end - trim) * k / (cols - 2) for k in range(cols - 1)]
        outer, inner = [], []
        for a in angles:
            c, s = math.cos(a), math.sin(a)
            x = (-c if back else c) * depth
            z = side * s * width
            normal = Vector((x / depth ** 2, 0.0, z / width ** 2)).normalized()
            p = Vector((x, y, z))
            outer.append(tuple(p))
            inner.append(tuple(p - normal * 0.012))
        rows_outer.append(outer)
        rows_inner.append(inner)
    verts, faces, tags = slab_grid(rows_outer, rows_inner)
    rows = len(ys)
    mats = []
    for kind, r, c in tags:
        trim = r == rows - 2 or c == 0
        mats.append("KnightSurcoat" if kind == "outer" and not trim else "Vermilion")
    return verts, faces, mats


def build_spine():
    """Steel cuirass with a front ridge, gorget, chest rondels and the fur collar. Origin is the spine joint."""
    spine = Part()
    # (y, front, back, width, x offset, front power, back power): power below 2 points the front ridge.
    cuirass = [
        (-0.01, 0.118, 0.13, 0.162, 0.0, 2.0, 2.4),
        (0.08, 0.122, 0.132, 0.158, 0.0, 1.8, 2.4),
        (0.2, 0.136, 0.138, 0.172, 0.0, 1.7, 2.4),
        (0.3, 0.132, 0.14, 0.178, 0.0, 1.8, 2.4),
        (0.37, 0.112, 0.128, 0.165, 0.0, 2.0, 2.4),
        (0.42, 0.08, 0.1, 0.12, -0.005, 2.0, 2.2),
        (0.45, 0.062, 0.07, 0.075, -0.01, 2.0, 2.0),
    ]
    spine.add(loft(cuirass, 20), "KnightSteel")
    # Lower edge of the breastplate, a lip over the belt.
    spine.add(loft([(-0.02, 0.124, 0.136, 0.168, 0.0, 2.0, 2.4), (0.015, 0.124, 0.136, 0.168, 0.0, 2.0, 2.4)], 20),
              "KnightSteel", smooth=False)
    # Gorget ring under the helmet.
    spine.add(loft([(0.405, 0.088, 0.09, 0.095, -0.01, 2.0, 2.0), (0.47, 0.07, 0.075, 0.078, -0.01, 2.0, 2.0)], 14),
              "KnightSteel", smooth=False)
    for z in (0.105, -0.105):
        spine.add(ellipsoid((0.016, 0.03, 0.03), 10, 5), "KnightSteel", at=(0.102, 0.365, z), r=rot(y=-30.0 if z > 0 else 30.0))
    add_fur_collar(spine)
    return spine


def fur_tuft(length, radius, seed):
    """Tapered clump along +Y from its root, slightly irregular."""
    rnd = random.Random(seed)
    profile = [(radius * 0.7, 0.0), (radius, length * 0.3), (radius * 0.65, length * 0.68), (0.0, length)]
    return lathe(profile, 6, rfun=lambda j, i, a: 1.0 + 0.25 * (rnd.random() - 0.5) * (j > 0), phase=rnd.random())


def add_fur_collar(part):
    """Fur collar around the back and sides of the neck, open at the front where the gorget shows. Clumps point
    outward and down, with a shorter upper layer for a shaggy top edge and a point hanging down the back."""
    rnd = random.Random(7)
    k = 0
    for deg in range(52, 309, 12):
        a = math.radians(deg)
        backness = max(0.0, -math.cos(a))
        base = Vector((-0.03 + 0.105 * math.cos(a), 0.43 - 0.02 * backness, 0.145 * math.sin(a)))
        length = 0.14 + 0.07 * backness + rnd.uniform(-0.02, 0.02)
        droop = 28.0 + 22.0 * backness + rnd.uniform(-8.0, 8.0)
        part.add(fur_tuft(length, 0.06, k), "KnightFur", at=tuple(base), r=rot(y=-deg) @ rot(z=-90.0 - droop))
        k += 1
        if deg % 24 == 4:
            up = Vector((0.0, 0.035, 0.0))
            part.add(fur_tuft(0.08 + rnd.uniform(0.0, 0.02), 0.035, k + 100), "KnightFur", at=tuple(base + up),
                     r=rot(y=-deg - 6.0) @ rot(z=-90.0 + 35.0))
    for j, (y, length) in enumerate(((0.4, 0.23), (0.39, 0.18), (0.39, 0.18))):
        z = (0.0, 0.05, -0.05)[j]
        part.add(fur_tuft(length, 0.055, 200 + j), "KnightFur", at=(-0.13, y, z), r=rot(y=180.0) @ rot(z=-90.0 - 62.0))


def helmet_sections():
    """Closed helm, measured from the side and front views: a domed crown, a face plate that juts forward to a
    vertical ridge and a slightly flared rim. Relative to the Headwear joint at the helmet centre."""
    base = HIPS_Y + SPINE_UP + NECK_UP + HEAD_UP + HELM_UP
    raw = [
        (1.485, 0.072, 0.118, 0.102, 0.0, 1.8, 2.2),
        (1.5, 0.078, 0.108, 0.095, 0.0, 1.6, 2.2),
        (1.54, 0.094, 0.106, 0.094, 0.0, 1.45, 2.2),
        (1.58, 0.112, 0.114, 0.1, 0.0, 1.45, 2.2),
        (1.62, 0.108, 0.12, 0.101, 0.0, 1.7, 2.2),
        (1.66, 0.088, 0.116, 0.097, 0.0, 2.0, 2.2),
        (1.69, 0.066, 0.1, 0.085, -0.005, 2.0, 2.1),
        (1.715, 0.04, 0.07, 0.058, -0.01, 2.0, 2.0),
        (1.73, 0.0, 0.0, 0.0, -0.012, 2.0, 2.0),
    ]
    return [(r[0] - base,) + r[1:] for r in raw]


def helmet_point(sections, y, theta, out=0.0):
    sec = interpolate(sections, y)
    _, front, back, width, xoff, pf, pb = sec
    x, z = superellipse(theta, front, back, width, pf, pb)
    if out:
        n = Vector((x / max(front if x >= 0 else back, 1e-4) ** 2, 0.0, z / max(width, 1e-4) ** 2)).normalized()
        return Vector((x + xoff, y, z)) + n * out
    return Vector((x + xoff, y, z))


def visor_patch(sections, y0, y1, a0, a1, rows=3, cols=6):
    """Dark inset slot on the helmet surface between two heights and two angles, as a thin closed slab."""
    outer = [[tuple(helmet_point(sections, y0 + (y1 - y0) * r / rows, a0 + (a1 - a0) * c / cols, 0.004))
              for c in range(cols + 1)] for r in range(rows + 1)]
    inner = [[tuple(helmet_point(sections, y0 + (y1 - y0) * r / rows, a0 + (a1 - a0) * c / cols, -0.004))
              for c in range(cols + 1)] for r in range(rows + 1)]
    verts, faces, _ = slab_grid(outer, inner)
    return verts, faces


def build_helmet():
    sections = helmet_sections()
    base = HIPS_Y + SPINE_UP + NECK_UP + HEAD_UP + HELM_UP
    helm = Part()
    helm.add(loft(sections, 24, cap_bottom=False), "KnightSteel")
    # Dark underside so the open rim never shows the sky through the head.
    helm.add(lathe([(0.0, 1.492 - base), (0.09, 1.488 - base)], 16, 0.95, 1.05), "KnightVisor")
    # T visor: an eye slit across the face and a breathing slot down the ridge.
    eye = math.radians(58.0)
    helm.add(visor_patch(sections, 1.604 - base, 1.632 - base, -eye, eye, 2, 10), "KnightVisor", smooth=False)
    slot = math.radians(18.0)
    helm.add(visor_patch(sections, 1.496 - base, 1.604 - base, -slot, slot, 4, 2), "KnightVisor", smooth=False)
    # Rim band and the visor pivots.
    rim = [(1.485 - base, 0.076, 0.122, 0.106, 0.0, 1.8, 2.2), (1.502 - base, 0.08, 0.112, 0.099, 0.0, 1.6, 2.2)]
    helm.add(loft(rim, 24), "KnightSteel", smooth=False)
    for z in (0.1, -0.1):
        helm.add(ellipsoid((0.016, 0.016, 0.01), 8, 4), "KnightSteel", at=(0.01, 1.598 - base, z * 1.02))
    return helm


def build_crest():
    """Vermilion plume swept back from the crown, a flat fin seen from the side. Origin at the crown front."""
    crest = Part()
    # Rises steeply from the crown, arches back and falls behind the helmet to about 1.56 m.
    path = [(0.0, 0.0), (-0.012, 0.05), (-0.045, 0.078), (-0.095, 0.075), (-0.14, 0.045), (-0.175, -0.005),
            (-0.198, -0.07), (-0.205, -0.13), (-0.198, -0.16)]
    widths = [0.05, 0.075, 0.085, 0.085, 0.078, 0.066, 0.05, 0.03, 0.008]
    crest.add(strip(path, widths, 0.034), "Vermilion", smooth=False)
    # Loose strands trailing off the back edge break up the outline without spikes.
    for k, (t, length, a) in enumerate(((2.5, 0.04, 150.0), (3.6, 0.05, 170.0), (4.6, 0.05, 195.0), (5.6, 0.05, 215.0),
                                       (6.6, 0.045, 235.0))):
        i = int(t)
        f = t - i
        x = path[i][0] + (path[i + 1][0] - path[i][0]) * f
        y = path[i][1] + (path[i + 1][1] - path[i][1]) * f
        w = (widths[i] + (widths[i + 1] - widths[i]) * f) * 0.4
        d = Vector((math.cos(math.radians(a)), math.sin(math.radians(a))))
        crest.add(strip([(x, y + w * 0.3), (x + d.x * length, y + w * 0.3 + d.y * length)], [0.028, 0.004], 0.022),
                  "Vermilion", smooth=False)
    return crest


def build_upper_arm(side):
    upper = Part().add(limb(UPPER_LEN, 0.058, 0.05, 12), "KnightSleeve")
    out = side * 0.012
    # Pauldron: a low domed cap over the shoulder and three lames stepping down the arm, each flaring at its
    # lower edge. It sits a little behind the arm, as in the side view.
    upper.add(ellipsoid((0.098, 0.06, 0.085), 16, 8), "KnightSteel", at=(-0.035, 0.0, out))
    for k, (y, rx, rz) in enumerate(((-0.025, 0.098, 0.088), (-0.07, 0.09, 0.08), (-0.112, 0.08, 0.072))):
        lame = [(y - 0.05, rx * 1.04, rx * 1.04, rz * 1.04, 0.0, 2.0, 2.0), (y, rx * 0.86, rx * 0.86, rz * 0.86, 0.0, 2.0, 2.0)]
        upper.add(loft(lame, 16), "KnightSteel", at=(-0.035 + 0.006 * k, 0.0, out), smooth=False)
    # Leather strap holding the pauldron.
    upper.add(loft([(-0.175, 0.064, 0.064, 0.064, 0.0, 2.0, 2.0), (-0.15, 0.066, 0.066, 0.066, 0.0, 2.0, 2.0)], 12),
              "Leather", smooth=False)
    return upper


def build_forearm(side):
    fore = Part().add(limb(FORE_LEN, 0.05, 0.042, 12), "KnightSleeve")
    # Vambrace flaring into an elbow cop.
    vambrace = [
        (-0.215, 0.047, 0.05, 0.048, 0.0, 2.0, 2.0),
        (-0.12, 0.054, 0.058, 0.055, 0.0, 2.0, 2.0),
        (-0.04, 0.062, 0.07, 0.064, -0.005, 2.0, 2.0),
        (0.0, 0.06, 0.075, 0.066, -0.01, 2.0, 2.0),
    ]
    fore.add(loft(vambrace, 14), "KnightSteel")
    fore.add(ellipsoid((0.05, 0.055, 0.05), 10, 6), "KnightSteel", at=(-0.035, 0.005, side * 0.012))
    return fore


def build_hand(grip):
    hand = Part()
    hand.add(lathe([(0.05, 0.005), (0.056, -0.03), (0.047, -0.045)], 12), "Leather", smooth=False)
    if grip:
        # Fist around the saber grip, which runs along +X through the palm.
        hand.add(ellipsoid((0.05, 0.055, 0.045), 12, 7), "Leather", at=(0.008, -0.055, 0.0))
        hand.add(ellipsoid((0.02, 0.035, 0.02), 8, 5), "Leather", at=(0.045, -0.04, -0.03), r=rot(z=-35.0))
    else:
        hand.add(ellipsoid((0.042, 0.075, 0.036), 12, 7), "Leather", at=(0.008, -0.07, 0.0))
        hand.add(ellipsoid((0.018, 0.035, 0.018), 8, 5), "Leather", at=(0.045, -0.05, 0.025), r=rot(z=-30.0))
    return hand


def build_saber(hand):
    """Curved saber with a brass knuckle bow, pommel and quillon. Blade along +X with the edge facing -Y, so it
    points forward when the arm hangs. The tip curves up toward the back edge. Reach matches Phase 3A."""
    saber = Part()
    saber.add(tube([(-0.065, 0.0, 0.0), (0.0, 0.0, 0.0), (0.055, 0.0, 0.0)], [0.016, 0.019, 0.017], 8), "Leather")
    saber.add(ellipsoid((0.022, 0.02, 0.02), 8, 5), "Brass", at=(-0.08, 0.0, 0.0))
    saber.add(box((0.016, 0.08, 0.036)), "Brass", at=(0.066, -0.006, 0.0), smooth=False)
    saber.add(tube([(0.066, 0.034, 0.0), (0.05, 0.05, 0.0), (0.035, 0.048, 0.0)], 0.007, 6), "Brass")
    saber.add(tube([(0.064, -0.045, 0.0), (0.04, -0.08, 0.0), (-0.01, -0.092, 0.0), (-0.055, -0.075, 0.0),
                    (-0.08, -0.03, 0.0), (-0.082, -0.012, 0.0)], [0.009, 0.008, 0.008, 0.008, 0.007, 0.007], 6), "Brass")
    n = 14
    length = 0.80
    path = [(0.074 + length * t, 0.09 * t * t) for t in (k / n for k in range(n + 1))]
    widths = [0.04 - 0.012 * (k / n) if k < n - 1 else (0.022 if k == n - 1 else 0.002) for k in range(n + 1)]
    saber.add(strip(path, widths, 0.008), "Steel", smooth=False)
    j_saber = joint("Saber", hand, (0.0, -0.055, 0.0), saber)
    joint("Saber.Tip", j_saber, (0.074 + length, 0.09, 0.0))


def build_thigh():
    thigh = Part().add(limb(THIGH_LEN, 0.088, 0.066, 12, sx=1.08), "Trousers")
    return thigh


def build_shin():
    shin = Part().add(limb(SHIN_LEN, 0.064, 0.05, 12), "Trousers")
    # Knee guard over the front of the knee.
    shin.add(ellipsoid((0.05, 0.068, 0.07), 12, 7), "KnightSteel", at=(0.042, 0.012, 0.0))
    shin.add(ellipsoid((0.02, 0.045, 0.05), 8, 5), "KnightSteel", at=(0.075, 0.012, 0.0))
    # Tall boot shaft with a folded cuff, ending at the ankle where the Boot joint takes over.
    shaft = [
        (-SHIN_LEN - 0.01, 0.062, 0.066, 0.06, 0.0, 2.0, 2.0),
        (-0.26, 0.066, 0.07, 0.064, 0.0, 2.0, 2.0),
        (-0.15, 0.07, 0.074, 0.068, 0.0, 2.0, 2.0),
    ]
    shin.add(loft(shaft, 14), "Boot")
    cuff = [(-0.16, 0.078, 0.084, 0.078, 0.0, 2.0, 2.0), (-0.06, 0.092, 0.098, 0.092, 0.0, 2.0, 2.0)]
    shin.add(loft(cuff, 14), "Leather", smooth=False)
    return shin


def build_boot(side):
    boot = Part()
    # Heel 8 cm behind the ankle and toe 18 cm ahead of it, as in the side view.
    foot = [
        (-0.075, 0.13, 0.125, 0.058, 0.05, 2.4, 2.6),
        (-0.05, 0.135, 0.13, 0.06, 0.05, 2.2, 2.6),
        (-0.025, 0.1, 0.1, 0.058, 0.03, 2.0, 2.4),
        (0.0, 0.07, 0.072, 0.06, 0.0, 2.0, 2.0),
        (0.03, 0.064, 0.066, 0.06, 0.0, 2.0, 2.0),
    ]
    boot.add(loft(foot, 14), "Boot")
    # Sole and heel.
    boot.add(loft([(-0.09, 0.136, 0.13, 0.062, 0.05, 2.6, 3.0), (-0.072, 0.138, 0.132, 0.062, 0.05, 2.6, 3.0)], 14),
             "Leather", smooth=False)
    # Ankle strap with a brass buckle on the outside.
    boot.add(loft([(-0.005, 0.072, 0.072, 0.066, 0.0, 2.0, 2.0), (0.022, 0.07, 0.07, 0.064, 0.0, 2.0, 2.0)], 14),
             "Leather", smooth=False)
    boot.add(box((0.026, 0.026, 0.008)), "Brass", at=(0.0, 0.008, side * 0.068), smooth=False)
    return boot


def build_knight():
    kit.reset()
    root = joint("Hunter", None, (0.0, 0.0, 0.0))
    j_hips = joint("Hips", root, (0.0, HIPS_Y, 0.0), build_hips())

    for side, z in (("L", THIGH_Z), ("R", -THIGH_Z)):
        j_thigh = joint(f"Thigh.{side}", j_hips, (0.0, -THIGH_DROP, z), build_thigh())
        j_shin = joint(f"Shin.{side}", j_thigh, (0.0, -THIGH_LEN, 0.0), build_shin())
        joint(f"Boot.{side}", j_shin, (0.0, -SHIN_LEN, 0.0), build_boot(1.0 if side == "L" else -1.0))

    for name, back in (("CoatTail.Front", False), ("CoatTail.Back", True)):
        tail = Part()
        for side in (1.0, -1.0):
            verts, faces, mats = coat_panel(side, back)
            add_tagged(tail, verts, faces, mats, smooth=True)
        joint(name, j_hips, (0.0, -COAT_DROP, 0.0), tail)

    j_spine = joint("Spine", j_hips, (0.0, SPINE_UP, 0.0), build_spine())
    neck = Part().add(lathe([(0.055, -0.02), (0.052, 0.1)], 10), "KnightSleeve")
    j_neck = joint("Neck", j_spine, (0.0, NECK_UP, 0.0), neck)
    j_head = joint("Head", j_neck, (0.0, HEAD_UP, 0.0))
    j_helm = joint("Headwear", j_head, (0.0, HELM_UP, 0.0), build_helmet())
    joint("Crest", j_helm, (0.02, 0.105, 0.0), build_crest())

    for side, z in (("L", SHOULDER_Z), ("R", -SHOULDER_Z)):
        sign = 1.0 if side == "L" else -1.0
        j_upper = joint(f"UpperArm.{side}", j_spine, (SHOULDER_X, SHOULDER_UP, z), build_upper_arm(sign))
        j_fore = joint(f"Forearm.{side}", j_upper, (0.0, -UPPER_LEN, 0.0), build_forearm(sign))
        j_hand = joint(f"Hand.{side}", j_fore, (0.0, -FORE_LEN, 0.0), build_hand(side == "R"))
        if side == "R":
            build_saber(j_hand)
    return root


# --------------------------------------------------------------------------------------------------------------
# Previews

def triangle_count():
    total = 0
    for obj in bpy.data.objects:
        if obj.type == "MESH":
            total += sum(len(p.vertices) - 2 for p in obj.data.polygons)
    return total


def render_previews(folder):
    """Orthographic renders at the reference scale: 1.4 m wide, 2.0 m tall, feet at the bottom centre."""
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "MATERIAL"
    scene.display.shading.show_object_outline = True
    scene.display.shading.show_cavity = True
    scene.render.film_transparent = True
    width, height = 1.4, 2.0
    scene.render.resolution_x = round(width * PREVIEW_PX_PER_M)
    scene.render.resolution_y = round(height * PREVIEW_PX_PER_M)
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
    for name, (location, rotation) in views.items():
        cam.location = location
        cam.rotation_euler = rotation
        scene.render.filepath = os.path.join(folder, f"knight_{name}.png")
        bpy.ops.render.render(write_still=True)
    print(f"[phase3b] previews in {folder}, {triangle_count()} triangles")


def preview_folder():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if "--preview" in args and args.index("--preview") + 1 < len(args):
        return args[args.index("--preview") + 1]
    return None


def main():
    root = build_knight()
    folder = preview_folder()
    if folder:
        render_previews(folder)
        return
    blend = os.path.join(kit.REPO, "art", "characters", "hunter", "hunter_knight.blend")
    kit.export([root], "Hunter.fbx", blend)
    print(f"[phase3b] knight has {triangle_count()} triangles")


if __name__ == "__main__":
    main()
