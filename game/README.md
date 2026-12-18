# Unity project

Open this directory in Unity Hub. The project uses **Unity 6.7 LTS (6000.7.0f1)** and the 3D URP template. The [package manifest](Packages/manifest.json) includes URP, Input System, Cinemachine, Timeline and Test Framework. Keep [packages-lock.json](Packages/packages-lock.json) under version control.

## Open and verify

1. Sign in to Unity Hub, activate an eligible license and install the editor revision in [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt).
2. Add the existing `game/` folder from disk. Allow the first package restore and asset import to finish. Review any prompts and check the Console for compiler errors.
3. Open [FirstRoom](Assets/_Project/Scenes/FirstRoom.unity). The current scene contains a camera, directional light and global volume. It is the first scene in the shared build list.
4. Select **Tools > AIGC > Check Project**. The [editor check](Assets/_Project/Editor/ProjectChecks.cs) verifies the selected URP asset, renderer and enabled build scene references. On Windows the desktop quality preset should select `PC_RPAsset`.
5. Use Visible Meta Files and Force Text. Keep new gameplay assets under `Assets/_Project/`. Leave generated caches and builds out of Git.

For a batch check, close this project in the editor and run the following PowerShell commands from the repository root. Adjust the executable path for your installation.

```powershell
$editor = 'C:\Program Files\Unity 6000.7.0f1\Editor\Unity.exe'
$project = (Resolve-Path -LiteralPath 'game').Path
& $editor -batchmode -quit -projectPath $project -buildTarget Win64 -executeMethod AIGC.Editor.ProjectChecks.Run -logFile - | Out-Host
if ($LASTEXITCODE -ne 0) { throw "Unity exited with code $LASTEXITCODE" }
```

## Next milestone — first-room playtest

Use a simple 3D capsule as a visual child and a 2D collider on the player root. Add a floor, two platforms, a wall, a fall trigger and a spawn point. Give the camera a fixed side view with bounded follow.

- Move left and right. Stop against the wall without sliding into the background.
- Jump from each edge, land on both platforms and turn in midair.
- Fall below the room. Verify a single respawn, restored controls and a stable camera.
- Repeat with keyboard and gamepad when available. Record untested devices.
- Run Edit Mode and Play Mode tests in Test Runner as they are added. Build a Windows player under `game/Builds/` and repeat the route outside the editor.
