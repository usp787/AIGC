# AIGC · 2.5D Metroidvania

An original side-scrolling action game for Windows. The player explores connected rooms, defeats a boss, earns a movement ability and returns to reach a place they saw earlier. Characters and environments are 3D. Movement and combat stay on a 2D plane.

**[Phase4C-Castle playtest](game/README.md#play-phase4c-castle)** — Run `game/Builds/Phase4C-Castle/AIGC.exe` for the newest build. It starts in the village and leads through the forest, past a wayside shrine and over the hanging stones of a broken bridge, to the castle: a colossal gate under a burning sky, the entrance hall behind it, a long gallery and a chapel with a glowing rose window. The heroine starts with her new [drawn face](game/README.md#drawn-face-look). **Esc > Hunter** switches to her earlier looks.

**[Phase4B-FallenTrees playtest](game/README.md#play-phase4b-fallentrees)** — Run `game/Builds/Phase4B-FallenTrees/AIGC.exe` for the same way without the castle. It ends at a gully crossed on fallen trunks.

**[Phase4A-Village playtest](game/README.md#play-phase4a-village)** — Run `game/Builds/Phase4A-Village/AIGC.exe` for the village and the forest room without the new one. The village is a dusk street from the tavern to the gate. The gate leads to the forest room of Phase3E-Stage and back.

**[Phase3D-Heroine playtest](game/README.md#play-phase3d-heroine)** — Run `game/Builds/Phase3D-Heroine/AIGC.exe` to play the UV-textured female protagonist (after Plate C) directly in the Astra forest with custom mantle/ponytail physics and court-fencing lunge.

**[Phase3C-Astra playtest](game/README.md#play-phase3c-astra)** — Run `game/Builds/Phase3C-Astra/AIGC.exe` for the alternate forest with the Neon backdrop, new scenery and painted character shading. The standard Windows build still opens ForestEncounter.

**Current state** — The Windows build starts in [ForestEncounter](game/Assets/_Project/Scenes/ForestEncounter.unity), the Phase 3A blockout of the selected Neon V1 art direction. A hunter faces a cleaver goblin and a ledge archer on a misty forest road. Follow the [forest steps](game/README.md#play-forestencounter). Tab cycles to [CombatRoom](game/Assets/_Project/Scenes/CombatRoom.unity), the Unity 6.7 LTS combat graybox. There, practise a three-hit chain and a dodge, then fight a pursuer and a sentry separately and together. See the [controls and combat route](game/README.md#play-combatroom). [FirstRoom](game/Assets/_Project/Scenes/FirstRoom.unity) keeps the traversal route with five platforms and a return trip. The [flight experiment](experiments/flight/flight.html) is a separate browser prototype.

**[Phase3E-Stage playtest](game/README.md#play-phase3e-stage)** — Run `game/Builds/Phase3E-Stage/AIGC.exe` to start directly in the newest forest room. The heroine starts in the drawn [Illustrated (AI)](game/README.md#illustrated-look) look with a long mantle and a high ponytail, and both [goblins](game/README.md#illustrated-goblins) match it. It has a first version of the [hit feel](game/README.md#hit-stop) and new [run, stop and dodge moves](game/README.md#heroine-moves). **Esc > Hunter** switches to her two earlier looks.

## Known issues

Recorded on 2026-12-23 from the [character](docs/character-quality-study.md) and [level design](docs/level-design-study.md) studies. The first two are open. The third has a first version that waits for a playtest.

- **Model licence, if the game is ever released** — The heroine's mesh comes from Hunyuan3D-2mv. Its [licence](docs/character-quality-study.md#licence-problem-in-the-current-heroine) forbids using or distributing the output in the EU, the UK and South Korea. No release is planned, so this blocks nothing now. A worldwide release would need another model.
- **The archer shoots from off screen** — He starts aiming about 18 units away, while the player sees about 9 units to each side. [Sentry](game/Assets/_Project/Runtime/Combat/Sentry.cs) never checks whether he is visible, and both goblins wake together. See [what to fix on the forest road](docs/level-design-study.md#what-to-fix-in-the-current-forest-road).
- **Attacks feel weak** — Strikes used to reach full extension only as the hit window closed, and nothing froze on a hit. Now the blade arrives as the window opens, and a hit [stops both fighters](game/README.md#hit-stop) with a spark and a shake. The game has no sound at all yet, which is the largest part still missing. Being hit does not stop the action either.

**To try later: Microsoft TRELLIS.2.** This open image-to-3D model has an MIT licence without the regional limit. The official pipeline also uses NVIDIA's non-commercial nvdiffrast, which ComfyUI's native nodes avoid. It needs at least 24 GB of GPU memory, so it runs on Colab and not on the laptop. See the [model comparison](docs/character-modeling-ai.md#open-models-worth-testing-december-2026). Uploading her reference art and spending compute units need the user's approval first.

## Start here

1. Install Git and Git LFS. From the repository root, run the checks below. On a clone, run `git lfs pull` before opening assets.
2. Read [AGENTS.md](AGENTS.md) and the [latest handoff](docs/handoff.md). Codex, Claude Code and Google Antigravity (AGY) can each own a task through implementation, testing and handoff. For parallel tasks, agree on [file and scene ownership](AGENTS.md#parallel-work-and-scene-ownership) first.
3. Open `game/` in Unity Hub with the editor recorded in [ProjectVersion.txt](game/ProjectSettings/ProjectVersion.txt). Follow [the editor checks](game/README.md) before changing the scene.
4. Use Blender for source models. The initial workstation uses Blender 5.3.1. Google Flow with Veo is optional for cinematics. The game should build and run offline without an AI account or API key.

```sh
git lfs version
git lfs install --local
git status --short --branch
git lfs ls-files
git lfs fsck
```

## First playable slice

Aim for 10–20 minutes in a single region. These are design targets, subject to playtesting.

| Milestone | Build | Acceptance check |
| --- | --- | --- |
| First room | Placeholder character, platforms, follow camera, keyboard and gamepad input | Run, jump, land, turn and respawn at both ends of the room without depth drift or camera clipping. |
| Combat | One weapon, a three-hit chain, dodge and two enemy types | Hits register once per intended strike. A dodge avoids damage only during its active window. |
| Exploration | Five to eight connected rooms, one checkpoint, one boss and a traversal reward | A visible ledge starts out of reach. Win the fight, return with the new ability, reach the ledge and reload with progress intact. |
| Presentation | Replace placeholders, add hit feedback, sound and a short skippable sequence | The player regains control after watching or skipping. A missing video cannot block progression. |

Defer additional weapons, procedural maps and full voice acting until the return route is fun to play. The world, protagonist and title are open design decisions.

## Technical direction

- **Unity 6 LTS, C# and URP** — Start from a Universal 3D project. Keep gameplay on XY with 2D colliders. Put the rig and meshes under a visual child. Use depth for layered scenery and cinematic framing.
- **Input System, Cinemachine and Animator** — Sample input independently of physics. Keep movement, attack windows and damage in gameplay code. Use animation for presentation and test controller changes at different frame rates.
- **Blender** — Keep editable source files under `art/`. Export runtime assets to `game/Assets/_Project/`. Check scale, pivot, animation clips and materials in Unity before replacing a placeholder.
- **Timeline, VideoPlayer and Veo** — Use real-time sequences for interactive beats. For pre-rendered shots, start with an approved storyboard and reference renders. Record the source, prompt and selected take in the [asset manifest](docs/asset-manifest.md). Keep final game media in one tracked location.
- **Performance** — Target 1080p at 60 fps on a laptop RTX 4060 with 8 GB VRAM and 16 GB system RAM. Profile a Windows player build in a representative room. Record frame time and peak memory before changing the graphics budget. No cluster access is required.

### Image generation: Gemini comes out grey

Gemini (Nano Banana) pictures tend to be greyish, at least with default settings: dull colours, lifted blacks and little contrast. It showed in the castle sky, hall and gallery of December 2026, even with hex colours in the prompt. For the same [hall prompt](art/concepts/castle/backdrop-requests-2.md#i1b--grand-hall), the gold by GPT had twice the saturation (56 against 27 in CIELAB) and was lighter (50 against 34), and its black was darker (6 against 12). That is one comparison, not a benchmark.

- **In the prompt** — Ask for saturated colours, strong contrast and deep black, and give shares of the picture and hex values. Avoid words such as *matte*, *muted*, *soft* and *plain* unless grey is wanted.
- **Afterwards** — When the drawing is good, correct the colours locally before asking for a new picture. [grade_castle_art.py](tools/pipeline/grade_castle_art.py) gives Gemini pictures the gold, red and black of a chosen one. [build_castle_sky.py](tools/pipeline/build_castle_sky.py) recolours a sky.
- **Choosing the tool** — GPT gave the stronger colours, Gemini the larger files: 2986 against 1911 pixels for a 21:9 picture.

### Optional Blender renders on Google Colab

Consider Colab for Blender Cycles texture baking or short pre-rendered sequences. Keep [Workbench previews](art/blender/phase3b_opus_common.py), Unity rendering and Windows performance tests local. The [Phase 3D brief](art/concepts/royal-incognito/ANTIGRAVITY.md) keeps heroine assets local.

As of December 2026, eligible paid [Google AI Pro](https://support.google.com/googleone/answer/14534406?hl=en) accounts receive **200 Colab compute units (CU) per month**. [Colab](https://research.google.com/colaboratory/faq.html#g1-recurrence) adds them automatically each month based on when the benefit started. Trials are excluded. Divide remaining CU by the current total CU/hour to estimate runtime. At 4 CU/hour, 200 CU covers about 50 hours across sessions. GPU availability and session length vary.

1. Get approval before spending CU or uploading private assets. In a local `.ipynb`, use [Google's VS Code extension](https://marketplace.visualstudio.com/items?itemName=Google.colab) and choose **Select Kernel → Colab → New Colab Server**. Select a GPU and [check the rate in the status bar](https://github.com/googlecolab/colab-vscode/wiki/User-Guide).
2. Install a matching Linux build of Blender on the runtime. Upload a non-sensitive test scene with packed textures and a camera. With Blender on `PATH`, try one notebook cell such as `!blender -b /content/test.blend -E CYCLES -o /content/test-#### -F PNG -f 1 -- --cycles-device CUDA`.
3. Verify GPU use and compare the same frame on the local RTX 4060. Record CU per frame and total time including setup and transfers. Cloud performance is untested here. If Colab saves time or provides needed VRAM, render in short batches and copy outputs off the VM after each batch. Run `Colab: Remove Server` when done.

## Repository map

| Path | Purpose |
| --- | --- |
| [game/](game/README.md) | Unity project root and first-room setup |
| `art/{concepts,characters,environments,blender}/` | Concept sheets, character and environment sources, editable scenes |
| `video/{storyboards,prompts,references,final}/` | Shot plans, reproducible inputs and selected masters |
| `video/generated/` | Local takes, ignored by Git. Create on demand. |
| `tools/{blender,unity,pipeline}/` | Reusable offline scripts. Unity editor code that must compile belongs inside the project. |
| [docs/](docs/handoff.md) | Current handoff, design decisions and asset records |
| [experiments/flight/](experiments/flight/experiments.md) | Original HTML experiment, still, short video and Chinese exercise notes |

## Version control

Keep Unity source, settings, package manifests, lock files and matching `.meta` files in Git. [LFS rules](.gitattributes) cover models, images, layered artwork, audio and video. [Ignore rules](.gitignore) exclude caches, local builds, credentials, weights and unselected generations.

Before sharing a change, inspect `git diff --cached --stat`, `git diff --cached --check` and `git lfs status`. A local commit keeps LFS objects on the current machine. A remote backup needs an LFS-capable host and enough storage for every version pushed.
