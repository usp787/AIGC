# Unity project

Open this directory in Unity Hub. The project uses **Unity 6.7 LTS (6000.7.0f1)** and the 3D URP template. The [package manifest](Packages/manifest.json) includes URP, Input System, Cinemachine, Timeline and Test Framework. Keep [packages-lock.json](Packages/packages-lock.json) under version control.

## Open and verify

1. Sign in to Unity Hub, activate an eligible license and install the editor revision in [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt).
2. Add the existing `game/` folder from disk. Allow the first package restore and asset import to finish. Review any prompts and check the Console for compiler errors.
3. Open [ForestEncounter](Assets/_Project/Scenes/ForestEncounter.unity), the first scene in the shared build list, [CombatRoom](Assets/_Project/Scenes/CombatRoom.unity) or [FirstRoom](Assets/_Project/Scenes/FirstRoom.unity). Press Play and focus the Game view.
4. Select **Tools > AIGC > Check Project**. The [editor check](Assets/_Project/Editor/ProjectChecks.cs) verifies the selected URP asset, renderer, enabled build scene references and combat physics layers. On Windows the desktop quality preset should select `PC_RPAsset`.
5. Use Visible Meta Files and Force Text. Keep new gameplay assets under `Assets/_Project/`. Leave generated caches and builds out of Git.

For a batch check, close this project in the editor and run the following PowerShell commands from the repository root. Adjust the executable path for your installation.

```powershell
$editor = 'C:\Program Files\Unity 6000.7.0f1\Editor\Unity.exe'
$project = (Resolve-Path -LiteralPath 'game').Path
& $editor -batchmode -quit -projectPath $project -buildTarget Win64 -executeMethod AIGC.Editor.ProjectChecks.Run -logFile - | Out-Host
if ($LASTEXITCODE -ne 0) { throw "Unity exited with code $LASTEXITCODE" }
```

## Play CombatRoom

The Phase 2 Windows build `Builds/Phase2/AIGC.exe` starts in [CombatRoom](Assets/_Project/Scenes/CombatRoom.unity). Later builds start in the forest. Press Tab or R3 once to reach CombatRoom. In the editor, open the scene and press Play. Rebuild the player with **Tools > AIGC > Build Windows Player**.

**Window and pause** — The player starts in borderless fullscreen at the display's native resolution, even if it was last closed in a window. Screen arguments such as `-screen-fullscreen 0` still win. Esc or Start pauses and opens a menu. Choose Windowed, Fullscreen, Hunter or Quit with the arrow keys or D-pad and Enter or A, or with the mouse. Esc, Start or B resumes. Windowed mode is the largest standard 16:9 window that fits the display. While the menu is open, time stops and gameplay keys do nothing. [PauseMenu](Assets/_Project/Runtime/PauseMenu.cs) and [DisplayModes](Assets/_Project/Runtime/DisplayModes.cs) implement this. In the editor, the window options only close the menu, and Quit leaves Play Mode. Hunter appears only in a room whose hunter has more than one look, which are the forest rooms. It switches the look and keeps the menu open.

| Action | Keyboard | Gamepad |
| --- | --- | --- |
| Run or turn | A / D or left / right arrows | Left stick or D-pad |
| Jump | Space | South (A / Cross) |
| Attack | J, Enter or left click | West (X / Square) |
| Dodge | K | East (B / Circle) |
| Interact, where a prompt shows | F | East (B / Circle) |
| Retry the room | R | Select (View) |
| Switch room | Tab | Right stick press (R3) |
| Pause menu: Windowed, Fullscreen, Hunter (forest), Quit | Esc | Start (Menu) |
| Frame-time overlay | F3 | |

1. **Training** — Strike the dummy. One press makes one strike. Press again during a swing to queue the next hit, up to a three-hit chain. The amber finisher deals double damage and knocks harder. The dummy refills after 1.5 s without hits.
2. **Arena 1** — A pursuer walks in, stops and raises an orange, flashing blade for 0.5 s, then swings. Dodge through it or step back, then punish the 0.6 s recovery. The finisher staggers it.
3. **Arena 2** — A sentry's lens grows and flashes for 0.75 s before each slow shot at chest height. Jump over it, dodge through it or strike it.
4. **Arena 3** — Both enemies together. Clearing it lights the exit and shows ROOM CLEAR.

Each barrier opens once its arena is clear. Defeat retries after 1.6 s. A retry reloads the room, which resets health, enemies, projectiles and pending input.

### Combat rules

Tune these in the inspector. Hit detection uses Physics2D box queries in `FixedUpdate` against trigger colliders on the `Hurtbox` layer, which collides with nothing. Animation never moves a hitbox.

- **Strikes** ([PlayerCombat](Assets/_Project/Runtime/Combat/PlayerCombat.cs) on `CombatRoom/Courier`) — Startup, active and recovery are 60, 100 and 180 ms for hits one and two, and 100, 120 and 300 ms for the finisher. Damage is 1, 1 and 2. From the active period until recovery ends, one more press queues the next hit. It starts 200 ms after the current one. Other presses in that window, during startup and during the finisher are ignored. After an unqueued hit, the chain continues for 250 ms. Timeout, a dodge, a hit taken or defeat resets it. Running and jumping continue. Facing locks until the active period ends.
- **Once per strike** — Each strike damages a target once, however many of its hurtboxes or physics steps overlap. An invulnerable target is not recorded, so a later step of the same strike can still hit it.
- **Dodge** — 14 units/s for 200 ms toward the held direction or facing. Invulnerable for the first 160 ms. Recovery lasts 120 ms, during which the courier can run and jump but not attack or dodge. A dodge has a 450 ms cooldown and one use per airborne period. Gravity, running and jumping pause during the motion. A jump press stays in the normal 120 ms buffer. Walls stop the dodge, and it exits at no more than run speed.
- **Taking hits** — The courier has 5 health. A hit causes 0.22 s of stun with knockback, then 0.6 s of blinking invulnerability.
- **Enemies** — The [prefabs](Assets/_Project/Prefabs) hold the values. Pursuer: 6 health, 0.5 s windup, 1 damage, 0.6 s recovery. Sentry: 4 health, 0.75 s aim, 1.25 s cooldown, 7 units/s shots. Player and enemy bodies pass through each other. Damage comes only from swings and shots.

### Hit stop

A strike that lands stops the courier and the target together, for 60 ms on hits one and two and 120 ms on the finisher (`strikeFreeze` and `finisherFreeze` on PlayerCombat; 0 turns it off). The combo clock, movement, knockback and poses wait. The game clock, other enemies and shots go on. Presses still count, a dodge breaks out, and being hit ends the stop. A jump keeps its speed. A miss does not stop. Damage and the windows above are unchanged, but a hit makes the chain longer by the stop.

### Combat room regeneration

For normal work, open the saved scenes, run Test Runner or use **Tools > AIGC > Build Windows Player**. [WindowsBuild](Assets/_Project/Editor/WindowsBuild.cs) reads the enabled scenes without regenerating them.

**Tools > AIGC > Rebuild Combat Room** is a destructive Phase 2 reset. [CombatRoomBuilder](Assets/_Project/Editor/CombatRoomBuilder.cs) copies FirstRoom over CombatRoom, rewrites the Projectile, TargetDummy, Pursuer and Sentry prefabs, sets five material colors, configures physics layers and replaces the entire build list with CombatRoom and FirstRoom. That drops ForestEncounter from the build list and makes CombatRoom the startup scene again. Put the forest back first in the list afterwards. The batch entry point `BuildAndCheck` runs the same reset.

Only run a deliberate reset after preserving affected work and coordinating with the owners of shared assets. Inspect the resulting diff and build list, then run ProjectChecks and both rooms' tests. Follow the [scene ownership rules](../AGENTS.md#rooms-and-reusable-assets) for new areas.

### Frame rate

[GameStartup](Assets/_Project/Runtime/GameStartup.cs) is the single startup configuration. In every scene it sets `vSyncCount = 0` and `targetFrameRate = 60`, so the cap holds on high-refresh displays. Physics keeps its 0.02 s step with interpolated bodies. F3 shows recent frame times. To measure combat frame pacing, run the benchmark from the repository root. It loads CombatRoom whatever the startup scene is. Then it runs 5 s of warm-up and 20 s of combat in the last arena with a virtual gamepad, writes the report and quits. Keep the 5 s warm-up. A shorter one can catch a stall of about 2 s just after startup. The Phase 2 build shows the same stall.

```powershell
& 'game\Builds\Phase2\AIGC.exe' -screen-fullscreen 1 -screen-width 1920 -screen-height 1080 -benchmark -benchmark-out "$PWD\game\Logs\FramePacing.txt"
```

## Play Phase4C-Castle

Run `Builds/Phase4C-Castle/AIGC.exe` on Windows, keeping its data folder and DLLs beside it. It starts in the [village](#play-phase4a-village). Go through the gate, along the [forest road](#play-phase3e-stage) and across the [fallen trees](#play-phase4b-fallentrees). The far end of the gully leads to the castle by way of the shrine and the overlook. Tab also reaches the six castle rooms directly. The [controls](#play-combatroom) are the usual ones.

- **[WaysideShrine](Assets/_Project/Scenes/WaysideShrine.unity)** — The last quiet place of the forest, 30 units wide and without enemies. The castle shows for the first time, small and far away, with a red glow behind it. In front of the shrine, F or B brings the camera closer and lights its candles one after another. They burn until the room is loaded again. The niche is empty, because its figure is a later reward.
- **[CastleOverlook](Assets/_Project/Scenes/CastleOverlook.unity)** — A stone bridge that is cut off in mid-air, 50 units, also without enemies. At its end, F or B draws the camera back until the whole castle is in the picture. The way on leads over a fallen piece and three hanging stones to the rest of the bridge, which hangs at the right end and is the only way to the castle. The gaps are 2.5 to 3.3 units, so a plain jump is enough. A fall costs time, not health: the path along the cliff catches her and leads nowhere but back up over the stump.
- **[GreatGate](Assets/_Project/Scenes/GreatGate.unity)** — A terrace of 47 units under the burning sky, with one gate of 21 units in the middle. The camera follows her as in the forest, so the gate towers out of the picture.
- **Opening the gate** — F, or B on a gamepad. She turns to the gate and waits, the camera draws back until all of it is in the picture, the leaves swing inward, and she walks into the dark by herself. The gate is closed again on every visit, also after a retry.
- **[GrandHall](Assets/_Project/Scenes/GrandHall.unity)** — She arrives at the left end. Walking out there leads back to the gate without a key, and walking out at the right end leads to the long gallery. The stairs, the upper gallery and the doors are painted and do not work yet.
- **The saint** — In front of the damaged statue, whose raised hand is empty, F or B lets the camera rise from its foot until the whole statue is in the picture. The same key ends it at any time. Once the camera has arrived, a step is enough. Talking and reactions come later.
- **[LongGallery](Assets/_Project/Scenes/LongGallery.unity)** — Three screens of tall windows, with the burning sky behind them and its light on the carpet. Suits of armour stand in the niches. They are pictures. The niche in the middle is empty and waits for one that moves.
- **[CastleChapel](Assets/_Project/Scenes/CastleChapel.unity)** — The last room for now, one and a half screens. A round window of nearly seven units throws its picture onto the black floor. In front of the altar, F or B lets the camera rise to the window, and the light swells. The key or a step ends it, as at the saint. The way back is on the left.
- **Not there yet** — Enemies and sound. Nothing is saved at the shrine, and it does not heal. The gallery and the chapel hold no reward.

### Castle camera and gate size

Both are meant to be changed by hand. Open the scene of the room and select its `Side camera`, for example `GreatGate/Side camera`. Its [Reveal Camera](Assets/_Project/Runtime/RevealCamera.cs) has a usual framing and one that shows the gate, the statue, the shrine, the castle or the chapel window. The gallery has nothing to show, so both are the same there. Outside Play Mode, drag **Preview** to see every moment of the way between them. The picture follows each change at once. The game ignores Preview, but set it back to 0 before saving, because a test checks that.

| Value | Meaning | Shrine | Overlook | Gate | Hall | Chapel |
| --- | --- | --- | --- | --- | --- | --- |
| Usual, Shown: Distance | Metres to the lane. Larger shows more and makes her smaller. | 20, 9 | 20, 42 | 20, 47 | 20, 19 | 20, 17 |
| Usual, Shown: Pitch | Degrees the camera looks down. A negative value looks up. | 5, 2.5 | 5, 0 | 5, 2 | 4.5, -4.5 | 4, -3.5 |
| Usual, Shown: Ground | Height of the lane in the picture, as a share from below | 0.24, 0.05 | 0.17, 0.15 | 0.145, 0.105 | 0.165, 0.01 | 0.15, 0.05 |
| Through | A framing on the way, close to the foot of the statue, from where the picture rises | none | none | none | 12, 3, 0.1 | 12, 3, 0.1 |
| Through At | Share of the time in which the picture gets there. 0 goes straight to Shown. | 0 | 0 | 0 | 0.3 | 0.3 |
| Reveal Time, Return Time | Seconds of the way there and back | 1.6, 1 | 2.4, 1.2 | 2.2, 1 | 3.4, 1.2 | 3.6, 1.2 |
| Centre | How far the picture leaves her for the middle of what it shows | 1 | 1 | 0.95 | 1 | 1 |

In the overlook the camera also follows her down to the path and back up (`Follow Height`). `Heights` are the lowest and highest ground it follows, `Height Time` is how softly, and `Drop` keeps her in the picture in a long fall. The highest is the road, so the picture does not hop along over the stones. In the other rooms this is off.

The leaves of the gate start to move after `Pause` on `GreatGate/Great gate`, 1.4 s. For another size of the gate, change `GateSize` in [GreatGateRoom.cs](Assets/_Project/Editor/GreatGateRoom.cs) and rebuild the room, because the leaves, lanterns and lamps have to grow with it. The size of the saint is `SaintScale` in [GrandHall.cs](Assets/_Project/Editor/GrandHall.cs), in pixels per metre, so a smaller number makes her larger.

The light of the chapel window is on `CastleChapel/Scenery/Window`: `Rest` and `Shown` are its strength before and during the look at it, `Breath` and `Period` its slow swell. The colours of the glass are on `Rose window.mat`, and those on the floor on `Rose light.mat`. `Speed` and `Depth` move the fire behind the glass. Keep them alike in both materials, or the floor no longer follows the window.

### How the castle rooms are built

The rooms are pictures at real depths, like the village. [build_castle_rooms.py](../tools/pipeline/build_castle_rooms.py) cuts them out of the castle images and writes [measures.json](Assets/_Project/Castle/measures.json), which tells the builders where lanterns, candles and axes are. [CastleKit](Assets/_Project/Editor/CastleKit.cs) holds what the castle builders share, [CastleInterior](Assets/_Project/Editor/CastleInterior.cs) what the hall, the gallery and the chapel share, such as floor, chandeliers and columns, [ForestKit](Assets/_Project/Editor/ForestKit.cs) the ground, trees and plants of the forest rooms, and [RoomKit](Assets/_Project/Editor/RoomKit.cs) the player, camera, entries and exits of both. Generated materials and meshes are in [Castle/Generated](Assets/_Project/Castle/Generated).

- **Sky** — [ThermalSky.shader](Assets/_Project/Castle/Shaders/ThermalSky.shader) reads the painted clouds as heat and colours them with a palette. The clouds drift, boil and shift their colours slowly. Contrast, Level, Pulse and Glow are on `Thermal sky.mat`. Green in Glow turns the yellow into lemon, so it is almost only red.
- **Floor** — [CastleFloor.shader](Assets/_Project/Castle/Shaders/CastleFloor.shader) mirrors the finished picture. It knows the depths of the wall, the gate or statue, and the heroine (`_Planes`), so there is no second camera. What is outside the screen has no reflection. Everything it mirrors has to be drawn at a render queue of 2500 or less. On the terrace only the wet patches mirror.
- **Gate** — [GreatGate](Assets/_Project/Runtime/GreatGate.cs) is a [RoomExit](Assets/_Project/Runtime/RoomExit.cs) with two hinges. It asks the camera for the whole gate, shakes it and lets dust fall. Behind the leaves is a black box.
- **Shrine** — Forest ground and trees with the shrine as one painted picture on a small knoll behind the road. [CandleRow](Assets/_Project/Runtime/CandleRow.cs) lights the flames that were cut out of the painting. `Delay` and `Step` set when they catch.
- **Distance of the shrine** — The castle with its glow, the haze, the ridges and the pines lie within 1.5 metres of each other (`Canvas` and `Layer` in [WaysideShrine.cs](Assets/_Project/Editor/WaysideShrine.cs)), scaled so that each looks as large as at its own depth. At different depths, the castle slid between the trees each time the camera caught up with her after a stop.
- **Bridge** — The arches and piers are pictures made from the castle stone. The road on it, the ends and the undersides are real blocks. `Fallen`, `Stump`, `Stones`, `Hanging` and `Barrier` at the top of [CastleOverlook.cs](Assets/_Project/Editor/CastleOverlook.cs) are the pieces, each with its ends, its top and its bottom, for colliders and look alike.
- **Windows of the gallery** — The panes are cut out of the painted wall, and the thermal sky stands half a metre behind it, so it does not slide when the camera catches up. The wall picture is four bays wide and repeats.
- **Glass of the chapel** — [StainedGlass.shader](Assets/_Project/Castle/Shaders/StainedGlass.shader) lets the painted panes shine by themselves, with a slow fire behind them. [WindowGlow](Assets/_Project/Runtime/WindowGlow.cs) gives glass, floor and lamps one strength.
- **Light through a window** — [CastLight.shader](Assets/_Project/Castle/Shaders/CastLight.shader) finds, for each point of the floor or the dust, the part of the window its light came through, and shows the colour of the glass or the sky there. `_Way` is the direction. It casts no shadows. The heroine gets the colours from ordinary lamps.
- **Things worth a look** — [Landmark](Assets/_Project/Runtime/Landmark.cs) is an [Interactable](Assets/_Project/Runtime/Interactable.cs) that lets the Reveal Camera of its room show something while the heroine stands still. It has no label while the picture moves, and the HUD fades out until the camera is back. Dialogue can start from it later.

**Edit the saved scenes directly.** The menu **Tools > AIGC > Castle** has one command for each room that replaces the scene and every edit made in it (`-executeMethod AIGC.Editor.GreatGateRoom.Rebuild`, and likewise `GrandHall`, `LongGallery`, `CastleChapel`, `WaysideShrine` and `CastleOverlook`). It also resets the materials in Castle/Generated, for example the sky, so note values worth keeping in the builder. `GreatGateRoom.Install` does the gate and the hall. `LongGallery.Install` does the gallery and the chapel, and opens the right end of the hall if it is not open yet. `WaysideShrine.Install` does the shrine and the overlook, and connects the fallen trees and the gate to them if they are not connected yet. **Build Windows player** in the same menu builds this edition and leaves the shared build list as it is.

`-testFilter AIGC.Tests.CastleCaptureTests` writes views of the six rooms and of the opening to `Recordings/Phase4C-Castle/`. To measure frame pacing, use the [benchmark command](#frame-rate) with `-benchmark-shrine`, `-benchmark-overlook`, `-benchmark-gate`, `-benchmark-hall`, `-benchmark-gallery` or `-benchmark-chapel`. The benchmark player starts where the most is in the picture, for example at the statue or under the window, and all exits are off.

## Play Phase4B-FallenTrees

Run `Builds/Phase4B-FallenTrees/AIGC.exe` on Windows, keeping its data folder and DLLs beside it. It starts in the [village](#play-phase4a-village). Go through the gate, along the [forest road](#play-phase3e-stage) and past the lantern at its east end, which leads on to [FallenTrees](Assets/_Project/Scenes/FallenTrees.unity). Tab also reaches the room directly. The [controls](#play-combatroom) are the usual ones.

- **Ways out** — In the forest the heroine leaves a room by walking out at its edge, without a key. That also goes for the way back to the village. Only the village gate still asks for F, or B on a gamepad. She does not leave in mid-air or during a dodge, only after it.
- **The course** — A gully about 46 units wide, crossed on two fallen trunks. The gaps are 3, 4.5 and 7.5 units. A jump clears the first two. The last one needs a jump with a dodge in mid-air (K, or B on a gamepad).
- **Falling** — Costs time, not health. The low path runs under everything, and a rock on each side of the second trunk leads back up.
- **Secret** — There is something on the low path, under the road the heroine arrives on. It gives nothing yet, and what it will be is open.
- **Fight** — One cleaver goblin waits on the far bank and never leaves it. The lantern behind it lights when it is down.
- **End of the road** — In this build the only way out is back west. In [Phase4C-Castle](#play-phase4c-castle) the far bank leads on to the wayside shrine, and the goblin waits a little further west, so that nobody meets it on the way back.

**How it is built** — [FallenTrees.cs](Assets/_Project/Editor/FallenTrees.cs) builds the room with [ForestKit](Assets/_Project/Editor/ForestKit.cs) from textures and backdrop layers that the forest already had. There are no new images. Its meshes and two materials are in [FallenTrees/Generated](Assets/_Project/Forest/FallenTrees/Generated). The size of every gap, trunk and rock is a constant at the top of the file, and the colliders under `Course` in the scene are separate from the scenery.

- **Hidden places** — [HiddenRoom](Assets/_Project/Runtime/Presentation/HiddenRoom.cs) fades the rock in front of a hollow while the player is inside, with [FadingRock.shader](Assets/_Project/Forest/FallenTrees/FadingRock.shader). [OldLantern](Assets/_Project/Runtime/OldLantern.cs) is a lantern to light with the interact key. It burns until the room is loaded again.
- **Changes on the forest road** — ForestHeroine gained the object `Fallen trees passage` and a new hint after the fight. The exit in `Village passage` works without the key. The trigger of its fight ends at x 35 instead of 40, so that nobody shoots at a player who arrives from the east.

**Edit the saved scene directly.** **Tools > AIGC > Fallen trees > Rebuild scene** (`-executeMethod AIGC.Editor.FallenTrees.Rebuild`) replaces FallenTrees and every edit made in it. `ConnectForest` replaces only the passage, the hint and the trigger in ForestHeroine, and `Install` does both. **Build Windows player** in the same menu builds this edition and leaves the shared build list as it is.

`-testFilter AIGC.Tests.FallenTreesCaptureTests` writes views of the room to `Recordings/Phase4B-FallenTrees/`. To measure frame pacing, use the [benchmark command](#frame-rate) with `-benchmark-fallen`. The benchmark player starts on the far bank and soon runs down into the gully, so the run covers both of these, little of the fight and none of the hollow.

## Play Phase4A-Village

Run `Builds/Phase4A-Village/AIGC.exe` on Windows, keeping its data folder and DLLs beside it. It starts in [VillageStreet](Assets/_Project/Scenes/VillageStreet.unity), a dusk street about 80 units long. From left to right it has the tavern, the road to the fields, the blacksmith, the church and the gate. The [controls](#play-combatroom) are the usual ones, plus the interact key: F, or B on a gamepad. There is nothing to fight here yet, no room behind the doors and nobody to talk to.

- **Interact key** — A label over the heroine's head says what the key does, and nothing happens without a press. B is also the dodge: it interacts while the label shows and dodges everywhere else. K always dodges.
- **Doors** — The key opens and closes the tavern door and the church door, and light falls onto the street. She cannot go inside, because there are no interiors yet.
- **Gate to the forest** — Press the key in the gate arch. The heroine walks into the picture, the screen fades and she arrives at the left end of [ForestHeroine](#play-phase3e-stage).
- **Back to the village** — Press the key at the left end of the forest road. Since [Phase4B-FallenTrees](#play-phase4b-fallentrees) she just walks out there.
- **Retry** — R starts the current room again at the entry she last came in by. Tab switches rooms and starts at the next room's own spawn. Health and enemies are not carried between rooms.
- **Lighting** — A low sun behind the houses, warm windows and lanterns, and cool shade on the fronts. **Esc > Lighting** switches between this [lighting pass](#village-lighting) and the plain paintings and keeps the menu open.
- **Placeholders** — the traveller at the notice board and the gate watch are the two Phase 3B hunters without their sabers.

**How it is built** — The three source paintings are joined and cut into [layers](Assets/_Project/Village) by [build_village_backdrop.py](../tools/pipeline/build_village_backdrop.py). The street front stands at the kerb, 4 units behind the lane, with a 3D cobbled street in front of it. The layers themselves are unlit, and point lights at the painted lamps, doors and forge light the street and the characters. The [lighting pass](#village-lighting) goes on top. The camera is the forest camera, 3.5 units further back and at an almost fixed height. The picture stays filled up to a 21:9 screen.

- **Parallax** — Fields, hills and sky stand at real depths behind the street front, so the camera makes the parallax and no script is involved. On the screen the hills move at 0.55 and the sky at 0.32 of the street's speed. The fields go from 1 at the wall to 0.94 at their far edge. All layers line up as painted when the camera is at the field road. Set the speeds in [VillageStreet.cs](Assets/_Project/Editor/VillageStreet.cs) and rebuild. Slower fields lean their fence posts more.
- **Worn street** — [PaintedStreet.shader](Assets/_Project/Village/Stage/PaintedStreet.shader) lays earth, moss, grime, cracks and soot over the clean cobbles, in both lights. `StreetWear.png` says where and covers the whole street once, so the dirt does not repeat with the cobble tile. Earth gathers at the kerb, in two cart tracks, at the field road and at the gate, soot at the forge. Moss grows between the tracks. The pavement behind the kerb is part of the painting and is aged more lightly. See [how to change it](#worn-street).
- **Size of the people** — The village shows the heroine and the villagers 1.25 times as large as the forest does, because the painted houses tower over a figure of 1.7 m. She is then about 2.1 m tall, a little more than the leaf of the tavern door (2.05 m). That does not show, because she never stands in it. An interior behind that door would need a larger door or a size of 1.2. Only the visual grows. Her body, speed, jump and reach are the same everywhere. Change `PeopleSize` in [VillageStreet.cs](Assets/_Project/Editor/VillageStreet.cs) and run **Tools > AIGC > Village > Resize people** (`-executeMethod AIGC.Editor.VillageStreet.ResizePeople`), which touches nothing else in the scene. Her steps follow the size, so her feet do not slide.
- **Forge** — `Scenery/Forge` is an object of its own with its picture, smoke, flames, sparks and fire light. Its pivot is at its foot, so move or scale it in the scene. It stands at 0.67 of its painted size, which puts the eaves at about 2.5 m and the anvil at 0.95 m beside a heroine of 1.7 m. The wall, hedge, fields and hills go on behind it.
- **Fire and smoke** — The painted flames and the painted smoke are pictures of their own. [PaintedFlow.shader](Assets/_Project/Village/Shaders/PaintedFlow.shader) bends them with noise that travels upward. Tune `Forge fire.mat` and `Forge smoke.mat` in [Village/Generated](Assets/_Project/Village/Generated): `_Rise` is the speed and `_Sway` the size of the movement. [FireFlicker](Assets/_Project/Runtime/Presentation/FireFlicker.cs) gives the flames and their light the same flicker. The lanterns at the tavern and the gate have a small halo that flickers too.
- **Doors** — The painting shows both doors open. A [SwingDoor](Assets/_Project/Runtime/Presentation/SwingDoor.cs) covers them with leaves made from the painted planks and draws the swing in the perspective of the painting. `OpenAngle`, `Seconds` and the share of light through a closed door are fields on `Scenery/Doors`.

To cut the layers again, run this from the repository root. It takes about 10 seconds and needs [uv](https://docs.astral.sh/uv/) and the source images in the ignored `scratch/art-demo/village-street/`.

```powershell
uv run tools/pipeline/build_village_backdrop.py
```

**Things to use** — Derive from [Interactable](Assets/_Project/Runtime/Interactable.cs), give it a trigger collider, a `Prompt` and a `Use()`. [Interaction](Assets/_Project/Runtime/Interaction.cs) on the session object picks the nearest one, reads the key and keeps that press from the dodge. [InteractionPrompt](Assets/_Project/Runtime/InteractionPrompt.cs) shows the label. The key does nothing during a jump, dodge, strike or stagger, and such a press is not kept for later.

**Rooms and exits** — A [RoomExit](Assets/_Project/Runtime/RoomExit.cs) is such a thing. It names a scene and a [RoomEntry](Assets/_Project/Runtime/RoomEntry.cs) in it. [RoomTravel](Assets/_Project/Runtime/RoomTravel.cs) fades, loads and places the player. With `Automatic` on, the exit works as soon as she walks in and shows no label. Keep such an exit about one unit wide at the edge of the room and at least two units from the entry, so that a step back does not lead away again. An exit shows no label and does nothing if the other scene is not in the build, so the older forest builds keep a closed left end. In the editor, Play works from either room without changing the build list.

**Edit the saved scene directly.** **Tools > AIGC > Village > Rebuild village scene** (`-executeMethod AIGC.Editor.VillageStreet.Rebuild`) replaces VillageStreet and every edit made in it, and leaves it without the lighting pass, so install that again afterwards. `ConnectForest` replaces only the `Village passage` object of ForestHeroine. **Build Windows player** in the same menu builds this edition and leaves the shared build list as it is.

`-testFilter AIGC.Tests.VillageCaptureTests` writes views of the street to `Recordings/Phase4A-Village/`. To measure frame pacing, use the [benchmark command](#frame-rate) with `-benchmark-village`. The benchmark player runs back and forth near the tavern, so it covers neither the other buildings nor the gate.

### Worn street

Three values change the look. Try them in the Inspector on `Village/Generated/Street.mat` (plain lights) and `Village/Stage/Generated/Cobbled street.mat` (lighting pass), then put them into `Cobbles` in [VillageStreet.cs](Assets/_Project/Editor/VillageStreet.cs), because the installers overwrite the materials.

- `_Wear` — 0 is the clean street, 1 the worn one.
- `_EarthLevel` — above 0 buries more stones, below 0 frees them.
- `_Moss` — strength of the green.

**Tools > AIGC > Village > Update street surface** (`-executeMethod AIGC.Editor.VillageStreet.UpdateStreetSurface`) rewrites these two materials and leaves the scene alone. To move the dirt itself, edit [build_village_wear.py](../tools/pipeline/build_village_wear.py) and run it from the repository root. It takes a few seconds and always gives the same maps. Run it again after changing the cobble tile or its size.

The pavement is aged in the picture itself, by `worn_pavement` in the same file. [build_village_backdrop.py](../tools/pipeline/build_village_backdrop.py) calls it for `StreetFront.png`, so change it there, then run that script and `build_village_relief.py`.

```powershell
uv run tools/pipeline/build_village_wear.py
```

### Village lighting

An [Octopath-style pass](../docs/rendering-study.md#octopath-traveler--scale-light-and-pixel-animation), built like the one in the [forest](#play-phase3e-stage). The houses are flat paintings, so the pass first makes the paintings take light, then lights them.

- **Painted fronts** — [PaintedLit.shader](Assets/_Project/Village/Stage/PaintedLit.shader) puts them in cool evening shade. Lamps pick out the brushwork through a relief map, panes and lanterns shine by themselves, and roofs get a rim of sunset toward the painted sun.
- **Low sun** — It stands behind the houses and throws their painted outlines onto the street. The gaps at the field road and between forge and church stay bright. The heroine turns warmer in the sun and cooler in the shade ([SunlitTone](Assets/_Project/Runtime/Presentation/SunlitTone.cs)).
- **Lamps** — The lamps at the doors, windows, forge and gate now cast the characters' shadows. New spots carry the light of the tavern windows, the rose window and the gate lanterns onto the lane. Doors and flicker still drive their lamps.
- **Air** — Sun shafts and dust in the gaps, a glow around the sun, haze over the fields, and a [stage volume](Assets/_Project/Village/Stage/StageVolume.asset) with bloom, split toning, a vignette and blur on the hills and sky only.

**Compare** with **Esc > Lighting**, or launch with `-stage-lighting off`. The choice is shared with the forest and lasts until the game quits.

**Tools > AIGC > Village > Install stage lighting** (`-executeMethod AIGC.Editor.VillageStage.InstallLighting`) replaces only the `Scenery/Stage lighting` group of VillageStreet and the assets in [Village/Stage](Assets/_Project/Village/Stage), except for the shaders and relief maps. A second run rewrites identical assets and gives the group new IDs. To keep a change, make it in [VillageStage.cs](Assets/_Project/Editor/VillageStage.cs), because the installer overwrites edits to the group, its materials and the volume. The values to start with are `SunAngle`, `Sunset` (sun strength), `InShade` (how dark the fronts are) and `Lanterns`. Run it again after moving the forge or a lamp, because the outlines and the heroine's sun are computed from the pictures.

The relief maps come from the painted layers. After cutting the layers again, run this from the repository root, then the installer:

```powershell
uv run tools/pipeline/build_village_relief.py
```

`-testFilter AIGC.Tests.VillageCaptureTests.Capture5StageLighting` writes each view without and with the pass, as `40_*_original.png` and `40_*_stage.png`.

## Play Phase3E-Stage

Run `Builds/Phase3E-Stage/AIGC.exe` on Windows, keeping its data folder and DLLs beside it. It starts in [ForestHeroine](Assets/_Project/Scenes/ForestHeroine.unity) with two stage passes, the heroine in her [illustrated look](#illustrated-look) and two [illustrated goblins](#illustrated-goblins). The [controls](#play-combatroom) and the [forest fight](#play-forestencounter) are unchanged. Her run, stop, dodge and strikes [look different](#heroine-moves), and hits have a short [stop](#hit-stop).

- **Edge grass** — overlapping clumps of moss, fern and ivy break up the straight lines at the front and back of the road and the ledge. The lower rows hang over the cut faces. They stay under the feet line and have no colliders.
- **Lighting** — an [Octopath-style pass](../docs/rendering-study.md#octopath-traveler--scale-light-and-pixel-animation). The five moonlight pools brighten and cast soft shadows while the moon dims a little. Light shafts with slow dust stand behind the road. A campfire sits at the start of the road, outside the cleaver goblin's patrol. A stage volume adds bloom, split toning and depth of field on the painted distance only.
- **No light from the blade** — The small light that the saber cast on the road during strikes is off, because it looked like a strange reflection. To bring it back, set `StrikeLightOn` in [ForestStage](Assets/_Project/Editor/ForestStage.cs) to true and run `InstallLighting`, or enable the `StrikeLight` component on `Scenery/Stage lighting/Strike light`.
- **Compare** — **Esc > Lighting** switches between the stage pass and the original lights and keeps the menu open. The choice lasts until the game quits, including retries. Launch with `-stage-lighting off` to start with the original lights. The grass stays in both.

**Tools > AIGC > Stage > Install stage passes** (`-executeMethod AIGC.Editor.ForestStage.Install`) replaces only the `Scenery/Stage edge grass` and `Scenery/Stage lighting` groups of ForestHeroine and the assets in [Forest/Stage/Generated](Assets/_Project/Forest/Stage/Generated). Authored objects, the Astra group, other scenes and the build list stay as they are. A second run rewrites identical assets and recreates the two groups. `InstallEdgeGrass` and `InstallLighting` run one pass each. The clump atlas comes from `tools/pipeline/build_edge_tufts.py` (see its header). **Tools > AIGC > Stage > Build Windows player** builds `Builds/Phase3E-Stage/AIGC.exe`.

`-testFilter AIGC.Tests.StageCaptureTests` writes each view with the original look, with the grass only and with the full pass to `Recordings/Phase3E-Stage/`, with a strike sheet and close-ups. To measure the pass, run the forest benchmark twice, with and without `-stage-lighting off`. Add `-benchmark-uncapped` to lift the 60 FPS cap for the run, so that the average frame time shows the cost. Each report lists the frames over 25 ms in the whole run, warm-up included, with the events around them.

### Heroine moves

All of this is presentation in [HunterPoser](Assets/_Project/Runtime/Presentation/HunterPoser.cs). Speeds, distances, hit windows and invulnerability are the same as before. The constants named here are at the top of that file.

- **Run** — The speed is still 7.2 units/s. She now takes about 3.5 steps a second and covers about 2 units with each. `RunCadence` and `WalkCadence` count strides, which are two steps.
- **Cape fling** — When she stops after at least 0.7 s of running, with the saber sheathed, her right hand gathers the mantle and throws it back. It takes 0.85 s (`FlingSeconds`) and never holds her up: any move or attack takes over at once. Only the illustrated and drawn-face looks have it.
- **Dodge** — One long step forward. The right knee drives ahead and the left foot pushes off behind. The right foot lands as the dash ends, stays planted while her weight moves over it, and a small second step brings it back into her guard. If she keeps running, the planted foot is the first of the next stride. `DodgeStep` is how far ahead of her hips the foot lands.
- **Strikes** — Each has a wind-up, a contact, an overshoot and a settle. The blade crosses in the two or three frames around the start of the hit window (`StrikeSpec.Snap` in [ComboChain](Assets/_Project/Runtime/Combat/ComboChain.cs)), so the hit stop holds the strongest pose. The other hunters use the same strikes.
- **What a hit shows** — A crescent smear behind the blade, a spark at the point of contact ([ImpactBurst](Assets/_Project/Runtime/Presentation/ImpactBurst.cs)), and a target that shakes and is knocked back out of its pose. The shake is `RattleWidth` in [CombatFeedback](Assets/_Project/Runtime/Combat/CombatFeedback.cs).

`-testFilter AIGC.Tests.HeroineCaptureTests.Capture5RunFlingDodgeAndHits` writes contact sheets and close-ups of all of these, facing both ways, to `Recordings/Phase3G-Motion/`.

### Heroine sculpt look

**Heroine sculpt (AI)** is the third of the heroine's four looks: a skinned, painted mesh generated from her H01 turnaround with Hunyuan3D-2mv and Hunyuan3D-2 on Colab. The [sculpt README](../art/characters/heroine/ai-sculpt/README.md) covers its pipeline, limits and licence. Her moves, collider and saber are the same, because the mesh is skinned to the joints of the original model. **Esc > Hunter** cycles from the [drawn face](#drawn-face-look), the default, to the [illustrated look](#illustrated-look), this one and the original **Princess (Phase 3D)**. The game remembers the choice. `HeroineForest.LookOrder` sets the order, and the first look is the default.

- Her ponytail and the back of her capelet are skinned to the `Ponytail`, `Ponytail.Tip` and `Mantle.Back` joints, so HunterPoser's hair and mantle springs swing them as she runs, lunges and dodges.
- A normal map baked from the full-density shape gives the cloth its folds (`_BumpScale` 0.85).
- She stops from a run without a flourish. The arm eases from the run swing straight into idle or guard. Only the illustrated and drawn-face looks, with their long mantle, have the [cape fling](#heroine-moves).
- Her head is repainted from four Gemini views, projected back by 3D position: crisp eyes, brows, nose and lips, and hair-coloured forelocks and side locks instead of the pale patches. The [head repaint README](../art/characters/heroine/ai-sculpt/face/README.md) has the views, prompts, landmarks, projection step and run record.

[HeroineSculpt](Assets/_Project/Editor/HeroineSculpt.cs) installs the look:

- **Tools > AIGC > Heroine > Install Sculpt Look** (`-executeMethod AIGC.Editor.HeroineSculpt.Install`) sets the import settings in `Forest/Heroine/Sculpt/`, writes `HeroineSculpt.mat` and edits the look in `Heroine.prefab` in place. Other objects in the prefab and scene keep their IDs, and a second run changes nothing.
- `HeroineForest.Install` and `RefreshAssetsOnly` rebuild the prefab and add the sculpt look again whenever `Sculpt/HeroineSculpt.fbx` exists.
- To replace the sculpt, follow [tools/colab](../tools/colab/README.md#into-the-game): run `rig_ai_heroine.py` with `--high`, copy its FBX, albedo and normal map into `Sculpt/`, then run the installer again.

### Illustrated look

**Illustrated (AI)** is the sculpt's body drawn after [plate C](../art/concepts/royal-incognito/c-first-rustle.png) instead of lit like a real material, with a long mantle and a high ponytail of its own. It was the default until the [drawn face](#drawn-face-look), which shares everything but the head. Her rig, moves and collider are unchanged. To start in a given look without changing the saved choice, launch the player with `-hunter-look "Illustrated (AI)"`.

- **Colours** — [HeroineIllustrated.shader](Assets/_Project/Forest/Heroine/Illustrated/HeroineIllustrated.shader) chooses between two painted maps, one for light and one for shadow. The key and rim light belong to her and turn with her. The room's lamps add a share on top (`_RoomLight`).
- **Clean shadow edges** — The import of the body stores the normals of a smoothed copy in a spare UV channel. The shader uses those, so small bumps in the generated mesh do not break up the shadows.
- **Rim light** — The alpha of the light map says how much rim light a surface takes. It is 0 on the mantle, where the rim showed as a pale patch.
- **Ink line** — [HeroineInk.shader](Assets/_Project/Forest/Heroine/Illustrated/HeroineInk.shader) is a second material on the same renderer. `_Width` is in pixels at 1080p.
- **Mantle and ponytail** — [dress_heroine.py](../tools/blender/dress_heroine.py) cuts off the fused ponytail, drapes a mantle with a striped lining over the capelet, adds the new ponytail and gives each its own five joints. The mantle is the same on both sides, and so is everything she wears below the collar: the script mirrors the right half of the sculpt below the collar onto the left. Her head keeps its own two sides. [SwingChain](Assets/_Project/Runtime/Presentation/SwingChain.cs) swings them from gravity, her speed and the finisher's gust. The swing is presentation only and looks the same at any frame rate.

**To tune**

- Colours and light: change `HeroineIllustrated.mat`, `HeroineTrailing.mat` (mantle and hair) or the ink materials in the inspector during Play Mode. The installer keeps those values, except for the textures, tints and trailing rim it sets.
- Swing: change `MantleFeel` and `HairFeel` at the top of [HunterPoser](Assets/_Project/Runtime/Presentation/HunterPoser.cs).
- Body colours: edit `PALETTE` in [paint_heroine_regions.py](../tools/blender/paint_heroine_regions.py) and run it, or paint over the PNGs by hand.
- Shape and colours of the mantle and ponytail: edit the constants at the top of `dress_heroine.py`, run it, then run the installer.
- After replacing the sculpt, run both scripts, then the installer.

**Tools > AIGC > Heroine > Install Illustrated Look** (`-executeMethod AIGC.Editor.HeroineIllustrated.Install`) writes only `Forest/Heroine/Illustrated/` and this look in `Heroine.prefab`. A second run changes nothing. `-testFilter AIGC.Tests.HeroineCaptureTests.Capture3SculptAndIllustratedLooks` writes both looks at the same moments to `Recordings/Phase3F-Illustrated/`. `Capture4MantlePonytailAndGoblins` adds the cloth in motion and both goblins.

### Drawn face look

The heroine starts in **Drawn face (AI)**: the illustrated look with another head. The painted face of the sculpt is half realistic and does not match her flat clothes. Here her skin is one flat colour, and her forelocks, brows, eyes and mouth are one small picture on top. It is the default since 2026-12-30. A choice saved earlier with **Esc > Hunter** still wins. The [character face study](../docs/character-face-study.md) explains the choice.

- **Face card** — `HeroineFaceCard.png` wraps around the front of her head: 150 degrees across, 1.49 to 1.69 m up. The keyword `_FACE_CARD` in HeroineIllustrated.shader lays it over the lit and the shadow colour. In shadow it is multiplied with `_FaceShade`. The second UV set of the body says where it lies. The alpha of the shadow map keeps it on the front of her head.
- **Head** — [face_heroine.py](../tools/blender/face_heroine.py) flattens the skin in both maps, moves the hairline under the drawn forelocks, makes the nose smaller, and pushes back the tips of two locks that hung over her brows. The rest of the body is the illustrated one.
- **Light on the face** — The import turns the smoothed normals of the face toward a ball (`HeroineDrawnFace.RoundFace`), so the shadow has one calm edge.
- **Ink line on the face** — `_FaceSoftness` on `HeroineDrawnFaceInk.mat` makes it softer than on the clothes. At the size of the game, a dark line around the nose was a black dot.
- **Shared parts** — The mantle, ponytail, saber and their materials are those of the illustrated look.

**To change it**

- Another face or expression: put any picture with the same frame on `_FaceMap`, or edit the shapes in [draw_face_card.py](../tools/pipeline/draw_face_card.py) and run it. `--expression angry`, `startled` or `soft` with `--out <file>` draws the test expressions. Nothing in the game switches them yet.
- Hairline: `LOCKS` in `draw_face_card.py` and `HAIRLINE` in `face_heroine.py` belong together.
- Skin, nose: edit the constants at the top of `face_heroine.py`, run it, then run the installer. After a new `HeroineIllustrated.fbx`, run it again too.

**Tools > AIGC > Heroine > Install Drawn Face Look** (`-executeMethod AIGC.Editor.HeroineDrawnFace.Install`) writes only `Forest/Heroine/DrawnFace/` and this look in `Heroine.prefab`. A second run changes nothing. `-testFilter AIGC.Tests.HeroineCaptureTests.Capture6PaintedAndDrawnFace` writes both faces side by side to `Recordings/Phase4D-DrawnFace/`.

### Illustrated goblins

In ForestHeroine both goblins use the heroine's drawn shading. Their health, timing, hitboxes and poses come from the original prefabs, which the other rooms still use.

- **Bodies** — [illustrate_goblins.py](../tools/blender/illustrate_goblins.py) fuses the loose parts of each model into one skinned mesh with more muscle and face, and paints a light and a shadow map. It reads the current FBX files in `Forest/Models/`.
- **Weapons** — The cleaver, bow and arrows keep their shapes and stay separate, so they can still turn orange before an attack. `_TintReplaces` on the weapon materials shows that warning in its own colour. Multiplied with dark iron, it would vanish.
- **Prefabs** — `GoblinBladeIllustrated`, `GoblinArcherIllustrated` and `ArrowIllustrated` in [Forest/Goblins](Assets/_Project/Forest/Goblins) are variants. A gameplay change to the original prefab reaches them.
- **To recolour** — Edit `COLOURS` in the script, run it, then run the installer.

**Tools > AIGC > Heroine > Install Illustrated Goblins** (`-executeMethod AIGC.Editor.GoblinIllustrated.Install`) writes only `Forest/Goblins/` and the two goblins in ForestHeroine. A second run changes nothing.

### Pipeline warmup

On a fresh install or after a driver update, Direct3D 12 builds each pipeline state the first time something draws with it. Without a warmup, a cold run stalled one frame for 88 ms about 11 s into the benchmark. [PipelineWarmup](Assets/_Project/Runtime/Presentation/PipelineWarmup.cs) on the `Stage lighting` group creates the states traced in [Forest/Stage/Warmup](Assets/_Project/Forest/Stage/Warmup) while the room loads. It skips a collection traced for another graphics API or platform, including the editor.

Refresh the trace after you change the room's shaders, materials, lights or render settings. An outdated trace only misses the new states.

1. Run **Tools > AIGC > Stage > Build trace player (development)** (`ForestStage.BuildTrace`). Unity traces only in development builds.
2. Run `Builds/Phase3E-Stage-Trace/AIGC.exe -benchmark-forest -benchmark-seconds 30 -benchmark-trace <file>.graphicsstate`.
3. Overwrite `Forest/Stage/Warmup/ForestHeroine-D3D12.graphicsstate` with that file, keep its `.meta` file and rebuild the player. Run `ForestStage.InstallLighting` only if the scene has lost its reference to the trace. The benchmark report's `pso_warmed` line shows how many states the player created.

To check a cold start, copy the player folder to a new path and run the benchmark there. On the RTX 4060 test machine, a new path started with a cold Direct3D 12 cache, while Direct3D 11 (`-force-d3d11`) stayed warm.

## Play Phase3D-Heroine

Run `Builds/Phase3D-Heroine/AIGC.exe` on Windows, keeping its data folder and DLLs beside it. [ForestHeroine](Assets/_Project/Scenes/ForestHeroine.unity) starts directly in the Astra forest with the new UV-textured female protagonist (after Plate C). The [controls](#play-combatroom) and [forest fight](#play-forestencounter) are unchanged; her heroine-only looks ensure legacy saved Knight/Duelist choices never override her without erasing `PlayerPrefs`. Tab cycles to CombatRoom, FirstRoom, then back to ForestHeroine. The earlier Astra build remains at `Builds/Phase3C-Astra/AIGC.exe`.

Use **Tools > AIGC > Heroine > Install Heroine Forest** to configure textures, `AIGC/Heroine Surface` materials, `Heroine.prefab` and seed `ForestHeroine.unity`, and **Tools > AIGC > Heroine > Build Windows player** (`-executeMethod AIGC.Editor.HeroineForest.Build`) to rebuild `Builds/Phase3D-Heroine/AIGC.exe`. Run `-testFilter AIGC.Tests.HeroineCaptureTests` in Play Mode to write 1080p/720p gameplay and texture close-up captures to `Recordings/Phase3D-Heroine/`. Run `Builds/Phase3D-Heroine/AIGC.exe` with `-benchmark-forest` to measure 1080p frame pacing in `ForestHeroine`, or `-benchmark` to redirect to `CombatRoom`.

## Play Phase3C-Astra

Run `Builds/Phase3C-Astra/AIGC.exe` on Windows, keeping its data folder and DLLs beside it. [ForestAstra](Assets/_Project/Scenes/ForestAstra.unity) starts the game. The [controls](#play-combatroom) and [forest fight](#play-forestencounter) are unchanged. Esc → Hunter switches between the knight and duelist. Tab cycles to CombatRoom, FirstRoom, then back to Astra. The Neon build remains at `Builds/Phase3B-Neon/AIGC.exe`.

Use **Tools > AIGC > Astra > Build Windows player** or `-executeMethod AIGC.Editor.AstraForest.Build` to rebuild this edition. Only that build substitutes Astra for ForestEncounter. The shared build list and normal Windows build still use ForestEncounter. Open the saved Astra scene to edit it. **Refresh generated scenery** replaces only the `Scenery/Astra generated` group, the [generated assets](Assets/_Project/Forest/Astra/Generated) and the import settings for the four [Astra textures](Assets/_Project/Forest/Astra). Keep authored objects outside that group. The installer copies the original room and applies actor material overrides only when the Astra scene is absent.

Add `-astra` to the Play Mode command to run the forest tests on this scene. With `-testFilter AIGC.Tests.ForestCaptureTests` this writes separate frames to `Recordings/Phase3C-Astra/`. For a Windows forest benchmark use `-benchmark-forest` in place of `-benchmark` with the [usual timing flags](#frame-rate). The original flag still loads CombatRoom.

## Play ForestEncounter

[ForestEncounter](Assets/_Project/Scenes/ForestEncounter.unity) is the Phase 3A blockout. A hunter fights two goblins on a misty forest road. Since Phase 3B the characters are the Opus models: the hunter is the armoured knight or the female duelist, and both goblins follow the agy-neon-03 sheets. Switch the hunter with **Esc > Hunter**. The game remembers the choice. Both looks share one skeleton, collider and set of moves. The hunter uses the CombatRoom controls, strikes, dodge, health and retry. It is the first scene in the build list, so the Windows builds `Builds/Phase3B/AIGC.exe` (knight) and `Builds/Phase3A/AIGC.exe` (Phase 3A hunter) start here. Tab or R3 cycles to CombatRoom, then FirstRoom, then back to the forest. In the editor, open the scene and press Play.

1. **Run and turn** — Start at the left edge. A near trunk passes in front at the start. The mid pines and mist sit behind the road.
2. **Melee goblin** — From x ≈ 10, the cleaver goblin closes in. It raises its cleaver straight up, which glows orange, for 0.5 s. Then it chops. Dodge through it with K or step back, and punish the recovery with the three-hit chain. The amber third strike lunges. It has 6 health.
3. **Archer** — The archer stands on the ledge to the right. It draws the bow fully for 0.75 s, which also glows orange, and then shoots toward the hunter. Its aim is limited to 35°. The arrows are thick, pale bones with a knuckled end and a chipped, triangular stone head lashed on with leather, so they stay visible in a small window. They fly at 4.5 units/s, 2.5 s apart; the Phase 2 sentry fires at 7 units/s, 1.25 s apart. Jump onto the ledge from the road around x ≈ 24, or dodge or jump over the arrows.
   - **Health and knockback** — The archer has 4 health. Strikes one and two nudge it back. The amber finisher knocks it about 2.5 units along the ledge with a small hop. It also cancels a draw in progress, and the archer is staggered for 0.7 s before it draws again.
   - **Killing blow** — A full chain deals exactly 4 damage, so it ends with the finisher launching the archer as it falls. It cannot be knocked off the ledge.
4. **Exit** — Defeating both goblins lights the lantern at the far right of the ledge. Press R or View to fight again.

Defeat retries automatically after 1.6 s. A retry reloads the scene, which resets the hunter, camera, goblins and arrows.

- **What to judge** — each hunter's silhouette while running, turning and striking. For the knight, the helmet and red crest, fur collar, pauldrons, the split surcoat with its red lining, and the saber. For the duelist, the hat, feather and ponytail, the cream coat and brown capelet. For the goblins, the head, ears and loincloth, and whether the cleaver and bow read at game size. Also check that the characters separate from the misty background, that both windups read without the HUD, and that the near trunk, mid trees and mist separate.
- **Rig and art** — All characters are articulated models generated in Blender. The Phase 3B scripts and files carry "opus" in their names, so they can be told apart from other tools' versions.

  | Character | Script | Source | Model |
  | --- | --- | --- | --- |
  | Knight | [phase3b_opus_knight.py](../art/blender/phase3b_opus_knight.py) | `art/characters/hunter/knight_opus.blend` | `Forest/Models/KnightOpus.fbx` |
  | Duelist | [phase3b_opus_duelist.py](../art/blender/phase3b_opus_duelist.py) | `art/characters/hunter/duelist_opus.blend` | `Forest/Models/DuelistOpus.fbx` |
  | Melee goblin (active, Neon cleaver) | [phase3b_neon_goblins.py](../art/blender/phase3b_neon_goblins.py) | `art/characters/goblins/goblin_blade_neon.blend` | `Forest/Models/GoblinBladeNeon.fbx` |
  | Melee and archer goblins (Opus) | [phase3b_opus_goblins.py](../art/blender/phase3b_opus_goblins.py) | `art/characters/goblins/goblin_blade_opus.blend`, `goblin_archer_opus.blend` | `Forest/Models/GoblinBladeOpus.fbx`, `GoblinArcherOpus.fbx` |

  All three share [phase3b_opus_common.py](../art/blender/phase3b_opus_common.py). The arrow and the props still come from [phase3a_blockout.py](../art/blender/phase3a_blockout.py), which also holds the geometry kit. The [Presentation](Assets/_Project/Runtime/Presentation) scripts pose the models from gameplay state, and gameplay never reads a pose. [HunterLook](Assets/_Project/Runtime/Presentation/HunterLook.cs) switches between the hunter models under one [HunterPoser](Assets/_Project/Runtime/Presentation/HunterPoser.cs). To replace a model, keep its pivot at the feet, +X facing, joint names and collider sizes. The [handoff](../docs/handoff.md#placeholder-requests) lists the open art requests.
  - To regenerate a character, close the editor and run its script from the repository root, for example `blender -b --factory-startup --python art/blender/phase3b_opus_duelist.py`. Add `-- --preview <folder>` to render side, front and back views at the reference sheets' scale instead of exporting.
  - To regenerate the arrow or the props only: `blender -b --factory-startup --python art/blender/phase3a_blockout.py -- --only Arrow`.
  - Then run **Tools > AIGC > Forest > Refresh Model Materials**. It creates a missing material for a new material name and remaps the model slots. It leaves existing materials, prefabs and the scene untouched.
  - **Tools > AIGC > Forest > Install Opus Character Models** refreshes the materials, then puts the Opus models into the Hunter, GoblinBlade and GoblinArcher prefabs. It rewires the posers, blade trails, weapon tints and hunter looks, and leaves the scene and the gameplay components alone. Run it again after renaming or adding a joint that a prefab references.
- **Review captures** — The explicit [ForestCaptureTests](Assets/_Project/Tests/PlayMode/ForestCaptureTests.cs) write gameplay-scale frames and contact sheets to `Recordings/Phase3A/`, which Git ignores. Run them by name after closing the editor, using `$editor` and `$project` from [Open and verify](#open-and-verify):

```powershell
& $editor -batchmode -projectPath $project -buildTarget Win64 -runTests -testPlatform PlayMode -testFilter AIGC.Tests.ForestCaptureTests -testResults "$project\Logs\ForestCapture.xml" -logFile "$project\Logs\ForestCapture.log"
```

**Reseeding** — **Tools > AIGC > Forest > Reseed Forest Encounter (overwrites)** regenerates the scene and the forest prefabs and materials under `Assets/_Project/Forest/`. It also moves the scene to the top of the build list. Treat the saved scene as the source. Reseed only to discard edits deliberately. It asks for confirmation and leaves other scenes and settings untouched.

## Play FirstRoom

In the editor, open the scene and press Play. In the Windows build, press Tab or R3 to switch from CombatRoom. From the forest, that is twice. FirstRoom has no combat.

| Action | Keyboard | Gamepad |
| --- | --- | --- |
| Run or turn in midair | A / D or left / right arrows | Left stick or D-pad |
| Jump once | Space | South face button (A / Cross) |

Follow the chevrons to the right. Jump near the sign, then around the middle of each raised platform. Release the direction early to shorten a landing. The gate lights up with a check mark when reached. It stays lit until the scene reloads. Turn around and return to the left wall.

- Run against both walls and confirm the camera stops at the room edges. The courier should stay on Z = 0.
- Step just off a ledge and jump within 100 ms. Press jump up to 120 ms before landing to jump again on contact. Holding jump must not repeat it.
- Fall into a gap at either end. Expect one return to the left spawn with no camera sweep. Jump immediately after landing.

Tune speed, acceleration and jump timing on `FirstRoom/Courier` in [PlayerMotor](Assets/_Project/Runtime/PlayerMotor.cs). Physics uses a 2D capsule and frictionless contact material. The visual child handles facing and stride. The side camera uses Cinemachine Follow and Confiner 2D with a trigger volume separate from the fall zone. Each room currently stores its own courier settings. For a shared tuning change, update both instances and run both routes.

Run **Window > General > Test Runner** for [Edit Mode rules tests](Assets/_Project/Tests/EditMode) and [Play Mode route and combat tests](Assets/_Project/Tests/PlayMode). Edit Mode covers jump timing, the chain, dodge windows and input bindings. Play Mode uses simulated keyboards and gamepads with controlled time steps from 30 to 144 FPS. It covers the FirstRoom route, single damage per strike, chain timing, dodge boundaries, enemies, defeat, retry and room completion. Repeat the route with physical devices to judge responsiveness.
