"""Paints the colour maps of the heroine's illustrated look: one map for lit areas and one for shadow.

Run with Blender 5.3:
  "C:/Program Files/Blender Foundation/Blender 5.3/blender.exe" -b --factory-startup \
      --python tools/blender/paint_heroine_regions.py -- [out_dir]

The generated albedo is one noisy photo-like map. Plate C is a few clear colour areas with chosen shadow colours, so
this script sorts the surface of HeroineSculpt.fbx into the regions of PALETTE and gives each region a lit colour and a
shadow colour. A vertex may only take the regions its bones allow, and its albedo decides between those. The choice is
smoothed over the mesh, then made again for each texel, so region borders are smooth curves. The albedo stays as a hint
of quilting, folds and hair strands. The face keeps its paint, because it carries the eyes and brows.

Writes HeroineIllustrated_Lit.png and HeroineIllustrated_Shade.png on the sculpt's UVs, by default into
game/Assets/_Project/Forest/Heroine/Illustrated/. Both are plain sRGB images. The alpha of the lit map is the share of
the rim light, none on the capelet. Paint over them by hand if you like, but a new run overwrites that. A second run
writes the same pixels.
"""
import os
import sys

import bpy
import numpy as np

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
HEROINE = os.path.join(REPO, "game", "Assets", "_Project", "Forest", "Heroine")
SCULPT = os.path.join(HEROINE, "Sculpt", "HeroineSculpt")
SIZE = 2048
MARGIN = 8

# Linear RGB (lit, shadow). The value order matters most: light skin and tunic, mid mantle and hair, dark legs.
PALETTE = {
    "skin": ((0.68, 0.43, 0.33), (0.34, 0.155, 0.15)),
    "hair": ((0.27, 0.083, 0.039), (0.090, 0.023, 0.025)),
    "mantle": ((0.33, 0.062, 0.040), (0.120, 0.018, 0.027)),
    "tunic": ((0.64, 0.55, 0.42), (0.28, 0.235, 0.26)),
    "leather": ((0.20, 0.098, 0.048), (0.066, 0.028, 0.025)),
    "dark": ((0.098, 0.083, 0.088), (0.030, 0.025, 0.040)),
    "boot": ((0.130, 0.068, 0.039), (0.038, 0.018, 0.020)),
}
NAMES = list(PALETTE)
# Typical albedo of each region, as stored (sRGB), and the bones it can belong to.
PROBE = {"skin": (0.55, 0.40, 0.34), "hair": (0.22, 0.10, 0.07), "mantle": (0.30, 0.10, 0.09), "tunic": (0.66, 0.63, 0.55),
         "leather": (0.26, 0.17, 0.12), "dark": (0.12, 0.10, 0.10), "boot": (0.12, 0.10, 0.10)}
ALLOWED = {
    "Head": ("skin", "hair"), "Neck": ("skin", "hair", "tunic", "mantle"),
    "Ponytail": ("hair",), "Ponytail.Tip": ("hair",), "Mantle.Back": ("mantle",),
    "Spine": ("tunic", "mantle"), "Hips": ("tunic", "leather", "dark"),
    "Hand.L": ("skin",), "Hand.R": ("leather",), "Forearm.R": ("leather", "dark"), "Forearm.L": ("dark", "skin"),
    "UpperArm.L": ("dark", "mantle"), "UpperArm.R": ("dark", "mantle"),
    "Thigh.L": ("dark", "tunic"), "Thigh.R": ("dark", "tunic"),
    "Shin.L": ("boot",), "Shin.R": ("boot",), "Boot.L": ("boot",), "Boot.R": ("boot",),
}
KNEE = 0.432           # upper edge of the boot cuffs, so height splits trousers from boots
GLOVE = 0.985          # upper edge of the right gauntlet, with the arm hanging down
WAIST = 1.08           # the capelet stays above it, the belt and the pouch below
HEM = 0.74             # lower edge of the tunic and the pouch
HINT = 0.45            # how much of the albedo's light and dark detail shows on the flat colours
FACE_LIT, FACE_SHADE = (1.12, 0.97, 0.87), (0.54, 0.39, 0.44)
# Rig space in metres: +X forward, +Z up. Eyes, brows, nose and lips lie in this box, so their dark paint is not hair.
FEATURES = ((0.135, 0.25), (-0.062, 0.062), (1.48, 1.625))
COLLAR = 1.505         # pale paint on the head below this height is the shirt collar


def to_linear(c):
    return np.where(c <= 0.04045, c / 12.92, ((np.maximum(c, 0) + 0.055) / 1.055) ** 2.4)


def to_srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - 0.055)


def chroma(c):
    """Lightness and two colour differences, weighted so that hue counts more than light and dark."""
    c = np.asarray(c, float)
    y = c @ np.array([0.3, 0.59, 0.11])
    return np.stack([np.sqrt(np.maximum(y, 0)) * 1.2, (c[..., 0] - y) * 3.0, (c[..., 2] - y) * 3.0], -1)


def read(path):
    """Stored (sRGB) RGB values, bottom row first like UVs."""
    image = bpy.data.images.load(path)
    w, h = image.size
    px = np.empty(w * h * 4, np.float32)
    image.pixels.foreach_get(px)
    return px.reshape(h, w, 4)[:, :, :3]


def write(path, linear, alpha=None):
    """Saves a square map. The alpha is stored as it is."""
    size = linear.shape[0]
    image = bpy.data.images.new(os.path.basename(path), size, size, alpha=alpha is not None)
    image.alpha_mode = "CHANNEL_PACKED" if alpha is not None else "NONE"
    px = np.ones((size, size, 4), np.float32)
    px[:, :, :3] = to_srgb(linear)
    if alpha is not None:
        px[:, :, 3] = alpha
    image.pixels.foreach_set(px.ravel())
    image.filepath_raw, image.file_format = path, "PNG"
    image.save()


def spread(values, edges, degree, keep, rounds):
    """Averages a per-vertex value with its neighbours."""
    for _ in range(rounds):
        total = np.zeros_like(values)
        np.add.at(total, edges[:, 0], values[edges[:, 1]])
        np.add.at(total, edges[:, 1], values[edges[:, 0]])
        values = keep * values + (1 - keep) * total / degree
    return values


def regions(body, albedo):
    """Per vertex: the weight of each region, smoothed over the mesh, how much it belongs to the head and to the torso,
    and its position."""
    mesh = body.data
    n, h, w = len(mesh.vertices), *albedo.shape[:2]
    uv = np.empty(len(mesh.loops) * 2, np.float32)
    mesh.uv_layers[0].data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 2)
    loop_vertex = np.empty(len(mesh.loops), np.int32)
    mesh.loops.foreach_get("vertex_index", loop_vertex)
    under = albedo[np.clip((uv[:, 1] * h).astype(int), 0, h - 1), np.clip((uv[:, 0] * w).astype(int), 0, w - 1)]
    colour = np.zeros((n, 3))
    np.add.at(colour, loop_vertex, under)
    colour /= np.maximum(np.bincount(loop_vertex, minlength=n), 1)[:, None]
    position = np.empty(n * 3, np.float32)
    mesh.vertices.foreach_get("co", position)
    position = position.reshape(-1, 3) @ np.array(body.matrix_world.to_3x3()).T
    edges = np.empty(len(mesh.edges) * 2, np.int32)
    mesh.edges.foreach_get("vertices", edges)
    edges = edges.reshape(-1, 2)
    degree = np.maximum(np.bincount(edges.ravel(), minlength=n), 1)[:, None]

    groups = {g.index: g.name for g in body.vertex_groups}
    bone = np.array([groups[max(v.groups, key=lambda g: g.weight).group] if v.groups else "Spine" for v in mesh.vertices])
    # The ponytail's lower end shares its weight with the back, so a little of the ponytail bones is enough.
    tail = np.array([any(groups[g.group].startswith("Ponytail") and g.weight > 0.02 for g in v.groups) for v in mesh.vertices])
    bone = np.where(tail, "Ponytail", bone)
    leg = np.isin(bone, ("Thigh.L", "Thigh.R", "Shin.L", "Shin.R"))
    side = np.where(np.char.endswith(bone, ".L"), ".L", ".R")
    bone = np.where(leg, np.char.add(np.where(position[:, 2] > KNEE, "Thigh", "Shin"), side), bone)

    tone = chroma(colour)
    score = np.full((n, len(NAMES)), -9.0)
    for k, name in enumerate(NAMES):
        ok = np.isin(bone, [b for b, allowed in ALLOWED.items() if name in allowed])
        if name == "mantle":
            ok &= position[:, 2] > WAIST
        if name == "leather":
            ok &= (bone != "Forearm.R") | (position[:, 2] < GLOVE)
        if name == "dark":
            ok &= (bone != "Forearm.R") | (position[:, 2] >= GLOVE)
        score[ok, k] = -np.linalg.norm(tone[ok] - chroma(PROBE[name]), axis=1)
    weight = np.exp(score * 9.0)
    weight /= weight.sum(1, keepdims=True)
    weight = spread(weight, edges, degree, 0.35, 14)
    # It rests on the capelet, so the smoothing pulled the mantle's red into it.
    weight[tail] = np.eye(len(NAMES))[NAMES.index("hair")]
    weight = spread(weight, edges, degree, 0.5, 2)
    head = spread((bone == "Head").astype(float)[:, None], edges, degree, 0.5, 2)
    torso = np.isin(bone, ("Hips", "Spine", "Thigh.L", "Thigh.R")).astype(float)[:, None]
    return np.concatenate([weight, head, torso, position], axis=1)


def texels(body, values):
    """Interpolates per-vertex values into the UV map. Returns the map and which texels the mesh covers."""
    mesh = body.data
    mesh.calc_loop_triangles()
    count = len(mesh.loop_triangles)
    loops, vertices = np.empty(count * 3, np.int32), np.empty(count * 3, np.int32)
    mesh.loop_triangles.foreach_get("loops", loops)
    mesh.loop_triangles.foreach_get("vertices", vertices)
    uv = np.empty(len(mesh.loops) * 2, np.float32)
    mesh.uv_layers[0].data.foreach_get("uv", uv)
    corner = uv.reshape(-1, 2)[loops].reshape(-1, 3, 2).astype(float) * SIZE - 0.5
    value = values[vertices].reshape(count, 3, -1)
    out = np.zeros((SIZE, SIZE, values.shape[1]), np.float32)
    covered = np.zeros((SIZE, SIZE), bool)
    for (a, b, c), v in zip(corner, value):
        low = np.maximum(np.floor(np.minimum(np.minimum(a, b), c)).astype(int), 0)
        high = np.minimum(np.ceil(np.maximum(np.maximum(a, b), c)).astype(int), SIZE - 1)
        area = (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
        if abs(area) < 1e-9 or (high < low).any():
            continue
        x, y = np.meshgrid(np.arange(low[0], high[0] + 1), np.arange(low[1], high[1] + 1))
        wb = ((x - a[0]) * (c[1] - a[1]) - (y - a[1]) * (c[0] - a[0])) / area
        wc = ((b[0] - a[0]) * (y - a[1]) - (b[1] - a[1]) * (x - a[0])) / area
        wa = 1 - wb - wc
        inside = (wa >= -1e-6) & (wb >= -1e-6) & (wc >= -1e-6)
        if inside.any():
            out[y[inside], x[inside]] = wa[inside, None] * v[0] + wb[inside, None] * v[1] + wc[inside, None] * v[2]
            covered[y[inside], x[inside]] = True
    return out, covered


def grow(image, covered, rounds):
    """Repeats the colours at the edge of each UV island outward, so mipmaps do not pull in the background."""
    image, covered = image.copy(), covered.copy()
    for _ in range(rounds):
        total, near = np.zeros_like(image), np.zeros(covered.shape, np.float32)
        for axis, step in ((0, 1), (0, -1), (1, 1), (1, -1)):
            mask = np.roll(covered, step, axis)
            total += np.roll(image, step, axis) * mask[:, :, None]
            near += mask
        new = ~covered & (near > 0)
        image[new] = total[new] / near[new][:, None]
        covered |= new
    return image, covered


def blur(image, covered, radius):
    """Box blur that ignores texels outside the UV islands."""
    def box(x):
        for axis in (0, 1):
            pad = [(radius + 1, radius) if a == axis else (0, 0) for a in range(x.ndim)]
            total = np.cumsum(np.pad(x.astype(np.float64), pad, mode="edge"), axis=axis)
            size = x.shape[axis]
            take = lambda start: np.take(total, np.arange(start, start + size), axis=axis)
            x = (take(2 * radius + 1) - take(0)) / (2 * radius + 1)
        return x
    return box(image * covered) / np.maximum(box(covered.astype(float)), 1e-4)


def sort_waist(region, torso, position, albedo, covered):
    """The belt, the pouch and the toggles are thin brown parts on the pale tunic, so each texel's own paint decides."""
    tone = np.stack([blur(albedo[:, :, c], covered, 2) for c in range(3)], -1)
    dark = tone @ np.array([0.3, 0.59, 0.11]) < 0.44
    tunic, leather = NAMES.index("tunic"), NAMES.index("leather")
    waist = (position[:, :, 2] > HEM) & (position[:, :, 2] < WAIST) & torso & np.isin(region, (tunic, leather))
    region[waist] = np.where(dark[waist], leather, tunic)
    region[torso & (region == tunic) & (position[:, :, 2] >= WAIST) & dark] = leather


def sort_head(region, head, position, albedo, covered):
    """Settles the head by its paint: dark strands outside the face become hair, and the pale collar becomes cloth."""
    tone = np.stack([blur(albedo[:, :, c], covered, 3) for c in range(3)], -1)
    luma = tone @ np.array([0.3, 0.59, 0.11])
    features = np.all([(position[:, :, i] > low) & (position[:, :, i] < high) for i, (low, high) in enumerate(FEATURES)], axis=0)
    skin = head & (region == NAMES.index("skin"))
    region[skin & ~features & (luma < 0.42)] = NAMES.index("hair")
    pale = (luma > 0.5) & (tone[:, :, 0] - tone[:, :, 1] < 0.06) & (position[:, :, 2] < COLLAR)
    region[skin & pale] = NAMES.index("tunic")


def main():
    out_dir = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv and sys.argv[-1] != "--" else os.path.join(HEROINE, "Illustrated")
    os.makedirs(out_dir, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=SCULPT + ".fbx")
    body = next(o for o in bpy.data.objects if o.type == "MESH")
    albedo = read(SCULPT + "_Albedo.png")
    if albedo.shape[:2] != (SIZE, SIZE):
        raise SystemExit(f"Expected a {SIZE} px albedo, found {albedo.shape[:2]}")

    weights, covered = texels(body, regions(body, albedo))
    region = weights[:, :, :len(NAMES)].argmax(2)
    head, torso = weights[:, :, len(NAMES)] > 0.5, weights[:, :, len(NAMES) + 1] > 0.5
    position = weights[:, :, len(NAMES) + 2:]
    sort_waist(region, torso, position, albedo, covered)
    sort_head(region, head, position, albedo, covered)
    lit = np.array([PALETTE[n][0] for n in NAMES])[region]
    shade = np.array([PALETTE[n][1] for n in NAMES])[region]

    # Fine light and dark from the albedo, relative to its surroundings, so a region keeps its palette colour on average.
    linear = to_linear(albedo)
    light = linear @ np.array([0.2126, 0.7152, 0.0722])
    detail = np.clip(light / np.maximum(blur(light, covered, 24), 1e-3), 0.45, 1.6)[:, :, None]
    lit = lit * (1 + (detail - 1) * HINT)
    shade = shade * (1 + (detail - 1) * HINT * 0.6)

    face = head & (region == NAMES.index("skin"))
    lit[face] = linear[face] * np.array(FACE_LIT)
    shade[face] = linear[face] * np.array(FACE_SHADE)

    # The rim light leaves out the capelet, like the mantle that hangs from it. Soft at the border of the two.
    rim = 1.0 - blur((region == NAMES.index("mantle")).astype(np.float32), covered, 3)[:, :, None]
    for name, colours in (("Lit", np.concatenate([lit, rim], -1)), ("Shade", shade)):
        filled, _ = grow(colours.astype(np.float32) * covered[:, :, None], covered, MARGIN)
        write(os.path.join(out_dir, f"HeroineIllustrated_{name}.png"), filled[:, :, :3], filled[:, :, 3] if name == "Lit" else None)
    share = np.bincount(region[covered], minlength=len(NAMES)) / covered.sum()
    print("[regions] " + ", ".join(f"{n} {s:.0%}" for n, s in zip(NAMES, share)) + f", face {face[covered].mean():.1%}")


if __name__ == "__main__":
    main()
