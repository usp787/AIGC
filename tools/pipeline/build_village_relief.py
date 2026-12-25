# /// script
# requires-python = ">=3.11"
# dependencies = ["numpy>=2", "opencv-python-headless>=4.10"]
# ///
"""Derive the maps that let the painted village take light.

Reads the layers in game/Assets/_Project/Village/ and writes to its Stage folder:

    StreetRelief.png    for StreetFront.png, 8192 x 1024
    ForgeRelief.png     for Forge.png, 1024 x 1024
    CobblesRelief.png   for StreetCobbles.png, 1024 x 1024, repeats like its source

Red and green hold the slope of the surface to the right and up, 0.5 is flat. It is read off the brushwork: the painter
drew joints, planks and tiles with dark lines, so dark lines are taken for grooves. Blue is how much a pixel shines by
itself: window panes, lanterns, the rose window and the lit rooms behind both doors. In CobblesRelief.png blue is the
height of the stone.

The sizes are powers of two, so that Unity can compress the maps. They cover the same area as their source.

The coordinates below are read off the joined painting, as in build_village_backdrop.py. New takes need new numbers.

Run from the repository root:
    uv run tools/pipeline/build_village_relief.py
"""

from pathlib import Path

import cv2
import numpy as np

VILLAGE = Path(__file__).resolve().parents[2] / "game" / "Assets" / "_Project" / "Village"
OUTPUT = VILLAGE / "Stage"

# Panes as left, top, right, bottom and strength.
PANES = [
    (1226, 570, 1386, 676, 0.85), (1854, 570, 2012, 676, 0.85),     # Tavern, upper floor
    (1228, 890, 1404, 1004, 1.0), (1828, 890, 2006, 1004, 1.0),     # Tavern, ground floor
    (6620, 804, 6674, 940, 0.7),                                    # Church, side window
]
ROSE = (6954, 642, 72, 0.65)                                        # Middle, radius and strength
LANTERNS = [(1040, 868), (1755, 922), (2195, 866), (7823, 838), (8354, 838)]
LANTERN_SIZE = 27
# The rooms behind the open doors. The closed leaves cover them.
DOORWAYS = [
    ([(1598, 890), (1683, 886), (1683, 1096), (1598, 1090)], 0.55),
    ([(6905, 900), (6915, 850), (6953, 812), (6992, 850), (7003, 900), (7003, 1040), (6905, 1040)], 0.6),
]


def load(name):
    data = np.fromfile(VILLAGE / name, np.uint8)
    return cv2.imdecode(data, cv2.IMREAD_UNCHANGED).astype(np.float32)


def save(name, red, green, blue):
    out = np.clip(np.dstack([blue, green, red]) * 255 + 0.5, 0, 255).astype(np.uint8)
    cv2.imencode(".png", out)[1].tofile(OUTPUT / name)
    print(f"[village] wrote Stage/{name} {out.shape[1]}x{out.shape[0]}")


def luma(img):
    return img[..., :3] @ np.array([0.114, 0.587, 0.299], np.float32) / 255


def ease(t):
    t = np.clip(t, 0, 1)
    return t * t * (3 - 2 * t)


def relief(light, scale=1.0):
    """Height read off the brushwork. Slow changes in tone are painted light, so they do not count."""
    blur = lambda sigma: cv2.GaussianBlur(light, (0, 0), sigma * scale)
    fine, broad = blur(1.4) - blur(7), blur(4) - blur(22)
    return np.clip(fine, -0.25, 0.12) * 1.0 + np.clip(broad, -0.2, 0.15) * 1.4


def stones(img):
    """Height of the cobbles. A stone is grey and the earth between is brown. Every stone is a dome with a little of its
    brushwork on top."""
    brown = cv2.GaussianBlur(img[..., 2] - img[..., 0], (0, 0), 2)
    grey = ((brown < 22) & (cv2.GaussianBlur(luma(img), (0, 0), 1.5) > 0.3)).astype(np.uint8)
    disc = lambda size: cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (size, size))
    grey = cv2.morphologyEx(cv2.morphologyEx(grey, cv2.MORPH_CLOSE, disc(9)), cv2.MORPH_OPEN, disc(13))
    outlines, _ = cv2.findContours(grey, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
    cv2.drawContours(grey, outlines, -1, 1, cv2.FILLED)     # No dents where moss colours a stone.
    inside = np.clip(cv2.distanceTransform(grey, cv2.DIST_L2, 5) / 24, 0, 1)
    dome = cv2.GaussianBlur(1 - (1 - inside) ** 2, (0, 0), 2.5)
    return dome + relief(luma(img), 1.6) * 0.8


def slopes(height, strength):
    """The surface leans away from where it rises, so a stone's right flank faces right."""
    right = -cv2.Sobel(height, cv2.CV_32F, 1, 0, ksize=3) / 8 * strength
    up = cv2.Sobel(height, cv2.CV_32F, 0, 1, ksize=3) / 8 * strength
    length = np.sqrt(1 + right * right + up * up)
    return right / length, up / length


def fit(channel, size):
    return cv2.resize(channel, size, interpolation=cv2.INTER_AREA)


def shining(img):
    """Warm and bright paint inside the panes, lanterns and doorways."""
    h, w = img.shape[:2]
    where = np.zeros((h, w), np.float32)
    for x0, y0, x1, y1, strength in PANES:
        where[y0:y1, x0:x1] = strength
    x, y, r, strength = ROSE
    cv2.circle(where, (x, y), r, strength, -1)
    for x, y in LANTERNS:
        cv2.circle(where, (x, y), LANTERN_SIZE, 1.0, -1)
    for points, strength in DOORWAYS:
        cv2.fillPoly(where, [np.array(points, np.int32)], strength)
    where = cv2.GaussianBlur(where, (0, 0), 2)
    warm = ease((img[..., 2] - img[..., 0] - 35) / 70)
    return where * warm * ease((luma(img) - 0.22) / 0.38)


def main():
    OUTPUT.mkdir(exist_ok=True)

    front = load("StreetFront.png")
    own = shining(front)
    # Light comes from the panes, so their leads need no relief.
    right, up = slopes(relief(luma(front)) * (1 - own), 26)
    size = (8192, 1024)
    save("StreetRelief.png", fit(right, size) * 0.5 + 0.5, fit(up, size) * 0.5 + 0.5, fit(own, size))

    forge = load("Forge.png")
    right, up = slopes(relief(luma(forge)), 26)
    size = (1024, 1024)
    save("ForgeRelief.png", fit(right, size) * 0.5 + 0.5, fit(up, size) * 0.5 + 0.5, np.zeros(size[::-1], np.float32))

    pad = 128
    height = stones(np.pad(load("StreetCobbles.png"), ((pad, pad), (pad, pad), (0, 0)), mode="wrap"))
    right, up = slopes(height, 9)
    inner = (slice(pad, -pad), slice(pad, -pad))
    save("CobblesRelief.png", right[inner] * 0.5 + 0.5, up[inner] * 0.5 + 0.5, np.clip(height[inner], 0, 1))


if __name__ == "__main__":
    main()
