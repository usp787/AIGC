"""Heroine image-to-3D pilot with Hunyuan3D-2mv (multi-view shape) and Hunyuan3D-2 paint (texture).

Runs on a Colab GPU runtime (an L4 with 24 GB is enough), not locally. tools/colab/README.md has the workflow.

Input: the H01 turnaround sheet (front, right profile and back views of the heroine on a flat grey background).
Output in --out:
  views/{front,right,back}.png   cut-out views fed to the model
  shape_raw.glb                  untextured multi-view shape, as generated
  shape_clean.glb                floaters and degenerate faces removed, full density (for normal baking)
  textured.glb                   shape_clean reduced to --faces and painted from the front view
  run.json                       inputs, seed, settings, timings and model ids

Usage on the VM:
  python heroine_hunyuan3d.py --sheet /content/turnaround.jpeg --out /content/out/hy2mv
      [--steps 50] [--octree 384] [--seed 2026] [--faces 40000] [--reuse-shape] [--skip-paint]
--reuse-shape paints the shape_clean.glb already in --out instead of generating a new shape.
"""
import argparse
import json
import os
import time

import numpy as np
import torch
from PIL import Image

# Pixel boxes (left, top, right, bottom) of each view in the 2688x1512 H01 sheet, with a margin.
# Measured locally from the background difference. The side view shows her right side.
VIEW_BOXES = {
    "front": (220, 50, 1010, 1480),
    "right": (1060, 50, 1520, 1480),
    "back": (1590, 50, 2380, 1480),
}
SHAPE_MODEL = ("tencent/Hunyuan3D-2mv", "hunyuan3d-dit-v2-mv")
PAINT_MODEL = "tencent/Hunyuan3D-2"


def cut_out(sheet, box, remover):
    """Crops one view, removes the background and keeps only the largest opaque region (drops the ground line)."""
    from scipy import ndimage

    crop = sheet.crop(box).convert("RGB")
    rgba = remover(crop).convert("RGBA")
    alpha = np.asarray(rgba)[..., 3]
    labels, count = ndimage.label(alpha > 127)
    if count > 1:
        sizes = ndimage.sum(np.ones_like(labels), labels, range(1, count + 1))
        keep = labels == (1 + int(np.argmax(sizes)))
        keep = ndimage.binary_dilation(keep, iterations=2)
        data = np.asarray(rgba).copy()
        data[..., 3] = np.where(keep, data[..., 3], 0)
        rgba = Image.fromarray(data)
    # Square canvas with the figure centred, so every view keeps the same scale and framing.
    rgba = rgba.crop(rgba.getbbox())
    side = int(max(rgba.size) * 1.1)
    canvas = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    canvas.paste(rgba, ((side - rgba.width) // 2, (side - rgba.height) // 2))
    return canvas


def generate_shape(args, views, log):
    from hy3dgen.shapegen import DegenerateFaceRemover, FloaterRemover, Hunyuan3DDiTFlowMatchingPipeline

    shape = Hunyuan3DDiTFlowMatchingPipeline.from_pretrained(SHAPE_MODEL[0], subfolder=SHAPE_MODEL[1], variant="fp16")
    mesh = shape(image=views, num_inference_steps=args.steps, octree_resolution=args.octree, num_chunks=20000,
                 generator=torch.manual_seed(args.seed), output_type="trimesh")[0]
    mesh.export(os.path.join(args.out, "shape_raw.glb"))
    mesh = FloaterRemover()(mesh)
    mesh = DegenerateFaceRemover()(mesh)
    mesh.export(os.path.join(args.out, "shape_clean.glb"))
    log["faces_clean"] = int(len(mesh.faces))
    log["peak_vram_gb_shape"] = round(torch.cuda.max_memory_allocated() / 2**30, 2)
    del shape
    torch.cuda.empty_cache()
    return mesh


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--sheet", required=True)
    parser.add_argument("--out", required=True)
    parser.add_argument("--steps", type=int, default=50)
    parser.add_argument("--octree", type=int, default=384)
    parser.add_argument("--seed", type=int, default=2026)
    parser.add_argument("--faces", type=int, default=40000, help="face budget of the painted mesh, 0 keeps all")
    parser.add_argument("--reuse-shape", action="store_true")
    parser.add_argument("--skip-paint", action="store_true")
    args = parser.parse_args()

    import trimesh
    from hy3dgen.rembg import BackgroundRemover
    from hy3dgen.shapegen import FaceReducer

    os.makedirs(os.path.join(args.out, "views"), exist_ok=True)
    log = {"sheet": os.path.basename(args.sheet), "boxes": VIEW_BOXES, "steps": args.steps,
           "octree_resolution": args.octree, "seed": args.seed, "shape_model": "/".join(SHAPE_MODEL),
           "gpu": torch.cuda.get_device_name(0), "timings_s": {}}
    if os.path.exists("/content/hunyuan3d2.commit"):
        log["hunyuan3d2_commit"] = open("/content/hunyuan3d2.commit").read().strip()
    started = time.time()

    sheet = Image.open(args.sheet)
    remover = BackgroundRemover()
    views = {}
    for name, box in VIEW_BOXES.items():
        views[name] = cut_out(sheet, box, remover)
        views[name].save(os.path.join(args.out, "views", f"{name}.png"))
    log["timings_s"]["views"] = round(time.time() - started, 1)

    t = time.time()
    if args.reuse_shape:
        mesh = trimesh.load(os.path.join(args.out, "shape_clean.glb"), force="mesh")
        log["reused_shape"] = True
    else:
        mesh = generate_shape(args, views, log)
    log["timings_s"]["shape"] = round(time.time() - t, 1)

    if not args.skip_paint:
        from hy3dgen.texgen import Hunyuan3DPaintPipeline

        t = time.time()
        if args.faces:
            mesh = FaceReducer()(mesh, max_facenum=args.faces)
        log["faces_painted"] = int(len(mesh.faces))
        torch.cuda.reset_peak_memory_stats()
        paint = Hunyuan3DPaintPipeline.from_pretrained(PAINT_MODEL)
        textured = paint(mesh, image=views["front"])
        textured.export(os.path.join(args.out, "textured.glb" if args.faces else "textured_full.glb"))
        log["paint_model"] = PAINT_MODEL
        log["timings_s"]["paint"] = round(time.time() - t, 1)
        log["peak_vram_gb_paint"] = round(torch.cuda.max_memory_allocated() / 2**30, 2)

    log["timings_s"]["total"] = round(time.time() - started, 1)
    with open(os.path.join(args.out, "run.json" if not args.reuse_shape else "run_paint.json"), "w") as f:
        json.dump(log, f, indent=2)
    print("DONE", json.dumps(log))


if __name__ == "__main__":
    main()
