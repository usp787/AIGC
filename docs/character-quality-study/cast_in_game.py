"""Composes the illustrated cast from the game's own captures: close views, her cloth in motion and the attack warnings.

Needs Pillow and the local captures of HeroineCaptureTests.Capture4MantlePonytailAndGoblins.
  python docs/character-quality-study/cast_in_game.py <out_dir>
"""
import os
import sys

from PIL import Image

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
CAPTURES = os.path.join(REPO, "game", "Recordings", "Phase3F-Illustrated")
GAP = 4
# Full close-up frames: file, left edge of an 800 px wide crop.
CLOSE = (("11_close", 500), ("11_close_left", 620), ("20_blade_windup", 560), ("30_archer_rest", 500))
# Contact sheets of 480 x 400 cells, four to a row: file, cell, top of a 300 x 280 crop inside the cell.
MOTION = (("12_run_stop", 0, 80), ("12_run_stop", 6, 80), ("12_run_stop_left", 5, 80), ("12_run_stop", 9, 80))
FIGHT = (("21_blade_attack", 0, 60), ("21_blade_attack", 6, 60), ("32_archer_attack", 4, 60), ("24_blade_hit_defeat", 2, 60))


def crop(name, box, size):
    with Image.open(os.path.join(CAPTURES, name + ".png")) as image:
        return image.convert("RGB").crop(box).resize(size, Image.LANCZOS)


def main():
    figure = Image.new("RGB", (4 * 400 + 3 * GAP, 540 + 2 * 373 + 2 * GAP), (18, 18, 22))
    for column, (name, x) in enumerate(CLOSE):
        figure.paste(crop(name, (x, 0, x + 800, 1080), (400, 540)), (column * (400 + GAP), 0))
    for row, cells in enumerate((MOTION, FIGHT)):
        for column, (name, cell, top) in enumerate(cells):
            x, y = cell % 4 * 484 + 90, cell // 4 * 404 + top
            figure.paste(crop(name, (x, y, x + 300, y + 280), (400, 373)),
                         (column * (400 + GAP), 540 + GAP + row * (373 + GAP)))
    figure.save(os.path.join(sys.argv[1], "cast-in-game.png"), optimize=True)


main()
