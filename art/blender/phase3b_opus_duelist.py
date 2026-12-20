"""Phase 3B hunter, Opus version: the female duelist from the agy-neon-03 turnaround, as an articulated model.

The design follows the local reference sheets in scratch/art-demo/agy-neon-03 (a black cavalier hat with a brown
band and an ash-grey feather on the left, a low ponytail, a red neckcloth, a cream split coat with a stand
collar and tan lining, a chestnut capelet and folded cuffs, a baldric routed under the capelet, brown gloves,
dark trousers and tall cuffed boots). Proportions were measured from the sheets at 357 px per metre, feet on
Y = 0. No image pixels are used.

The duelist uses the knight's skeleton (phase3b_opus_common.assemble_hunter): the same joint names, heights,
limb lengths and rest rotations, with slightly narrower shoulders, so HunterPoser drives her like the knight. Her
optional joints are Feather on the hat and Ponytail on the head, which the poser sways. The capelet is split like
the knight's pauldrons: a yoke on the spine and a cap on each upper arm, so raised arms carry their part of it.

Run from the repository root with the Unity editor closed:
    blender -b --factory-startup --python art/blender/phase3b_opus_duelist.py
Writes game/Assets/_Project/Forest/Models/DuelistOpus.fbx and art/characters/hunter/duelist_opus.blend. Then run
Tools > AIGC > Forest > Refresh Model Materials, which also creates any new Duelist material.
To render orthographic side, front and back previews at the reference scale instead of exporting:
    blender -b --factory-startup --python art/blender/phase3b_opus_duelist.py -- --preview <folder>
"""

import math
import os
import sys

from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import phase3a_blockout as kit  # noqa: E402
import phase3b_opus_common as common  # noqa: E402
import phase3b_opus_knight as knight  # noqa: E402
from phase3a_blockout import Part, box, ellipsoid, joint, lathe, limb, rot, slab, strip  # noqa: E402
from phase3b_opus_common import (COAT_DROP, FORE_LEN, HIPS_Y, SHIN_LEN, THIGH_LEN, UPPER_LEN, add_painted,  # noqa: E402
                                 add_tagged, coat_panel, loft, slab_grid, superellipse, surface_ribbon)

# Preview colours only. Unity remaps these names to the Forest materials of the same name.
kit.COLOURS.update({
    "DuelistCoat": (0.85, 0.79, 0.65), "DuelistLining": (0.56, 0.39, 0.26), "DuelistCapelet": (0.4, 0.27, 0.19),
    "DuelistHat": (0.18, 0.19, 0.2), "DuelistFeather": (0.75, 0.72, 0.68), "DuelistSkin": (0.78, 0.61, 0.48),
    "DuelistHair": (0.29, 0.2, 0.15),
})

PREVIEW_PX_PER_M = 356.667
FRONT_HEM_Y = 0.60
BACK_HEM_Y = 0.53
# Narrower than the knight's 0.23, which the sheet's capelet would not cover.
SHOULDER_Z = 0.205

# Coat torso sections in the spine joint's space: (y, front, back, width, x offset, front power, back power).
TORSO = [
    (-0.02, 0.118, 0.128, 0.142, 0.0, 2.0, 2.2),
    (0.06, 0.112, 0.122, 0.13, 0.0, 2.0, 2.2),
    (0.16, 0.122, 0.12, 0.14, 0.0, 2.0, 2.2),
    (0.26, 0.13, 0.12, 0.148, 0.0, 2.0, 2.2),
    (0.33, 0.116, 0.118, 0.148, 0.0, 2.0, 2.2),
    (0.39, 0.088, 0.1, 0.128, -0.005, 2.0, 2.2),
    (0.44, 0.062, 0.07, 0.075, -0.01, 2.0, 2.0),
]


def build_hips():
    """Pelvis, the fixed top of the coat, belt and buckle. The coat is open below the belt, so the front of the
    band shows the tan lining. Local origin is the hips joint."""
    hips = Part()
    hips.add(ellipsoid((0.115, 0.1, 0.15), 14, 8), "Trousers", at=(0.0, -0.05, 0.0))
    # Wider than the coat tails' tops, which tuck under its lower edge.
    band = [
        (-0.07, 0.138, 0.158, 0.206, 0.0, 2.2, 2.2),
        (0.0, 0.132, 0.148, 0.198, 0.0, 2.2, 2.2),
        (0.07, 0.12, 0.134, 0.172, 0.0, 2.2, 2.2),
        (0.125, 0.112, 0.124, 0.152, 0.0, 2.2, 2.2),
    ]
    add_painted(hips, loft(band, 24), lambda c: "DuelistLining" if c.x > 0.09 and abs(c.z) < 0.05 else "DuelistCoat")
    belt = [(0.105, 0.124, 0.136, 0.166, 0.0, 2.3, 2.3), (0.155, 0.118, 0.13, 0.156, 0.0, 2.3, 2.3)]
    hips.add(loft(belt, 24), "Leather", smooth=False)
    hips.add(box((0.02, 0.058, 0.072)), "Brass", at=(0.128, 0.13, 0.0), smooth=False)
    hips.add(box((0.022, 0.034, 0.044)), "Leather", at=(0.131, 0.13, 0.0), smooth=False)
    return hips


def build_coat(back):
    """Front or back pair of coat quarters, cream outside and tan inside with a tan line above the hem. The front
    is open down the middle; the back has a vent that opens toward its longer, flared hem. The front tail also
    carries the tan apron that hangs below the belt, so the leading thigh pushes both together."""
    tail = Part()
    hem = (BACK_HEM_Y if back else FRONT_HEM_Y) - (HIPS_Y - COAT_DROP)
    for side in (1.0, -1.0):
        verts, faces, mats = coat_panel(
            side, back, top=0.04, hem=hem,
            width=lambda t: 0.192 + 0.055 * t ** 0.9 + (0.008 if back else 0.0),
            depth=lambda t: (0.135 + 0.1 * t) if back else (0.122 + 0.04 * t),
            gap=lambda t: (0.006 + 0.03 * t * t) if back else (0.035 + 0.025 * t),
            end_deg=86.0 if back else 104.0, thick=0.012, outer_mat="DuelistCoat", trim_mat="DuelistLining",
            trim_rows={3})
        add_tagged(tail, verts, faces, mats, smooth=True)
    if not back:
        tail.add(box((0.01, 0.24, 0.09)), "DuelistLining", at=(0.118, 0.04, 0.0), smooth=False)
    return tail


def collar():
    """Stand collar around the neck, open at the front, flaring outward with points at the front corners."""
    rows = [(0.4, 0.082, 0.086, 0.088), (0.46, 0.09, 0.092, 0.096), (0.52, 0.102, 0.1, 0.108)]
    angles = [math.radians(a) for a in range(32, 329, 12)]
    outer, inner = [], []
    for k, (y, front, back, width) in enumerate(rows):
        o_row, i_row = [], []
        for a in angles:
            x, z = superellipse(a, front, back, width)
            # The front corners rise into points, as in the front view.
            lift = 0.03 * max(0.0, math.cos(a)) ** 3 * (k / (len(rows) - 1))
            n = Vector((x, 0.0, z)).normalized()
            p = Vector((x - 0.008, y + lift, z))
            o_row.append(tuple(p))
            i_row.append(tuple(p - n * 0.012))
        outer.append(o_row)
        inner.append(i_row)
    verts, faces, tags = slab_grid(outer, inner)
    return verts, faces, ["DuelistLining" if kind == "inner" else "DuelistCoat" for kind, _, _ in tags]


def capelet_yoke():
    """The body of the chestnut capelet over the chest, back and the tops of the shoulders, open at the front.
    It stays inside the arms; the caps on the upper arms carry the rest."""
    rows = [(0.448, 0.076, 0.082, 0.086), (0.41, 0.102, 0.108, 0.125), (0.37, 0.124, 0.13, 0.155),
            (0.32, 0.14, 0.15, 0.17), (0.265, 0.15, 0.164, 0.175)]
    angles = [math.radians(a) for a in range(22, 339, 12)]
    outer, inner = [], []
    for y, front, back, width in rows:
        o_row, i_row = [], []
        for a in angles:
            x, z = superellipse(a, front, back, width)
            n = Vector((x / front ** 2 if x >= 0 else x / back ** 2, 0.0, z / width ** 2)).normalized()
            p = Vector((x, y, z))
            o_row.append(tuple(p))
            i_row.append(tuple(p - n * 0.014))
        outer.append(o_row)
        inner.append(i_row)
    verts, faces, _ = slab_grid(outer, inner)
    return verts, faces


def build_spine():
    """Coat torso, collar, red neckcloth knot, baldric and the capelet yoke. Origin is the spine joint."""
    spine = Part()
    spine.add(loft(TORSO, 20), "DuelistCoat")
    verts, faces, mats = collar()
    add_tagged(spine, verts, faces, mats)
    # Baldric from the right shoulder to the left hip, front and back, routed under the capelet.
    steps = 9
    front = [(0.4 - 0.32 * k / steps, math.radians(-40.0 + 85.0 * k / steps)) for k in range(steps + 1)]
    back = [(0.4 - 0.32 * k / steps, math.radians(220.0 - 85.0 * k / steps)) for k in range(steps + 1)]
    for path in (front, back):
        spine.add(surface_ribbon(TORSO, path, 0.04, 0.008), "Leather", smooth=False)
    spine.add(capelet_yoke(), "DuelistCapelet")
    return spine


def build_neck():
    """Neck with the red neckcloth wrapped round it and its point hanging over the top of the chest."""
    neck = Part().add(lathe([(0.046, -0.04), (0.044, 0.09)], 10), "DuelistSkin")
    neck.add(lathe([(0.06, -0.045), (0.062, 0.0), (0.056, 0.035)], 14), "Vermilion")
    corners = [(0.05, 0.005, -0.058), (0.05, 0.005, 0.058), (0.094, -0.075, 0.008), (0.094, -0.075, -0.008)]
    neck.add(slab(corners, (1.0, 0.45, 0.0), 0.012), "Vermilion", smooth=False)
    return neck


def build_head():
    """Quiet face, hair cap and brows. The ponytail is a separate joint."""
    head = Part()
    head.add(ellipsoid((0.092, 0.105, 0.078), 16, 10), "DuelistSkin", at=(0.012, 0.06, 0.0))
    head.add(ellipsoid((0.066, 0.05, 0.056), 12, 7), "DuelistSkin", at=(0.035, 0.016, 0.0))
    head.add(lathe([(0.016, 0.0), (0.0, 0.03)], 8), "DuelistSkin", at=(0.098, 0.055, 0.0), r=rot(z=-100.0))
    for z in (0.03, -0.03):
        head.add(ellipsoid((0.008, 0.007, 0.012), 8, 4), "DuelistHair", at=(0.095, 0.082, z))
        head.add(box((0.01, 0.008, 0.032)), "DuelistHair", at=(0.097, 0.1, z * 1.1), r=rot(x=-8.0 if z > 0 else 8.0),
                 smooth=False)
    # Hair behind the face: covers the temples, the top and the nape.
    head.add(ellipsoid((0.094, 0.1, 0.086), 16, 10), "DuelistHair", at=(-0.012, 0.08, 0.0))
    return head


def build_ponytail():
    """Low ponytail hanging down and back from a leather tie. Origin at the tie on the back of the head."""
    tail = Part()
    tail.add(lathe([(0.024, -0.012), (0.026, 0.012)], 10), "Leather", at=(-0.004, -0.008, 0.0), r=rot(z=-25.0))
    hair = lathe([(0.0, 0.0), (0.024, -0.02), (0.032, -0.05), (0.026, -0.1), (0.012, -0.135), (0.0, -0.15)], 10)
    tail.add(hair, "DuelistHair", at=(-0.01, 0.0, 0.0), r=rot(z=-25.0))
    return tail


def brim():
    """Cavalier brim: an oval ring that dips slightly at the front and back and curls up at the sides."""
    thick, rings, seg = 0.01, 5, 32
    verts = []

    def height(t, a):
        return 0.008 + t * t * (0.045 * math.sin(a) ** 2 - 0.018 * math.cos(a) ** 2)

    for top in (True, False):
        for i in range(rings):
            t = i / (rings - 1)
            f = 0.42 + 0.58 * t
            for j in range(seg):
                a = 2.0 * math.pi * j / seg
                x, z = superellipse(a, 0.235, 0.215, 0.2)
                verts.append((x * f, height(t, a) + (thick / 2 if top else -thick / 2), z * f))
    n = rings * seg

    def v(top, i, j):
        return (0 if top else n) + i * seg + j % seg

    faces = []
    for i in range(rings - 1):
        for j in range(seg):
            faces.append([v(True, i, j), v(True, i, j + 1), v(True, i + 1, j + 1), v(True, i + 1, j)])
            faces.append([v(False, i, j), v(False, i + 1, j), v(False, i + 1, j + 1), v(False, i, j + 1)])
    for i in (0, rings - 1):
        for j in range(seg):
            faces.append([v(True, i, j), v(False, i, j), v(False, i, j + 1), v(True, i, j + 1)])
    return verts, faces


def build_hat():
    """Black felt hat with a brown band. Origin is the Headwear joint at the base of the crown."""
    hat = Part()
    crown = [
        (0.005, 0.104, 0.104, 0.097, 0.0, 2.2, 2.2),
        (0.06, 0.1, 0.1, 0.093, 0.0, 2.2, 2.2),
        (0.115, 0.092, 0.094, 0.086, 0.0, 2.3, 2.3),
        (0.145, 0.078, 0.08, 0.072, 0.0, 2.4, 2.4),
        (0.155, 0.05, 0.052, 0.046, 0.0, 2.4, 2.4),
        (0.157, 0.0, 0.0, 0.0, 0.0, 2.0, 2.0),
    ]
    hat.add(loft(crown, 24), "DuelistHat")
    hat.add(loft([(0.012, 0.107, 0.107, 0.1, 0.0, 2.2, 2.2), (0.042, 0.105, 0.105, 0.098, 0.0, 2.2, 2.2)], 24), "Leather",
            smooth=False)
    hat.add(brim(), "DuelistHat")
    return hat


def build_feather():
    """Ash-grey feather tucked into the band on the left, rising up and back. Origin at the quill."""
    feather = Part()
    path = [(0.0, 0.0), (-0.02, 0.045), (-0.05, 0.09), (-0.09, 0.13), (-0.13, 0.16), (-0.16, 0.175)]
    feather.add(strip(path, [0.008, 0.03, 0.042, 0.038, 0.026, 0.006], 0.006), "DuelistFeather", r=rot(y=15.0), smooth=False)
    return feather


def build_upper_arm(side):
    upper = Part().add(limb(UPPER_LEN, 0.052, 0.046, 12), "DuelistCoat")
    # Shoulder cap of the capelet. It overlaps the yoke at rest and swings with the arm.
    cap = [(0.0, -0.105), (0.084, -0.105), (0.088, -0.06), (0.082, -0.02), (0.062, 0.018), (0.032, 0.036),
           (0.0, 0.04)]
    upper.add(lathe(cap, 16, 1.0, 0.62), "DuelistCapelet", at=(-0.01, 0.0, side * 0.008))
    return upper


def build_forearm(side):
    fore = Part().add(limb(FORE_LEN, 0.046, 0.04, 12), "DuelistCoat")
    # Folded chestnut cuff from the wrist to a little below the elbow.
    cuff = [(-0.245, 0.058, 0.06, 0.058, 0.0, 2.0, 2.0), (-0.16, 0.064, 0.066, 0.064, 0.0, 2.0, 2.0),
            (-0.11, 0.07, 0.072, 0.07, 0.0, 2.0, 2.0)]
    fore.add(loft(cuff, 14), "DuelistCapelet", smooth=False)
    return fore


def build_thigh(side):
    return Part().add(limb(THIGH_LEN, 0.082, 0.062, 12, sx=1.06), "Trousers")


def build_shin(side):
    shin = Part().add(limb(SHIN_LEN, 0.058, 0.046, 12), "Trousers")
    shaft = [
        (-SHIN_LEN - 0.01, 0.06, 0.064, 0.058, 0.0, 2.0, 2.0),
        (-0.26, 0.064, 0.068, 0.062, 0.0, 2.0, 2.0),
        (-0.14, 0.068, 0.072, 0.066, 0.0, 2.0, 2.0),
    ]
    shin.add(loft(shaft, 14), "Boot")
    # Wide folded cuff at the top of the boot, below the knee.
    cuff = [(-0.15, 0.078, 0.084, 0.078, 0.0, 2.0, 2.0), (-0.03, 0.088, 0.094, 0.088, 0.0, 2.0, 2.0)]
    shin.add(loft(cuff, 14), "Leather", smooth=False)
    return shin


def build_duelist():
    root, joints = common.assemble_hunter("DuelistOpus", {
        "hips": build_hips, "thigh": build_thigh, "shin": build_shin, "boot": knight.build_boot, "coat": build_coat,
        "spine": build_spine, "neck": build_neck, "head": build_head, "headwear": build_hat,
        "upper": build_upper_arm, "fore": build_forearm, "hand": knight.build_hand, "saber": knight.build_saber,
    }, shoulder_z=SHOULDER_Z)
    joint("Ponytail", joints["Head"], (-0.09, 0.03, 0.0), build_ponytail())
    joint("Feather", joints["Headwear"], (-0.04, 0.035, 0.095), build_feather())
    return root


def main():
    root = build_duelist()
    folder = common.option("--preview")
    if folder:
        common.render_previews(folder, "duelist", PREVIEW_PX_PER_M)
        return
    common.export(root, "DuelistOpus.fbx", os.path.join("art", "characters", "hunter", "duelist_opus.blend"))


if __name__ == "__main__":
    main()
