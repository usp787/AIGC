"""Derive an atlas of grass clumps from the Astra verge strip for the ForestHeroine edge grass pass.

Reads game/Assets/_Project/Forest/Astra/Verge.png (forest-astra-01, left untouched) and writes
game/Assets/_Project/Forest/Stage/EdgeTufts.png: a 2048x1024 RGBA atlas of 4 x 2 cells of 512 px.

Each cell holds one 496 x 448 px window of the strip at its original pixel scale: ferns on top, the moss band
in the middle and hanging roots or ivy below. A noisy elliptical mask multiplies the source alpha, so a clump has
rounded, ragged sides instead of the straight cuts of a rectangular crop. Many short, overlapping clumps then break
up the long horizontal lines that a single strip leaves at the road and ledge edges. The bottom row (cells 0-3)
holds tall fern and grass clumps, the top row (cells 4-7) low moss clumps, two of them with hanging ivy.

Run from the repository root:
    "C:/Program Files/Blender Foundation/Blender 5.3/blender.exe" -b --factory-startup --python tools/pipeline/build_edge_tufts.py
Optional: -- --preview <png> also writes a copy over a grey background for review.
"""

import math
import os
import sys

import bpy
import numpy as np

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SOURCE = os.path.join(REPO, "game", "Assets", "_Project", "Forest", "Astra", "Verge.png")
OUTPUT = os.path.join(REPO, "game", "Assets", "_Project", "Forest", "Stage", "EdgeTufts.png")

CELL = 512
GUTTER = 8
CROP_W, CROP_H = 496, 448
ROW0 = 137  # Source row (from the bottom) at the clump's foot: v = 0.189, below the lowest roots.

# (source centre column, mask seed, horizontal semi-axis, vertical centre, semi-axis above, semi-axis below)
# The centres follow the dense fern and grass groups and the two ivy curtains of the strip. Tall clumps keep every
# frond. Low clumps end in a dome at t = 0.72, so a card cropped there shows no cut blades.
CLUMPS = [
    (190, 11, 0.94, 0.50, 0.56, 0.52),   # 0: broad grass tuft with a fern
    (420, 23, 0.92, 0.50, 0.56, 0.52),   # 1: fern over a short ivy curtain
    (1300, 37, 0.93, 0.50, 0.56, 0.52),  # 2: upright grass tuft
    (1610, 41, 0.95, 0.50, 0.56, 0.52),  # 3: large fern
    (790, 53, 0.92, 0.50, 0.22, 0.50),   # 4: low moss with fallen leaves
    (1060, 67, 0.90, 0.50, 0.22, 0.50),  # 5: moss bank with stones
    (1790, 79, 0.94, 0.50, 0.22, 0.54),  # 6: moss mound with a long ivy curtain
    (1965, 83, 0.92, 0.50, 0.22, 0.52),  # 7: grass and leaves over roots
]
LOW_TOP = 0.72


def load_rgba(path):
    if not os.path.isfile(path):
        raise FileNotFoundError(f"Missing source image: {path}")
    img = bpy.data.images.load(path, check_existing=False)
    w, h = img.size[0], img.size[1]
    arr = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(arr)
    bpy.data.images.remove(img)
    return arr.reshape((h, w, 4))


def save_png(arr, path):
    h, w, _ = arr.shape
    os.makedirs(os.path.dirname(path), exist_ok=True)
    img = bpy.data.images.new(os.path.basename(path), width=w, height=h, alpha=True)
    img.colorspace_settings.name = "sRGB"
    img.pixels.foreach_set(np.ascontiguousarray(arr, dtype=np.float32).ravel())
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)
    print(f"[tufts] wrote {os.path.relpath(path, REPO)} ({w}x{h})")


def value_noise(rng, cell):
    """Smooth value noise in [-1, 1] over the crop, with features about `cell` pixels wide."""
    ny, nx = CROP_H // cell + 2, CROP_W // cell + 2
    grid = rng.uniform(-1.0, 1.0, (ny, nx))
    gy, gx = np.arange(CROP_H) / cell, np.arange(CROP_W) / cell
    iy, ix = gy.astype(int), gx.astype(int)
    fy, fx = gy - iy, gx - ix
    fy, fx = fy * fy * (3 - 2 * fy), fx * fx * (3 - 2 * fx)
    top = grid[iy][:, ix] * (1 - fx) + grid[iy][:, ix + 1] * fx
    bottom = grid[iy + 1][:, ix] * (1 - fx) + grid[iy + 1][:, ix + 1] * fx
    return top * (1 - fy)[:, None] + bottom * fy[:, None]


def clump_mask(seed, a, c, b_up, b_down):
    """Noisy ellipse in crop space: s in [-1, 1] across, t in [0, 1] from the foot up."""
    rng = np.random.default_rng(seed)
    s = (np.arange(CROP_W) + 0.5) / CROP_W * 2.0 - 1.0
    t = (np.arange(CROP_H) + 0.5) / CROP_H
    S, T = np.meshgrid(s, t)
    x, y = S / a, (T - c) / np.where(T > c, b_up, b_down)
    radius = np.sqrt(x * x + y * y)
    angle = np.arctan2(y, x)
    edge = np.ones_like(angle)
    for freq, amp in ((3, 0.05), (5, 0.035), (9, 0.02)):
        edge += amp * np.sin(freq * angle + rng.uniform(0, 2 * math.pi))
    # Pixel-scale noise gives the cut the ragged texture of the moss rather than a trimmed curve.
    for cell, amp in ((40, 0.05), (16, 0.04), (6, 0.03), (3, 0.02)):
        edge += amp * value_noise(rng, cell)
    # A short feather keeps mip levels soft. The material clips at 0.42.
    return np.clip((edge - radius) / 0.035 + 0.5, 0.0, 1.0)


def main():
    src = load_rgba(SOURCE)
    h, w, _ = src.shape
    atlas = np.zeros((2 * CELL, 4 * CELL, 4), dtype=np.float32)
    for index, (centre, seed, a, c, b_up, b_down) in enumerate(CLUMPS):
        x0 = int(np.clip(centre - CROP_W // 2, 0, w - CROP_W))
        crop = src[ROW0:ROW0 + CROP_H, x0:x0 + CROP_W].copy()
        # Colour stays under the masked alpha, so mip levels and the importer's dilation see moss, not black.
        crop[..., 3] *= clump_mask(seed, a, c, b_up, b_down)
        col, row = index % 4, index // 4
        ox, oy = col * CELL + GUTTER, row * CELL + GUTTER
        atlas[oy:oy + CROP_H, ox:ox + CROP_W] = crop
        cover = float((crop[..., 3] > 0.42).mean())
        print(f"[tufts] cell {index}: source x {x0}-{x0 + CROP_W}, coverage {cover:.2f}")
    save_png(atlas, OUTPUT)

    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if "--preview" in argv:
        preview = argv[argv.index("--preview") + 1]
        grey = np.empty_like(atlas)
        grey[..., :3] = 0.32
        grey[..., 3] = 1.0
        alpha = (atlas[..., 3:4] > 0.42).astype(np.float32)
        grey[..., :3] = grey[..., :3] * (1 - alpha) + atlas[..., :3] * alpha
        save_png(grey, preview)


main()
