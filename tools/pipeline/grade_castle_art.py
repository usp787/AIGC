# /// script
# requires-python = ">=3.11"
# dependencies = ["numpy>=2", "opencv-python-headless>=4.10"]
# ///
"""Give the castle pictures by Gemini the gold, red and black of the chosen hall by GPT.

Gemini paints the same subjects greyer: its gold has half the saturation and its black is lifted. The drawing is fine, so
only the colours change. Every picture is split by hue into gold, red and the rest. In gold and red, lightness and
saturation get the distribution that they have in the hall, and the hue follows the lightness as it does there: its gold
is orange in the shadows and yellow in the light. The rest gets a curve, because white marble or grey stone must
not turn into the black marble of the hall. Pure white stays, so the pictures can still be cut out.

Reads scratch/art-demo/castle/, with i1b-grand-hall.png as the model, and writes the results to its folder graded/.

Run from the repository root:
    uv run tools/pipeline/grade_castle_art.py
"""

from pathlib import Path

import cv2
import numpy as np

CASTLE = Path(__file__).resolve().parents[2] / "scratch" / "art-demo" / "castle"
OUT = CASTLE / "graded"
HALL = "i1b-grand-hall.png"
QUANTILES = np.linspace(0.02, 0.98, 33)

# Per picture: how far gold and red move to the hall, the curve of the rest as (lightness before, after) from 0 to 100,
# how much the saturation of the rest is multiplied, and how far its tint moves to the warm black of the hall.
BLACK = ((0, 0), (7, 2.5), (14, 7), (26, 15), (45, 34), (70, 64), (100, 100))
STONE = ((0, 0), (12, 5), (25, 14), (42, 33), (65, 66), (85, 90), (100, 100))
SETTINGS = {
    "i2b-gallery": (0.9, 0.9, BLACK, 1.0, 0.8),
    "i7-saint": (0.9, 0.0, ((0, 0), (15, 6), (30, 20), (55, 50), (80, 82), (100, 100)), 1.25, 0.0),
    "i9-carpet": (0.8, 0.55, BLACK, 1.0, 0.0),
    "i8-relic": (0.9, 0.0, ((0, 0), (20, 10), (50, 46), (85, 85), (100, 100)), 1.1, 0.0),
    "e3b-great-gate": (0.85, 0.0, STONE, 1.9, 0.0),
    "i3-chapel": (0.9, 0.0, STONE, 1.7, 0.0),
}


def smooth(low, high, x):
    t = np.clip((x - low) / (high - low), 0, 1)
    return t * t * (3 - 2 * t)


def read(name):
    path = CASTLE / name if "." in name else CASTLE / f"{name}.jpeg"
    return cv2.imread(str(path)).astype(np.float32) / 255


def split(picture):
    """Lightness, saturation, hue in degrees, and how much every pixel belongs to gold and to red."""
    lab = cv2.cvtColor(picture, cv2.COLOR_BGR2Lab)
    # The blur keeps the noise of the JPEG out of the choice, not out of the picture.
    soft = cv2.GaussianBlur(lab, (0, 0), 1.2)
    saturation, hue = np.hypot(soft[..., 1], soft[..., 2]), np.degrees(np.arctan2(soft[..., 2], soft[..., 1]))
    # Dark gold has little saturation, so it counts in relation to the lightness.
    strong = smooth(0.28, 0.6, saturation / (soft[..., 0] + 8)) * smooth(3, 8, saturation)
    gold = strong * smooth(46, 56, hue) * (1 - smooth(108, 122, hue))
    red = strong * (1 - smooth(46, 56, hue)) * smooth(-40, -20, hue)
    return lab[..., 0], np.hypot(lab[..., 1], lab[..., 2]), np.degrees(np.arctan2(lab[..., 2], lab[..., 1])), gold, red


def distribution(values, weights):
    order = np.argsort(values, axis=None)
    total = np.cumsum(weights.ravel()[order])
    return np.interp(QUANTILES * total[-1], total, values.ravel()[order])


def hues(light, hue, weights):
    """The mean hue, or another value, at each lightness from 0 to 100 in steps of 5."""
    steps = np.arange(0, 101, 5)
    near = [weights * np.exp(-(((light - step) / 5) ** 2)) for step in steps]
    return steps, np.array([np.average(hue, weights=share + 1e-9) for share in near])


def move(values, before, after):
    """The values with the distribution of the hall. Beyond the measured ends the step stays the same."""
    before = np.maximum.accumulate(before + np.arange(len(before)) * 1e-4)
    result = np.interp(values, before, after)
    return result + np.minimum(values - before[0], 0) * (after[0] / max(before[0], 1)) + np.maximum(values - before[-1], 0)


def grade(picture, model, gold_strength, red_strength, curve, boost, warm):
    light, saturation, hue, gold, red = split(picture)
    x, y = zip(*curve)
    new_light, new_saturation, turn = np.interp(light, x, y), saturation * boost, np.zeros_like(hue)
    for mask, strength, (wanted_light, wanted_saturation, (steps, wanted_hue)) in ((gold, gold_strength, model["gold"]), (red, red_strength, model["red"])):
        if strength == 0 or mask.sum() < 500:
            continue
        share = mask * strength
        shifted_light = move(light, distribution(light, mask), wanted_light)
        shifted_saturation = move(saturation, distribution(saturation, mask), wanted_saturation)
        new_light += (shifted_light - new_light) * share
        new_saturation += (shifted_saturation - new_saturation) * share
        # A third of the painted differences in hue stays.
        own = np.average(hue, weights=mask)
        turn += (np.interp(shifted_light, steps, wanted_hue) + (hue - own) / 3 - hue) * share
    angle = np.radians(hue + turn)
    a, b = new_saturation * np.cos(angle), new_saturation * np.sin(angle)
    rest = np.clip(1 - gold - red, 0, 1) * warm
    a, b = a + (np.interp(new_light, *model["black"][0]) - a) * rest, b + (np.interp(new_light, *model["black"][1]) - b) * rest
    paper = smooth(93, 98, light) * (1 - smooth(3, 7, saturation))
    lab = np.stack([np.clip(new_light + (light - new_light) * paper, 0, 100), a * (1 - paper), b * (1 - paper)], -1).astype(np.float32)
    return np.clip(cv2.cvtColor(lab, cv2.COLOR_Lab2BGR), 0, 1)


def main():
    OUT.mkdir(exist_ok=True)
    light, saturation, hue, gold, red = split(read(HALL))
    # The flames are no gold, and the wall around them glows orange.
    flames = (light > 90).astype(np.float32)
    gold, red = gold * (1 - cv2.dilate(flames, np.ones((25, 25)))), red * (1 - cv2.dilate(flames, np.ones((91, 91))))
    model = {name: (distribution(light, mask), distribution(saturation, mask), hues(light, hue, mask)) for name, mask in (("gold", gold), ("red", red))}
    black, angle = np.clip(1 - gold - red, 0, 1) * (light < 45) * (1 - cv2.dilate(flames, np.ones((91, 91)))), np.radians(hue)
    model["black"] = hues(light, saturation * np.cos(angle), black), hues(light, saturation * np.sin(angle), black)
    for name, settings in SETTINGS.items():
        result = grade(read(name), model, *settings)
        cv2.imwrite(str(OUT / f"{name}.png"), (result * 255).round().astype(np.uint8))
        print(name)


if __name__ == "__main__":
    main()
