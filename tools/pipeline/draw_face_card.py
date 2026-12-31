"""Draws the heroine's face card: forelocks, brows, eyes and mouth on a transparent picture that the game lays over her head.

Run from the repository root with Pillow and NumPy:
  uv run --with pillow --with numpy python tools/pipeline/draw_face_card.py [--expression neutral] [--out <file>]

Writes game/Assets/_Project/Forest/Heroine/DrawnFace/HeroineFaceCard.png. The card wraps around the front of the head: 150
degrees from edge to edge and from 1.49 to 1.69 m above the ground, see wrap() in tools/blender/face_heroine.py. All sizes
here are millimetres on her skin. The drawing is a placeholder: any picture on the same frame can replace it, for example
one that follows an approved portrait. A second run writes the same pixels.
"""
import argparse
import os

import numpy as np
from PIL import Image, ImageChops, ImageDraw

REPO = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
OUT = os.path.join(REPO, "game", "Assets", "_Project", "Forest", "Heroine", "DrawnFace", "HeroineFaceCard.png")
SIZE, OVER = 1024, 3
RADIUS = 83.0                       # mm from the axis of the card to the skin beside the eyes
WIDE = np.radians(150) * RADIUS     # mm across
LOW, TALL = 1490.0, 200.0           # mm, lowest edge and height
EYE = (40.0, 1581.0)                # mm along the face from its middle, mm above the ground
EYE_SIZE = 1.18
MOUTH_Z = 1534.0
# The lower edge of her forelocks, from the parting to the temple. They hang a little below the hairline painted on the head,
# HAIRLINE in tools/blender/face_heroine.py. Keep the two together.
LOCKS = ((0.0, 1663.0), (9.0, 1660.0), (22.0, 1651.0), (36.0, 1636.0), (50.0, 1618.0), (61.0, 1601.0), (69.0, 1585.0), (76.0, 1571.0),
         (84.0, 1566.0), (96.0, 1558.0), (110.0, 1540.0))
FULL, FADE = 14.0, 12.0             # mm above that edge up to which the locks cover the painted hair, and over which they fade out

LINE = (52, 24, 26, 255)
BROW = (74, 34, 28, 255)
WHITE = (232, 218, 204, 255)
# Dark and large, because the whole eye is about four pixels wide in the usual view.
IRIS_TOP, IRIS_LOW = (30, 50, 46, 255), (88, 130, 100, 255)
GLINT = (255, 252, 244, 255)
MOUTH = (128, 58, 54, 255)
LIP = (188, 104, 92, 150)
NOSE = (178, 108, 90, 210)
# The lit hair of paint_heroine_regions.py in sRGB, with a darker and a copper strand.
HAIR, STRAND, COPPER = (152, 82, 50), (108, 50, 34, 200), (190, 106, 62, 210)

# Eyes: top and bottom open the lids, tilt raises the outer corner in mm. Brows: inner and outer raise their ends in mm.
EXPRESSIONS = {
    "neutral": ({}, {}, {}),
    "angry": (dict(top=0.72, bottom=0.85, tilt=2.0), dict(inner=-9.0, outer=1.0), dict(corner=-2.5, half=9.0)),
    "startled": (dict(top=1.22, bottom=1.12), dict(inner=5.0, outer=4.0), dict(half=6.0, open_by=7.0)),
    "soft": (dict(top=0.8, bottom=0.9, tilt=-1.0), dict(inner=3.0), dict(corner=3.0, half=12.0)),
}


def curve(points, steps=40):
    """A smooth line through the points (Catmull-Rom)."""
    p = np.array([points[0], *points, points[-1]], float)
    out = []
    for a, b, c, d in zip(p[:-3], p[1:-2], p[2:-1], p[3:]):
        for t in np.linspace(0, 1, steps, endpoint=False):
            out.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t ** 2 + (3 * b - a - 3 * c + d) * t ** 3))
    return np.array([*out, p[-1]])


class Card:
    """Draws both halves of a face at once. x grows away from the middle of the face."""

    def __init__(self):
        self.image = Image.new("RGBA", (SIZE * OVER, SIZE * OVER), (0, 0, 0, 0))

    def pixels(self, points, side):
        p = np.asarray(points, float)
        return [((0.5 + side * x / WIDE) * SIZE * OVER, (1 - (z - LOW) / TALL) * SIZE * OVER) for x, z in p]

    def fill(self, points, colour, clip=None):
        for side in (-1, 1):
            layer = Image.new("RGBA", self.image.size, (0, 0, 0, 0))
            ImageDraw.Draw(layer).polygon(self.pixels(points, side), fill=colour)
            if clip is not None:
                mask = Image.new("L", self.image.size, 0)
                ImageDraw.Draw(mask).polygon(self.pixels(clip, side), fill=255)
                layer.putalpha(ImageChops.multiply(layer.getchannel("A"), mask))
            self.image.alpha_composite(layer)

    def stroke(self, points, widths, colour):
        """A tapered line. widths gives its thickness in mm along the way."""
        c = curve(points)
        w = np.interp(np.linspace(0, 1, len(c)), np.linspace(0, 1, len(widths)), widths)[:, None] / 2
        along = np.gradient(c, axis=0)
        normal = np.stack([-along[:, 1], along[:, 0]], 1) / np.maximum(np.linalg.norm(along, axis=1), 1e-6)[:, None]
        self.fill(np.concatenate([c + normal * w, (c - normal * w)[::-1]]), colour)

    def hair(self):
        """The forelocks: everything above LOCKS, fading into the hair on the head, with an ink line below and a few strands."""
        px = np.arange(SIZE * OVER)
        x = np.abs((px + 0.5) / (SIZE * OVER) - 0.5) * WIDE
        z = LOW + TALL * (1 - (px + 0.5) / (SIZE * OVER))
        edge = curve(LOCKS)
        above = z[:, None] - np.interp(x, edge[:, 0], edge[:, 1])[None, :]
        cover = np.clip((FULL + FADE - above) / FADE, 0, 1) * (above > 0)
        layer = np.empty((*cover.shape, 4), np.uint8)
        layer[:, :, :3], layer[:, :, 3] = HAIR, (cover * 255).astype(np.uint8)
        self.image.alpha_composite(Image.fromarray(layer, "RGBA"))
        for along, up, colour in ((5.0, 5.0, STRAND), (18.0, 7.0, COPPER), (34.0, 5.5, STRAND), (50.0, 7.0, COPPER)):
            part = edge[(edge[:, 0] > along) & (edge[:, 0] < along + 34)][::8]
            self.stroke(part + [0, up], (0.3, 1.6, 0.3), colour)
        self.stroke([p for p in LOCKS if p[0] < 80], (0.8, 1.3, 1.5, 1.2, 0.9), LINE)
        # One loose lock hangs in front of each ear, and one on each side of the parting ends above the brow.
        self.stroke([(71, 1592), (80, 1562), (88, 1535), (89, 1512)], (8.0, 9.0, 6.5, 0.6), LINE)
        self.stroke([(71, 1595), (80, 1563), (88, 1535), (89, 1516)], (6.0, 6.8, 4.6, 0.3), (*HAIR, 255))
        self.stroke([(72, 1590), (81, 1560), (88, 1535)], (0.4, 1.7, 0.3), COPPER)
        self.stroke([(6, 1662), (15, 1644), (20, 1628), (20, 1617)], (5.5, 5.0, 3.4, 0.5), LINE)
        self.stroke([(6, 1663), (15, 1645), (20, 1629), (20, 1620)], (3.6, 3.2, 1.8, 0.2), (*HAIR, 255))

    def ellipse(self, x, z, rx, rz, colour, clip=None):
        a = np.linspace(0, 2 * np.pi, 60)
        self.fill(np.stack([x + np.cos(a) * rx, z + np.sin(a) * rz], 1), colour, clip)

    def save(self, path):
        os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
        self.image.resize((SIZE, SIZE), Image.LANCZOS).save(path)


def eye(card, top=1.0, bottom=1.0, tilt=0.0):
    def place(*points):
        return [(EYE[0] + x * EYE_SIZE, EYE[1] + z * EYE_SIZE) for x, z in points]

    def ellipse(x, z, rx, rz, colour):
        card.ellipse(*place((x, z))[0], rx * EYE_SIZE, rz * EYE_SIZE, colour, shape)

    inner, outer = (-16, -3), (17, 1 + tilt)
    lid = [inner, (-9, 7 * top), (3, 10 * top + tilt * 0.3), (13, 6 * top + tilt * 0.8)]
    shape = np.concatenate([curve(place(*lid, outer)), curve(place(outer, (9, -8 * bottom), (-4, -9 * bottom), inner))])
    card.fill(shape, WHITE)
    ellipse(1, 0.5, 10.4, 11.4, IRIS_TOP)
    ellipse(1, -3.8, 8.0, 5.6, IRIS_LOW)
    ellipse(1, 0.8, 4.0, 5.2, LINE)
    ellipse(-2.2, 4.6, 2.3, 2.6, GLINT)
    card.stroke(place(*lid, (21, 3 + tilt)), (1.8, 4.6, 6.0, 5.8, 0.8), LINE)
    card.stroke(place(outer, (9, -8 * bottom), (-1, -9 * bottom)), (2.0, 1.5, 0.4), LINE)


def brow(card, inner=0.0, outer=0.0):
    x, z = EYE
    card.stroke([(x - 19, z + 20 + inner), (x - 3, z + 25 + (inner + outer) / 2), (x + 21, z + 18 + outer)], (4.8, 4.4, 0.8), BROW)


def mouth(card, corner=0.0, half=11.0, open_by=0.0):
    z = MOUTH_Z
    if open_by:
        card.fill(curve([(0, z + 1), (half * 0.7, z + 1), (half, z - 1), (half * 0.6, z - open_by), (0, z - open_by - 1)]), MOUTH)
    card.stroke([(0, z), (half * 0.6, z + 0.4), (half, z + corner)], (1.8, 2.0, 0.8), MOUTH)
    if not open_by:
        card.stroke([(0, z - 5), (half * 0.5, z - 4.4)], (2.6, 0.6), LIP)


def nose(card):
    """Only the shadow under its tip. From the side the shape of the head shows it."""
    card.stroke([(0, 1550.5), (3.2, 1551.0), (5.2, 1553.0)], (1.5, 1.3, 0.3), NOSE)


def draw(expression):
    lids, brows, lips = EXPRESSIONS[expression]
    card = Card()
    card.hair()
    nose(card)
    eye(card, **lids)
    brow(card, **brows)
    mouth(card, **lips)
    return card


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--expression", choices=EXPRESSIONS, default="neutral")
    parser.add_argument("--out", default=OUT)
    options = parser.parse_args()
    draw(options.expression).save(options.out)
    print(f"[face card] {options.expression} -> {options.out}")
