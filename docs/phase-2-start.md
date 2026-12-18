# Phase 2 — Playable combat and a 60 FPS cap

Implement Phase 2 in this Unity project and deliver a local Windows x64 build I can play. Read `AGENTS.md`, `README.md`, `docs/handoff.md` and `game/README.md` first. Inspect the checkout and follow the repository checks. Give me a short plan, then proceed through implementation and verification. Leave staging, commits and pushes to me.

## Keep the movement baseline

I tested Phase 1 with a keyboard and an Xbox controller. Both felt good and I saw no errors. Preserve the current movement, air control, 100 ms coyote time, 120 ms jump buffer, camera and respawn behavior. Keep gameplay and collision on XY with 3D visuals on child transforms. Use the pinned Unity editor and existing packages.

## Build a repeatable encounter

Give me enough flat ground to learn the controls, fight each enemy separately, then fight both together. A small separate combat room is a good default. Keep FirstRoom playable and its traversal tests intact. Make the encounter easy to launch and retry in the Windows build. Use simple original geometry and clear visual cues.

1. Start with one melee strike and a stationary target. Give the strike startup, active and recovery periods. Each target can take damage once per strike, even with multiple hurtboxes or several overlapping physics steps. Verify this before adding combos.
2. Add a three-hit chain. Each fresh press can queue one follow-up during a defined window. Holding attack must not repeat. Reset the chain on timeout, interruption or death. Give the finisher a distinct visual and stronger knockback.
3. Add a short directional dodge, defaulting to facing when idle. Define its invulnerability and recovery windows. Respect walls, prevent unlimited chaining and make the interaction with normal movement explicit.
4. Add two readable enemies. Suggested defaults are a melee pursuer with a telegraphed swing and a ranged sentry with a visible, avoidable projectile. Show health, hits, defeat and room completion. A retry should reset health, enemies, projectiles and pending actions.

Reuse the existing Input System actions. Keep Space and Xbox A for jump. Keep Xbox X, Enter and left click for Attack and add J for keyboard play. Suggested Dodge bindings are K and Xbox B. Check for conflicts. Keep timings and damage easy to tune. Use elapsed time for gameplay windows and keep hit detection independent of animation.

## Cap the Windows player at 60 FPS

Use a single startup configuration. Check the active quality preset first. The current PC preset already has `vSyncCount = 0`. Set `Application.targetFrameRate = 60` and ensure the cap works on high-refresh displays. Keep the existing 0.02 s physics timestep. Measure actual frame pacing in a focused Windows build at 1080p during combat after warm-up. Report the average FPS, 95th-percentile frame time and any missed target. Distinguish the configured cap from measured performance.

## Verify and hand off

Run the existing tests plus focused Edit Mode and Play Mode tests for hit deduplication, combo timing, dodge boundaries, damage, death and retry. Check both input schemes and verify combat timing at different simulated frame rates. Distinguish simulated input from physical playtests. Batch related Unity checks to keep iteration costs low.

Build under `game/Builds/`, update the controls and handoff, and record any new assets. Report the executable path, a short playtest route, test results, frame measurements and unresolved issues. Defer bosses, progression, additional weapons and final art.
