"""Offline mock-up: how should the heroine's face be made, on the mesh the game uses now?

Renders HeroineIllustrated.fbx in Blender 5.3 with the preview shading of tools/blender/preview_illustrated.py. Nothing here
is imported by the game. The flat maps and the smaller nose come from tools/blender/face_heroine.py, which makes the files of
the game's "Drawn face (AI)" look. Run face_card.py cards first, then this, then face_card.py figures:
  blender -b --factory-startup --python docs/character-face-study/face_options.py -- <work_dir>

  now     the paint in the game
  blank   the painted face replaced by the flat skin colours of the palette
  marks   blank, with the card of a brow and one stroke per eye
  drawn   blank, with a drawn card
  shaped  drawn, with a smaller nose and a softer mouth and chin in the mesh. angry, startled and soft swap only its card.
All but now also bend the normals of the face toward a ball, so the shadow edge ignores the bumps of the sculpt.
The flat maps are kept in the work folder. Delete HeroineDrawnFace_Lit.png there to bake them again.
"""
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
sys.path.insert(0, os.path.join(REPO, "tools", "blender"))
import face_heroine as face             # noqa: E402
import preview_illustrated as preview   # noqa: E402

WORK = sys.argv[sys.argv.index("--") + 1]
MAPS = face.SOURCE
PIXEL = 1.64 / 190                  # metres per pixel at the game's camera, 1080p


def smoothed(body):
    """Normals of a smoothed copy, as the game stores them. Call it before the mesh has any custom normals."""
    copy = body.copy()
    copy.data = body.data.copy()
    bpy.context.scene.collection.objects.link(copy)
    copy.modifiers.clear()
    smooth = copy.modifiers.new("S", "SMOOTH")
    smooth.factor, smooth.iterations = 0.6, 30
    bpy.context.view_layer.update()
    mesh = copy.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
    n = np.empty(len(mesh.vertices) * 3, np.float32)
    mesh.vertices.foreach_get("normal", n)
    bpy.data.objects.remove(copy)
    return n.reshape(-1, 3)


def bent(normals, body, position, share):
    """Pulls the normals of the face toward those of a ball inside the head."""
    out = np.stack([position[:, 0] - 0.06, position[:, 1], (position[:, 2] - 1.57) * 0.6], 1)
    out /= np.maximum(np.linalg.norm(out, axis=1), 1e-6)[:, None]
    out = out @ np.array(body.matrix_world.to_3x3())
    height = np.clip((position[:, 2] - 1.50) / 0.03, 0, 1) * np.clip((1.64 - position[:, 2]) / 0.03, 0, 1)
    part = (share * height * np.clip((position[:, 0] - 0.07) / 0.05, 0, 1))[:, None]
    n = normals * (1 - part) + out * part
    return n / np.maximum(np.linalg.norm(n, axis=1), 1e-6)[:, None]


def add_card(material, path):
    """Lays the card over the lit and the shadow colour, inside the face only. In shadow it is darker."""
    tree = material.node_tree
    links = tree.links
    switch = next(n for n in tree.nodes if n.type == "MIX" and n.blend_type == "MIX")
    uv = tree.nodes.new("ShaderNodeUVMap")
    uv.uv_map = "Card"
    card = tree.nodes.new("ShaderNodeTexImage")
    card.image = bpy.data.images.load(path, check_existing=True)
    card.extension = "CLIP"
    links.new(uv.outputs[0], card.inputs[0])
    mask = tree.nodes.new("ShaderNodeTexImage")
    mask.image = bpy.data.images.load(os.path.join(WORK, "HeroineDrawnFace_Shade.png"), check_existing=True)
    mask.image.alpha_mode = "CHANNEL_PACKED"
    share = tree.nodes.new("ShaderNodeMath")
    share.operation = "MULTIPLY"
    links.new(card.outputs[1], share.inputs[0])
    links.new(mask.outputs[1], share.inputs[1])
    for socket, tint in ((6, (0.55, 0.42, 0.50, 1)), (7, (1, 1, 1, 1))):
        source = switch.inputs[socket].links[0].from_socket
        tone = tree.nodes.new("ShaderNodeMix")
        tone.data_type, tone.blend_type = "RGBA", "MULTIPLY"
        tone.inputs[0].default_value = 1.0
        links.new(card.outputs[0], tone.inputs[6])
        tone.inputs[7].default_value = tint
        over = tree.nodes.new("ShaderNodeMix")
        over.data_type = "RGBA"
        links.new(share.outputs[0], over.inputs[0])
        links.new(source, over.inputs[6])
        links.new(tone.outputs[2], over.inputs[7])
        links.new(over.outputs[2], switch.inputs[socket])


def main():
    if not os.path.exists(os.path.join(WORK, "HeroineDrawnFace_Lit.png")):
        face.flat_maps(WORK)
    body, rig, position = face.load()
    part = bpy.data.objects["HeroineTrailing"]
    face.wrap(body, position)
    before = np.empty(len(position) * 3, np.float32)
    body.data.vertices.foreach_get("co", before)
    moved = face.reshape(body, position)        # taken before she turns toward the camera
    shaped = np.empty_like(before)
    body.data.vertices.foreach_get("co", shaped)
    body.data.vertices.foreach_set("co", before)
    body.data.update()
    plain = smoothed(body)
    round_face = bent(plain, body, position, 0.85)
    scene, camera = preview.stage()
    scene.render.film_transparent = True
    scene.render.image_settings.color_mode = "RGBA"
    line = preview.ink()
    preview.dress(part, preview.toon("Trailing", *(os.path.join(MAPS, f"HeroineTrailing_{x}.png") for x in ("Lit", "Shade"))), line, 1.1 * PIXEL)
    rig.rotation_mode = "XYZ"
    rig.matrix_world = Matrix.Rotation(np.radians(preview.YAW), 4, "Z") @ rig.matrix_world
    for name in ("now", "blank", "marks", "drawn", "shaped", "angry", "startled", "soft"):
        maps = [os.path.join(MAPS, f"HeroineIllustrated_{x}.png") if name == "now" else os.path.join(WORK, f"HeroineDrawnFace_{x}.png") for x in ("Lit", "Shade")]
        preview.undress(body)
        if name == "shaped":
            face.wrap(body, moved)
            body.data.vertices.foreach_set("co", shaped)
            body.data.update()
        body.data.normals_split_custom_set_from_vertices([tuple(x) for x in (plain if name == "now" else round_face)])
        material = preview.toon(name, *maps)
        if name != "now":
            add_card(material, os.path.join(WORK, f"card_{'drawn' if name == 'shaped' else name}.png"))
        # A thinner line close up, as the game's line keeps its width in pixels.
        for shot, width, centre, span, size, around in (
                ("game", 1.1 * PIXEL, (-0.05, 0.98), 300 * PIXEL, (300, 260), 0),
                ("side", 0.0016, (0.04, 1.575), 0.42, (800, 800), 0),
                ("talk", 0.0016, (0.0, 1.575), 0.42, (800, 800), 42)):
            if name in ("angry", "startled", "soft") and shot != "talk":
                continue
            preview.undress(body)
            preview.dress(body, material, line, width)
            preview.pose(rig, *preview.HEROINE_POSES["idle"])
            preview.shoot(WORK, f"{name}_{shot}", scene, camera, centre, span, size, around)


if __name__ == "__main__":
    main()
