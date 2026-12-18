# Development handoff

**Phase 1 accepted** — The player tested FirstRoom with a physical keyboard and Xbox controller. Movement felt good on both and no errors were observed during play. Open `game/` with Unity 6000.7.0f1, then [FirstRoom](../game/Assets/_Project/Scenes/FirstRoom.unity). The local Windows build is `game/Builds/FirstRoom/FirstRoom.exe`. Builds and test logs are ignored.

**Changes** — [Runtime](../game/Assets/_Project/Runtime) contains the XY motor, timing rules, visual stride and gate signal. The Unity scene owns the five platforms, 2D collision, spawn, visual meshes and bounded Cinemachine follow. The project-wide Input System actions now include D-pad movement. See the [controls](../game/README.md#play-firstroom) and [asset record](asset-manifest.md).

**Evidence** — ProjectChecks passed with PC_RPAsset. All four Edit Mode tests and four Play Mode tests passed. The route uses simulated keyboard input outbound at a 30 Hz frame step and gamepad input returning at 120 Hz. Other tests cover late and buffered jumps, turning after respawn and camera recovery from a distant fall. Results are in `game/Logs/EditMode.xml` and `game/Logs/Warp.xml`. The non-development Windows x64 build launched and displayed the room.

**Windows tests** — All four route tests also passed in a separate standalone test player (`game/Logs/WindowsRoute.xml`). The editor logged JobTempAlloc warnings on shutdown after that run. The release build log did not show them. The pinned editor may reserialize URP and multiplayer defaults during builds. Inspect them separately.

**Next milestone** — [Phase 2 combat and a 60 FPS cap](phase-2-start.md). Preserve the accepted movement feel. First verify that a single melee swing damages a target only once even when it overlaps for several physics steps.
