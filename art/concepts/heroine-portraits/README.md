# Heroine portraits

One set of prompts for a dialogue portrait of the heroine and five expressions of the same picture. The user ran the same text and attachments by hand in Gemini and in GPT on 2026-12-30. The background is in the [character face study](../../../docs/character-face-study.md).

**Gemini is the tool for her portraits.** The six chosen pictures are in this folder, as downloaded: [p0-base](p0-base.jpeg), [e1-angry](e1-angry.jpeg), [e2-startled](e2-startled.jpeg), [e3-hurt](e3-hurt.jpeg), [e4-soft-smile](e4-soft-smile.jpeg) and [e5-worried](e5-worried.jpeg). They are not in the game yet.

## Result

![Six portraits from Gemini above six from GPT. Under each expression, a map shows what changed from the base portrait. For Gemini only the face is dark. For GPT the outlines of hair and clothes show too.](gemini-and-gpt.png)

| | Gemini | GPT |
| --- | --- | --- |
| **Picture outside the face** | Stays the same. No visible change, and nothing moved by more than 0.2 pixels. | 2 to 6% of the pixels change visibly, and parts of it move by up to 1.2 pixels |
| **Expressions** | Clear, but restrained. E5 looks at the viewer, not down and away as asked. | Stronger. E1 and E2 read faster at a small size, and E5 looks away as asked. |
| **Likeness to `ref-2-face.png`** | Younger, with larger eyes | Closer |
| **Style** | Even ink lines and flat colour, close to the figure in the game | More painterly light, close to plate C |
| **Size** | 1664 × 2496, JPEG | 1024 × 1536, PNG |

Both sets are good enough to use. Gemini wins on the point that matters most for a set: it changes the face and leaves the rest alone, so the pictures can be swapped without any repair. The GPT folder also holds an `aligned` set with only the brows, eyes and mouth copied onto its P0. That solves the same problem in one more step.

The measurement compares each expression with its own P0 at 1024 × 1536, on her figure outside a box around the face. A visible change is more than 24 of 255 in any colour channel.

**Small deviations in the Gemini set** — The lining is checked instead of striped, and the collar is quilted like the jacket. Correct them in P0 only if they bother you beside the figure in the game, because all five expressions would have to be made again.

## Make another expression

Work in `scratch/art-demo/heroine-portraits/`, which Git ignores. It holds all raw pictures and both references:

- `ref-1-style.png` — the heroine of [plate C](../royal-incognito/c-first-rustle.png), cut out alone. It gives the drawing style, light and colour.
- `ref-2-face.png` — her front and side view from the H02 sheet. It gives her features, hair and clothes.

1. Start a new chat in Gemini for every expression.
2. Attach only `p0-base.jpeg`. Do not start from another expression: an edit of an edit drifts away from her.
3. Use the text of E1 to E5 below, and change the line and the three points under `NEW EXPRESSION`.
4. Download the original file, not a screenshot. Lay it over P0 and check that only the face changed.

If an expression is too weak, add: `The previous result was too subtle. Push the brows, the eyelids and the mouth twice as far.`

For another character, run P0 with that character's references and description. If it comes out grey, add at the end: `The previous result was too grey. Make the mantle a much stronger red, the hair more copper and the shadows deeper.`

## Later

- Cut out the background.
- Draw the face card of the [drawn-face look](../../../game/README.md#drawn-face-look) again in the style of the chosen portrait, so the small figure and the portrait match.
- Build the dialogue screen that shows them.

## P0 — Base portrait

```text
Generate ONE vertical 2:3 portrait image at the highest available resolution. Follow this specification literally and keep every item in the AVOID list out of the picture.

PURPOSE: the neutral dialogue portrait of the heroine of a dark fairy-tale game. Later, only her brows, eyes and mouth will be edited to show other emotions, so her face must be completely visible and clearly drawn.

REFERENCE:
Picture 1 gives the STYLE: how lines, light, skin, hair and cloth are drawn. Do not copy its pose.
Picture 2 gives the PERSON: her features, hair and clothes, once from the front and once from the side. She must be recognisable as the same woman. Do not copy its heavy black outlines.

SUBJECT: one young woman, 22 years old, fine-boned, watchful and proud. A princess who travels in disguise.
1. Face: slim oval, straight small nose, defined jaw, decisive dark auburn brows, large grey-green eyes with a dark upper lash line and one clear highlight each, a few light freckles across the nose and cheeks, natural lips.
2. Expression: calm and neutral. Mouth closed, brows relaxed, a direct look at the viewer.
3. Hair: dark auburn-chestnut with copper light, tied into a high, tousled ponytail with a dark leather cord. The ponytail falls behind her shoulder on the left side of the picture. Loose copper forelocks frame the forehead and the temples. No strand crosses an eye, a brow or the mouth.
4. Clothes: warm ivory quilted jacket with a diamond pattern and a low standing collar, brown leather toggles on a diagonal closing. Dark charcoal sleeves. A russet-red wool mantle over both shoulders, held by one small brass clasp at the chest. A glimpse of its striped lining in cream, slate blue and rust.

POSE AND FRAMING: from the top of her head to her waist. Her body is turned about 30 degrees toward the right side of the picture, her head about 15 degrees, and both eyes, both brows and the whole mouth are visible. Shoulders relaxed, arms down, hands outside the picture. The head is about one quarter of the picture height, with a little free space above the hair. The camera is at the height of her eyes. No tilt.

LIGHT: one clear warm light from the upper right, one clean edge of shadow on her cheek, nose and neck, and a thin cool rim light on the hair and the shoulder on the left. No shadow across the eyes.

STYLE: hand-drawn anime illustration for a high-quality 2D game. Fine dark brown ink lines of varying width, two or three clear tones per surface, a light watercolour grain in cloth and hair. The skin is smooth and simply shaded, without pores.

COLOUR: strong and saturated. Mantle #A63A2A with shadows #5E1B1E. Jacket #EADDC2 with shadows #A08C78. Hair #7A3420 with copper light #C96A36 and shadows #351312. Skin #F0C3A4 with shadows #C27E6C. Eyes #5F8C74. The darkest lines are nearly black.

BACKGROUND: completely flat, solid pure blue (#2F6BFF) from edge to edge, also between the strands of hair. No gradient, no scenery, no shadow, no glow. No blue light on her.

AVOID: photograph, 3D render, plastic skin, grey or washed-out colours, heavy make-up, open mouth, smile, hands, weapon, crown, jewellery, other people, text, letters, signature, border, frame, watermark.
```

## E1 — Angry

```text
Edit the attached picture. Return the same picture at the same size and in the same 2:3 shape. Change ONLY her brows, her eyes and eyelids, and her mouth.

NEW EXPRESSION: controlled anger. She has just been betrayed and holds herself back.
- Brows: pulled down and together, the inner ends low, two short folds between them.
- Eyes: narrowed, the lower lids tense, a hard direct look at the viewer. Grey-green, with their highlights.
- Mouth: closed and pressed into a firm line, the corners slightly down, the jaw set.
It must be readable at a glance when the picture is only 300 pixels high.

KEEP EXACTLY AS IT IS: her identity, the outline of the head, the nose, the ears, the freckles, every strand of hair, the clothes, the clasp, the pose, the angle and size of the head, the position in the picture, the light, the line style, all colours and the flat blue background. If the new picture is laid over the old one, nothing outside the brows, eyes and mouth may move.

AVOID: a new pose, a turned or tilted head, a zoom, a crop, new details, redrawn hair, redrawn clothes, tears, blood, text, border, watermark.
```

## E2 — Startled

```text
Edit the attached picture. Return the same picture at the same size and in the same 2:3 shape. Change ONLY her brows, her eyes and eyelids, and her mouth.

NEW EXPRESSION: startled. Something moved in the dark behind the viewer.
- Brows: raised high and arched, the forehead still smooth.
- Eyes: wide open, a little white visible above the iris, smaller pupils, a direct look at the viewer. Grey-green, with their highlights.
- Mouth: slightly open in a short breath, a small dark oval, only the edge of the upper teeth.
It must be readable at a glance when the picture is only 300 pixels high.

KEEP EXACTLY AS IT IS: her identity, the outline of the head, the nose, the ears, the freckles, every strand of hair, the clothes, the clasp, the pose, the angle and size of the head, the position in the picture, the light, the line style, all colours and the flat blue background. If the new picture is laid over the old one, nothing outside the brows, eyes and mouth may move.

AVOID: a new pose, a turned or tilted head, a zoom, a crop, new details, redrawn hair, redrawn clothes, a scream, tears, text, border, watermark.
```

## E3 — Hurt

```text
Edit the attached picture. Return the same picture at the same size and in the same 2:3 shape. Change ONLY her brows, her eyes and eyelids, and her mouth.

NEW EXPRESSION: pain that she tries to hide after a blow.
- Brows: drawn together, the inner ends raised, the outer ends low.
- Eyes: the eye on the left side of the picture squeezed nearly shut, the other half open and looking at the viewer. Grey-green, with its highlight.
- Mouth: slightly open on one side, clenched teeth, the corners pulled back.
It must be readable at a glance when the picture is only 300 pixels high.

KEEP EXACTLY AS IT IS: her identity, the outline of the head, the nose, the ears, the freckles, every strand of hair, the clothes, the clasp, the pose, the angle and size of the head, the position in the picture, the light, the line style, all colours and the flat blue background. If the new picture is laid over the old one, nothing outside the brows, eyes and mouth may move.

AVOID: a new pose, a turned or tilted head, a zoom, a crop, new details, redrawn hair, redrawn clothes, wounds, blood, dirt, tears, text, border, watermark.
```

## E4 — Soft smile

```text
Edit the attached picture. Return the same picture at the same size and in the same 2:3 shape. Change ONLY her brows, her eyes and eyelids, and her mouth.

NEW EXPRESSION: a small, warm, slightly tired smile for a friend. She has not smiled for a long time.
- Brows: relaxed, the inner ends a little raised.
- Eyes: soft, the lower lids slightly lifted, a warm look at the viewer. Grey-green, with their highlights.
- Mouth: closed, both corners clearly raised, one corner a little higher.
It must be readable at a glance when the picture is only 300 pixels high.

KEEP EXACTLY AS IT IS: her identity, the outline of the head, the nose, the ears, the freckles, every strand of hair, the clothes, the clasp, the pose, the angle and size of the head, the position in the picture, the light, the line style, all colours and the flat blue background. If the new picture is laid over the old one, nothing outside the brows, eyes and mouth may move.

AVOID: a new pose, a turned or tilted head, a zoom, a crop, new details, redrawn hair, redrawn clothes, a grin, visible teeth, closed eyes, text, border, watermark.
```

## E5 — Worried

```text
Edit the attached picture. Return the same picture at the same size and in the same 2:3 shape. Change ONLY her brows, her eyes and eyelids, and her mouth.

NEW EXPRESSION: worry and grief that she does not say aloud.
- Brows: the inner ends raised and drawn together, the outer ends low.
- Eyes: open, the upper lids a little heavy, looking down and toward the right side of the picture, past the viewer. Grey-green, with their highlights.
- Mouth: closed, the lower lip slightly tense, the corners a little down.
It must be readable at a glance when the picture is only 300 pixels high.

KEEP EXACTLY AS IT IS: her identity, the outline of the head, the nose, the ears, the freckles, every strand of hair, the clothes, the clasp, the pose, the angle and size of the head, the position in the picture, the light, the line style, all colours and the flat blue background. If the new picture is laid over the old one, nothing outside the brows, eyes and mouth may move.

AVOID: a new pose, a turned or tilted head, a zoom, a crop, new details, redrawn hair, redrawn clothes, tears, closed eyes, text, border, watermark.
```
