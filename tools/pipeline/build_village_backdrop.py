# /// script
# requires-python = ">=3.11"
# dependencies = ["numpy>=2", "opencv-python-headless>=4.10"]
# ///
"""Turn the three village street paintings into parallax layers and prepare the street tile.

Reads the raw Gemini takes from scratch/art-demo/village-street/ (Git-ignored, see
art/concepts/border-village/street-backdrop-requests.md) and writes to game/Assets/_Project/Village/:

    StreetFront.png     tavern, walls, hedges, church, gate and pavement, without the forge. See-through elsewhere.
                        The pavement is aged a little by worn_pavement in build_village_wear.py
    Forge.png           the forge alone, at its painted size and without its flames. The scene scales it
    ForgeFire.png       the light of the flames, to be added on top of the forge
    ForgeSmoke.png      the smoke over its chimney
    StreetFields.png    wheat, the road and its fences
    StreetHills.png     hills, bushes and the windmill
    StreetSky.png       the sky, continued behind the hills
    TavernDoor.png      a closed door leaf for the tavern, twice the size of the painting
    ChurchDoor.png      the left door leaf for the church, twice the size of the painting
    StreetCobbles.png   the street surface, 1024 x 1024

Every layer keeps its place in the joined painting. BOXES lists the part that each file covers, and VillageStreet.cs
repeats those numbers. The joined painting itself goes to scratch/art-demo/village-street/joined-street.png.

The coordinates below are read off these paintings. New takes need new numbers.

Run from the repository root:
    uv run tools/pipeline/build_village_backdrop.py
"""

from pathlib import Path

import cv2
import numpy as np

from build_village_wear import worn_pavement

REPO = Path(__file__).resolve().parents[2]
SOURCE = REPO / "scratch" / "art-demo" / "village-street"
OUTPUT = REPO / "game" / "Assets" / "_Project" / "Village"
PARTS = ("s1-tavern.jpeg", "s2-forge.jpeg", "s3-church-gate.jpeg")

# Left, top, right and bottom of each file in the joined painting.
BOXES = {
    "StreetFront.png": (0, 0, 8956, 1168),
    "Forge.png": (4376, 320, 5336, 1112),
    "ForgeFire.png": (4934, 838, 5062, 950),
    "ForgeSmoke.png": (4900, 0, 5300, 372),
    "StreetFields.png": (2160, 780, 6700, 1112),
    "StreetHills.png": (1700, 620, 7288, 892),
    "StreetSky.png": (1500, 0, 6900, 820),
}

KERB_FOOT = 1168    # Rows from the top that stay: down to the line where the kerb meets the painted street.
PERIOD = 2986       # The third painting repeats the scenery behind the first joint, this many columns further right.


# ---------------------------------------------------------------------------------------------------------------------
# Helpers. Pictures are float32 BGR, 0 to 255, top row first.

def load(name):
    path = SOURCE / name
    data = np.fromfile(path, np.uint8) if path.is_file() else None
    if data is None:
        raise FileNotFoundError(f"Missing source image: {path}")
    return cv2.imdecode(data, cv2.IMREAD_COLOR).astype(np.float32)


def save(path, rgb, alpha=None):
    out = np.clip(rgb + 0.5, 0, 255).astype(np.uint8)
    if alpha is not None:
        out = np.dstack([out, np.clip(alpha * 255 + 0.5, 0, 255).astype(np.uint8)])
    cv2.imencode(".png", out)[1].tofile(path)
    print(f"[village] wrote {path.name} {out.shape[1]}x{out.shape[0]}")


def to_linear(a):
    a = np.asarray(a, np.float32) / 255
    return np.where(a <= 0.04045, a / 12.92, ((a + 0.055) / 1.055) ** 2.4)


def from_linear(a):
    return 255 * np.where(a <= 0.0031308, a * 12.92, 1.055 * np.maximum(a, 1e-9) ** (1 / 2.4) - 0.055)


def ease(t):
    t = np.clip(t, 0, 1)
    return t * t * (3 - 2 * t)


def luma(a):
    return a @ np.array([0.114, 0.587, 0.299], np.float32)


def disc(size):
    return cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (size, size))


def grow(mask, size):
    return cv2.dilate(mask.astype(np.uint8), disc(size)) > 0


def polygon(shape, points):
    m = np.zeros(shape, np.uint8)
    cv2.fillPoly(m, [np.array(points, np.int32)], 1)
    return m > 0


def connected(free, seeds):
    """Pixels of the mask free that connect to one of the seeds."""
    _, label = cv2.connectedComponents(free.astype(np.uint8), connectivity=4)
    return np.isin(label, list({int(label[y, x]) for x, y in seeds} - {0}))


def fragments(mask, least):
    """Parts of the mask with fewer pixels than least."""
    _, label, stats, _ = cv2.connectedComponentsWithStats(mask.astype(np.uint8), connectivity=8)
    small = np.flatnonzero(stats[:, 4] < least)
    return np.isin(label, small[small > 0])


def fill_smoothly(value, weight):
    """Fills value where weight is 0 from its surroundings. value is already multiplied by weight."""
    if min(value.shape[:2]) < 3 or weight.min() > 0.999:
        return value / np.maximum(weight, 1e-6)[..., None]
    h, w = weight.shape
    half = ((w + 1) // 2, (h + 1) // 2)
    small_weight = cv2.resize(weight, half, interpolation=cv2.INTER_AREA)
    small = cv2.resize(value, half, interpolation=cv2.INTER_AREA) / np.maximum(small_weight, 1e-6)[..., None]
    known = np.minimum(1, small_weight * 4)
    up = cv2.resize(fill_smoothly(small * known[..., None], known), (w, h), interpolation=cv2.INTER_LINEAR)
    return value + up * (1 - weight)[..., None]


def cheapest_path(cost, bend):
    """Row per column of the cheapest line from left to right. One step up or down costs bend."""
    h, w = cost.shape
    reach = len(bend) // 2
    total, back = cost.copy(), np.zeros(cost.shape, np.int32)
    for x in range(1, w):
        p = np.pad(total[:, x - 1], reach, constant_values=1e9)
        options = np.stack([p[i:i + h] + bend[i] for i in range(len(bend))])
        back[:, x] = options.argmin(0) - reach
        total[:, x] += options.min(0)
    line = np.zeros(w, np.int32)
    line[-1] = total[:, -1].argmin()
    for x in range(w - 1, 0, -1):
        line[x - 1] = np.clip(line[x] + back[line[x], x], 0, h - 1)
    return line


def join(left, right):
    """Joins two pictures of the same place along the line where they differ least."""
    cost = cv2.blur(np.abs(left - right).sum(2) + 1, (3, 3))
    line = cheapest_path(cost.T, (0, 0, 0))
    m = (np.arange(left.shape[1])[None, :] < line[:, None]).astype(np.float32)
    m = cv2.GaussianBlur(m, (0, 0), 0.8)[..., None]
    return left * m + right * (1 - m)


def soften(solid, img):
    """Coverage along the edge of a mask. The drawn outlines are nearly black, so the brightness of a pixel tells how
    much of the background shines through."""
    light, hard = luma(img), solid.astype(np.uint8)
    ring = (cv2.dilate(hard, disc(5)) > 0) & (cv2.erode(hard, disc(5)) == 0)
    outside = np.where(cv2.dilate(hard, np.ones((3, 3), np.uint8)) > 0, 0, light)
    around = cv2.dilate(outside, np.ones((9, 9), np.uint8))
    outline = cv2.erode(light, disc(5))
    a = np.clip((around * 0.94 - light) / np.maximum(around * 0.94 - outline, 12), 0, 1)
    plain = cv2.GaussianBlur(solid.astype(np.float32), (0, 0), 0.8)
    drawn = (around - outline > 45) & (around > 0)
    edge = np.where(drawn, np.where(solid, np.maximum(a, plain * 0.9 + 0.1 * a), np.minimum(a, plain * 1.6)), plain)
    return cv2.GaussianBlur(np.where(ring, edge, solid).astype(np.float32), (0, 0), 0.45)


def bleed(rgb, alpha):
    """Carries the colours of the opaque part outwards, so that filtering does not pick up the old background."""
    known = (alpha > 0.9).astype(np.float32)
    total, out, done = rgb * known[..., None], np.full_like(rgb, 64), known > 0
    out[done] = rgb[done]
    for sigma in (1, 2, 4, 8, 16):
        w = cv2.GaussianBlur(known, (0, 0), sigma)
        near = ~done & (w > 1e-3)
        out[near] = (cv2.GaussianBlur(total, (0, 0), sigma) / np.maximum(w, 1e-6)[..., None])[near]
        done |= near
    return out


def stretch(src, start, last, end, amount):
    """Pulls the rows start to last down to end. amount is given per column, 0 keeps the picture as it is. Also returns
    the share of the old height per column."""
    h, w = src.shape[:2]
    share = 1 - (1 - (last - start) / (end - start)) * amount
    rows = np.arange(h, dtype=np.float32)[:, None]
    y = np.where(rows > start, start + (rows - start) * share[None, :], rows).astype(np.float32)
    x = np.tile(np.arange(w, dtype=np.float32), (h, 1))
    return cv2.remap(src, x, y, cv2.INTER_CUBIC), share


# ---------------------------------------------------------------------------------------------------------------------
# One painting out of three

EDGE = 6            # Columns averaged at a joint to measure its colour.
SMOOTH_ROWS = 5.0   # Sigma of the row filter. Small, so the horizon and the hedge keep their own steps.
SPREAD = 620        # Columns on either side over which a colour step fades out.
# Rows of the same line left and right of a joint: open sky, skyline, bush tops, far edge of the field, hedge. Both
# joints show the same scenery at the same height.
LINES_LEFT = (600, 691, 748, 784, 880)
LINES_RIGHT = (600, 682, 733, 783, 880)
BEND = 260          # Columns over which the bend fades out.


def bend(part, lines, meet, at_right_edge):
    """Shifts rows near a joint, so that the lines of this side reach the heights in meet."""
    h, w = part.shape[:2]
    rows = np.arange(h, dtype=np.float32)
    shift = np.interp(rows, meet, np.subtract(lines, meet))
    for i in range(BEND):
        column = w - 1 - i if at_right_edge else i
        source = rows + shift * (1 - ease(i / BEND))
        for c in range(3):
            part[:, column, c] = np.interp(source, rows, part[:, column, c])


def match(left, right):
    """Moves both sides of a joint to their common colour, fading out with distance."""
    step = right[:, :EDGE].mean(axis=1) - left[:, -EDGE:].mean(axis=1)
    step = cv2.GaussianBlur(step[:, None], (1, 31), sigmaX=1, sigmaY=SMOOTH_ROWS, borderType=cv2.BORDER_REPLICATE)
    fade = (1 - ease(np.arange(SPREAD) / SPREAD)) * 0.5  # Half of the step at the joint, none at SPREAD.
    right[:, :SPREAD] -= step * fade[None, :, None].astype(np.float32)
    left[:, -SPREAD:] += step * fade[None, ::-1, None].astype(np.float32)


def joined_painting():
    """The parts already meet edge to edge: wall, hedge, kerb and clouds line up within a pixel or two. The distant
    hills and bushes sit up to 15 px higher on the right of a joint, so both sides bend to the height between them. The
    colours step too, so the step is measured per row and spread over both sides. Nothing overlaps, and every painted
    stroke stays sharp."""
    parts = [load(name)[:KERB_FOOT] for name in PARTS]
    meet = np.add(LINES_LEFT, LINES_RIGHT) / 2
    for left, right in zip(parts, parts[1:]):
        bend(left, LINES_LEFT, meet, at_right_edge=True)
        bend(right, LINES_RIGHT, meet, at_right_edge=False)
        match(left, right)
    whole = np.concatenate(parts, axis=1)
    return np.clip(np.round(whole[:, : whole.shape[1] // 4 * 4]), 0, 255)


# ---------------------------------------------------------------------------------------------------------------------
# The scenery behind the forge

def flood_sky(img, seeds, least_blue):
    """Everything that connects to the seeds without a visible step in colour."""
    calm = cv2.bilateralFilter(img.astype(np.uint8), 7, 18, 5)
    m = np.zeros((img.shape[0] + 2, img.shape[1] + 2), np.uint8)
    for x, y in seeds:
        if not m[y + 1, x + 1] and calm[y, x, 0] > least_blue:
            cv2.floodFill(calm, m, (x, y), 0, (3, 3, 3), (3, 3, 3), 4 | (255 << 8) | cv2.FLOODFILL_MASK_ONLY)
    return m[1:-1, 1:-1] > 0


def top_seeds(img):
    return [(x, y) for x in range(20, img.shape[1], 40) for y in (3, 30) if img[y, x, 0] > 120]


FORGE_LEFT = 4386
TAVERN_SIDE = (2262, 2335)      # Open scenery right of the tavern. The same strip continues right of the forge.
HILLS = (2590, 3536)            # Open scenery that fills the place of the forge.


def without_forge(img):
    """The painting with sky, hills and fields where the forge, its chimney and its smoke were. Only rows above the
    walls count."""
    img = img.copy()
    h, w = img.shape[:2]
    rows = np.arange(h, dtype=np.float32)
    row = rows[:, None]
    sky = flood_sky(img, top_seeds(img), 0)
    side, end = TAVERN_SIDE
    start = side + PERIOD

    # The strip right of the tavern, once its colour is moved over.
    step = (img[:, end + PERIOD:end + PERIOD + 50] - img[:, end:end + 50]).mean(1)
    strip = img[:, side:end] + cv2.GaussianBlur(step.reshape(h, 1, 3), (0, 0), 14)
    use = (~(sky[:, start:end + PERIOD] & (row < 690)) & (row > 450)).astype(np.float32)
    use = cv2.GaussianBlur(cv2.dilate(use, np.ones((9, 9), np.uint8)), (0, 0), 2)
    use *= np.where(row > 712, ease((end + PERIOD - np.arange(start, end + PERIOD)) / 46.0), 1)
    img[:, start:end + PERIOD] += (strip - img[:, start:end + PERIOD]) * use[..., None]

    # The hills between the first two paintings, bent to meet both sides and lower in the middle.
    width = start - FORGE_LEFT + 50
    u = np.linspace(0, 1, width, dtype=np.float32)
    at_left = np.interp(rows, (0, 400, 712, 826, 900, 1167), (0, 400, 711, 818, 900, 1167))
    at_right = np.interp(rows, (0, 400, 701, 838, 900, 1167), (0, 400, 722, 816, 900, 1167))
    between = np.interp(rows, (0, 400, 690, 800, 900, 1167), (0, 400, 655, 790, 900, 1167))
    middle = ease(np.minimum(u, 1 - u) / 0.28)
    y = (at_left[:, None] * (1 - u) + at_right[:, None] * u) * (1 - middle) + between[:, None] * middle
    x = np.tile(HILLS[0] + u * (HILLS[1] - HILLS[0]), (h, 1))
    fill = cv2.remap(img, x.astype(np.float32), y.astype(np.float32), cv2.INTER_CUBIC)

    smoke = polygon((h, w), [(4900, 350), (4930, 230), (4960, 120), (5000, 0), (5290, 0), (5230, 110), (5150, 220), (5110, 350)])
    hole = np.zeros((h, w), np.uint8)
    hole[:, FORGE_LEFT:start + 6] = 1
    hole[sky & ~smoke & (row < 700)] = 0
    hole[745:905, FORGE_LEFT:4432] = 0
    hole = cv2.morphologyEx(hole, cv2.MORPH_OPEN, np.ones((5, 5), np.uint8))
    keep = 1 - cv2.dilate(hole, np.ones((9, 9), np.uint8))

    # Slow differences in colour between the painting and the fill are carried into the hole.
    pad = 260
    window = slice(FORGE_LEFT - pad, FORGE_LEFT + width + pad)
    patch = np.concatenate([fill[:, 1:pad + 1][:, ::-1], fill, fill[:, -pad - 1:-1][:, ::-1]], axis=1)
    known = keep[:, window].astype(np.float32)
    known[905:] = 0
    weight = cv2.GaussianBlur(known, (0, 0), 26)
    tone = cv2.GaussianBlur((img[:, window] - patch) * known[..., None], (0, 0), 26) / np.maximum(weight, 1e-4)[..., None]
    near = np.zeros_like(known)
    near[:, pad - 40:pad + width + 40] = 1
    sure = ((known > 0) & (near > 0)).astype(np.float32)
    patch += cv2.GaussianBlur(fill_smoothly((tone * sure[..., None]).astype(np.float32), sure), (0, 0), 10)

    band = np.full((h, 1), 46.0)
    band[745:850] = 20
    band = cv2.GaussianBlur(band, (1, 31), 0)
    a = ease(cv2.distanceTransform(keep[:, window], cv2.DIST_L2, 5) / band)[..., None]
    out = img.copy()
    out[:905, window] = (img[:, window] * a + patch * (1 - a))[:905]
    return np.clip(out, 0, 255).astype(np.float32)


# ---------------------------------------------------------------------------------------------------------------------
# The forge

FORGE_OUTLINE = [
    (4386, 694), (4388, 676), (4462, 452), (4540, 458), (4600, 464), (4760, 474), (4926, 474), (4922, 402), (4924, 362),
    (4946, 334), (5066, 336), (5066, 380), (5060, 400), (5064, 468), (5140, 458), (5216, 450), (5226, 488), (5324, 680),
    (5322, 704), (5286, 706), (5284, 738), (5268, 742), (5268, 964),
    *[(5252 + 70 * np.cos(t), 1039 + 70 * np.sin(t)) for t in np.linspace(-1.35, 1.75, 24)],  # The wheel
    (5200, 1108), (4512, 1108), (4506, 1098), (4446, 1097), (4444, 738), (4428, 738), (4426, 706), (4392, 704)]


def forge(img):
    h, w = img.shape[:2]
    rows, cols = np.arange(h)[:, None], np.arange(w)[None, :]
    inside = polygon((h, w), FORGE_OUTLINE)
    # Light pixels that reach the outside before they meet the drawn outline are not forge.
    free = ~(inside & (luma(img) < 92)) & (cols > 4330) & (cols < 5400) & (rows < 1098)
    solid = inside & ~connected(free, [(4340, 600), (5390, 600), (5390, 900), (4512, 880), (4512, 772), (4700, 300), (5200, 300)])
    solid &= ~fragments(solid, 400)
    solid = cv2.morphologyEx(solid.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((3, 3), np.uint8)) > 0
    alpha = soften(solid, img)
    # Its floor fades into the pavement.
    alpha = alpha * np.where((cols > 4512) & (cols < 5200), 1 - ease((rows - 1099) / 8.0), 1)
    return bleed(img, alpha), alpha


HEARTH = [(4938, 943), (4938, 902), (4940, 880), (4948, 862), (4962, 850), (4982, 844), (4998, 842), (5014, 844), (5034, 850),
          (5048, 862), (5056, 880), (5058, 902), (5058, 943)]


def fire(img):
    """Splits the hearth into the dark hollow with its logs and the light of the flames. Added up in linear light, both
    give the painting again."""
    h, w = img.shape[:2]
    x0, y0, x1, y1 = BOXES["ForgeFire.png"]
    part = img[y0:y1, x0:x1]
    hollow = polygon((h, w), HEARTH)[y0:y1, x0:x1]
    # The hollow without flames: the brown at its top and sides, a little redder toward the logs.
    rows = np.arange(y0, y1)[:, None]
    cold = np.median(img[848:858, 4980:5012].reshape(-1, 3), axis=0) * 0.86
    cold = cold + (np.array([22, 44, 104], np.float32) - cold) * ease((rows - 862) / 70.0)[..., None]
    dark = np.where(cv2.erode(hollow.astype(np.uint8), disc(3))[..., None] > 0, np.minimum(part, cold), part)
    mask = cv2.GaussianBlur(cv2.erode(hollow.astype(np.uint8), disc(3)).astype(np.float32), (0, 0), 1.0)[..., None]
    base = img.copy()
    base[y0:y1, x0:x1] = part * (1 - mask) + dark * mask
    light = np.clip(to_linear(part) - to_linear(base[y0:y1, x0:x1]), 0, 1)
    glow = np.zeros_like(img)
    glow[y0:y1, x0:x1] = from_linear(light)
    return base, glow


def smoke(img):
    """The smoke is yellower than the sky around it. How much yellower tells how thick it is."""
    h, w = img.shape[:2]
    rows, cols = np.arange(h)[:, None], np.arange(w)[None, :]
    yellow = cv2.GaussianBlur((img[..., 1] + img[..., 2]) / 2 - img[..., 0], (0, 0), 1.5)
    plume = polygon((h, w), [(4960, 345), (4962, 280), (4980, 200), (5040, 175), (5090, 100), (5110, 40), (5160, 0), (5290, 0),
                             (5270, 70), (5190, 200), (5130, 230), (5080, 290), (5040, 345)])
    plume = cv2.GaussianBlur(plume.astype(np.float32), (0, 0), 9)
    x0, y0, x1, y1 = 4800, 0, 5420, 330
    around = (plume[y0:y1, x0:x1] < 0.02).astype(np.float32)
    sky = fill_smoothly((yellow[y0:y1, x0:x1] * around)[..., None].repeat(3, 2), around)[..., 0]
    thick = np.zeros((h, w), np.float32)
    thick[y0:y1, x0:x1] = np.clip((yellow[y0:y1, x0:x1] - sky) / 60.0, 0, 1)
    thick[y1:350] = thick[y1 - 1]
    alpha = cv2.GaussianBlur(thick, (0, 0), 1.2) * plume * ease((rows - 10) / 190.0) * ease((352 - rows) / 14.0)
    # A greyer violet than in the painting, because the lower chimney stands in front of the bright part of the sky.
    return np.full_like(img, 1) * np.array([158, 146, 166], np.float32), 1.25 * alpha * np.where(cols < 5300, 1, 0)


# ---------------------------------------------------------------------------------------------------------------------
# Door leaves. The paintings show both doors open and nearly edge-on, so the closed leaves are put together here from the
# planks of the tavern door, with new outlines and ironwork.

LEAF = [(1553, 886), (1598, 896), (1598, 1082), (1553, 1096)]   # The painted tavern door.
PLANKS = [(1555, 1565), (1568, 1576), (1579, 1586), (1590, 1596)]
INK = (20, 22, 28)


def door(img, width, height, planks, tint, straps, handle, seed):
    """A closed leaf with its hinges on the left, drawn at four times and returned at twice the painted size."""
    random = np.random.default_rng(seed)
    square = np.array([(1553, 0), (1598, 0), (1598, height), (1553, height)], np.float32)
    leaf = cv2.warpPerspective(img, cv2.getPerspectiveTransform(np.array(LEAF, np.float32), square), (1700, height), flags=cv2.INTER_CUBIC)
    share = height / 211
    # Straps and handle hide the wood in these rows. Wood from just above goes there.
    for top, bottom in ((28, 54), (92, 128), (158, 190)):
        a, b = int(top * share), int(bottom * share)
        n = b - a
        t = ease(np.arange(n) / 8.0)[:, None, None] * ease((n - 1 - np.arange(n)) / 8.0)[:, None, None]
        source = leaf[a - n:a] if a >= n else leaf[b:b + n][::-1]
        leaf[a:b] = leaf[a:b] * (1 - t) + source * t
    k = 4
    out = np.zeros((height * k, width * k, 3), np.float32)
    edges = np.linspace(0, width * k, planks + 1).round().astype(int)
    order = [0, 2, 1, 3, 1, 0, 2, 3]
    for i in range(planks):
        a, b = PLANKS[order[i % len(order)]]
        wood = leaf[:, a:b] if i % 2 else leaf[:, a:b][:, ::-1]
        wood = np.roll(wood, int(random.integers(-14, 15)), axis=0) * random.uniform(0.93, 1.07)
        out[:, edges[i]:edges[i + 1]] = cv2.resize(wood, (edges[i + 1] - edges[i], height * k), interpolation=cv2.INTER_CUBIC)
    # Down to the calm brown of wood in the evening light. The painted leaf is lit from inside.
    grey = luma(out)[..., None]
    out = (grey + (out - grey) * 0.72) * np.array(tint, np.float32)
    out *= (0.74 + 0.26 * ease(np.linspace(0, 3.2, height * k)))[:, None, None]

    def line(points, thick):
        points = np.array(points, np.float32) * k
        cv2.polylines(out, [np.round(points * 16).astype(np.int32)], False, INK, round(thick * k), cv2.LINE_AA, 4)

    for i in range(1, planks):
        x = edges[i] / k
        line([(x + random.uniform(-0.4, 0.4), y) for y in np.linspace(-2, height + 2, 9)], 1.5)
    for y, length, thick in straps:
        box = [(-2, y - thick / 2), (length - 5, y - thick / 2 + 1), (length, y), (length - 5, y + thick / 2 - 1), (-2, y + thick / 2)]
        iron = np.array(box) * k
        cv2.fillPoly(out, [iron.astype(np.int32)], (58, 62, 66), cv2.LINE_AA)
        cv2.line(out, (0, int((y - thick / 4) * k)), (int((length - 7) * k), int((y - thick / 4 + 1) * k)), (92, 98, 104), k, cv2.LINE_AA)
        line(box, 1.5)
        for x in np.linspace(9, length - 12, 3):
            cv2.circle(out, (int(x * k), int(y * k)), int(1.7 * k), INK, -1, cv2.LINE_AA)
            cv2.circle(out, (int((x - 0.4) * k), int((y - 0.5) * k)), int(0.8 * k), (120, 126, 132), -1, cv2.LINE_AA)
    x, y = handle
    centre = (int(x * k), int(y * k))
    cv2.ellipse(out, centre, (int(4.6 * k), int(6.2 * k)), 0, 0, 360, INK, int(4.4 * k), cv2.LINE_AA)
    cv2.ellipse(out, centre, (int(4.6 * k), int(6.2 * k)), 0, 0, 360, (84, 90, 96), int(1.9 * k), cv2.LINE_AA)
    cv2.circle(out, (centre[0], int((y - 6.2) * k)), int(3.2 * k), INK, -1, cv2.LINE_AA)
    cv2.circle(out, (centre[0], int((y - 6.6) * k)), int(1.8 * k), (104, 110, 116), -1, cv2.LINE_AA)
    line([(0.9, 0), (0.9, height)], 1.8)
    line([(width - 0.9, 0), (width - 0.9, height)], 1.8)
    line([(0, 0.8), (width, 0.8)], 1.6)
    line([(0, height - 0.8), (width, height - 0.8)], 1.6)
    return cv2.resize(out, (width * 2, height * 2), interpolation=cv2.INTER_AREA)


# ---------------------------------------------------------------------------------------------------------------------
# The street

def street(img, open_):
    """Fills the place of the forge with wall and hedge, then cuts out sky and fields."""
    h, w = img.shape[:2]
    rows, cols = np.arange(h)[:, None], np.arange(w)[None, :]
    near = img.copy()
    near[:862, 4330:5400] = open_[:862, 4330:5400]
    r = slice(862, 1108)
    # Right part: the wall right of the tavern is the same wall. Left of it the start of the hedge, 562 px further left.
    tone = cv2.GaussianBlur((img[r, 5330:5380] - img[r, 2344:2394]).mean(1)[:, None], (0, 0), 20)
    hedge = img[r, 5262:5820].copy()
    right = np.concatenate([img[r, 2214:2344] + tone, img[r, 5330:5400]], axis=1)
    right = np.concatenate([hedge[:, :500], join(hedge[:, 500:558], right[:, :58]), right[:, 58:]], axis=1)  # From 4700
    # Left part: more of the wall left of the field road, from 2423.
    left = img[r, 2423:2859].copy()                                                                          # From 4384
    left[:, :56] = join(img[r, 4384:4440], left[:, :56])
    wall = near[r, 4384:5400].copy()
    wall[:, 316:] = right
    wall[90:, :376] = left[90:, :376]
    wall[90:, 376:436] = join(left[90:, 376:], right[90:, 60:120])
    wall[:96, :316] = open_[862:958, 4384:4700]
    near[r, 4384:5400] = wall

    light = luma(near)
    # Sky, also through the tree and the ironwork of the gate, and all scenery above the hedges.
    holes = [(900, 470), (930, 520), (1005, 470), (1015, 560), (960, 560), (905, 600), (620, 610), (655, 660), (700, 640),
             (320, 640), (7245, 490), (7268, 492), (7225, 490)]
    clear = flood_sky(near, top_seeds(near) + holes, 95)
    clear |= (cols > 2268) & (cols < 6505) & (rows < 850)
    band = (cols > 2176) & (cols < 6560) & (rows >= 640) & (rows < 862) & (light >= 74)
    clear |= connected(band, [(x, 846) for x in range(2262, 6510, 12)])

    # Down to the hedges: field that connects to the scenery without crossing the drawn outline. Gaps of up to 5 px in
    # the outline count as closed.
    x0, x1, y0, y1 = 2219, 6527, 846, 975
    part, yy, xx = light[y0:y1, x0:x1], rows[y0:y1] * np.ones((1, x1 - x0)), cols[:, x0:x1] * np.ones((y1 - y0, 1))
    free = ~grow(part < 92, 5) & ((yy < 892) | ((xx > 3640) & (xx < 4720))) & (yy < 970)
    _, label = cv2.connectedComponents(free.astype(np.uint8), connectivity=4)
    ids = np.unique(label[(yy < 852) & (label > 0)])
    field = np.zeros((h, w), bool)
    field[y0:y1, x0:x1] = grow(np.isin(label, ids), 5) & ((part >= 92) | (yy < 856))
    # The hedge is green and the wheat behind its end is orange.
    warm = cv2.blur(((near[..., 2] - near[..., 1] > 24) & (near[..., 2] > 125)).astype(np.float32), (7, 7)) > 0.5
    field |= warm & (cols > 3590) & (cols < 3676) & (rows >= 846) & (rows < 958) & ~((cols > 3668) & (rows > 921))
    # Where no hedge grows, everything above the drawn top line of the wall.
    xs = np.arange(4322, 4700)
    top = 948 + cheapest_path(light[948:976][:, xs], (4, 0, 4))
    field[:, 4322:4694] = ((rows < top[None, :] - 1) & (rows >= 846))[:, :372]

    yard = (cols >= x0) & (cols < x1) & (rows >= y0) & (rows < y1)
    clear = (clear & ~yard) | field
    # The opening between the two posts.
    clear |= polygon((h, w), [(3676, 846), (4322, 846), (4322, 921), (4244, 921), (3757, 921), (3676, 921)])
    gap = polygon((h, w), [(3700, 850), (4300, 850), (4300, 921), (4242, 921), (4243, 950), (4248, 955), (4247, 1000), (4245, 1040),
                           (4246, 1094), (3755, 1094), (3754, 1040), (3752, 990), (3752, 955), (3757, 950), (3757, 921), (3700, 921)])
    clear |= gap
    clear |= fragments(~clear, 900)
    clear &= ~fragments(clear & (rows > 846), 80)
    # The drawn outline belongs to the street, also where a cut went through it.
    solid = ~clear
    fence_or_wall = (cols > 3640) & (cols < 4700) & (rows > 924) & (rows < 1100)
    for _ in range(3):
        solid |= grow(solid, 3) & (light < 74) & ~fence_or_wall
    solid = cv2.morphologyEx(solid.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((3, 3), np.uint8)) > 0

    alpha = soften(solid, near)
    # The field road runs softly into the pavement.
    road = (cols > 3740) & (cols < 4262)
    alpha = np.where(road & (((rows > 1070) & gap) | (rows >= 1094)), ease((rows - 1086) / 14.0), alpha).astype(np.float32)
    return bleed(near, alpha), alpha


# ---------------------------------------------------------------------------------------------------------------------
# Fields, hills and sky

CREST = [(2262, 838), (2330, 846), (2400, 852), (2470, 852), (2500, 848), (2600, 826), (2700, 805), (2800, 792), (2900, 786),
         (3000, 788), (3100, 792), (3200, 797), (3300, 805), (3400, 816), (3500, 815), (3600, 818)]
CREST = [(2100, 820), *CREST, (3700, 824), (3780, 833), (3900, 845), (3950, 850), (4000, 853), (4060, 850), (4100, 848),
         (4150, 846), (4230, 845), (4300, 838), (4350, 833), (4450, 823), (4550, 807), (4650, 798), (4750, 797), (4850, 800),
         (4950, 805), (5050, 814), (5150, 824), (5200, 831), *[(x + PERIOD, y) for x, y in CREST if x + PERIOD < 6540],
         (6600, 820), (6800, 830)]


def fields(img, open_):
    """The near fields up to their crest. They continue behind walls, posts and hedges, which parallax uncovers."""
    h, w = img.shape[:2]
    x = np.arange(w)
    # Away from the road the hedge hid the lower part, so the visible part stretches down to the wall.
    away = np.maximum(ease((3560 - x) / 200.0), ease((x - 4460) / 200.0))
    out, share = stretch(open_, 815, 860, 890, away)
    crest = np.interp(x, *zip(*CREST)) + 3
    crest = np.where(crest > 815, 815 + (crest - 815) / share, crest)

    ears = img[862:962, 4330:4438]
    ears = np.concatenate([ears[:, ::-1], ears], axis=1)

    def sow(x0, x1, fade_left, fade_right):
        n = x1 - x0
        tile = np.concatenate([ears] * (n // ears.shape[1] + 1), axis=1)[:, :n]
        t = np.ones((100, n)) * ease(np.arange(n) / fade_left)
        if fade_right:
            t[:34] *= ease((n - 1 - np.arange(n)) / fade_right)
        t = (t * ease(np.arange(100) / 18.0)[:, None])[..., None]
        out[862:962, x0:x1] = out[862:962, x0:x1] * (1 - t) + tile * t

    def carry(x0, x1, drop, side, top, overlap):
        """Continues a fence behind its post: repeats the columns x0 to x1 to one side, drop rows lower."""
        width = x1 - x0
        piece = out[:, x0:x1].copy()
        t = np.ones(width) * ease((np.arange(h) - top) / 14.0)[:, None]
        t *= ease((np.arange(width) + 1) / overlap if side > 0 else (width - np.arange(width)) / overlap)
        for k in range(1, 5):
            at = x0 + side * k * (width - overlap)
            down = round(k * drop * (width - overlap) / width)
            rows = np.clip(np.arange(h) - down, 0, h - 1)
            out[:1096, at:at + width] += ((piece[rows] - out[:, at:at + width]) * t[..., None])[:1096]

    sow(3440, 3668, 60, 0)
    sow(4226, 4816, 16, 60)
    out[930:, 4218:4243] = img[930:, 4218:4243]
    carry(3762, 3830, 18, -1, 880, 8)
    carry(4218, 4243, 11.5, 1, 936, 5)
    return out, ease((np.arange(h)[:, None] - crest[None, :] + 1.5) / 3.0).astype(np.float32)


SKYLINE = [(2262, 701), (2300, 698), (2400, 722), (2500, 738), (2600, 722), (2700, 695), (2800, 672), (2900, 682), (3000, 688),
           (3100, 676), (3200, 660), (3300, 680), (3400, 698), (3486, 720), (3600, 707), (3700, 694), (3800, 722), (3900, 743),
           (3950, 750), (4000, 742), (4100, 725), (4160, 720), (4230, 727), (4300, 723), (4386, 712)]
SKYLINE_BEHIND_FORGE = [(4450, 708), (4550, 703), (4640, 708), (4750, 715), (4850, 705), (4950, 694), (5010, 692), (5100, 706),
                        (5200, 700), (5248, 699)]
FAR = slice(1231, 7300)     # Columns in which hills and sky are known, once they repeat to both sides.


def far_scenery(open_):
    """Hills with their coverage, and the sky behind them."""
    h, w = open_.shape[:2]
    rows, x = np.arange(h)[:, None], np.arange(w)

    # The buildings at both ends hide the scenery. It repeats, so both sides continue it.
    def carried(at, shift):
        step = (open_[:, at:at + 60] - open_[:, at + shift:at + shift + 60]).mean(1)
        return cv2.GaussianBlur(step[:, None], (0, 0), 16)
    wide = open_.copy()
    wide[:, 6500:7300] = open_[:, 3514:4314] + carried(6440, -PERIOD)
    wide[:, 1230:2275] = open_[:, 1230 + PERIOD:2275 + PERIOD] + carried(2275, PERIOD)

    # The hills go on a little behind the crest of the fields.
    everywhere = np.ones(w, np.float32)
    valley = (ease((x - 3700) / 150.0) * ease((4460 - x) / 150.0))[None, :, None].astype(np.float32)
    hills = stretch(wide, 800, 858, 890, everywhere)[0] * (1 - valley) + stretch(wide, 800, 843, 890, everywhere)[0] * valley

    # The skyline: the strongest step from bright to dark near a guide.
    guide = SKYLINE + SKYLINE_BEHIND_FORGE + [(px + PERIOD, y) for px, y in SKYLINE]
    guide = [(px - PERIOD, y) for px, y in guide if 1200 < px - PERIOD < 2262] + guide
    guide = np.interp(x, *zip(*guide))
    light = luma(cv2.GaussianBlur(wide, (0, 0), 1.2))
    step = np.zeros_like(light)
    step[3:-3] = light[:-6] - light[6:]
    offsets = range(-24, 25)
    cost = np.stack([0.25 * abs(o) - step[np.clip(np.round(guide + o).astype(int), 0, h - 1), x] for o in offsets])
    line = guide.copy()
    line[FAR] += cheapest_path(cost[:, FAR], (6, 3, 0, 3, 6)) - 24
    line[:FAR.start], line[FAR.stop:] = line[FAR.start], line[FAR.stop - 1]
    alpha = ease((rows - line[None, :] + 1.5) / 3.0).astype(np.float32)

    # The windmill rises above the skyline. Its sails are what differs from the sky beside it.
    mills = np.zeros((h, w), bool)
    for shift in (0, -PERIOD, PERIOD):
        area = np.zeros((h, w), np.uint8)
        for a, b in (((4238, 630), (4350, 742)), ((4342, 630), (4238, 738))):
            cv2.line(area, (a[0] + shift, a[1]), (b[0] + shift, b[1]), 1, 30)
        area = (area > 0) | polygon((h, w), np.add([(4262, 700), (4276, 678), (4292, 658), (4330, 690), (4330, 780), (4262, 780)], (shift, 0)))
        mills |= area
        beside = np.r_[4170 + shift:4225 + shift, 4356 + shift:4380 + shift]
        if beside.min() < 0 or beside.max() >= w:
            continue
        sky = np.repeat(np.median(wide[699:700, beside], axis=1), h, axis=0)
        sky[:600] = 0
        sky[600:700] = np.median(wide[600:700, beside], axis=1)
        differs = np.abs(wide - sky[:, None]).sum(2)
        tower = polygon((h, w), np.add([(4266, 700), (4278, 680), (4291, 662), (4326, 690), (4328, 780), (4264, 780)], (shift, 0)))
        alpha = np.maximum(alpha, np.where(area & (rows < 760), ease((differs - 22) / 45.0), 0))
        alpha = np.maximum(alpha, cv2.GaussianBlur(tower.astype(np.float32), (0, 0), 0.8))

    known = ((rows < line[None, :] - 7) & ~(cv2.dilate(mills.astype(np.uint8), np.ones((9, 9), np.uint8)) > 0))[:820, FAR].astype(np.float32)
    sky = fill_smoothly(wide[:820, FAR] * known[..., None], known)
    soft = cv2.GaussianBlur(known, (0, 0), 3)[..., None] * known[..., None]
    wide[:820, FAR] = sky * soft + cv2.GaussianBlur(sky, (0, 0), 5) * (1 - soft)
    return hills, alpha.astype(np.float32), wide


def main():
    OUTPUT.mkdir(parents=True, exist_ok=True)
    painting = joined_painting()
    save(SOURCE / "joined-street.png", painting)
    open_ = without_forge(painting)
    hills, hills_alpha, sky = far_scenery(open_)
    hearth, flames = fire(painting)
    layers = {
        "StreetFront.png": street(painting, open_),
        "Forge.png": forge(hearth),
        "ForgeFire.png": (flames, None),
        "ForgeSmoke.png": smoke(painting),
        "StreetFields.png": fields(painting, open_),
        "StreetHills.png": (hills, hills_alpha),
        "StreetSky.png": (sky, None),
    }
    rgb, alpha = layers["StreetFront.png"]
    layers["StreetFront.png"] = worn_pavement(rgb), alpha
    for name, (rgb, alpha) in layers.items():
        x0, y0, x1, y1 = BOXES[name]
        save(OUTPUT / name, rgb[y0:y1, x0:x1], None if alpha is None else alpha[y0:y1, x0:x1])

    save(OUTPUT / "TavernDoor.png", door(painting, 130, 211, 7, (1.0, 1.0, 1.0), [(41, 104, 11), (172, 104, 11)], (117, 104), 3))
    save(OUTPUT / "ChurchDoor.png", door(painting, 62, 241, 4, (0.86, 0.80, 0.84), [(96, 46, 10), (200, 46, 10)], (52, 160), 8))

    tile = load("s4-cobbles.jpeg")
    save(OUTPUT / "StreetCobbles.png", cv2.resize(tile, (1024, 1024), interpolation=cv2.INTER_AREA))


if __name__ == "__main__":
    main()
