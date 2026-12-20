# A forest fight in three visual styles

Art direction research · 19 December 2026 · [Comparison plate](rendering-study/forest-directions.png) · [Public production notes](#what-the-developers-published) · [Playable comparison](#one-screen-to-decide)

**Try the bottom panel first.** Keep the articulated knight, goblins and ledge in 3D. Paint the distant ridges and canopy on separate planes. Let mist, a small pool of light and the characters’ shadows connect those layers. Keep the existing side view and XY combat. This gets the forest much of the miniature-stage atmosphere of *Octopath Traveler* while preserving the current sword, feet and hit reactions.

**The middle panel is feasible in this project.** Choose it if the stepped silhouette of the knight is itself part of the appeal. A good way to tell is to look at the helmet and raised cleaver first, then cover the actors and compare the forests. A preference for the middle panel’s *forest* alone costs us no character conversion.

![One forest encounter in three treatments. Top, a limited-palette pixel scene. Middle, stepped sprites on a dimensional stage. Bottom, modeled figures against painted mountains.](rendering-study/forest-directions.png)

*Original [text-to-image study](rendering-study/prompt.md). The figures are larger than in our playable camera. Proportions, light, foliage and the archer’s pixel treatment vary across panels. Use it to choose what to test. The controlled comparison comes later.*

| Panel | What to inspect | Work that changes for us |
| --- | --- | --- |
| Top · retro 2D, taking cues from *Curse of the Moon* | The cleaver reads against one dark shape. The grass line identifies the landing surface. | Establish a pixel grid, tiles, character frames, effects and a scrolling convention across the whole room. Highest departure from the saved scene. |
| Middle · pixel actors on a 3D stage, taking cues from *Octopath* | A hard outline survives the mist. The feet need a shadow to feel planted. | Keep the stage. Author or bake poses, align the blade and feet, and check pixels during camera travel. Each costume or weapon expands that work. |
| Bottom · stylized 3D actors and stage with painted depth | The crest, shoulder, blade and coat separate in the lunge. The distant trees can be simple brush shapes. | Reuse the rigs and effects. Spend art time on value separation, tree shapes, ground materials and a few reusable paintings. Check armor highlights and clipping in motion. |

## What the developers published

### Octopath Traveler · scale, light and pixel animation

- **Start with scale.** Acquire’s [Unreal Fest East 2018 slides](https://docswell.com/s/EpicGamesJapan/KXPWY5-UE4_UFE2018_ACQUIRE_OCTOPATHTRAVELER) show early attempts and revisions. Slides 14–24 flag a wide field of view, life-scale houses relative to the characters and little height variation. Slide 52 isolates base color, lighting and post-processing. Slides 54–58 show paintovers of gray models for selected maps. **Our use** — keep the known jump and camera. Compare a bare forest frame, a lighting pass and a painted distance pass separately. At the village, size the smithy by how its door frames the knight.
- **Make effects touch the world.** In [Epic’s interview with the original team](https://www.unrealengine.com/spotlights/octopath-traveler-s-hd-2d-art-style-and-story-make-for-a-jrpg-dream-come-true), lead artist Mika Iizuka explains how a light synchronized with battle effects let characters cast shadows onto the environment. **Our use** — try a short amber reflection on the ground during a successful finisher. Compare against the existing trail alone. If the reflection conceals an incoming arrow, drop it.
- **Count the cleanup.** Slides 27–29 show a pose and part reuse workflow with manual pixel corrections. Slides 105–117 describe the memory fragmentation the team encountered loading sprite assets and how they organized animation data. These are UE4 production lessons. They give no Unity memory figure. In the [sequel interview](https://www.unrealengine.com/developer-interviews/octopath-traveler-ii-builds-a-bigger-bolder-world-in-its-stunning-hd-2d-style), Acquire describes giving bodies more room for movement, integrating flat actors with mostly 3D scenery and testing camera rotation. **Our use** — preserve limb length for sword reach and keep the side camera stable. Test one attack before drawing an idle collection.

### Bloodstained · two distinct precedents

**Curse of the Moon** is the 8-bit-style, stage-based game. [Koji Igarashi’s 2018 Famitsu interview](https://www.famitsu.com/news/201805/24157480.html) explains that the team deliberately chose discrete stages alongside the exploration game. [Inti Creates’ system guide](https://curseofthemoon.com/en/1/system/) connects party survival to route length. Lose access to a traversal skill and you may face tougher enemies on the longer route. Its [character guide](https://curseofthemoon.com/en/1/characters/) pairs a long, slow whip with high jumping and sliding, and an upward attack with flight.

**Our use** — let a new movement ability change the danger of a familiar crossing. For example, show a broken upper path above a patrol on the outward trip. After the boss, let the player return above the patrol and discover a clue about the summoning. Give the upper path the same moss lip as the archer’s ledge. Keep the current archer ledge reachable in one jump. The new path belongs in a later room.

[GAME Watch’s contemporary review](https://game.watch.impress.co.jp/docs/review/1125989.html) describes compact character palettes, dark backgrounds and repeated patterns. That is a reviewer’s observation. It does not establish an engine limit or a particular tile format. **Our use** — reserve the brightest moving white for the bone arrow. Darken the static pitchers a step and keep bright twigs out of the firing lane. Those priorities work in all three panels.

**Ritual of the Night** is the closer technical match to our game. [Igarashi describes 3D art with 2D play](https://www.unrealengine.com/developer-interviews/bloodstained-ritual-of-the-night-aims-to-stand-out-from-castlevania-in-a-big-way). In [Game Developer’s design interview](https://www.gamedeveloper.com/design/q-a-i-bloodstained-i-creator-s-keys-to-making-a-great-igavania-game), he singles out distinguishing usable platforms from scenery, distortion at the edge of a wide view and matching hitboxes to models. **Our use** — keep the top of the ledge distinct and its vertical face quieter. Judge the jump while the ledge is just entering the frame.

## What the current forest can support

The [saved scene](../game/Assets/_Project/Scenes/ForestEncounter.unity) already has a perspective camera 20 units back, a 5° tilt and mist sheets at Z = 9.5, 21 and 40. The [camera setup](../game/Assets/_Project/Editor/ForestEncounterBuilder.cs) targets about 10.2 units vertically at the action plane. With a level-camera approximation, a fixed layer at depth Z scrolls at about `20 / (20 + Z)` of the road’s screen speed. At those depths that is **68%, 49% and 33%**. A painting behind the far mist can move even slower. Start with fixed planes and let perspective supply that motion.

In the existing local capture `game/Recordings/Phase3A/43_bone_arrow_flight_720p.png`, the arrow crosses pale fog as the bow sits at the extreme right. The lower quarter is largely soil. For a first paint pass, break up the straight soil band with quiet roots, thin the triangular canopy and leave a mid-value opening behind the arrow. Keep the three hanging pitchers visible on a second look. This is a still-frame observation. The capture is local and the [capture tests](../game/Assets/_Project/Tests/PlayMode/ForestCaptureTests.cs) document how it was produced.

### If we choose pixel characters

[Motion Twin artist Thomas Vasseur’s *Dead Cells* breakdown](https://www.gamedeveloper.com/production/art-design-deep-dive-using-a-3d-pipeline-for-2d-animation-in-i-dead-cells-i-) offers a useful third workflow. The team refined key poses in 3D and exported frames with normal maps for lighting. Our [HunterPoser](../game/Assets/_Project/Runtime/Presentation/HunterPoser.cs) creates the poses in Unity. Capture the posed model there first. Exporting a static Blender model alone misses the actual strike.

1. **Try one scale.** A 1.82-unit knight including crest projects to roughly 193 pixels at 1080p and 128 at 720p. A 64-pixel-tall figure gives about 3× and 2× magnification. Allow extra transparent space for the saber. Start with point sampling, a foot pivot, a small contact shadow and hand cleanup on the crest and blade. Perspective, tilt and antialiasing make these approximate ratios. Check for shimmer while moving.
2. **Drive poses from combat time.** The [hunter prefab](../game/Assets/_Project/Forest/Prefabs/Hunter.prefab) gives each of the first two attacks 60 ms of startup and 100 ms of active time. The finisher gets 100 and 120 ms. At 12 drawings per second, one drawing lasts 83 ms. A uniform flipbook can still show anticipation after damage begins. Switch pose at the [active phase](../game/Assets/_Project/Runtime/Combat/ComboChain.cs), hold for the intended window and let recovery interrupt on a legal follow-up.
3. **Retain the rig for comparison.** Hide only its visible meshes during the trial. Keep joint updates, trail anchors and gameplay running. Verify that the drawn tip follows the trail in both directions. [CombatFeedback](../game/Assets/_Project/Runtime/Combat/CombatFeedback.cs) caches renderers, paints `_BaseColor` and re-enables them after blinking. Explicitly isolate the hidden meshes and check the sprite’s hit flash. A combined enemy sprite also needs a weapon mask or separate weapon for the windup tint.

## One screen to decide

Use a disposable presentation test with the same camera, inputs, enemy states and lighting. Preserve the saved rooms and build list. Do not reseed the forest.

| Pass | Change one thing | Decision |
| --- | --- | --- |
| Control | Record the current knight approaching the ledge, turning, striking and dodging. | Establish what reads today at 720p and 1080p. |
| A · stage | Keep the meshes. Add the painted depth treatment behind the same action. | If the forest now feels right and the figures read, extend this treatment to the village. |
| B · actor | Reuse A’s background. Swap only the knight’s visible presentation for a short pixel sequence. | If the pixel silhouette wins in motion, time one costume revision and one weapon change before converting the enemies. |
| C · optional retro study | If the top panel wins, draw one matching road, ledge and tree tile set at the chosen pixel scale. | Check a scrolling strip for seams and lost platform edges before planning a full redraw. |

Review once at normal speed with HUD hidden, then frame-step the attacks. Can a viewer identify the raised cleaver, the arrow against both trunk and fog, the landing edge and the strike direction? Check turning, a hit followed by a blink, and retry for doubled visuals or a drifting foot. If B loses a cue, switch back to A and repeat the same input. [Forest tests](../game/Assets/_Project/Tests/PlayMode/ForestEncounterTests.cs) check the rig and scan foreground mesh renderers. A passing rig test cannot establish that a sprite’s painted foot or tip matches it.

Compare frame times and peak memory on the same 1080p Windows route against the project’s 60 FPS target. The [benchmark](../game/Assets/_Project/Runtime/FramePacingProbe.cs) loads CombatRoom. Forest performance and conversion effort remain unmeasured.

**Where the treatment can vary** — use warm forge light and a 2D dialogue portrait in the village. Keep the forest firing lane crisp. At the [castle reveal](worldview.md), paint the distant skyline and let fog separate it from a modeled bridge. Stronger depth blur can wait for a moment without an incoming attack. All three places can share one knight.
