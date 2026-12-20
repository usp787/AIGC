"""Phase 3B melee goblin, Neon version: reuses the Opus goblin body from phase3b_opus_goblins.py and replaces its
cleaver with a broader, deeply notched butcher's blade and beveled cutting edge so it reads clearly at game scale.

Keeps the exact Phase 3A/3B goblin rig contract relied on by GoblinBladePoser (Hips, Thigh/Shin/Foot.L/R,
Loincloth.Front/Back, Spine, Neck, Head, UpperArm/Forearm/Hand.L/R, Cleaver and Cleaver.Tip).

Run from the repository root with the Unity editor closed:
    blender -b --factory-startup --python art/blender/phase3b_neon_goblins.py
Writes game/Assets/_Project/Forest/Models/GoblinBladeNeon.fbx and art/characters/goblins/goblin_blade_neon.blend.
Then run Tools > AIGC > Forest > Install Neon Blade Model (or Install Opus Character Models).
To render orthographic previews at the reference scale instead of exporting:
    blender -b --factory-startup --python art/blender/phase3b_neon_goblins.py -- --preview <folder>
"""

import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import phase3a_blockout as kit  # noqa: E402
import phase3b_opus_common as common  # noqa: E402
import phase3b_opus_goblins as opus  # noqa: E402
from phase3a_blockout import Part, box, ellipsoid, joint, tube  # noqa: E402

# Preview colours only. Unity remaps these names to the Forest materials of the same name.
kit.COLOURS.update({
    "GoblinOlive": (0.45, 0.52, 0.28), "GoblinWrap": (0.49, 0.41, 0.30), "GoblinStrap": (0.23, 0.15, 0.10),
    "Iron": (0.26, 0.26, 0.27), "IronEdge": (0.90, 0.90, 0.88),
})

MELEE_NEON = {"name": "GoblinBladeNeon", "thigh": opus.MELEE["thigh"], "shin": opus.MELEE["shin"],
              "px_per_m": opus.MELEE["px_per_m"]}


def build_cleaver(hand):
    """Heavy notched iron butcher's cleaver with a deep heel drop, bold spine notches, a wide beveled cutting edge
    facing -Y and a wrapped handle along +X."""
    cleaver = Part()
    # Rag-wrapped handle, iron pommel and chunky iron bolster so the handle clearly steps into the broad blade.
    cleaver.add(tube([(-0.11, 0.0, 0.0), (0.12, 0.0, 0.0)], [0.019, 0.022], 8), "GoblinWrap")
    cleaver.add(ellipsoid((0.022, 0.026, 0.024), 8, 5), "Iron", at=(-0.115, 0.0, 0.0))
    cleaver.add(box((0.036, 0.068, 0.034)), "Iron", at=(0.132, -0.004, 0.0), smooth=False)

    # Wide, heavy iron blade body with a sharp heel drop, clipped butcher nose and two deep spine V-notches
    # (about 4 cm deep) so the silhouette reads clearly as a notched cleaver even at 1080p and while tinted.
    blade = [
        (0.148, -0.026),
        (0.165, -0.088),
        (0.30, -0.106),
        (0.46, -0.118),
        (0.62, -0.106),
        (0.642, -0.064),
        (0.632, 0.024),
        (0.585, 0.078),
        (0.515, 0.076),
        (0.485, 0.030),
        (0.455, 0.074),
        (0.345, 0.066),
        (0.315, 0.022),
        (0.285, 0.064),
        (0.148, 0.048),
    ]
    verts = [(x, y, z) for z in (0.010, -0.010) for x, y in blade]
    m = len(blade)
    faces = [list(range(m)), list(reversed(range(m, 2 * m)))]
    faces += [[k, (k + 1) % m, m + (k + 1) % m, m + k] for k in range(m)]
    cleaver.add((verts, faces), "Iron", smooth=False)

    # Wide honed cutting edge wedge along -Y (about 4.2 cm tall) with a small battle chip mid-edge.
    # Tapers from +/-0.011 at the grind line down to +/-0.002 at the razor edge so light catches the bevel.
    shoulder = [
        (0.165, -0.088),
        (0.30, -0.106),
        (0.365, -0.112),
        (0.385, -0.113),
        (0.405, -0.115),
        (0.46, -0.118),
        (0.62, -0.106),
        (0.642, -0.064),
    ]
    edge = [
        (0.162, -0.128),
        (0.30, -0.148),
        (0.365, -0.154),
        (0.385, -0.126),
        (0.405, -0.156),
        (0.46, -0.160),
        (0.632, -0.142),
        (0.650, -0.084),
    ]
    n = len(shoulder)
    e_verts = (
        [(x, y, 0.011) for x, y in shoulder] +
        [(x, y, 0.002) for x, y in edge] +
        [(x, y, -0.002) for x, y in edge] +
        [(x, y, -0.011) for x, y in shoulder]
    )
    e_faces = []
    for k in range(n - 1):
        e_faces.append([k, n + k, n + k + 1, k + 1])
        e_faces.append([n + k, 2 * n + k, 2 * n + k + 1, n + k + 1])
        e_faces.append([2 * n + k, 3 * n + k, 3 * n + k + 1, 2 * n + k + 1])
        e_faces.append([3 * n + k, k, k + 1, 3 * n + k + 1])
    e_faces.append([0, 3 * n, 2 * n, n])
    e_faces.append([n - 1, 2 * n - 1, 3 * n - 1, 4 * n - 1])
    cleaver.add((e_verts, e_faces), "IronEdge", smooth=False)

    j_cleaver = joint("Cleaver", hand, (0.0, -0.05, 0.0), cleaver)
    joint("Cleaver.Tip", j_cleaver, (0.64, -0.05, 0.0))


def build_melee_neon():
    kit.reset()
    thigh_len, shin_len = MELEE_NEON["thigh"], MELEE_NEON["shin"]
    hips_y = opus.ANKLE_Y + shin_len + thigh_len + opus.THIGH_DROP
    root = joint(MELEE_NEON["name"], None, (0.0, 0.0, 0.0))
    j_hips = joint("Hips", root, (0.0, hips_y, 0.0), opus.build_hips())
    for side, z in (("L", opus.THIGH_Z), ("R", -opus.THIGH_Z)):
        sign = 1.0 if side == "L" else -1.0
        j_thigh = joint(f"Thigh.{side}", j_hips, (0.0, -opus.THIGH_DROP, z), opus.build_thigh(thigh_len))
        j_shin = joint(f"Shin.{side}", j_thigh, (0.0, -thigh_len, 0.0), opus.build_shin(shin_len, sign))
        joint(f"Foot.{side}", j_shin, (0.0, -shin_len, 0.0), opus.build_foot(sign))
    for name, back in (("Loincloth.Front", False), ("Loincloth.Back", True)):
        flap = opus.loincloth(back, 11 if back else 3)
        if not back:
            for z in (0.012, -0.012):
                flap.add(tube([(0.15, 0.06, z), (0.158, -0.05, z * 1.5), (0.165, -0.15, z * 2.0)], 0.009, 5), "Rope")
        joint(name, j_hips, (0.0, -opus.THIGH_DROP, 0.0), flap)
    j_spine = joint("Spine", j_hips, (0.0, opus.SPINE_UP, 0.0), opus.build_spine("melee"))
    j_neck = joint("Neck", j_spine, (opus.NECK[0], opus.NECK[1], 0.0), opus.build_neck())
    joint("Head", j_neck, (opus.HEAD[0], opus.HEAD[1], 0.0), opus.build_head())
    hands = {}
    for side in ("L", "R"):
        sign = 1.0 if side == "L" else -1.0
        j_upper = joint(f"UpperArm.{side}", j_spine, (opus.SHOULDER[0], opus.SHOULDER[1], sign * opus.SHOULDER[2]),
                        opus.build_upper_arm(sign, side == "L"))
        j_fore = joint(f"Forearm.{side}", j_upper, (0.0, -opus.UPPER_LEN, 0.0), opus.build_forearm(sign, False))
        hands[side] = joint(f"Hand.{side}", j_fore, (0.0, -opus.FORE_LEN, 0.0),
                            opus.build_hand("fist" if side == "R" else "claw"))
    build_cleaver(hands["R"])
    return root


def main():
    folder = common.option("--preview")
    root = build_melee_neon()
    if folder:
        common.render_previews(folder, "blade_neon", MELEE_NEON["px_per_m"], 1.2, 1.6)
    else:
        common.export(root, f"{MELEE_NEON['name']}.fbx",
                      os.path.join("art", "characters", "goblins", "goblin_blade_neon.blend"))


if __name__ == "__main__":
    main()
