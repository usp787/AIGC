# /// script
# requires-python = ">=3.11"
# dependencies = ["numpy>=2", "opencv-python-headless>=4.10"]
# ///
"""Turn the painted castle sky (prompt E2) into the violet, red and yellow sky of a thermal camera.

A thermal picture has one value per pixel, its heat, and a fixed row of colours for it. So the brightness of the painted
clouds becomes the heat and the colours come from PALETTE, which was read off the earlier concept
scratch/art-demo/selection-01/04-castle-Astra-v2.png. The painting gives the shapes and the brushwork only.

Reads scratch/art-demo/castle/e2-sky.jpeg and writes beside it:

    e2-sky-heat.png      the heat, grey. With the palette in a shader, the sky can move or change its contrast in the game.
    e2-sky-thermal.png   the finished sky
    e2-sky-compare.png   for review: the painting, the result and the result behind the castle of prompt E1

Run from the repository root:
    uv run tools/pipeline/build_castle_sky.py
"""

from pathlib import Path

import cv2
import numpy as np

CASTLE = Path(__file__).resolve().parents[2] / "scratch" / "art-demo" / "castle"

# Heat from 0 to 1 and its colour (red, green, blue). Violet, red and yellow take about a third each.
PALETTE = [(0.00, 34, 0, 78), (0.12, 66, 1, 120), (0.24, 98, 2, 138), (0.32, 130, 6, 116), (0.39, 170, 12, 82),
           (0.47, 207, 22, 50), (0.56, 236, 40, 26), (0.65, 250, 80, 10), (0.74, 253, 128, 3), (0.83, 254, 170, 1),
           (0.92, 255, 208, 4), (1.00, 255, 236, 60)]
# How much of the slow change in brightness across the picture is taken out. The painting is brightest in the middle,
# which looks like a sunset. 0 keeps that, 1 spreads the heat evenly.
SPREAD = 0.8
# Down the picture, as shares of its height: where the clouds begin to cool, and where only mist is left.
COOLS, MIST = 0.55, 0.77


def smooth(low, high, x):
    t = np.clip((x - low) / (high - low), 0, 1)
    return t * t * (3 - 2 * t)


def heat_of(sky):
    """The heat of every pixel, spread evenly over the clouds."""
    height, width = sky.shape[:2]
    light = (sky @ np.array([0.45, 0.5, 0.05])).astype(np.float32)
    clouds = int(height * COOLS)
    # The slow part comes from the clouds alone, so the pale mist does not darken their lower edge.
    known = np.zeros_like(light)
    known[:clouds] = 1
    sigma = width * 0.085
    slow = cv2.GaussianBlur(light * known, (0, 0), sigma) / np.maximum(cv2.GaussianBlur(known, (0, 0), sigma), 1e-3)
    light = light - SPREAD * (slow - slow[:clouds].mean())
    order = np.sort(light[:clouds], axis=None)
    heat = np.interp(light, order, np.linspace(0, 1, order.size))
    y = np.linspace(0, 1, height)[:, None]
    # The clouds cool to violet before they sink into the mist. Yellow mixed with lavender would turn olive.
    return heat * (1 - 0.88 * smooth(COOLS - 0.06, MIST - 0.05, y))


def colour(heat):
    stops = np.array(PALETTE, float)
    return np.stack([np.interp(heat, stops[:, 0], stops[:, c]) for c in (1, 2, 3)], -1)


def finish(sky, heat):
    """The coloured clouds over the painted mist, which keeps its own brushwork and only gets a little more violet."""
    y = np.linspace(0, 1, sky.shape[0])[:, None, None]
    mist = sky * np.array([0.93, 0.88, 1.03])
    return colour(heat) * (1 - smooth(COOLS + 0.02, MIST, y)) + mist * smooth(COOLS + 0.02, MIST, y)


def main():
    sky = cv2.cvtColor(cv2.imread(str(CASTLE / "e2-sky.jpeg")), cv2.COLOR_BGR2RGB).astype(float)
    heat = heat_of(sky)
    result = finish(sky, heat).clip(0, 255)
    save("e2-sky-heat.png", np.repeat((heat * 255)[..., None], 3, -1))
    save("e2-sky-thermal.png", result)

    castle = cv2.cvtColor(cv2.imread(str(CASTLE / "e1-castle.jpeg")), cv2.COLOR_BGR2RGB)
    castle = cv2.resize(castle, None, fx=sky.shape[0] / castle.shape[0], fy=sky.shape[0] / castle.shape[0], interpolation=cv2.INTER_AREA).astype(float)
    solid = np.clip((238 - castle.min(-1, keepdims=True)) / 40, 0, 1)
    scene = result.copy()
    right = scene[:, -castle.shape[1]:]
    right[:] = right * (1 - solid) + castle * solid
    sheet = np.concatenate([sky, result, scene])
    save("e2-sky-compare.png", cv2.resize(sheet, None, fx=0.5, fy=0.5, interpolation=cv2.INTER_AREA))
    share = [((heat[: int(sky.shape[0] * 0.5)] >= a) & (heat[: int(sky.shape[0] * 0.5)] < b)).mean() for a, b in ((0, 0.33), (0.33, 0.67), (0.67, 1.01))]
    print("violet, red, yellow:", " ".join(f"{s:.0%}" for s in share))


def save(name, picture):
    cv2.imwrite(str(CASTLE / name), cv2.cvtColor(picture.clip(0, 255).round().astype(np.uint8), cv2.COLOR_RGB2BGR))


if __name__ == "__main__":
    main()
