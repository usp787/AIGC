# Development instructions

## Equal responsibility

Codex, Claude Code and Google Antigravity (AGY) have the same role. Any one can plan, implement, edit assets, test, review, document and hand off a task. No tool is the default reviewer or required to approve another tool's work. Use the current operator's instructions and permissions. Switching tools does not grant new access.

## Resume work

1. Read [README.md](README.md) and [docs/handoff.md](docs/handoff.md). Check the current request against the actual checkout.
2. Run `git status --short --branch`, `git log -1 --oneline`, `git diff --stat` and `git diff --cached --stat`. Inspect relevant untracked files too. Preserve work left by the user or another agent.
3. Pick one testable change. Identify the files and acceptance check before editing. If collaborators are active, agree on ownership of shared scenes, prefabs, package settings and binary files first.
4. Keep the repository usable from any of the three tools. Store durable instructions here. Keep credentials, personal preferences and private conversation history outside tracked files.

## Parallel work and scene ownership

- Split work by deliverable and file path. Agree on an owner for each shared file and one Unity integrator per checkout. Record active assignments, affected paths and the next integration check in the handoff when work overlaps. Release ownership at handoff. Roles can change between tasks.
- Only the integrator opens Unity or runs Unity batch jobs in that checkout. Coordinate edits to scenes, prefabs, materials, input actions, build settings, packages and their metadata. Review a generator's entire write set before running it. Use separate checkouts for simultaneous Unity work.
- Art contributors can work in separate folders under `art/` while gameplay work proceeds. Agree on scale, pivot, facing, gameplay camera framing and collision boundaries before integration. Hand off selected sources, exports and provenance to the integrator, who imports them into Unity and checks them in the target room.

### Rooms and reusable assets

- Keep each playable area's layout, entrances, spawn points, camera bounds and encounter placement editable in its own scene. Share behavior through scripts, prefabs and configuration. Keep replaceable visuals under child objects or separate art prefabs so art changes preserve gameplay geometry.
- Link exits to an explicit destination and entry point. Keep state that must survive a transition outside the unloaded scene. Verify travel in both directions, correct spawn and camera placement, no immediate bounce back, and the intended state after retry.
- Treat checked-in scenes and prefabs as editable sources by default. One-time scaffolding may seed a new scene. Keep repeatable generators confined to explicitly designated outputs. Preserve authored content, asset GUIDs, unrelated build entries and project settings. Check the diff after generation and verify a second run leaves unrelated assets untouched.
- **Phase 2 exception** — Keep `FirstRoom` and `CombatRoom` as traversal and combat test rooms. Use their saved scenes for play, tests and player builds. Reserve [Rebuild Combat Room](game/README.md#combat-room-regeneration) for an explicit graybox reset. Before reusing the generator for new areas, isolate its outputs and preserve the build list.

## Implementation

- Use English for new development documentation, source identifiers and comments. Preserve existing experiment notes and player-facing localization.
- Keep movement, hit detection, damage and progression testable without finished art. Use XY for gameplay and keep 3D visuals on a child transform. Avoid driving gameplay displacement from root motion.
- Put runtime content in `game/Assets/_Project/`. Keep editor scripts in an `Editor/` folder or editor-only assembly. Keep test code out of player builds.
- Preserve Unity GUIDs. Move imported assets with their `.meta` files, preferably in the editor. Let Unity create metadata and serialize scenes. Inspect unexpected importer, scene and package changes before staging.
- Check the pinned editor and package versions before opening a project. Keep upgrades separate from unrelated features. Use placeholders where artwork is unavailable.
- Use original or appropriately licensed assets. Record provenance and reuse limits in [docs/asset-manifest.md](docs/asset-manifest.md). Keep editable sources and selected outputs. Exclude local renders, model weights, credentials and unlicensed redistributables.
- Use local tools by default. Uploading private assets, spending generation credits, publishing a build or pushing a remote requires user authorization. Only use university computing resources for confirmed eligible work within the approved scope.

## Verify the change

- **Gameplay** — Use Edit Mode tests for rules and Play Mode tests for interactions. Check the changed behavior, its failure case and recovery. For input or camera work, play through the affected room on available devices.
- **Art and video** — Check import scale, materials, animation and references in the target scene. Test play, skip and fallback for cinematics. Keep raw takes under `video/generated/`.
- **Repository** — Review the actual diff and staged paths. Run `git diff --check` and `git diff --cached --check`. For changes to LFS files or rules, check `git lfs status`, inspect staged pointers and run `git lfs fsck` after committing.
- Report which checks ran and what remains untested. When Unity is unavailable, distinguish source inspection from an editor test or player build.

## Hand off across tools

At a milestone or before switching tools, refresh [docs/handoff.md](docs/handoff.md) with the current objective, completed changes, affected paths, evidence, blockers and the next concrete check. Keep it short enough to resume without the previous chat. Avoid duplicating a commit ID that Git can supply.

If quota runs low, save a coherent worktree and record unfinished work early. Stage only intended files. Respect the user's commit and publishing instructions. Never discard someone else's changes to make a handoff look clean.
