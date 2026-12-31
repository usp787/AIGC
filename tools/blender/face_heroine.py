"""Gives the illustrated heroine a flat face for a drawn face card, and a smaller nose.

Run with Blender 5.3:
  "C:/Program Files/Blender Foundation/Blender 5.3/blender.exe" -b --factory-startup \
      --python tools/blender/face_heroine.py -- [--out <dir>]

The generated head has a nose and two shallow dents, but no eyes. Its semi-realistic paint does not match the flat colours
of her body. See docs/character-face-study.md. This script takes the body of HeroineIllustrated.fbx and its maps, and
1. replaces all skin on her head and neck by one lit and one shadow colour, and moves the HAIRLINE under the drawn forelocks.
   The ears keep a hint of their folds,
2. moves the middle of the face to PROFILE: a smaller nose, a softer mouth and chin. Two locks of hair that hang over her
   brows end above them,
3. adds a second UV layer, "Card", for the drawing of draw_face_card.py.
The mantle and the ponytail stay in HeroineIllustrated.fbx.

Writes HeroineDrawnFace.fbx, HeroineDrawnFace_Lit.png and HeroineDrawnFace_Shade.png, by default into
game/Assets/_Project/Forest/Heroine/DrawnFace/. The alpha of the lit map is the share of the rim light, as before. The alpha
of the shadow map says where the card may show. A second run writes the same pixels and geometry.
"""
import os
import sys

import bpy
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dress_heroine as dress  # noqa: E402
import paint_heroine_regions as paint  # noqa: E402

SOURCE = os.path.join(paint.HEROINE, "Illustrated")
OUT = os.path.join(paint.HEROINE, "DrawnFace")
BODY = "HeroineDrawnFaceBody"

# Linear RGB (lit, shadow). Lighter than the skin of the palette, so the head stays the brightest part of her.
SKIN = ((0.80, 0.51, 0.365), (0.42, 0.195, 0.165))
# The hairline on the head, from the middle of the forehead to the end of the sideburn: degrees around the head, height in metres.
# The card draws her forelocks over it, LOCKS in tools/pipeline/draw_face_card.py. Keep the two together.
HAIRLINE = ((0, 1.669), (6, 1.666), (15, 1.657), (25, 1.642), (34, 1.625), (42, 1.608), (48, 1.592), (53, 1.578), (58, 1.573),
            (66, 1.564), (73, 1.548), (84, 1.530), (95, 1.512))
NECK = 1.468            # skin and hair below this height, under the collar, become mantle
CROWN = 1.60            # above the ears. Skin here is a stray spot in the hair.

# The card wraps around a vertical line through (AXIS_X, 0).
AXIS_X = 0.09
LOW, TALL, WIDE = 1.49, 0.20, np.radians(150)

# Height and depth of the wanted profile in metres, from the chin to between the brows, and of the cheeks beside the nose.
PROFILE = ((1.497, 0.160), (1.508, 0.163), (1.521, 0.159), (1.531, 0.165), (1.540, 0.164), (1.549, 0.167), (1.557, 0.181),
           (1.568, 0.172), (1.585, 0.164), (1.600, 0.170))
CHEEK = ((1.497, 0.126), (1.52, 0.146), (1.54, 0.153), (1.56, 0.160), (1.58, 0.161), (1.60, 0.164))
STRIP = 0.045           # half the width that moves
# The forehead under the two locks: depth at the middle by height, and how much farther back it lies by distance from it.
FOREHEAD = ((1.585, 0.166), (1.600, 0.170), (1.615, 0.175), (1.632, 0.181))
ROUND = ((0.0, 0.0), (0.015, 0.001), (0.030, 0.003), (0.045, 0.006), (0.052, 0.009), (0.060, 0.014), (0.067, 0.022), (0.075, 0.034))


def around(position):
    """Degrees around the head from the middle of the face, on either side."""
    return np.degrees(np.abs(np.arctan2(position[..., 1], position[..., 0] - AXIS_X)))


def flat_maps(out_dir):
    """The lit and the shadow map with flat skin, made from the maps of paint_heroine_regions.py and the same regions."""
    body, _ = dress.load()
    albedo = paint.read(paint.SCULPT + "_Albedo.png")
    weights, covered = paint.texels(body, paint.regions(body, albedo))
    region = weights[:, :, :len(paint.NAMES)].argmax(2)
    head, position = weights[:, :, len(paint.NAMES)] > 0.5, weights[:, :, len(paint.NAMES) + 2:]
    paint.sort_head(region, head, position, albedo, covered)
    z, turn = position[:, :, 2], around(position)
    either = covered & np.isin(region, [paint.NAMES.index("skin"), paint.NAMES.index("hair")])
    front = either & (turn < HAIRLINE[-1][0]) & (z > NECK)
    face = front & (z < np.interp(turn, *zip(*HAIRLINE)))
    skin = face | (either & (region == paint.NAMES.index("skin")) & ~front & (z > NECK - 0.03) & (z < CROWN))
    hair = (front & ~face) | (either & (region == paint.NAMES.index("skin")) & (z > CROWN) & ~face)
    under = either & (turn < HAIRLINE[-1][0]) & (z <= NECK) & (z > NECK - 0.035) & (position[:, :, 0] > 0)

    light = paint.to_linear(albedo) @ np.array([0.2126, 0.7152, 0.0722])
    folds = np.clip(light / np.maximum(paint.blur(light, covered, 24), 1e-3), 0.45, 1.6)[:, :, None]
    folds = 1 + (folds - 1) * paint.HINT * (~face)[:, :, None]
    for k, name in enumerate(("Lit", "Shade")):
        path = os.path.join(SOURCE, f"HeroineIllustrated_{name}.png")
        colour = paint.to_linear(paint.read(path))
        colour[skin] = (np.array(SKIN[k]) * folds)[skin]
        # Hair and mantle that were painted as such keep their paint.
        for area, part in (("hair", hair & (region != paint.NAMES.index("hair"))), ("mantle", under)):
            colour[part] = (np.array(paint.PALETTE[area][k]) * folds)[part]
        if name == "Lit":
            image = bpy.data.images.load(path, check_existing=True)
            stored = np.empty(paint.SIZE ** 2 * 4, np.float32)
            image.pixels.foreach_get(stored)
            alpha = stored.reshape(paint.SIZE, paint.SIZE, 4)[:, :, 3]
        else:
            # The card may cover the skin of her face and the hair above it, where it draws her forelocks.
            card = front & (z > LOW) & (z < LOW + TALL) & (turn < np.degrees(WIDE) / 2)
            alpha, _ = paint.grow(card.astype(np.float32)[:, :, None], covered, paint.MARGIN)
            alpha = alpha[:, :, 0]
        grown, _ = paint.grow(colour.astype(np.float32) * covered[:, :, None], covered, paint.MARGIN)
        paint.write(os.path.join(out_dir, f"HeroineDrawnFace_{name}.png"), grown, alpha)
    return int(face.sum())


def load():
    """The body and the rig of the illustrated look, and the place of every vertex."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.join(SOURCE, "HeroineIllustrated.fbx"))
    body, rig = bpy.data.objects["HeroineIllustratedBody"], bpy.data.objects["HeroineSculptRig"]
    return body, rig, np.array([body.matrix_world @ v.co for v in body.data.vertices])


def wrap(body, position):
    """Writes the UV layer of the card: angle around the head and height."""
    mesh = body.data
    loops = np.empty(len(mesh.loops), np.int32)
    mesh.loops.foreach_get("vertex_index", loops)
    p = position[loops]
    uv = np.stack([0.5 + np.arctan2(p[:, 1], p[:, 0] - AXIS_X) / WIDE, (p[:, 2] - LOW) / TALL], 1)
    uv = np.clip(uv, -0.5, 1.5)
    # One place for everything behind her ears. The angle jumps from one side to the other there and would split the seam.
    uv[p[:, 0] < 0] = -0.5
    layer = mesh.uv_layers.get("Card") or mesh.uv_layers.new(name="Card")
    layer.data.foreach_set("uv", uv.astype(np.float32).ravel())


def fresh_normals(body, before, touched):
    """Gives the points that moved, and those beside them, the normals of the new surface. The others keep theirs."""
    mesh = body.data
    loops = np.empty(len(mesh.loops), np.int32)
    mesh.loops.foreach_get("vertex_index", loops)
    fresh = np.empty(len(mesh.vertices) * 3, np.float32)
    mesh.vertex_normals.foreach_get("vector", fresh)
    beside = touched.copy()
    edges = np.empty(len(mesh.edges) * 2, np.int32)
    mesh.edges.foreach_get("vertices", edges)
    a, b = edges.reshape(-1, 2).T
    beside[a[touched[b]]] = beside[b[touched[a]]] = True
    normals = np.where(beside[loops][:, None], fresh.reshape(-1, 3)[loops], before)
    mesh.normals_split_custom_set([tuple(n) for n in normals.astype(float)])


def relax(body, position, share, rounds=12):
    """Moves points toward the middle of their neighbours, so triangles that were folded over spread out again."""
    edges = np.empty(len(body.data.edges) * 2, np.int32)
    body.data.edges.foreach_get("vertices", edges)
    a, b = edges.reshape(-1, 2).T
    count = np.maximum(np.bincount(np.concatenate([a, b]), minlength=len(position)), 1)[:, None]
    for _ in range(rounds):
        total = np.zeros_like(position)
        np.add.at(total, a, position[b])
        np.add.at(total, b, position[a])
        position = position + (total / count - position) * (0.5 * share)[:, None]
    return position


def reshape(body, position):
    """Moves the middle of the face to PROFILE and the tips of two locks back to FOREHEAD. Returns the new places."""
    y, z = np.abs(position[:, 1]), position[:, 2]
    middle, cheek = np.interp(z, *zip(*PROFILE)), np.interp(z, *zip(*CHEEK))
    across = np.maximum(np.cos(np.clip(y / STRIP, 0, 1) * np.pi / 2), 0)
    nose = np.exp(-((z - 1.562) / 0.012) ** 2)
    target = cheek + (middle - cheek) * across ** (1.1 + 2.6 * nose)        # a narrow nose, a round mouth and chin
    share = np.clip((z - 1.497) / 0.008, 0, 1) * np.clip((1.604 - z) / 0.012, 0, 1) * np.clip((STRIP - y) / 0.01, 0, 1)
    share = share * (position[:, 0] > 0.12)
    moved = position.copy()
    moved[:, 0] += (target - position[:, 0]) * share
    forehead = np.interp(z, *zip(*FOREHEAD)) - np.interp(y, *zip(*ROUND))
    band = np.clip((z - 1.588) / 0.008, 0, 1) * np.clip((1.634 - z) / 0.012, 0, 1) * (position[:, 0] > 0.12)
    share = band * np.clip((0.078 - y) / 0.006, 0, 1)
    moved[:, 0] += np.minimum(forehead - moved[:, 0], 0) * share        # only ever pushes back
    moved = relax(body, moved, band * np.clip((y - 0.030) / 0.010, 0, 1) * np.clip((0.084 - y) / 0.006, 0, 1))
    into = np.array(body.matrix_world.inverted())
    body.data.vertices.foreach_set("co", (moved @ into[:3, :3].T + into[:3, 3]).astype(np.float32).ravel())
    body.data.update()
    return moved


def main():
    out_dir = dress.option("--out", OUT)
    os.makedirs(out_dir, exist_ok=True)
    texels = flat_maps(out_dir)
    body, rig, position = load()
    before = np.empty(len(body.data.loops) * 3, np.float32)
    body.data.loops.foreach_get("normal", before)
    moved = reshape(body, position)
    fresh_normals(body, before.reshape(-1, 3), np.abs(moved - position).max(1) > 1e-5)
    wrap(body, moved)
    body.name = body.data.name = BODY
    dress.export(os.path.join(out_dir, "HeroineDrawnFace.fbx"), (body,), rig)
    count = int((np.abs(moved - position).max(1) > 1e-4).sum())
    print(f"[face] {texels} face texels, {count} of {len(position)} points moved")


if __name__ == "__main__":
    main()
