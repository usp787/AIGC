"""Builds the two comparison figures and the separation numbers for docs/character-quality-study.md.

Needs Pillow and numpy, the local captures in game/Recordings/Phase3D-Heroine and the renders of gap_test.py.
  python docs/character-quality-study/compare.py <render_dir> <out_dir>
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont, ImageOps

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
CAPTURES = os.path.join(REPO, "game", "Recordings", "Phase3D-Heroine")
RENDERS, OUT = sys.argv[1], sys.argv[2]
INK, TEXT = (18, 18, 22), (230, 230, 230)
# The heroine without her blade, traced by hand on the game's lunge frame. Pixels in the 480 x 300 crop.
TRACE = [(192, 118), (207, 114), (220, 124), (219, 140), (210, 150), (220, 158), (250, 155), (257, 158), (257, 173), (240, 176),
         (210, 168), (206, 188), (227, 190), (235, 213), (250, 243), (247, 248), (232, 245), (220, 213), (215, 208), (180, 220),
         (150, 223), (125, 233), (112, 234), (106, 225), (117, 217), (145, 213), (165, 203), (176, 193), (181, 168), (165, 160),
         (135, 158), (120, 159), (119, 153), (165, 144), (167, 133)]


def lab(image):
    a = np.asarray(image.convert("RGB")).astype(float) / 255
    a = np.where(a <= 0.04045, a / 12.92, ((a + 0.055) / 1.055) ** 2.4)
    m = np.array([[0.4124, 0.3576, 0.1805], [0.2126, 0.7152, 0.0722], [0.0193, 0.1192, 0.9505]])
    x = a @ m.T / np.array([0.9505, 1.0, 1.089])
    f = np.where(x > 0.008856, np.cbrt(x), 7.787 * x + 16 / 116)
    return np.stack([116 * f[..., 1] - 16, 500 * (f[..., 0] - f[..., 1]), 200 * (f[..., 1] - f[..., 2])], -1)


def report(name, image, mask):
    """Compares every figure pixel with the mean colour of a 10 px ring around the figure (CIE76)."""
    k = Image.fromarray((mask * 255).astype("uint8"))
    ring = (np.asarray(k.filter(ImageFilter.MaxFilter(25))) > 0) & ~(np.asarray(k.filter(ImageFilter.MaxFilter(5))) > 0)
    c = lab(image)
    figure, around = c[mask], c[ring].mean(0)
    distance = np.linalg.norm(figure - around, axis=1)
    print(f"{name:8s} area {mask.sum():6d}  L* figure {figure[:, 0].mean():5.1f} around {around[0]:5.1f}  "
          f"chroma {np.hypot(figure[:, 1], figure[:, 2]).mean():5.1f}  median distance {np.median(distance):5.1f}  "
          f"within 15: {(distance < 15).mean():.0%}")


def mock_up(step, plate):
    render = Image.open(os.path.join(RENDERS, f"s{step}_game.png")).convert("RGBA")
    shadow = Image.new("L", plate.size, 0)
    ImageDraw.Draw(shadow).ellipse((110, 238, 345, 256), fill=120)
    out = Image.composite(Image.new("RGBA", plate.size, (12, 12, 20, 255)), plate.convert("RGBA"), shadow.filter(ImageFilter.GaussianBlur(6)))
    out.alpha_composite(render)
    mask = np.asarray(render)[:, :, 3] > 128
    mask = mask.copy()
    mask[:, np.where(mask.any(0))[0].max() - 95:] = False  # leave the blade out, as in TRACE
    return out.convert("RGB"), mask


def main():
    font = ImageFont.load_default(17)
    now = Image.open(os.path.join(CAPTURES, "04c_strikes_sheet.png")).convert("RGB").crop((0, 890, 480, 1190))
    plate = Image.open(os.path.join(CAPTURES, "01_spawn_1080p.png")).convert("RGB").crop((1070, 500, 1550, 800))
    concept = Image.open(os.path.join(REPO, "art", "concepts", "royal-incognito", "c-first-rustle.png")).convert("RGB")
    concept = concept.crop((694, 40, 1774, 887))
    concept = concept.resize((round(concept.size[0] * 300 / concept.size[1]), 300), Image.LANCZOS)
    target = Image.new("RGB", (480, 300), INK)
    target.paste(concept, ((480 - concept.size[0]) // 2, 0))

    traced = Image.new("L", now.size, 0)
    ImageDraw.Draw(traced).polygon(TRACE, fill=255)
    report("game", now, np.asarray(traced) > 0)
    steps = [mock_up(i, plate) for i in range(3)]
    for name, (image, mask) in zip(("control", "shading", "parts"), steps):
        report(name, image, mask)

    panels = [("A  In game now (capture)", now), ("B  Same mesh, new shading (mock-up)", steps[1][0]),
              ("C  B + separate mantle and hair (mock-up)", steps[2][0]), ("D  Plate C, the target (not to scale)", target)]
    sheet = Image.new("RGB", (4 * 480 + 15, 635), INK)
    draw = ImageDraw.Draw(sheet)
    for i, (label, image) in enumerate(panels):
        draw.text((i * 485 + 6, 5), label, font=font, fill=TEXT)
        sheet.paste(image, (i * 485, 30))
        sheet.paste(ImageOps.grayscale(image).convert("RGB"), (i * 485, 335))
    sheet.save(os.path.join(OUT, "gap-at-game-size.png"))

    close = Image.new("RGB", (1950, 442), INK)
    draw = ImageDraw.Draw(close)
    for i, label in enumerate(("Control: one soft PBR material", "New shading only", "New shading + separate mantle and hair")):
        render = Image.open(os.path.join(RENDERS, f"s{i}_close.png")).convert("RGBA")
        back = Image.new("RGBA", render.size, (58, 80, 104, 255))
        back.alpha_composite(render)
        close.paste(back.convert("RGB").resize((647, 408), Image.LANCZOS), (i * 651, 32))
        draw.text((i * 651 + 6, 5), label, font=font, fill=TEXT)
    close.save(os.path.join(OUT, "gap-close.png"))


main()
