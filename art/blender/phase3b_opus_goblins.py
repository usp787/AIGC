"""Phase 3B goblins, Opus version: the melee goblin and the archer goblin from the agy-neon-03 turnarounds, as
articulated models.

Both share one lean body, as the sheets do: a bald head with a heavy brow, a hooked nose, small yellow eyes,
an underbite with fangs and long swept ears; a wiry torso with a hunched upper back; long arms with clawed hands;
knobbly knees, bare feet with splayed toes, cloth wraps at the wrists and ankles, a twisted rope belt and a
tattered earth-brown loincloth. The melee goblin adds a scrap leather pad on the left shoulder, its strap and
a notched iron cleaver. The archer adds a quiver of bone arrows on the back, its strap, a leather bracer on the
bow arm and a plain wooden bow. Proportions were measured from the sheets at 444 and 458 px per metre, feet on
Y = 0. No image pixels are used.

The rigs keep the Phase 3A goblin contract that GoblinBladePoser and GoblinArcherPoser rely on: Hips,
Thigh/Shin/Foot.L/R, Spine, Neck, Head, UpperArm/Forearm/Hand.L/R, Cleaver and Cleaver.Tip, and Bow, BowLimb,
BowTip, String and NockedArrow, with identity rest rotations and limbs hanging straight down. The body is upright
at rest; the posers add the hunch. Loincloth.Front and Loincloth.Back pivot at the thigh joints and sit outside
the legs, so the posers can swing them with the thighs. The archer's legs are a little longer than the melee
goblin's, which keeps its bow arm nearer the height of the arrow spawn point.

Run from the repository root with the Unity editor closed:
    blender -b --factory-startup --python art/blender/phase3b_opus_goblins.py
Writes GoblinBladeOpus.fbx and GoblinArcherOpus.fbx in game/Assets/_Project/Forest/Models and their sources
art/characters/goblins/goblin_blade_opus.blend and goblin_archer_opus.blend. Then run
Tools > AIGC > Forest > Refresh Model Materials, which also creates any new Goblin material.
To render orthographic previews at the reference scale instead of exporting:
    blender -b --factory-startup --python art/blender/phase3b_opus_goblins.py -- --preview <folder>
"""

import math
import os
import random
import sys

from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import phase3a_blockout as kit  # noqa: E402
import phase3b_opus_common as common  # noqa: E402
from phase3a_blockout import Part, box, ellipsoid, joint, lathe, rot, strip, tube  # noqa: E402
from phase3b_opus_common import add_tagged, loft, skirt_panel, surface_ribbon, tube_loft  # noqa: E402

# Preview colours only. Unity remaps these names to the Forest materials of the same name.
kit.COLOURS.update({
    "GoblinOlive": (0.48, 0.52, 0.36), "GoblinWrap": (0.42, 0.32, 0.22), "GoblinStrap": (0.36, 0.25, 0.17),
})

ANKLE_Y = 0.065
THIGH_DROP = 0.03
THIGH_Z = 0.085
SPINE_UP = 0.06
NECK = (0.0, 0.33)
HEAD = (0.06, 0.06)
SHOULDER = (-0.01, 0.30, 0.165)
UPPER_LEN = 0.24
FORE_LEN = 0.22

MELEE = {"name": "GoblinBladeOpus", "thigh": 0.27, "shin": 0.26, "px_per_m": 444.286}
ARCHER = {"name": "GoblinArcherOpus", "thigh": 0.28, "shin": 0.27, "px_per_m": 458.088}

# Torso in the spine joint's space: (y, front, back, width, x offset, front power, back power). The back
# deepens toward the shoulders for the hunch.
TORSO = [
    (-0.04, 0.1, 0.1, 0.125, 0.0, 2.0, 2.0),
    (0.05, 0.098, 0.095, 0.118, 0.0, 2.0, 2.0),
    (0.11, 0.112, 0.1, 0.128, 0.0, 2.0, 2.0),
    (0.19, 0.108, 0.115, 0.142, 0.0, 2.0, 2.2),
    (0.25, 0.112, 0.135, 0.156, 0.0, 2.0, 2.2),
    (0.29, 0.098, 0.145, 0.16, -0.005, 2.0, 2.2),
    (0.315, 0.07, 0.13, 0.13, -0.01, 2.0, 2.2),
    (0.34, 0.045, 0.075, 0.065, -0.005, 2.0, 2.0),
]


def wrap(y0, y1, radius, seed, seg=10):
    """Cloth wrap round a limb: a slightly uneven band with a flared, ragged top edge."""
    rnd = random.Random(seed)
    jitter = [1.0 + rnd.uniform(-0.12, 0.12) for _ in range(seg)]
    profile = [(radius, y0), (radius * 1.04, (y0 + y1) / 2), (radius * 1.12, y1)]
    return lathe(profile, seg, rfun=lambda j, i, a: jitter[i] if j > 0 else 1.0, phase=rnd.random())


def build_hips():
    """Pelvis and the twisted rope belt with its knot. The loincloth hangs from separate joints."""
    hips = Part()
    hips.add(ellipsoid((0.1, 0.085, 0.13), 14, 8), "GoblinOlive", at=(0.0, -0.02, 0.0))
    seg = 36
    for strand in (0.0, math.pi):
        pts = []
        for i in range(seg + 1):
            a = 2.0 * math.pi * i / seg
            x, z = common.superellipse(a, 0.13, 0.122, 0.152)
            pts.append((x, 0.035 + 0.011 * math.sin(6.0 * a + strand), z))
        hips.add(tube(pts, 0.013, 6), "Rope")
    hips.add(ellipsoid((0.026, 0.03, 0.036), 8, 5), "Rope", at=(0.138, 0.032, 0.0))
    return hips


def loincloth(back, seed):
    """Tattered front or back flap. The front hangs in a long point at the centre; the back is wider and a little
    shorter. The bottom edge is ragged."""
    rnd = random.Random(seed)
    if back:
        angles = [math.radians(85.0 + 190.0 * k / 12) for k in range(13)]
    else:
        angles = [math.radians(-95.0 + 190.0 * k / 12) for k in range(13)]
    hems = []
    for k, a in enumerate(angles):
        centre = max(0.0, -math.cos(a) if back else math.cos(a)) ** 3
        base = -0.13 - (0.11 if back else 0.16) * centre
        hems.append(base + (0.02 if k % 2 else -0.012) + rnd.uniform(-0.01, 0.01))
    depth = (lambda t: 0.118 + 0.045 * t) if back else (lambda t: 0.122 + 0.03 * t)
    width = (lambda t: 0.158 + 0.035 * t) if back else (lambda t: 0.158 + 0.03 * t)
    verts, faces, tags = skirt_panel(angles, 0.06, hems, depth, width, 0.012)
    part = Part()
    add_tagged(part, verts, faces, ["GoblinWrap"] * len(faces))
    return part


def build_spine(gear):
    """Wiry torso, plus the melee goblin's shoulder strap or the archer's quiver and strap."""
    spine = Part()
    spine.add(loft(TORSO, 18), "GoblinOlive")
    steps = 10
    if gear == "melee":
        # Strap from the pad on the left shoulder across the chest and the back to the right side of the waist.
        front = [(0.3 - 0.17 * k / steps, math.radians(75.0 - 175.0 * k / steps)) for k in range(steps + 1)]
        back = [(0.3 - 0.17 * k / steps, math.radians(105.0 + 155.0 * k / steps)) for k in range(steps + 1)]
        for path in (front, back):
            spine.add(surface_ribbon(TORSO, path, 0.036, 0.008), "GoblinStrap", smooth=False)
        knot = common.surface_point(TORSO, 0.215, math.radians(-12.0), 0.016)
        spine.add(ellipsoid((0.018, 0.022, 0.02), 8, 5), "Rope", at=tuple(knot))
        spine.add(tube([tuple(knot), tuple(knot + Vector((0.01, -0.06, 0.012)))], 0.006, 5), "Rope")
    else:
        # Quiver strap from the right shoulder across the chest to the left hip.
        front = [(0.3 - 0.18 * k / steps, math.radians(-75.0 + 175.0 * k / steps)) for k in range(steps + 1)]
        spine.add(surface_ribbon(TORSO, front, 0.034, 0.008), "GoblinStrap", smooth=False)
        add_quiver(spine)
    return spine


def add_quiver(spine):
    """Leather quiver slung across the back, its mouth behind the right shoulder, holding three bone arrows."""
    bottom, top = Vector((-0.15, 0.06, 0.06)), Vector((-0.205, 0.44, -0.07))
    axis = (top - bottom).normalized()
    spine.add(tube([tuple(bottom), tuple(bottom + (top - bottom) * 0.5), tuple(top)], [0.048, 0.052, 0.056], 10),
              "GoblinStrap")
    spine.add(tube([tuple(top - axis * 0.02), tuple(top + axis * 0.01)], 0.062, 10), "GoblinStrap", smooth=False)
    side = axis.cross(Vector((1.0, 0.0, 0.0))).normalized()
    for k, (u, v, rise) in enumerate(((0.02, 0.0, 0.14), (-0.018, 0.016, 0.11), (-0.01, -0.02, 0.12))):
        base = top + side * u + Vector((0.0, 0.0, v))
        tip = base + axis * rise
        spine.add(tube([tuple(base - axis * 0.05), tuple(tip)], 0.012, 6), "Bone")
        knuckle = axis.cross(side).normalized()
        for s in (1.0, -1.0):
            spine.add(ellipsoid((0.016, 0.016, 0.016), 8, 5), "Bone", at=tuple(tip + knuckle * 0.012 * s))


def build_neck():
    # Slants forward into the back of the head, so the jutting head never separates from it.
    return Part().add(tube_loft([(-0.02, -0.05), (0.02, 0.03), (0.07, 0.1), (0.115, 0.165)], [0.07, 0.062, 0.056, 0.05]),
                      "GoblinOlive")


def build_head():
    """Big bald cranium, heavy brow over small eyes, hooked nose, underbite with fangs and swept ears. Head joint
    space: the cranium sits forward of and above the joint."""
    head = Part()
    head.add(ellipsoid((0.125, 0.13, 0.108), 18, 11), "GoblinOlive", at=(0.105, 0.18, 0.0))
    head.add(ellipsoid((0.085, 0.072, 0.085), 14, 8), "GoblinOlive", at=(0.165, 0.06, 0.0))
    head.add(ellipsoid((0.045, 0.032, 0.05), 10, 6), "GoblinOlive", at=(0.2, 0.005, 0.0))
    head.add(ellipsoid((0.04, 0.024, 0.09), 12, 6), "GoblinOlive", at=(0.21, 0.152, 0.0), r=rot(z=-12.0))
    for z in (0.042, -0.042):
        head.add(ellipsoid((0.012, 0.01, 0.014), 8, 4), "GoblinEye", at=(0.214, 0.127, z))
    head.add(tube([(0.222, 0.14, 0.0), (0.258, 0.115, 0.0), (0.29, 0.08, 0.0), (0.282, 0.058, 0.0)],
                  [0.026, 0.024, 0.014, 0.007], 8), "GoblinOlive")
    head.add(box((0.022, 0.02, 0.1)), "Shade", at=(0.242, 0.035, 0.0), smooth=False)
    for z in (0.03, -0.03):
        head.add(lathe([(0.008, 0.0), (0.0, 0.032)], 6), "Bone", at=(0.249, 0.02, z))
    for z in (-0.014, 0.0, 0.014):
        head.add(box((0.008, 0.012, 0.01)), "Bone", at=(0.25, 0.046, z), smooth=False)
    # Long ears swept back, out and up from the sides of the cranium.
    path = [(0.0, 0.0), (0.07, 0.008), (0.14, 0.018), (0.2, 0.03)]
    for side in (1.0, -1.0):
        head.add(strip(path, [0.075, 0.07, 0.05, 0.004], 0.016), "GoblinOlive", at=(0.07, 0.19, side * 0.098),
                 r=rot(y=-130.0 * side, z=18.0), smooth=False)
    return head


def build_upper_arm(side, pad):
    upper = Part()
    arm = [(-0.25, 0.034, 0.034, 0.034, 0.0, 2.0, 2.0), (-0.2, 0.036, 0.036, 0.036, 0.0, 2.0, 2.0),
           (-0.1, 0.046, 0.04, 0.042, 0.004, 2.0, 2.0), (-0.03, 0.046, 0.044, 0.046, 0.0, 2.0, 2.0),
           (0.02, 0.04, 0.04, 0.042, 0.0, 2.0, 2.0)]
    upper.add(loft(arm, 10), "GoblinOlive")
    upper.add(ellipsoid((0.052, 0.062, 0.056), 12, 7), "GoblinOlive", at=(0.0, -0.025, side * 0.008))
    upper.add(ellipsoid((0.034, 0.036, 0.034), 8, 5), "GoblinOlive", at=(-0.01, -0.235, 0.0))
    if pad:
        # Scrap leather pad over the shoulder with a ragged lower edge.
        verts, faces = lathe([(0.072, -0.05), (0.074, -0.015), (0.064, 0.025), (0.04, 0.048), (0.0, 0.056)], 12,
                             1.0, 1.0, rfun=lambda j, i, a: 1.0 + 0.06 * math.sin(i * 2.3))
        rnd = random.Random(31)
        verts = [(x, y + (rnd.uniform(-0.022, 0.012) if k < 12 else 0.0), z) for k, (x, y, z) in enumerate(verts)]
        upper.add((verts, faces), "GoblinStrap", at=(-0.008, -0.01, side * 0.014), r=rot(x=12.0 * side), smooth=False)
    return upper


def build_forearm(side, bracer):
    fore = Part()
    arm = [(-0.225, 0.03, 0.03, 0.03, 0.0, 2.0, 2.0), (-0.15, 0.034, 0.033, 0.034, 0.0, 2.0, 2.0),
           (-0.06, 0.04, 0.036, 0.04, 0.0, 2.0, 2.0), (0.0, 0.036, 0.036, 0.038, 0.0, 2.0, 2.0)]
    fore.add(loft(arm, 10), "GoblinOlive")
    if bracer:
        fore.add(loft([(-0.215, 0.043, 0.043, 0.043, 0.0, 2.0, 2.0), (-0.07, 0.05, 0.05, 0.05, 0.0, 2.0, 2.0)], 12),
                 "GoblinStrap", smooth=False)
        for y in (-0.18, -0.14, -0.1):
            fore.add(lathe([(0.049 + (y + 0.215) * 0.05, y - 0.005), (0.05 + (y + 0.215) * 0.05, y + 0.005)], 12), "Rope",
                     smooth=False)
    else:
        fore.add(wrap(-0.215, -0.095, 0.042, int(side * 7) + 20), "GoblinWrap", smooth=False)
    return fore


def build_hand(kind):
    """Big hand: 'claw' is open with long curled fingers, 'fist' closes round a grip along +X (or the bow along
    +Y), 'pinch' holds the bowstring."""
    hand = Part()
    hand.add(ellipsoid((0.04, 0.05, 0.03), 10, 6), "GoblinOlive", at=(0.006, -0.045, 0.0))
    if kind == "claw":
        for k, z in enumerate((-0.022, -0.007, 0.008, 0.022)):
            reach = 1.0 - 0.12 * abs(k - 1.5)
            pts = [(0.01, -0.08), (0.016, -0.08 - 0.045 * reach), (0.03, -0.08 - 0.08 * reach), (0.048, -0.08 - 0.095 * reach)]
            hand.add(tube([(x, y, z) for x, y in pts], [0.011, 0.01, 0.008, 0.005], 6), "GoblinOlive")
            hand.add(lathe([(0.005, 0.0), (0.0, 0.018)], 5), "Shade", at=(pts[-1][0], pts[-1][1], z), r=rot(z=-120.0))
        hand.add(tube([(0.03, -0.05, 0.0), (0.055, -0.085, 0.004), (0.07, -0.11, 0.004)], [0.013, 0.011, 0.007], 6),
                 "GoblinOlive")
    else:
        size = 0.034 if kind == "fist" else 0.028
        hand.add(ellipsoid((size, 0.032, 0.042), 10, 6), "GoblinOlive", at=(0.018, -0.08, 0.0))
        for z in (-0.026, -0.009, 0.009, 0.026):
            hand.add(ellipsoid((0.016, 0.014, 0.01), 6, 4), "GoblinOlive", at=(0.03 + size * 0.4, -0.065, z))
        hand.add(tube([(0.03, -0.045, 0.0), (0.05, -0.06, 0.01), (0.055, -0.075, 0.012)], [0.012, 0.01, 0.007], 6),
                 "GoblinOlive")
    return hand


def build_thigh(length):
    thigh = [(-length - 0.02, 0.04, 0.042, 0.042, 0.0, 2.0, 2.0), (-length * 0.6, 0.05, 0.048, 0.05, 0.004, 2.0, 2.0),
             (-0.05, 0.058, 0.056, 0.058, 0.0, 2.0, 2.0), (0.025, 0.045, 0.045, 0.05, 0.0, 2.0, 2.0)]
    return Part().add(loft(thigh, 10), "GoblinOlive")


def build_shin(length, side):
    shin = Part()
    shin.add(ellipsoid((0.04, 0.042, 0.044), 10, 6), "GoblinOlive", at=(0.012, -0.005, 0.0))
    calf = [(-length - 0.01, 0.028, 0.03, 0.03, 0.0, 2.0, 2.0), (-length * 0.55, 0.036, 0.046, 0.04, 0.0, 2.0, 2.0),
            (-0.06, 0.04, 0.042, 0.042, 0.0, 2.0, 2.0), (0.0, 0.04, 0.04, 0.04, 0.0, 2.0, 2.0)]
    shin.add(loft(calf, 10), "GoblinOlive")
    shin.add(wrap(-length + 0.05, -length + 0.18, 0.039, int(side * 5) + 40), "GoblinWrap", smooth=False)
    return shin


def build_foot(side):
    """Long bare foot with splayed toes, the big toe on the inside. Origin at the ankle."""
    foot = Part()
    foot.add(ellipsoid((0.11, 0.038, 0.048), 12, 7), "GoblinOlive", at=(0.06, -0.028, 0.0))
    foot.add(ellipsoid((0.05, 0.042, 0.042), 10, 6), "GoblinOlive", at=(-0.03, -0.024, 0.0))
    foot.add(ellipsoid((0.04, 0.035, 0.038), 10, 6), "GoblinOlive", at=(0.0, 0.0, 0.0))
    for k, z in enumerate((0.04, 0.02, 0.0, -0.02, -0.038)):
        big = k == 4
        r = (0.03, 0.02, 0.016) if big else (0.026, 0.016, 0.011)
        x = 0.165 - 0.012 * abs(k - 2) + (0.008 if big else 0.0)
        foot.add(ellipsoid(r, 8, 4), "GoblinOlive", at=(x, -0.05, -side * z * 1.1), r=rot(y=side * (k - 2) * 8.0))
    return foot


def build_cleaver(hand):
    """Heavy iron cleaver with a notched back, a bright cutting edge facing -Y and a wrapped handle along +X."""
    cleaver = Part()
    cleaver.add(tube([(-0.09, 0.0, 0.0), (0.13, 0.0, 0.0)], 0.02, 8), "GoblinWrap")
    cleaver.add(ellipsoid((0.022, 0.024, 0.024), 8, 5), "Iron", at=(-0.1, 0.0, 0.0))
    blade = [(0.12, -0.035), (0.6, -0.085), (0.63, -0.02), (0.62, 0.05), (0.52, 0.06), (0.5, 0.04), (0.47, 0.062),
             (0.34, 0.058), (0.32, 0.038), (0.3, 0.056), (0.12, 0.045)]
    verts = [(x, y, z) for z in (0.009, -0.009) for x, y in blade]
    m = len(blade)
    faces = [list(range(m)), list(reversed(range(m, 2 * m)))]
    faces += [[k, (k + 1) % m, m + (k + 1) % m, m + k] for k in range(m)]
    cleaver.add((verts, faces), "Iron", smooth=False)
    cleaver.add(strip([(0.13, -0.042), (0.6, -0.088)], [0.02, 0.024], 0.021), "IronEdge", smooth=False)
    j_cleaver = joint("Cleaver", hand, (0.0, -0.05, 0.0), cleaver)
    joint("Cleaver.Tip", j_cleaver, (0.62, -0.03, 0.0))


def build_bow(hand):
    """Plain wooden bow in the left hand. The limbs pivot at the grip so they can flex while drawing, and each
    string half hangs from its tip to the nock point at rest. The poser aims and stretches them."""
    bow = Part().add(tube([(0.0, -0.08, 0.0), (0.0, 0.08, 0.0)], 0.026, 8), "GoblinStrap")
    j_bow = joint("Bow", hand, (0.02, -0.05, 0.0), bow)
    for name, sign in (("Upper", 1.0), ("Lower", -1.0)):
        pts = [(0.0, 0.0, 0.0), (-0.015, 0.2 * sign, 0.0), (-0.045, 0.38 * sign, 0.0), (-0.075, 0.5 * sign, 0.0),
               (-0.07, 0.575 * sign, 0.0)]
        limb_part = Part().add(tube(pts, [0.022, 0.02, 0.016, 0.012, 0.009], 6), "Bow")
        j_limb = joint(f"BowLimb.{name}", j_bow, (0.0, 0.0, 0.0), limb_part)
        joint(f"BowTip.{name}", j_limb, (-0.07, 0.575 * sign, 0.0))
        joint(f"String.{name}", j_bow, (-0.07, 0.575 * sign, 0.0),
              Part().add(box((0.006, 0.575, 0.006)), "String", at=(0.0, -0.2875 * sign, 0.0), smooth=False))


def build_goblin(spec, gear):
    kit.reset()
    thigh_len, shin_len = spec["thigh"], spec["shin"]
    hips_y = ANKLE_Y + shin_len + thigh_len + THIGH_DROP
    root = joint(spec["name"], None, (0.0, 0.0, 0.0))
    j_hips = joint("Hips", root, (0.0, hips_y, 0.0), build_hips())
    for side, z in (("L", THIGH_Z), ("R", -THIGH_Z)):
        sign = 1.0 if side == "L" else -1.0
        j_thigh = joint(f"Thigh.{side}", j_hips, (0.0, -THIGH_DROP, z), build_thigh(thigh_len))
        j_shin = joint(f"Shin.{side}", j_thigh, (0.0, -thigh_len, 0.0), build_shin(shin_len, sign))
        joint(f"Foot.{side}", j_shin, (0.0, -shin_len, 0.0), build_foot(sign))
    for name, back in (("Loincloth.Front", False), ("Loincloth.Back", True)):
        flap = loincloth(back, 11 if back else 3)
        if not back and gear == "melee":
            # Frayed rope ends hanging from the knot.
            for z in (0.012, -0.012):
                flap.add(tube([(0.15, 0.06, z), (0.158, -0.05, z * 1.5), (0.165, -0.15, z * 2.0)], 0.009, 5), "Rope")
        joint(name, j_hips, (0.0, -THIGH_DROP, 0.0), flap)
    j_spine = joint("Spine", j_hips, (0.0, SPINE_UP, 0.0), build_spine(gear))
    j_neck = joint("Neck", j_spine, (NECK[0], NECK[1], 0.0), build_neck())
    joint("Head", j_neck, (HEAD[0], HEAD[1], 0.0), build_head())
    hands = {}
    for side in ("L", "R"):
        sign = 1.0 if side == "L" else -1.0
        pad = gear == "melee" and side == "L"
        bracer = gear == "archer" and side == "L"
        j_upper = joint(f"UpperArm.{side}", j_spine, (SHOULDER[0], SHOULDER[1], sign * SHOULDER[2]),
                        build_upper_arm(sign, pad))
        j_fore = joint(f"Forearm.{side}", j_upper, (0.0, -UPPER_LEN, 0.0), build_forearm(sign, bracer))
        if gear == "melee":
            kind = "fist" if side == "R" else "claw"
        else:
            kind = "fist" if side == "L" else "pinch"
        hands[side] = joint(f"Hand.{side}", j_fore, (0.0, -FORE_LEN, 0.0), build_hand(kind))
    if gear == "melee":
        build_cleaver(hands["R"])
    else:
        build_bow(hands["L"])
        joint("NockedArrow", hands["R"], (0.0, -0.05, 0.0), kit.arrow_part(0.0))
    return root


def main():
    folder = common.option("--preview")
    goblin_dir = os.path.join("art", "characters", "goblins")
    for spec, gear, prefix, blend in ((MELEE, "melee", "blade", "goblin_blade_opus.blend"),
                                      (ARCHER, "archer", "archer", "goblin_archer_opus.blend")):
        root = build_goblin(spec, gear)
        if folder:
            common.render_previews(folder, prefix, spec["px_per_m"], 1.2, 1.6)
        else:
            common.export(root, f"{spec['name']}.fbx", os.path.join(goblin_dir, blend))


if __name__ == "__main__":
    main()
