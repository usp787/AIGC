"""Phase 3B hunter, Opus version: the male knight from the agy-neon-03 turnaround, as an articulated model.

The design follows the local reference sheets in scratch/art-demo/agy-neon-03 (closed helm with a T visor and a
swept vermilion crest, fur collar, steel cuirass, pauldrons and vambraces, a slate-teal split surcoat with
vermilion lining, cuffed riding boots and a curved saber with a brass knuckle bow). Proportions were measured
from the sheets at 379 px per metre, feet on Y = 0. No image pixels are used.

The rig keeps the hunter contract that HunterPoser relies on (phase3b_opus_common.assemble_hunter): the same joint
names, identity rest rotations, arms and legs hanging straight down, +X facing and the right side toward -Z.
CoatTail.Front and CoatTail.Back pivot at the thigh joints and sit outside the legs, so the poser can swing them
with the thighs. Headwear holds the helmet and Crest holds the plume, which the poser sways.

Run from the repository root with the Unity editor closed:
    blender -b --factory-startup --python art/blender/phase3b_opus_knight.py
Writes game/Assets/_Project/Forest/Models/KnightOpus.fbx and art/characters/hunter/knight_opus.blend. Then run
Tools > AIGC > Forest > Refresh Model Materials, which also creates any new material.
To render orthographic side, front and back previews at the reference scale instead of exporting:
    blender -b --factory-startup --python art/blender/phase3b_opus_knight.py -- --preview <folder>
"""

import math
import os
import random
import sys

from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import phase3a_blockout as kit  # noqa: E402
import phase3b_opus_common as common  # noqa: E402
from phase3a_blockout import Part, box, ellipsoid, joint, lathe, limb, rot, strip, tube  # noqa: E402
from phase3b_opus_common import (COAT_DROP, FORE_LEN, HEADWEAR_Y, HIPS_Y, SHIN_LEN, THIGH_LEN, UPPER_LEN,  # noqa: E402
                                 add_tagged, coat_panel, loft, surface_patch)

# Preview colours only. Unity remaps these names to the Forest materials of the same name.
kit.COLOURS.update({
    "KnightSteel": (0.29, 0.31, 0.35), "KnightVisor": (0.03, 0.03, 0.035), "KnightFur": (0.35, 0.26, 0.19),
    "KnightSurcoat": (0.27, 0.35, 0.37), "KnightSleeve": (0.23, 0.22, 0.2), "Vermilion": (0.65, 0.23, 0.18),
})

PREVIEW_PX_PER_M = 379.121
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


def build_coat(back):
    """Front or back pair of surcoat quarters. The inside, the edges, the hem band and the split are vermilion."""
    tail = Part()
    for side in (1.0, -1.0):
        verts, faces, mats = coat_panel(
            side, back, top=0.04, hem=HEM_Y - (HIPS_Y - COAT_DROP),
            width=lambda t: 0.192 + (0.236 - 0.192) * t ** 0.9 + (0.008 if back else 0.0),
            depth=lambda t: (0.135 + (0.215 - 0.135) * t) if back else (0.122 + (0.158 - 0.122) * t),
            gap=lambda t: 0.01 + 0.02 * t,
            end_deg=86.0 if back else 104.0, thick=0.012, outer_mat="KnightSurcoat", trim_mat="Vermilion",
            trim_rows={4})
        add_tagged(tail, verts, faces, mats, smooth=True)
    return tail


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
    return [(r[0] - HEADWEAR_Y,) + r[1:] for r in raw]


def build_helmet():
    sections = helmet_sections()
    base = HEADWEAR_Y
    helm = Part()
    helm.add(loft(sections, 24, cap_bottom=False), "KnightSteel")
    # Dark underside so the open rim never shows the sky through the head.
    helm.add(lathe([(0.0, 1.492 - base), (0.09, 1.488 - base)], 16, 0.95, 1.05), "KnightVisor")
    # T visor: an eye slit across the face and a breathing slot down the ridge.
    eye = math.radians(58.0)
    helm.add(surface_patch(sections, 1.604 - base, 1.632 - base, -eye, eye, 2, 10), "KnightVisor", smooth=False)
    slot = math.radians(18.0)
    helm.add(surface_patch(sections, 1.496 - base, 1.604 - base, -slot, slot, 4, 2), "KnightVisor", smooth=False)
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


def build_hand(side):
    """Leather glove: a fist round the saber grip in the right hand, an open hand in the left."""
    hand = Part()
    hand.add(lathe([(0.05, 0.005), (0.056, -0.03), (0.047, -0.045)], 12), "Leather", smooth=False)
    if side < 0.0:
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


def build_thigh(side):
    return Part().add(limb(THIGH_LEN, 0.088, 0.066, 12, sx=1.08), "Trousers")


def build_shin(side):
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
    root, joints = common.assemble_hunter("KnightOpus", {
        "hips": build_hips, "thigh": build_thigh, "shin": build_shin, "boot": build_boot, "coat": build_coat,
        "spine": build_spine,
        "neck": lambda: Part().add(lathe([(0.055, -0.02), (0.052, 0.1)], 10), "KnightSleeve"),
        "head": lambda: None, "headwear": build_helmet,
        "upper": build_upper_arm, "fore": build_forearm, "hand": build_hand, "saber": build_saber,
    })
    joint("Crest", joints["Headwear"], (0.02, 0.105, 0.0), build_crest())
    return root


def main():
    root = build_knight()
    folder = common.option("--preview")
    if folder:
        common.render_previews(folder, "knight", PREVIEW_PX_PER_M)
        return
    common.export(root, "KnightOpus.fbx", os.path.join("art", "characters", "hunter", "knight_opus.blend"))


if __name__ == "__main__":
    main()
