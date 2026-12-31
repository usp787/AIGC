"""Draws the faces for face_options.py, and builds the figures from its renders. Needs Pillow and NumPy, no Blender.

  python docs/character-face-study/face_card.py cards <work_dir>
  python docs/character-face-study/face_card.py figures <work_dir>
  python docs/character-face-study/face_card.py game .
The last one puts captures of HeroineCaptureTests.Capture6PaintedAndDrawnFace side by side.

The drawing itself is in tools/pipeline/draw_face_card.py, which also draws the card in the game.
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, os.path.join(REPO, "tools", "pipeline"))
from draw_face_card import EXPRESSIONS, EYE, LINE, Card, brow, draw   # noqa: E402


def cards(folder):
    os.makedirs(folder, exist_ok=True)
    blank = Card()
    blank.save(os.path.join(folder, "card_blank.png"))

    marks = Card()                  # a brow and one dark stroke for the eye, nothing else
    x, z = EYE
    brow(marks)
    marks.stroke([(x - 13, z + 1), (x, z + 6), (x + 17, z + 1)], (3.0, 6.0, 1.6), LINE)
    marks.save(os.path.join(folder, "card_marks.png"))

    for name in EXPRESSIONS:
        draw(name).save(os.path.join(folder, f"card_{'drawn' if name == 'neutral' else name}.png"))


def text(size):
    return ImageFont.truetype("C:/Windows/Fonts/segoeui.ttf", size)


def flat(path, colour=(44, 60, 78)):
    image = Image.open(path).convert("RGBA")
    ground = Image.new("RGBA", image.size, (*colour, 255))
    ground.alpha_composite(image)
    return ground.convert("RGB")


OPTIONS = (("now", "A  Now"), ("blank", "B  Blank"), ("marks", "C  Brow and eye stroke"), ("drawn", "D  Drawn face card"), ("shaped", "E  Card and a smaller nose"))


def in_room(folder, name):
    """The render at game size on the empty capture of the road, where she stands in the capture with her."""
    shots = os.path.join(REPO, "game", "Recordings", "Phase3F-Illustrated")
    empty = Image.open(os.path.join(shots, "01_idle_illustrated_empty.png")).convert("RGB")
    real = Image.open(os.path.join(shots, "01_idle_illustrated.png")).convert("RGB")
    apart = np.abs(np.asarray(real, int) - np.asarray(empty, int)).max(2) > 40
    ys, xs = np.nonzero(apart)
    left, right, top, bottom = *np.percentile(xs, (1, 99)), *np.percentile(ys, (0.2, 99.8))
    render = Image.open(os.path.join(folder, f"{name}_game.png")).convert("RGBA")
    box = render.getbbox()
    at = (int((left + right) / 2 - (box[0] + box[2]) / 2), int(bottom - box[3]))
    shot = empty.convert("RGBA")
    shot.alpha_composite(render, at)
    middle, foot = int((left + right) / 2), int(bottom)
    frame = (middle - 150, foot - 235, middle + 150, foot + 35)
    return shot.convert("RGB").crop(frame), real.crop(frame), (box, (left, top, right, bottom))


def figures(folder):
    cell, gap, head = 400, 12, 40
    sheet = Image.new("RGB", (len(OPTIONS) * (cell + gap) + gap, head + cell + gap + cell + gap + 360 + gap), (20, 24, 30))
    draw = ImageDraw.Draw(sheet)
    for k, (name, label) in enumerate(OPTIONS):
        x = gap + k * (cell + gap)
        draw.text((x, 6), label, font=text(22), fill=(235, 235, 235))
        room, real, note = in_room(folder, name)
        sheet.paste(room.resize((cell, 360), Image.LANCZOS), (x, head))
        sheet.paste(flat(os.path.join(folder, f"{name}_side.png")).resize((cell, cell), Image.LANCZOS), (x, head + 360 + gap))
        sheet.paste(flat(os.path.join(folder, f"{name}_talk.png")).resize((cell, cell), Image.LANCZOS), (x, head + 360 + gap + cell + gap))
        if k == 0:
            print("render box", note[0], "capture box", [round(float(v)) for v in note[1]])
            real.save(os.path.join(folder, "real_capture.png"))
    sheet.save(os.path.join(HERE, "face-options.png"))

    names = ("shaped", "angry", "startled", "soft")
    row = Image.new("RGB", (4 * cell + 5 * gap, head + cell + gap), (20, 24, 30))
    draw = ImageDraw.Draw(row)
    for k, name in enumerate(names):
        x = gap + k * (cell + gap)
        draw.text((x, 6), {"shaped": "Neutral"}.get(name, name.capitalize()), font=text(22), fill=(235, 235, 235))
        row.paste(flat(os.path.join(folder, f"{name}_talk.png")).resize((cell, cell), Image.LANCZOS), (x, head))
    row.save(os.path.join(HERE, "face-card-expressions.png"))


def game(_):
    shots = os.path.join(REPO, "game", "Recordings", "Phase4D-DrawnFace")
    cell, gap, head = 500, 12, 40
    sheet = Image.new("RGB", (4 * cell + 5 * gap, head + cell + gap), (20, 24, 30))
    drawing = ImageDraw.Draw(sheet)
    for k, (view, face, label) in enumerate((("03_face_right", "painted", "Illustrated (AI)"), ("03_face_right", "drawn", "Drawn face (AI)"),
                                             ("04_quarter_right", "painted", "Illustrated (AI)"), ("04_quarter_right", "drawn", "Drawn face (AI)"))):
        x = gap + k * (cell + gap)
        drawing.text((x, 6), label, font=text(22), fill=(235, 235, 235))
        shot = Image.open(os.path.join(shots, f"{view}_{face}.png")).convert("RGB").crop((460, 40, 1460, 1040))
        sheet.paste(shot.resize((cell, cell), Image.LANCZOS), (x, head))
    sheet.save(os.path.join(HERE, "face-in-game.png"))


if __name__ == "__main__":
    {"cards": cards, "figures": figures, "game": game}[sys.argv[1]](sys.argv[2])
