# Forest to castle: image requests

Sixteen prompts for the manual Gemini web workflow, for seven new rooms between the forest road and a castle chapel. The user chose the direction on 2026-12-29. Room 1 needs no image and [is built](../../../game/README.md#play-phase4b-fallentrees).

**Status** — The user generated all sixteen on 2026-12-29 with Gemini Neon on the web. They are in the ignored `scratch/art-demo/castle/` under the names below. After the review, E3, I1 and I2 are replaced by the [second round](backdrop-requests-2.md), which also adds a rose window, a statue with its relic and a carpet. The colours of E2 are changed locally by [build_castle_sky.py](../../../tools/pipeline/build_castle_sky.py), those of I3 by [grade_castle_art.py](../../../tools/pipeline/grade_castle_art.py). [build_castle_rooms.py](../../../tools/pipeline/build_castle_rooms.py) cuts the pictures for Unity. All seven rooms are built. The pictures of the enemies and rewards (M2, M3, R1 and I8) are not used yet.

## Decisions

- **The castle was cut out of another place.** Bridges, walls and columns end in flat cuts. The sky near the castle and outside its windows is the violet, red and yellow one. The forest keeps its moonlight, and the first glow of that sky shows behind the small castle at the shrine.
- **What the village has lost is in the castle.** Lost things are rewards for boss fights and for reaching a stage of the exploration. They are not decoration, so nothing else from the village lies around in the castle.
- **The castle expects guests.** Everything is clean and laid out for tonight, and nobody is there.
- **Enemies inside** are living armour and a stone gargoyle with the classic look of a demon.
- **After the rooms** come the boss, the double jump and saving.

The first two rewards, confirmed by the user on 2026-12-29: the figure from the wayside shrine at the end of the gallery, and the village church bell after the chapel boss. The bell in the village painting will be removed locally until the player brings it back.

## Rooms and what each one needs

One 21:9 image covers about 28 units at the depth of the village street front, or one and a half screens. The rooms are sized to that. The enemies are a first proposal.

| Room | Screens | New images | Enemies |
| --- | ---: | --- | --- |
| 1 · Fallen trees (built) | 2.5 | None. Built from the forest's existing textures and layers. | One goblin at the end |
| 2 · Wayside shrine ([built](../../../game/README.md#play-phase4c-castle)) | 1.5 | E6. R1 waits for the figure. E1 and E2 appear in the distance. | None |
| 3 · Overlook and broken viaduct ([built](../../../game/README.md#play-phase4c-castle)) | 2 | E1, E2, E4, E5 and the balustrade of I6 | None |
| 4 · Great gate ([built](../../../game/README.md#play-phase4c-castle)) | 2.5 | E3b, with E1 and E2 behind it, E4, E5 and the balustrade of I6 | None |
| 5 · Entrance hall ([built](../../../game/README.md#play-phase4c-castle)) | 2 | I1b, I7, I9, I4 and the chandelier of I5. I8, M2 and M3 are not used yet. | One gargoyle on the balcony, not made yet |
| 6 · Long gallery ([built](../../../game/README.md#play-phase4c-castle)) | 3 | I2b side by side, I9, E1 and E2 outside, the chandelier of I5. M1 stands in the niches as a picture. | One armour, then armour and gargoyle, not made yet |
| 7 · Chapel ([built](../../../game/README.md#play-phase4c-castle)) | 1.5 | I3, I3b, I4 and the candelabrum of I5 | Armour and gargoyle until the boss exists, not made yet |

## Use

1. Start a new chat for each prompt. Attach the listed images, paste the prompt and download the full-size image.
2. Save to the ignored folder `scratch/art-demo/castle/` under the names below. Add `-2`, `-3` for extra takes. Do not crop, upscale or remove the background.
3. Note the model name and date for the [asset manifest](../../../docs/asset-manifest.md).

Work through the rounds in order, because later prompts need earlier pictures. Prompts within a round are independent.

| Round | Prompt | Shape | Attach | Save as |
| ---: | --- | --- | --- | --- |
| 1 | E1 distant castle | 16:9 | `scratch/art-demo/agy-neon-01/04-castle-Neon.png` | `e1-castle` |
| 1 | E2 castle sky | 21:9 | `scratch/art-demo/selection-01/04-castle-Astra-v2.png` | `e2-sky` |
| 1 | E4 castle stone | 1:1 | nothing | `e4-stone` |
| 1 | E5 flagstones | 1:1 | nothing | `e5-flagstones` |
| 1 | E6 wayside shrine | 1:1 | nothing | `e6-shrine` |
| 1 | I4 marble floor | 1:1 | nothing | `i4-marble` |
| 2 | E3 gatehouse | 21:9 | finished E1 | `e3-gatehouse` |
| 2 | R1 lost things | 16:9 | finished E6, `scratch/art-demo/village-street/s3-church-gate.jpeg` | `r1-lost-things` |
| 3 | I1 entrance hall | 21:9 | finished E3 | `i1-hall` |
| 4 | I2 long gallery | 21:9 | finished I1 | `i2-gallery` |
| 4 | I3 chapel | 21:9 | finished I1, `scratch/art-demo/village-street/s3-church-gate.jpeg` | `i3-chapel` |
| 4 | I5 furnishings | 16:9 | finished I1 | `i5-furnishings` |
| 4 | I6 ledges | 16:9 | finished I1 | `i6-ledges` |
| 4 | M1 living armour | 16:9 | finished I1 | `m1-armour` |
| 4 | M2 gargoyle | 16:9 | finished I1 | `m2-gargoyle` |
| 5 | M3 gargoyle poses | 16:9 | finished M2 | `m3-gargoyle-poses` |

**Retake** a backdrop if the floor line is tilted or curved, if people appear, if the camera looks down, or if the area behind the player is bright or busy. Retake a cutout if its background is not flat white or if objects touch each other. Retake a model sheet if the views show different designs or heights. Small differences in colour and scale can be corrected locally.

**Colour rule** — For the first round. The second round allows more red. The heroine wears cream and a red mantle. No large cream or red areas at her height, so she stays the clearest thing on screen. The walls behind her are rather dark, so both castle enemies are lighter than the walls.

## E1 — Distant castle

```text
Generate ONE 16:9 landscape image at the highest available resolution. Follow this specification literally and keep every item in the AVOID list out of the picture.

PURPOSE: a distant castle, cut out as one layer of a 2.5D side-scrolling game. It will stand far behind a misty pine valley.

REFERENCE: use only the castle, its crag and its broken stone viaduct from the attached picture. Leave out the hunter, the trees, the path, the mist and the sky.

BACKGROUND: completely flat, solid pure white (#FFFFFF) everywhere around the castle, also between the towers and under the bridge arches. No gradient, no mist, no shadow on it.

CAMERA: seen from far away, straight on, level, with no perspective tilt.

SUBJECT: one compact, monumental Gothic castle on a steep rock crag, filling the right two thirds of the picture. Steep pointed slate roofs, clustered belfries, one dominant central keep, tall lancet windows, one ribbed dome and sparse tarnished-gold Baroque ornament. A long arched stone viaduct reaches out to the left from the castle and stops abruptly in mid-air with a clean, flat cut. Its last two piers hang down and are cut off flat, with nothing under them. The whole castle is visible with free space above the highest spire. The foot of the crag ends in a simple, roughly horizontal line near the bottom of the picture.

LIGHT: overcast moonlight, soft and even. Cool slate-blue and grey-violet stone with readable midtones, never black. About ten small windows glow faint amber.

STYLE: original dark fairy-tale game art. Hand-painted surface colours, visible soft brushwork, a clear strong silhouette, blue-green shadows, simplified detail that still reads when small.

AVOID: sky, clouds, mist, trees, ground, people, creatures, flags, glow around the castle, text, letters, user interface, border, frame, watermark.
```

## E2 — Castle sky

```text
Generate ONE ultra-wide 21:9 landscape image at the highest available resolution. Follow this specification literally and keep every item in the AVOID list out of the picture.

PURPOSE: the sky behind a castle in a 2.5D side-scrolling game. Characters fight in front of its lower part.

REFERENCE: use only the sky colours and the flowing cloud shapes of the attached picture. Leave out everything else in it.

COMPOSITION: only sky and mist.
- Upper two thirds: a huge field of slow, rolling storm clouds in the false colours of a thermal camera. Deep violet, scarlet and sulphur yellow flow into each other like marbled pigment. Violet covers about half, scarlet about a third, and yellow only the lit edges of the clouds. The colours recur on both sides of the picture.
- Lower third: the clouds sink smoothly into calm, cool lavender-grey mist with almost no detail and no warm colour.
- Brightness and colour at the left edge are similar to those at the right edge.

STYLE: original dark fairy-tale game art, hand-painted, large soft shapes, visible brushwork, matte colours.

AVOID: castle, buildings, mountains, trees, ground, sun, moon, stars, lightning, flames, birds, people, thin noisy lines, text, letters, user interface, border, frame, watermark.
```

## E3 — Gatehouse

```text
Generate ONE ultra-wide 21:9 landscape image at the highest available resolution. Follow this specification literally and keep every item in the AVOID list out of the picture.

PURPOSE: a painted backdrop for a 2.5D side-scrolling game. The player character walks along a paved yard in front of the castle wall and leaves through its gate.

REFERENCE: the attached picture shows the same castle from far away. Match its stone, roofs, ornament, colours and painting style. This picture shows its outer gate close up.

CAMERA: strictly side-on at eye level, looking straight at the wall like a flat stage set. All fronts are parallel to the picture. No view down onto roofs, no tilt, no fisheye. Everything is equally sharp.

BACKGROUND: the sky above and beside the walls is completely flat, solid pure white (#FFFFFF), so that it can be cut out.

HEIGHTS:
- The lowest eighth of the picture is an empty, level strip of worn stone paving, perfectly straight from the left edge to the right edge. Nothing stands on it.
- Every wall stands along the top edge of that strip, on one straight horizontal line.
- An adult would be about one seventh of the picture height.

FROM LEFT TO RIGHT:
1. Left fifth: a curtain wall about half the picture height that ends on its left in one perfectly flat vertical cut from top to bottom, as if sliced by a giant blade. The cut shows solid stone and the edge of one small, dark, empty room. To the left of the cut there is only white background above a low broken rock.
2. Middle: the long, calm curtain wall with battlements, shallow buttresses and two narrow arrow slits. It is plain and rather dark up to twice the height of an adult.
3. Right of centre: the gatehouse, about a third of the picture width, with two octagonal towers and steep slate roofs that stay inside the picture. Between them is a pointed arch gate, twice as high as an adult, with a raised iron portcullis and a dark passage. Above the arch is a large tarnished-gold Baroque relief around an empty oval shield.
4. Right edge: the curtain wall continues and runs off the picture.

LIGHT: overcast moonlight, soft and even, with clear readable midtones. One iron lantern with a small amber flame hangs on each side of the gate, and its glow stays close to it.

STYLE: original dark fairy-tale game art. Hand-painted surface colours, finely chiselled edges, clear strong silhouettes, cool grey-violet limestone, dark slate, tarnished gold, blue-green shadows.

AVOID: people, creatures, statues of people, plants in front of the wall, objects on the paving, banners, sunbeams, hard cast shadows, mist over the walls, text, letters, user interface, border, frame, watermark.
```

## E4 — Castle stone

```text
Seamless tileable 2D game texture swatch: hand-painted old castle wall of large limestone blocks, viewed strictly straight on (orthographic flat front view, zero perspective).

Composition: square 1:1 format at the highest available resolution, completely seamless on all four edges (left matches right, top matches bottom). Long, flat ashlar blocks in straight horizontal courses of slightly different heights, about eight courses from top to bottom, with thin tight joints. No single block stands out. Cool grey-violet limestone (#3F4350 in the joints and shadows, #626775 midtones, #858A95 worn edges) with chipped corners, faint tool marks and a few pale mineral streaks.

Style: hand-painted stylized gouache and matte mineral-tempera game texture for a dark fairy-tale 2.5D side-scroller. Low-to-medium contrast so characters read clearly in front of it. Even diffuse light with no directional shadows and no highlights.

Avoid: small bricks, round cobbles, thick black joints, moss, plants, cracks across several blocks, carvings, windows, wet reflections, photorealistic noise, vignette, borders, text, or watermarks.
```

## E5 — Flagstones

```text
Seamless tileable 2D game texture swatch: hand-painted worn castle flagstones, viewed strictly straight down from above (orthographic top-down, zero perspective).

Composition: square 1:1 format at the highest available resolution, completely seamless on all four edges (left matches right, top matches bottom). Large rectangular stone slabs of different lengths in straight horizontal rows, about five rows from top to bottom, tightly fitted, with softly rounded, worn edges. No single slab stands out. Cool grey limestone with a slight violet tint (#4A4D57 in the joints, #6A6E79 midtones, #868A92 worn centres), a little dark dirt in the joints and faint scratches.

Style: hand-painted stylized gouache and matte mineral-tempera game texture for a dark fairy-tale 2.5D side-scroller. Low contrast so characters and their shadows read clearly on it. Even diffuse light with no directional shadows and no highlights.

Avoid: round cobbles, checkerboard, moss, leaves, puddles, wide black gaps, footprints, ornaments, photorealistic noise, vignette, borders, text, or watermarks.
```

## E6 — Wayside shrine

```text
Generate ONE square 1:1 image at the highest available resolution. Follow this specification literally and keep every item in the AVOID list out of the picture.

PURPOSE: a single object, cut out and placed beside a moonlit forest road in a 2.5D side-scrolling game. The player rests here.

BACKGROUND: completely flat, solid pure white (#FFFFFF). No ground, no shadow, no gradient.

CAMERA: strictly side-on at eye level, looking straight at the front, with no perspective tilt.

SUBJECT: a small old village shrine, taller than wide, filling most of the picture height. A mossy base of rough fieldstone carries a thick stone pillar with a deep arched niche, protected by a small steep roof of dark wooden shingles. The niche is empty: a clean pale patch shows where a figure stood for many years. On the sill are three unlit candle stubs and a small dried bundle of wheat tied with faded string. From the left end of the roof beam hangs one plain, pale ceramic pitcher on a rope, upside down. The underside of the base is a simple horizontal line.

LIGHT: soft, even moonlight with clear readable midtones. No flames and no glow.

STYLE: original dark fairy-tale game art. Hand-painted surface colours, finely chiselled edges, a clear strong silhouette, slate-grey stone, dark weathered timber, muted damp moss, blue-green shadows.

AVOID: people, statues, crosses, skulls, trees, grass, path, text, letters, carved writing, user interface, border, frame, watermark.
```

## I1 — Entrance hall

```text
Generate ONE ultra-wide 21:9 landscape image at the highest available resolution. Follow this specification literally and keep every item in the AVOID list out of the picture.

PURPOSE: the back wall of the first room inside a castle, painted as a backdrop for a 2.5D side-scrolling game. The player character walks and fights in front of it.

REFERENCE: the attached picture shows the outer gate of the same castle. Match its stone, tarnished gold, scale and painting style. This picture is inside.

CAMERA: strictly side-on at eye level, looking straight at the back wall like a flat stage set. The wall is parallel to the picture. No side walls, no ceiling in perspective, no floor receding into the distance, no tilt, no fisheye. Everything is equally sharp.

HEIGHTS:
- The lowest eighth of the picture is an empty, level strip of dark polished stone floor, perfectly straight from the left edge to the right edge. Nothing stands on it.
- The wall stands along the top edge of that strip, on one straight horizontal line.
- An adult would be about one seventh of the picture height.
- One straight horizontal balcony with a stone balustrade crosses the whole wall just below half the picture height. It is level and unbroken.
- The wall continues out of the picture at the top.

FROM LEFT TO RIGHT:
1. Left fifth: plain dark stone wall with one wall candle. One round engaged column comes down from the balcony and ends in a perfectly flat, clean cut a little above the height of an adult, with only plain wall below it.
2. Middle: under the balcony, a wide round arch with a grand staircase inside it that rises straight away from the viewer into darkness. Beside the arch stand two pairs of dark marble columns with tarnished-gold Baroque capitals. Above the balcony is a huge empty picture frame of tarnished gold, with only bare dark wall inside it.
3. Right third: plain dark walnut panelling under the balcony with one closed double door, twice as high as an adult. Above the balcony are two tall, blind lancet arches.

CONDITION: grand but wrong, not ruined. Every surface is clean and freshly kept, as if guests were expected tonight, yet nobody is there.

LIGHT: soft and even, with clear readable midtones. Four small wall candles give warm amber light that stays close to them. The wall behind an adult's height is calm and rather dark.

STYLE: original dark fairy-tale game art, Gothic structure with Baroque ornament. Hand-painted surface colours, finely chiselled edges, clear strong shapes, cool grey-violet stone, near-black walnut, tarnished gold, small amounts of dusty aubergine cloth, blue-green shadows.

AVOID: people, creatures, statues, portraits, suits of armour, furniture on the floor, carpets, red cloth, chandeliers, windows with a view, light beams, hard cast shadows, cobwebs, blood, skulls, text, letters, user interface, border, frame, watermark.
```

## I2 — Long gallery

```text
Generate ONE ultra-wide 21:9 landscape image at the highest available resolution. Follow this specification literally and keep every item in the AVOID list out of the picture.

PURPOSE: the back wall of a very long castle gallery, painted as a repeating backdrop for a 2.5D side-scrolling game. Copies of this picture will stand side by side.

REFERENCE: the attached picture is the hall next door. Match its camera, scale, floor height, stone, wood, gold and painting style exactly. Do not paint the hall again.

CAMERA: strictly side-on at eye level, looking straight at the wall like a flat stage set. No side walls, no ceiling in perspective, no floor receding into the distance, no tilt, no fisheye. Everything is equally sharp.

HEIGHTS:
- The lowest eighth of the picture is an empty, level strip of dark polished stone floor, perfectly straight from the left edge to the right edge. Nothing stands on it.
- An adult would be about one seventh of the picture height.
- The windows begin at twice the height of an adult and end close to the top of the picture.

REPEATING LAYOUT: four identical bays of equal width. The picture starts and ends exactly in the middle of the same plain wall pier, so that the right edge continues into the left edge.
In each bay:
1. One tall pointed window with thin dark stone tracery. All glass is completely flat, solid pure white (#FFFFFF), with no view, no glow and no reflections, so that it can be cut out.
2. Below the window, plain dark walnut panelling.
3. On the pier beside it, a shallow, empty arched niche, one and two thirds as tall as an adult, with a low stone plinth in it.
4. Above the niche, a small oval frame of tarnished gold whose canvas is painted over in flat dark grey.

LIGHT: soft and even, with clear readable midtones. No light falls in from the windows. The wall behind an adult's height is calm and rather dark.

STYLE: original dark fairy-tale game art, Gothic structure with Baroque ornament. Hand-painted surface colours, finely chiselled edges, cool grey-violet stone, near-black walnut, tarnished gold, blue-green shadows.

AVOID: people, faces, creatures, statues, suits of armour, furniture, carpets, curtains, candles, light beams, hard cast shadows, differences between the bays, cobwebs, text, letters, user interface, border, frame, watermark.
```

## I3 — Chapel

```text
Generate ONE ultra-wide 21:9 landscape image at the highest available resolution. Follow this specification literally and keep every item in the AVOID list out of the picture.

PURPOSE: the back wall of a castle chapel, painted as a backdrop for the last fight of a 2.5D side-scrolling game.

REFERENCES:
- First image, the castle hall: match its camera, scale, floor height, stone, gold and painting style exactly.
- Second image, the village church: use only the pattern of its round rose window. The castle chapel has the same window, many times larger.

CAMERA: strictly side-on at eye level, looking straight at the wall like a flat stage set. No side walls, no ceiling in perspective, no floor receding into the distance, no tilt, no fisheye. Everything is equally sharp.

HEIGHTS:
- The lowest eighth of the picture is an empty, level strip of dark polished stone floor, perfectly straight from the left edge to the right edge. Nothing stands on it.
- An adult would be about one seventh of the picture height.
- Up to twice the height of an adult, the whole wall is calm, dark and simple.

LAYOUT, almost symmetrical:
1. Centre: the enormous rose window, more than half the picture height across, with the petal pattern of the village church. Its glass is deep violet and ember orange, softly lit from behind. Directly below it is a plain, empty stone altar step against the wall.
2. Left and right of the window: tall blind Gothic arches with dark organ pipes in them. The pipes are arranged like ears of wheat.
3. Upper left: a heavy wooden bell frame with loose ropes. The space under its beam is empty and wide enough for a church bell.
4. Both outer edges: one massive plain stone pier each.

LIGHT: soft and even, with clear readable midtones. The rose window glows, but its light does not form beams. Two rows of small unlit candles stand on a high ledge.

STYLE: original dark fairy-tale game art, Gothic structure with Baroque ornament. Hand-painted surface colours, finely chiselled edges, clear strong shapes, cool grey-violet stone, tarnished gold, blue-green shadows.

AVOID: people, creatures, statues, crosses, skulls, blood, pentagrams, pews, furniture on the floor, red cloth, light beams, hard cast shadows, text, letters, user interface, border, frame, watermark.
```

## I4 — Marble floor

```text
Seamless tileable 2D game texture swatch: hand-painted old polished marble floor of a castle, viewed strictly straight down from above (orthographic top-down, zero perspective).

Composition: square 1:1 format at the highest available resolution, completely seamless on all four edges (left matches right, top matches bottom). A regular grid of large square slabs, exactly four by four, alternating between charcoal marble (#2E3038) and smoke-grey marble (#4C4F5A). Faint pale veins, slightly worn corners and thin tight joints. No single slab stands out.

Style: hand-painted stylized gouache and matte mineral-tempera game texture for a dark fairy-tale 2.5D side-scroller. Low contrast between the two colours so characters and their shadows read clearly on it. Even diffuse light with no reflections, no directional shadows and no highlights.

Avoid: pure black or white slabs, diagonal pattern, ornaments, bright gold, large cracks, dirt patches, carpets, mirror reflections, photorealistic noise, vignette, borders, text, or watermarks.
```

## I5 — Furnishings

```text
Generate ONE 16:9 landscape image at the highest available resolution. Follow this specification literally and keep every item in the AVOID list out of the picture.

PURPOSE: a sheet of six separate objects that will be cut out and placed in the rooms of a castle in a 2.5D side-scrolling game.

REFERENCE: match the materials, colours and painting style of the attached castle hall.

BACKGROUND: completely flat, solid pure white (#FFFFFF). No floor, no shadows, no gradient. Wide empty space around every object. No object touches another object or the edge of the picture.

CAMERA: every object strictly side-on and straight, with no perspective tilt.

OBJECTS, in two rows of three:
1. A wide chandelier of dark iron and tarnished gold with twelve unlit candles, hanging from a short straight chain.
2. A tall standing candelabrum of dark iron with five unlit candles.
3. A small wall bracket with one unlit candle.
4. A long, narrow dark walnut side table with carved legs. It is laid for guests with three empty pewter plates and three pewter goblets in a neat row.
5. One high-backed dark walnut chair with a dusty aubergine cushion, seen from the side and facing right.
6. A long, narrow wall banner of dusty aubergine cloth with a tarnished-gold fringe and an empty oval in the middle.

LIGHT: soft and even, with clear readable midtones. No flames and no glow.

STYLE: original dark fairy-tale game art. Hand-painted surface colours, finely chiselled edges, clear strong silhouettes, blue-green shadows.

AVOID: people, creatures, faces, skulls, weapons, red cloth, flames, extra objects, labels, numbers, text, letters, user interface, border, frame, watermark.
```

## I6 — Ledges

```text
Generate ONE 16:9 landscape image at the highest available resolution. Follow this specification literally and keep every item in the AVOID list out of the picture.

PURPOSE: a sheet of four horizontal bands for a 2.5D side-scrolling game. Each band will be cut out and used as the front edge of a platform that the player can stand on.

REFERENCE: match the stone, wood, gold and painting style of the attached castle hall.

BACKGROUND: completely flat, solid pure white (#FFFFFF) between the bands. No shadows and no gradient.

CAMERA: strictly straight on, with zero perspective. No top surface of any band is visible.

BANDS, from top to bottom. Each one runs perfectly level and unbroken from the left edge to the right edge of the picture, has a perfectly straight top edge, and has an even, regular pattern so that it can repeat:
1. Outdoor ledge: weathered grey-violet limestone slabs with a simple drip edge and small chips along the bottom.
2. Indoor ledge: a dark marble slab above a tarnished-gold Baroque cornice with small acanthus leaves.
3. Wooden ledge: one heavy near-black oak beam with flat iron straps at regular distances.
4. Stone balustrade: a row of identical short balusters between a plain bottom rail and a plain top rail, with white background visible between the balusters.

LIGHT: soft and even, slightly lighter along each top edge, with clear readable midtones.

STYLE: original dark fairy-tale game art. Hand-painted surface colours, finely chiselled edges, blue-green shadows.

AVOID: people, creatures, faces, skulls, plants, candles, broken gaps, corners, ends, labels, numbers, text, letters, user interface, border, frame, watermark.
```

## M1 — Living armour

Rigid plates can turn as separate parts. That makes this enemy easier to model and animate than one with skin or cloth. It stands in a gallery niche until the player comes close.

```text
Generate ONE 16:9 landscape image at the highest available resolution. Follow this specification literally and keep every item in the AVOID list out of the picture.

PURPOSE: a model sheet for building one enemy in 3D for a 2.5D side-scrolling game.

REFERENCE: match the metal, gold and painting style of the attached castle hall.

BACKGROUND: one plain, flat, light warm grey. No floor and no shadows.

SUBJECT: one empty suit of castle armour that moves by itself. Tall and narrow, about one and a quarter times as tall as an adult. A closed helmet with a high, pointed comb and one horizontal eye slit, large plain rounded shoulder plates, a narrow waist, long plate gloves and pointed iron shoes. Clear dark gaps at the neck, elbows, waist and knees show that nobody is inside. Cool pale steel, darker only in the recesses, with thin tarnished-gold edges. Smooth, simple plates without engraving. No cloth, no straps hanging down.

LAYOUT: three full-body orthographic views of exactly the same height, in a relaxed standing pose with the arms slightly away from the body and empty hands. From left to right: front view, side view facing right, back view. At the far right, its weapon alone: a plain long-handled halberd, vertical, in side view, as long as the armour is tall.

LIGHT: soft and even, with clear readable midtones.

STYLE: original dark fairy-tale game art, hand-painted matte surface colours, clean edges, a clear strong silhouette.

AVOID: a face, eyes, glowing effects, smoke, blood, skulls, cape, feathers, red colour, perspective, action pose, extra characters, labels, numbers, text, letters, border, frame, watermark.
```

## M2 — Gargoyle

The body and the wing are drawn apart, so that each can be modelled cleanly and the wings can fold on their own joints.

```text
Generate ONE 16:9 landscape image at the highest available resolution. Follow this specification literally and keep every item in the AVOID list out of the picture.

PURPOSE: a model sheet for building one enemy in 3D for a 2.5D side-scrolling game.

REFERENCE: use only the painting style and the stone of the attached castle hall. Leave out the room.

BACKGROUND: one plain, flat, light warm grey. No floor and no shadows.

SUBJECT: a castle gargoyle, a stone statue in the classic shape of a demon that can come to life. Lean, muscular body as tall as an adult. Two long horns curving backwards, pointed ears, heavy brow, short snout with two lower fangs, digitigrade legs with three-toed claws, large clawed hands and a long thin tail with an arrow-shaped tip. Pale ash-grey weathered stone, darker in the recesses, with broad simple chiselled planes, a few chips and only two or three large cracks. A plain stone loincloth carved in one piece with the hips.

LAYOUT: three full-body orthographic views of exactly the same creature at exactly the same height, standing upright with the arms slightly away from the body, the fingers apart and the tail hanging clear of the legs. From left to right: front view, side view facing right, back view. In these three views the wings are missing, with only two short round stumps on the shoulder blades. At the far right, one single wing alone, fully spread and flat: a bat wing of the same stone with one strong arm, one thumb claw and four long finger ribs, about one and a quarter times as long as the body is tall.

LIGHT: soft and even, with clear readable midtones.

STYLE: original dark fairy-tale game art, hand-painted matte surface colours, clean chiselled edges, a clear strong silhouette.

AVOID: wings attached to the body, glowing eyes, glowing cracks, fire, smoke, blood, fur, metal, jewellery, weapons, moss, a pedestal, red colour, perspective, action pose, extra characters, labels, numbers, text, letters, border, frame, watermark.
```

## M3 — Gargoyle poses

A guide for posing the finished model, not for its shape.

```text
Generate ONE 16:9 landscape image at the highest available resolution. Follow this specification literally and keep every item in the AVOID list out of the picture.

PURPOSE: a pose sheet for animating one enemy in a 2.5D side-scrolling game.

REFERENCE: the attached model sheet. Draw exactly this creature, with the same head, horns, body, tail and pale ash-grey stone. Both wings are now attached to its shoulder blades.

BACKGROUND: one plain, flat, light warm grey. No floor and no shadows.

LAYOUT: the same creature four times in one row, all in strict side view facing right, at the same scale, with wide empty space between the figures:
1. Asleep: crouching on a small plain stone block like a statue, hands on the edge of the block, wings folded tightly against the back, head lowered.
2. Waking: still crouching on the block, head raised, one hand lifted, wings half open.
3. Hovering: upright in the air, wings raised high and fully open, legs hanging, claws ready.
4. Diving: body stretched diagonally down to the right, both clawed hands forward, wings swept back, tail straight behind.

LIGHT: soft and even, with clear readable midtones.

STYLE: original dark fairy-tale game art, hand-painted matte surface colours, clean chiselled edges, clear strong silhouettes that can be told apart at a small size.

AVOID: changes to the design, glowing eyes, glowing cracks, fire, smoke, motion lines, blood, weapons, red colour, perspective, extra characters, labels, numbers, text, letters, border, frame, watermark.
```

## R1 — Lost things

Rewards from the castle. The figure fits the empty niche of E6. The bell belongs to the village church.

```text
Generate ONE 16:9 landscape image at the highest available resolution. Follow this specification literally and keep every item in the AVOID list out of the picture.

PURPOSE: a sheet of two separate objects that will be cut out and used as rewards in a 2.5D side-scrolling game.

REFERENCES:
- First image, the wayside shrine: the figure belongs in its empty arched niche. Match its materials and painting style. Do not paint the shrine.
- Second image, the village street: the bell is the one in the church tower. Do not paint the church or the street.

BACKGROUND: completely flat, solid pure white (#FFFFFF). No floor, no shadows, no gradient. Wide empty space around both objects.

CAMERA: both objects strictly straight on at eye level, with no perspective tilt.

OBJECTS, side by side, each about three quarters of the picture height:
1. Left: a small old wooden figure of a village woman in a long plain dress and headscarf, holding a sheaf of wheat in both arms. Carved from one piece of pale linden wood. Many hands have touched it, so the face is worn completely smooth. Traces of faded ochre paint remain in the folds. A simple low round base.
2. Right: a plain bronze church bell with a dark wooden yoke and a short frayed rope. Warm worn bronze, two simple raised rings and one small wheat-ear ornament, a polished patch where the clapper strikes.

LIGHT: soft and even, with clear readable midtones. No glow.

STYLE: original dark fairy-tale game art. Hand-painted surface colours, finely chiselled edges, clear strong silhouettes, blue-green shadows.

AVOID: people, a detailed face, halo, crosses, wings, skulls, extra objects, sparkles, magic effects, labels, numbers, text, letters, carved writing, user interface, border, frame, watermark.
```
