# Phase 3B image requests

Reference images for Phase 3B: refine one hunter and one goblin, then compare the broad hat with a closed helmet on the same body. Each prompt below stands alone, so it can be pasted into an image model as written. Attach the listed references when the model accepts images.

Phase 3B can start without these images. Without them, the helmet and back views are guesses. The **Blocks** column lists the checks each request makes possible.

| ID | Request | Attach | Priority | Blocks |
| --- | --- | --- | --- | --- |
| B1 | Hunter turnaround, hat version | `01-hunter-Neon.png` | Required | Back view, brim shape, coat split and belt layout for the refined model |
| B2 | Four closed-helmet options | B1 result, or `01-hunter-Neon.png` | Required | A real helmet design for the hat-versus-helmet comparison |
| B3 | Melee goblin model sheet | `03-forest-Neon.png`, cropped to the cleaver goblin if possible | Required | Goblin proportions, front view and windup silhouette |
| B4 | Hunter action poses | B1 result | Optional | A guide for keeping the blade clear of the coat. The poses can be refined without it |
| B5 | Archer goblin model sheet | `03-forest-Neon.png`, cropped to the archer | Only if the archer is refined | Draw readability at a distance |
| B6 | Hunter turnaround with the chosen helmet | B1 and B2 results | After a helmet is chosen | Final helmet shape from every side |

The selection images are in the ignored local folder `scratch/art-demo/selection-01/`. Record the service and model in the [asset manifest](../../../docs/asset-manifest.md) before uploading them.

**Not needed for 3B** — A flat warm backdrop sampled from the village reference is enough for the colour comparison. Background layers, ground textures and trail sprites remain listed in the [handoff](../../../docs/handoff.md#placeholder-requests). The blacksmith portrait belongs to 3C and the castle sky to 3D.

## Return

- Save the results under `scratch/art-demo/phase3b-refs/` as `b1-hunter-turnaround.png`, `b2-helmet-options.png` and so on. Number extra takes, for example `b1-hunter-turnaround-2.png`.
- Keep the original resolution. Do not upscale.
- Note the service, model version, date, attached references and any prompt changes. That record goes into the asset manifest.
- **Reject a take** if any of the following apply:
  - the views use perspective;
  - the figures have different scales or baselines;
  - the feet, hat or weapon are cropped;
  - the costume drifts from the reference;
  - there are extra props;
  - the picture contains text.

## Shared constraints

The game camera shows the hunter about 174 pixels tall at 1080p, so the overall silhouette matters more than surface detail. Hunter proportions match the current blockout: the hunter is about 7 heads tall, the brim spans about one third of body height, and the saber blade is about half body height. Do not request text labels, because image models garble them. Columns and rows are referred to by number.

## B1 — Hunter turnaround, hat version

```text
Character model sheet for a 3D game hero, made as a modeling reference. Use the attached image for the costume, colors and proportions. Keep the same character, but do not copy its layout or poses.

Layout: 16:9 landscape at the highest available resolution, at least 2560 px wide. Four full-body views of the same character in one row, left to right: (1) exact right-side profile facing right, (2) front view, (3) back view, (4) three-quarter front view turned toward the right. True orthographic projection, no perspective or foreshortening. Every view at the same scale, boot soles on one shared horizontal baseline, top of the head level across all views. Relaxed neutral standing pose, arms held about 20 degrees away from the body, hands open and empty, so the torso, coat and arms do not overlap. Below the row, at the same scale: the saber alone in side view, lying horizontally with the tip to the right and the edge facing down; and the hat alone in side view and in top view.

Character: an adult, gender-neutral professional monster hunter, about 7 heads tall, lean and agile build. Broad-brimmed charcoal-indigo felt hat; the brim is about one third of the body height across, its sides cocked up and its front dipping slightly, with a small tarnished-brass clasp on the front of the crown. Simple, quiet face, half in shadow under the brim; no detailed features needed. Vermilion-red neckcloth wrapped high around the neck, ends hanging at the chest. Short charcoal-indigo coat with a stand collar, ending just above the knee, split at the front and back so the legs move freely, vermilion lining visible at the edges, turned-back vermilion cuffs. Layered tarnished-brass pauldron on the right shoulder only. Dark brown leather belt and a diagonal shoulder strap; a hammered-brass scroll tube with a red wax seal at the right front hip; a small leather pouch at the left hip. Fitted charcoal trousers, leather knee guards, tall dark-brown buckled riding boots. Curved single-edged hunting saber: steel blade about half the body height with a gentle curve, brass crescent knuckle guard, dark leather grip.

Style: hand-painted stylized 3D figure, forms like carved lindenwood, matte mineral-tempera brushwork, crisp dark painterly contour lines, satin-matte finish. Even, soft frontal studio light with only a faint contact shadow. Plain, flat, uniform light warm-grey background with no texture, gradient, floor line or vignette.

Avoid: text, labels, numbers, grid lines, arrows, logos, watermarks, frames, extra characters, extra weapons, a scabbard, a cape, plumes, overlapping figures, cropped feet or hat.
```

## B2 — Closed-helmet options

```text
Design exploration sheet: four closed-helmet alternatives for the same monster hunter, each replacing the broad-brimmed hat. The attached image shows the hunter's current design. Keep the collar, red neckcloth, brass right pauldron, coat and colors unchanged.

Layout: 16:9 landscape at the highest available resolution. Four columns, one helmet per column. Top row: head-and-shoulders bust in exact right-side profile facing right. Bottom row: the same bust in front view. True orthographic views, all at the same scale, with the neckcloth and collar identical in every column. No text; the helmets are identified by column number only.

All helmets are blackened charcoal-indigo steel with tarnished-brass rivets and edge trim, worn over the red neckcloth. The face is never visible, only darkness behind slits or bars. Each helmet must read as a simple, clear silhouette at a very small size.
Column 1, close helmet: rounded skull, short low comb, fully closed visor with one narrow horizontal eye slit, gorget plates over the collar.
Column 2, 17th-century lobster-tail pot helmet: rounded skull, forward peak, three-bar face guard, articulated plates down the back of the neck; the face stays in deep shadow behind the bars.
Column 3, burgonet with a closed face plate: projecting peak, short comb, hinged plate covering the lower face up to the eyes, dark eye opening under the peak.
Column 4, brimmed kettle helmet with a mask: close-fitting skull with a broad flat iron brim as wide as the felt hat's brim, and a plain face plate with a single eye slit, keeping the hat's wide silhouette.

Style: hand-painted stylized 3D, carved-wood forms, matte tempera brushwork, crisp dark contour lines, soft even studio light, plain, flat, light warm-grey background.

Avoid: text, labels, numbers, logos, watermarks, frames, plumes, horns, hair crests, glowing eyes, skull motifs, extra characters, perspective, cropped helmets.
```

## B3 — Melee goblin model sheet

```text
Character model sheet for a melee goblin enemy in a 2.5D side-scrolling action game, made as a 3D modeling and animation reference. In the attached image, the goblin raising a cleaver in the middle of the road is the design to refine. Keep its character, but make the proportions and shapes clearer.

Layout: 16:9 landscape at the highest available resolution. Four full-body views in one row, left to right: (1) right-side profile facing right at rest: hunched ready stance, cleaver held low in the right hand; (2) right-side profile facing right at full windup: cleaver raised high behind the head, body coiled back, weight on the rear foot, the blade silhouetted clearly against the background; (3) right-side profile facing right at the end of the swing: cleaver chopped down and forward to knee height, lead foot stamped forward; (4) front view at rest. True orthographic views, same scale, feet on one shared baseline. Below the row, at the same scale: the cleaver alone in side view.

Goblin: wiry but strong, about four fifths the height of an adult human when standing upright, hunched so the head sits forward of the chest. Large head, about one quarter of its standing height. Long pointed ears swept back and slightly down, heavy brow, small yellow eyes, wide mouth with a few uneven teeth. Long arms reaching the knees, big hands, short bowed legs, large flat bare feet. Olive-green skin with darker mottling. Dark brown leather harness across the chest, wrist wraps, frayed earth-brown loincloth, rope belt. Heavy notched iron cleaver, roughly rectangular, with a chipped edge, a bright worn steel strip along the cutting edge and a rag-wrapped grip; the blade is about one third of the goblin's height. No red anywhere on the goblin.

Style: hand-painted stylized 3D figure, carved-lindenwood forms, matte mineral-tempera brushwork, crisp dark painterly contour lines. Soft, even studio light with faint contact shadows. Plain, flat, uniform light warm-grey background.

Avoid: text, labels, grid lines, logos, watermarks, frames, extra creatures, armor plates, helmets, cropped weapons or feet, overlapping figures.
```

## B4 — Hunter action poses (optional)

```text
Action pose sheet for the same monster hunter shown in the attached model sheet. Keep the costume, colors and proportions exactly.

Layout: 16:9 landscape at the highest available resolution. Six full-body poses in one row, all in exact right-side profile facing right, true orthographic, same scale, boot soles on one shared baseline, plain, flat, light warm-grey background:
(1) Running at full speed with the saber carried high: hand near the chest, blade angled up and back above the coat tails.
(2) First strike windup: saber raised behind the head.
(3) First strike finished: overhead slash ended forward and down, blade pointing at the ground ahead.
(4) Second strike finished: rising backhand ended high in front, blade above the head pointing forward and up.
(5) Third strike: deep forward lunge, sword arm fully extended in a straight thrust at chest height, rear leg straight.
(6) Dodge: low, fast forward dash, torso pitched forward, knees deeply bent, coat tails streaming straight back, saber held high and behind.
In every pose, the saber and sword arm stay fully visible on the near side and never cross in front of the coat panels. The coat tails swing behind and between the legs, not through them. Feet meet the ground firmly.

Style: hand-painted stylized 3D figure, carved-lindenwood forms, matte mineral-tempera brushwork, crisp dark painterly contour lines, soft even light, faint contact shadows.

Avoid: text, labels, motion lines, speed effects, blur, extra characters, perspective, cropped feet, hat or blade.
```

## B5 — Archer goblin model sheet (only if the archer is refined)

```text
Character model sheet for a ranged goblin archer in a 2.5D side-scrolling action game, made as a 3D modeling and animation reference. In the attached image, the goblin drawing a bow on the ledge to the right is the design to refine.

Layout: 16:9 landscape at the highest available resolution. Four full-body views in one row, left to right: (1) right-side profile facing right at rest, bow lowered in the left hand; (2) right-side profile facing right at full draw: bow arm straight out, string pulled back to the cheek, bow limbs visibly bent, arrow level; (3) right-side profile facing right just after release: string straight, drawing hand flung back, no arrow; (4) front view at rest. True orthographic views, same scale, feet on one shared baseline. Below the row, at the same scale: the bow alone, unstrung and strung, and one arrow.

Goblin: thinner and more upright than a melee goblin, about three quarters the height of an adult human, with longer legs, a narrow chest and a hood of dark olive cloth pulled over the head so that the long ears poke out through slits. Olive-green skin, small yellow eyes, leather bracer on the bow arm, quiver of crude arrows strapped across the back, frayed loincloth, bare flat feet. Recurve bow of dark wood with sinew wrappings, about as tall as the goblin's torso and legs together. No red anywhere except the arrow fletching.

Style: hand-painted stylized 3D figure, carved-lindenwood forms, matte mineral-tempera brushwork, crisp dark painterly contour lines. Soft, even studio light, faint contact shadows. Plain, flat, uniform light warm-grey background.

Avoid: text, labels, grid lines, logos, watermarks, frames, extra creatures, motion lines, cropped bow or feet, overlapping figures.
```

## B6 — Hunter turnaround with the chosen helmet

Send this only after a helmet is chosen from B2. Repeat the B1 prompt with both results attached. Replace the hat sentences with the following, and fill in the column number:

```text
Instead of the felt hat, the hunter wears the closed helmet from column N of the attached helmet sheet, unchanged in shape, material and trim. Below the row, draw the helmet alone in side view and in top view instead of the hat.
```
