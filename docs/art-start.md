# Art demo 01 — The village, the forest and the castle

Use this file as the starting prompt for one independent art pass. Create **four original still images** that could belong to the same side-scrolling action game. Show the work before proposing story changes. The decision for this round is which visual direction we want to play in.

## Before you start

Read [AGENTS.md](../AGENTS.md), the [project overview](../README.md), the [handoff](handoff.md) and the current [world outline](worldview.md). Follow the repository checks. Work independently of other agents' drafts until the comparison.

- Use the assigned direction if given. Otherwise choose one distinctive treatment. Possibilities include painted wood and stone miniatures, ink contours with flat pools of light, or layered tempera landscapes with sculpted characters. Choose one per set. Keep the shot layouts below comparable.
- Use an available image tool within the operator's authorization. This brief grants no permission to spend credits or upload private files. Use original subjects and text descriptions. If image generation is unavailable, deliver four executable image prompts and identify the limitation.
- Write only to a fresh `scratch/art-demo/<agent>-<take>/` folder at the repository root, for example `codex-01` or `agy-01`. This folder is local and ignored by Git. If the tool returns attachments only, provide them with the same shot names. Leave Unity, shared documents, Git staging and other agents' files untouched.

## What the images should tell us

A monster hunter arrives by invitation at a border village. People still work, eat and worship here, but they have stopped entering the woods. A castle has suddenly appeared among the trees. The letter claims that a human summoned it. Killing the strongest creature inside will not make it disappear.

Let the player sense the change before anyone explains it. Choose one ordinary object that belongs to local life and give it a second, unsettling use in the forest. For example, a bell hanging above the smith's door might reappear tied low between two trees. Leave its meaning open.

The hunter's identity, the sender, the summoner, the cost of the ritual and the role of magic are open questions. Make provisional costume and equipment choices for this pass. Avoid naming characters, assigning guilt or inventing a solution to the mystery.

## Four images

Generate the hunter first. Carry the same silhouette, weapon, costume, scale and accent color through all three scenes. Repeat a small set of shapes or materials across the locations. If permitted, reuse your own first image as a visual reference.

**01-hunter.png — Character study.** On a plain ground, show a full-body right-facing profile, a matching three-quarter view and a small side-view attack pose. Give the hunter one melee weapon, a practical way to carry the letter and one recognizable silhouette feature. Show how the weapon clears the coat during a swing and how the legs can move during a dodge. Keep the design feasible to model and rig in Blender.

**02-village.png — The last occupied street.** Place the hunter near the left third. A working blacksmith stands near the center. Across the street, light spills from a tavern. A church roof breaks the skyline. At the right edge, a passable gate opens onto a road that nobody is taking. Use warm light and signs of ordinary work to make returning here feel inviting. Show the recurring object clearly.

**03-forest.png — A fight on the road.** The same road enters from the left. Place the hunter at the left third, a goblin closing to melee range in the middle and a goblin archer drawing on a raised ledge to the right. Show the moment before either attack lands. Leave a clear dodge lane, a reachable ledge and visible footing. Cool the light under the canopy. Let the recurring object reward a second look without competing with the threats.

**04-castle.png — First sight.** Keep the gameplay camera. The hunter reaches a break in the trees on the left. Across a wooded valley, a monumental castle rises behind the right half of the treeline. Give the outer architecture a Gothic silhouette and Baroque ornament. Pick one architectural detail that feels impossible here. Leave the onward path visible. The castle is still out of reach. Save its interiors for later.

## Camera and production constraints

- For shots 02–04, use separate 16:9 landscape frames, ideally 1920 × 1080 or larger. Use a level, orthographic side view. Keep the standing hunter about 16% of frame height, roughly 174 pixels at 1080p. This matches the current 1.64-unit collider in a 10.2-unit view. Keep feet near the lower quarter of the frame with room to jump.
- Make the traversable surface unambiguous. Keep foreground foliage clear of feet, weapons, enemy tells and exits. Reserve the strongest local contrast for actors and actionable edges. Keep all images free of HUD, lettering, logos and watermarks.
- Plan for 3D actors and solid platforms against painted depth layers. Separate distant sky, skyline, middle distance and foreground through shape and value. Leave enough overlap for a future parallax test. No layer exports, animation, models or scene edits are needed in this pass.

## Review and return

Inspect the three gameplay frames at thumbnail size. Can you point to the hunter, the next safe step and the exit immediately? Can you distinguish both attacks? Does the castle feel enormous without enlarging the hunter? Compare costume and weapon continuity across all four images.

Show the four images in order. Include a short English `notes.md` in the same folder with the direction, final prompts, tool and model if known, references, dimensions, reuse limits, and any visible defects. Name one element worth building in 3D and one worth testing as a separate background layer. Mark untested assumptions. Give the user a brief summary in Chinese and stop for visual review.

After selection, the integrator records provenance in the [asset manifest](asset-manifest.md) before importing approved work or sending it to another service. The selected concept can then guide a forest layer test and the next story discussion.
