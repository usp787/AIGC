# Development handoff

**Phase 2 combat playtested.** The player found the combat prototype satisfactory. The Windows build `game/Builds/Phase2/AIGC.exe` starts in [CombatRoom](../game/Assets/_Project/Scenes/CombatRoom.unity). The route runs from a training dummy to a pursuer, then a sentry, then both together. Tab or R3 switches to FirstRoom. Esc or Menu quits. Phase 1 movement values are unchanged. Open `game/` with Unity 6000.7.0f1. Controls, route and tunable rules are in the [game README](../game/README.md#play-combatroom). Builds and logs are ignored by Git.

**Changes**

- The [combat runtime](../game/Assets/_Project/Runtime/Combat) holds elapsed-time rules for the chain (`ComboChain`) and dodge (`DodgeRules`). It also has `Health`, `Hurtbox` and `HitQuery` with per-strike deduplication, `PlayerCombat`, the pursuer, sentry, projectile and dummy, encounters, barriers, room state and the HUD.
- [PlayerMotor](../game/Assets/_Project/Runtime/PlayerMotor.cs) has new hooks for facing, a gravity-free dash, input lock, knockback and warp. Run, jump, coyote time, the jump buffer and respawn behave as before when no hook is used. `JumpWindow.Age` keeps the buffer running during a dash or stun.
- [GameStartup](../game/Assets/_Project/Runtime/GameStartup.cs) sets `vSyncCount = 0` and `targetFrameRate = 60`. It also creates the persistent retry, room-switch and quit controls and the [frame probe](../game/Assets/_Project/Runtime/FramePacingProbe.cs), which provides the F3 overlay and the `-benchmark` mode.
- Input: Attack gains J. New actions are Dodge (K, B), Retry (R, View), SwitchRoom (Tab, R3) and Quit (Esc, Menu). B moved off the unused Crouch action.
- Layers 6–8 are Player, Enemy and Hurtbox. Hurtbox collides with nothing. Player and Enemy bodies pass through each other.
- [CombatRoomBuilder](../game/Assets/_Project/Editor/CombatRoomBuilder.cs) generates the scene from a copy of FirstRoom, plus four [prefabs](../game/Assets/_Project/Prefabs) and five materials. [WindowsBuild](../game/Assets/_Project/Editor/WindowsBuild.cs) builds the player. The build order is CombatRoom, then FirstRoom.

**Evidence** (simulated input only)

- Edit Mode tests: 25 of 25 passed (`game/Logs/CombatEditMode.xml`). Play Mode tests: 25 of 25 passed, including the four FirstRoom route tests (`game/Logs/CombatPlayMode.xml`). ProjectChecks passed.
- Combat tests drive keyboard and gamepad devices at simulated 30, 60 and 144 FPS frame steps. They cover:
  - one hit from two hurtboxes overlapping for five physics steps;
  - one queued follow-up per window, no repeat while attack is held, and resets on timeout, dodge and hit;
  - the dodge's invulnerability boundary, distance, wall stop, cooldown and air limit;
  - the pursuer's windup before its swing, and the sentry's telegraph, hit and dodge-through;
  - room completion, and room resets after automatic and manual retry.
- Frame pacing used the release build, fullscreen window at 1920×1080 on a 165 Hz display, with an RTX 4060 Laptop GPU and D3D12. The window kept focus. After a 5 s warm-up, it recorded 20 s of bot-driven combat in the last arena (52 strikes, 9 dodges, 7 shots): average 59.9 FPS, p95 16.77 ms, p99 16.91 ms, max 18.25 ms, no frames over 20 ms. The cap is configured at 60 FPS, and this run held it. See `game/Logs/FramePacing.txt`.

**Open issues**

- Device coverage for the combat playtest was not recorded. Timings and difficulty are first-pass defaults. There is no audio or hit-stop yet.
- Use the saved rooms for regression checks. [Combat room regeneration](../game/README.md#combat-room-regeneration) overwrites scene and prefab edits and resets the build list. Normal player builds do not invoke it.
- Unity builds reserialize the URP, graphics and multiplayer settings and add `ProjectSettings/Packages/com.unity.dedicated-server/`. Those changes are format-only and were restored to keep this diff focused. Physics2DSettings and TagManager are in the newer format because they had to change.
- The unused template actions Previous and Next still share D-pad left and right with Move.

**Next review** — Use the [art demo prompt](art-start.md) and [world outline](worldview.md) for independent visual proposals. Compare the hunter, village, forest encounter and castle reveal at gameplay scale before expanding the story. Keep each pass in its own local scratch folder. No direction has been selected yet.

**Later integration** — The proposed slice connects the border village and forest at their horizontal edges. Follow the [collaboration rules](../AGENTS.md#parallel-work-and-scene-ownership). Test a round trip with correct entry points, camera bounds and retained state. Preserve the two test rooms and check the benchmark entry point before changing the startup scene. [FramePacingProbe](../game/Assets/_Project/Runtime/FramePacingProbe.cs) currently expects CombatRoom at startup.
