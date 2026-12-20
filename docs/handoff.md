# Development handoff

**Phase 3B knight: the first pass is in the game and awaits a play.** [ForestEncounter](../game/Assets/_Project/Scenes/ForestEncounter.unity) is a separate, playable scene. Its forest still comes from the Neon V1 selection `scratch/art-demo/selection-01/`. The hunter is now the male knight from `scratch/art-demo/agy-neon-03/`. Both folders are local and ignored by Git. The scene reuses the Phase 2 motor, combat, dodge, retry and enemy behaviors. The goblins and the forest are still blockout art. Steps to play are in the [game README](../game/README.md#play-forestencounter).

**First review** — The user played `game/Builds/Phase3A/AIGC.exe`. The frame rate held a steady 60 FPS, the hunter reads clearly, and the finisher's knockback on the melee goblin felt good. The user asked for three changes. All three are done and committed:

- **Archer knockback** — The finisher had no effect on the archer. Its 4 health also meant a full chain killed it on the finisher. Now the finisher knocks it back along the ledge with a hop, cancels a draw in progress and staggers it for 0.7 s. A killing finisher still launches it.
- **Weaker arrows** — Arrows fly at 4.5 units/s instead of 7, and 2.5 s apart instead of 1.25.
- **Forest at startup** — The player now starts in the forest instead of CombatRoom.

**Second review** — The user replayed the build and accepted the knockback, arrow pace and the rest. Three problems remained. All three fixes are done and committed. Nobody has played them yet:

- **Fullscreen at launch** — The build opened in a window. Unity restored the windowed 1280×720 mode saved in the registry (`HKCU\Software\DefaultCompany\AIGC`) by an earlier windowed test launch, overriding the project's fullscreen default.
  - [DisplayModes](../game/Assets/_Project/Runtime/DisplayModes.cs) now starts every launch in borderless fullscreen at native resolution. Screen arguments on the command line still win, and the benchmark keeps its explicit `-screen-*` flags.
  - Windowed mode is the largest standard 16:9 window that fits.
- **Pause menu** — Esc or Start opens a menu with Windowed, Fullscreen and Quit. It replaces the old instant quit. [PauseMenu](../game/Assets/_Project/Runtime/PauseMenu.cs) stops time and disables every other Player action while it is open. A confirming Enter or a cancelling B therefore never attacks or dodges.
  - The input action `Player/Quit` is renamed `Player/Pause` and keeps its ID and bindings.
  - The HUD now reads "Pause Esc · Menu".
- **Bone arrows** — The thin wooden arrow was hard to see, especially in a window. The fired arrow and the nocked arrow are now one pale bone mesh with a knuckled end and a dark binding. It is about 0.16 units tall and 0.78 long, with a slightly emissive `Bone` material. The hitbox is unchanged.
  - [phase3a_blockout.py](../art/blender/phase3a_blockout.py) gained `-- --only <models>` and rewrote only `Arrow.fbx` and `GoblinArcher.fbx` and their `.blend` sources.
  - **Tools > AIGC > Forest > Refresh Model Materials** is a new non-destructive entry point in [ForestEncounterBuilder](../game/Assets/_Project/Editor/ForestEncounterBuilder.cs). It created `Bone.mat` and added the two remaps, without touching other materials, prefabs or the scene.

**Phase 3B knight** — The user picked the designs in `scratch/art-demo/agy-neon-03/` and asked for the male protagonist first. AGY generated those reference sheets. The male knight wears a closed helmet, and the female variant wears a hat. Its `blender-pack/` holds blueprints sliced at 379.121 px/m, with the male 1.82 m tall to the top of the crest. The sheets were enough to model from. The rest of this pass is uncommitted:

- **Model** — The new [phase3b_knight.py](../art/blender/phase3b_knight.py) builds the knight in Blender 5.3 and has 8186 triangles. It writes `art/characters/hunter/hunter_knight.blend` and overwrites [Hunter.fbx](../game/Assets/_Project/Forest/Models/Hunter.fbx). The root is still named `Hunter`, so the prefab and scene references hold.
  - The model has a closed helmet with a T visor and a red crest, a fur collar, layered pauldrons, a cuirass and a split surcoat lined in vermilion.
  - The saber has a brass knuckle bow, and the boots have an ankle strap.
  - Joint names, axes and limb lengths follow the Phase 3A contract. A new optional joint, `Crest`, sits under `Headwear`.
  - `-- --preview <folder>` renders right, front and back views at the blueprint scale for overlay checks.
  - [phase3a_blockout.py](../art/blender/phase3a_blockout.py) no longer builds the hunter. It still provides the geometry kit, and importing it builds nothing.
- **Materials** — [ForestEncounterBuilder](../game/Assets/_Project/Editor/ForestEncounterBuilder.cs) defines `KnightSteel`, `KnightVisor`, `KnightFur`, `KnightSurcoat`, `KnightSleeve` and `Vermilion`. **Refresh Model Materials** created them and added the FBX remaps, without touching other assets. The colors are flat and come from the sheet palette. The steel is lighter and less metallic than on the sheet, so it reads against the dark forest.
- **Poser** — [HunterPoser](../game/Assets/_Project/Runtime/Presentation/HunterPoser.cs) springs the crest back while running, flicks it on jumps and landings, and settles it at rest. A model without a crest logs no warning.
- **Tests** — Edit Mode checks that the surcoat clears the thighs at rest, and that the helmet carries the visor and the crest. The crest tops the model, and the helmet crown is at 1.68–1.78. Play Mode checks that the crest lifts while running and settles within 3° after stopping.
- **Choices on view conflicts** — The sheets disagree on some details. The model uses one ankle strap. The game keeps its thick white bone arrow instead of the sheet's thin arrow.
- **Provenance** — See row `knight-01` in the [asset manifest](asset-manifest.md). The sheets were only viewed and measured, never imported, traced or uploaded.

The older image requests in [art/concepts/phase3b/requests.md](../art/concepts/phase3b/requests.md) remain for the goblins, the background and the female variant.

**Ownership** — Claude Code was the single Unity integrator for both passes, and that role ends with this handoff. The forest paths below belong to Phase 3. At the user's request, ForestEncounter is the startup scene. FirstRoom, CombatRoom, their prefabs and materials are unchanged. The benchmark still measures CombatRoom.

## Phase 3A changes

- **Scene** — The 40-unit room has a road at y = 0, a ledge from x = 26.5 at a height of 1.9, walls at both ends and a fall zone. The melee goblin patrols the road between x = 10.5 and 25.9. The archer stands on the ledge at x = 28.2. Clearing both lights an exit lantern at x = 38.2. Depth layers are one near trunk, mid pines with bare lower trunks, far ridges and three mist bands. The pitchers hang on a rope. Lighting is real time: trilight ambient, moonlight, a rim light and linear fog. There are no bakes. ForestEncounter comes first in the build list, followed by CombatRoom and FirstRoom. Tab or R3 cycles through them in that order.
- **Camera** — The camera keeps Phase 2 framing: a 10.2-unit view height at the player's plane, 20 units back. It uses a level Cinemachine Follow with Confiner2D, and a Recomposer adds 5° of tilt after confinement. Confiner2D needs a level rig.
- **Models** — [phase3a_blockout.py](../art/blender/phase3a_blockout.py) builds both goblins, the arrow and the forest props in Blender 5.3.1. Since Phase 3B, [phase3b_knight.py](../art/blender/phase3b_knight.py) builds the hunter. It saves the `.blend` sources under `art/characters/` and `art/environments/forest/` and exports FBX to [Forest/Models](../game/Assets/_Project/Forest/Models).
  - Characters face +X with their right side toward the camera. Pivots sit at the feet. Joints are named transforms, so a replacement model must keep the joint names and axes. [ForestModelImport](../game/Assets/_Project/Editor/ForestModelImport.cs) sets import options for that folder.
- **Posers** — The [Presentation](../game/Assets/_Project/Runtime/Presentation) scripts pose the articulated rigs procedurally from gameplay state: gait, jump, three strikes, dodge, hurt, windup, draw and release. Gameplay reads none of them.
  - The gait is driven by distance travelled. The pelvis drops when a foot target is out of reach, so the stance foot stays planted.
  - The model yaws 18° toward the camera. It mirrors in Z when facing changes, so the saber side always faces the viewer.
- **Generator** — [ForestEncounterBuilder](../game/Assets/_Project/Editor/ForestEncounterBuilder.cs) is the one-time seed for the scene and the forest prefabs and materials. It also moves the scene to the top of the build list. It writes only under `Assets/_Project/Forest/` and to the scene. Treat the saved scene as the source from now on.
  - A reseed gives every scene object a new file ID, which rewrites the entire committed scene. The review fixes changed only `GoblinArcher.prefab` and kept the committed scene, whose archer instance overrides no Sentry fields.
  - A reseed also adds the `_EMISSION` keyword to `GoblinEye.mat`, which the committed asset lacks. That change was reverted to keep the reviewed look. The menu item **Tools > AIGC > Forest > Reseed Forest Encounter (overwrites)** asks before it overwrites authored edits.
- **Shared runtime additions** — These are opt-in, and CombatRoom behavior is unchanged:
  - [Sentry](../game/Assets/_Project/Runtime/Combat/Sentry.cs) gains two options, both off by default:
    - `aimAtTarget` aims shots at the hunter within 35°.
    - `knockable` turns on the hit reaction. Hits slide the sentry along X within a leash, here x = 27 to 37. A staggering hit adds a hop, cancels the aim and causes a 0.7 s `Stagger` before the next draw. A kinematic Rigidbody2D smooths the motion.
    - The forest archer turns both on and sets 4.5 units/s shots with a 2.5 s cooldown.
  - [FramePacingProbe](../game/Assets/_Project/Runtime/FramePacingProbe.cs) loads CombatRoom by name for `-benchmark`, whatever the startup scene is.
  - [Pursuer](../game/Assets/_Project/Runtime/Combat/Pursuer.cs) exposes its swing and recovery times to the poser.
  - [CombatFeedback](../game/Assets/_Project/Runtime/Combat/CombatFeedback.cs) can restrict the telegraph tint to weapon renderers.
  - [CombatRoom](../game/Assets/_Project/Runtime/Combat/CombatRoom.cs) has a configurable cleared hint. The default hint now names the correct retry and room-switch bindings.
- **Tests** — The new tests are [ForestAssetTests](../game/Assets/_Project/Tests/EditMode/ForestAssetTests.cs) in Edit Mode, and [ForestEncounterTests](../game/Assets/_Project/Tests/PlayMode/ForestEncounterTests.cs) with its [ForestRig](../game/Assets/_Project/Tests/PlayMode/ForestRig.cs) helper in Play Mode. The explicit [ForestCaptureTests](../game/Assets/_Project/Tests/PlayMode/ForestCaptureTests.cs) write review frames to `game/Recordings/Phase3A/`, which Git ignores.

## Evidence

All checks ran in batch mode with simulated input in Unity 6000.7.0f1 (URP 17.7.0, Input System 6.7.0, Cinemachine 3).

**Phase 3B knight** — These figures are from the latest run, with the knight in place.

- **Blender** — Preview renders laid over the blueprints matched the sheet proportions closely in side, front and back. The export reported 8186 triangles.
- **Edit Mode** — 55 of 55 passed (`game/Logs/EditMode.xml`), including both knight tests.
- **Play Mode** — 44 passed, 0 failed, and 7 explicit capture tests skipped (`game/Logs/PlayMode.xml`). That includes the crest test and every earlier forest, pause-menu and Phase 2 test.
- **Captures** — All seven forest capture tests passed (`game/Logs/ForestCapture.xml`). They overwrote the frames in `game/Recordings/Phase3A/` with the knight, for example `01_spawn.png`, `10_run.png`, `11_turn.png`, `20_strikes.png` and `33_dodge_through.png`.
  - The frames show the visor, the crest, the fur, the pauldrons and the lined surcoat swinging with the legs. Turns mirror correctly. The strikes, the dodge tint and the jump are intact.
  - The steel reads slightly blue, because it picks up the sky and the fog. The fur reads as clumps, and the pauldron lames look a little frilly up close.
- **ProjectChecks** passed with the scenes ForestEncounter, CombatRoom and FirstRoom.
- **Windows build** — `game/Builds/Phase3B/AIGC.exe` built cleanly. `game/Builds/Phase3A/AIGC.exe` keeps the old hunter for comparison.
- **Untested** — Nobody has played the knight build, and no real-key smoke test ran on it. Frame pacing with the heavier model and a physical gamepad are also unchecked.

**Phase 3A** — These figures are from the run after the second review fixes.

- **Edit Mode** — 53 of 53 passed (`game/Logs/EditMode.xml`). Coverage:
  - the forest as the first build scene, with both test rooms still present;
  - model axes, facing, weapon direction and prop pivots after import;
  - forest materials only, with no imported cameras or lights;
  - the fired and nocked arrows as one pale bone mesh of the expected size;
  - the 16:9 windowed size for several displays, and command-line screen flags overriding fullscreen;
  - Esc and Start bound to `Player/Pause`, with no binding shared between gameplay actions;
  - two-bone IK reach, and spring settling at several frame rates.
- **Play Mode** — 43 passed, 0 failed, and 6 explicit capture tests skipped (`game/Logs/PlayMode.xml`). Every Phase 2 test passed, including the FirstRoom route and CombatRoom combat.
  - The new [PauseMenuTests](../game/Assets/_Project/Tests/PlayMode/PauseMenuTests.cs) cover the following:
    - Esc stops time and disables gameplay actions;
    - a held run and attack do nothing while paused;
    - the menu starts on the current window mode, never on Quit;
    - arrow keys move the highlight;
    - Enter confirms and closes without an attack, although Enter is also an attack key;
    - Start opens and B closes without a dodge, although B is also the dodge button;
    - a fresh attack works after resuming.
  - The forest tests cover the following:
  - grounded spawn on the XY plane, with Phase 2 framing;
  - a planted stance foot while running: per-frame drift up to 0.02 units, with a mean of no more than 0.006;
  - the ledge, reached with one jump;
  - all three strikes landing, with the saber in front during each active window;
  - the cleaver rising before the swing, and a dodge through it;
  - an undodged swing hitting once and playing the hurt pose;
  - a full draw before release, with arrows aimed at the hunter;
  - arrows at 4.5 units/s, at least 3.2 s apart;
  - a non-lethal finisher, with real chain input on the ledge. It knocks the archer more than 1.5 units back with a hop, within the leash. It cancels the draw, fires no shot during the stagger and hides the nocked arrow. The archer then faces the hunter and draws again;
  - a lethal finisher that still launches the archer;
  - defeat and retry resetting the spawn, camera and enemies;
  - the exit lantern lighting after the road is cleared;
  - no foreground object covering the feet line anywhere in the fighting span.
- **Captures** — All seven capture tests passed (`game/Logs/ForestCapture.xml` and `BoneCapture.xml`). They wrote frames and contact sheets at 1920×1080 and 60 FPS to `game/Recordings/Phase3A/`: overview, run, turn, jump, strikes, windup and hit, retry, dodge-through, archer draw and `41_archer_knockback`.
  - The new `42_bone_arrow_flight` shows a bone in mid-flight over the road at 1080p. `43_bone_arrow_flight_720p` renders the same frame at 1280×720.
  - In both, the bone reads as a white shape with a knuckle and a point against the mist. The old arrow shaft was about 2 px thick at 1080p.
- **ProjectChecks** passed with the scenes ForestEncounter, CombatRoom and FirstRoom.
- **Windows build** — The release build `game/Builds/Phase3A/AIGC.exe` was rebuilt with the second review fixes. A scripted smoke test sent real key presses on a 2560×1600 display at 150% scaling. The registry still held the windowed 1280×720 mode.
  - The player launched without arguments. It logged the restored windowed mode and opened borderless fullscreen at 2560×1600.
  - Esc, Up and Enter switched to a centred 1920×1080 window.
  - Esc, Down and Enter returned to fullscreen.
- **Earlier build checks**
  - In a windowed launch, it opened in the forest with the "Follow the forest road east." hint.
  - A short windowed benchmark (`-benchmark-warmup 1 -benchmark-seconds 3`) loaded CombatRoom by itself and wrote its report (`game/Logs/BenchmarkRedirect.txt`).
  - Both that run and the Phase 2 build show a stall of about 2.2 s just after a 1 s warm-up. The standard 5 s warm-up excludes it.
- **User playtest** — The first build held a steady 60 FPS in the forest. Resolution, device and frame times were not recorded.
- **Untested**
  - nobody has played the second review fixes;
  - there is no record of a physical gamepad;
  - mouse clicks on the pause menu have not run in the player;
  - more than one monitor and Alt+Enter have not been tried;
  - frame pacing in native 2560×1600 fullscreen has not been measured. The earlier benchmark used 1920×1080;
  - forest frame pacing was not measured, since the benchmark measures CombatRoom only, and memory was not measured;
  - the full 25 s benchmark has not run on the new build;
  - there is no audio.

## Known look issues

- The soil band below the road takes about a quarter of the frame. That comes from the Phase 2 camera height and tilt.
- The pine canopies are heavy at the top of the frame, and the stone ledge face is still fairly bright.
- The surcoat is four rigid panels that swing with the thighs, not cloth. A test checks that the panels clear the thighs at rest. Clipping while moving is not measured. In the run, the trailing saber still crosses in front of the surcoat on the camera side. Raise the low guard or carry the blade higher if it bothers the user.
- The knight uses flat colors with no textures. The steel picks up a blue tint from the sky and fog. The fur collar is built from teardrop tufts and reads as clumps. The pauldron lames flare enough to look frilly up close. Tune these in [phase3b_knight.py](../art/blender/phase3b_knight.py) and in the `Lit(...)` values in [ForestEncounterBuilder](../game/Assets/_Project/Editor/ForestEncounterBuilder.cs). A changed material value needs the `.mat` file edited or deleted and recreated, because Refresh Model Materials only creates missing materials.
- The scene file is about 2.4 MB, because generated meshes are serialized in it.

## Placeholder requests

None of these block the Phase 3A gameplay checks. The final column notes the visual checks each one prevents. The references live in the ignored local folder `scratch/art-demo/selection-01/`. Keep each replacement's pivot, facing (+X, right side toward the camera), scale, joint names and collider size.

| Asset | Purpose and reference | Views or poses | Size and framing | Transparency | Placeholder | Blocks |
| --- | --- | --- | --- | --- | --- | --- |
| Hunter turnaround | Delivered for the male knight as `scratch/art-demo/agy-neon-03/` with its `blender-pack/`. Modelled in `art/characters/hunter/hunter_knight.blend`. `hunter_blockout.blend` is the superseded 3A source | Still open: the female variant with the same joints | Full body, feet on a baseline. The 0.8 × 1.64 collider fits from the boots to the helmet crown, with the crest above | Transparent background | `Forest/Models/Hunter.fbx` is now the knight | Female variant only |
| Melee goblin sheet | Distinct short-blade enemy. `03-forest-Neon.png` (goblin on the road) | Side facing right at rest and at full windup, plus a front view | Fits a 0.8 × 1.4 collider, with the cleaver extending about 0.55 units | Transparent | `Forest/Models/GoblinBlade.fbx`, `art/characters/goblins/goblin_blade_blockout.blend` | Final enemy silhouette and color against the trunks |
| Archer goblin sheet | Distinct ranged enemy. `03-forest-Neon.png` (archer on the ledge) | Side facing right at rest, at full draw and at release | Hurtbox about 0.62 × 1.36. Bow about 1 unit tall | Transparent | `Forest/Models/GoblinArcher.fbx`, `art/characters/goblins/goblin_archer_blockout.blend` | Final draw readability at a distance |
| Forest background layers | Painterly far ridges, canopy and sky behind the mist. `03-forest-Neon.png` | Separate far, mid and canopy layers | Each strip about 3840 × 1080, covering camera travel over x = 0–40 plus parallax | Alpha on the mid and canopy layers | Pine and ridge props, `MistFar`, `MistMid` and `Sky` materials, `Forest/Meshes/SkyGradient.asset` | Mood match with the reference. Depth separation can be judged now |
| Ground textures | Road soil, moss lip and rock cut face | Tileable top-down swatches | 1024² each | None | `ForestFloor`, `Dirt`, `Moss`, `MossLip`, `Rock` and `RockShade` materials | Surface detail only |
| Slash and arrow trail sprites | Strike arcs and arrow trail | Strip textures | About 512 × 128 | Alpha | `BladeTrail` with the `Trail` material | Final hit feel. Readability can be judged now |

The 3C blacksmith portrait is not needed yet.

## Side effects to watch

- Batch Play Mode runs and builds re-serialize `PC_RPAsset`, `Mobile_RPAsset`, the URP global settings, `DefaultVolumeProfile`, `GraphicsSettings`, `MultiplayerManager`, `ProjectSettings` and `Materials/Vital.mat`. They can also add `ProjectSettings/Packages/com.unity.dedicated-server/`. These changes are format-only. Restore them before staging.
- [Combat room regeneration](../game/README.md#combat-room-regeneration) replaces the whole build list. It would drop ForestEncounter and make CombatRoom the startup scene again. Afterwards, put the forest back first in the list by hand. A forest reseed would also restore the entry, but it overwrites the scene.

## Next decision

The user plays `game/Builds/Phase3B/AIGC.exe`, which also carries the second review fixes, and judges the following:

- the knight's readability against the forest while running, striking and dodging;
- the steel tint, the crest, the fur collar and the pauldrons;
- whether the surcoat or the saber clips in a way that bothers them;
- the second review fixes: the build opens fullscreen, the Esc / Start menu works with the keyboard, mouse and gamepad, and the bone arrows are easy to follow.

Then the user decides whether to commit this pass. The next options are material tuning, painted textures, the female variant with the same joints, or the goblins.

If the bone is still too faint against the light mist, the options are a larger bone, a dark outline or a short trail. If native fullscreen drops frames, cap the fullscreen render size at 1920×1080.

## Phase 2 baseline

The Phase 2 Windows build `game/Builds/Phase2/AIGC.exe` starts in CombatRoom. Its route runs from a training dummy to a pursuer, then a sentry, then both together.

The benchmark ran in the release build, fullscreen at 1920×1080 on a 165 Hz display, with an RTX 4060 Laptop GPU and D3D12. It recorded 20 s of bot-driven combat: average 59.9 FPS, p95 16.77 ms, p99 16.91 ms and max 18.25 ms (`game/Logs/FramePacing.txt`). [FramePacingProbe](../game/Assets/_Project/Runtime/FramePacingProbe.cs) loads CombatRoom by name for the benchmark.

Still open from Phase 2:

- device coverage was not recorded;
- timings are first-pass values;
- there is no audio or hit-stop;
- the template actions Previous and Next share D-pad left and right with Move.

**Later integration** — The proposed slice joins the border village and the forest at their horizontal edges. Follow the [collaboration rules](../AGENTS.md#parallel-work-and-scene-ownership), and test a round trip with entry points, camera bounds and retained state. If the startup scene changes again, check that the benchmark still loads CombatRoom.
