# Unity project

Open this directory in Unity Hub. The project uses **Unity 6.7 LTS (6000.7.0f1)** and the 3D URP template. The [package manifest](Packages/manifest.json) includes URP, Input System, Cinemachine, Timeline and Test Framework. Keep [packages-lock.json](Packages/packages-lock.json) under version control.

## Open and verify

1. Sign in to Unity Hub, activate an eligible license and install the editor revision in [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt).
2. Add the existing `game/` folder from disk. Allow the first package restore and asset import to finish. Review any prompts and check the Console for compiler errors.
3. Open [FirstRoom](Assets/_Project/Scenes/FirstRoom.unity), the first scene in the shared build list. Press Play and focus the Game view.
4. Select **Tools > AIGC > Check Project**. The [editor check](Assets/_Project/Editor/ProjectChecks.cs) verifies the selected URP asset, renderer and enabled build scene references. On Windows the desktop quality preset should select `PC_RPAsset`.
5. Use Visible Meta Files and Force Text. Keep new gameplay assets under `Assets/_Project/`. Leave generated caches and builds out of Git.

For a batch check, close this project in the editor and run the following PowerShell commands from the repository root. Adjust the executable path for your installation.

```powershell
$editor = 'C:\Program Files\Unity 6000.7.0f1\Editor\Unity.exe'
$project = (Resolve-Path -LiteralPath 'game').Path
& $editor -batchmode -quit -projectPath $project -buildTarget Win64 -executeMethod AIGC.Editor.ProjectChecks.Run -logFile - | Out-Host
if ($LASTEXITCODE -ne 0) { throw "Unity exited with code $LASTEXITCODE" }
```

## Play FirstRoom

In the editor, press Play. For a standalone copy, use **File > Build Profiles** to build Windows x64 into `Builds/FirstRoom/`. Launch `FirstRoom.exe` next to its data folder. Use Alt+F4 to exit.

| Action | Keyboard | Gamepad |
| --- | --- | --- |
| Run or turn in midair | A / D or left / right arrows | Left stick or D-pad |
| Jump once | Space | South face button (A / Cross) |

Follow the chevrons to the right. Jump near the sign, then around the middle of each raised platform. Release the direction early to shorten a landing. The gate lights up with a check mark when reached. It stays lit until the scene reloads. Turn around and return to the left wall.

- Run against both walls and confirm the camera stops at the room edges. The courier should stay on Z = 0.
- Step just off a ledge and jump within 100 ms. Press jump up to 120 ms before landing to jump again on contact. Holding jump must not repeat it.
- Fall into a gap at either end. Expect one return to the left spawn with no camera sweep. Jump immediately after landing.

Tune speed, acceleration and jump timing on `FirstRoom/Courier` in [PlayerMotor](Assets/_Project/Runtime/PlayerMotor.cs). Physics uses a 2D capsule and frictionless contact material. The visual child handles facing and stride. The side camera uses Cinemachine Follow and Confiner 2D with a trigger volume separate from the fall zone.

Run **Window > General > Test Runner** for [Edit Mode timing tests](Assets/_Project/Tests/EditMode) and [Play Mode route tests](Assets/_Project/Tests/PlayMode). The latter use simulated input devices and controlled time steps. Repeat the route with physical devices to judge responsiveness.
