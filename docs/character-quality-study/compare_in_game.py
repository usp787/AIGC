"""Compares the sculpt look and the illustrated look in the game: one figure and the separation numbers.

Needs Pillow, numpy and the local captures of HeroineCaptureTests.Capture3SculptAndIllustratedLooks.
  python docs/character-quality-study/compare_in_game.py <out_dir>
Her pixels are those that change when she is hidden. Pixels that match the forest closely are missed, and the darker
sculpt look has more of them, so the numbers flatter that look a little. The feet are left out, because her cast shadow
changes the ground beside them.
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont, ImageOps

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
CAPTURES = os.path.join(REPO, "game", "Recordings", "Phase3F-Illustrated")
LOOKS = (("sculpt", "Heroine sculpt (AI)"), ("illustrated", "Illustrated (AI)"))
# Top-left corner of each 480 x 300 crop, and the box around her in the full frame. The lunge has no box: the blade
# trail covers part of her.
SHOTS = (("01_idle", (720, 490), (860, 540, 1040, 733)), ("05_campfire", (560, 490), (660, 540, 840, 733)),
         ("08_lunge", (720, 490), None))


def frame(name):
    return Image.open(os.path.join(CAPTURES, name + ".png")).convert("RGB")


def lab(image):
    a = np.asarray(image).astype(float) / 255
    a = np.where(a <= 0.04045, a / 12.92, ((a + 0.055) / 1.055) ** 2.4)
    m = np.array([[0.4124, 0.3576, 0.1805], [0.2126, 0.7152, 0.0722], [0.0193, 0.1192, 0.9505]])
    x = a @ m.T / np.array([0.9505, 1.0, 1.089])
    f = np.where(x > 0.008856, np.cbrt(x), 7.787 * x + 16 / 116)
    return np.stack([116 * f[..., 1] - 16, 500 * (f[..., 0] - f[..., 1]), 200 * (f[..., 1] - f[..., 2])], -1)


def report(shot, look, box):
    """Compares her pixels with the mean colour of a 10 px ring around her (CIE76), as compare.py does."""
    seen, empty = frame(f"{shot}_{look}").crop(box), frame(f"{shot}_{look}_empty").crop(box)
    changed = np.abs(np.asarray(seen).astype(int) - np.asarray(empty).astype(int)).sum(2) > 18
    mask = Image.fromarray((changed * 255).astype("uint8")).filter(ImageFilter.MinFilter(3)).filter(ImageFilter.MaxFilter(3))
    ring = (np.asarray(mask.filter(ImageFilter.MaxFilter(25))) > 0) & ~(np.asarray(mask.filter(ImageFilter.MaxFilter(5))) > 0)
    colours, her = lab(seen), np.asarray(mask) > 0
    around = colours[ring].mean(0)
    distance = np.linalg.norm(colours[her] - around, axis=1)
    print(f"{shot:12s} {look:12s} pixels {her.sum():6d}  L* her {colours[her][:, 0].mean():5.1f} around {around[0]:5.1f}  "
          f"median distance {np.median(distance):5.1f}  within 15: {(distance < 15).mean():.0%}")


def main():
    w, h, gap, top = 480, 300, 5, 30
    figure = Image.new("RGB", (3 * w + 2 * gap, top + len(SHOTS) * (h + gap)), (18, 18, 22))
    draw = ImageDraw.Draw(figure)
    for column, title in enumerate([name for _, name in LOOKS] + ["Illustrated (AI), greyscale"]):
        draw.text((column * (w + gap) + 7, 5), title, (230, 230, 230), ImageFont.load_default(17))
    for row, (shot, (x, y), box) in enumerate(SHOTS):
        cells = [frame(f"{shot}_{look}").crop((x, y, x + w, y + h)) for look, _ in LOOKS]
        cells.append(ImageOps.grayscale(cells[1]).convert("RGB"))
        for column, cell in enumerate(cells):
            figure.paste(cell, (column * (w + gap), top + row * (h + gap)))
        if box:
            for look, _ in LOOKS:
                report(shot, look, box)
    figure.save(os.path.join(sys.argv[1], "looks-in-game.png"), optimize=True)


main()
