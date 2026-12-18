# Unity project setup

This directory will be the Unity project root. A working project contains `Assets/`, `Packages/` and `ProjectSettings/`. The initial commit reserves the location and contains no Unity-generated files.

## Create the project once

1. Check for `ProjectSettings/ProjectVersion.txt`. If present, use the recorded editor version and open this directory in Unity Hub. Skip creation.
2. Otherwise, install a supported Unity 6 LTS editor in Hub. Create a **Universal 3D** project in a fresh temporary folder outside this checkout. This avoids overwriting the existing setup notes.
3. Close Unity. Copy only the generated `Assets/`, `Packages/` and `ProjectSettings/` directories here, including all metadata. Stop if any destination already contains project files. Add this directory to Hub and reopen it.
4. Verify Visible Meta Files and Force Text serialization. Use Package Manager to check Input System, Cinemachine and Test Framework. Keep the generated package manifest and lock file.
5. Create `Assets/_Project/` in Unity. Add `Scenes/`, `Scripts/`, `Prefabs/` and `Tests/` as needed. Save the first scene as `Assets/_Project/Scenes/FirstRoom.unity`. Add it to the Windows build profile.
6. Reopen the project and check the Console. Review source and metadata together. Confirm that `Library/`, `Temp/`, logs and builds are ignored.

## First-room playtest

Use a simple 3D capsule as a visual child and a 2D collider on the player root. Add a floor, two platforms, a wall, a fall trigger and a spawn point. Give the camera a fixed side view with bounded follow.

- Move left and right. Stop against the wall without sliding into the background.
- Jump from each edge, land on both platforms and turn in midair.
- Fall below the room. Verify a single respawn, restored controls and a stable camera.
- Repeat with keyboard and gamepad when available. Record untested devices.
- Run Edit Mode and Play Mode tests in Test Runner as they are added. Build a Windows player under `game/Builds/` and repeat the route outside the editor.
