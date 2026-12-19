# Development handoff

**Phase 3A forest encounter is awaiting visual review.** [ForestEncounter](../game/Assets/_Project/Scenes/ForestEncounter.unity) is a separate, playable scene. It uses the Neon V1 hunter and forest from the local selection `scratch/art-demo/selection-01/`, which Git ignores. The scene reuses the Phase 2 motor, combat, dodge, retry and enemy behaviors. Everything is still blockout art, and nothing is committed yet. Do not start Phase 3B until the user has judged the hunter silhouette, attack readability and depth separation. Steps to play are in the [game README](../game/README.md#play-forestencounter).

**Ownership** — Claude Code was the single Unity integrator for this pass, and that role ends with this handoff. The forest paths below belong to Phase 3A. FirstRoom, CombatRoom, their prefabs and materials, the startup scene and the benchmark entry point are unchanged.

## Phase 3A changes

- **Scene** — The 40-unit room has a road at y = 0, a ledge from x = 26.5 at a height of 1.9, walls at both ends and a fall zone. The melee goblin patrols the road between x = 10.5 and 25.9. The archer stands on the ledge at x = 28.2. Clearing both lights an exit lantern at x = 38.2. Depth layers are one near trunk, mid pines with bare lower trunks, far ridges and three mist bands. The pitchers hang on a rope. Lighting is real time: trilight ambient, moonlight, a rim light and linear fog. There are no bakes. The build list appends ForestEncounter after CombatRoom and FirstRoom, so Tab or R3 now cycles through all three.
- **Camera** — The camera keeps Phase 2 framing: a 10.2-unit view height at the player's plane, 20 units back. It uses a level Cinemachine Follow with Confiner2D, and a Recomposer adds 5° of tilt after confinement. Confiner2D needs a level rig.
- **Models** — [phase3a_blockout.py](../art/blender/phase3a_blockout.py) builds the hunter, both goblins, the arrow and the forest props in Blender 5.3.1. It saves the `.blend` sources under `art/characters/` and `art/environments/forest/` and exports FBX to [Forest/Models](../game/Assets/_Project/Forest/Models).
  - Characters face +X with their right side toward the camera. Pivots sit at the feet. Joints are named transforms, so a replacement model must keep the joint names and axes. [ForestModelImport](../game/Assets/_Project/Editor/ForestModelImport.cs) sets import options for that folder.
- **Posers** — The [Presentation](../game/Assets/_Project/Runtime/Presentation) scripts pose the articulated rigs procedurally from gameplay state: gait, jump, three strikes, dodge, hurt, windup, draw and release. Gameplay reads none of them.
  - The gait is driven by distance travelled. The pelvis drops when a foot target is out of reach, so the stance foot stays planted.
  - The model yaws 18° toward the camera. It mirrors in Z when facing changes, so the saber side always faces the viewer.
- **Generator** — [ForestEncounterBuilder](../game/Assets/_Project/Editor/ForestEncounterBuilder.cs) is the one-time seed for the scene, the forest prefabs and materials, and the build-list append. It writes only under `Assets/_Project/Forest/` and to the scene. Treat the saved scene as the source from now on. The menu item **Tools > AIGC > Forest > Reseed Forest Encounter (overwrites)** asks before it overwrites authored edits.
- **Shared runtime additions** — These are opt-in, and CombatRoom behavior is unchanged:
  - [Sentry](../game/Assets/_Project/Runtime/Combat/Sentry.cs) gains `aimAtTarget`, which is off by default. The forest archer enables it, so shots aim at the hunter within 35°.
  - [Pursuer](../game/Assets/_Project/Runtime/Combat/Pursuer.cs) exposes its swing and recovery times to the poser.
  - [CombatFeedback](../game/Assets/_Project/Runtime/Combat/CombatFeedback.cs) can restrict the telegraph tint to weapon renderers.
  - [CombatRoom](../game/Assets/_Project/Runtime/Combat/CombatRoom.cs) has a configurable cleared hint. The default hint now names the correct retry and room-switch bindings.
- **Tests** — The new tests are [ForestAssetTests](../game/Assets/_Project/Tests/EditMode/ForestAssetTests.cs) in Edit Mode, and [ForestEncounterTests](../game/Assets/_Project/Tests/PlayMode/ForestEncounterTests.cs) with its [ForestRig](../game/Assets/_Project/Tests/PlayMode/ForestRig.cs) helper in Play Mode. The explicit [ForestCaptureTests](../game/Assets/_Project/Tests/PlayMode/ForestCaptureTests.cs) write review frames to `game/Recordings/Phase3A/`, which Git ignores.

## Evidence

All checks ran in batch mode with simulated input in Unity 6000.7.0f1 (URP 17.7.0, Input System 6.7.0, Cinemachine 3).

- **Edit Mode** — 43 of 43 passed (`game/Logs/ForestEditMode.xml`). New coverage:
  - model axes, facing, weapon direction and prop pivots after import;
  - forest materials only, with no imported cameras or lights;
  - two-bone IK reach, and spring settling at several frame rates.
- **Play Mode** — 35 passed, 0 failed, and 5 explicit capture tests skipped (`game/Logs/ForestPlayMode.xml`). Every Phase 2 test passed, including the FirstRoom route and CombatRoom combat. The forest tests cover:
  - grounded spawn on the XY plane, with Phase 2 framing;
  - a planted stance foot while running: per-frame drift up to 0.02 units, with a mean of no more than 0.006;
  - the ledge, reached with one jump;
  - all three strikes landing, with the saber in front during each active window;
  - the cleaver rising before the swing, and a dodge through it;
  - an undodged swing hitting once and playing the hurt pose;
  - a full draw before release, with arrows aimed at the hunter;
  - defeat and retry resetting the spawn, camera and enemies;
  - the exit lantern lighting after the road is cleared;
  - no foreground object covering the feet line anywhere in the fighting span.
- **Captures** — All five capture tests passed (`game/Logs/ForestCapture.xml`). They wrote 14 frames and contact sheets at 1920×1080 and 60 FPS to `game/Recordings/Phase3A/`: overview, run, turn, jump, strikes, windup and hit, retry, dodge-through and archer draw.
- **ProjectChecks** passed with the scenes CombatRoom, FirstRoom and ForestEncounter.
- **Windows build** — The release build succeeded: `game/Builds/Phase3A/AIGC.exe`, 104 MB, built in 160 s (`game/Logs/Phase3ABuild.log`). It has not been launched.
- **Untested**
  - nobody has played the scene interactively, on a physical keyboard or on a gamepad;
  - forest frame pacing and memory were not measured, because the Phase 2 benchmark covers CombatRoom only;
  - there is no audio.

## Known look issues

- The soil band below the road takes about a quarter of the frame. That comes from the Phase 2 camera height and tilt.
- The pine canopies are heavy at the top of the frame, and the stone ledge face is still fairly bright.
- The coat is rigid panels that swing with the hips, not cloth. No test measures coat clipping. In the run, the trailing saber crosses in front of the coat tail on the camera side. That breaks the selection note "keep the blade clear of the coat". Raise the low guard or carry the blade higher in 3B.
- The scene file is about 2.4 MB, because generated meshes are serialized in it.

## Placeholder requests

None of these block the Phase 3A gameplay checks. The final column notes the visual checks each one prevents. The references live in the ignored local folder `scratch/art-demo/selection-01/`. Keep each replacement's pivot, facing (+X, right side toward the camera), scale, joint names and collider size.

| Asset | Purpose and reference | Views or poses | Size and framing | Transparency | Placeholder | Blocks |
| --- | --- | --- | --- | --- | --- | --- |
| Hunter turnaround | Costume and proportion source for the final model. `01-hunter-Neon.png` | Side facing right, front, back, three-quarter. Poses: idle, run contact, three strike keys, dodge, hurt | Full body, feet on a baseline. The 0.8 × 1.64 collider fits from the boots to the crown, with the brim above | Transparent background | `Forest/Models/Hunter.fbx`, `art/characters/hunter/hunter_blockout.blend` | Final hat and coat silhouette, face shading under the brim |
| Melee goblin sheet | Distinct short-blade enemy. `03-forest-Neon.png` (goblin on the road) | Side facing right at rest and at full windup, plus a front view | Fits a 0.8 × 1.4 collider, with the cleaver extending about 0.55 units | Transparent | `Forest/Models/GoblinBlade.fbx`, `art/characters/goblins/goblin_blade_blockout.blend` | Final enemy silhouette and color against the trunks |
| Archer goblin sheet | Distinct ranged enemy. `03-forest-Neon.png` (archer on the ledge) | Side facing right at rest, at full draw and at release | Hurtbox about 0.62 × 1.36. Bow about 1 unit tall | Transparent | `Forest/Models/GoblinArcher.fbx`, `art/characters/goblins/goblin_archer_blockout.blend` | Final draw readability at a distance |
| Forest background layers | Painterly far ridges, canopy and sky behind the mist. `03-forest-Neon.png` | Separate far, mid and canopy layers | Each strip about 3840 × 1080, covering camera travel over x = 0–40 plus parallax | Alpha on the mid and canopy layers | Pine and ridge props, `MistFar`, `MistMid` and `Sky` materials, `Forest/Meshes/SkyGradient.asset` | Mood match with the reference. Depth separation can be judged now |
| Ground textures | Road soil, moss lip and rock cut face | Tileable top-down swatches | 1024² each | None | `ForestFloor`, `Dirt`, `Moss`, `MossLip`, `Rock` and `RockShade` materials | Surface detail only |
| Slash and arrow trail sprites | Strike arcs and arrow trail | Strip textures | About 512 × 128 | Alpha | `BladeTrail` with the `Trail` material | Final hit feel. Readability can be judged now |

The 3C blacksmith portrait is not needed yet.

## Side effects to watch

- Batch Play Mode runs and builds re-serialize `PC_RPAsset`, `Mobile_RPAsset`, the URP global settings, `DefaultVolumeProfile`, `GraphicsSettings`, `MultiplayerManager`, `ProjectSettings` and `Materials/Vital.mat`. They can also add `ProjectSettings/Packages/com.unity.dedicated-server/`. These changes are format-only. Restore them before staging.
- [Combat room regeneration](../game/README.md#combat-room-regeneration) replaces the whole build list and would drop ForestEncounter. Add the scene back by hand afterwards. A forest reseed would also restore the entry, but it overwrites the scene.

## Next decision

The user judges the captures, or plays the scene, for three things: the hunter silhouette (brim, scarf, pauldron, split coat, saber), whether the cleaver and bow windups read without the HUD, and whether the near trunk, mid pines and mist separate. Then choose the 3B refinements: hat versus closed helmet, goblin proportions, and background values. Also decide whether the archer should keep aimed shots or return to Phase 2's level shots.

## Phase 2 baseline

The Phase 2 Windows build `game/Builds/Phase2/AIGC.exe` starts in CombatRoom. Its route runs from a training dummy to a pursuer, then a sentry, then both together.

The benchmark ran in the release build, fullscreen at 1920×1080 on a 165 Hz display, with an RTX 4060 Laptop GPU and D3D12. It recorded 20 s of bot-driven combat: average 59.9 FPS, p95 16.77 ms, p99 16.91 ms and max 18.25 ms (`game/Logs/FramePacing.txt`). [FramePacingProbe](../game/Assets/_Project/Runtime/FramePacingProbe.cs) expects CombatRoom as the first build scene.

Still open from Phase 2:

- device coverage was not recorded;
- timings are first-pass values;
- there is no audio or hit-stop;
- the template actions Previous and Next share D-pad left and right with Move.

**Later integration** — The proposed slice joins the border village and the forest at their horizontal edges. Follow the [collaboration rules](../AGENTS.md#parallel-work-and-scene-ownership), and test a round trip with entry points, camera bounds and retained state. Before changing the startup scene, check the benchmark entry point.
