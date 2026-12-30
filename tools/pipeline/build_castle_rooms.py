# /// script
# requires-python = ">=3.11"
# dependencies = ["numpy>=2", "opencv-python-headless>=4.10"]
# ///
"""Cut the castle pictures into the layers of the great gate and the entrance hall.

Reads scratch/art-demo/castle/ and writes to game/Assets/_Project/Castle/. Run build_castle_sky.py and grade_castle_art.py
first, because the sky and the graded pictures come from them.

Outside:
    SkyHeat         heat of the clouds, repeats across. The shader turns it into colours with SkyPalette.
    SkyPalette      the thermal colours, cold on the left
    GreatGate       the gate without its leaves, cut along the outlines of its outer piers
    GreatGateDoor   both leaves, closed
    CurtainWall     the wall beside the gate with its battlements, repeats across
    GatePier        one pier of the gate, to stand along the wall
    Balustrade      the rail of the terrace, repeats across
    CastleTowers    the castle beyond the wall
    Flagstones      the paving, repeats both ways
Inside:
    HallWall        the back wall without its painted floor, two bays wider than the picture
    HallPillar      one column for the foreground, a little soft
    Saint           the statue with its pedestal
    Chandelier      in the gold of the hall
    HallFloor       black and dark red marble with gold lines, repeats both ways
    Carpet          the runner, repeats along its length

Every picture that takes light has a second one named ...Relief: red and green are the slope to the right and up (0.5 is
flat), read off the brushwork, and blue is light of its own (lanterns, candles) or, for paving, the height of the stone.
Sizes are powers of two, so that Unity can compress them. measures.json holds what the scene builders need to know: the
part of the source that each picture covers, its middle, the pixels per unit it was drawn at, and the places of lanterns
and candles as x, y, x, y and so on.

All coordinates below are pixels of the source pictures. New takes need new numbers.

Run from the repository root:
    uv run tools/pipeline/build_castle_rooms.py
"""

import importlib.util
import json
from pathlib import Path

import cv2
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
CASTLE = ROOT / "scratch" / "art-demo" / "castle"
OUT = ROOT / "game" / "Assets" / "_Project" / "Castle"

# The gate: middle of the seam between the leaves, foot of the leaves, and the outline of the left outer pier as
# (row, left edge). The right pier mirrors it.
SEAM, SILL = 1024, 1966
PIER = [(640, 323), (706, 323), (709, 313), (724, 313), (730, 327), (1222, 327), (1236, 309), (1262, 309), (1272, 327),
        (1796, 327), (1806, 303), (1832, 304), (1838, 315), (1882, 315), (1892, 300), (1980, 300)]
# The doorway: distance of its edge from the seam by row, from the point of the arch down.
ARCH = [(883, 0), (910, 74), (950, 144), (1000, 192), (1050, 224), (1100, 249), (1150, 268), (1200, 280), (1262, 287), (1966, 288)]
GATE_LANTERNS = [(561, 1175), (561, 1413), (561, 1636), (1486, 1175), (1486, 1413), (1486, 1636)]
GATE_SCALE = 90      # Pixels per unit

# The hall: row where the wall meets the floor, columns whose middle is the mirror line of the added bays, and how far
# these bays reach.
HALL_FLOOR, HALL_WEST, HALL_EAST, HALL_REACH = 742, 62, 1856, 281
HALL_AXIS = 958
# The column on the right that the picture cuts off in mid-air, and the whole one on the left.
WHOLE_COLUMN = (366, 444)
HALL_SCALE = 53.5
CANDLES = [(57, 228), (352, 228), (455, 228), (61, 538), (337, 538), (674, 482), (1243, 482), (1457, 228), (1567, 228), (1576, 538),
           (1855, 538), (1855, 228)]

measures = {}


# ----------------------------------------------------------------------------------------------------------------------
# Helpers

def read(name):
    picture = cv2.imread(str(CASTLE / name))
    if picture is None:
        raise SystemExit(f"Missing {CASTLE / name}")
    return picture.astype(np.float32) / 255


def smooth(low, high, x):
    t = np.clip((x - low) / (high - low), 0, 1)
    return t * t * (3 - 2 * t)


def luma(picture):
    return picture[..., :3] @ np.array([0.114, 0.587, 0.299], np.float32)


def resize(picture, width, height):
    down = width * height < picture.shape[0] * picture.shape[1]
    return cv2.resize(picture, (width, height), interpolation=cv2.INTER_AREA if down else cv2.INTER_LANCZOS4)


def sharpen(picture, sigma, amount):
    return np.clip(picture + (picture - cv2.GaussianBlur(picture, (0, 0), sigma)) * amount, 0, 1)


def save(name, picture, alpha=None, size=None, source=None, scale=None):
    """Writes the picture. With alpha, the colours go on past the edges, so that smaller mip levels get no halo."""
    if alpha is not None:
        picture = np.dstack([bleed(picture, alpha), alpha])
    if size:
        picture = resize(picture, *size)
    OUT.mkdir(parents=True, exist_ok=True)
    data = np.clip(picture * 255 + 0.5, 0, 255).astype(np.uint8)
    cv2.imencode(".png", data)[1].tofile(OUT / f"{name}.png")
    if source:
        x0, y0, x1, y1 = source
        measures[name] = {"name": name, "left": x0, "top": y0, "right": x1, "bottom": y1, "scale": scale or 0, "axis": (x0 + x1) / 2,
                          "points": []}
    print(f"[castle] wrote {name}.png {data.shape[1]}x{data.shape[0]}")


def bleed(picture, alpha):
    colour, weight = picture * alpha[..., None], alpha.copy()
    filled = colour.copy()
    known = weight.copy()
    for sigma in (1.5, 4, 12, 40, 120):
        near = cv2.GaussianBlur(weight, (0, 0), sigma)
        value = cv2.GaussianBlur(colour, (0, 0), sigma) / np.maximum(near, 1e-5)[..., None]
        take = ((known < 0.02) & (near > 1e-3)).astype(np.float32)
        filled += value * take[..., None]
        known = np.maximum(known, take)
    solid = np.divide(colour, np.maximum(alpha, 1e-4)[..., None])
    return np.where((alpha > 0.02)[..., None], solid, filled)


def off_white(picture, holes_above=0, least_hole=14):
    """Cuts a picture out of its white paper. Returns the colours without the white in the soft edge, and the alpha.
    White gaps inside the outline count as paper only above the given row."""
    lowest = picture.min(-1)
    paper = (lowest > 0.9).astype(np.uint8)
    count, label, stats, _ = cv2.connectedComponentsWithStats(paper)
    outside = np.unique(np.concatenate([label[0], label[-1], label[:, 0], label[:, -1]]))
    keep = np.zeros(count, bool)
    keep[outside[outside > 0]] = True
    for i in range(1, count):
        keep[i] |= stats[i, cv2.CC_STAT_TOP] < holes_above and stats[i, cv2.CC_STAT_AREA] >= least_hole
    empty = keep[label].astype(np.uint8)
    # In the rim next to the paper, brightness is paper that shines through the dark outline.
    rim = cv2.dilate(empty, np.ones((7, 7), np.uint8)) > 0
    dark = cv2.erode(lowest, np.ones((5, 5), np.uint8))
    alpha = np.where(rim, np.clip((0.94 - lowest) / np.maximum(0.94 - dark, 0.12), 0, 1), 1.0).astype(np.float32)
    alpha[empty > 0] = 0
    colour = (picture - (1 - alpha[..., None])) / np.maximum(alpha[..., None], 0.05)
    return np.where((alpha > 0.05)[..., None], np.clip(colour, 0, 1), picture), alpha


def relief_of(light, scale=1.0):
    """Height read off the brushwork. Slow changes in tone are painted light, so they do not count."""
    light = light.astype(np.float32)
    blur = lambda sigma: cv2.GaussianBlur(light, (0, 0), sigma * scale)
    fine, broad = blur(1.2) - blur(6), blur(4) - blur(20)
    return np.clip(fine, -0.25, 0.12) + np.clip(broad, -0.2, 0.15) * 1.4


def slopes(height, strength):
    right = -cv2.Sobel(height, cv2.CV_32F, 1, 0, ksize=3) / 8 * strength
    up = cv2.Sobel(height, cv2.CV_32F, 0, 1, ksize=3) / 8 * strength
    length = np.sqrt(1 + right * right + up * up)
    return right / length * 0.5 + 0.5, up / length * 0.5 + 0.5


def save_relief(name, height, own, size, strength=24):
    right, up = slopes(height.astype(np.float32), strength)
    save(f"{name}Relief", np.dstack([own, up, right]), size=size)


def shining(picture, places, radius, low=0.45, high=0.8):
    """Bright warm paint around the given places."""
    where = np.zeros(picture.shape[:2], np.float32)
    for x, y in places:
        cv2.circle(where, (int(x), int(y)), radius, 1.0, -1)
    where = cv2.GaussianBlur(where, (0, 0), radius * 0.15)
    warm = smooth(0.12, 0.4, picture[..., 2] - picture[..., 0])
    return where * np.maximum(warm, smooth(0.8, 0.95, luma(picture))) * smooth(low, high, luma(picture))


def like(picture, model, strength=1.0):
    """Moves the picture to the colours of the model: mean and spread of lightness and tint."""
    a, b = cv2.cvtColor(picture, cv2.COLOR_BGR2Lab), cv2.cvtColor(model, cv2.COLOR_BGR2Lab).reshape(-1, 3)
    mean, spread = a.reshape(-1, 3).mean(0), a.reshape(-1, 3).std(0)
    moved = (a - mean) / np.maximum(spread, 1e-3) * np.minimum(b.std(0), spread * 1.6) + b.mean(0)
    return np.clip(cv2.cvtColor((a + (moved - a) * strength).astype(np.float32), cv2.COLOR_Lab2BGR), 0, 1)


def flat(points):
    return [int(value) for point in points for value in point]


def tiled(picture, width, height):
    rows, columns = -(-height // picture.shape[0]), -(-width // picture.shape[1])
    return np.tile(picture, (rows, columns, 1))[:height, :width]


def seamless(picture, overlap):
    """Lets a picture repeat across: its last columns fade into its first ones."""
    t = smooth(0, 1, np.linspace(0, 1, overlap, dtype=np.float32))
    t = t.reshape((1, -1) + (1,) * (picture.ndim - 2))
    head = picture[:, -overlap:] * (1 - t) + picture[:, :overlap] * t
    return np.concatenate([head, picture[:, overlap:-overlap]], 1)


# ----------------------------------------------------------------------------------------------------------------------
# Outside

def sky():
    heat = luma(read("e2-sky-heat.png"))
    heat = seamless(heat, 460)
    save("SkyHeat", heat, size=(2048, 1024))
    spec = importlib.util.spec_from_file_location("castle_sky", Path(__file__).with_name("build_castle_sky.py"))
    source = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(source)
    colours = source.colour(np.linspace(0, 1, 256))[None, :, ::-1] / 255
    save("SkyPalette", np.repeat(colours.astype(np.float32), 4, 0))


def pier_mask(shape):
    """True inside the outlines of the two outer piers."""
    rows = np.arange(shape[0])
    left = np.interp(rows, *zip(*PIER))
    x = np.arange(shape[1])[None]
    # The ink line itself stays, with a soft pixel outside it.
    return np.clip(x - (left[:, None] - 3), 0, 1) * np.clip((2 * SEAM - left[:, None] + 3) - x, 0, 1)


def doorway(shape, grow=0.0):
    """The opening of the gate, from 0 to 1. It ends in the ink line around the leaves."""
    rows = np.arange(shape[0], dtype=np.float32)
    half = np.interp(rows, *zip(*ARCH)) + grow
    half[rows < ARCH[0][0] - grow] = -10
    x = np.abs(np.arange(shape[1], dtype=np.float32)[None] - SEAM)
    return np.clip(half[:, None] - x + 0.5, 0, 1)


def fit_arch(picture):
    """Moves the edge of the doorway to the ink line that the painter drew, within a few pixels of ARCH."""
    light = cv2.GaussianBlur(luma(picture), (0, 0), 1.0)
    fitted = []
    for row in range(900, SILL - 6, 4):
        guess = np.interp(row, *zip(*ARCH))
        found = []
        for side in (-1, 1):
            at = np.arange(int(guess) - 14, int(guess) + 15)
            line = light[row, SEAM + side * at]
            found.append(at[np.argmin(line + 0.0006 * (at - guess) ** 2)])
        fitted.append((row, float(np.mean(found))))
    rows, half = np.array(fitted).T
    half = cv2.medianBlur(half.astype(np.float32)[:, None], 5)[:, 0]
    half = np.convolve(np.pad(half, 6, mode="edge"), np.ones(13) / 13, "valid")
    return [(ARCH[0][0], 0.0)] + list(zip(rows.tolist(), half.tolist())) + [(SILL + 20, float(half[-1]))]


def gate():
    global ARCH
    picture = read("graded/e3b-great-gate.png")
    ARCH = fit_arch(picture)
    colour, alpha = off_white(picture, holes_above=760)
    alpha = alpha * pier_mask(alpha.shape)
    # Under the sill the paper starts. The piers stand a little deeper than the leaves.
    alpha[1977:] = 0
    hole = doorway(alpha.shape)
    box = (296, 60, 2 * SEAM - 296, 1980)
    part = lambda a: a[box[1]:box[3], box[0]:box[2]]
    save("GreatGate", part(colour), part(alpha * (1 - hole)), (2048, 2048), box, GATE_SCALE)
    own = shining(picture, GATE_LANTERNS, 26)
    save_relief("GreatGate", part(relief_of(luma(colour)) * (1 - own)), part(own), (1024, 1024))

    # The leaves go on a little behind the stone, in the dark of the ink line.
    box = (SEAM - 300, 868, SEAM + 300, SILL)
    behind = doorway(alpha.shape, 9)
    ink = np.array([0.05, 0.05, 0.06], np.float32)
    leaves = colour * hole[..., None] + ink * (1 - hole[..., None])
    save("GreatGateDoor", part(leaves), part(behind), (1024, 2048), box, GATE_SCALE)
    save_relief("GreatGateDoor", part(relief_of(luma(leaves))), np.zeros(part(behind).shape, np.float32), (512, 1024))
    measures["GreatGate"].update(axis=SEAM, foot=SILL, points=flat(GATE_LANTERNS))
    measures["GreatGateDoor"].update(axis=SEAM, foot=SILL, half=round(ARCH[-1][1], 1))
    return picture, colour, alpha


def wall(picture, colour, alpha):
    """The curtain wall: masonry of prompt E4 in the colours of the gate, with the ledges of the gate, under battlements."""
    width = 1536
    strip = picture[:, 212:296]
    stone = read("e4-stone.jpeg")
    ledge = lambda top, bottom: tiled(np.concatenate([strip[top:bottom], strip[top:bottom, ::-1]], 1), width, bottom - top)

    random = np.random.default_rng(1729)

    def masonry(height, course, model):
        """Courses of stones picked at random from the 32 of the picture: 8 rows of 4, every second row half a stone on."""
        tile = resize(stone, 2048 * course // 256, 2048 * course // 256)
        long, rows = 2 * course, -(-height // course)
        result = np.empty((rows * course, width, 3), np.float32)
        for row in range(rows):
            for i in range(width // long):
                source, column = random.choice([r for r in range(8) if r % 2 == row % 2]), random.integers(4)
                cut = np.roll(tile, -int(column * long + (course if row % 2 == 0 else 0)), 1)
                piece = cut[source * course:(source + 1) * course, :long]
                result[row * course:(row + 1) * course, i * long:(i + 1) * long] = piece * random.uniform(0.86, 1.1)
            if row % 2 == 0:
                # Around the end, so the wall repeats across.
                result[row * course:(row + 1) * course] = np.roll(result[row * course:(row + 1) * course], course, 1)
        cut = like(sharpen(result[:height], 1.2, 0.4), model)
        lab = cv2.cvtColor(cut, cv2.COLOR_BGR2Lab)
        # One tint for all. The stones of the gate differ in tone, hardly in colour.
        lab[..., 1:] = lab[..., 1:].mean((0, 1)) + (lab[..., 1:] - lab[..., 1:].mean((0, 1))) * 0.45
        return np.clip(cv2.cvtColor(lab, cv2.COLOR_Lab2BGR), 0, 1)

    # From the foot up: plinth, wall, ledge, parapet. The rows are those of the strip.
    body = masonry(1810 - 1282, 48, picture[1290:1800, 212:296])
    plinth = masonry(SILL - 1882, 96, picture[1890:1960, 212:290])
    lower = masonry(1882 - 1832, 48, picture[1836:1880, 212:296])
    parapet = masonry(96, 48, picture[1000:1240, 212:296])
    front = np.concatenate([parapet, ledge(1250, 1282), body, ledge(1810, 1832), lower, plinth])
    # Slow changes hide the repeat of the tile. They repeat across with the wall.
    x, y = np.linspace(0, 2 * np.pi, width, endpoint=False), np.linspace(0, 1, front.shape[0])[:, None]
    tone = sum(random.uniform(0.02, 0.05) * np.cos(k * x + random.uniform(0, 6) + y * random.uniform(-3, 3)) for k in range(1, 6))
    front = np.clip(front * (1 + tone[..., None]).astype(np.float32), 0, 1)

    # Battlements: 8 merlons with a coping each, outlined like the gate.
    ink = np.array([0.09, 0.05, 0.07], np.float32)
    high, coping = 112, 24
    crown = np.zeros((high, width, 3), np.float32)
    cover = np.zeros((high, width), np.float32)
    teeth = masonry(high, 48, picture[1000:1240, 212:296])
    cap = ledge(724, 724 + coping)
    step, tooth = width // 8, 108
    for i in range(8):
        left = i * step + (step - tooth) // 2
        for x0, x1, y0, y1, fill in ((left, left + tooth, coping, high, teeth), (left - 6, left + tooth + 6, 0, coping, cap)):
            crown[y0:y1, x0:x1] = fill[(y0 if fill is teeth else 0):(y1 if fill is teeth else coping), x0:x1]
            cover[y0:y1, x0:x1] = 1
    edge = cover - cv2.erode(cover, np.ones((5, 5), np.uint8), borderValue=0)
    edge[-6:] = 0
    crown = crown * (1 - edge[..., None]) + ink * edge[..., None]
    joint = ledge(724, 748)
    top = np.concatenate([crown, joint, front])
    alpha_wall = np.concatenate([cover, np.ones((joint.shape[0] + front.shape[0], width), np.float32)])
    top[high:high + 3] = np.where(cover[-1][None, :, None] > 0, top[high:high + 3], ink)
    # Darker and more violet toward the foot, as the painter shaded the gate.
    rows = np.linspace(0, 1, top.shape[0])[:, None, None]
    top = top * (1 - np.array([0.10, 0.20, 0.18]) * smooth(0.45, 1.0, rows)).astype(np.float32)
    box = (0, 0, width, top.shape[0])
    save("CurtainWall", top, alpha_wall, (2048, 1024), box, GATE_SCALE)
    save_relief("CurtainWall", relief_of(luma(top)), np.zeros(alpha_wall.shape, np.float32), (1024, 512))

    # One pier, to stand along the wall.
    left, right = 296, 548
    mask = alpha.copy()
    # Its right outline mirrors the left one about its own middle.
    rows = np.arange(mask.shape[0])
    edge = np.interp(rows, *zip(*PIER))
    middle = 426.5
    mask *= np.clip((2 * middle - edge[:, None] + 3) - np.arange(mask.shape[1])[None], 0, 1)
    # The arrises of the caps carry the outline of the neighbour, so paint the left half over the right one.
    whole = colour.copy()
    half = int(2 * middle)
    for x in range(int(middle) + 58, right):
        whole[:, x] = colour[:, half - x]
        mask[:, x] = mask[:, half - x]
    box = (left, 640, right, 1980)
    part = lambda a: a[box[1]:box[3], box[0]:box[2]]
    # In the shade of the wall on its right, as in the painting.
    x = np.linspace(0, 1, right - left)[None, :, None]
    shaded = part(whole) * (1 - np.array([0.16, 0.26, 0.24]) * smooth(0.62, 0.85, x)).astype(np.float32)
    save("GatePier", shaded, part(mask), (512, 2048), box, GATE_SCALE)
    save_relief("GatePier", relief_of(luma(shaded)), np.zeros(shaded.shape[:2], np.float32), (256, 1024))


def terrace(picture):
    """The balustrade of prompt I6 in the stone of the gate."""
    source = read("i6-ledges.jpeg")[1160:1440]
    colour, alpha = off_white(source, holes_above=400, least_hole=40)
    rows = np.where(alpha.mean(1) > 0.3)[0]
    top, bottom = rows[0] - 2, rows[-1] + 3
    colour, alpha = colour[top:bottom], alpha[top:bottom]
    model = picture[1290:1800, 330:500]
    solid = alpha > 0.9
    a, b = cv2.cvtColor(colour, cv2.COLOR_BGR2Lab), cv2.cvtColor(model, cv2.COLOR_BGR2Lab).reshape(-1, 3)
    a += (b.mean(0) - a[solid].mean(0)) * np.array([1.0, 1, 1], np.float32)
    colour = np.clip(cv2.cvtColor(a, cv2.COLOR_Lab2BGR), 0, 1)
    # A whole number of balusters, so it repeats.
    light = (alpha[int(alpha.shape[0] * 0.45)] > 0.5).astype(np.float32)
    middle = light - light.mean()
    shifts = np.arange(1200, 2500)
    fit = [np.dot(middle[:-s], middle[s:]) / (middle.size - s) for s in shifts]
    period = int(shifts[int(np.argmax(fit))])
    colour, alpha = colour[:, 60:60 + period], alpha[:, 60:60 + period]
    box = (0, 0, period, alpha.shape[0])
    save("Balustrade", colour, alpha, (2048, 256), box, 215)
    save_relief("Balustrade", relief_of(luma(colour), 1.5), np.zeros(alpha.shape, np.float32), (1024, 128))


def towers():
    """The castle of prompt E1 without its bridge and most of its rock."""
    picture = read("e1-castle.jpeg")
    colour, alpha = off_white(picture, holes_above=900)
    x, y = np.arange(alpha.shape[1])[None], np.arange(alpha.shape[0])[:, None]
    alpha = alpha * (x > 1236)
    rows, columns = np.where(alpha > 0.5)
    box = (int(columns.min()) - 4, int(rows.min()) - 4, int(columns.max()) + 4, 1180)
    part = lambda a: a[box[1]:box[3], box[0]:box[2]]
    own = shining(colour, [(x, y) for x in range(1240, 2240, 40) for y in range(480, 1000, 40)], 40, 0.35, 0.6)
    save("CastleTowers", part(colour), part(alpha), (1024, 1024), box, None)
    save_relief("CastleTowers", part(relief_of(luma(colour))) * 0.5, part(own), (512, 512))


def paving(picture):
    stone = read("e5-flagstones.jpeg")
    model = np.concatenate([picture[1890:1960, 212:290].reshape(-1, 3), picture[1300:1800, 212:290].reshape(-1, 3)])[None]
    colour = resize(like(stone, model, 0.75), 1024, 1024)
    save("Flagstones", colour)
    pad = 96
    big = np.pad(luma(stone), pad, mode="wrap")
    joints = cv2.GaussianBlur(big, (0, 0), 3) - cv2.GaussianBlur(big, (0, 0), 60)
    height = np.clip(0.75 + joints * 3.2, 0, 1)
    right, up = slopes(cv2.GaussianBlur(height, (0, 0), 2) + relief_of(big, 1.6) * 0.8, 9)
    inner = (slice(pad, -pad), slice(pad, -pad))
    save("FlagstonesRelief", np.dstack([height[inner], up[inner], right[inner]]), size=(1024, 1024))


# ----------------------------------------------------------------------------------------------------------------------
# Inside

def hall_wall():
    picture = read("i1b-grand-hall.png")[:HALL_FLOOR]
    # The whole column on the left, mirrored, replaces the one that ends in mid-air.
    a, b = WHOLE_COLUMN
    flipped = picture[:, a:b][:, ::-1]
    x0 = 2 * HALL_AXIS - b + 1
    old = picture[:360, x0:x0 + b - a]
    edge = np.minimum(np.arange(b - a), np.arange(b - a)[::-1]).astype(np.float32)
    keep = smooth(0, 6, edge)[None, :, None]
    picture[:360, x0:x0 + b - a] = old * (1 - keep) + flipped[:360] * keep
    west = picture[:, HALL_WEST:HALL_WEST + HALL_REACH][:, ::-1]
    east = picture[:, HALL_EAST - HALL_REACH:HALL_EAST][:, ::-1]
    whole = np.concatenate([west, picture[:, HALL_WEST:HALL_EAST], east], 1)
    left = HALL_WEST - HALL_REACH
    width = whole.shape[1]
    # The added bays lie in the dark, so nobody counts them.
    x = np.arange(width, dtype=np.float32)[None, :, None]
    end = np.minimum(x, width - 1 - x)
    whole = whole * (0.25 + 0.75 * smooth(40, 330, end))
    big = resize(whole, 4096, 2048)
    save("HallWall", sharpen(big, 2.2, 0.55), source=(left, 0, left + width, HALL_FLOOR), scale=HALL_SCALE)
    candles = [(x - left, y) for x, y in CANDLES]
    own = shining(whole, candles, 40, 0.55, 0.9)
    save_relief("HallWall", relief_of(luma(whole), 0.6) * (1 - own), own, (2048, 1024), 14)
    measures["HallWall"].update(axis=HALL_AXIS, points=flat(CANDLES))


def hall_pillar():
    """One of the paired columns of the niche, cut out for the foreground."""
    picture = read("i1b-grand-hall.png")
    # Slab, capital, shaft, base and pedestal, down the right side and up the left.
    outline = np.array([(712, 217), (788, 217), (788, 227), (772, 238), (772, 247), (776, 252), (776, 270), (770, 295), (771, 307),
                        (768, 309), (768, 628), (773, 631), (775, 652), (772, 655), (772, HALL_FLOOR), (720, HALL_FLOOR), (720, 655), (723, 652),
                        (727, 631), (731, 628), (731, 309), (728, 307), (728, 298), (720, 270), (717, 250), (728, 247), (728, 238), (712, 227)], np.float32)
    box = (706, 212, 794, HALL_FLOOR)
    size = (256, 2048)
    grow = np.array(size, np.float32) / (box[2] - box[0], box[3] - box[1])
    mask = np.zeros(size[::-1], np.float32)
    cv2.fillPoly(mask, [np.round((outline - box[:2]) * grow).astype(np.int32)], 1.0, cv2.LINE_AA)
    big = resize(picture[box[1]:box[3], box[0]:box[2]], *size)
    # Close to the camera, so it is out of focus. The colours go past the outline first, or the wall would bleed in.
    save("HallPillar", cv2.GaussianBlur(bleed(big, mask), (0, 0), 3), np.clip(cv2.GaussianBlur(mask, (0, 0), 3) * 1.6 - 0.6, 0, 1), None, box, HALL_SCALE)


def saint():
    picture = read("graded/i7-saint.png")
    # Her marble is as bright as the paper, so only the paper outside counts.
    colour, alpha = off_white(picture)
    rows, columns = np.where(alpha > 0.5)
    # The pedestal has a pointed foot. It stands on the floor with its front corner.
    box = (int(columns.min()) - 6, int(rows.min()) - 6, int(columns.max()) + 6, int(rows.max()) + 1)
    part = lambda a: a[box[1]:box[3], box[0]:box[2]]
    save("Saint", part(colour), part(alpha), (1024, 2048), box, None)
    lab = cv2.cvtColor(colour, cv2.COLOR_BGR2Lab)
    # The gold in the cracks of the stone glows. The gold of the pedestal does not.
    gold = smooth(28, 48, lab[..., 2]) * smooth(40, 60, lab[..., 0])
    gold[1500:] = 0
    save_relief("Saint", part(relief_of(luma(colour), 1.3)), part(gold), (512, 1024))
    # The middle of the pedestal, not of the picture with the raised arm.
    measures["Saint"].update(axis=832)


def chandelier():
    source = read("i5-furnishings.jpeg")[60:800, 370:1010]
    colour, alpha = off_white(source, holes_above=800, least_hole=30)
    lab = cv2.cvtColor(colour, cv2.COLOR_BGR2Lab)
    hall = cv2.cvtColor(read("i1b-grand-hall.png"), cv2.COLOR_BGR2Lab).reshape(-1, 3)
    gold = hall[(hall[:, 2] > 25) & (hall[:, 1] < 22)]
    steps = np.linspace(2, 98, 40)
    # The iron becomes the gold of the hall: its lightness is stretched, and every lightness gets the tint it has there.
    wax = smooth(66, 78, lab[..., 0])
    light = np.interp(lab[..., 0], np.percentile(lab[..., 0][(alpha > 0.9) & (wax < 0.1)], steps), np.percentile(gold[:, 0], steps))
    bins = np.digitize(gold[:, 0], np.arange(0, 100, 5))
    centres = [gold[bins == i].mean(0) for i in range(1, 21) if (bins == i).sum() > 50]
    centres = np.array(centres)
    tint = [np.interp(light, centres[:, 0], centres[:, c]) for c in (1, 2)]
    new = np.dstack([light, tint[0], tint[1]]).astype(np.float32)
    lab = lab * wax[..., None] + new * (1 - wax[..., None])
    colour = np.clip(cv2.cvtColor(lab.astype(np.float32), cv2.COLOR_Lab2BGR), 0, 1)
    rows, columns = np.where(alpha > 0.5)
    box = (int(columns.min()) - 4, int(rows.min()), int(columns.max()) + 4, int(rows.max()) + 4)
    part = lambda a: a[box[1]:box[3], box[0]:box[2]]
    save("Chandelier", part(colour), part(alpha), (1024, 1024), box, None)
    measures["Chandelier"].update(points=flat(flame_places(part(wax * alpha), box)))


def flame_places(wax, box):
    """The top of every candle, in pixels of the source."""
    mask = cv2.morphologyEx((wax > 0.5).astype(np.uint8), cv2.MORPH_OPEN, np.ones((5, 5), np.uint8))
    count, _, stats, _ = cv2.connectedComponentsWithStats(mask)
    tall = [s for s in stats[1:count] if s[cv2.CC_STAT_HEIGHT] > 20 and s[cv2.CC_STAT_HEIGHT] > s[cv2.CC_STAT_WIDTH]]
    return [(int(box[0] + s[0] + s[2] // 2), int(box[1] + s[1])) for s in tall]


def hall_floor():
    """The marble of prompt I4 as black and dark red squares with thin gold lines, as the hall is painted."""
    marble = read("i4-marble.jpeg")
    size = 2048 // 4
    lab = cv2.cvtColor(marble, cv2.COLOR_BGR2Lab)
    floor = np.zeros_like(marble)
    random = np.random.default_rng(7)
    inset = 14
    for row in range(4):
        for column in range(4):
            cell = lab[row * size + inset:(row + 1) * size - inset, column * size + inset:(column + 1) * size - inset]
            light = cell[..., 0]
            veins = np.clip(light - cv2.GaussianBlur(light, (0, 0), 14), -8, 25)
            cloud = cv2.GaussianBlur(light, (0, 0), 14) - light.mean()
            red = (row + column) % 2 == 1
            tone = random.uniform(0.88, 1.12)
            new = np.empty_like(cell)
            if red:
                new[..., 0] = (13.5 + cloud * 0.55 + veins * 0.6) * tone
                new[..., 1] = 27 + cloud * 0.9 - veins * 0.5
                new[..., 2] = 14 + cloud * 0.4 + veins * 0.3
            else:
                new[..., 0] = (6.0 + cloud * 0.45 + veins * 0.85) * tone
                new[..., 1] = 1.5 + veins * 0.35
                new[..., 2] = 2.0 + veins * 0.9
            colour = cv2.cvtColor(np.clip(new, [0, -60, -60], [100, 80, 80]).astype(np.float32), cv2.COLOR_Lab2BGR)
            colour = resize(np.clip(colour, 0, 1), size, size)
            if random.random() < 0.5:
                colour = colour[:, ::-1]
            floor[row * size:(row + 1) * size, column * size:(column + 1) * size] = colour
    # Thin gold in the joints, between two dark edges.
    line = np.abs((np.arange(2048) + size / 2) % size - size / 2)
    near = np.minimum(line[None], line[:, None])
    gold = np.array([0.16, 0.42, 0.66], np.float32)
    wear = cv2.GaussianBlur(random.random((2048, 2048)).astype(np.float32), (0, 0), 22)
    wear = smooth(-1.6, 0.4, (wear - wear.mean()) / wear.std())
    groove = (1 - smooth(4.5, 8.0, near))[..., None]
    metal = ((1 - smooth(3.0, 4.6, near)) * (0.35 + 0.65 * wear))[..., None]
    floor = floor * (1 - 0.7 * groove)
    floor = floor * (1 - metal) + gold * metal
    save("HallFloor", floor.astype(np.float32), size=(1024, 1024))
    # Polished stone: hardly any slope, and blue is how well it mirrors.
    polish = 1 - 0.75 * groove[..., 0]
    save("HallFloorRelief", np.dstack([polish, np.full_like(polish, 0.5), np.full_like(polish, 0.5)]), size=(512, 512))


def carpet():
    picture = read("graded/i9-carpet.png")
    save("Carpet", picture[30:-30], size=(1024, 1024))


def main():
    sky()
    picture, colour, alpha = gate()
    wall(picture, colour, alpha)
    terrace(picture)
    towers()
    paving(picture)
    hall_wall()
    hall_pillar()
    saint()
    chandelier()
    hall_floor()
    carpet()
    (OUT / "measures.json").write_text(json.dumps({"pictures": list(measures.values())}, indent=1) + "\n", encoding="utf-8", newline="\n")
    print("[castle] wrote measures.json")


if __name__ == "__main__":
    main()
