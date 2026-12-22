# Heroine AI sculpt (pilot)

This folder holds a skinned, sculpted version of the Phase 3D heroine. It was generated from the H01 turnaround with open image-to-3D models on Colab. In the game it is the look **Heroine sculpt (AI)**, and the original rigid model stays available as **Princess (Phase 3D)**.

## Files

| Path | Role |
| --- | --- |
| `textured.glb` | Selected generator output: Hunyuan3D-2mv shape, reduced to 40,000 faces and painted by Hunyuan3D-2. glTF axes: faces +Z, Y up, normalized to about 2 units tall. |
| `shape_clean.glb` | Full-density Hunyuan3D-2mv shape after floater and degenerate-face removal: 189,826 vertices and 379,692 faces, in the same axes and scale as `textured.glb`. Source of the baked normal map. |
| [face/](face/README.md) | Head repaint: orthographic reference views, image-model prompts, the selected Gemini repaints, their landmarks and the record of each projected run. |
| `run_paint.json` | Paint run record: inputs, view boxes, seed, steps, octree resolution, models, Hunyuan3D-2 commit, GPU, timings and peak VRAM. |
| `fit.json` | Rig fit report from [rig_ai_heroine.py](../../../../tools/blender/rig_ai_heroine.py): landmarks, length ratios, welded and unweighted vertices, joint miss, swing weights and the normal bake. |
| [heroine_hunyuan3d.py](../../../../tools/colab/heroine_hunyuan3d.py), [setup_hunyuan3d.sh](../../../../tools/colab/setup_hunyuan3d.sh) | Colab generation. The [Colab README](../../../../tools/colab/README.md) has the workflow. |
| [rig_ai_heroine.py](../../../../tools/blender/rig_ai_heroine.py) | Blender fit, skin and normal bake. It writes `HeroineSculpt.fbx`, `HeroineSculpt_Albedo.png` and, with `--high shape_clean.glb`, `HeroineSculpt_Normal.png`. These are copied to `game/Assets/_Project/Forest/Heroine/Sculpt/`. |
| [preview_ai_mesh.py](../../../../tools/blender/preview_ai_mesh.py) | Side-by-side renders of a candidate mesh next to Heroine.fbx, for review only. |
| [HeroineSculpt.cs](../../../../game/Assets/_Project/Editor/HeroineSculpt.cs) | Unity installer, **Tools > AIGC > Heroine > Install Sculpt Look**, and the import postprocessor. |

## Pipeline

1. **Views.** The script cuts the front, right and back views out of H01. Each view gets the hy3dgen background remover, keeps only its largest region and is centred on a square canvas.
2. **Shape.** Hunyuan3D-2mv (`tencent/Hunyuan3D-2mv`, `hunyuan3d-dit-v2-mv`, fp16) generates the shape from the three views: 50 steps, octree 384, seed 2026. The floater and degenerate-face removers then clean it.
3. **Paint.** The shape is reduced to 40,000 faces and painted by Hunyuan3D-2 (`tencent/Hunyuan3D-2`: delight v2.0 and paint v2.0 turbo) from the front view. The run used Colab on an L4 (24 GB). Paint took 70 s, and VRAM peaked at 10.3 GB. The whole pilot used 1.88 compute units.
4. **Fit and skin.** Blender 5.3 runs `rig_ai_heroine.py`:
   - It turns the mesh to face +X, scales it to the rig height of 1.73 m and centres it between the thighs.
   - It welds the UV-seam splits: 6,712 duplicate vertices.
   - It builds bones on landmarks found on the mesh, named after the Heroine.fbx joints, and skins with bone-heat weights, at most four bones per vertex.
   - It poses each bone onto its joint and applies that as the new rest pose: arms straight down, every joint in place (miss 0 mm).
   - It adds the `Ponytail`, `Ponytail.Tip` and `Mantle.Back` joints at their Heroine.fbx positions. The hanging ponytail is found by shape (behind the skull, above the capelet) and split between the two ponytail joints by height. The back of the capelet is found by its russet colour and position. Because the capelet is fused to the body, `Mantle.Back` takes at most half of its weight.
   - Before skinning, it bakes `shape_clean.glb` into a 2048² tangent-space normal map (OpenGL, +Y) on the painted mesh's UVs, with Cycles on the GPU. The two shapes lie a mean 0.14 mm apart. Texels tilted more than 50 degrees, which come from rays crossing UV seams, are limited to 50 degrees: 6,045 texels, 0.14 % of the map.
   - Result: 19,980 vertices and 40,000 triangles, with 0 unweighted vertices. Vertices over 5 % weight: Ponytail 698, Ponytail.Tip 404, Mantle.Back 1,501.
5. **Unity.** `HeroineSculpt.cs` sets up the look:
   - Its import postprocessor gives the sculpt's bones the identity rest rotation of the Heroine.fbx joints and recomputes the bind poses.
   - The look is a second Heroine.fbx instance with its rigid body meshes hidden. The saber and scabbard stay.
   - A SkinnedMeshRenderer on that instance uses its joints as bones, so HunterPoser drives the sculpt with no code change.
   - The material is `AIGC/Heroine Surface` with the painted albedo and the baked normal map at `_BumpScale` 0.85.
   - The head of the albedo is repainted: [heroine_face_paint.py](../../../../tools/blender/heroine_face_paint.py) projects four Gemini repaints of orthographic head views back by 3D position ([run v1](face/README.md#v1-2026-12-21-in-the-game)).
   - HunterPoser's existing hair and mantle springs now move the sculpt's ponytail and capelet back.

## Known limits

- **Ponytail and mantle.** The ponytail hangs to the top of the capelet, shorter than in the concept. The mantle is a short capelet fused to the body instead of the long diagonal mantle, so only its back lifts.
- **Texture.** Hunyuan3D-2 painted the body from the front view only, so it is soft where the front view sees it at an angle. The head is repainted from four views ([run v1](face/README.md#v1-2026-12-21-in-the-game)): the face is crisp, and the jaw seam and the pale patches on the locks are gone. The repaint gave her slightly pointed ears, and from behind the locks beside the neck still show some skin colour. The gloved right hand and the bare left hand follow the concept.
- **Weights.** The hip panels of the tunic follow the thighs in a stride, so they stretch in a deep lunge. A swing of the ponytail stretches the hair where it meets the crown.
- **Next steps** for a production pass, if wanted: retopologize for cleaner deformation, then repaint the body from more views the same way.

## Provenance and rights

- **Input.** The H01 turnaround (`Gemini_Generated_Image_d54c3a82586a6bb2.jpeg`), generated by the user through Gemini Web, as recorded in the [heroine README](../README.md). The user authorized uploading it to the Colab VM on 2026-12-21. The raw take, the cut-out views and the raw shape stay in the Git-ignored `scratch/art-demo/heroine-ai/hy2mv-01/`. The cleaned full-density shape is kept here as `shape_clean.glb`, because the normal map is baked from it.
- **Models and code.** Hunyuan3D-2 commit `f8db63096c8282cb27354314d896feba5ba6ff8a`. The model cards list `tencent-hunyuan-community`, and the repository LICENSE is the *Tencent Hunyuan 3D 2.0 Community License Agreement*. Its main terms:
  - It does not apply in the European Union, the United Kingdom or South Korea, and use outside the licensed territory is unlicensed.
  - Products with more than 1 million monthly active users must request a licence from Tencent.
  - Tencent claims no rights in outputs, but outputs may not be used to improve other AI models.
  - Distributing the model or code requires a notice file. A "Powered by Tencent Hunyuan" mark is encouraged, not required.
  - Some source file headers in the repository still name a "Non-Commercial License Agreement".
  - Review the LICENSE and the storefront AI-disclosure rules before any public release.
- **Weights.** Model weights were downloaded only to the Colab VM and are not in this repository.
