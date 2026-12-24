"""Composes her run, cape fling, dodge step and three strikes from the game's own close-up captures.

Needs Pillow and the local captures of HeroineCaptureTests.Capture5RunFlingDodgeAndHits.
  python docs/character-quality-study/motion_in_game.py <out_dir>
"""
import os
import sys

from PIL import Image

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
CAPTURES = os.path.join(REPO, "game", "Recordings", "Phase3G-Motion")
GAP, CELL = 4, 400
# File and left edge of a 1080 px square crop.
ROWS = (
    (("04_run_close", 420), ("09_run_close", 420), ("12_fling_close", 420), ("14_fling_close", 420)),
    (("22_dodge_close", 420), ("24_dodge_close", 420), ("32_dodge_close", 420), ("34_dodge_close_left", 420)),
    (("40_contact", 540), ("41_contact", 540), ("42_contact", 540), ("42_contact_left", 300)),
)


def main():
    side = lambda count: count * CELL + (count - 1) * GAP
    figure = Image.new("RGB", (side(4), side(len(ROWS))), (18, 18, 22))
    for row, cells in enumerate(ROWS):
        for column, (name, x) in enumerate(cells):
            with Image.open(os.path.join(CAPTURES, name + ".png")) as image:
                square = image.convert("RGB").crop((x, 0, x + 1080, 1080)).resize((CELL, CELL), Image.LANCZOS)
            figure.paste(square, (column * (CELL + GAP), row * (CELL + GAP)))
    figure.save(os.path.join(sys.argv[1], "motion-in-game.png"), optimize=True)


main()
