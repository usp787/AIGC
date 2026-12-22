"""Repaints the AI sculpt's head from orthographic views.

Hunyuan3D-2 painted the sculpt from one low-resolution front view, so the face is soft and the sides of the head carry
pale patches. This script renders the head from four orthographic views for an image model to repaint, then projects
the repainted views back into the albedo.

Run with Blender 5.3:
  "C:/Program Files/Blender Foundation/Blender 5.3/blender.exe" -b --factory-startup \
      --python tools/blender/heroine_face_paint.py -- views <HeroineSculpt.fbx> <albedo.png> <view_dir>
  "C:/Program Files/Blender Foundation/Blender 5.3/blender.exe" -b --factory-startup \
      --python tools/blender/heroine_face_paint.py -- project <HeroineSculpt.fbx> <albedo.png> <view_dir> <paint_dir> <out_dir> \
      [--landmarks <landmarks.json>]

views writes, for the front, right, left and back views:
- <view>_ref.png: the current albedo, unlit, on a flat grey background. This is the image to repaint.
- <view>_clay.png: the shape under studio light, to show the image model where the features are.
- views.json: the orthographic frame of every view.

project reads <paint_dir>/<view>.png, .jpg or .jpeg for any of those views and maps each one onto its reference view:
- With --landmarks, a view listed there is warped by a thin-plate spline through matching points: "ref" in reference
  pixels, "paint" in repaint pixels, each [x, y] from the top left. Image models redraw a face with their own
  proportions, and the warp puts the repaint's eyes, nose, mouth, ears and hairline on the mesh's.
- Otherwise the repaint is fitted to the silhouette of its reference (scale and shift), which is enough for an
  aligned edit that came back at another size or slightly off centre.
- A view in the landmarks file can also list "hair" polygons in reference pixels: strands of the mesh, such as the
  forelocks and the locks beside the cheeks, that a redrawn repaint covers with skin, an ear or the background. Inside
  them, light repaint colours are replaced by the repaint's nearest hair colours, and its dark strands are kept. A
  texel that a view sees inside one of its polygons is hair in every view, so another view cannot paint skin on it.
Then it blends the views into the albedo of the head, the neck and the hanging ponytail:
- each texel takes the views that see it, weighted by how directly it faces them,
- a texel hidden in a view takes nothing from that view, and one outside the repaint's silhouette takes the
  nearest colours inside it, at a lower weight,
- where every view sees a texel at a grazing angle (the crown, the undersides of the locks), a gentler weighting
  takes over, so the old albedo survives only where no view sees the texel at all,
- the blend fades out over the collar and towards the shoulders.
Because every texel takes its colour from its 3D position, the UV seams on the head vanish.
It writes HeroineSculpt_Albedo.png, blend_weight.png, hair_mask.png, preview renders, align_<view>.png (the reference and the mapped
repaint side by side and overlaid) and project.json with the fit of each view.
"""
import json
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

VIEWS = {
    # Rig space: she faces +X, her left is +Y, Z is up. "forward" is the camera's viewing direction.
    "front": (-1.0, 0.0, 0.0),
    "right": (0.0, 1.0, 0.0),
    "left": (0.0, -1.0, 0.0),
    "back": (1.0, 0.0, 0.0),
}
RESOLUTION = 1024
BACKGROUND = (0.5, 0.5, 0.5)
# The repaint covers the head and the neck. It fades in over the collar, between these heights, and out towards the
# shoulders, between these distances from the midline (m).
FADE_LOW, FADE_HIGH = 1.36, 1.41
FADE_SIDE_IN, FADE_SIDE_OUT = 0.14, 0.18
# It also covers the hanging ponytail below the collar line: the vertices weighted to these joints by rig_ai_heroine.py.
PONYTAIL_BONES = ("Ponytail", "Ponytail.Tip")
PONYTAIL_FADE = (0.15, 0.4)
# Lower edge of each view's frame (m). The front view frames the face closely: image models paint a larger face
# better. The other views reach down to the end of the ponytail.
FRAME_LOW = {"front": 1.33, "right": 1.22, "left": 1.22, "back": 1.22}
# A texel takes a view with weight facing^FACING_POWER, so the views overlap only near 45 degrees. A second weight,
# GRAZING_SHARE * facing^GRAZING_POWER, decides where every view sees the texel at a grazing angle. The repaint
# replaces the old albedo as the best facing of any view that sees the texel rises through SEEN_FACING.
FACING_POWER = 6.0
GRAZING_POWER = 2.0
GRAZING_SHARE = 0.01
SEEN_FACING = (0.05, 0.2)
# Per-channel colour gain that keeps a repaint's overall tone near the current albedo, at most this far from 1.
MAX_GAIN = 0.15
# Weight of a view where the texel falls outside the repaint's silhouette and takes the nearest colours inside it.
OUTSIDE_WEIGHT = 0.3
# The colours of the repaint's outline mix with the background, so they are replaced by colours from further inside,
# this many repaint pixels in (about twice the box radius).
EDGE_ERODE_PX = 2
# Smoothing of the landmark warp, in normalized units. Zero passes exactly through every point.
WARP_SMOOTHING = 1e-3
# Hair polygons: repaint pixels darker than HAIR_SOURCE_LUMA and more saturated than HAIR_SOURCE_SATURATION are
# hair (shadowed skin in an ear is paler and greyer), and inside a polygon a colour is swapped for the nearest hair
# colour as its luma rises through HAIR_SWAP_LUMA. Polygon edges soften over HAIR_BLUR_PX.
HAIR_SOURCE_LUMA = 0.30
HAIR_SOURCE_SATURATION = 0.45
HAIR_SWAP_LUMA = (0.36, 0.52)
HAIR_BLUR_PX = 3
# A polygon marks a texel as hair once its view sees the texel at least this directly (facing), so a polygon drawn
# around a lock does not also claim the side of the head that the view sees edge-on.
HAIR_FACING = (0.2, 0.45)


def args():
    a = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    landmarks = None
    if "--landmarks" in a:
        i = a.index("--landmarks")
        landmarks = os.path.abspath(a[i + 1])
        del a[i:i + 2]
    if a[:1] == ["views"] and len(a) == 4 and landmarks is None:
        return a[0], [os.path.abspath(p) for p in a[1:]], {}
    if a[:1] == ["project"] and len(a) == 6:
        return a[0], [os.path.abspath(p) for p in a[1:]], {"landmarks": landmarks}
    raise SystemExit(__doc__)


def load_head(fbx, albedo_path):
    """The sculpt's rest mesh in rig space, unparented, with a material that shows the albedo."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx)
    mesh = next(o for o in bpy.data.objects if o.type == "MESH")
    # Keep the ponytail's skin weights as a colour attribute, so they can be baked to texels.
    ponytail = np.zeros(len(mesh.data.vertices), np.float32)
    groups = {g.index for g in mesh.vertex_groups if g.name in PONYTAIL_BONES}
    for v in mesh.data.vertices:
        ponytail[v.index] = sum(g.weight for g in v.groups if g.group in groups)
    attribute = mesh.data.color_attributes.new("ponytail", "FLOAT_COLOR", "POINT")
    attribute.data.foreach_set("color", np.repeat(np.clip(ponytail, 0, 1), 4).ravel())
    for modifier in list(mesh.modifiers):
        mesh.modifiers.remove(modifier)
    bpy.ops.object.select_all(action="DESELECT")
    mesh.select_set(True)
    bpy.context.view_layer.objects.active = mesh
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    for o in list(bpy.data.objects):
        if o != mesh:
            bpy.data.objects.remove(o, do_unlink=True)

    albedo = bpy.data.images.load(albedo_path)
    albedo.colorspace_settings.name = "sRGB"
    mat = bpy.data.materials.new("HeroineSculptPaint")
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    tex = nodes.new("ShaderNodeTexImage")
    tex.image = albedo
    tex.interpolation = "Linear"
    mat.node_tree.links.new(tex.outputs["Color"], nodes["Principled BSDF"].inputs["Base Color"])
    nodes.active = tex
    mesh.data.materials.clear()
    mesh.data.materials.append(mat)
    for p in mesh.data.polygons:
        p.material_index = 0
    return mesh, albedo, tex


def vertices(obj):
    v = np.empty(len(obj.data.vertices) * 3, np.float32)
    obj.data.vertices.foreach_get("co", v)
    return v.reshape(-1, 3)


def axes(forward):
    f = Vector(forward)
    right = f.cross(Vector((0.0, 0.0, 1.0)))
    up = right.cross(f)
    return f, right.normalized(), up.normalized()


def frames(mesh):
    """Each view's square frame around the head, neck and ponytail, above FRAME_LOW and inside the shoulders."""
    v = vertices(mesh)
    v = v[np.abs(v[:, 1]) < FADE_SIDE_OUT + 0.04]
    top = float(v[:, 2].max()) + 0.02
    out = {}
    for name, forward in VIEWS.items():
        low = FRAME_LOW[name]
        head = v[v[:, 2] > low]
        _, right, _ = axes(forward)
        across = head @ np.array(right, np.float32)
        lo, hi = float(across.min()), float(across.max())
        centre = Vector((0.0, 0.0, (low + top) / 2)) + right * ((lo + hi) / 2)
        out[name] = {"forward": list(forward), "right": list(right), "up": [0.0, 0.0, 1.0], "centre": list(centre),
                     "size_m": round(max(top - low, (hi - lo) * 1.06), 4), "resolution": RESOLUTION}
    return out


def camera(view):
    cam_data = bpy.data.cameras.get("PaintCam") or bpy.data.cameras.new("PaintCam")
    cam = bpy.data.objects.get("PaintCam") or bpy.data.objects.new("PaintCam", cam_data)
    if cam.name not in bpy.context.scene.collection.objects:
        bpy.context.scene.collection.objects.link(cam)
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = view["size_m"]
    cam_data.clip_start, cam_data.clip_end = 0.01, 10.0
    f, r, u = Vector(view["forward"]), Vector(view["right"]), Vector(view["up"])
    rotation = Matrix((r, u, -f)).transposed().to_4x4()
    cam.matrix_world = Matrix.Translation(Vector(view["centre"]) - f * 3.0) @ rotation
    bpy.context.scene.camera = cam


def render(view, path, clay=False, lit=False):
    """Renders a view with transparent film and returns its RGBA pixels, top row first.

    The albedo is shown unlit, or under studio light with lit=True. clay=True shows the shape alone.
    """
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.render.resolution_x = scene.render.resolution_y = view["resolution"]
    scene.render.resolution_percentage = 100
    scene.render.film_transparent = True
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.view_settings.view_transform = "Standard"
    scene.view_settings.look = "None"
    scene.display.render_aa = "8"
    shading = scene.display.shading
    shading.light = "STUDIO" if clay or lit else "FLAT"
    shading.color_type = "SINGLE" if clay else "TEXTURE"
    shading.single_color = (0.78, 0.76, 0.74)
    shading.show_cavity = clay
    shading.cavity_type = "BOTH"
    shading.show_object_outline = False
    shading.show_specular_highlight = False
    camera(view)
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    return read_image(path)


def read_image(path):
    img = bpy.data.images.load(path, check_existing=False)
    w, h = img.size
    px = np.empty(w * h * img.channels, np.float32)
    img.pixels.foreach_get(px)
    px = px.reshape(h, w, img.channels)[::-1].copy()
    bpy.data.images.remove(img)
    if px.shape[2] == 3:
        px = np.concatenate([px, np.ones((h, w, 1), np.float32)], axis=2)
    return px


def write_image(path, px, data=False):
    """Writes top-row-first RGB or RGBA pixels as an 8-bit PNG with the same channels."""
    h, w = px.shape[:2]
    alpha = px.shape[2] == 4
    if not alpha:
        px = np.concatenate([px, np.ones((h, w, 1), np.float32)], axis=2)
    img = bpy.data.images.new(os.path.basename(path), w, h, alpha=alpha)
    if data:
        img.colorspace_settings.name = "Non-Color"
    img.pixels.foreach_set(np.ascontiguousarray(px[::-1], np.float32).ravel())
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


def on_background(rgba):
    a = rgba[..., 3:4]
    return rgba[..., :3] * a + np.array(BACKGROUND, np.float32) * (1 - a)


def views_mode(fbx, albedo_path, view_dir):
    os.makedirs(view_dir, exist_ok=True)
    mesh, _, _ = load_head(fbx, albedo_path)
    views = frames(mesh)
    for name, view in views.items():
        ref = render(view, os.path.join(view_dir, name + "_ref.png"))
        write_image(os.path.join(view_dir, name + "_ref.png"), on_background(ref))
        clay = render(view, os.path.join(view_dir, name + "_clay.png"), clay=True)
        write_image(os.path.join(view_dir, name + "_clay.png"), on_background(clay))
    with open(os.path.join(view_dir, "views.json"), "w") as f:
        json.dump({"fbx": os.path.basename(fbx), "albedo": os.path.basename(albedo_path), "background": BACKGROUND,
                   "views": views}, f, indent=2)
    print("[face] views " + ", ".join(views))


def bilinear(img, rows, cols):
    """Samples an H x W x C image at fractional pixel centres (row, col), clamping at the border."""
    h, w = img.shape[:2]
    rows = np.clip(rows, 0, h - 1)
    cols = np.clip(cols, 0, w - 1)
    r0 = np.floor(rows).astype(np.int64)
    c0 = np.floor(cols).astype(np.int64)
    r1, c1 = np.minimum(r0 + 1, h - 1), np.minimum(c0 + 1, w - 1)
    fr, fc = (rows - r0)[..., None], (cols - c0)[..., None]
    top = img[r0, c0] * (1 - fc) + img[r0, c1] * fc
    bottom = img[r1, c0] * (1 - fc) + img[r1, c1] * fc
    return top * (1 - fr) + bottom * fr


def luma(rgb):
    return rgb[..., :3] @ np.array([0.2126, 0.7152, 0.0722], np.float32)


def box_blur(img, radius):
    """Separable box blur of an H x W image, applied twice."""
    for _ in range(2):
        for axis in (0, 1):
            pad = [(0, 0), (0, 0)]
            pad[axis] = (radius + 1, radius)
            c = np.cumsum(np.pad(img, pad, mode="edge"), axis=axis)
            img = (np.take(c, np.arange(2 * radius + 1, c.shape[axis]), axis=axis)
                   - np.take(c, np.arange(0, c.shape[axis] - 2 * radius - 1), axis=axis)) / (2 * radius + 1)
    return img


def polygon_mask(polygons, n, blur):
    """An n x n mask of the polygons ([x, y] pixel corners from the top left), softened by a blur."""
    rows, cols = np.mgrid[0:n, 0:n].astype(np.float64)
    mask = np.zeros((n, n), bool)
    for poly in polygons:
        pts = np.asarray(poly, np.float64)
        inside = np.zeros((n, n), bool)
        for (x0, y0), (x1, y1) in zip(pts, np.roll(pts, -1, axis=0)):
            crosses = (y0 > rows) != (y1 > rows)
            x = x0 + (rows - y0) * (x1 - x0) / np.where(y1 == y0, 1.0, y1 - y0)
            inside ^= crosses & (cols < x)
        mask |= inside
    return box_blur(mask.astype(np.float32), blur) if blur > 0 else mask.astype(np.float32)


def downsample(img, k):
    h, w = img.shape[:2]
    return img[:h - h % k, :w - w % k].reshape(h // k, k, w // k, k, *img.shape[2:]).mean(axis=(1, 3))


class Fit:
    """Maps reference pixels (row, col) to repaint pixels: q = s * (p + 0.5 + d) - 0.5 + c0."""

    def __init__(self, scale, shift, centre):
        self.scale, self.shift, self.centre = scale, np.asarray(shift, np.float64), np.asarray(centre, np.float64)

    def __call__(self, rows, cols):
        return (self.scale * (rows + 0.5 + self.shift[0]) - 0.5 + self.centre[0],
                self.scale * (cols + 0.5 + self.shift[1]) - 0.5 + self.centre[1])


class Warp:
    """Thin-plate spline from reference pixels to repaint pixels through matching landmarks.

    Points on the reference frame's border follow the least-squares affine fit of the landmarks, so the warp stays
    calm away from the head.
    """

    def __init__(self, ref, paint, n):
        ref, paint = np.asarray(ref, np.float64), np.asarray(paint, np.float64)
        self.n = n
        design = np.column_stack([np.ones(len(ref)), ref])
        affine = np.linalg.lstsq(design, paint, rcond=None)[0]
        edge = np.linspace(0, n - 1, 5)
        border = np.array([(x, y) for x in edge for y in edge if x in (0, n - 1) or y in (0, n - 1)])
        self.src = np.vstack([ref, border]) / n
        dst = np.vstack([paint, np.column_stack([np.ones(len(border)), border]) @ affine])
        k = len(self.src)
        system = np.zeros((k + 3, k + 3))
        system[:k, :k] = self.kernel(self.src, self.src) + WARP_SMOOTHING * np.eye(k)
        system[:k, k] = 1
        system[:k, k + 1:] = self.src
        system[k, :k] = 1
        system[k + 1:, :k] = self.src.T
        solution = np.linalg.solve(system, np.vstack([dst, np.zeros((3, 2))]))
        self.w, self.a = solution[:k], solution[k:]
        self.residual = float(np.abs(self.xy(ref) - paint).max())

    @staticmethod
    def kernel(a, b):
        r2 = ((a[:, None, :] - b[None, :, :]) ** 2).sum(axis=2)
        return np.where(r2 > 0, 0.5 * r2 * np.log(np.maximum(r2, 1e-12)), 0.0)

    def xy(self, pts):
        pts = np.asarray(pts, np.float64)
        out = np.empty((len(pts), 2))
        for i in range(0, len(pts), 65536):
            chunk = pts[i:i + 65536] / self.n
            out[i:i + 65536] = (self.kernel(chunk, self.src) @ self.w + self.a[0] + chunk @ self.a[1:])
        return out

    def __call__(self, rows, cols):
        shape = np.shape(rows)
        q = self.xy(np.column_stack([np.ravel(cols), np.ravel(rows)]))
        return q[:, 1].reshape(shape), q[:, 0].reshape(shape)

    def min_jacobian(self, mask, step=8):
        """Smallest local area scale of the warp inside the reference silhouette, relative to its median.

        Negative means the warp folds over itself; well above zero means it only stretches.
        """
        rows, cols = np.mgrid[0:self.n:step, 0:self.n:step].astype(np.float64)
        q_rows, q_cols = self(rows, cols)
        dr_r, dr_c = np.gradient(q_rows, step)
        dc_r, dc_c = np.gradient(q_cols, step)
        det = dr_r * dc_c - dr_c * dc_r
        inside = mask[::step, ::step] > 0.5
        det = det[inside] if inside.any() else det.ravel()
        return float(det.min() / np.median(det))


def fill_background(rgb, mask):
    """The repaint with its background filled by the nearest foreground colours (push-pull)."""
    levels = [(rgb * mask[..., None], mask.copy())]
    while min(levels[-1][1].shape) > 4:
        c, m = levels[-1]
        h, w = (m.shape[0] // 2) * 2, (m.shape[1] // 2) * 2
        levels.append((downsample(c[:h, :w], 2) * 4, downsample(m[:h, :w], 2) * 4))
    colour, weight = levels[-1]
    filled = colour / np.maximum(weight, 1e-6)[..., None]
    for c, m in reversed(levels[:-1]):
        h, w = m.shape
        # Bilinear upsampling, so the fill has no blocks.
        rows, cols = np.mgrid[0:h, 0:w].astype(np.float32)
        up = bilinear(filled, (rows + 0.5) / 2 - 0.5, (cols + 0.5) / 2 - 0.5)
        own = c / np.maximum(m, 1e-6)[..., None]
        t = np.clip(m, 0.0, 1.0)[..., None]
        filled = own * t + up * (1 - t)
    return np.where(mask[..., None] > 0.5, rgb, filled)


def foreground(paint):
    """The repaint's silhouette against the flat background it was asked to keep, sampled from its border."""
    rgb = paint[..., :3]
    border = np.concatenate([rgb[:8].reshape(-1, 3), rgb[-8:].reshape(-1, 3), rgb[:, :8].reshape(-1, 3),
                             rgb[:, -8:].reshape(-1, 3)])
    bg = np.median(border, axis=0)
    return (np.linalg.norm(rgb - bg, axis=2) > 0.09).astype(np.float32), bg


def fit_view(ref_mask, paint_mask, n):
    """The scale and shift that best overlay the repaint's silhouette on the reference's (Dice score)."""
    h, w = paint_mask.shape
    base = min(h, w) / n

    def search(k, scales, window, prior=(0.0, 0.0)):
        m = downsample(ref_mask, k) if k > 1 else ref_mask
        size = m.shape[0]
        pad = 2 * size
        fm = np.conj(np.fft.rfft2(m, (pad, pad)))
        rows, cols = np.mgrid[0:size, 0:size].astype(np.float64)
        best = (-1.0, None)
        for s in scales:
            centre = ((h - s * n) / 2, (w - s * n) / 2)
            # Sample the repaint on the coarse grid: coarse pixel p covers reference pixels k*p .. k*p + k - 1.
            fit = Fit(s, prior, centre)
            q_rows, q_cols = fit(rows * k + (k - 1) / 2, cols * k + (k - 1) / 2)
            warped = bilinear(paint_mask[..., None], q_rows, q_cols)[..., 0]
            inside = (q_rows >= 0) & (q_rows <= h - 1) & (q_cols >= 0) & (q_cols <= w - 1)
            warped *= inside
            corr = np.fft.irfft2(fm * np.fft.rfft2(warped, (pad, pad)), (pad, pad))
            limit = int(window * size)
            idx = np.r_[0:limit + 1, pad - limit:pad]
            sub = corr[np.ix_(idx, idx)]
            i, j = np.unravel_index(np.argmax(sub), sub.shape)
            dr = idx[i] if idx[i] <= limit else idx[i] - pad
            dc = idx[j] if idx[j] <= limit else idx[j] - pad
            dice = 2 * sub[i, j] / (m.sum() + warped.sum() + 1e-6)
            if dice > best[0]:
                best = (dice, (s, (prior[0] + dr * k, prior[1] + dc * k), centre))
        return best

    dice, (s, shift, centre) = search(4, base * np.linspace(0.8, 1.2, 41), 0.2)
    dice, (s, shift, centre) = search(2, s * np.linspace(0.985, 1.015, 13), 0.03, shift)
    dice, (s, shift, centre) = search(1, s * np.linspace(0.996, 1.004, 9), 0.008, shift)
    return Fit(s, shift, centre), float(dice)


def bake(mesh, kind, size):
    """Bakes the mesh's rig-space position, normal or ponytail weight into a float image, top row first."""
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    use_gpu()
    scene.cycles.samples = 1
    image = bpy.data.images.new("bake_" + kind, size, size, alpha=False, float_buffer=True, is_data=True)
    material = mesh.data.materials[0]
    if kind == "PONYTAIL":
        material = bpy.data.materials.new("PonytailBake")
        material.use_nodes = True
        tree = material.node_tree
        tree.nodes.clear()
        weight = tree.nodes.new("ShaderNodeAttribute")
        weight.attribute_name = "ponytail"
        emit = tree.nodes.new("ShaderNodeEmission")
        out = tree.nodes.new("ShaderNodeOutputMaterial")
        tree.links.new(weight.outputs["Color"], emit.inputs["Color"])
        tree.links.new(emit.outputs["Emission"], out.inputs["Surface"])
        paint_material, mesh.data.materials[0] = mesh.data.materials[0], material
    nodes = material.node_tree.nodes
    paint_node = nodes.active
    target = nodes.new("ShaderNodeTexImage")
    target.image = image
    nodes.active = target
    bpy.ops.object.select_all(action="DESELECT")
    mesh.select_set(True)
    bpy.context.view_layer.objects.active = mesh
    if kind == "NORMAL":
        bpy.ops.object.bake(type="NORMAL", normal_space="OBJECT", margin=8, use_clear=True)
    else:
        bpy.ops.object.bake(type="POSITION" if kind == "POSITION" else "EMIT", margin=8, use_clear=True)
    px = np.empty(size * size * 4, np.float32)
    image.pixels.foreach_get(px)
    nodes.remove(target)
    nodes.active = paint_node
    if kind == "PONYTAIL":
        mesh.data.materials[0] = paint_material
        bpy.data.materials.remove(material)
    bpy.data.images.remove(image)
    px = px.reshape(size, size, 4)[::-1, :, :3].copy()
    if kind == "NORMAL":
        return px * 2 - 1
    return px[..., 0] if kind == "PONYTAIL" else px


def use_gpu():
    prefs = bpy.context.preferences.addons["cycles"].preferences
    for kind in ("OPTIX", "CUDA", "HIP", "ONEAPI", "METAL"):
        try:
            prefs.compute_device_type = kind
        except TypeError:
            continue
        prefs.get_devices()
        if any(d.type == kind for d in prefs.devices):
            for d in prefs.devices:
                d.use = d.type == kind
            bpy.context.scene.cycles.device = "GPU"
            return kind
    bpy.context.scene.cycles.device = "CPU"
    return "CPU"


def smoothstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def find_paint(paint_dir, name):
    for ext in (".png", ".jpg", ".jpeg"):
        path = os.path.join(paint_dir, name + ext)
        if os.path.isfile(path):
            return path
    return None


def project_mode(fbx, albedo_path, view_dir, paint_dir, out_dir, landmarks=None):
    os.makedirs(out_dir, exist_ok=True)
    with open(os.path.join(view_dir, "views.json")) as f:
        views = json.load(f)["views"]
    marks = {}
    if landmarks:
        with open(landmarks) as f:
            marks = {k: v for k, v in json.load(f).items() if k in VIEWS}
    mesh, albedo, _ = load_head(fbx, albedo_path)
    size = albedo.size[0]
    old = np.empty(size * size * 4, np.float32)
    albedo.pixels.foreach_get(old)
    old = old.reshape(size, size, 4)[::-1, :, :3].copy()

    position = bake(mesh, "POSITION", size)
    normal = bake(mesh, "NORMAL", size)
    length = np.linalg.norm(normal, axis=2)
    valid = (length > 0.9) & (length < 1.1)
    normal /= np.maximum(length, 1e-6)[..., None]
    ponytail = smoothstep(*PONYTAIL_FADE, bake(mesh, "PONYTAIL", size))
    head = (smoothstep(FADE_LOW, FADE_HIGH, position[..., 2])
            * (1 - smoothstep(FADE_SIDE_IN, FADE_SIDE_OUT, np.abs(position[..., 1]))))
    region = np.maximum(head, ponytail) * valid
    texels = np.argwhere(region > 0)
    p = position[texels[:, 0], texels[:, 1]]
    nrm = normal[texels[:, 0], texels[:, 1]]

    tree = BVHTree.FromObject(mesh, bpy.context.evaluated_depsgraph_get())
    colour_sum = np.zeros((len(texels), 3), np.float64)
    weight_sum = np.zeros(len(texels), np.float64)
    hair_flag = np.zeros(len(texels), np.float64)
    best_facing = np.zeros(len(texels), np.float64)
    seen = {}
    report = {}
    for name, view in views.items():
        path = find_paint(paint_dir, name)
        if path is None:
            continue
        n = view["resolution"]
        ref = render(view, os.path.join(out_dir, "_mask.png"))
        ref_mask = ref[..., 3]
        paint = read_image(path)
        paint_mask, bg = foreground(paint)
        if name in marks:
            fit = Warp(marks[name]["ref"], marks[name]["paint"], n)
        else:
            fit, _ = fit_view(ref_mask, paint_mask, n)

        f, r, u = (np.array(view[k], np.float64) for k in ("forward", "right", "up"))
        c, s = np.array(view["centre"], np.float64), view["size_m"]
        rows = (0.5 - (p - c) @ u / s) * n - 0.5
        cols = ((p - c) @ r / s + 0.5) * n - 0.5
        q_rows, q_cols = fit(rows, cols)
        h, w = paint.shape[:2]
        facing = nrm @ -f
        candidate = (facing > 0.05) & (q_rows >= 0) & (q_rows <= h - 1) & (q_cols >= 0) & (q_cols <= w - 1)
        inside = bilinear(paint_mask[..., None], q_rows, q_cols)[..., 0] > 0.5

        # A texel is hidden in this view if a ray towards the camera hits the mesh.
        toward = Vector(-f)
        for i in np.flatnonzero(candidate):
            origin = Vector(p[i]) + Vector(nrm[i]) * 0.0015 + toward * 0.0005
            if tree.ray_cast(origin, toward, 5.0)[0] is not None:
                candidate[i] = False

        core = (box_blur(paint_mask, EDGE_ERODE_PX) > 0.999).astype(np.float32)
        filled = fill_background(paint[..., :3], core)
        colour = bilinear(filled, q_rows, q_cols)
        # Hair colours of the repaint, spread into everything else, for the strands it painted as skin.
        rgb_max, rgb_min = paint[..., :3].max(axis=2), paint[..., :3].min(axis=2)
        saturation = (rgb_max - rgb_min) / np.maximum(rgb_max, 1e-3)
        hair = ((core > 0.5) & (luma(paint) < HAIR_SOURCE_LUMA) & (saturation > HAIR_SOURCE_SATURATION)
                & (paint[..., 0] > paint[..., 2])).astype(np.float32)
        hair_filled = fill_background(paint[..., :3], hair)
        polygons = marks.get(name, {}).get("hair", [])
        # Keep the repaint's overall tone near the current albedo, measured where both silhouettes overlap.
        ref_rows, ref_cols = np.mgrid[0:n, 0:n].astype(np.float64)
        fq_rows, fq_cols = fit(ref_rows, ref_cols)
        warped = bilinear(filled, fq_rows, fq_cols)
        warped_mask = bilinear(paint_mask[..., None], fq_rows, fq_cols)[..., 0]
        both = (ref_mask > 0.99) & (warped_mask > 0.99)
        gain = np.clip(ref[..., :3][both].mean(axis=0) / np.maximum(warped[both].mean(axis=0), 1e-3),
                       1 - MAX_GAIN, 1 + MAX_GAIN)
        colour = np.clip(colour * gain, 0.0, 1.0)
        dice = 2 * float((ref_mask * warped_mask).sum()) / float(ref_mask.sum() + warped_mask.sum() + 1e-6)
        overlay = np.where(warped_mask[..., None] > 0.5, warped, np.array(BACKGROUND, np.float32))
        hair_colour = np.clip(bilinear(hair_filled, q_rows, q_cols) * gain, 0.0, 1.0)
        if polygons:
            locks = polygon_mask(polygons, n, HAIR_BLUR_PX)
            flag = bilinear(locks[..., None], rows, cols)[..., 0] * smoothstep(*HAIR_FACING, facing)
            hair_flag = np.maximum(hair_flag, np.where(candidate, flag, 0.0))
            # The overlay shows this view's own polygons, swapped where the reference has a surface.
            ref_swap = (locks * smoothstep(*HAIR_SWAP_LUMA, luma(warped * gain)) * (ref_mask > 0.5))[..., None]
            hair_warped = bilinear(hair_filled, fq_rows, fq_cols)
            overlay = np.where(ref_mask[..., None] > 0.5, overlay * (1 - ref_swap) + hair_warped * ref_swap, overlay)
        write_image(os.path.join(out_dir, "align_" + name + ".png"),
                    np.concatenate([on_background(ref), 0.5 * on_background(ref) + 0.5 * overlay, overlay], axis=1))

        facing = np.where(candidate, np.clip(facing, 0.0, 1.0), 0.0)
        weight = (facing ** FACING_POWER + GRAZING_SHARE * facing ** GRAZING_POWER) * np.where(inside, 1.0, OUTSIDE_WEIGHT)
        best_facing = np.maximum(best_facing, facing)
        seen[name] = (colour, hair_colour, weight, candidate)
        report[name] = {"paint": os.path.basename(path), "paint_size": [w, h], "silhouette_dice": round(dice, 4),
                        "background": [round(float(x), 3) for x in bg], "gain": [round(float(x), 3) for x in gain],
                        "texels_seen": int(candidate.sum()), "texels_inside_silhouette": int((candidate & inside).sum()),
                        "hair_polygons": len(polygons)}
        if isinstance(fit, Warp):
            report[name].update({"landmarks": len(marks[name]["ref"]), "landmark_residual_px": round(fit.residual, 2),
                                 "min_area_ratio": round(fit.min_jacobian(ref_mask), 3)})
        else:
            report[name].update({"scale": round(fit.scale, 5), "shift_px": [round(float(x), 1) for x in fit.shift]})
    if os.path.exists(os.path.join(out_dir, "_mask.png")):
        os.remove(os.path.join(out_dir, "_mask.png"))
    if not report:
        raise SystemExit("No repainted views (front.png, right.png, left.png or back.png) in " + paint_dir)

    # Swap light colours to hair on every texel a polygon marked, in every view, then blend the views.
    for name, (colour, hair_colour, weight, candidate) in seen.items():
        swap = hair_flag * smoothstep(*HAIR_SWAP_LUMA, luma(colour))
        colour = colour * (1 - swap[:, None]) + hair_colour * swap[:, None]
        colour_sum += colour * weight[:, None]
        weight_sum += weight
        report[name]["texels_swapped_to_hair"] = int((candidate & (swap > 0.5)).sum())
        print("[face] %s %s" % (name, json.dumps(report[name])))

    paint_colour = colour_sum / np.maximum(weight_sum, 1e-9)[:, None]
    alpha = region[texels[:, 0], texels[:, 1]] * smoothstep(*SEEN_FACING, best_facing)
    new = old.copy()
    new[texels[:, 0], texels[:, 1]] = old[texels[:, 0], texels[:, 1]] * (1 - alpha[:, None]) + paint_colour * alpha[:, None]
    out_albedo = os.path.join(out_dir, "HeroineSculpt_Albedo.png")
    write_image(out_albedo, new)
    blend = np.zeros((size, size), np.float32)
    blend[texels[:, 0], texels[:, 1]] = alpha
    write_image(os.path.join(out_dir, "blend_weight.png"), np.repeat(blend[..., None], 3, axis=2), data=True)
    marked = np.zeros((size, size), np.float32)
    marked[texels[:, 0], texels[:, 1]] = hair_flag
    hair_map = os.path.join(out_dir, "hair_mask.png")
    write_image(hair_map, np.repeat(marked[..., None], 3, axis=2), data=True)

    # Previews with the new albedo, from each view and a closer three-quarter view.
    albedo.filepath = out_albedo
    albedo.reload()
    for name, view in views.items():
        write_image(os.path.join(out_dir, "preview_" + name + ".png"),
                    on_background(render(view, os.path.join(out_dir, "preview_" + name + ".png"))))
    quarter = dict(views["front"])
    d = Vector((-1.0, 0.6, -0.1)).normalized()
    quarter.update({"forward": list(d), "right": list(axes(d)[1]), "up": list(axes(d)[2])})
    write_image(os.path.join(out_dir, "preview_threequarter.png"),
                on_background(render(quarter, os.path.join(out_dir, "preview_threequarter.png"))))
    write_image(os.path.join(out_dir, "preview_threequarter_lit.png"),
                on_background(render(quarter, os.path.join(out_dir, "preview_threequarter_lit.png"), lit=True)))
    # Where the hair polygons marked the mesh as hair (white).
    albedo.filepath = hair_map
    albedo.reload()
    write_image(os.path.join(out_dir, "preview_hair_mask.png"),
                on_background(render(quarter, os.path.join(out_dir, "preview_hair_mask.png"))))

    summary = {"albedo_in": os.path.basename(albedo_path), "albedo_out": os.path.basename(out_albedo),
               "texels_in_region": int(len(texels)), "texels_repainted_over_half": int((alpha > 0.5).sum()),
               "fade_height_m": [FADE_LOW, FADE_HIGH], "fade_side_m": [FADE_SIDE_IN, FADE_SIDE_OUT],
               "facing_power": FACING_POWER, "grazing_power": GRAZING_POWER, "grazing_share": GRAZING_SHARE,
               "texels_marked_hair": int((hair_flag > 0.5).sum()), "views": report}
    with open(os.path.join(out_dir, "project.json"), "w") as f:
        json.dump(summary, f, indent=2)
    print("[face] repainted %d texels" % summary["texels_repainted_over_half"])


def main():
    mode, paths, options = args()
    if mode == "views":
        views_mode(*paths)
    else:
        project_mode(*paths, **options)


if __name__ == "__main__":
    main()
