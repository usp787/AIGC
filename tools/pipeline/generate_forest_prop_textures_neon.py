"""Generates cohesive, seamless, hand-painted style 512x512 textures and normal maps for the 3D props in
ForestEncounter (moss, rock, pine bark, pine needles and subterranean cut-face soil).

Uses domain-warped periodic fBm and stamped painterly brushstrokes (no raw polygonal Voronoi grids) so all tiles
wrap seamlessly on all four edges and match the cool moonlit gouache palette of the Gemini Neon forest art.

Run from the repository root:
    blender -b --factory-startup --python tools/pipeline/generate_forest_prop_textures_neon.py
"""

import os

import bpy
import numpy as np

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT_DIR = os.path.join(REPO, "game", "Assets", "_Project", "Forest", "Textures")
SIZE = 512


def sample_periodic(field, ys, xs):
    """Bilinearly samples a periodic 2D array at fractional pixel coordinates (ys, xs)."""
    h, w = field.shape
    y0 = np.floor(ys).astype(np.int32) % h
    x0 = np.floor(xs).astype(np.int32) % w
    y1 = (y0 + 1) % h
    x1 = (x0 + 1) % w
    fy = (ys - np.floor(ys)).astype(np.float32)
    fx = (xs - np.floor(xs)).astype(np.float32)
    top = field[y0, x0] * (1.0 - fx) + field[y0, x1] * fx
    bot = field[y1, x0] * (1.0 - fx) + field[y1, x1] * fx
    return top * (1.0 - fy) + bot * fy


def periodic_noise(res, freq_y, freq_x, seed):
    rng = np.random.default_rng(seed)
    grid = rng.random((freq_y, freq_x), dtype=np.float32)
    ys = np.linspace(0.0, freq_y, res, endpoint=False, dtype=np.float32)
    xs = np.linspace(0.0, freq_x, res, endpoint=False, dtype=np.float32)
    yi = np.floor(ys).astype(np.int32) % freq_y
    xi = np.floor(xs).astype(np.int32) % freq_x
    yf = ys - np.floor(ys)
    xf = xs - np.floor(xs)
    uy = yf * yf * yf * (yf * (yf * 6.0 - 15.0) + 10.0)
    ux = xf * xf * xf * (xf * (xf * 6.0 - 15.0) + 10.0)
    yi1 = (yi + 1) % freq_y
    xi1 = (xi + 1) % freq_x
    v00 = grid[yi[:, None], xi[None, :]]
    v10 = grid[yi1[:, None], xi[None, :]]
    v01 = grid[yi[:, None], xi1[None, :]]
    v11 = grid[yi1[:, None], xi1[None, :]]
    top = v00 * (1.0 - ux[None, :]) + v01 * ux[None, :]
    bot = v10 * (1.0 - ux[None, :]) + v11 * ux[None, :]
    return top * (1.0 - uy[:, None]) + bot * uy[:, None]


def fbm(res, octaves, seed, aniso_x=1.0, aniso_y=1.0):
    total = np.zeros((res, res), dtype=np.float32)
    norm = 0.0
    for i, (freq, weight) in enumerate(octaves):
        fy = max(2, int(round(freq * aniso_y)))
        fx = max(2, int(round(freq * aniso_x)))
        total += weight * periodic_noise(res, fy, fx, seed + i * 97)
        norm += weight
    return total / max(norm, 1e-6)


def warp(field, strength_y, strength_x, seed):
    """Domain-warps a periodic 2D field using low-frequency periodic fBm for natural organic curvature."""
    res = field.shape[0]
    wy = (fbm(res, [(4, 0.6), (8, 0.4)], seed) - 0.5) * 2.0 * strength_y
    wx = (fbm(res, [(4, 0.6), (8, 0.4)], seed + 53) - 0.5) * 2.0 * strength_x
    yy, xx = np.mgrid[0:res, 0:res].astype(np.float32)
    return sample_periodic(field, yy + wy, xx + wx)


def lerp3(c0, c1, t):
    t = np.clip(t, 0.0, 1.0)[..., None]
    return np.asarray(c0, dtype=np.float32) * (1.0 - t) + np.asarray(c1, dtype=np.float32) * t


def height_to_normal(height, strength=3.0):
    dx = (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)) * 0.5 * strength
    dy = (np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)) * 0.5 * strength
    nx, ny, nz = -dx, -dy, np.ones_like(height)
    inv = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz)
    return np.clip(np.stack([nx * inv * 0.5 + 0.5, ny * inv * 0.5 + 0.5, nz * inv * 0.5 + 0.5], axis=-1), 0.0, 1.0)


def save_rgb_png(rgb, path):
    h, w, _ = rgb.shape
    os.makedirs(os.path.dirname(path), exist_ok=True)
    rgba = np.ones((h, w, 4), dtype=np.float32)
    rgba[..., :3] = np.clip(rgb, 0.0, 1.0)
    img = bpy.data.images.new(os.path.basename(path), width=w, height=h, alpha=False)
    img.colorspace_settings.name = "sRGB"
    img.pixels.foreach_set(np.ascontiguousarray(rgba, dtype=np.float32).ravel())
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)
    print(f"[props-tex] wrote {os.path.relpath(path, REPO)} ({w}x{h})")


def stamp_strokes(rgb, height, count, seed, length_range, width_range, angle_fn, palette, alpha_scale=0.75, bristle=False):
    """Stamps painterly tapered gouache strokes onto a periodic canvas."""
    rng = np.random.default_rng(seed)
    res = rgb.shape[0]
    for _ in range(count):
        cy = float(rng.uniform(0, res))
        cx = float(rng.uniform(0, res))
        angle = float(angle_fn(rng))
        length = float(rng.uniform(*length_range))
        width = float(rng.uniform(*width_range))
        ca, sa = np.cos(angle), np.sin(angle)

        rad = int(length + width + 3)
        iy = (np.arange(int(cy) - rad, int(cy) + rad + 1) % res)[:, None]
        ix = (np.arange(int(cx) - rad, int(cx) + rad + 1) % res)[None, :]
        dy = ((iy - cy + res * 0.5) % res) - res * 0.5
        dx = ((ix - cx + res * 0.5) % res) - res * 0.5

        u = dx * ca + dy * sa
        v = -dx * sa + dy * ca
        t = np.clip((u / length) * 0.5 + 0.5, 0.0, 1.0)
        w_t = width * np.sin(np.pi * t) ** 0.7 + 0.6
        inside = (np.abs(u) <= length) & (np.abs(v) <= w_t)
        if not np.any(inside):
            continue
        soft = np.clip(1.0 - (np.abs(v) / np.maximum(w_t, 1.0)) ** 2, 0.0, 1.0) * inside
        if bristle:
            soft = soft * (0.82 + 0.18 * np.sin(v * 1.6 + u * 0.2))
        col, h_val = palette(rng)
        stroke_col = np.asarray(col, dtype=np.float32) * (0.9 + 0.2 * t[..., None])
        a = np.clip(soft * alpha_scale, 0.0, 1.0)[..., None]
        rgb[iy, ix] = rgb[iy, ix] * (1.0 - a) + stroke_col * a
        height[iy, ix] = height[iy, ix] * (1.0 - soft * 0.45) + h_val * (soft * 0.45)


def build_rock():
    """Hand-painted weathered slate stone: warped strata, broad chiselled gouache planes, soft crevices and lichen."""
    base = warp(fbm(SIZE, [(4, 0.45), (8, 0.30), (16, 0.15), (32, 0.10)], seed=101), 24.0, 24.0, seed=107)
    strata = warp(fbm(SIZE, [(5, 0.5), (12, 0.3), (24, 0.2)], seed=113, aniso_x=0.45, aniso_y=2.4), 18.0, 12.0, seed=127)
    fine = fbm(SIZE, [(16, 0.5), (36, 0.3), (72, 0.2)], seed=131)

    # Organic ridged fissures (domain-warped |noise - 0.5| valleys, NOT polygonal webs).
    ridge_src = warp(fbm(SIZE, [(5, 0.6), (11, 0.4)], seed=139), 26.0, 26.0, seed=149)
    fissure = np.clip(1.0 - np.abs(ridge_src - 0.5) / 0.045, 0.0, 1.0) ** 2.0
    fissure *= np.clip((fbm(SIZE, [(6, 0.7), (14, 0.3)], seed=157) - 0.35) * 2.5, 0.0, 1.0)

    tone = 0.45 * base + 0.35 * strata + 0.20 * fine
    rgb = lerp3((0.23, 0.26, 0.29), (0.50, 0.53, 0.54), tone)
    height = np.clip(0.55 * tone + 0.25 * fine, 0.0, 1.0)

    # Broad painterly stone facet dabs.
    def rock_pal(rng):
        r = rng.random()
        if r < 0.35:
            return (0.25, 0.28, 0.31), 0.38
        if r < 0.75:
            return (0.40, 0.43, 0.45), 0.62
        return (0.54, 0.56, 0.56), 0.80

    stamp_strokes(rgb, height, 260, seed=163, length_range=(18, 44), width_range=(8, 22),
                  angle_fn=lambda rng: rng.uniform(-0.35, 0.35), palette=rock_pal, alpha_scale=0.38)

    # Apply subtle broken rock cracks and damp moss-lichen touches.
    rgb = lerp3(rgb, (0.12, 0.14, 0.16), fissure * 0.72)
    height = np.clip(height - fissure * 0.42, 0.0, 1.0)
    lichen = np.clip((warp(fbm(SIZE, [(7, 0.6), (18, 0.4)], seed=179), 14.0, 14.0, seed=181) - 0.67) * 4.0, 0.0, 1.0)
    rgb = lerp3(rgb, (0.28, 0.36, 0.21), lichen * 0.42)
    return rgb, height_to_normal(height, strength=4.2)


def build_moss():
    """Lush velvety forest moss painted from hundreds of overlapping organic tufts over damp dark-green cushions."""
    macro = warp(fbm(SIZE, [(4, 0.5), (9, 0.3), (18, 0.2)], seed=211), 22.0, 22.0, seed=223)
    micro = fbm(SIZE, [(20, 0.5), (44, 0.3), (88, 0.2)], seed=229)
    rgb = lerp3((0.12, 0.20, 0.09), (0.29, 0.39, 0.16), 0.6 * macro + 0.4 * micro)
    height = np.clip(0.5 * macro + 0.5 * micro, 0.0, 1.0) * 0.55

    def moss_pal(rng):
        r = rng.random()
        if r < 0.28:
            return (0.12, 0.21, 0.09), 0.38
        if r < 0.72:
            return (0.26, 0.38, 0.14), 0.68
        if r < 0.92:
            return (0.39, 0.50, 0.19), 0.88
        return (0.22, 0.24, 0.12), 0.45

    # Two passes: medium cushions then crisp fine painterly moss blades/tufts.
    stamp_strokes(rgb, height, 450, seed=233, length_range=(10, 24), width_range=(5, 12),
                  angle_fn=lambda rng: rng.uniform(-np.pi, np.pi), palette=moss_pal, alpha_scale=0.55)
    stamp_strokes(rgb, height, 650, seed=241, length_range=(5, 13), width_range=(2.2, 5.5),
                  angle_fn=lambda rng: rng.uniform(-np.pi, np.pi), palette=moss_pal, alpha_scale=0.70, bristle=True)
    return rgb, height_to_normal(height, strength=3.8)


def build_bark():
    """Organic vertical pine bark: domain-warped vertical furrows, flaky brown ridges and deep crevices."""
    furrows = warp(fbm(SIZE, [(5, 0.45), (12, 0.35), (26, 0.20)], seed=307, aniso_x=3.8, aniso_y=0.4),
                   10.0, 18.0, seed=311)
    fibers = warp(fbm(SIZE, [(14, 0.5), (34, 0.3), (68, 0.2)], seed=317, aniso_x=5.0, aniso_y=0.45),
                  6.0, 8.0, seed=331)
    grooves = np.clip(1.0 - np.abs(furrows - 0.48) / 0.11, 0.0, 1.0) ** 1.5
    ridge = np.clip(0.55 * furrows + 0.45 * fibers, 0.0, 1.0)

    rgb = lerp3((0.11, 0.075, 0.055), (0.34, 0.24, 0.17), ridge)
    height = np.clip(0.65 * ridge + 0.25 * fibers, 0.0, 1.0)

    # Vertical painterly bark plates & weathered streaks.
    def bark_pal(rng):
        r = rng.random()
        if r < 0.35:
            return (0.12, 0.08, 0.06), 0.30
        if r < 0.78:
            return (0.29, 0.20, 0.14), 0.68
        return (0.41, 0.32, 0.24), 0.88

    stamp_strokes(rgb, height, 500, seed=337, length_range=(22, 58), width_range=(3.5, 10.0),
                  angle_fn=lambda rng: np.pi * 0.5 + rng.uniform(-0.14, 0.14), palette=bark_pal, alpha_scale=0.58,
                  bristle=True)

    rgb = lerp3(rgb, (0.06, 0.04, 0.03), grooves * 0.65)
    height = np.clip(height - grooves * 0.35, 0.0, 1.0)
    return rgb, height_to_normal(height, strength=4.8)


def build_needles():
    """Stylized gouache evergreen pine foliage sprays matching the cool pine-teal palette of the painted pines."""
    base = warp(fbm(SIZE, [(6, 0.5), (14, 0.3), (28, 0.2)], seed=419), 12.0, 12.0, seed=421)
    rgb = lerp3((0.05, 0.10, 0.09), (0.13, 0.22, 0.19), base)
    height = base * 0.35

    def needle_pal(rng):
        r = rng.random()
        if r < 0.32:
            return (0.07, 0.13, 0.12), 0.42
        if r < 0.74:
            return (0.16, 0.27, 0.23), 0.72
        return (0.29, 0.42, 0.37), 0.96

    stamp_strokes(rgb, height, 620, seed=409, length_range=(20, 48), width_range=(5.5, 13.0),
                  angle_fn=lambda rng: rng.uniform(-0.9, 0.9) + (0.45 if rng.random() < 0.5 else -0.45),
                  palette=needle_pal, alpha_scale=0.84, bristle=True)
    return rgb, height_to_normal(height, strength=3.8)


def build_soil():
    """Dark subterranean cut-face earth with warped loam strata and painterly soil clumps."""
    strata = warp(fbm(SIZE, [(4, 0.45), (10, 0.35), (22, 0.20)], seed=503, aniso_x=0.45, aniso_y=2.6),
                  14.0, 20.0, seed=509)
    clumps = fbm(SIZE, [(12, 0.45), (28, 0.35), (56, 0.20)], seed=521)
    tone = 0.55 * strata + 0.45 * clumps
    rgb = lerp3((0.09, 0.068, 0.052), (0.23, 0.165, 0.12), tone)
    height = np.clip(0.55 * tone + 0.45 * clumps, 0.0, 1.0)

    def soil_pal(rng):
        r = rng.random()
        if r < 0.45:
            return (0.11, 0.08, 0.06), 0.35
        if r < 0.85:
            return (0.20, 0.145, 0.105), 0.65
        return (0.28, 0.23, 0.18), 0.82

    stamp_strokes(rgb, height, 340, seed=541, length_range=(12, 34), width_range=(4, 12),
                  angle_fn=lambda rng: rng.uniform(-0.25, 0.25), palette=soil_pal, alpha_scale=0.42)
    return rgb, height_to_normal(height, strength=3.4)


def main():
    builders = [
        ("ForestRockNeon", build_rock),
        ("ForestMossNeon", build_moss),
        ("ForestBarkNeon", build_bark),
        ("ForestNeedlesNeon", build_needles),
        ("ForestSoilNeon", build_soil),
    ]
    for name, fn in builders:
        rgb, normal = fn()
        save_rgb_png(rgb, os.path.join(OUT_DIR, f"{name}.png"))
        save_rgb_png(normal, os.path.join(OUT_DIR, f"{name}_Normal.png"))


if __name__ == "__main__":
    main()
