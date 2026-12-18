# Development handoff

**Current milestone** — Unity project initialization is complete. The next milestone is a playable graybox room.

**Available** — Open `game/` in Unity Hub with 6000.7.0f1. The 3D URP project includes Input System, Cinemachine, Timeline and Test Framework. The first enabled scene, `Assets/_Project/Scenes/FirstRoom.unity`, contains the template camera, light and volume. Blender 5.3.1 is installed on the initial workstation.

**Verified** — Unity CLI strict project verification passed. All 47 direct dependencies match the lock file. Two Windows batch-mode runs compiled and passed [ProjectChecks](../game/Assets/_Project/Editor/ProjectChecks.cs) with `PC_RPAsset` and FirstRoom. Reopening after removing the temporary template left the 54 files under Assets, Packages and ProjectSettings unchanged. Blender started in background mode and the FBX export operator was available.

**Local caveats** — Unity resolved the license entitlement after client validation and token refresh messages. The CLI reported pending editor terms. Review any prompts on first interactive launch. Package Manager logged missing fingerprints for built-in modules, disabling change detection for those modules. Dependency resolution and editor verification succeeded. Interactive Play Mode, Windows player builds and a Blender-to-Unity asset round trip are untested.

**Next action** — Follow the [first-room playtest](../game/README.md). Add placeholder geometry, a 2D player motor with a 3D visual child, bounded camera follow and respawn. Verify movement on keyboard and available controllers before adding combat.
