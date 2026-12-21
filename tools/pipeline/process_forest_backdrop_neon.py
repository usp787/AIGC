"""Offline image preparation for all Neon hand-painted forest textures (F1-F8).

Reads the eight Gemini Neon takes from scratch/art-demo/agy-neon-03/ and writes Unity-ready PNG textures under
game/Assets/_Project/Forest/Textures/:
  - ForestBackdropFarNeon.png            (F1: opaque moonlit sky, ridges and mist horizon, 2688x1512)
  - ForestBackdropMidPinesNeon.png       (F2: RGBA mid-distance pine strip with white-matte alpha extraction
                                          and edge colour decontamination, 2688x1512)
  - ForestRoadDirtNeon.png               (F3: seamless painted dirt road swatch, 2048x2048)
  - ForestMossNeon.png + _Normal.png     (F4: seamless painted forest moss, 1024x1024)
  - ForestRockNeon.png + _Normal.png     (F5: seamless painted slate rock, 1024x1024)
  - ForestBarkNeon.png + _Normal.png     (F6: seamless painted vertical pine bark, 1024x1024)
  - ForestNeedlesNeon.png + _Normal.png  (F7: seamless painted evergreen pine boughs, 1024x1024)
  - ForestSoilNeon.png + _Normal.png     (F8: seamless painted subterranean earth strata, 1024x1024)

Run from the repository root:
    blender -b --factory-startup --python tools/pipeline/process_forest_backdrop_neon.py
Optional --props-only flag processes only F4-F8 without rewriting F1-F3.
"""

import os
import sys

import bpy
import numpy as np

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SRC_DIR = os.path.join(REPO, "scratch", "art-demo", "agy-neon-03")
OUT_DIR = os.path.join(REPO, "game", "Assets", "_Project", "Forest", "Textures")

SRC_FAR = os.path.join(SRC_DIR, "Gemini_Generated_Image_199baddd35034b4b.jpeg")
SRC_PINES = os.path.join(SRC_DIR, "Gemini_Generated_Image_2a3aa9531613a8d4.jpeg")
SRC_DIRT = os.path.join(SRC_DIR, "Gemini_Generated_Image_54d6d8d151af62c7.jpeg")

PROP_SOURCES = [
    ("ForestMossNeon", "Gemini_Generated_Image_949596fedc320110.jpeg", 2.8),
    ("ForestRockNeon", "Gemini_Generated_Image_a48a1644a63f1a9b.jpeg", 3.6),
    ("ForestBarkNeon", "Gemini_Generated_Image_85513d6336d990bc.jpeg", 3.8),
    ("ForestNeedlesNeon", "Gemini_Generated_Image_999e9dcabd77f85f.jpeg", 2.6),
    ("ForestSoilNeon", "Gemini_Generated_Image_6c6acd60549d432a.jpeg", 2.4),
]


def load_rgba(path):
    if not os.path.isfile(path):
        raise FileNotFoundError(f"Missing source image: {path}")
    img = bpy.data.images.load(path, check_existing=False)
    w, h = img.size[0], img.size[1]
    arr = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(arr)
    bpy.data.images.remove(img)
    return arr.reshape((h, w, 4))


def save_png(arr, path, rgba=True):
    h, w, _ = arr.shape
    os.makedirs(os.path.dirname(path), exist_ok=True)
    img = bpy.data.images.new(os.path.basename(path), width=w, height=h, alpha=rgba)
    img.colorspace_settings.name = "sRGB"
    img.pixels.foreach_set(np.ascontiguousarray(arr, dtype=np.float32).ravel())
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)
    print(f"[backdrop] wrote {os.path.relpath(path, REPO)} ({w}x{h}, {'RGBA' if rgba else 'RGB'})")


def downsample_2x(arr):
    """Clean 2x2 area-average downsample for 2048x2048 -> 1024x1024 textures."""
    h, w, c = arr.shape
    if h % 2 != 0 or w % 2 != 0:
        return arr
    return arr.reshape((h // 2, 2, w // 2, 2, c)).mean(axis=(1, 3)).astype(np.float32)


def blur_periodic_3x3(field):
    """Gentle periodic Gaussian-like 3x3 smoothing so derived normal maps follow brushwork instead of JPEG noise."""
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


def derive_normal_rgba(rgb, strength=3.0):
    """Derives a clean periodic tangent-space normal map from painterly albedo luminance."""
    lum = 0.299 * rgb[..., 0] + 0.587 * rgb[..., 1] + 0.114 * rgb[..., 2]
    # Two soft smoothing passes capture painted ridges and crevices without grainy artefacts.
    height = blur_periodic_3x3(blur_periodic_3x3(lum))
    dx = (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)) * 0.5 * strength
    dy = (np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)) * 0.5 * strength
    nx, ny, nz = -dx, -dy, np.ones_like(height)
    inv = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz)
    out = np.ones((rgb.shape[0], rgb.shape[1], 4), dtype=np.float32)
    out[..., 0] = np.clip(nx * inv * 0.5 + 0.5, 0.0, 1.0)
    out[..., 1] = np.clip(ny * inv * 0.5 + 0.5, 0.0, 1.0)
    out[..., 2] = np.clip(nz * inv * 0.5 + 0.5, 0.0, 1.0)
    return out


def extract_pines_from_white(arr):
    """Extracts crisp alpha from a pure-white background and removes white fringe via un-premultiplication and
    edge colour dilation into transparent pixels."""
    rgb = arr[..., :3].copy()
    min_ch = np.minimum(rgb[..., 0], np.minimum(rgb[..., 1], rgb[..., 2]))
    dist = 1.0 - min_ch
    alpha = np.clip((dist - 0.065) / 0.215, 0.0, 1.0)
    alpha = np.where(alpha < 0.05, 0.0, alpha)

    edge_mask = (alpha > 0.0) & (alpha < 0.999)
    a_safe = np.maximum(alpha[..., None], 0.24)
    decontam = np.clip((rgb - (1.0 - alpha[..., None])) / a_safe, 0.0, 1.0)
    pine_base = np.array([0.11, 0.18, 0.18], dtype=np.float32)
    low_t = np.clip(alpha[..., None] / 0.45, 0.0, 1.0)
    decontam = decontam * low_t + pine_base * (1.0 - low_t)
    rgb = np.where(edge_mask[..., None], decontam, rgb)

    solid = alpha > 0.05
    fill_rgb = np.where(solid[..., None], rgb, pine_base)
    known = solid.copy()
    for _ in range(4):
        acc = np.zeros_like(fill_rgb)
        cnt = np.zeros(known.shape, dtype=np.float32)
        for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
            shifted_known = np.roll(known, (dy, dx), axis=(0, 1))
            shifted_rgb = np.roll(fill_rgb, (dy, dx), axis=(0, 1))
            acc += shifted_rgb * shifted_known[..., None]
            cnt += shifted_known
        grow = (~known) & (cnt > 0)
        fill_rgb = np.where(grow[..., None], acc / np.maximum(cnt[..., None], 1.0), fill_rgb)
        known = known | grow

    out = np.empty_like(arr)
    out[..., :3] = np.where(alpha[..., None] > 0.0, rgb, fill_rgb)
    out[..., 3] = alpha
    opaque_pct = 100.0 * float(np.mean(alpha > 0.5))
    print(f"[backdrop] mid pines cutout: {opaque_pct:.1f}% opaque")
    return out


def has_flag(flag):
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    return flag in args


def option(flag):
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if flag in args and args.index(flag) + 1 < len(args):
        return args[args.index(flag) + 1]
    return None


def main():
    if not has_flag("--props-only"):
        far = load_rgba(SRC_FAR)
        pines = extract_pines_from_white(load_rgba(SRC_PINES))
        dirt = load_rgba(SRC_DIRT)
        save_png(far, os.path.join(OUT_DIR, "ForestBackdropFarNeon.png"), rgba=False)
        save_png(pines, os.path.join(OUT_DIR, "ForestBackdropMidPinesNeon.png"), rgba=True)
        save_png(dirt, os.path.join(OUT_DIR, "ForestRoadDirtNeon.png"), rgba=False)

        preview = option("--preview")
        if preview:
            a = pines[..., 3:4]
            comp = np.ones_like(far)
            comp[..., :3] = far[..., :3] * (1.0 - a) + pines[..., :3] * a
            save_png(comp, preview, rgba=False)

    for out_name, src_file, bump_strength in PROP_SOURCES:
        arr = load_rgba(os.path.join(SRC_DIR, src_file))
        if arr.shape[0] > 1024:
            arr = downsample_2x(arr)
        save_png(arr, os.path.join(OUT_DIR, f"{out_name}.png"), rgba=False)
        normal = derive_normal_rgba(arr[..., :3], strength=bump_strength)
        save_png(normal, os.path.join(OUT_DIR, f"{out_name}_Normal.png"), rgba=False)


if __name__ == "__main__":
    main()
