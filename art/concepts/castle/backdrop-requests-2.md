# Castle images, second round

Seven prompts for the manual Gemini web workflow. They follow the user's review of the [first sixteen images](backdrop-requests.md) on 2026-12-29: one colossal gate seen from the front, a far richer entrance hall and gallery in gold and red, a damaged saint in the middle of the hall, and a rose window with real impact. The other images of the first round stay in use.

**Status** — All seven exist since 2026-12-29, in the ignored `scratch/art-demo/castle/`. The user also ran the I1b prompt with GPT and chose that result, `i1b-grand-hall.png`, as the look of the whole castle. The Gemini hall is kept as `i1b-grand-hall-gemini.jpeg` and is not used. The other Gemini pictures are not made again: [grade_castle_art.py](../../../tools/pipeline/grade_castle_art.py) gives them the gold, red and black of the GPT hall. The results and a before-and-after sheet are in `scratch/art-demo/castle/graded/`.

## What changes and why

| First round | Verdict | Now |
| --- | --- | --- |
| E2 sky | Too grey. The concept by GPT has the wanted contrast and danger. | **No new image.** [build_castle_sky.py](../../../tools/pipeline/build_castle_sky.py) gives the painted clouds the colours of that concept. |
| E3 gatehouse | A wall with a small gate has no grandeur. | E3b: one gate, twelve adults high, alone against the sky. |
| I1 entrance hall | Too plain. The prompt asked for bare walls and forbade red cloth. | I1b, with the statue I7 and its relic I8 in front of it. |
| I2 gallery | Has to match the new hall. | I2b |
| I3 chapel | Good. | Keep it. I3b is a new window that goes over the old one. |
| I4 marble, I5 furnishings, I6 ledges | Fit. | Keep them. The aubergine cloth becomes crimson locally. I9 adds a carpet. |

The user's reference for the hall is the main hall of the police station in the Resident Evil 2 remake. The prompts take over its principles only: a symmetrical room two storeys high, a statue on the central axis that everything leads to, stairs and galleries on both sides that show where the player will go later, and pools of warm light in the dark. Its architecture, statue and emblems are not to be copied.

## Use

Start a new chat for each prompt, attach the listed pictures, and save to `scratch/art-demo/castle/` under the names below. Add `-2`, `-3` for extra takes.

| Round | Prompt | Shape | Attach from `scratch/art-demo/castle/` | Save as |
| ---: | --- | --- | --- | --- |
| 1 | E3b great gate | 1:1 | `e3-gatehouse.jpeg` | `e3b-great-gate` |
| 1 | I1b grand hall | 21:9 | `i3-chapel.jpeg` | `i1b-grand-hall` |
| 1 | I3b rose window | 1:1 | `i3-chapel.jpeg` | `i3b-rose-window` |
| 2 | I2b gallery | 21:9 | finished I1b | `i2b-gallery` |
| 2 | I7 saint | 2:3 | finished I1b, then `r1-lost-things.jpeg` | `i7-saint` |
| 2 | I9 carpet | 1:1 | finished I1b | `i9-carpet` |
| 3 | I8 relic | 16:9 | finished I7 | `i8-relic` |

**Look first at I1b.** The gallery, the saint and the carpet follow it, so repeat it until gold and red are strong enough. If a take comes out grey, add this line at the end: `The previous result was too grey and too plain. Use much more saturated crimson and much more bright gold.`

**Colour rule, changed** — Red is welcome now. The heroine wears cream and a red mantle, so the wall is dark up to one and a half times her height, and the strong red starts above that.

**Scale** — An adult is one twelfth of the picture in E3b, one ninth in I1b and one seventh in I2b. The camera moves back in front of the gate and in the hall. Both the distance and the size of the gate can be tuned in the game.

## E3b — Great gate

The door leaves are cut out of the picture later, so that they can open. The small door in the right leaf shows how large the gate is.

```text
Generate ONE square 1:1 image at the highest available resolution. Follow this specification literally and keep every item in the AVOID list out of the picture.

PURPOSE: a colossal castle gate for a 2.5D side-scrolling game, cut out as one object. A tiny player character stands in front of it and should feel dwarfed.

REFERENCE: the attached picture shows an earlier, much smaller gate of the same castle. Match its stone, slate, tarnished gold and painting style. Do not repeat its composition, its long wall or its two towers.

CAMERA: strictly frontal, looking straight at the closed gate like an architect's elevation. Perfectly symmetrical, no perspective, no tilt, no view from below. Everything is equally sharp.

BACKGROUND: completely flat, solid pure white (#FFFFFF) above and on both sides of the gate. No ground, no sky, no shadow.

SCALE: an adult would be only one twelfth of the picture height. All details are sized for that: hundreds of small stone blocks, not a few large ones.

SUBJECT: one single gate that stands completely alone. It fills nine tenths of the picture height and about two thirds of its width.
1. In the middle, a pair of enormous closed door leaves under one pointed arch, together half the picture width and two thirds of the picture height. Near-black oak, covered with rows of heavy tarnished-gold relief panels: sun rays, wheat ears and curling leaves around one huge, smooth, empty golden oval that is split by the gap between the leaves. Iron bands and rivets as big as a head.
2. At the foot of the right leaf, one small plain wooden door for a single person, one eleventh of the picture height. It is the only thing of human size.
3. Around the arch, five nested, deeply cut stone mouldings, then a massive pier with slender columns on each side.
4. Above the arch, a steep Gothic gable with gold Baroque ornament and three sharp slate spires.
5. On its far left and far right, the castle wall that once joined the gate is cut off in one perfectly flat, clean vertical cut from top to bottom, as if sliced by a giant blade. The cuts show plain solid stone.
6. The underside of everything is one straight, level line close to the bottom of the picture.

LIGHT: soft and even, with clear readable midtones and strong depth in the mouldings. Two rows of small amber lanterns, tiny compared with the gate, hang on the piers.

STYLE: original dark fairy-tale game art. Hand-painted surface colours, finely chiselled edges, a clear, menacing silhouette, cool grey-violet limestone, near-black oak, rich tarnished gold.

AVOID: people, faces, creatures, statues, skulls, crosses, an open door, a portcullis, steps, plants, a second gate, round towers, long walls, sky, text, letters, user interface, border, frame, watermark.
```

## I1b — Grand hall

```text
Generate ONE ultra-wide 21:9 landscape image at the highest available resolution. Follow this specification literally and keep every item in the AVOID list out of the picture.

PURPOSE: the back wall of the great entrance hall of a castle, painted as a backdrop for a 2.5D side-scrolling game. It is the first room inside, and it has to overwhelm the player with splendour.

REFERENCE: the attached picture is the chapel of the same castle. Match only its camera, its ink outlines and its painting style. This hall is far more precious and far more colourful: gold and crimson instead of grey stone.

CAMERA: strictly side-on at eye level, looking straight at the back wall like the set of an opera. The wall is parallel to the picture. No side walls, no tilt, no fisheye. Everything is equally sharp.

COLOURS, counted over the whole picture: about one third rich gold (#8A5A14 in the shadows, #C8922B midtones, #F3CF6B highlights), one third deep crimson (#4A0A14 shadows, #8E1624 midtones, #C4283A highlights), one third black marble and near-black walnut. Saturated, precious colours with strong contrast. Almost no grey stone.

HEIGHTS:
- The lowest tenth of the picture is an empty, level strip of polished black and dark red marble floor, perfectly straight from the left edge to the right edge. Nothing stands on it.
- An adult would be about one ninth of the picture height.
- One level balcony crosses the whole picture at 45 percent of its height, with a gilded balustrade.
- From the floor up to one and a half times the height of an adult, everything is dark and calm: black marble and walnut with thin gold lines. The strong red and gold begin above that.
- The hall continues out of the picture at the top.

LAYOUT, strictly symmetrical around the centre:
1. Centre, one fifth of the width: a tall, shallow, dark round-arched niche from the floor to well above the balcony, framed by two pairs of black marble columns with gold capitals and crowned by a gilded half-dome with sun rays. The niche is empty and plain, because a statue will be placed in front of it.
2. On both sides of the niche: a broad marble staircase with a gilded balustrade and a crimson runner sweeps up along the back wall, from beside the niche outward to the balcony.
3. Under the balcony, further out: on each side one tall double door of black walnut and gold, twice as high as an adult.
4. Above the balcony: a row of high arches with gilded frames. Between them, walls of crimson silk damask and heavy crimson velvet curtains with gold tassels, tied back. Inside the arches, dark galleries.
5. One single wrong detail: high on the right, one gilded column ends in a perfectly flat, clean cut, and its lower half is missing. Everything else is intact.

CONDITION: spotless and lit for guests tonight, yet nobody is there.

LIGHT: dramatic, warm candlelight in pools. Many small candles on gilded wall brackets make the gold glitter and leave deep shadows between them. The edges of the picture are darker.

STYLE: original dark fairy-tale game art, Gothic arches with overwhelming Baroque ornament. Hand-painted surface colours, clear strong shapes.

AVOID: people, creatures, statues, portraits, paintings, suits of armour, furniture on the floor, a reception desk, chandeliers, clocks, windows, bare grey stone walls, light beams, cobwebs, blood, skulls, crosses, text, letters, emblems, user interface, border, frame, watermark.
```

## I2b — Long gallery

```text
Generate ONE ultra-wide 21:9 landscape image at the highest available resolution. Follow this specification literally and keep every item in the AVOID list out of the picture.

PURPOSE: the back wall of a very long state gallery in a castle, painted as a repeating backdrop for a 2.5D side-scrolling game. Copies of this picture will stand side by side.

REFERENCE: the attached picture is the great hall next door. Match its gold, crimson, black marble, walnut, ornament and painting style exactly, and its splendour. Do not paint the hall again.

CAMERA: strictly side-on at eye level, looking straight at the wall like a flat stage set. No side walls, no ceiling in perspective, no tilt, no fisheye. Everything is equally sharp.

COLOURS: rich gold and deep crimson on black marble and near-black walnut, with strong contrast. No grey stone.

HEIGHTS:
- The lowest eighth of the picture is an empty, level strip of polished black and dark red marble floor, perfectly straight from the left edge to the right edge. Nothing stands on it.
- An adult would be about one seventh of the picture height.
- From the floor up to one and a half times the height of an adult, everything is dark and calm: black marble and walnut with thin gold lines.
- The windows begin at twice the height of an adult and end close to the top of the picture.

REPEATING LAYOUT: four identical bays of equal width. The picture starts and ends exactly in the middle of the same pier, so that the right edge continues into the left edge.
In each bay:
1. One tall pointed window in a broad, richly carved gold frame, with thin near-black tracery. All glass is completely flat, solid pure white (#FFFFFF), with no view, no glow and no reflections, so that it can be cut out.
2. On both sides of the window, a heavy crimson velvet curtain with gold fringe, tied back so that the glass stays completely free.
3. On the pier beside it, a dark, empty arched niche with a gilded shell at the top, one and two thirds as tall as an adult, with a low black marble plinth in it.
4. Above the niche, crimson silk damask and a gilded oval mirror frame. The mirror inside it is flat black.
5. Along the top edge, one continuous gilded cornice.

LIGHT: warm and even, with bright glints on the gold and deep shadows in the folds. No light falls in from the windows.

STYLE: original dark fairy-tale game art, Gothic structure with overwhelming Baroque ornament. Hand-painted surface colours, clear strong shapes.

AVOID: people, faces, creatures, statues, suits of armour, furniture, candles, reflections in the mirrors, light beams, hard cast shadows, differences between the bays, cobwebs, text, letters, user interface, border, frame, watermark.
```

## I3b — Rose window

It covers the old window in the chapel picture. In the game the glass shines by itself, moves slowly and throws its colours onto the floor. Those effects are added locally and need strong, pure colours to work with.

```text
Generate ONE square 1:1 image at the highest available resolution. Follow this specification literally and keep every item in the AVOID list out of the picture.

PURPOSE: a gigantic round stained-glass window for the last fight in a 2.5D side-scrolling game. It has to hit the player like a scream: beautiful, violent and threatening.

REFERENCE: the attached chapel has a round window that is too tame. Take over only its size and its place in the wall. Design a completely new window and do not paint the chapel.

CAMERA: perfectly frontal, no perspective. The window is an exact circle that fills the picture almost from edge to edge.

BACKGROUND: completely flat, solid pure white (#FFFFFF) outside the circle.

DESIGN:
- A whirlpool, not a calm flower. Twelve huge, curved, flame-shaped petals of glass spin around the centre in one direction, like a storm seen from above. They are wide at the rim and razor-thin near the centre.
- The centre is one large, unbroken round pane of blazing sulphur yellow, like a staring eye or a dying sun. A single black crack runs across it.
- Between the petals, sharp splinters of glass that seem to be pulled inward.
- The outer ring consists of many wheat ears that all bend in the direction of the spin.
- Few large shapes that read at a distance. Small panes only inside the large ones.

COLOURS: glass at full, burning saturation, lit from behind. One third electric violet (#4B00A8 to #8A1BFF), one third pure scarlet (#D8001E to #FF3B1F), one third sulphur yellow and hot orange (#FF8A00 to #FFE400). A few small panes of icy turquoise (#19E0E0) among the violet make the red look even hotter. Neighbouring petals have strongly different colours. No pastel, no pink, no grey, no brown.

LINES: thick, pure black lead and black stone tracery, very uneven in width, like brush strokes with ink. Maximum contrast between the black lines and the glowing glass.

STYLE: original dark fairy-tale game art, bold expressive painting, visible brushwork inside each pane, light that is brightest in the middle of each pane.

AVOID: people, faces, eyes with lashes, saints, animals, crosses, pentagrams, letters, a perfectly mirror-symmetrical pattern, small repeated flowers, a stone wall, light beams, glow outside the circle, text, user interface, border, frame, watermark.
```

## I7 — Saint

The raised hand is empty on purpose. What she holds is a separate picture, so it can change with the story. She is the same woman as the small wooden figure from the wayside shrine: the castle took the village's saint and built her again in marble. The user confirmed this on 2026-12-29 and wants the hand to stay empty for now. To drop the idea, attach only the hall and delete the second reference and the words in square brackets.

```text
Generate ONE vertical 2:3 image at the highest available resolution. Follow this specification literally and keep every item in the AVOID list out of the picture.

PURPOSE: a monumental statue in the middle of a castle hall in a 2.5D side-scrolling game, cut out as one object. It is the first thing the player sees inside the castle.

REFERENCES:
- First image, the hall: match its gold, black marble and painting style. Do not paint the hall.
- Second image: use only the wooden woman on the left. The statue shows the same woman, but huge, noble and in marble. Do not paint the bell.

BACKGROUND: completely flat, solid pure white (#FFFFFF). No floor, no shadow, no gradient.

CAMERA: strictly frontal at eye level, no perspective, no view from below.

SUBJECT: the marble statue of a saintly young woman on a tall pedestal, together filling the picture height. The pedestal is one quarter of the height.
- She stands upright, turned to the viewer, in a long, simple robe with deep, heavy folds [and the same plain headscarf], which falls over her shoulders like a veil.
- Her RIGHT arm, on the LEFT side of the picture, is stretched high above her head. The hand is open upward with slightly bent fingers, as if it carried something round. The hand is EMPTY, with free white space above it.
- Her left arm, on the right side of the picture, is missing from the elbow down. It ends in one perfectly flat, clean cut, as if sliced by a giant blade.
- One piece of her face is broken off, from the left eye to the temple. The remaining face is calm and sad, with closed lips and a lowered gaze.
- One deep crack runs from the raised shoulder to the hip. It and several smaller cracks are filled with bright gold.
- [Marble wheat ears lie at her feet.]
- The pedestal is octagonal black marble with gilded mouldings and one empty golden plate.

COLOURS: warm white marble with blue-violet shadows, clearly lighter than a dark red and gold hall. Bright gold only in the cracks and on the pedestal.

LIGHT: soft from the upper left, with clear forms and deep folds.

STYLE: original dark fairy-tale game art, hand-painted, finely chiselled edges, a clear, strong silhouette that can be recognised at a small size.

AVOID: any object in the raised hand, wings, halo, crown, cross, sword, scales, torch, tears of blood, naked skin, skulls, a second figure, letters on the plate, text, user interface, border, frame, watermark.
```

## I8 — Relic

Three candidates for the raised hand. Choose one after seeing them, or leave the hand empty for now.

1. **A captured sky** (recommended) — A glass globe with the violet, red and yellow sky inside it. It would explain where that sky comes from, and it would glow as the one moving light in the hall. The glass in the picture is empty, because the sky inside it is added in the game.
2. **A great lantern** — It continues the lanterns along the forest road, which light up after a fight, and the old one in the hollow.
3. **A golden wreath of wheat** — The village's lost harvest, for a quieter ending.

```text
Generate ONE 16:9 landscape image at the highest available resolution. Follow this specification literally and keep every item in the AVOID list out of the picture.

PURPOSE: a sheet of three separate objects for a 2.5D side-scrolling game. Each one could lie in the raised hand of the attached statue.

REFERENCE: match the gold, the scale and the painting style of the statue. Do not paint the statue.

BACKGROUND: completely flat, solid pure white (#FFFFFF). No floor, no shadows, no gradient. Wide empty space around every object.

CAMERA: every object strictly frontal at eye level, with no perspective tilt.

OBJECTS, side by side, equally tall, each with a rounded underside that fits an open palm:
1. A large globe of thick, clear, empty glass, held by five curved golden claws shaped like wheat ears. The inside of the glass is completely flat, even light grey.
2. A large ornate lantern of gold and black iron with a pointed roof and tall panes of clear, empty glass. It is not lit.
3. A heavy golden wreath of ripe wheat ears, standing upright, with an empty middle.

LIGHT: soft from the upper left, with bright glints on the gold.

STYLE: original dark fairy-tale game art, hand-painted, finely chiselled edges, clear strong silhouettes that can be told apart at a small size.

AVOID: hands, people, flames, glow, magic effects, sky or landscape inside the glass, crosses, crowns, jewels, extra objects, labels, numbers, text, letters, user interface, border, frame, watermark.
```

## I9 — Carpet

```text
Seamless 2D game texture: a long, precious carpet runner in a castle hall, viewed strictly straight down from above (orthographic top-down, zero perspective).

REFERENCE: match the crimson and gold of the attached hall. Do not paint the hall.

Composition: square 1:1 format at the highest available resolution. The runner lies horizontally and fills the whole picture. It repeats seamlessly from left to right: the left edge continues exactly into the right edge. The top and bottom edges of the picture are the two long edges of the carpet, each with a straight golden border one eighth of the picture height wide, with a simple pattern of wheat ears. The wide middle is deep crimson (#5A0C18 shadows, #8E1624 midtones) with a large, quiet damask pattern in a slightly darker red, repeated exactly twice from left to right.

Style: hand-painted stylized game texture for a dark fairy-tale 2.5D side-scroller. Low contrast in the middle, so characters and their shadows read clearly on it. Even diffuse light, no directional shadows, no highlights.

Avoid: fringe, folds, wrinkles, holes, stains, emblems, animals, people, floor beside the carpet, photorealistic noise, vignette, text, letters, or watermarks.
```
