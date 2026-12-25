# /// script
# requires-python = ">=3.11"
# dependencies = ["numpy>=2", "opencv-python-headless>=4.10"]
# ///
"""Make the maps that dirty and age the village street, and age the painted pavement for build_village_backdrop.py.

Writes to game/Assets/_Project/Village/:

    StreetEarth.png   packed earth, 1024 x 1024, repeats. Made from the painted road dirt of the forest: its green patches
                      and slow changes in tone are taken out, and it gets the colour of the earth between the cobbles.
    StreetWear.png    where the street is worn, 8192 x 512. One picture over the whole street, so nothing in it repeats.

Channels of StreetWear.png:

    red     how high the earth lies. 0 fills the joints only, 1 buries the stones.
    green   moss
    blue    tone of each stone, 0.5 is unchanged
    alpha   cracks, soot and stains, 1 is clean

It covers AREA in world units and follows single stones, so it needs CobblesRelief.png from build_village_relief.py and
the tile size of the street mesh. PaintedStreet.shader lays both maps over the clean cobbles.

Run from the repository root:
    uv run tools/pipeline/build_village_wear.py
"""

from pathlib import Path

import cv2
import numpy as np

PROJECT = Path(__file__).resolve().parents[2] / "game" / "Assets" / "_Project"
VILLAGE = PROJECT / "Village"
ROAD_DIRT = PROJECT / "Forest" / "Textures" / "ForestRoadDirtNeon.png"

# Keep these equal to VillageStreet.cs: WearArea, and TileWidth and TileWidth * TileStretch.
AREA = (-8.0, -6.24, 90.0, 4.0)                 # Left, near, right, far
TILE = (4.8, 9.6)
SIZE = (8192, 512)

# Places along the street, in world units.
TREE, FIELD_ROAD, FORGE, GATE = -0.5, 36.4, 44.8, 76.0
DOORS = (12.8, 64.9)

rng = np.random.default_rng(1217)


def load(path):
    return cv2.imdecode(np.fromfile(path, np.uint8), cv2.IMREAD_COLOR).astype(np.float32)


def save(name, img):
    cv2.imencode(".png", np.clip(img + 0.5, 0, 255).astype(np.uint8))[1].tofile(VILLAGE / name)
    print(f"[village] wrote {name} {img.shape[1]}x{img.shape[0]}")


def ease(t):
    t = np.clip(t, 0, 1)
    return t * t * (3 - 2 * t)


def noise(x, z, scale_x, scale_z, octaves=4, source=rng):
    """Fractal value noise in world units, about 0 to 1 with its middle at 0.5."""
    total, weight = np.zeros_like(x), 0.0
    for i in range(octaves):
        u, v = x / scale_x * 2**i + 50, z / scale_z * 2**i + 50
        grid = source.random((int(v.max()) + 3, int(u.max()) + 3), np.float32)
        a, b = np.floor(u), np.floor(v)
        total += cv2.remap(grid, a + ease(u - a), b + ease(v - b), cv2.INTER_LINEAR) * 0.55**i
        weight += 0.55**i
    return np.clip((total / weight - 0.5) * 1.7 + 0.5, 0, 1)


def earth(cobbles, height):
    """The painted road dirt in the colour of the joints. Its needles pass for bits of straw."""
    dirt = cv2.resize(load(ROAD_DIRT), (1024, 1024), interpolation=cv2.INTER_AREA)
    pad = 256
    wide = np.pad(dirt, ((pad, pad), (pad, pad), (0, 0)), mode="wrap")
    # Slow changes would show where the tile repeats, and most of the green sits in them.
    dirt = dirt - cv2.GaussianBlur(wide, (0, 0), 42)[pad:-pad, pad:-pad] * 0.92
    green = np.clip(dirt[..., 1] - dirt[..., 2] - (dirt[..., 1] - dirt[..., 2]).mean(), 0, None)
    dirt += cv2.GaussianBlur(green, (0, 0), 1.5)[..., None] * np.array([0.3, -0.4, 1.0], np.float32)
    dirt -= dirt.reshape(-1, 3).mean(0)
    joints = cobbles[(height < 0.04)]
    joints = joints[joints[:, 1] < joints[:, 2]]        # Without the painted moss.
    return joints.mean(0) * 1.06 + dirt * 1.15


def cells(height):
    """Number of the nearest stone for every texel of the tile, and the middle of each stone. A stone that crosses the edge
    of the tile keeps one number on both sides."""
    size = height.shape[0]
    count, labels, _, middles = cv2.connectedComponentsWithStats((np.tile(height, (3, 3)) > 0.45).astype(np.uint8))
    around = (labels == 0).astype(np.uint8)
    _, nearest = cv2.distanceTransformWithLabels(around, cv2.DIST_L2, 5, labelType=cv2.DIST_LABEL_CCOMP)
    owner = np.zeros(nearest.max() + 1, np.int32)
    owner[nearest[labels > 0]] = labels[labels > 0]
    inner = slice(size, 2 * size)
    return owner[nearest][inner, inner], middles - size


def worn_pavement(painting):
    """Ages the paved strip along the foot of the joined painting, more lightly than the street: people sweep there.
    build_village_backdrop.py calls this for StreetFront.png."""
    source = np.random.default_rng(612)
    top, height, width = 1100, painting.shape[0] - 1100, painting.shape[1]
    strip = painting[top:].copy()
    px, row = np.meshgrid(np.arange(width, dtype=np.float32), np.arange(height, dtype=np.float32))
    x = px / 102.4 - 3                                          # World units, as in VillageStreet.At.
    patches = lambda wide, high, octaves=3: noise(px, row, wide, high, octaves, source)
    near_x = lambda place, reach: np.exp(-(((x - place) / reach) ** 2))

    # Below the feet of the walls and without the grass that hangs over the stones.
    green = cv2.GaussianBlur(strip[..., 1] - strip[..., 2], (0, 0), 1.5)
    stone = ease((row - 8) / 12) * (1 - ease((green - 3) / 8))
    light = strip @ np.array([0.114, 0.587, 0.299], np.float32) / 255
    joints = ease((cv2.GaussianBlur(light, (0, 0), 7) - cv2.GaussianBlur(light, (0, 0), 1.2) - 0.02) / 0.09)
    wide_joints = cv2.GaussianBlur(cv2.dilate(joints, np.ones((3, 5), np.uint8)), (0, 0), 1.2)
    swept = 1 - 0.6 * np.maximum(near_x(DOORS[0], 1.6), near_x(DOORS[1], 1.8))

    grime = 0.19 * ease((patches(150, 26) - 0.4) / 0.4) + 0.16 * ease((patches(34, 9) - 0.5) / 0.3)
    grime += 0.16 * near_x(FORGE, 3.2) * patches(90, 20)
    # Mud from the street on the front of the kerb, and what carts and boots bring in from the fields and the forest.
    mud = 0.30 * ease((row - 48) / 20) * (0.4 + 0.8 * patches(60, 12)) + 0.20 * ease((patches(110, 22) - 0.5) / 0.3)
    mud += 0.28 * np.maximum(near_x(FIELD_ROAD, 3.4), near_x(GATE, 2.6)) * patches(70, 14)
    mud = np.maximum(mud, 0.5 * wide_joints * patches(80, 20))
    moss = wide_joints * ease((patches(130, 40) - 0.42) / 0.3) + 0.5 * ease((patches(60, 14) - 0.66) / 0.2)
    moss *= 1 - 0.8 * np.maximum(near_x(FORGE, 3), near_x(FIELD_ROAD, 2))

    cracks = np.zeros((height, width), np.float32)
    for start in np.arange(40, width - 80, 95) + source.uniform(-40, 40, len(np.arange(40, width - 80, 95))):
        if source.random() > 0.45:
            continue
        steps = np.linspace(0, 1, 6)[:, None]
        reach = np.array([source.uniform(-34, 34), source.uniform(9, 20)])
        path = np.array([start, source.uniform(14, 34)]) + steps * reach
        path[:, 0] += np.cumsum(source.normal(0, 2.2, 6))
        points = np.round(path * 16).astype(int).tolist()
        for p, q in zip(points, points[1:]):
            cv2.line(cracks, p, q, source.uniform(0.35, 0.6), 1, cv2.LINE_AA, 4)

    # The colours follow the painted light, so the shade under the walls and the glow of the doors stay.
    glow = (cv2.GaussianBlur(light, (0, 0), 2) / 0.40)[..., None]
    out = strip * (1 - np.clip(grime, 0, 0.6) * swept)[..., None]
    out += (np.array([54, 74, 92], np.float32) * glow - out) * (np.clip(mud, 0, 0.6) * swept)[..., None]
    out += (np.array([40, 84, 74], np.float32) * glow - out) * (np.clip(moss, 0, 1) * 0.42 * swept)[..., None]
    out *= 1 - np.clip(cracks, 0, 1)[..., None]
    aged = painting.copy()
    aged[top:] = strip + (out - strip) * stone[..., None]
    return aged


def main():
    cobbles = load(VILLAGE / "StreetCobbles.png")
    height = load(VILLAGE / "Stage" / "CobblesRelief.png")[..., 0] / 255
    save("StreetEarth.png", earth(cobbles, height))

    left, near, right, far = AREA
    width, rows = SIZE
    x = left + (np.arange(width, dtype=np.float32) + 0.5) / width * (right - left)
    z = far - (np.arange(rows, dtype=np.float32) + 0.5) / rows * (far - near)
    x, z = np.meshgrid(x, z)

    # Every stone of the street gets its own number, also where the tile repeats.
    nearest, middles = cells(height)
    u, v = x / TILE[0], z / TILE[1]
    column, row = np.floor(u).astype(np.int32), np.floor(v).astype(np.int32)
    at = nearest[np.clip(((1 - (v - row)) * 1024).astype(np.int32), 0, 1023), np.clip(((u - column) * 1024).astype(np.int32), 0, 1023)]
    centre_x = (column + middles[at, 0] / 1024) * TILE[0]
    centre_z = (row + 1 - middles[at, 1] / 1024) * TILE[1]
    key = np.round(centre_x * 50).astype(np.int64) * 100000 + np.round(centre_z * 50).astype(np.int64)
    _, first, stone = np.unique(key, return_index=True, return_inverse=True)
    stone = stone.reshape(key.shape)
    count = len(first)
    stone_x, stone_z = centre_x.ravel()[first], centre_z.ravel()[first]

    near_x = lambda place, reach: np.exp(-(((x - place) / reach) ** 2))
    kerb = ease((z - 1.7) / 2.3)

    # Earth. Broad drifts, a gutter at the kerb, two cart tracks, and what is carried in from the field road and the gate.
    drift = noise(x, z, 7.5, 5.0)
    fine = noise(x, z, 1.1, 1.6, 3)
    wander = 0.35 * np.sin(x * 0.11 + 1) + 0.25 * np.sin(x * 0.29)
    tracks = sum(np.exp(-(((z - middle - wander) / 0.42) ** 2)) for middle in (1.1, -1.9)) * (0.4 + 0.6 * noise(x, z, 9, 9, 2))
    level = 0.02 + 0.85 * ease((drift - 0.46) / 0.5) * (0.45 + 0.6 * fine) + 0.40 * kerb * (0.25 + fine) + 0.24 * tracks
    level += 0.58 * near_x(FIELD_ROAD, 4.5) * ease((z + 3.5) / 6) * (0.45 + 0.75 * fine)
    level += 0.45 * near_x(GATE + 4, 8) * (0.35 + 0.8 * fine) + 0.22 * near_x(TREE - 2, 6) * fine
    # Mud trodden over single stones.
    smears = noise(x, z, 0.75, 1.9, 3)
    level += 0.75 * ease((smears - 0.52) / 0.4) * (0.45 + 0.55 * drift)
    # Some stones have sunk, a few are gone.
    sunk = rng.random(count)
    sunk = np.where(sunk > 0.975, 0.8, np.where(sunk > 0.86, 0.34, 0.0)) + rng.normal(0, 0.05, count)
    level += sunk[stone]
    # The street in front of a door is swept by feet.
    for door in DOORS:
        level -= 0.22 * near_x(door, 1.8) * kerb

    clumps = noise(x, z, 0.8, 1.4, 3)
    moss = ease((noise(x, z, 5.0, 4.0) - 0.5) / 0.35) * (0.45 + 0.4 * kerb) + 0.35 * kerb
    # On the lane it grows in patches where no cart passes.
    moss += 0.95 * (1 - kerb) * ease((noise(x, z, 3.4, 2.6) - 0.38) / 0.3)
    moss += 0.4 * near_x(TREE, 6) + 0.3 * near_x(GATE + 3, 7)
    moss *= 0.35 + 0.9 * clumps
    moss *= 1 - 0.85 * np.clip(tracks, 0, 1)
    moss *= 1 - 0.9 * near_x(FORGE, 4)

    tone = rng.normal(-0.05, 0.45, count)
    tone = np.where(rng.random(count) > 0.9, tone - 0.7, tone)
    tone = np.clip(tone, -1, 0.75)[stone] + (noise(x, z, 3.2, 4.0) - 0.5) * 0.5

    # Cracks and stains are drawn as the camera sees the street, which is about four times flatter than it is.
    flat = rows // 2
    marks = np.zeros((flat, width), np.float32)
    spot = lambda px, pz: np.array([(px - left) / (right - left) * width, (far - pz) / (far - near) * flat])
    def crack(path, depth):
        for p, q in zip(np.round(path * 16).astype(int).tolist(), np.round(path[1:] * 16).astype(int).tolist()):
            cv2.line(marks, p, q, depth, 1, cv2.LINE_AA, 4)

    for i in np.flatnonzero(rng.random(count) > 0.84):
        centre = spot(stone_x[i], stone_z[i])
        angle = rng.uniform(0, np.pi)
        along = np.array([np.cos(angle) * 27, np.sin(angle) * 13])
        across = np.array([-along[1], along[0]]) * 0.13
        # It wanders off to one side, so it does not zigzag.
        steps = np.linspace(-1, rng.uniform(0.2, 1), 7)
        path = centre + steps[:, None] * along + np.cumsum(rng.normal(0, 1, 7))[:, None] * across
        depth = rng.uniform(0.45, 0.8)
        crack(path, depth)
        if rng.random() > 0.5:
            crack(np.array([path[3], path[3] + across * 3 * rng.choice([-1, 1]) + along * 0.45]), depth * 0.8)
    marks = cv2.GaussianBlur(marks, (0, 0), 0.55) * 1.25
    marks = cv2.resize(marks, (width, rows), interpolation=cv2.INTER_LINEAR)
    # Spilled water, ale and dung dried in. Soot at the forge.
    stains = 0.34 * ease((noise(x, z, 2.6, 3.4) - 0.6) / 0.25) * (0.6 + 0.4 * fine)
    blotches = 0.42 * ease((noise(x, z, 0.42, 1.1, 3) - 0.42) / 0.36)
    soot = 0.55 * near_x(FORGE, 4.2) * ease((z + 2.5) / 6) * (0.35 + 0.9 * noise(x, z, 1.8, 2.4))
    clean = (1 - np.clip(marks, 0, 0.85)) * (1 - stains) * (1 - blotches) * (1 - np.clip(soot, 0, 0.6))

    save("StreetWear.png", np.dstack([tone * 0.5 + 0.5, moss, level, clean]).clip(0, 1) * 255)


if __name__ == "__main__":
    main()
