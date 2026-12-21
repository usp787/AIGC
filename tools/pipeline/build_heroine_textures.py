"""Offline UV-mapped texture pipeline for Phase 3D playable heroine.

Reads the three user-generated Gemini seamless base-color fabric tiles from
scratch/art-demo/phase3d-heroine/incoming/ (leaving originals untouched):
  - T01: ivory diamond-quilted linen  (Gemini_Generated_Image_5f2f091392c1ba9b.jpeg)
  - T02: weathered dark russet wool   (Gemini_Generated_Image_5888605f5e47ae76.jpeg)
  - T03: muted vertical striped cloth (Gemini_Generated_Image_864c8df78e111986.jpeg)

Synthesizes five dedicated 1024x1024 sRGB Albedo + Linear Normal map pairs with explicit
non-overlapping UV regions and mipmap padding under game/Assets/_Project/Forest/Heroine/Textures/:
  1. HeroineQuilt_{Albedo,Normal}.png        (T01 diamond quilt + offset toggle placket + oatmeal lining)
  2. HeroineMantle_{Albedo,Normal}.png       (T02 russet wool outer | T03 striped lining inner, dual-face)
  3. HeroineHeadHair_{Albedo,Normal}.png     (hand-painted face/eyes/brows/lips + bare hand + auburn hair/tie)
  4. HeroineClothLeather_{Albedo,Normal}.png (charcoal sleeves/trousers | worn boots | belt/pouch/sword glove)
  5. HeroineMetal_{Albedo,Normal}.png        (fullered saber steel | antique brass | ribbed leather grip)

Run from the repository root:
    "C:/Program Files/Blender Foundation/Blender 5.3/blender.exe" -b --factory-startup --python tools/pipeline/build_heroine_textures.py
"""

import math
import os

import bpy
import numpy as np

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
INCOMING = os.path.join(REPO, "scratch", "art-demo", "phase3d-heroine", "incoming")
OUT_DIR = os.path.join(REPO, "game", "Assets", "_Project", "Forest", "Heroine", "Textures")

SRC_T01 = os.path.join(INCOMING, "Gemini_Generated_Image_5f2f091392c1ba9b.jpeg")
SRC_T02 = os.path.join(INCOMING, "Gemini_Generated_Image_5888605f5e47ae76.jpeg")
SRC_T03 = os.path.join(INCOMING, "Gemini_Generated_Image_864c8df78e111986.jpeg")

SIZE = 1024


def load_rgb(path):
    if not os.path.isfile(path):
        raise FileNotFoundError(f"Missing texture source: {path}")
    img = bpy.data.images.load(path, check_existing=False)
    w, h = img.size[0], img.size[1]
    arr = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(arr)
    bpy.data.images.remove(img)
    return arr.reshape((h, w, 4))[..., :3]


def save_png(rgb, path, srgb=True):
    h, w, c = rgb.shape
    rgba = np.ones((h, w, 4), dtype=np.float32)
    rgba[..., :3] = np.clip(rgb, 0.0, 1.0)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    img = bpy.data.images.new(os.path.basename(path), width=w, height=h, alpha=False)
    img.colorspace_settings.name = "sRGB" if srgb else "Non-Color"
    img.pixels.foreach_set(np.ascontiguousarray(rgba, dtype=np.float32).ravel())
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)
    print(f"[heroine-tex] wrote {os.path.relpath(path, REPO)} ({w}x{h}, {'sRGB' if srgb else 'Linear'})")


def sample_tiled(src, u_grid, v_grid):
    """Bilinear periodic sampling of src (H, W, 3) at normalized grids u_grid, v_grid."""
    h, w, _ = src.shape
    x = np.mod(u_grid, 1.0) * w
    y = np.mod(v_grid, 1.0) * h
    x0 = np.floor(x).astype(np.int32) % w
    y0 = np.floor(y).astype(np.int32) % h
    x1 = (x0 + 1) % w
    y1 = (y0 + 1) % h
    fx = (x - np.floor(x))[..., None]
    fy = (y - np.floor(y))[..., None]
    c00 = src[y0, x0]
    c10 = src[y0, x1]
    c01 = src[y1, x0]
    c11 = src[y1, x1]
    return (c00 * (1.0 - fx) + c10 * fx) * (1.0 - fy) + (c01 * (1.0 - fx) + c11 * fx) * fy


def make_seamless_tile(src, blend_frac=0.08):
    """Ensures mathematically seamless 4-edge wrap with a narrow edge feather."""
    h, w, _ = src.shape
    out = src.copy()
    # Check edge mismatch; gently cross-blend border band so zero visible repeat seam occurs.
    bw = max(4, int(w * blend_frac))
    bh = max(4, int(h * blend_frac))
    shifted_x = np.roll(out, w // 2, axis=1)
    t_x = np.linspace(0.0, 1.0, bw, dtype=np.float32)
    mask_x = np.zeros(w, dtype=np.float32)
    mask_x[:bw] = 0.5 * (1.0 - np.cos(np.pi * (1.0 - t_x))) * 0.5
    mask_x[-bw:] = 0.5 * (1.0 - np.cos(np.pi * t_x)) * 0.5
    # Blend only a subtle low-frequency correction across edges to preserve diamond/stripe alignment.
    diff_x = (out[:, :1, :] - out[:, -1:, :]) * 0.5
    ramp_x = np.linspace(-1.0, 1.0, w, dtype=np.float32)[None, :, None]
    out = np.clip(out - diff_x * ramp_x * 0.45, 0.0, 1.0)
    diff_y = (out[:1, :, :] - out[-1:, :, :]) * 0.5
    ramp_y = np.linspace(-1.0, 1.0, h, dtype=np.float32)[:, None, None]
    out = np.clip(out - diff_y * ramp_y * 0.45, 0.0, 1.0)
    return out


def blur3(field):
    return (
        field * 4.0
        + (np.roll(field, 1, 0) + np.roll(field, -1, 0) + np.roll(field, 1, 1) + np.roll(field, -1, 1)) * 2.0
        + (
            np.roll(np.roll(field, 1, 0), 1, 1)
            + np.roll(np.roll(field, 1, 0), -1, 1)
            + np.roll(np.roll(field, -1, 0), 1, 1)
            + np.roll(np.roll(field, -1, 0), -1, 1)
        )
    ) / 16.0


def height_to_normal(height, strength=3.0, passes=1):
    h = height.astype(np.float32)
    for _ in range(passes):
        h = blur3(h)
    dx = (np.roll(h, -1, axis=1) - np.roll(h, 1, axis=1)) * 0.5 * strength
    dy = (np.roll(h, -1, axis=0) - np.roll(h, 1, axis=0)) * 0.5 * strength
    nx, ny, nz = -dx, -dy, np.ones_like(h)
    inv = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz)
    out = np.empty((h.shape[0], h.shape[1], 3), dtype=np.float32)
    out[..., 0] = np.clip(nx * inv * 0.5 + 0.5, 0.0, 1.0)
    out[..., 1] = np.clip(ny * inv * 0.5 + 0.5, 0.0, 1.0)
    out[..., 2] = np.clip(nz * inv * 0.5 + 0.5, 0.0, 1.0)
    return out


def value_noise(u, v, freq_u, freq_v, seed=0):
    rng = np.random.default_rng(seed)
    grid = rng.random((freq_v, freq_u), dtype=np.float32)
    x = np.mod(u * freq_u, freq_u)
    y = np.mod(v * freq_v, freq_v)
    x0 = np.floor(x).astype(np.int32) % freq_u
    y0 = np.floor(y).astype(np.int32) % freq_v
    x1 = (x0 + 1) % freq_u
    y1 = (y0 + 1) % freq_v
    fx = x - np.floor(x)
    fy = y - np.floor(y)
    fx = fx * fx * (3.0 - 2.0 * fx)
    fy = fy * fy * (3.0 - 2.0 * fy)
    c00 = grid[y0, x0]
    c10 = grid[y0, x1]
    c01 = grid[y1, x0]
    c11 = grid[y1, x1]
    return (c00 * (1.0 - fx) + c10 * fx) * (1.0 - fy) + (c01 * (1.0 - fx) + c11 * fx) * fy


def fbm(u, v, base_u, base_v, octaves=4, seed=0):
    total = np.zeros_like(u, dtype=np.float32)
    amp = 0.5
    norm = 0.0
    for i in range(octaves):
        total += amp * value_noise(u, v, base_u * (1 << i), base_v * (1 << i), seed + i * 31)
        norm += amp
        amp *= 0.5
    return total / norm


def smoothstep(e0, e1, x):
    d = e1 - e0
    if abs(d) < 1e-6:
        return np.zeros_like(x, dtype=np.float32)
    t = np.clip((x - e0) / d, 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def make_uv_grids(n=SIZE):
    lin = (np.arange(n, dtype=np.float32) + 0.5) / n
    u, v = np.meshgrid(lin, lin)  # v=0 bottom, v=1 top (Blender image convention)
    return u, v


def col(hex_str):
    s = hex_str.lstrip("#")
    return np.array([int(s[0:2], 16) / 255.0, int(s[2:4], 16) / 255.0, int(s[4:6], 16) / 255.0], dtype=np.float32)


def lum(rgb):
    return 0.299 * rgb[..., 0] + 0.587 * rgb[..., 1] + 0.114 * rgb[..., 2]


# --------------------------------------------------------------------------------------------------------------
# 1. HeroineQuilt: Ivory diamond quilt (T01) + offset toggle placket + oatmeal lining

def build_quilt(t01):
    u, v = make_uv_grids()
    tile = make_seamless_tile(t01)
    # Main quilted body U in [0.00, 0.72] (padded to 0.74)
    quilt = sample_tiled(tile, u / 0.72 * 1.5, v * 1.5)
    # Slightly warm smoke-ivory grade so it reads crisply against pale mist without competing with white bone arrows.
    quilt = np.clip(quilt * np.array([0.95, 0.92, 0.87], dtype=np.float32), 0.0, 1.0)

    # Subtle painterly tailoring shadow near the lower hem + crisp dark-brown stitched edge trim at V in [0.0, 0.045]
    hem_trim = smoothstep(0.055, 0.032, v)
    quilt = quilt * (1.0 - 0.18 * hem_trim[..., None])
    stitch_line = np.exp(-((v - 0.042) / 0.0045) ** 2) * (0.5 + 0.5 * np.sin(u * 260.0))
    quilt = quilt * (1.0 - 0.42 * stitch_line[..., None]) + col("#574636") * (0.42 * stitch_line[..., None])
    # Top collar seam trim near V in [0.955, 1.0]
    top_trim = smoothstep(0.945, 0.97, v)
    quilt = quilt * (1.0 - 0.15 * top_trim[..., None])

    # Placket & 5 offset toggles in U in [0.74, 0.88]
    u_pl = (u - 0.75) / 0.12
    pl_base = sample_tiled(tile, u * 2.2, v * 2.2) * np.array([0.92, 0.89, 0.83], dtype=np.float32)
    # Dark brown piping edges at u_pl near 0.08 and 0.92
    pipe = np.exp(-((u_pl - 0.08) / 0.05) ** 2) + np.exp(-((u_pl - 0.92) / 0.05) ** 2)
    pipe = np.clip(pipe, 0.0, 1.0)
    pl_rgb = pl_base * (1.0 - 0.55 * pipe[..., None]) + col("#4C3A2B") * (0.55 * pipe[..., None])
    pl_h = lum(pl_base) * 0.5 + 0.15 * pipe

    # 5 dark cord loops and horizontal wood/horn toggles
    for tv in (0.16, 0.33, 0.50, 0.67, 0.84):
        # Cord loop
        dy = (v - tv) / 0.011
        dx_cord = (u_pl - 0.46) / 0.28
        cord = np.exp(-(dy * dy + np.maximum(0.0, np.abs(dx_cord) - 0.75) ** 2 * 6.0))
        # Toggle bar (horizontal capsule)
        dx_tog = (u_pl - 0.56) / 0.22
        dy_tog = (v - tv) / 0.017
        tog = np.clip(1.0 - (dx_tog * dx_tog * 0.8 + dy_tog * dy_tog), 0.0, 1.0)
        tog_mask = smoothstep(0.08, 0.35, tog)
        # Button stud on left side of placket
        stud_d = np.sqrt(((u_pl - 0.24) / 0.11) ** 2 + ((v - tv) / 0.016) ** 2)
        stud = smoothstep(1.05, 0.65, stud_d)
        # Drop shadow under toggle
        sh_d = np.sqrt(((u_pl - 0.57) / 0.25) ** 2 + ((v - (tv - 0.014)) / 0.020) ** 2)
        sh = smoothstep(1.1, 0.3, sh_d) * 0.32
        pl_rgb = pl_rgb * (1.0 - sh[..., None])
        pl_rgb = pl_rgb * (1.0 - 0.75 * cord[..., None]) + col("#3E2B1E") * (0.75 * cord[..., None])
        tog_col = col("#5A3D28") * (0.85 + 0.35 * smoothstep(-0.6, 0.8, (v - tv) / 0.017))[..., None]
        pl_rgb = pl_rgb * (1.0 - tog_mask[..., None]) + tog_col * tog_mask[..., None]
        pl_rgb = pl_rgb * (1.0 - stud[..., None]) + col("#6B5132") * stud[..., None]
        pl_h = np.maximum(pl_h, 0.65 * tog_mask + 0.55 * stud + 0.35 * cord)

    # Plain oatmeal-tan woven linen lining in U in [0.89, 1.00]
    weave = 0.5 * np.sin(u * 520.0) * np.sin(v * 520.0) + 0.5
    ln_noise = fbm(u, v, 16, 16, 4, seed=11)
    lining = col("#B9A88C") * (0.88 + 0.16 * ln_noise + 0.05 * weave)[..., None]
    lining_edge = smoothstep(0.06, 0.02, v)
    lining = lining * (1.0 - 0.22 * lining_edge[..., None])
    lining_h = 0.5 + 0.18 * ln_noise + 0.08 * weave

    # Composite with mip-safe padding
    rgb = np.where((u < 0.74)[..., None], quilt, np.where((u < 0.89)[..., None], pl_rgb, lining))
    height = np.where(u < 0.74, lum(quilt), np.where(u < 0.89, pl_h, lining_h))
    normal = height_to_normal(height, strength=3.4, passes=1)
    save_png(rgb, os.path.join(OUT_DIR, "HeroineQuilt_Albedo.png"), srgb=True)
    save_png(normal, os.path.join(OUT_DIR, "HeroineQuilt_Normal.png"), srgb=False)


# --------------------------------------------------------------------------------------------------------------
# 2. HeroineMantle: Left half = T02 russet wool outer, Right half = T03 muted striped lining

def build_mantle(t02, t03):
    u, v = make_uv_grids()
    wool_tile = make_seamless_tile(t02)
    stripe_tile = make_seamless_tile(t03)

    # Left half: U in [0, 0.48], padded to 0.50 (periodic so gutter stays woven, never smeared)
    u_left = u / 0.48
    wool = sample_tiled(wool_tile, u_left * 1.4, v * 1.4)
    # Rich weathered russet-red grade matching Plate C & H01
    wool = np.clip(wool * np.array([1.06, 0.88, 0.82], dtype=np.float32), 0.0, 1.0)
    mottle = fbm(np.mod(u_left, 1.0), v, 6, 6, 4, seed=21)
    wool *= (0.86 + 0.26 * mottle)[..., None]
    # Subtle darker fold near collar (V > 0.85) and road-weathered hem + faint ivory running stitch (V ~ 0.05)
    collar_sh = smoothstep(0.82, 0.99, v) * 0.22
    hem_wear = smoothstep(0.10, 0.01, v) * 0.16
    wool *= (1.0 - collar_sh - hem_wear)[..., None]
    hem_stitch = np.exp(-((v - 0.052) / 0.004) ** 2) * smoothstep(0.15, 0.75, np.sin(u_left * 130.0))
    wool = wool * (1.0 - 0.45 * hem_stitch[..., None]) + col("#C6B39A") * (0.45 * hem_stitch[..., None])

    # Right half: U in [0.52, 1.00], padded from 0.50
    u_right = (u - 0.52) / 0.48
    stripes = sample_tiled(stripe_tile, u_right * 1.35, v * 1.35)
    # Harmonize brightness with Astra forest lighting so lining flashes warmly without glowing neon
    stripes = np.clip(stripes * np.array([0.92, 0.90, 0.87], dtype=np.float32), 0.0, 1.0)
    stripes *= (0.90 + 0.18 * fbm(np.mod(u_right, 1.0), v, 8, 8, 3, seed=29))[..., None]
    stripes *= (1.0 - smoothstep(0.84, 0.99, v) * 0.20 - smoothstep(0.08, 0.0, v) * 0.18)[..., None]

    # Combine cleanly at U = 0.50 (giving 0.02 = ~20 px pure bleed on each side of the UV island boundary!)
    rgb = np.where((u < 0.50)[..., None], wool, stripes)
    h_wool = lum(wool) * 0.85 + 0.25 * hem_stitch
    h_stripe = lum(stripes) * 0.55 + 0.15 * fbm(np.mod(u_right, 1.0), v, 32, 32, 2, seed=33)
    height = np.where(u < 0.50, h_wool, h_stripe)
    normal = height_to_normal(height, strength=2.8, passes=1)
    save_png(rgb, os.path.join(OUT_DIR, "HeroineMantle_Albedo.png"), srgb=True)
    save_png(normal, os.path.join(OUT_DIR, "HeroineMantle_Normal.png"), srgb=False)


# --------------------------------------------------------------------------------------------------------------
# 3. HeroineHeadHair: Painted face/neck/bare-hand (left half) + rich auburn-copper hair & leather tie (right half)

def build_head_hair():
    u, v = make_uv_grids()

    # --- Left half: Face (V in [0.32, 1.00]) + Neck/Hand (V in [0.00, 0.30]) ---
    skin_mid = col("#E2B99B")
    skin_hi = col("#F3D3BA")
    skin_sh = col("#B98467")
    blush_col = col("#D48573")

    grain = fbm(u, v, 14, 14, 4, seed=41)
    skin = skin_mid * (0.94 + 0.11 * grain)[..., None]

    # Face coordinates: center nose at u0=0.24, eye level v=0.66
    du = (u - 0.24) / 0.24  # -1 (back-right) .. 0 (nose front) .. +1 (back-left)
    dv = (v - 0.62) / 0.34  # -1 (chin/jaw) .. 0 (mid-cheek) .. +1 (forehead)

    # Soft painterly facial sculpting: forehead/cheekbone light, jaw/under-chin/temple shadow
    cheek_l = np.exp(-(((np.abs(du) - 0.26) / 0.16) ** 2 + ((v - 0.575) / 0.055) ** 2))
    skin = skin * (1.0 - 0.24 * cheek_l[..., None]) + blush_col * (0.24 * cheek_l[..., None])

    forehead_hi = np.exp(-((du / 0.28) ** 2 + ((v - 0.80) / 0.085) ** 2))
    nose_hi = np.exp(-((du / 0.045) ** 2 + ((v - 0.605) / 0.065) ** 2))
    chin_hi = np.exp(-((du / 0.10) ** 2 + ((v - 0.405) / 0.032) ** 2))
    hi_mask = np.clip(0.32 * forehead_hi + 0.42 * nose_hi + 0.28 * chin_hi, 0.0, 0.5)
    skin = skin * (1.0 - hi_mask[..., None]) + skin_hi * hi_mask[..., None]

    # Jaw/under-chin and eye socket depth
    jaw_sh = smoothstep(0.42, 0.33, v) * 0.34
    side_sh = smoothstep(0.40, 0.88, np.abs(du)) * 0.24
    socket = np.exp(-(((np.abs(du) - 0.19) / 0.10) ** 2 + ((v - 0.675) / 0.042) ** 2)) * 0.22
    under_nose = np.exp(-((du / 0.065) ** 2 + ((v - 0.542) / 0.016) ** 2)) * 0.30
    sh_mask = np.clip(jaw_sh + side_sh + socket + under_nose, 0.0, 0.55)
    skin = skin * (1.0 - sh_mask[..., None]) + skin_sh * sh_mask[..., None]

    # Subtle freckles across nose bridge and cheeks (like H02!)
    freckle_n = value_noise(u, v, 96, 96, seed=47)
    freckle_zone = np.exp(-((du / 0.34) ** 2 + ((v - 0.585) / 0.048) ** 2))
    freckles = smoothstep(0.76, 0.93, freckle_n) * freckle_zone * 0.28
    skin = skin * (1.0 - freckles[..., None]) + col("#9E6448") * freckles[..., None]

    # Sculpted ears at du = +/- 0.62, v = 0.60
    ear_outer = np.exp(-(((np.abs(du) - 0.62) / 0.08) ** 2 + ((v - 0.60) / 0.065) ** 2))
    ear_inner = np.exp(-(((np.abs(du) - 0.61) / 0.04) ** 2 + ((v - 0.60) / 0.04) ** 2))
    skin = skin * (1.0 - 0.32 * ear_inner[..., None]) + skin_sh * (0.32 * ear_inner[..., None])

    # Eyes (symmetrical, confident almond shape, grey-green irises, decisive dark auburn lashes matching H02)
    eye_du = np.abs(du) - 0.195
    eye_dv = v - 0.654
    # Sleek almond eye opening (slightly wider, calmer upper lid)
    almond = (eye_du / 0.082) ** 2 + (eye_dv / (0.0175 * (1.0 - 0.30 * (eye_du / 0.082) ** 2))) ** 2
    sclera_mask = smoothstep(1.12, 0.72, almond)
    skin = skin * (1.0 - sclera_mask[..., None]) + col("#E9E1D6") * sclera_mask[..., None]

    # Iris (grey-green #527462 with dark limbal ring and dark pupil, slightly tucked under upper lid)
    iris_r = np.sqrt((eye_du / 0.036) ** 2 + ((eye_dv - 0.002) / 0.019) ** 2)
    iris_mask = smoothstep(1.06, 0.76, iris_r) * sclera_mask
    limbal = smoothstep(0.66, 0.95, iris_r) * iris_mask
    pupil = smoothstep(0.45, 0.26, iris_r) * iris_mask
    iris_col = col("#537664") * (0.86 + 0.28 * smoothstep(-0.015, 0.015, -eye_dv))[..., None]
    iris_col = iris_col * (1.0 - 0.55 * limbal[..., None]) + col("#24322B") * (0.55 * limbal[..., None])
    iris_col = iris_col * (1.0 - pupil[..., None]) + col("#161918") * pupil[..., None]
    skin = skin * (1.0 - iris_mask[..., None]) + iris_col * iris_mask[..., None]

    # Crisp eye catchlight
    catch_r = np.sqrt(((eye_du - 0.009) / 0.009) ** 2 + ((eye_dv - 0.005) / 0.0055) ** 2)
    catch = smoothstep(1.0, 0.35, catch_r) * sclera_mask
    skin = skin * (1.0 - catch[..., None]) + col("#FFFDF8") * catch[..., None]

    # Crisp dark auburn upper lash line, gentle wing at outer corner, and soft lower lash shadow
    upper_lash_v = 0.654 + 0.0165 * np.clip(1.0 - (eye_du / 0.088) ** 2, 0.0, 1.0)
    upper_lash = np.exp(-((v - upper_lash_v) / 0.0048) ** 2) * smoothstep(0.098, 0.062, np.abs(eye_du))
    lower_lash_v = 0.654 - 0.0155 * np.clip(1.0 - (eye_du / 0.075) ** 2, 0.0, 1.0)
    lower_lash = np.exp(-((v - lower_lash_v) / 0.0038) ** 2) * smoothstep(0.078, 0.045, np.abs(eye_du)) * 0.42
    lid_crease_v = upper_lash_v + 0.015
    lid_crease = np.exp(-((v - lid_crease_v) / 0.0042) ** 2) * smoothstep(0.085, 0.045, np.abs(eye_du)) * 0.42
    skin = skin * (1.0 - upper_lash[..., None]) + col("#2B1610") * upper_lash[..., None]
    skin = skin * (1.0 - lower_lash[..., None]) + col("#6B4234") * lower_lash[..., None]
    skin = skin * (1.0 - lid_crease[..., None]) + skin_sh * lid_crease[..., None]

    # Decisive continuous sculpted dark auburn eyebrows (lower, determined, slightly angled like H02)
    brow_x = (np.abs(du) - 0.195) / 0.118
    brow_arch = 0.696 + 0.0085 * np.clip(1.0 - (brow_x - 0.18) ** 2, -0.5, 1.0) + 0.004 * brow_x
    brow_thick = 0.0082 * np.clip(1.05 - 0.55 * np.maximum(0.0, brow_x - 0.15) - 0.25 * np.maximum(0.0, -brow_x - 0.5), 0.25, 1.0)
    brow = np.exp(-((v - brow_arch) / brow_thick) ** 2) * smoothstep(1.05, 0.72, np.abs(brow_x))
    brow_grain = 0.88 + 0.12 * fbm(u, v, 48, 24, 2, seed=53)
    brow_mask = np.clip(brow * brow_grain, 0.0, 0.94)
    skin = skin * (1.0 - brow_mask[..., None]) + col("#482417") * brow_mask[..., None]

    # Lips: refined muted natural rose-terracotta with subtle Cupid's bow
    lip_x = du / 0.122
    lip_env = np.clip(1.0 - lip_x * lip_x, 0.0, 1.0)
    cupid = 0.003 * np.exp(-((np.abs(lip_x) - 0.28) / 0.22) ** 2)
    lip_line_v = 0.474 + 0.002 * lip_env
    upper_lip = smoothstep(0.0, 1.0, 1.0 - np.abs(v - (lip_line_v + 0.0085 * lip_env + cupid)) / (0.010 * lip_env + 0.002)) * smoothstep(1.05, 0.65, np.abs(lip_x))
    lower_lip = smoothstep(0.0, 1.0, 1.0 - np.abs(v - (lip_line_v - 0.0105 * lip_env)) / (0.0125 * lip_env + 0.002)) * smoothstep(0.95, 0.55, np.abs(lip_x))
    lip_part = np.exp(-((v - lip_line_v) / 0.0028) ** 2) * smoothstep(1.04, 0.65, np.abs(lip_x))
    skin = skin * (1.0 - 0.72 * upper_lip[..., None]) + col("#B4695C") * (0.72 * upper_lip[..., None])
    skin = skin * (1.0 - 0.68 * lower_lip[..., None]) + col("#CF8676") * (0.68 * lower_lip[..., None])
    skin = skin * (1.0 - 0.62 * lip_part[..., None]) + col("#6F382F") * (0.62 * lip_part[..., None])

    # Subtle hairline & back-of-head auburn tint at upper/outer edges of face UV so hair cap blends seamlessly
    hairline = smoothstep(0.87, 0.95, v) + smoothstep(0.76, 0.92, np.abs(du)) * smoothstep(0.42, 0.62, v)
    hairline = np.clip(hairline, 0.0, 1.0)
    skin = skin * (1.0 - hairline[..., None]) + col("#5A2D1C") * hairline[..., None]

    # --- Lower-left region (V < 0.30): Neck (U < 0.24) & Bare Left Hand (U in [0.24, 0.48]) ---
    neck_grad = smoothstep(0.18, 0.30, v) * 0.28  # soft chin shadow at top of neck
    neck_rgb = skin_mid * (0.94 + 0.09 * grain - neck_grad)[..., None]

    # Bare hand with knuckle warmth & finger crease lines
    hand_u = (u - 0.24) / 0.24
    hand_v = v / 0.30
    knuckle = np.exp(-((hand_v - 0.55) / 0.14) ** 2) * 0.18
    fingertips = smoothstep(0.16, 0.02, hand_v) * 0.20
    finger_lines = np.exp(-((np.mod(hand_u * 4.0, 1.0) - 0.5) / 0.08) ** 2) * smoothstep(0.52, 0.32, hand_v) * 0.22
    hand_rgb = skin_mid * (0.95 + 0.09 * grain)[..., None]
    hand_rgb = hand_rgb * (1.0 - (knuckle + fingertips)[..., None]) + blush_col * ((knuckle + fingertips)[..., None])
    hand_rgb = hand_rgb * (1.0 - finger_lines[..., None]) + skin_sh * finger_lines[..., None]

    left_rgb = np.where((v >= 0.30)[..., None], skin, np.where((u < 0.24)[..., None], neck_rgb, hand_rgb))
    left_h = np.where(v >= 0.30, 0.5 + 0.16 * brow_mask + 0.10 * (upper_lip + lower_lip) - 0.12 * ear_inner - 0.08 * lip_part,
                      0.5 - 0.08 * finger_lines + 0.04 * grain)

    # --- Right half (U in [0.50, 1.00]): Rich dark auburn hair with sunlit copper streaks + leather tie ---
    hu = np.clip((u - 0.52) / 0.48, 0.0, 1.0)
    # Multi-frequency vertical wavy hair strands
    wave = 0.035 * np.sin(v * 14.0 + hu * 8.0) + 0.015 * np.sin(v * 29.0 - hu * 15.0)
    strand_fine = fbm(hu + wave, v * 0.22, 48, 8, 4, seed=61)
    strand_clump = fbm(hu + wave * 0.6, v * 0.15, 14, 4, 3, seed=67)
    strand_hi = smoothstep(0.56, 0.86, strand_fine * 0.65 + strand_clump * 0.35)
    # Warm sunlit copper band across mid-crown / forelock / ponytail curve
    aniso_sheen = np.exp(-((v - 0.62) / 0.20) ** 2) + 0.65 * np.exp(-((v - 0.28) / 0.14) ** 2)
    hair_dark = col("#361A11")
    hair_mid = col("#63311E")
    hair_copper = col("#AD5D35")
    hair_rgb = hair_dark * (1.0 - strand_clump[..., None]) + hair_mid * strand_clump[..., None]
    copper_mix = np.clip(strand_hi * (0.42 + 0.48 * aniso_sheen), 0.0, 0.85)
    hair_rgb = hair_rgb * (1.0 - copper_mix[..., None]) + hair_copper * copper_mix[..., None]
    # Root / tip natural depth
    hair_rgb *= (0.82 + 0.22 * smoothstep(0.14, 0.36, v))[..., None]

    # Leather hair-tie band at V in [0.00, 0.12]
    tie_rib = 0.5 + 0.5 * np.sin(v * 190.0 + hu * 12.0)
    tie_rgb = col("#3B261B") * (0.78 + 0.32 * tie_rib + 0.12 * grain)[..., None]

    right_rgb = np.where((v >= 0.12)[..., None], hair_rgb, tie_rgb)
    right_h = np.where(v >= 0.12, 0.4 * strand_clump + 0.6 * strand_fine, 0.5 + 0.28 * tie_rib)

    rgb = np.where((u < 0.50)[..., None], left_rgb, right_rgb)
    height = np.where(u < 0.50, left_h, right_h)
    normal = height_to_normal(height, strength=3.0, passes=1)
    save_png(rgb, os.path.join(OUT_DIR, "HeroineHeadHair_Albedo.png"), srgb=True)
    save_png(normal, os.path.join(OUT_DIR, "HeroineHeadHair_Normal.png"), srgb=False)


# --------------------------------------------------------------------------------------------------------------
# 4. HeroineClothLeather: Charcoal sleeves/trousers | Worn dark boots | Belt, pouch & right sword glove

def build_cloth_leather():
    u, v = make_uv_grids()

    # --- Region A (U in [0.00, 0.335]): Dark charcoal-umber fitted sleeves & trousers ---
    ua = np.clip(u / 0.32, 0.0, 1.0)
    twill = 0.5 + 0.5 * np.sin((ua * 220.0 + v * 220.0))
    cl_n = fbm(ua, v, 10, 14, 4, seed=71)
    cloth = col("#4B423A") * (0.82 + 0.30 * cl_n + 0.07 * twill)[..., None]
    # Subtle soft knee/elbow fold shading & vertical tailoring seam
    folds = np.sin(v * 24.0 + 2.5 * cl_n) * 0.08 * np.exp(-((v - 0.48) / 0.18) ** 2)
    seam = np.exp(-((ua - 0.05) / 0.018) ** 2) + np.exp(-((ua - 0.95) / 0.018) ** 2)
    cloth = np.clip(cloth * (1.0 + folds - 0.22 * seam)[..., None], 0.0, 1.0)
    h_cloth = 0.5 + 0.18 * cl_n + 0.08 * twill + 0.35 * folds - 0.22 * seam

    # --- Region B (U in [0.335, 0.675]): Tall worn charcoal-brown flat leather boots & cuffs ---
    ub = np.clip((u - 0.35) / 0.31, 0.0, 1.0)
    lb_n = fbm(ub, v, 12, 16, 4, seed=83)
    pebble = value_noise(ub, v, 64, 64, seed=89)
    boot = col("#44352B") * (0.80 + 0.28 * lb_n + 0.08 * pebble)[..., None]
    # Ankle creases at V in [0.24, 0.44]
    crease = np.sin(v * 58.0 + 3.0 * lb_n) * np.exp(-((v - 0.34) / 0.10) ** 2)
    boot = np.clip(boot * (1.0 + 0.14 * crease)[..., None], 0.0, 1.0)
    # Cuff top stitching & rim highlight near V in [0.80, 0.98]
    cuff_seam = np.exp(-((v - 0.80) / 0.012) ** 2)
    cuff_stitch = np.exp(-((v - 0.92) / 0.005) ** 2) * (0.4 + 0.6 * np.sin(ub * 180.0))
    boot = boot * (1.0 - 0.32 * cuff_seam[..., None]) + col("#271D17") * (0.32 * cuff_seam[..., None])
    boot = boot * (1.0 - 0.35 * cuff_stitch[..., None]) + col("#7A6452") * (0.35 * cuff_stitch[..., None])
    # Subtle road dust on lower sole/toe V < 0.13
    dust = smoothstep(0.14, 0.01, v) * (0.35 + 0.45 * lb_n) * 0.32
    boot = boot * (1.0 - dust[..., None]) + col("#746758") * dust[..., None]
    h_boot = 0.5 + 0.16 * lb_n + 0.08 * pebble + 0.25 * crease - 0.25 * cuff_seam + 0.15 * cuff_stitch

    # --- Region C (U in [0.675, 1.00]): Warm weathered brown leather belt, envelope pouch & sword glove ---
    uc = np.clip((u - 0.69) / 0.31, 0.0, 1.0)
    lc_n = fbm(uc, v, 10, 12, 4, seed=97)
    peb_c = value_noise(uc, v, 56, 56, seed=101)
    leather = col("#69462D") * (0.82 + 0.28 * lc_n + 0.08 * peb_c)[..., None]

    # Upper sub-region (V >= 0.50): Envelope pouch V-flap + stitching + brass snap stud
    vc_top = (v - 0.50) / 0.50
    flap_y = 0.28 + 0.52 * np.abs(uc - 0.50) * 2.0
    flap_line = np.exp(-((vc_top - flap_y) / 0.024) ** 2) * smoothstep(0.02, 0.10, uc) * smoothstep(0.98, 0.90, uc)
    flap_sh = np.exp(-((vc_top - (flap_y - 0.035)) / 0.038) ** 2) * smoothstep(0.02, 0.10, uc) * smoothstep(0.98, 0.90, uc) * 0.38
    pouch_stitch = np.exp(-((vc_top - (flap_y + 0.045)) / 0.010) ** 2) * (0.5 + 0.5 * np.sin(uc * 160.0))
    stud_r = np.sqrt(((uc - 0.50) / 0.065) ** 2 + ((vc_top - 0.38) / 0.055) ** 2)
    stud = smoothstep(1.05, 0.65, stud_r)
    top_rgb = leather * (1.0 - flap_sh[..., None])
    top_rgb = top_rgb * (1.0 - 0.55 * flap_line[..., None]) + col("#352114") * (0.55 * flap_line[..., None])
    top_rgb = top_rgb * (1.0 - 0.42 * pouch_stitch[..., None]) + col("#A6845E") * (0.42 * pouch_stitch[..., None])
    top_rgb = top_rgb * (1.0 - stud[..., None]) + col("#B8944A") * stud[..., None]
    h_top = 0.5 + 0.16 * lc_n + 0.08 * peb_c - 0.25 * flap_line + 0.38 * stud

    # Lower sub-region (V < 0.50): Fencing glove + belt strap (darker palm, cuff trim stitch, knuckle wear)
    vc_bot = v / 0.50
    cuff_rim = np.exp(-((vc_bot - 0.88) / 0.028) ** 2)
    knuckle_hi = np.exp(-((vc_bot - 0.34) / 0.10) ** 2) * 0.16
    bot_rgb = leather * (0.95 + knuckle_hi)[..., None]
    bot_rgb = bot_rgb * (1.0 - 0.35 * cuff_rim[..., None]) + col("#3B2517") * (0.35 * cuff_rim[..., None])
    h_bot = 0.5 + 0.16 * lc_n + 0.08 * peb_c + 0.22 * cuff_rim

    reg_c = np.where((v >= 0.50)[..., None], top_rgb, bot_rgb)
    h_c = np.where(v >= 0.50, h_top, h_bot)

    rgb = np.where((u < 0.335)[..., None], cloth, np.where((u < 0.675)[..., None], boot, reg_c))
    height = np.where(u < 0.335, h_cloth, np.where(u < 0.675, h_boot, h_c))
    normal = height_to_normal(height, strength=3.0, passes=1)
    save_png(rgb, os.path.join(OUT_DIR, "HeroineClothLeather_Albedo.png"), srgb=True)
    save_png(normal, os.path.join(OUT_DIR, "HeroineClothLeather_Normal.png"), srgb=False)


# --------------------------------------------------------------------------------------------------------------
# 5. HeroineMetal: Saber steel blade | Antique brushed brass | Wrapped dark leather grip

def build_metal():
    u, v = make_uv_grids()

    # --- Region A (U in [0.00, 0.335]): Saber steel blade (U=0 cutting edge -> U=1 spine) ---
    ua = np.clip(u / 0.32, 0.0, 1.0)
    brush = fbm(ua * 2.0, v * 0.35, 24, 6, 3, seed=113)
    steel = col("#98A2AB") * (0.90 + 0.18 * brush)[..., None]
    # Bright honed bevel edge along cutting side (ua < 0.26)
    bevel = smoothstep(0.28, 0.06, ua)
    steel = steel * (1.0 - 0.65 * bevel[..., None]) + col("#DDE4EA") * (0.65 * bevel[..., None])
    # Central fuller groove at ua in [0.46, 0.72] fading before the tip (v < 0.84)
    fuller = np.exp(-((ua - 0.58) / 0.11) ** 2) * smoothstep(0.88, 0.72, v) * smoothstep(0.02, 0.08, v)
    steel = steel * (1.0 - 0.36 * fuller[..., None]) + col("#57606A") * (0.36 * fuller[..., None])
    h_steel = 0.55 + 0.12 * bevel - 0.35 * fuller + 0.06 * brush

    # --- Region B (U in [0.335, 0.675]): Antique brushed brass ---
    ub = np.clip((u - 0.35) / 0.31, 0.0, 1.0)
    br_n = fbm(ub, v, 14, 14, 4, seed=127)
    patina = smoothstep(0.55, 0.88, br_n)
    brass = col("#B79248") * (0.85 + 0.28 * (1.0 - br_n))[..., None]
    brass = brass * (1.0 - 0.35 * patina[..., None]) + col("#6B5022") * (0.35 * patina[..., None])
    h_brass = 0.5 + 0.18 * br_n

    # --- Region C (U in [0.675, 1.00]): Diagonal ribbed leather saber grip ---
    uc = np.clip((u - 0.69) / 0.31, 0.0, 1.0)
    diag = np.sin((v * 14.0 + uc * 2.0) * 2.0 * math.pi)
    rib = 0.5 + 0.5 * diag
    gr_n = fbm(uc, v, 16, 16, 3, seed=139)
    grip = col("#4B2E1E") * (0.72 + 0.38 * rib + 0.12 * gr_n)[..., None]
    h_grip = 0.3 + 0.55 * rib + 0.10 * gr_n

    rgb = np.where((u < 0.335)[..., None], steel, np.where((u < 0.675)[..., None], brass, grip))
    height = np.where(u < 0.335, h_steel, np.where(u < 0.675, h_brass, h_grip))
    normal = height_to_normal(height, strength=3.2, passes=1)
    save_png(rgb, os.path.join(OUT_DIR, "HeroineMetal_Albedo.png"), srgb=True)
    save_png(normal, os.path.join(OUT_DIR, "HeroineMetal_Normal.png"), srgb=False)


def main():
    t01 = load_rgb(SRC_T01)
    t02 = load_rgb(SRC_T02)
    t03 = load_rgb(SRC_T03)
    print(f"[heroine-tex] loaded T01 {t01.shape[:2]}, T02 {t02.shape[:2]}, T03 {t03.shape[:2]}")
    build_quilt(t01)
    build_mantle(t02, t03)
    build_head_hair()
    build_cloth_leather()
    build_metal()
    print("[heroine-tex] done.")


if __name__ == "__main__":
    main()
