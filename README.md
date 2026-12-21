# AIGC · 2.5D Metroidvania

An original side-scrolling action game for Windows. The player explores connected rooms, defeats a boss, earns a movement ability and returns to reach a place they saw earlier. Characters and environments are 3D. Movement and combat stay on a 2D plane.

**[Phase3C-Astra playtest](game/README.md#play-phase3c-astra)** — Run `game/Builds/Phase3C-Astra/AIGC.exe` for the alternate forest with the Neon backdrop, new scenery and painted character shading. The standard Windows build still opens ForestEncounter.

**Current state** — The Windows build starts in [ForestEncounter](game/Assets/_Project/Scenes/ForestEncounter.unity), the Phase 3A blockout of the selected Neon V1 art direction. A hunter faces a cleaver goblin and a ledge archer on a misty forest road. Follow the [forest steps](game/README.md#play-forestencounter). Tab cycles to [CombatRoom](game/Assets/_Project/Scenes/CombatRoom.unity), the Unity 6.7 LTS combat graybox. There, practise a three-hit chain and a dodge, then fight a pursuer and a sentry separately and together. See the [controls and combat route](game/README.md#play-combatroom). [FirstRoom](game/Assets/_Project/Scenes/FirstRoom.unity) keeps the traversal route with five platforms and a return trip. The [flight experiment](experiments/flight/flight.html) is a separate browser prototype.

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
