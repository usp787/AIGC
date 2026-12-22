# Heroine sculpt: head repaint

Hunyuan3D-2 painted the sculpt from one low-resolution front view. The face was soft. The forelocks, the locks beside the cheeks and the area around the ears carried pale cream patches, and the jaw line had a hard seam. This folder holds the inputs for an image-model repaint of the head, the selected repaints and the record of each run. [heroine_face_paint.py](../../../../../tools/blender/heroine_face_paint.py) projects the repaint back into the albedo. Run v1 below is in the game.

## Files

| Path | Role |
| --- | --- |
| `views/<view>_ref.png` | The current albedo of the head, unlit, from an orthographic front, right, left or back camera, on a flat `#808080` background. This is the image to repaint. |
| `views/<view>_clay.png` | The same view of the shape under studio light, so the image model can see the forms. |
| `views/views.json` | Frame of every view: camera direction, centre, size and resolution. `project` needs it. |
| `paint/<view>.jpg` | The selected repaints of run v1, as the image model returned them. |
| `landmarks_v1.json` | Matching points between each reference view and its repaint, and the hair polygons, for run v1. |
| `project_v1.json` | The report of run v1: fit, gain and hair swap of every view. |

The views come from the rest mesh of `HeroineSculpt.fbx` and the albedo from the same run:

```sh
"C:/Program Files/Blender Foundation/Blender 5.3/blender.exe" -b --factory-startup \
    --python tools/blender/heroine_face_paint.py -- views \
    scratch/art-demo/heroine-ai/hy2mv-01/rig2/HeroineSculpt.fbx \
    scratch/art-demo/heroine-ai/hy2mv-01/rig2/HeroineSculpt_Albedo.png \
    art/characters/heroine/ai-sculpt/face/views
```

The front view frames the head closely (0.47 m). The side and back views reach down to the end of the ponytail (0.53 m). Even so, each view has about 19 px per cm on the head, about twice the albedo's 9.9 texels per cm.

## Repaint workflow

1. Repaint the front view first with prompt F1. Attach `front_ref.png`, `front_clay.png` and a crop of the H02 front portrait.
2. Repaint the right, left and back views with prompts F2 to F4. Attach the view's `_ref` and `_clay` images, a crop of the H02 profile and the F1 result, so the views agree.
3. Save the results as `front`, `right`, `left` and `back` (`.png`, `.jpg` or `.jpeg`) in a new folder, for example `scratch/art-demo/heroine-ai/hy2mv-01/face/paint/`. A missing view keeps the current texture where only it would have painted.
4. If the image model redrew the head instead of editing it in place, as Gemini did in run v1, write a landmarks file (see below). Then project and check. This reproduces run v1:

   ```sh
   "C:/Program Files/Blender Foundation/Blender 5.3/blender.exe" -b --factory-startup \
       --python tools/blender/heroine_face_paint.py -- project \
       scratch/art-demo/heroine-ai/hy2mv-01/rig2/HeroineSculpt.fbx \
       scratch/art-demo/heroine-ai/hy2mv-01/rig2/HeroineSculpt_Albedo.png \
       art/characters/heroine/ai-sculpt/face/views \
       art/characters/heroine/ai-sculpt/face/paint \
       scratch/art-demo/heroine-ai/hy2mv-01/face/out \
       --landmarks art/characters/heroine/ai-sculpt/face/landmarks_v1.json
   ```

   - `align_<view>.png` shows the reference, the overlay and the mapped repaint. The eyes, nose, mouth and hairline must sit on the reference's.
   - `project.json` reports each view's fit. Without landmarks, a silhouette Dice score under about 0.95 means the image model moved or reshaped the head: redo that view. With landmarks, the score only says how far the outlines differ after the warp (0.89 to 0.96 in run v1, where Gemini redrew the capelet and the ponytail). `min_area_ratio` must stay above zero, or the warp folds.
   - The `preview_*.png` renders show the result from each view, from three-quarters and under studio light. `preview_hair_mask.png` and `hair_mask.png` show what the hair polygons marked.
   - `blend_weight.png` shows which texels were repainted.
5. Copy `out/HeroineSculpt_Albedo.png` to `game/Assets/_Project/Forest/Heroine/Sculpt/`, run **Tools > AIGC > Heroine > Install Sculpt Look**, and check the heroine captures.
6. Keep the selected repaints in this folder as `paint/<view>.<ext>`, the landmarks as `landmarks_v<N>.json` and the report as `project_v<N>.json`, and record the run below.

A rerun of `rig_ai_heroine.py` writes the unrepainted albedo again, so project the kept repaints again afterwards. The projection is deterministic: the command above rewrites the albedo that is in the game byte for byte.

### Landmarks file

One entry per view, in [landmarks_v1.json](landmarks_v1.json):

- `ref` and `paint`: the same points in the reference view (1024 px) and in the repaint (its own pixels), as `[x, y]` from the top left. `names` labels them. Read the reference points off the clay view, the repaint points off a gridded close-up. Run v1 has 10 to 22 points per view, on the eyes, brows, nose, mouth corners, chin, jaw, ears, crown, hair outline, ponytail, collar and capelet edges.
- `hair`: polygons in reference pixels around strands of the mesh that the repaint covers with skin, an ear or the background. Trace the side towards the face and neck along the depth jumps of the clay view. The outer side can run into the background or into hair, because only light colours are swapped.

### How the projection works

- **Fit.** Without landmarks, each repaint is fitted to its reference silhouette (scale and shift, by FFT cross-correlation of the masks). That suits an edit that came back at another size or slightly off centre: in a synthetic test, a front view scaled by 0.9 and shifted by (80, 40) px was recovered to within 2 px. With landmarks, a thin-plate spline through the points maps the reference onto the repaint. Points on the frame border follow the points' affine fit, and a small smoothing term keeps the warp from folding where two points disagree.
- **Outline.** The repaint's outline mixes with the background, so colours within about 4 px of it, and the background, take the nearest colours further inside (push-pull fill).
- **Hair.** Texels that a view sees inside one of its hair polygons, facing it at least at about 0.2 to 0.45, are hair in every view. There, colours with a luma above about 0.36 to 0.52 change to the repaint's nearest hair colour: dark, saturated, red-brown pixels, spread by push-pull. Dark strands painted over the area stay.
- **Blend.** Each texel of the head, the neck and the hanging ponytail takes its colour from the views that see it:
  - The weight is (facing)^6, so views overlap only near 45 degrees. A second weight, 0.01 (facing)^2, takes over where every view sees the texel at a grazing angle, such as the crown and the undersides of the locks.
  - A view gives nothing where it cannot see the texel (ray test). Outside the repaint's silhouette it gives the filled colours at 0.3 of its weight.
  - The ponytail is found from the `Ponytail` and `Ponytail.Tip` skin weights.
- **Fade.** The blend fades out over the collar (1.36 to 1.41 m) and towards the shoulders (0.14 to 0.18 m from the midline). Elsewhere the old albedo stays only where no view sees the texel.
- **Tone.** A per-channel gain, limited to ±15 %, keeps each repaint's overall tone near the current albedo.
- **Seams.** Every texel takes its colour from its 3D position, so the UV seams on the head disappear.

## Prompts

Written for a multi-image editing model such as Gemini. Image numbers follow the attachment order.

### F1: front

Attach: 1 `front_ref.png`, 2 `front_clay.png`, 3 the H02 front portrait.

```text
Edit Image 1. It is an orthographic front render of a 3D game character's head and shoulders with a blurry, smeared texture. Repaint it as a crisp, finished hand-painted texture of the same character, seen from exactly the same camera.

Keep the layout pixel-aligned with Image 1: the same square size and framing, the same silhouette of the hair, head, neck, collar and capelet, and the eyes, eyebrows, nose, mouth, chin and ears exactly where they are now. Image 2 is a clay render of the same 3D shape from the same camera; follow its forms. The two curved strands on the forehead and the locks beside the cheeks in Image 2 are hair, so paint them as dark auburn hair, with no pale or cream patches.

Use Image 3 only for her face, hair and colours: a fine-boned young woman of about 22, grey-green eyes, decisive dark auburn eyebrows, a refined straight nose, a calm determined expression, a few light freckles and natural skin; rich dark auburn-chestnut hair with copper highlights. Keep the warm ivory standing collar and the dark russet-red wool capelet.

Style: semi-realistic hand-painted fantasy RPG character texture, fine gouache and watercolour brushwork, no ink outlines. The lighting must be flat and even, like an albedo map: no cast shadows, no rim light, no shine, no darkened edges. Keep the flat mid-grey background (#808080) everywhere outside the silhouette. Square 1:1 output at the highest resolution available. No text, no frame, no extra person, no head turn, no pose change, no perspective.
```

### F2: right side

Attach: 1 `right_ref.png`, 2 `right_clay.png`, 3 the H02 profile, 4 the F1 result.

```text
Edit Image 1. It is an orthographic right-side render of a 3D game character's head, ponytail and shoulders; she faces to the right. The texture is blurry and smeared. Repaint it as a crisp, finished hand-painted texture of the same character, seen from exactly the same camera.

Keep the layout pixel-aligned with Image 1: the same square size and framing, the same silhouette of the hair, ponytail, head, neck, collar and capelet, and the profile of the forehead, nose, lips and chin exactly where it is now. Image 2 is a clay render of the same 3D shape from the same camera; follow its forms. The pale cream patch behind her cheek in Image 1 is a painting error: paint a natural ear there with skin around it, and paint the lock in front of the ear as hair. The ponytail is tied high at the back of the crown with a thin dark leather cord and hangs down onto the capelet.

Match the face, hair and colours of Image 4, which is the front view of the same character, and the side profile of Image 3: grey-green eye, dark auburn eyebrow, rich dark auburn-chestnut hair with copper highlights, warm ivory standing collar, dark russet-red wool capelet.

Style: semi-realistic hand-painted fantasy RPG character texture, fine gouache and watercolour brushwork, no ink outlines. The lighting must be flat and even, like an albedo map: no cast shadows, no rim light, no shine, no darkened edges. Keep the flat mid-grey background (#808080) everywhere outside the silhouette. Square 1:1 output at the highest resolution available. No text, no frame, no extra person, no head turn, no pose change, no perspective.
```

### F3: left side

Attach: 1 `left_ref.png`, 2 `left_clay.png`, 3 the H02 profile, 4 the F1 result.

```text
Edit Image 1. It is an orthographic left-side render of a 3D game character's head, ponytail and shoulders; she faces to the left. The texture is blurry and smeared. Repaint it as a crisp, finished hand-painted texture of the same character, seen from exactly the same camera.

Keep the layout pixel-aligned with Image 1: the same square size and framing, the same silhouette of the hair, ponytail, head, neck, collar and capelet, and the profile of the forehead, nose, lips and chin exactly where it is now. Image 2 is a clay render of the same 3D shape from the same camera; follow its forms. The pale cream patches beside her cheek and neck in Image 1 are painting errors: paint a natural ear there with skin around it, and paint the locks in front of and below the ear as hair. The ponytail is tied high at the back of the crown with a thin dark leather cord and hangs down onto the capelet.

Match the face, hair and colours of Image 4, which is the front view of the same character. Image 3 shows her other side; this side looks the same, mirrored: grey-green eye, dark auburn eyebrow, rich dark auburn-chestnut hair with copper highlights, warm ivory standing collar, dark russet-red wool capelet.

Style: semi-realistic hand-painted fantasy RPG character texture, fine gouache and watercolour brushwork, no ink outlines. The lighting must be flat and even, like an albedo map: no cast shadows, no rim light, no shine, no darkened edges. Keep the flat mid-grey background (#808080) everywhere outside the silhouette. Square 1:1 output at the highest resolution available. No text, no frame, no extra person, no head turn, no pose change, no perspective.
```

### F4: back

Attach: 1 `back_ref.png`, 2 `back_clay.png`, 3 the H02 profile, 4 the F1 result.

```text
Edit Image 1. It is an orthographic back render of a 3D game character's head, ponytail and shoulders, seen from directly behind. The texture is blurry and smeared. Repaint it as a crisp, finished hand-painted texture of the same character, seen from exactly the same camera.

Keep the layout pixel-aligned with Image 1: the same square size and framing, and the same silhouette of the hair, ponytail, neck, collar and capelet. Image 2 is a clay render of the same 3D shape from the same camera; follow its forms. Paint the back of the head with the hair drawn back, the high ponytail tied with a thin dark leather cord at the upper back of the crown and hanging down the middle of her back onto the capelet, in large separated wavy locks. The pale patches on both sides of the neck in Image 1 are painting errors: they are locks of hair behind the ears. Keep the capelet plain dark russet-red wool.

Match the hair and colours of Image 4, which is the front view of the same character, and the ponytail of Image 3: rich dark auburn-chestnut hair with copper highlights, warm ivory collar, dark russet-red wool capelet.

Style: semi-realistic hand-painted fantasy RPG character texture, fine gouache and watercolour brushwork, no ink outlines. The lighting must be flat and even, like an albedo map: no cast shadows, no rim light, no shine, no darkened edges. Keep the flat mid-grey background (#808080) everywhere outside the silhouette. Square 1:1 output at the highest resolution available. No text, no frame, no extra person, no pose change, no perspective.
```

## Runs

Record each kept run here: the image model, the date, the attached images, any changes to the prompts, and the fit scores and gains from `project.json`.

### v1 (2026-12-21, in the game)

- **Repaints.** The user ran prompts F1 to F4 unchanged in Gemini (Google), with the attachments listed above, and saved four 2048 x 2048 JPEGs, kept as [paint/](paint). The model version was not recorded.
- **What came back.** Gemini redrew each view rather than editing it in place. The heads came back about 1.9 times larger, with longer faces than the mesh (eyes, nose and mouth 1.3 to 1.6 times further apart). It also gave her slightly pointed ears, swept the hair back without the two forelocks, and left the locks beside the cheeks out. A silhouette fit alone reached a Dice score of 0.83 to 0.89 and put the features off the mesh's, so v1 uses [landmarks_v1.json](landmarks_v1.json).
- **Fit** (from [project_v1.json](project_v1.json)):

  | View | Points | Dice | Gain (R, G, B) | Median / largest point miss | min_area_ratio | Texels swapped to hair |
  | --- | --- | --- | --- | --- | --- | --- |
  | front | 22 | 0.949 | 0.98, 1.10, 1.09 | 1.6 / 12 px (cheeks and ears) | 0.58 | 8,390 |
  | right | 19 | 0.893 | 0.91, 1.04, 1.04 | 2.3 / 16 px (nasion, brow) | 0.29 | 13,400 |
  | left | 19 | 0.894 | 0.92, 1.07, 1.07 | 2.7 / 17 px (nasion, brow) | 0.26 | 15,484 |
  | back | 10 | 0.961 | 0.85, 0.91, 0.95 | 1.6 / 8 px (crown) | 0.53 | 1,330 |

  Misses are in reference pixels (about 0.5 mm each). The largest come from point pairs that disagree, such as the cheek and ear on the front view, or the nasion and eye of a profile, which the repaint puts at the same height.
- **Result.** 484,084 of the 647,313 texels in the head region are repainted, and 63,716 are marked as hair. The face now has crisp grey-green eyes, brows, nose and lips, and the hard jaw seam is gone. The forelocks and the locks beside the cheeks read as hair from the front and the sides. The pale patches behind the cheeks became an ear with a lock in front of it.
- **Left as is.**
  - The pointed ears.
  - From behind, the locks beside the neck still show some ear and skin colour.
  - At the forehead's sides, the hairline from the repaint and the forelocks from the mesh do not quite agree.
  - The ponytail's end and the undersides of the locks take colours at grazing angles, so they are streakier than the rest.
  - In the forest light, the jaw's underside reads darker than in the unlit previews.
