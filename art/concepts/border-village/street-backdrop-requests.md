# Village street backdrop requests

Four prompts for the manual Gemini web workflow. S1 to S3 are neighbouring parts of one painted backdrop, joined locally and cut into layers behind a 3D street. S4 is the street surface.

Street order, left to right: tavern, road to the fields, blacksmith, church, gate. The gate at the right end leads to the forest room, whose spawn is at its left end. The light is dusk throughout.

**Status** — All four images were made on 2026-12-23 and none needed a retake. They are in the game as [VillageStreet](../../../game/README.md#play-phase4a-village). On 2026-12-24 the joined painting was cut into parallax layers, and the forge from S2 became a separate, smaller object. That needed no new image.

## Why three parts

The planned street is about 80 units long, twice the forest room. The user's Gemini web downloads were 2688 × 1512 so far, about 2K. One 21:9 image at 2K (about 3061 × 1312) over 80 units gives 38 pixels per unit, and the 1080p view needs about 85 at the backdrop's depth. Three parts give about 105.

## Use

1. Start a new chat for each prompt. Attach the listed images, paste the prompt and download the full-size image.
2. Make S1 first. S2 needs the finished S1, and S3 needs the finished S2.
3. Save to the ignored folder `scratch/art-demo/village-street/` under the names below. Add `-2`, `-3` for extra takes. Do not crop or upscale.
4. Note the model name and date for the [asset manifest](../../../docs/asset-manifest.md).

| Prompt | Attach | Save as |
| --- | --- | --- |
| S1 tavern | [04-tavern.png](04-tavern.png) | `s1-tavern` |
| S2 field road and blacksmith | finished S1, [05-blacksmith.png](05-blacksmith.png), [01-field-road.png](01-field-road.png) | `s2-forge` |
| S3 church and gate | finished S2, [03-church.png](03-church.png), [06-forest-gate.png](06-forest-gate.png) | `s3-church-gate` |
| S4 street surface | nothing | `s4-cobbles` |

Retake a part if the street line is tilted or curved, if people appear, if a building touches a joining edge, or if the camera looks down on the roofs. Small differences in scale, height and colour between parts can be corrected locally.

## S1 — Tavern

```text
Generate ONE ultra-wide 21:9 landscape image at the highest available resolution. Follow this specification literally and keep every item in the AVOID list out of the picture.

PURPOSE: the left third of one long painted backdrop for a 2.5D side-scrolling game. The player character walks along a street in front of it. A second picture will continue it to the right.

REFERENCE: the attached tavern painting sets the tavern's design, the colours and the painting style. Repaint the tavern for the new camera and scale below. Leave out its people and its blurred foreground plants and rocks.

CAMERA: strictly side-on at eye level, looking straight at the building fronts like a flat stage set. All fronts are parallel to the picture. No view down onto roofs, no tilt, no fisheye. Everything is equally sharp, with no depth-of-field blur.

HEIGHTS:
- The lowest eighth of the picture is an empty, level strip of cobbled street, perfectly straight from the left edge to the right edge. Nothing stands on it.
- Every building, wall and prop stands along the top edge of that strip, on one straight horizontal line.
- Doorways are about one sixth of the picture height. The tavern's roof ridge is about two thirds of the way up the picture.
- Soft distant hills end about two fifths of the way up. Open sky fills everything above them.

FROM LEFT TO RIGHT:
1. Far left: a huge old copper-leaved linden tree in front of a high stone garden wall, closing off the end of the street.
2. Middle: a small roofed wooden notice board with a few blank paper sheets, then the broad two-storey half-timbered tavern with red tiled roof, two dormers, a wooden shield with three golden wheat ears, a red and ochre striped awning, an open doorway glowing with amber light, leaded windows, and a few barrels, empty benches and flower boxes against the wall. The tavern takes up almost half of the picture width.
3. Right fifth: only a low dry-stone wall with a trimmed hedge behind it, reaching about a quarter of the way up the picture, with distant hills and open sky above. This calm section runs off the right edge, where the next picture joins. No building, tree or post touches the right edge.

LIGHT: dusk, a few minutes after sunset. The sun is already below the hills, beyond the right edge. The sky glows apricot low on the right and turns through dusty rose to lavender and violet at the upper left. Soft, even light from the sky on the building fronts, with clear readable midtones. Warm amber light in the windows and lanterns.

STYLE: original dark fairy-tale game art. Hand-painted surface colours, finely chiselled edges, clear strong silhouettes, creamy lime plaster, crooked dark chestnut timbers, weathered red clay tiles, blue-green shadows, soft painted distance.

AVOID: people, animals, foreground plants or rocks, objects on the street, sunbeams, hard cast shadows, fog over the buildings, text, letters, signs with writing, user interface, border, frame, watermark, modern objects.
```

## S2 — Field road and blacksmith

```text
Generate ONE ultra-wide 21:9 landscape image at the highest available resolution. Follow this specification literally and keep every item in the AVOID list out of the picture.

PURPOSE: the middle third of one long painted backdrop for a 2.5D side-scrolling game. The player character walks along a street in front of it. It continues the first attached picture to the right, and a third picture will continue this one.

REFERENCES:
- First image, the tavern street: this new picture begins where its right edge ends. Match its camera, scale, street height, wall height, hill line, sky colours and painting style exactly. Do not paint the tavern again.
- Second image, the blacksmith: use only the design of the workshop. Leave out its people, the tavern and the blurred foreground.
- Third image, the field road: use only the wheat fields, the windmill and the mood. Leave out its people.

CAMERA: strictly side-on at eye level, looking straight at the building fronts like a flat stage set. All fronts are parallel to the picture. No view down onto roofs, no tilt, no fisheye. Everything is equally sharp, with no depth-of-field blur.

HEIGHTS:
- The lowest eighth of the picture is an empty, level strip of cobbled street, perfectly straight from the left edge to the right edge. Nothing stands on it.
- Every building, wall and prop stands along the top edge of that strip, on one straight horizontal line.
- An adult would be about one seventh of the picture height. The workshop's roof ridge is about halfway up the picture and its chimney about two thirds.
- Soft distant hills end about two fifths of the way up. Open sky fills everything above them.

FROM LEFT TO RIGHT:
1. Left fifth: only the low dry-stone wall with a trimmed hedge behind it, continuing from the first image, with distant hills and open sky above. No building, tree or post touches the left edge.
2. Left of centre: a wide opening in the wall, about a quarter of the picture width, between two short stone posts. A pale dirt country road starts at the street here and runs away from the viewer into the distance, winding between split-rail fences through golden wheat fields towards a small stone windmill and the hills. The brightest glow of the sunset is directly above this road. It is the only place where the view opens into the distance.
3. Right of centre: the open-fronted blacksmith's workshop, about a third of the picture width. Low red clay roof on heavy dark posts, broad smoke-stained stone chimney with a thin trail of smoke, glowing orange coal forge in a stone arch, an anvil on a block, hanging horseshoes and tools, a water tub, a small rack of blades, a spare wheel. Nobody is inside.
4. Right fifth: again only the low dry-stone wall with a trimmed hedge behind it, distant hills and open sky. This calm section runs off the right edge, where the next picture joins. No building, tree or post touches the right edge.

LIGHT: dusk, a few minutes after sunset. The sun is already below the hills behind the field road. The sky glows apricot and gold above the road and turns to dusty rose and lavender towards the right edge. Soft, even light from the sky on the building fronts, with clear readable midtones. Warm orange light from the forge stays inside the workshop.

STYLE: original dark fairy-tale game art. Hand-painted surface colours, finely chiselled edges, clear strong silhouettes, crooked dark chestnut timbers, weathered red clay tiles, blue-green shadows, soft painted distance.

AVOID: people, animals, foreground plants or rocks, objects on the street, sunbeams, hard cast shadows, fog over the buildings, text, letters, signs with writing, user interface, border, frame, watermark, modern objects.
```

## S3 — Church and gate

```text
Generate ONE ultra-wide 21:9 landscape image at the highest available resolution. Follow this specification literally and keep every item in the AVOID list out of the picture.

PURPOSE: the right third of one long painted backdrop for a 2.5D side-scrolling game. The player character walks along a street in front of it and leaves through the gate at its right end. It continues the first attached picture to the right.

REFERENCES:
- First image, the blacksmith street: this new picture begins where its right edge ends. Match its camera, scale, street height, wall height, hill line, sky colours and painting style exactly. Do not paint the workshop or the field road again.
- Second image, the church: use only the design of the church. Make it a smaller village chapel standing at street level, without the high terrace and the long stairway. Leave out its people, the cottage and the blurred foreground.
- Third image, the forest gate: use only the design of the gatehouse, the log palisade and the misty forest. Leave out its people, the shop and the blurred foreground.

CAMERA: strictly side-on at eye level, looking straight at the building fronts like a flat stage set. All fronts, including the gate, are parallel to the picture and face the viewer. No view down onto roofs, no tilt, no fisheye. Everything is equally sharp, with no depth-of-field blur.

HEIGHTS:
- The lowest eighth of the picture is an empty, level strip of cobbled street, perfectly straight from the left edge to the right edge. Nothing stands on it.
- Every building, wall and prop stands along the top edge of that strip, on one straight horizontal line.
- An adult would be about one seventh of the picture height. The church's roof ridge is about three fifths of the way up the picture, and the whole spire fits inside the picture with sky above its tip. The gatehouse roof is about three fifths of the way up.

FROM LEFT TO RIGHT:
1. Left fifth: only the low dry-stone wall with a trimmed hedge behind it, continuing from the first image, with distant hills and open sky above. No building, tree or post touches the left edge.
2. Left of centre: the small pale stone Gothic village church, about a third of the picture width. Steep slate roof, glowing amber rose window above a pointed open doorway, three low steps, a square bell tower with one brass bell and a slate spire, white hydrangeas against the wall, a wine-red banner with three golden wheat ears.
3. Between church and gate: a short stretch of low wall that gives way to a tall palisade of pointed logs.
4. Right of centre: the village gate. Two massive stone piers with amber lanterns carry a low half-timbered guard loft with a red tiled roof and a shield with three golden wheat ears. The wide arch is open right down to the street, with no step, door or object in front of it. An adult could walk through it easily. Through the arch a pale path leads into a dark pine forest with cold blue mist.
5. Far right: the palisade continues to the right edge, with tall dark pines rising behind it.

LIGHT: dusk, a few minutes after sunset. The sky is dusty rose and lavender at the left edge and deepens to cool blue-violet over the forest on the right. Soft, even light from the sky on the building fronts, with clear readable midtones. Warm amber light in the church windows and gate lanterns against the cold blue forest.

STYLE: original dark fairy-tale game art. Hand-painted surface colours, finely chiselled edges, clear strong silhouettes, ivory stone, slate blue roofs, dark chestnut timbers, weathered red clay tiles, blue-green shadows, soft painted distance.

AVOID: people, animals, foreground plants or rocks, objects on the street, sunbeams, hard cast shadows, fog over the buildings, text, letters, signs with writing, user interface, border, frame, watermark, modern objects.
```

## S4 — Street surface

```text
Generate ONE square 1:1 image at the highest available resolution. Follow this specification literally.

A seamless tileable game texture of an old village street, seen straight down from above with zero perspective. The left edge matches the right edge and the top edge matches the bottom edge.

Worn, rounded cobblestones of slightly different sizes, about 14 stones across the picture, laid in loose uneven rows. Warm grey stone with a faint lavender tint, narrow joints of packed brown earth, small touches of dark moss in a few joints. Even size and brightness everywhere, with no stone, stain or pattern that stands out when the tile repeats.

Hand-painted fantasy game art with soft visible brushwork and low to medium contrast, so that a character stays easy to read on top of it. Flat, even, neutral light. Matte, dry stone.

AVOID: directional light, cast shadows, wet reflections, puddles, leaves, grass tufts, wheel ruts, drains, circular paving patterns, black outlines, photographic noise, darker corners, border, text, watermark.
```
