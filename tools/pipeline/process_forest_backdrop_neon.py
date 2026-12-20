"""Offline image preparation for the Neon painted forest backdrop assets.

Reads the three Gemini Neon takes from scratch/art-demo/agy-neon-03/ and writes Unity-ready PNG textures under
game/Assets/_Project/Forest/Textures/:
  - ForestBackdropFarNeon.png      (opaque moonlit sky, ridges and mist horizon)
  - ForestBackdropMidPinesNeon.png (RGBA mid-distance pine strip with white-matte alpha extraction and colour
                                    decontamination so mipmaps and bilinear filtering never show a white fringe)
  - ForestRoadDirtNeon.png         (seamless painted dirt road swatch)

Run from the repository root:
    blender -b --factory-startup --python tools/pipeline/process_forest_backdrop_neon.py
Optional preview composite on a dark backdrop:
    blender -b --factory-startup --python tools/pipeline/process_forest_backdrop_neon.py -- --preview <path.png>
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


def extract_pines_from_white(arr):
    """Extracts crisp alpha from a pure-white background and removes white fringe via un-premultiplication and
    edge colour dilation into transparent pixels."""
    rgb = arr[..., :3].copy()
    # Distance of the darkest channel from pure white: white JPEG noise <= 0.05, lightest pine highlight >= 0.28.
    min_ch = np.minimum(rgb[..., 0], np.minimum(rgb[..., 1], rgb[..., 2]))
    dist = 1.0 - min_ch
    alpha = np.clip((dist - 0.065) / 0.215, 0.0, 1.0)
    alpha = np.where(alpha < 0.05, 0.0, alpha)

    # Decontaminate edge RGB: recover foreground C_fg from C_obs = a * C_fg + (1 - a) * White.
    edge_mask = (alpha > 0.0) & (alpha < 0.999)
    a_safe = np.maximum(alpha[..., None], 0.24)
    decontam = np.clip((rgb - (1.0 - alpha[..., None])) / a_safe, 0.0, 1.0)
    pine_base = np.array([0.11, 0.18, 0.18], dtype=np.float32)
    low_t = np.clip(alpha[..., None] / 0.45, 0.0, 1.0)
    decontam = decontam * low_t + pine_base * (1.0 - low_t)
    rgb = np.where(edge_mask[..., None], decontam, rgb)

    # Fill fully transparent pixels with dilated foreground colours (4 iterations) + deep pine fallback
    # so GPU bilinear filtering and mipmap generation never bleed white onto pine edges.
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


def option(flag):
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if flag in args and args.index(flag) + 1 < len(args):
        return args[args.index(flag) + 1]
    return None


def main():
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


if __name__ == "__main__":
    main()
