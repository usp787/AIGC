# Development handoff

## Heroine dialogue portraits (Gemini set chosen)

- The same [prompts](../art/concepts/heroine-portraits/README.md) ran in GPT and in Gemini. After the comparison the user chose **Gemini**. This replaces the earlier note that only GPT is used.
- Gemini changed nothing outside the face, so its six pictures can be swapped as they are. They are in `art/concepts/heroine-portraits/`. GPT has the stronger expressions and stays as the reserve.
- The GPT set is local in `scratch/art-demo/heroine-portraits/`: two neutral takes and five expressions from the built-in GPT image tool, all from the first take. Its `aligned/` copies use P0 with only the brow, eye and mouth regions blended in, with zero differences outside those two regions.
- NovelAI was checked as an option and not adopted: [study](character-face-study.md#novelai-and-other-anime-models). Nothing was installed.
- **Next check** — A dialogue screen, with the background cut out of the portraits. No Unity file uses them yet.

## Heroine's drawn face (default look)

**Build: `game/Builds/Phase4C-Castle/AIGC.exe`** (rebuilt on 2026-12-30). Claude Code was the Unity integrator and releases ownership here. Nothing of this section is committed.

- **What the user asked for** — Version E of the [face study](character-face-study.md) in the game. After seeing it, the user made it the default look.
- **Result** — She starts in [Drawn face (AI)](../game/README.md#drawn-face-look). **Esc > Hunter** goes on to Illustrated (AI), the sculpt and the original. A choice saved earlier still wins.
- **Decided without asking**
  - The first captures in the game showed too much forehead and a stepped hairline. The card now also draws the forelocks, and the tips of two sculpted locks are pushed back. The approved mock-up had neither.
  - The eyes are larger and darker than in the mock-up, so they still read at the size of the game.
- **New files** — `HeroineDrawnFace.cs`, `Forest/Heroine/DrawnFace/`, [face_heroine.py](../tools/blender/face_heroine.py), [draw_face_card.py](../tools/pipeline/draw_face_card.py), `art/concepts/heroine-portraits/`, and the study with its two scripts, which use the same code.
- **Changed files**
  - `HeroineIllustrated.shader` and `.hlsl`: the keyword `_FACE_CARD`. Without it, nothing in the output changes. The goblins share this shader.
  - `HeroineInk.shader`: `_FaceSoftness`, 0 for everyone else. A dark line around the nose was a black dot at the size of the game.
  - `HeroineSculpt.cs`: the import bends the normals of the drawn face. At flaps without thickness, points in one place now share a normal, for every skinned look. The importer version is 5.
  - `HeroineIllustrated.cs` and `HeroineForest.cs`: another body can use the illustrated model, and the look order has four entries.
  - `Heroine.prefab`: gained the new look, which is now first and active.
- **Verification**
  - With the new default: Edit Mode, 149 of 149 (`game/Logs/DrawnDefault-Edit.xml`). Play Mode, 119 of 119, with the 34 explicit captures skipped (`DrawnDefault-Play.xml`). The build ran again.
  - New tests cover the place of the card, its cover, the flat skin, the eyes on the face, the unchanged body, the calm light, the reused mantle and ponytail, and the switch between all looks.
  - Repeated installer runs changed no file. The two generators write the same pixels and geometry on a second run.
  - Captures of both faces at the same moments, both directions, by the campfire, in a run, strikes, a hit flash and a dodge: `game/Recordings/Phase4D-DrawnFace/`.
  - The built player shows the drawn face in the village and the gallery. RTX 4060 Laptop, 1080p window: 60 FPS, at most 17.84 ms after the warm-up in three runs, no frame over 20 ms. Uncapped in the gallery, 330 FPS with either face (`DrawnFaceBench*.txt`).
  - Settings re-serialized by batch runs were restored.
- **Cold start** — Copied to a new path, so with an empty Direct3D 12 cache, long frames came only within 3 s of the launch, while the room loads. The longest after the load itself was 0.64 s in the village (0.49 s with the old face, one run each) and 0.36 s in the forest with either face. In the 9 s measured after that, no frame was over 20 ms (`DrawnDefaultCold*.txt`). So the [pipeline warmup](../game/README.md#pipeline-warmup) trace was not made again.
- **Not checked** — Playing by hand with the new default.
- **Known limits** — The card is a placeholder drawn by a script. Expressions exist as pictures only, nothing in the game switches them. The jaw is flat underneath, and the ears are blotchy. There is no dialogue screen for the portraits.
- **Next check** — Redraw the card in the style of the Gemini portrait.

## Long gallery and chapel (ready for user playtest)

**Build: `game/Builds/Phase4C-Castle/AIGC.exe`** (rebuilt on 2026-12-30). Claude Code was the Unity integrator and releases ownership here. Nothing of this section is committed.

- **What the user asked for** — The two rooms after the entrance hall. No new image was needed. With them, all seven rooms of the plan exist.
- **Result** — [LongGallery and CastleChapel](../game/README.md#play-phase4c-castle). She walks out at the right end of the hall, through the gallery and into the chapel, and back the same way, without a key.
- **Decided without asking**
  - Both rooms are empty of enemies. The suits of armour are pictures. The middle niche of the gallery is empty and waits for the living armour.
  - The hall is three units longer on the right, so that its last column hides the exit.
  - The camera shows the chapel window only for the key, like the saint.
- **To tune** — [Camera and light of the window](../game/README.md#castle-camera-and-gate-size). Bays, niches and the direction of the light are constants at the top of the two builders.
- **New files**
  - Runtime: `WindowGlow.cs`.
  - Editor: `LongGallery.cs`, `CastleChapel.cs` and `CastleInterior.cs`. The last one holds what was inside `GrandHall.cs` before.
  - Shaders: `StainedGlass`, `CastLight` and the shared `GlassFlow.hlsl`.
  - Tests: `CastleInteriorTests`. `CastleTests`, `CastleAssetTests` and `CastleCaptureTests` know the new rooms.
  - Assets: eight pictures and their relief maps in `Assets/_Project/Castle/`, meshes and materials in its `Generated/` folder, `ChapelVolume.asset` and both scenes.
- **Changed files**
  - `GrandHall.unity`: only the longer right end, its passage, its entry and the hint. The file also gained the default values of four newer camera fields.
  - `CastleKit.cs`, `GreatGateRoom.cs` (build list) and `FramePacingProbe` (`-benchmark-gallery`, `-benchmark-chapel`).
  - [build_castle_rooms.py](../tools/pipeline/build_castle_rooms.py): seven new parts. The chandelier and the hall floor still come out byte for byte the same.
- **Verification**
  - Edit Mode, 143 of 143 (`game/Logs/InteriorEdit.xml`). Play Mode, 119 of 119, with the 33 explicit captures skipped (`InteriorPlay.xml`). The captures of the hall and both rooms ran separately.
  - The new tests cover the way from the hall to the chapel and back without a key or bouncing back, the camera along the whole gallery at 16:9 and 21:9, the look at the window with its swelling light, the window in the usual picture, a retry, and the closed end of the chapel.
  - A second run of the builders changed no shared picture, material, mesh or other scene. The two new scenes were left out of that comparison.
  - Player, RTX 4060 Laptop, 1080p window, in the middle of the gallery and under the window: 60 FPS, max 17.23 ms in both after the warm-up, no frame over 20 ms (`CastleBenchGallery.txt`, `CastleBenchChapel.txt`). Uncapped, a frame takes about 3.0 and 3.4 ms (`CastleBench*Uncapped.txt`).
  - In the gallery run, one frame of 130 ms fell into the warm-up, during the first finisher. It did not show in the uncapped run.
  - The built player showed both rooms as in the editor, one picture each. The rising camera was seen only in editor captures.
  - Settings re-serialized by batch runs were restored.
- **Not checked** — Playing by hand or with a real gamepad. Neither room has a [pipeline warmup](../game/README.md#pipeline-warmup) trace.
- **Known limits** — No sound, enemies or rewards. The light of the windows casts no shadows. The bell beam in the chapel is painted and empty, which suits the later reward.
- **Next check** — The user walks from the hall to the chapel and looks at the window. Then the living armour and the gargoyle, whose sheets M1 to M3 exist.

## Wayside shrine and overlook, second round

Built on 2026-12-30 and committed. The user played it and had no further changes. The build has been replaced by the one above.

- **What the user asked for** — The two rooms between the fallen trees and the great gate. No new image was needed.
- **Result** — [WaysideShrine and CastleOverlook](../game/README.md#play-phase4c-castle). The way from the village to the entrance hall is complete, without a key between the rooms on the road.
- **What the user changed after playing it, 2026-12-30**
  - The stump of the pier looked hollow. Its sides ended behind the front. It is solid now, and so are the fallen pieces, whose arches are walled up.
  - The castle is entered only from the hanging bridge. It moved to the right end of the room, and three hanging stones lead to it. The double jump is not needed anywhere for now.
  - The castle behind the shrine is a keeper, but it slid with the camera when she stopped. The whole distance is one picture now.
- **Follows from that** — The path under the stones only catches falls. A long fallen piece ends it in the east. The camera stays level on the way over the stones.
- **Proposal without an answer yet** — The first look at the shrine lights its candles. They are out again on the next visit.
- **To tune** — [Camera](../game/README.md#castle-camera-and-gate-size). Pieces and stones of the bridge, shrine and distant castle are constants at the top of the two builders.
- **New files**
  - Runtime: `CandleRow.cs`.
  - Editor: `WaysideShrine.cs` and `CastleOverlook.cs`. `RoomKit.cs` and `ForestKit.cs` hold what was inside `CastleKit.cs`, `GreatGateRoom.cs` and `FallenTrees.cs` before.
  - Tests: `CastleRoadTests`. `CastleTests`, `CastleAssetTests` and `CastleCaptureTests` know the new rooms.
  - Assets: ten pictures and relief maps in `Assets/_Project/Castle/`, meshes and materials in its `Generated/` folder, and both scenes.
- **Changed files**
  - `RevealCamera`: can follow the height of the player, and falls along in a long fall. Off by default.
  - `ThermalSky.shader` can blend, and `CastleMist.shader` can set in from below. Both defaults draw as before.
  - `FramePacingProbe`: `-benchmark-shrine` and `-benchmark-overlook`.
  - `FallenTreesTests`: one test picked any exit of the room, which now has two.
  - `FallenTrees.unity` and `GreatGate.unity`: only the passages to the new rooms, their entries, and the hint after the fight. Compared object by object.
- **Verification**
  - Edit Mode, 141 of 141 (`game/Logs/RoadEdit.xml`). Play Mode, 114 of 114, with the 31 explicit captures skipped (`RoadPlay.xml`). The captures of both rooms ran separately.
  - The new tests cover the road in both directions without bouncing back, the way over the stones to the gate and back with plain jumps, a fall between any two stones with her in the picture all the time, the dead end of the path and the climb back up, a retry on the path, the camera at the end of the bridge, and the candles, also when she leaves at once.
  - After a stop, the layers behind the shrine move at most 1.1 px against each other in a full HD picture, while the road moves about 150 px. The camera itself never swings back. It catches up with her, as in the other rooms.
  - The builders of the fallen trees and the gate give the same objects after the move of their helpers. A second run of the new builders changed no mesh, material or object.
  - Player, RTX 4060 Laptop, 1080p window, with the shrine and its burning candles or the whole castle in the picture: 60 FPS, max 18.47 and 17.20 ms after the warm-up, no frame over 20 ms (`CastleBenchShrine.txt`, `CastleBenchOverlook.txt`). Uncapped, a frame takes about 2.6 and 2.0 ms (`CastleBench*Uncapped.txt`). Gate and hall were measured in the first round and have not changed.
  - The built player showed both pictures as in the editor, one each.
  - Settings re-serialized by batch runs were restored.
- **Not checked** — Playing by hand or with a real gamepad. Neither room has a [pipeline warmup](../game/README.md#pipeline-warmup) trace.
- **Known limits** — No sound. Nothing is saved or healed at the shrine. Its niche is empty until the figure is a reward.

## Great gate and entrance hall, second round

Built on 2026-12-29 and committed. The results below are from that day. The build has been replaced by the one above.

- **What the user asked for first** — One colossal gate seen from the front, with camera and size easy to change later. Behind it a gold and red hall after the GPT picture, with a damaged saint in the middle. Her raised hand stays empty for now, and she is the woman of the village shrine figure. The gate and the hall come first, the shrine and the overlook later.
- **What the user changed after playing it**
  - The camera draws back only for the key at the gate, not while walking. The same goes for the hall.
  - Behind the open gate there is only black.
  - She arrives at the left of the hall, and going left leads back.
  - F or B in front of the saint lets the camera rise until the statue is in the picture. Dialogue and reactions come later.
  - The gate is closed again on every visit.
- **Result** — Two new rooms, [GreatGate and GrandHall](../game/README.md#play-phase4c-castle).
- **To tune** — [Camera and gate size](../game/README.md#castle-camera-and-gate-size).
- **New files**
  - Runtime: `GreatGate.cs`, `RevealCamera.cs` and `Landmark.cs`.
  - Editor: `CastleKit.cs` (shared by the castle builders), `GreatGateRoom.cs` and `GrandHall.cs`.
  - Tests: `CastleTests`, `CastleAssetTests` and `CastleCaptureTests`.
  - Assets: `Assets/_Project/Castle/` with three shaders, both scenes, and [build_castle_rooms.py](../tools/pipeline/build_castle_rooms.py).
- **Changed files**
  - `PlayerMotor` and `RoomExit`: an exit can make her wait before she walks. `RoomExit` is no longer sealed, because the gate derives from it.
  - `InteractionPrompt`: an interactable with an empty prompt works without a label.
  - `CombatHud`: fades out while a Reveal Camera shows something, because its hint covered the raised hand of the saint. Rooms without that camera are as before.
  - `FallenTrees.cs` and `FallenTrees.unity`: the way to the castle, a new hint, and the goblin 2.4 units further west with a shorter leash and trigger. An object by object comparison shows no other change in the scene.
  - `FramePacingProbe`: `-benchmark-gate` and `-benchmark-hall`. It turns everything with a key or an exit off during a benchmark. `VillageRig` and both test assemblies know the castle.
- **Verification**
  - Edit Mode, 138 of 138 (`game/Logs/CastleEdit.xml`). Play Mode, 104 of 104, with the 29 explicit captures skipped (`CastlePlay.xml`). The five castle captures ran separately (`castle4.xml`), before the HUD learned to fade.
  - The castle tests cover the way from the forest into the hall and back without bouncing, a gate that is closed on every visit, a retry during the opening, a camera that stays close until the key, the whole gate and the whole statue in the picture, leaving the statue by key, step and dodge, and both ends of both rooms.
  - A second run of the builders changed no asset and no object in the scenes.
  - Player, RTX 4060 Laptop, 1080p window, with the gate or the statue in the picture: 60 FPS in both rooms, max 17.12 and 17.11 ms after the warm-up, no frame over 20 ms (`CastleBenchGate.txt`, `CastleBenchHall.txt`). Uncapped, a frame takes about 2.1 and 2.3 ms (`CastleBench*Uncapped.txt`).
  - The built player showed the closed gate and the statue as in the editor, one picture each.
  - Settings re-serialized by batch runs were restored.
- **Not checked** — Playing by hand or with a real gamepad. The opening of the gate and the rising camera were seen only in editor captures, `game/Recordings/Phase4C-Castle/`, so a short stall the first time in the player is possible. Neither room has a [pipeline warmup](../game/README.md#pipeline-warmup) trace.
- **Known limits** — No sound and no enemies. The stairs, the upper gallery and the doors of the hall are painted. The hall picture is enlarged and looks slightly soft at 1080p, most of all while the camera is close to the foot of the statue. What lies outside the screen has no reflection in the floors.

## Forest to castle: plan and earlier work

- **Plan** — Seven rooms from the forest road to a castle chapel. The user chose the direction on 2026-12-29 and confirmed the first two rewards: the shrine figure at the end of the gallery and the church bell after the chapel boss. The decisions and the room list are in the [castle image requests](../art/concepts/castle/backdrop-requests.md).
- **Images** — All of both rounds exist, in the ignored `scratch/art-demo/castle/`. `names.md` in that folder lists every file. No further image is needed for any of the rooms.
- **Look of the castle** — The user chose the hall by GPT, `i1b-grand-hall.png`, and all castle work follows it. [grade_castle_art.py](../tools/pipeline/grade_castle_art.py) gives the Gemini pictures its gold, red and black, with results in `graded/`. [build_castle_sky.py](../tools/pipeline/build_castle_sky.py) turns the painted sky into heat and a palette.
- **[Fallen trees](../game/README.md#play-phase4b-fallentrees)** — Played by the user on 2026-12-29, who found the hidden hollow. It stays as it is and is not a resting place. Its purpose comes later.
- **Exits without a key** — The user asked for no key between forest rooms and from the forest to the village. The village gate keeps the key, because the user did not name it.
- **Later** — Living armour and gargoyle. Then the boss, the rewards, the double jump and saving.

## Village street and the way to the forest (ready for user playtest)

**Build: `game/Builds/Phase4A-Village/AIGC.exe`** (rebuilt on 2026-12-25). Claude Code was the Unity integrator and releases ownership here. All six rounds are committed.

- **What the user asked for** — One long dusk street as the village hub: tavern, road to the fields, blacksmith, church and gate, from left to right. The first try is one painted backdrop and a 3D ground. If that looks wrong, the important buildings get their own images in a later round. Villagers may be missing or be the earlier hunters.
- **What changed** — The new room [VillageStreet](../game/README.md#play-phase4a-village), a two-way passage between it and ForestHeroine, and a general [exit and entry system](../game/README.md#play-phase4a-village) for rooms.
- **Second round, 2026-12-24** — The user found the parallax between street and hills wrong and the blacksmith too big. Everything else was put off.
  - The painting is now cut into sky, hills, fields and street front at real depths. See [how it is built](../game/README.md#play-phase4a-village).
  - The forge could be cut out of the existing painting, so no new image was needed. It is the object `Scenery/Forge` at 0.67 of its painted size, with its smoke and fire light.
  - `StreetBackdrop.png` is gone. It and the first scene are in the ignored `scratch/art-demo/village-street/previous-single-backdrop/`.
- **Third round, 2026-12-24** — The user asked for moving fire and smoke, and for an interact key (F, gamepad B) that opens doors and is also needed to enter the forest.
  - The [interact key](../game/README.md#play-phase4a-village) works at the tavern door, the church door, the gate and the way back from the forest. The user named only the way into the forest. The way back got the key too, so both ends work alike.
  - B was already the dodge. It interacts while a label shows and dodges everywhere else. K always dodges. No enemy reaches the forest exit, because the first goblin turns back at x 10.5.
  - The doors are painted open, so the closed leaves are built from the painted planks. There are no interiors behind them.
  - The forge flames were cut out of the forge picture. Flames and smoke move in a shader. Sparks, lantern halos and flicker are new.
- **Fourth round, lighting, 2026-12-24** — The user asked for a first version of the village lighting, after the Octopath research and the forest pass. See [how it works and how to tune it](../game/README.md#village-lighting).
  - The paintings now take light: cool shade on the fronts, shining windows, and lamps that pick out the brushwork. A low sun behind the houses throws their outlines onto the street, and the lamps cast the characters' shadows.
  - **Esc > Lighting** or `-stage-lighting off` shows the earlier look. The choice is shared with the forest.
  - New: `Editor/VillageStage.cs`, `Presentation/SunlitTone.cs`, `Village/Stage/`, [build_village_relief.py](../tools/pipeline/build_village_relief.py) and `VillageStageAssetTests`.
  - Changed: `StageLighting` (other materials and ambient light while the pass is on), `HeroineIllustrated.shader` (two global values, zero in the forest), `VillageStreet.cs` (three helpers opened to the installer), and one new group in `VillageStreet.unity`. No authored object in the scene changed, apart from the child list of `Scenery`.
- **Fifth round, worn street, 2026-12-25** — The user found the street too clean and asked for dirt and age. No new image was needed, because the painted road dirt of the forest fits. See [how it works and how to tune it](../game/README.md#worn-street).
  - Earth climbs over the stones, some stones have sunk, and every stone has its own tone, stains and grime. Moss grows at the kerb and soot lies at the forge. Both lights show it.
  - New: [build_village_wear.py](../tools/pipeline/build_village_wear.py), `StreetEarth.png` and `StreetWear.png`.
  - Changed: `PaintedStreet.shader`, the two street materials, `VillageStreet.cs`, `VillageStage.cs` and `VillageAssetTests`. `Street.mat` now uses the village street shader instead of `AIGC/Astra Surface`. The scene file did not change.
  - Edit Mode, 126 of 126 (`game/Logs/WearEdit.xml`). Play Mode, 87 of 87, with the 21 explicit captures skipped (`WearPlay.xml`). The lighting capture ran separately (`WearCap2.xml`). Compare before and after in `game/Recordings/Phase4A-Village/50_compare_wear.png`, before on the left.
  - Player, 1080p window, near the tavern: 59.9 FPS, p95 16.76 ms, max 19.17 ms, no frame over 20 ms (`WearBench.txt`). Not measured: the uncapped cost, other places on the street, and other resolutions. The look was checked in editor captures, not in the built player. Settings re-serialized by batch runs were restored.
- **Sixth round, pavement, moss and size of the people, 2026-12-25** — The user asked for a lightly aged pavement, for moss on the lower part of the street, and for a better proportion of houses to people.
  - The pavement is aged inside `StreetFront.png` by `worn_pavement` in `build_village_wear.py`. `StreetRelief.png` was computed again from it.
  - The heroine and both villagers are [shown 1.25 times as large](../game/README.md#play-phase4a-village) in the village. Smaller houses with a closer camera would give the same picture, but every lamp, exit, shadow and layer would have to move. She is now slightly taller than the leaf of the tavern door (2.13 m against 2.05 m), so much more would look wrong in front of it, and an interior behind it would need a larger door or a size of 1.2. If the houses still look too big, the next step is a new, smaller tavern picture, as was done with the forge.
  - Changed for it: `HunterPoser` (steps follow the size), `CombatFeedback` (keeps the size after defeat), `InteractionPrompt` (label over the larger head), `AstraGrounding` and `PaintedStreet.shader` (contact shadow). In rooms with size 1 they do the same as before.
  - `VillageStreet.unity` changed only in the scale of the three people and the height of her visual.
  - Edit Mode, 127 of 127 (`game/Logs/SizeEdit.xml`). Play Mode, 88 of 88, with the 21 explicit captures skipped (`SizePlay.xml`). New tests: the size and the unchanged body, and no sliding feet in a run or after a dodge. The lighting and motion captures ran separately (`SizeCap.xml`, `SizeMotion.xml`). Compare with the clean street and the old size in `game/Recordings/Phase4A-Village/51_compare_people.png`, before on the left.
  - Player, 1080p window without focus, near the tavern: 60.0 FPS, p95 16.76 ms, max 17.21 ms (`SizeBench.txt`). The look was checked in editor captures, not in the built player. Settings re-serialized by batch runs were restored.
- **New files**
  - Runtime: `RoomExit`, `RoomEntry`, `RoomTravel` and `Presentation/Bystander`. Third round: `Interactable`, `Interaction`, `InteractionPrompt`, `Presentation/SwingDoor` and `Village/Shaders/PaintedFlow.shader`.
  - Editor and tests: `VillageStreet.cs`, `VillageTests`, `VillageAssetTests`, `VillageCaptureTests` and `VillageRig`.
  - Art: `Assets/_Project/Village/`, [build_village_backdrop.py](../tools/pipeline/build_village_backdrop.py) and the [prompt set](../art/concepts/border-village/street-backdrop-requests.md). The user's four Gemini images are in the ignored `scratch/art-demo/village-street/`.
- **Changed files**
  - `ForestHeroine.unity` gained only the `Village passage` object.
  - `PlayerMotor` (walking out), `HunterPoser` (poses that walk), `AstraGrounding` (the contact shadow follows it), `SessionControls` (retry and room switch wait for a fade), `GameStartup`, `CombatRoom` and `FramePacingProbe` (`-benchmark-village`).
  - Third round: the `Interact` action (it was E with a hold, and unused), `PlayerCombat` (a used B press is no dodge), `CombatHud`, `FireFlicker` (pictures that flicker with the light), `RoomExit`, and `Village passage` in `ForestHeroine.unity` again. The campfire there also saved the new empty `Glow` list.
- **Assumption** — The user wrote "left gate" once, but the listed order puts it at the right end. It is at the right end, which joins the left end of the forest road.
- **Verification of the lighting**
  - Edit Mode, 125 of 125 (`game/Logs/StageVillageEdit.xml`). Play Mode, 87 of 87, with the 21 explicit captures skipped (`StageVillagePlay.xml`). The new capture ran separately (`StageVillageCap5.xml`). The other village and forest captures were not repeated.
  - A second install wrote identical assets, and the scene differed only in the IDs of the group.
  - Compare the views in `game/Recordings/Phase4A-Village/42_compare_west.png` and `42_compare_east.png`, original on the left.
  - Player, RTX 4060 Laptop, Direct3D 12, 1080p window, near the tavern: 60.0 FPS, p95 16.76 ms, max 17.52 ms (`StageVillageBench.txt`). Uncapped, a frame takes 2.6 ms with the pass and 1.7 ms without, in two alternating pairs of runs (`StageVillageUncapped-*.txt`). The forest in the same build: 60.0 FPS, max 17.39 ms (`StageVillageForest.txt`).
  - Cold start from a fresh folder: no frame over 25 ms after the first 3.2 s, and one of 20.1 ms (`StageVillageCold.txt`). The village has no [pipeline warmup](../game/README.md#pipeline-warmup) trace. Its first frames showed the whole picture. In the editor, the very first capture after the shaders were new had a black background once.
  - Settings re-serialized by batch runs were restored.
- **Verification of the earlier rounds**
  - Edit Mode, 118 of 118 (`game/Logs/InteractEdit.xml`). Play Mode, 86 of 86 in one run (`InteractPlay.xml`). The 20 explicit captures are skipped there. The four village ones ran separately on the final scene (`InteractCaptures.xml`).
  - The village tests cover the key at the gate and at the way back, no leaving without it, no bounce with a direction held, retry at the entry, a key press during a strike, dodge, jump or pause, a missing destination, and retry, room switch or pause during the fade. They cover both doors with their light and label, B as interact and as dodge with a simulated gamepad, B closing the pause menu beside a door, and the flicker of the forge.
  - They also check that every layer fills its part of the picture at both ends and in jumps, at 16:10, 16:9 and 21:9, and that farther layers move slower.
  - Player, RTX 4060 Laptop, Direct3D 12, 1080p window, 20 s near the tavern: 60.0 FPS, p95 16.75 ms, max 18.40 ms, no frame over 20 ms (`InteractBenchVillage.txt`). The stall of about 2 s at startup is the known one. The forge was not on screen in that run. On 2026-12-23 the forest ran at 60.0 FPS, max 17.06 ms.
  - The gate and the doors were tested in the editor only. Both rooms load by name in this build, which is what the gate does.
  - Settings re-serialized by batch runs were restored.
- **For the next test author** — In a Play Mode run, the test runner's own scene is in the build list. A test that switches rooms into it and stays for three frames starts a second run and loses all results. See `RetryKeepsTheEntryAndSwitchingRoomsForgetsIt`.
- **Known limits**
  - The layers take about 100 MB of graphics memory, because Unity does not compress pictures of these sizes with mipmaps.
  - Leaves, clouds and the windmill do not move.
  - Fence posts at the field road lean as they near the edges of the screen, by up to about 14 degrees. The sky between the leaves of the big tree is part of the tree and does not move against it.
  - The render pipeline's template profile adds neutral tone mapping, so the brightest sky is about 15% dimmer than in the painting. It was the same in the first round. `VillageVolume` could override it.
  - The villagers and the older two looks of the heroine do not follow the sun and shade as the illustrated look does. Lamps and shadows reach them all.
  - The houses are pictures, so their shadow on the street is the outline of the painting. It has no depth under eaves or awning.
  - The doors open, but she cannot go in, and a door is closed again after the room is loaded anew. Health is not carried between rooms. ForestAstra, ForestEncounter and the older builds do not lead to the village.
- **Untested** — The user's playtest, the gate and the doors in the built player, the length of the load, the frame rate at the forge, church and gate, a physical gamepad, native fullscreen. The lighting was seen in the built player at the tavern only, and at the other places in the editor. The street front is slightly enlarged at 1600 rows, by about a fifth.
- **Next check** — The user judges the size of the people, the dirt and moss on the street and the lighter wear of the pavement. Then the user walks the street with the lighting on and off and judges three things: how dark the fronts are, how strong the sun and its shafts are, and whether the heroine stands out enough in the shade. Then F and B at both doors and the gate, and the strength of the smoke and flames. Open choices: a warmup trace for the village, interiors for tavern and church, and real villagers.

## Heroine moves and the first hit feel (ready for user playtest)

**Build: `game/Builds/Phase3E-Stage/AIGC.exe`** (rebuilt on 2026-12-23). Claude Code was the Unity integrator and releases ownership here. Committed.

- **What changed** — After trying the mantle, the user asked for seven things. How each works and where to tune it is in the game README under [heroine moves](../game/README.md#heroine-moves) and [hit stop](../game/README.md#hit-stop). See [all of them in the game](character-quality-study/motion-in-game.png).
  - Mantle and costume are the same on both sides below the collar. "Symmetric body" was read as the costume. Her head keeps the user's own repaint.
  - A cape fling with the right hand after a run.
  - No pale patch on the mantle, and no light from the saber on the road. The second is a trial: `ForestStage.StrikeLightOn` brings it back.
  - The same run speed with fewer steps.
  - A dodge that is one step forward. Its tint is paler, because the old one turned the illustrated look green.
  - A first version of the hit feel, which is step 3 of the [character quality study](character-quality-study.md#third-result-her-moves-and-the-first-hit-feel).
- **Changed files**
  - Combat rules: `PlayerCombat`, `ComboChain`, `Health`, `HitQuery`, `PlayerMotor`, `Pursuer`, `Sentry`, `TargetDummy`. These act in every combat room.
  - Presentation: `HunterPoser`, both goblin posers, `BlockoutPoser`, `BladeTrail`, `SwingChain`, `StrikeLight`, `CombatFeedback` and the new `ImpactBurst.cs`.
  - Art: `dress_heroine.py`, `paint_heroine_regions.py`, `preview_illustrated.py`, and the FBX, three maps and shader in `Forest/Heroine/Illustrated/`.
  - `Heroine.prefab`, and one line of `ForestHeroine.unity` that disables the strike light.
- **Verification**
  - Edit Mode, 112 of 112 (`game/Logs/Motion1Edit.xml`). Play Mode, 71 of 71 (`Motion1PlayA.xml`, `Motion1PlayB.xml`). The explicit captures ran separately (`Motion1Cap.xml`, `Motion1CapForest.xml`).
  - The new symmetry and rim tests fail on the previous art, as they should (`Motion1OldArt.xml`).
  - The hit stop was tested at three frame rates, on a miss, in the air, and when a dodge or a hit ends it.
  - Both installers ran again in a scratch copy. Generated assets, prefab and materials came out identical. `ForestStage.Install` only gave the scene's two generated groups new IDs.
  - Player, RTX 4060 Laptop, Direct3D 12, 1080p window: 60.0 FPS, p95 16.76 ms, max 17.58 ms, no frame over 20 ms (`Motion1Benchmark.txt`). The benchmark bot mostly misses, with 3 hits in 62 strikes. An older build gave 3 in 61, so the new code did not cause that, but the run says little about frames with a hit.
  - Settings re-serialized by batch runs were restored.
- **Known limits** — No sound in the game yet. No stop when she is hit, and no camera movement. In a close view the fingers of the saber hand still splay instead of gripping, because the rig has no finger bones.
- **Untested** — The user's playtest, a physical gamepad, native fullscreen.
- **Next check** — The user plays the build and judges the length of the stop, the spark, the new run and dodge, the fling, and whether the road looks better without the blade's light. Then sound for swings, hits and steps is the next step for the hit feel.

## Illustrated mantle, ponytail and goblins

Committed, and superseded by the section above for the mantle's shape and the current build.

- **What changed** — The user approved the illustrated look and asked for the mantle, ponytail and both goblins to match. It is now the default look. It has a long mantle and a high ponytail on joint chains of their own, and both goblins in ForestHeroine are drawn the same way. This is step 2 of the [character quality study](character-quality-study.md#proposed-order). See [all of them in the game](character-quality-study/cast-in-game.png), and the game README for the [look](../game/README.md#illustrated-look) and the [goblins](../game/README.md#illustrated-goblins).
- **New files**
  - Blender scripts [dress_heroine.py](../tools/blender/dress_heroine.py), [illustrate_goblins.py](../tools/blender/illustrate_goblins.py) and [preview_illustrated.py](../tools/blender/preview_illustrated.py).
  - [SwingChain.cs](../game/Assets/_Project/Runtime/Presentation/SwingChain.cs), [GoblinIllustrated.cs](../game/Assets/_Project/Editor/GoblinIllustrated.cs), `Forest/Goblins/`, and an FBX with its trailing maps and materials in `Forest/Heroine/Illustrated/`.
- **Changed files**
  - `HunterPoser.cs`, the three heroine installers, both illustrated shaders and `Heroine.prefab`.
  - `ForestHeroine.unity`, only its two goblin instances.
  - The pipeline warmup trace, retraced to 97 states.
- **Fixed on the way** — The rim light washed the raised cleaver's orange warning out to a pale pink. A new test measures the blade's pixels in the rendered frame. It fails on the old shader (405 of 410 pixels washed out) and passes now.
- **Verification**
  - Edit Mode, 106 of 106 (`game/Logs/Dress2Edit.xml`). Play Mode, 60 of 60 (`Dress2PlayA.xml`, `Dress2PlayB.xml`). The explicit captures ran separately (`Dress2Cap.xml`).
  - A second run of the look and goblin installers left `Assets/_Project` byte-identical. A second run of both Blender scripts gave the same images and geometry.
  - Player, RTX 4060 Laptop, Direct3D 12, 1080p window: 59.9 FPS, p95 16.77 ms, max 17.57 ms, no frame over 20 ms (`Dress2Benchmark.txt`). Before the warning fix, a cold start had no spike after the first 3 s, and the uncapped rate was 349 FPS against 343 without the new parts.
  - Settings re-serialized by batch runs were restored.
- **Known limits** — The mantle hangs mostly behind her when she stands still. The defeated melee goblin squashes in midair, as the old model did. Her legs stay close to the ground in value.

## Character quality and level design research

Documentation only, by Claude Code on 2026-12-23. The three open issues it found are in the [main README](../README.md#known-issues).

- [Character quality study](character-quality-study.md) — why the AI heroine still looks like a doll, how strong hand-made characters are built, how far AI tools get in December 2026 and which routes we can reproduce. An [offline Blender mock-up](character-quality-study/gap_test.py) keeps the same mesh and the finisher pose, and changes only the shading, then adds a separate mantle and ponytail.
- [Level design study](level-design-study.md) — developer rules, room sizes from our own jump and dodge, and a 12-room gray-box slice.
- **Release** — the user has no plans to release the game for now (2026-12-23), so the Hunyuan3D licence limit does not block work. The user wants to try Microsoft's TRELLIS.2 later.

## Starting village concepts

Heroine polish is on hold. Keep the current character and the accepted forest lighting as the baseline. The [village gallery](../art/concepts/border-village/README.md) proposes a walk from the fields past the cottage, church, tavern and forge to the forest gate. The gallery includes the overview and six street views. See the [asset manifest](asset-manifest.md) for provenance.

All seven PNGs were reviewed at 1672 × 941. No Unity changes or playtest in this pass. The figures vary in scale and the painted exits curve into depth. First check the tavern-to-gate stretch at the current gameplay camera size, keeping the path horizontal and the player readable against the forge. Check the return from the forest before expanding the street.

The first playable street is [above](#village-street-and-the-way-to-the-forest-ready-for-user-playtest).

## Phase 3E heroine sculpt polish — clean stop, normal map, swinging ponytail and capelet, repainted head

**Build: `game/Builds/Phase3E-Stage/AIGC.exe`** (rebuilt with the repainted head), starting in [ForestHeroine](../game/Assets/_Project/Scenes/ForestHeroine.unity). Claude Code was the Unity integrator and releases ownership here. This section supersedes the known limits and next check of the section below. None of it is committed yet.

- **Clean stop.** The user asked to remove the right-hand flick when she stops from a run. [HunterPoser](../game/Assets/_Project/Runtime/Presentation/HunterPoser.cs) drops the flick state, the timer and the extra mantle settle. The arm now eases from the run swing straight into idle or guard. The armed guard keeps its pose without the flick terms.
- **Normal map.** [rig_ai_heroine.py](../tools/blender/rig_ai_heroine.py) `--high` bakes the full-density `shape_clean.glb` into `HeroineSculpt_Normal.png`: 2048², tangent space, Cycles with OptiX. It runs in about 10 s, and the shapes lie a mean 0.14 mm apart. Tilts over 50 degrees are limited, which affects 0.14 % of the texels at UV seams. [HeroineSculpt](../game/Assets/_Project/Editor/HeroineSculpt.cs) imports the map as a linear normal map and sets `_BumpScale` 0.85. `shape_clean.glb` is now kept in [ai-sculpt](../art/characters/heroine/ai-sculpt/README.md).
- **Swing bones.** The same script skins the hanging ponytail to `Ponytail` and `Ponytail.Tip`, and the back of the capelet to `Mantle.Back` with at most half weight, because the capelet is fused to the body. The existing HunterPoser springs drive them. Vertices over 5 % weight: 698, 404 and 1,501.
- **Head repaint (run v1, in the game).** The face was soft and the locks and ears carried pale patches.
  - [heroine_face_paint.py](../tools/blender/heroine_face_paint.py) `views` rendered front, right, left and back reference views. The user repainted them in Gemini with prompts F1 to F4 from the [face README](../art/characters/heroine/ai-sculpt/face/README.md#prompts). The four JPEGs are kept in `ai-sculpt/face/paint/`.
  - Gemini redrew rather than edited: larger heads, longer faces, slightly pointed ears, no forelocks and no side locks. A silhouette fit alone reached Dice 0.83 to 0.89 with the features off the mesh's.
  - `project --landmarks` therefore warps each repaint with a thin-plate spline through 10 to 22 hand-placed points per view ([landmarks_v1.json](../art/characters/heroine/ai-sculpt/face/landmarks_v1.json); median miss 1.6 to 2.7 px, no folds). Hair polygons, traced along the clay views' depth jumps, turn light colours on the mesh's forelocks and side locks into the repaint's hair colour. A gentler weight covers surfaces every view sees at a grazing angle, and colours near the repaint's outline come from further inside.
  - 484,084 texels repainted, 63,716 marked as hair. The [run record](../art/characters/heroine/ai-sculpt/face/README.md#v1-2026-12-21-in-the-game) has the fit table and what was left as is. A second run rewrites the same albedo byte for byte.
- **Tests.**
  - [HeroineAssetTests](../game/Assets/_Project/Tests/EditMode/HeroineAssetTests.cs) now also checks the three swing bones, their vertex counts, the mantle weight cap and the normal map's import and material.
  - [HeroineEncounterTests](../game/Assets/_Project/Tests/PlayMode/HeroineEncounterTests.cs) replaces the flick checks with a clean-stop check: after she slows, the right shoulder may swing back and forth by less than 8 degrees in 0.5 s.
  - [HeroineCaptureTests](../game/Assets/_Project/Tests/PlayMode/HeroineCaptureTests.cs) writes `02b_stop_settle_sheet.png` in place of the flick sheet.
- **Verification**
  - Edit Mode, 85 of 85 (`game/Logs/NormalEditMode.xml`).
  - Play Mode, 54 passed with 12 explicit captures skipped (`NormalPlayMode.xml`).
  - Heroine captures and encounter tests, 7 of 7 (`NormalHeroinePlay.xml`). The stop sheet settles without a flick. The run sheet shows the ponytail and capelet back trailing, and the close-up shows capelet folds with no seam sparkle.
  - Failure case: with the old HunterPoser, the clean-stop test fails with 142.4 degrees of back-and-forth (`FlickNegative.xml`).
  - Installer: two runs in a row leave the prefab and material byte-identical.
  - Build passed (`BuildNormal.log`). It needs a graphics device: with `-nographics`, URP's SSAO compute kernel is missing and `ProjectChecks` throws.
  - Benchmark, RTX 4060 Laptop, Direct3D 12, 1080p window: 59.9 FPS, p95 16.76 ms, max 17.42 ms, 0 frames over 20 ms (`NormalBenchmark.txt`).
  - Re-serialized URP and project settings were restored.
  - After the head repaint: installer twice (prefab and material byte-identical), Edit Mode 85 of 85 (`FaceEditMode.xml`), heroine captures and encounter tests 7 of 7 (`FaceHeroinePlay.xml`), build passed (`FaceBuild.log`), settings restored again. The close-up shows the new face under the forest light. The benchmark was not rerun, because only the albedo's pixels changed (same size and format).
- **Known limits.** The capelet stays short and fused, so only its back lifts. A ponytail swing stretches the hair where it meets the crown. The tunic's hip panels stretch in a deep lunge. The repaint's pointed ears stay. From behind, the locks beside the neck still show some skin colour, and in the forest light the jaw's underside reads dark.
- **Untested.** The user's playtest of the stop, the swings, the shading and the new face; a physical gamepad; native fullscreen.
- **Next check.** The user plays the build and judges the face. If a view needs another try, rerun its prompt, add or move landmarks in a new `landmarks_v2.json`, project again and record run v2.

## Phase 3E heroine sculpt — AI-generated, skinned heroine look (ready for user playtest)

**Build: `game/Builds/Phase3E-Stage/AIGC.exe`** (rebuilt), starting in [ForestHeroine](../game/Assets/_Project/Scenes/ForestHeroine.unity). The heroine starts in the new **Heroine sculpt (AI)** look. **Esc > Hunter** switches to the original **Princess (Phase 3D)** look. Claude Code was the Unity integrator and releases ownership here.

- **Generation.** Hunyuan3D-2mv made the shape from the front, right and back views of H01, and Hunyuan3D-2 painted it from the front view. The run used a Colab L4 and 1.88 compute units, with an A100 not needed. The user approved the upload and the spending. No paid vendor was used. The selected output, run record and fit report are in [art/characters/heroine/ai-sculpt](../art/characters/heroine/ai-sculpt/README.md). The workflow and the Windows CLI fixes are in [tools/colab](../tools/colab/README.md).
- **Fit and skin.** [rig_ai_heroine.py](../tools/blender/rig_ai_heroine.py):
  - It turns the mesh to face +X automatically, scales it to the rig and welds the UV-seam splits.
  - It builds bones named after the Heroine.fbx joints, skins with bone-heat weights and applies the rig's rest pose.
  - Result: 40,000 triangles, 0 unweighted vertices, joint miss 0 mm.
- **Unity.** [HeroineSculpt](../game/Assets/_Project/Editor/HeroineSculpt.cs) (**Tools > AIGC > Heroine > Install Sculpt Look**) does the integration:
  - Its import postprocessor gives the sculpt's bones the identity rest frames of the rig joints and recomputes the bind poses.
  - The look is a second Heroine.fbx instance with its rigid body meshes hidden; the saber and scabbard stay. A SkinnedMeshRenderer on it uses that instance's joints as bones, so the poser, hit flash and dodge tint work unchanged.
  - It edits [Heroine.prefab](../game/Assets/_Project/Forest/Heroine/Heroine.prefab) in place, and two further runs left it byte-identical.
  - [HeroineForest](../game/Assets/_Project/Editor/HeroineForest.cs) now adds the look when it rebuilds the prefab. A test of `RefreshAssetsOnly` passed the heroine asset tests, and the installer's prefab was then restored.
- **Tests.** [HeroineAssetTests](../game/Assets/_Project/Tests/EditMode/HeroineAssetTests.cs) adds two tests:
  - The bones sit on the joints with no rotation, every vertex's weights sum to 1, and the mesh has the rig's height and foot plane.
  - The prefab's skin binds to its own joints at rest, and only the saber and scabbard show beside the skin.
  - The look-order assertions here and in [HeroineEncounterTests](../game/Assets/_Project/Tests/PlayMode/HeroineEncounterTests.cs) now expect the sculpt first.
- **Verification**
  - Edit Mode, 85 of 85 (`game/Logs/SculptEditMode2.xml`).
  - Play Mode, 54 passed with 12 explicit captures skipped (`SculptPlayMode.xml`).
  - Heroine captures and encounter tests, 7 of 7 (`SculptHeroinePlay.xml`). Frames are in `game/Recordings/Phase3D-Heroine/`, and the earlier set is in `Phase3D-Heroine-before/`. Running, strikes, the lunge, the dodge tint and the left-facing (mirrored) idle all render correctly.
  - Build passed (`BuildSculpt.log`).
  - Benchmark on an RTX 4060 Laptop, Direct3D 12, 1080p window: 60.0 FPS, p95 16.74 ms, max 18.49 ms, 0 frames over 20 ms (`SculptBenchmark.txt`).
  - Re-serialized URP and project settings were restored.
- **Known limits.** The ponytail is a short curled mass and the mantle a short capelet, and neither swings. The face texture has seam marks. There is no normal map. The tunic's hip panels stretch in a deep lunge. The PSO warmup trace predates the skinned draw, and no stall was measured.
- **Untested.** The user's playtest of the sculpt, a physical gamepad and native fullscreen.
- **Next check.** Ask the user whether the sculpt should replace the original. If yes, consider normal baking from `shape_clean.glb`, a face paint-over, ponytail and mantle bones, and retracing the warmup.

## Phase 3E stage pass — edge grass, HD-2D lighting and pipeline warmup (accepted in playtest)

**Build: `game/Builds/Phase3E-Stage/AIGC.exe`**, starting in [ForestHeroine](../game/Assets/_Project/Scenes/ForestHeroine.unity). The user played it on 2026-12-21 and accepted the grass and lighting. Steps to play, compare and regenerate are in the [game README](../game/README.md#play-phase3e-stage). Claude Code was the Unity integrator and releases ownership here.

- **Edge grass** — [ForestStage](../game/Assets/_Project/Editor/ForestStage.cs) `InstallEdgeGrass` lays overlapping clumps from [EdgeTufts.png](../game/Assets/_Project/Forest/Stage/EdgeTufts.png) along the road lip, the ledge lip and both rear edges, with ivy over the cut faces. The atlas is cut from the Astra verge strip by [build_edge_tufts.py](../tools/pipeline/build_edge_tufts.py). Crowns and soil bands vary, so no new straight line forms. Clumps stay under the feet line and off the cliff face at x 26.5, with no colliders or shadows.
- **Lighting** — `InstallLighting` builds `Scenery/Stage lighting`: soft shadows on the five canopy pools, a dimmer moon, moon shafts and dust behind the play plane, a campfire at x 6.2, the [StrikeLight](../game/Assets/_Project/Runtime/Presentation/StrikeLight.cs) and a stage volume with bloom, split toning and far-only depth of field. The finisher light is warm white and stays clear of the cleaver's orange telegraph. [StageLighting](../game/Assets/_Project/Runtime/Presentation/StageLighting.cs) switches the pass from **Esc > Lighting** or with `-stage-lighting off`.
- **Hitch fix** — A cold Direct3D 12 run stalled one frame for 88 ms at 10.8 s of the benchmark, while the pipeline state for a draw was built. The stall was reproduced three times and is gone on warm runs. [PipelineWarmup](../game/Assets/_Project/Runtime/Presentation/PipelineWarmup.cs) creates 85 traced states ([Warmup](../game/Assets/_Project/Forest/Stage/Warmup)) while the room loads. A cold run from a fresh folder then peaked at 17.4 ms, and its load took about 0.2 s longer. A first-ever Direct3D 11 run stalled 54 ms on the first finisher. That path has no trace, and Direct3D 11 is not the default API. [FramePacingProbe](../game/Assets/_Project/Runtime/FramePacingProbe.cs) now lists the spikes in each report and saves a trace with `-benchmark-trace` from the development player built by `ForestStage.BuildTrace`.
- **Modeling research** — [character-modeling-ai.md](character-modeling-ai.md) explains why the heroine reads as a toy (rigid parts, no skinned mesh). It recommends an AI sculpt with local retopology and skinning onto the current joint names. A pilot needs the user's approval for uploads and spending. Colab with AI Pro gives 200 compute units a month, not a week.
- **Isolation** — Only ForestHeroine changed. The stage groups are new, and the Scenery child list is the only change to existing objects. Other scenes have no dependency on Forest/Stage, as an Edit Mode test checks. Two installs in a row produce byte-identical generated assets.
- **Verification**
  - Edit Mode, 83 of 83 (`game/Logs/StageEditMode2.xml`).
  - Play Mode, 54 passed with 12 explicit captures skipped (`StagePlayMode2.xml`).
  - Captures and forest cases with `-astra`, 18 of 18 (`StageCaptureAstra.xml`). Captures are in `game/Recordings/Phase3E-Stage/`.
  - Build passed (`BuildPhase3EStage5.log`).
  - Performance on an RTX 4060 Laptop, Direct3D 12, 1920×1080 window: 60 FPS capped with the pass on or off. Uncapped, frames took 2.85 ms with the pass and 2.42 ms without. Reports are `game/Logs/StageBenchmark-*.txt`.
- **Untested** — Physical gamepad, native fullscreen and GPU utilization. nvidia-smi logging produced no samples. Also untested: the warmup on other GPUs or drivers, and states that the bot never reaches (retry, defeat, lantern, lighting off).
- **Next check** — Decide on the modeling pilot and its route. Retrace after any change to the room's shaders or render settings.

## Phase 3D playable heroine — unarmed/armed locomotion, flourish-sheathe & blank face (ready for user playtest)

**Playable Windows build: `game/Builds/Phase3D-Heroine/AIGC.exe`** (launching directly into [ForestHeroine](../game/Assets/_Project/Scenes/ForestHeroine.unity); `game/Builds/Phase3C-Astra/AIGC.exe` and legacy scenes/prefabs remain intact). Antigravity releases Unity integration ownership here.

- **Blank sculptural face & left-waist scabbard** — Updated [build_heroine_textures.py](../tools/pipeline/build_heroine_textures.py) to strip all painted facial features (eyes, brows, lashes, freckles, blush, lips) from `HeroineHeadHair_{Albedo,Normal}.png`, leaving a smooth uniform blank skin face matching the neck while preserving the bare left hand, auburn hair and leather tie. Added a tailored worn-leather & antique-brass `Scabbard` + `Saber.Holster` anchor on the left waist (`Hips` child, `+Z`, identity rest rotation, 9,222 total tris) in [phase3d_heroine.py](../art/blender/phase3d_heroine.py), re-exported `art/characters/heroine/heroine.blend` and [Heroine.fbx](../game/Assets/_Project/Forest/Heroine/Models/Heroine.fbx), and refreshed [Heroine.prefab](../game/Assets/_Project/Forest/Heroine/Heroine.prefab) via `HeroineForest.RefreshAssetsOnly`.
- **Unarmed / armed weapon states & poses (Heroine-only)** — Extended [RigMath](../game/Assets/_Project/Runtime/Presentation/RigMath.cs) (`RigJoint.Pose` optional X-roll) and [BlockoutPoser](../game/Assets/_Project/Runtime/Presentation/BlockoutPoser.cs) (`ShoulderRollR/L`, `HeadYaw`, dynamic idle camera yaw) backward-compatibly (Knight, Duelist and goblins untouched), and added the heroine weapon state machine (`Sheathed` / `Drawn` / `Sheathing`) in [HunterPoser](../game/Assets/_Project/Runtime/Presentation/HunterPoser.cs):
  1. **Unarmed Bloodstained-style idle**: spawns unarmed (`Sheathed`) with torso angled 3/4 toward the camera (`+28°` extra yaw, head counter-yawed forward), gloved right arm poised open away from the hip, bare left hand resting directly on the sheathed saber hilt at the left waist.
  2. **Unarmed run, jump & stop flick**: while running unarmed, her bare left hand stays anchored on the left-waist hilt while her gloved right arm pumps in a natural running swing; on stopping from a fast run, she performs a crisp, immediately interruptible right-hand flick (`FlickingRightHand`) before settling into idle (with a subtle armed-guard flick if armed); on unarmed jump takeoff, both arms bend at the elbows and drive crisply downward before easing into airborne balance.
  3. **Instant draw on attack**: pressing Attack immediately snaps `Saber` into `Hand.R` (`Drawn`) on frame 1 and executes the 3-hit chain / Plate C lunge with zero delay.
  4. **Flourish & sheathe within 3 s**: 2.05 s after any attack ends, performs an interruptible 0.80 s upper-body 360° wrist saber flourish (subtle cool-silver trail glint) -> sweep across to left waist -> smooth slide home into the left-waist scabbard (completing at ~2.85 s < 3.0 s).
  5. **Armed & unarmed forward-leaning dodges**: both dodges pitch the torso and head downward together (`HipBend = -12°`, `Spine = -38°`, `Head = -46°`) with the **left foot stepping boldly forward** and the **right foot kicking explosively backward off the ground**; armed dodge keeps the saber angled forward-low (`-22°`) with zero 180° blade reversal, while unarmed dodge keeps the left hand steadying the waist hilt and the right arm swept back-open.
  6. **Fluid armed walk/run**: poised low-forward fencing carry (`-28° ± 6°`, outward shoulder clearance) with natural stride rhythm, zero leg/coat clipping and seamless flow into guard, dodge, strikes and flourish.
- **Verification (automated runs & visual review)**
  - **Edit Mode** — 76 of 76 passed (`game/Logs/EditModePhase3D.xml`), including updated [HeroineAssetTests](../game/Assets/_Project/Tests/EditMode/HeroineAssetTests.cs) verifying `Scabbard` & `Saber.Holster` on left waist, identity rest rotations, thigh clearance, UVs and 5-material shader setup.
  - **Play Mode** — 51 passed, 0 failed, 10 explicit captures skipped (`game/Logs/PlayModePhase3D.xml`), including expanded [HeroineEncounterTests](../game/Assets/_Project/Tests/PlayMode/HeroineEncounterTests.cs) covering unarmed spawn/run (left hand on hilt + full right-arm running swing), unarmed jump takeoff (elbow bend -> downward drive), stop right-hand flick & interruption, instant draw on attack, <3 s flourish-sheathe, sheathing interruption by attack, forward-leaning unarmed & armed dodges (head pitched downward with torso, left foot forward, right foot kickback, no blade reversal), and armed forward-low run alongside all legacy tests.
  - **Visual captures** — 2 of 2 [HeroineCaptureTests](../game/Assets/_Project/Tests/PlayMode/HeroineCaptureTests.cs) passed (`game/Logs/HeroineCapture.xml`); visually inspected `00_closeup_textures.png`, `02_unarmed_idle_bloodstained_1080p.png`, `02b_stop_right_hand_flick_sheet.png`, `03_run_sheet.png`, `03b_armed_run_sheet.png`, `03c_unarmed_jump_sheet.png`, `05_flourish_sheathe_sheet.png` and `05b_dodge_unarmed_armed_sheet.png` in `game/Recordings/Phase3D-Heroine/`.
  - **ProjectChecks & Windows build** — Passed (`game/Logs/BuildPhase3DHeroine.log`), rebuilt `game/Builds/Phase3D-Heroine/AIGC.exe`.
- **Untested / remaining** — Interactive playtest of `game/Builds/Phase3D-Heroine/AIGC.exe` with physical keyboard/mouse and gamepad, native fullscreen frame pacing, and audio. Next check: user plays `game/Builds/Phase3D-Heroine/AIGC.exe` to evaluate the unarmed/armed feel, Bloodstained idle, flourish timing and blank face before staging/committing.

## Phase 3D playable heroine (delivered, ready for user playtest)

**Playable Windows build: `game/Builds/Phase3D-Heroine/AIGC.exe`** (launching directly into [ForestHeroine](../game/Assets/_Project/Scenes/ForestHeroine.unity) with no special flags or menu switch; `game/Builds/Phase3C-Astra/AIGC.exe` remains intact). Based on the right-hand woman of [Plate C](../art/concepts/royal-incognito/c-first-rustle.png), completed on `main` in isolated folders per [ANTIGRAVITY.md](../art/concepts/royal-incognito/ANTIGRAVITY.md). Antigravity releases Unity integration ownership here.

- **Gemini Web manual relay & UV texture pipeline** — User manually generated five Take 01 originals (`H01` turnaround, `H02` detail callout, `T01` ivory diamond quilt, `T02` weathered russet wool, `T03` muted vertical striped lining; preserved in Git-ignored `scratch/art-demo/phase3d-heroine/incoming/` with exact prompts in `prompts/` and [art/characters/heroine/README.md](../art/characters/heroine/README.md)). [build_heroine_textures.py](../tools/pipeline/build_heroine_textures.py) processes `T01`–`T03` and hand-paints five 1024×1024 sRGB Albedo + Linear Normal map pairs under `game/Assets/_Project/Forest/Heroine/Textures/` (`HeroineQuilt`, `HeroineMantle` dual-face wool/stripes with mip gutter, `HeroineHeadHair` face/eyes/brows/bare hand/auburn hair/tie, `HeroineClothLeather` charcoal twill/boots/V-flap pouch/sword glove, `HeroineMetal` fullered steel/antique brass/ribbed grip). Recorded as `heroine-01` in [docs/asset-manifest.md](asset-manifest.md).
- **UV-mapped Blender model** — [phase3d_heroine.py](../art/blender/phase3d_heroine.py) builds `art/characters/heroine/heroine.blend` and [Heroine.fbx](../game/Assets/_Project/Forest/Heroine/Models/Heroine.fbx) (8,782 triangles, explicit non-overlapping UV0, MikkTSpace tangents). Matches the shared hunter leg/foot plane (`Y = 0`), +X facing, -Z camera side, identity rest rotations and 0.8 × 1.64 capsule while adding bare-head `Headwear` (auburn hair crown + copper forelocks + leather tie), `Ponytail` → `Ponytail.Tip` (high multi-lock wavy ponytail), `Mantle.Back` → `Mantle.Tail` (broad dual-face diagonal russet/striped wing), right-only brown fencing gauntlet, bare open left hand, five offset jacket toggles, right-hip envelope pouch and curved saber.
- **Shader, motion & scene isolation** — [HeroineSurface.shader](../game/Assets/_Project/Forest/Heroine/HeroineSurface.shader) (`AIGC/Heroine Surface`) renders full UV RGB albedo + tangent-space normals under Astra moonlight, clustered spot pools, SSAO, fog and `CombatFeedback` hit flash/defeat/dodge tints without touching `AstraSurface.shader` or other actors. [HunterPoser](../game/Assets/_Project/Runtime/Presentation/HunterPoser.cs) adds heroine-only (`IsHeroine`) poses leaving Knight and Duelist unchanged: curious lifted-chin guard, interruptible brief mantle-catch gesture on sudden stop, Plate C third-hit fencing lunge (planted front boot, long rear leg, level saber point, sweeping bare rear arm) and dual-segment spring lag/settling for mantle and high ponytail. [HeroineForest](../game/Assets/_Project/Editor/HeroineForest.cs) builds single-look [Heroine.prefab](../game/Assets/_Project/Forest/Heroine/Heroine.prefab) (so legacy `PlayerPrefs` never restores Knight/Duelist without erasing `PlayerPrefs`), seeds [ForestHeroine.unity](../game/Assets/_Project/Scenes/ForestHeroine.unity) once from `ForestAstra.unity` (rewiring `CombatRoom`, `CinemachineCamera` and `AstraGrounding`) and adds **Tools > AIGC > Heroine > Build Windows player**. [FramePacingProbe](../game/Assets/_Project/Runtime/FramePacingProbe.cs) keeps `-benchmark-forest` inside `ForestHeroine` when launched from this build while preserving `-benchmark` redirect to `CombatRoom`.
- **Verification (simulated input & automated runs)**
  - **Edit Mode** — 76 of 76 passed (`game/Logs/EditModePhase3D.xml`), including 71 legacy tests plus 5 new [HeroineAssetTests](../game/Assets/_Project/Tests/EditMode/HeroineAssetTests.cs) (skeleton/feet, coat-tail thigh clearance, UV & dual-face mantle coverage, dedicated UV-color shader & sRGB/linear textures, prefab/scene/build-list isolation).
  - **Play Mode** — 50 passed, 0 failed, 10 explicit captures skipped (`game/Logs/PlayModePhase3D.xml`), including all 46 legacy tests plus 4 new [HeroineEncounterTests](../game/Assets/_Project/Tests/PlayMode/HeroineEncounterTests.cs) (legacy `PlayerPrefs` resilience without erasing prefs, both-direction movement, planted feet, stop mantle-catch & instant interruption, hair/mantle swing & settle, ledge jump, 3-hit Plate C lunge & whiff, dodge through cleaver, hurt/defeat/retry, clearing both goblins & lantern, pause/resume, Tab room cycle back to `ForestHeroine`).
  - **Visual captures** — 2 of 2 [HeroineCaptureTests](../game/Assets/_Project/Tests/PlayMode/HeroineCaptureTests.cs) passed (`game/Logs/HeroineCapture.xml`), inspected in `game/Recordings/Phase3D-Heroine/`: `00_closeup_textures.png` (full UV RGB detail in Astra lighting), `01_spawn_{1080p,720p}.png`, `02_guard_midroad_1080p.png`, `02b_stop_mantle_catch.png`, `03_run_sheet.png`, `04_lunge_third_hit_{1080p,720p}.png`, `04c_strikes_sheet.png`, `06_bone_arrow_flight_{1080p,720p}.png`, `07_lantern_cleared.png`.
  - **ProjectChecks & Windows build** — Passed (`game/Logs/BuildPhase3DHeroine.log`), built `game/Builds/Phase3D-Heroine/AIGC.exe` (159.0 MB, zero player log warnings/errors).
  - **Windows player launch & 1080p benchmark** — Launched `game/Builds/Phase3D-Heroine/AIGC.exe` on RTX 4060 Laptop (DX12, focused 1920×1080 window, 60 FPS cap, 5 s warm-up + 20 s measured combat in `ForestHeroine`): **60.0 FPS avg, p95 16.75 ms, p99 16.88 ms, max 17.78 ms, 0 frames >20 ms, 0 frames >25 ms** (50 strikes, 10 dodges, 5 enemy hits, 6 arrows fired; `game/Logs/HeroineForestBenchmark.txt`). Verified `-benchmark` redirect to `CombatRoom` (`game/Logs/HeroineRedirectBenchmark.txt`).
- **Untested / remaining** — Interactive playtest of `game/Builds/Phase3D-Heroine/AIGC.exe` with physical keyboard/mouse and physical gamepad, native 2560×1600 borderless fullscreen frame pacing, and audio (still absent project-wide). Next check: user plays `game/Builds/Phase3D-Heroine/AIGC.exe` and reviews silhouette, face/mantle/quilt readability, third-hit lunge feel and stop mantle-catch before staging/committing.

## Royal protagonist in disguise

[Three concept plates and prompts](../art/concepts/royal-incognito/README.md) explore the prince or princess who is publicly outside the succession and sees the invitation as a way out of court life. This premise supersedes the open backstory below. The paired designs represent alternatives for the same role. A shows court tailoring, B the excitement of leaving and C the first danger in the forest. The case and seal from the earlier study remain optional.

Reviewed all three images and verified the PNG copies. See [royal-incognito-01](asset-manifest.md). No Unity changes or tests. Next, choose the starting outfit and check its side silhouette against the dark forest before modeling. No scene ownership held.

## Hunter art and motion study

The Astra scene is integrated on `main`. Use folders for new studies. The [hunter study](hunter-study/README.md) compares the two current looks, public developer interviews and [eight original poses](hunter-study/poses.svg). The invitation comes from [worldview.md](worldview.md). The case, seal and two attitudes are exploratory. No character history, casting or design is settled.

Compared local Astra capture sheets 10, 20 and 51–53 with HunterPoser and the prefab timings. Rendered the SVG locally. No Unity assets changed or editor tests ran for this study. Next, use the story sketch to choose whether both outfits share one habit. Test a guard and a missed thrust on the same rig before detailing either outfit. No active scene ownership.

## Phase3C-Astra forest playtest

Run `game/Builds/Phase3C-Astra/AIGC.exe` on Windows. The [play and rebuild guide](../game/README.md#play-phase3c-astra) covers both hunter looks, the Astra build menu and the optional test and benchmark flags. Builds and capture frames are local.

- [ForestAstra](../game/Assets/_Project/Scenes/ForestAstra.unity) keeps the Neon backdrop, mist, camera and combat layout. The original ForestEncounter, shared prefabs and standard build list remain independent. [AstraForest](../game/Assets/_Project/Editor/AstraForest.cs) and AstraMesh generate the firs, ground, ledge, foliage, lantern hanger and five pools of moonlight. Keep authored edits outside `Scenery/Astra generated`.
- [Astra Surface](../game/Assets/_Project/Forest/Astra/AstraSurface.shader) handles clustered lights, depth normals, ambient occlusion, leaf cutouts and painted shading. AstraGrounding supplies soft contact shadows for the current three bodies. The actors use scene material overrides on their existing models. [Four new texture sources](../art/concepts/phase3c/astra-prompts.md) are recorded in the [asset manifest](asset-manifest.md).

- Unity 6000.7.0f1 passed 71 Edit Mode and 46 regular Play Mode tests with Astra selected. After the final foliage and lantern adjustments, 16 forest cases and 8 explicit capture cases passed again. Inspect frames 03 and 04 in `game/Recordings/Phase3C-Astra/`. Project checks and the Windows build passed. Only the simulated benchmark gamepad opts into background input, fixing zero strikes in an unfocused run.
- Final player on RTX 4060 Laptop, DX12, unfocused 1920×1080 window, 60 FPS cap, 5 s warm-up then 20 s measured. Average 59.9 FPS, p95 16.78 ms, worst 21.38 ms. The full run had 54 strikes, 10 dodges and 6 shots. The original CombatRoom benchmark redirected correctly. Both logs reported a DX12 info queue query failure at startup and both exited normally. See `game/Logs/AstraForestBenchmark.txt` and `AstraRedirectBenchmark.txt`.
- Codex releases Unity integration ownership. Next, compare the two builds at native resolution with physical input. Check arrow visibility over the dark trunks, the jump onto the ledge, lit lantern, retry and both looks. The automated runs do not cover physical controls or native fullscreen performance.

## Previous Phase3B-Neon handoff

**Neon cleaver, four-character material tuning, painted forest backdrop and Windows build `Phase3B-Neon` are ready for playtest (uncommitted).** The stone arrowhead change is committed (`c67e4b6`). Antigravity acted as the single Unity integrator for this pass and releases ownership here. [ForestEncounter](../game/Assets/_Project/Scenes/ForestEncounter.unity) now combines the 3D road/ledge/characters with the Gemini Neon hand-painted moonlit sky, layered ridges, two parallax tiers of cutout pines and a painted forest dirt road texture. Playable Windows build: `game/Builds/Phase3B-Neon/AIGC.exe` (keeping `game/Builds/Phase3B/AIGC.exe` intact for comparison). Steps to play are in the [game README](../game/README.md#play-forestencounter).

**Cleaver reshape, 4-character material tuning & Neon painted forest backdrop** — Uncommitted changes ready for playtest:

- **3D prop textures & pitcher removal** — Processed five Gemini Neon 2048×2048 seamless prop textures (`F4` moss, `F5` rock, `F6` vertical pine bark, `F7` pine needles, `F8` subterranean soil from `scratch/art-demo/agy-neon-03/`) into 1024×1024 PNGs plus luminance-derived normal maps (`Forest{Moss,Rock,Bark,Needles,Soil}Neon*.png`) via [process_forest_backdrop_neon.py](../tools/pipeline/process_forest_backdrop_neon.py), rendered with world-space triplanar URP PBR [ForestTriplanarLit.shader](../game/Assets/_Project/Forest/Shaders/ForestTriplanarLit.shader) (supporting soft directional shadows, rim/lantern additional lights, ambient SH and linear fog on UV-less procedural Blender meshes and scaled cubes). [ForestPaintedBackdrop](../game/Assets/_Project/Editor/ForestPaintedBackdrop.cs) applies them to `Rock`, `RockShade`, `LedgeCore`, `Moss`, `MossLip`, `Grass`, `Bark`, `BarkDark`, `Root`, `Needles` and `Soil`, and disables `Mid trees/Pitcher line` (removing the hanging rope and ceramic pitchers). Recorded as `forest-props-tex-neon-01` in [docs/asset-manifest.md](asset-manifest.md).
- **Forward-leaning protagonist jog** — Updated grounded locomotion in [HunterPoser](../game/Assets/_Project/Runtime/Presentation/HunterPoser.cs) (affecting both Knight and Duelist at the same `RunSpeed`): steeper athletic forward lean (`HipBend = -8°`, `Spine = -20°`, `Head = -4°`), calmer stride cadence (`halfStep = 0.43`), lower compact foot lift (`0.17` vs `0.27`), smoother hip bounce (`0.024`) and tucked jogger arm pump with the saber trailing cleanly behind.
- **Painted forest backdrop & road texture** — Processed the three Gemini Neon takes from ignored `scratch/art-demo/agy-neon-03/` via [process_forest_backdrop_neon.py](../tools/pipeline/process_forest_backdrop_neon.py) (exact sRGB PNG export; white-matte alpha extraction and edge colour decontamination for mid-pines) into `game/Assets/_Project/Forest/Textures/Forest{BackdropFar,BackdropMidPines,RoadDirt}Neon.png`.
  - Added fog-free URP unlit [ForestBackdrop.shader](../game/Assets/_Project/Forest/Shaders/ForestBackdrop.shader) so distant painted layers are not washed out by the scene's linear fog.
  - Added repeatable non-destructive **Tools > AIGC > Forest > Install Painted Backdrop (Neon)** in [ForestPaintedBackdrop](../game/Assets/_Project/Editor/ForestPaintedBackdrop.cs): creates `BackdropFarNeon.mat`, `BackdropMidPinesFarNeon.mat`, `BackdropMidPinesNearNeon.mat`, applies `ForestRoadDirtNeon.png` to `Dirt.mat` (26 × 1.4 tiling), softens the mist sheets, disables the superseded low-poly `Far trees`, plain `Sky`, flat `Forest floor`, hard-edged `Ground mist` strips, `Pitcher line` and non-framing `Mid trees` (keeping the two mid-road framing pines and edge framing trunks), and adds `Scenery/Painted backdrop (Neon)` with `Far ridges` (Z = 78) and two parallax pine tiers (Z = 36 and Z = 17).
  - Provenance recorded under `goblin-blade-neon-01`, `forest-backdrop-neon-01` and `forest-props-tex-neon-01` in [docs/asset-manifest.md](asset-manifest.md).

- **Cleaver (`GoblinBladeNeon`)** — All Opus character scripts, `.blend` sources and `.fbx` models remain untouched at their original committed state. Added [phase3b_neon_goblins.py](../art/blender/phase3b_neon_goblins.py), which reuses the Opus goblin body and replaces `build_cleaver` with an iron bolster, sharp heel drop, broader heavy butcher blade (~0.24 m tall instead of a narrow ~0.145 m strip), two deep ~4 cm spine V-notches and a ~4.2 cm beveled `IronEdge` wedge with a small mid-edge chip. Exported [GoblinBladeNeon.fbx](../game/Assets/_Project/Forest/Models/GoblinBladeNeon.fbx) and [goblin_blade_neon.blend](../art/characters/goblins/goblin_blade_neon.blend) (7158 triangles). Added non-destructive **Tools > AIGC > Forest > Install Neon Blade Model** in [ForestEncounterBuilder](../game/Assets/_Project/Editor/ForestEncounterBuilder.cs) and switched only `GoblinBlade.prefab` to `GoblinBladeNeon.fbx` (leaving `Hunter.prefab`, `GoblinArcher.prefab` and the scene untouched).
- **Character materials** — Tuned 25 shared plain-named character materials in [ForestEncounterBuilder](../game/Assets/_Project/Editor/ForestEncounterBuilder.cs) and added non-destructive **Tools > AIGC > Forest > Apply Character Materials** (`ApplyCharacterMaterials`), which updates only those 25 `.mat` assets and remaps models without touching environment materials, `GoblinEye`, `Bone`, `Flint`, prefabs, the scene or the build list:
  - **Knight**: warmed `KnightSteel` to neutral gunmetal to counter the cool moonlight blue cast, deepened matte `KnightSurcoat`/`KnightSleeve`, warmed `KnightFur`, boosted `Steel`/`Brass` metallic speculars, and lowered `Vermilion`/`Trousers` gloss.
  - **Duelist**: removed plastic specular sheen on `DuelistCoat`, `DuelistCapelet` and `DuelistSkin`, darkened matte `DuelistHat` felt, and brightened `DuelistFeather` so it reads cleanly against the mist.
  - **Goblins**: shifted `GoblinOlive` to warmer matte mossy green, separated lighter dusty `GoblinWrap` from darker worn `GoblinStrap`, widened contrast between dark forged `Iron` and bright honed `IronEdge`, and darkened `Bow` wood.
- **Tests** — [ForestAssetTests](../game/Assets/_Project/Tests/EditMode/ForestAssetTests.cs) now validates both `GoblinBladeOpus` and `GoblinBladeNeon`, asserts `GoblinBlade.prefab` uses `GoblinBladeNeon.fbx`, and checks cleaver breadth (`0.20–0.28`), beveled `IronEdge` placement along `-Y` and iron-to-edge brightness contrast.
- **Painted forest backdrop prompts** — Added [forest-backdrop-requests.md](../art/concepts/phase3b/forest-backdrop-requests.md) with standalone Gemini copy-paste prompts (`F1` far ridges/sky, `F2` mid-distance pines on pure white, `F3` optional road dirt) targeting `scratch/art-demo/forest-backdrop/`.

**Phase 3B is closed.** The Opus knight, duelist, goblins and stone arrowhead are committed. The forest still comes from the Neon V1 selection `scratch/art-demo/selection-01/`. The characters follow `scratch/art-demo/agy-neon-03/`: the hunter is the male knight or the female duelist, and the goblins are the sheet's melee and archer goblins. Both folders are local and ignored by Git. The forest is still blockout art.

**First review** — The user played `game/Builds/Phase3A/AIGC.exe`. The frame rate held a steady 60 FPS, the hunter reads clearly, and the finisher's knockback on the melee goblin felt good. The user asked for three changes. All three are done and committed:

- **Archer knockback** — The finisher had no effect on the archer. Its 4 health also meant a full chain killed it on the finisher. Now the finisher knocks it back along the ledge with a hop, cancels a draw in progress and staggers it for 0.7 s. A killing finisher still launches it.
- **Weaker arrows** — Arrows fly at 4.5 units/s instead of 7, and 2.5 s apart instead of 1.25.
- **Forest at startup** — The player now starts in the forest instead of CombatRoom.

**Second review** — The user replayed the build and accepted the knockback, arrow pace and the rest. Three problems remained. All three fixes are done and committed. Nobody has played them yet:

- **Fullscreen at launch** — The build opened in a window. Unity restored the windowed 1280×720 mode saved in the registry (`HKCU\Software\DefaultCompany\AIGC`) by an earlier windowed test launch, overriding the project's fullscreen default.
  - [DisplayModes](../game/Assets/_Project/Runtime/DisplayModes.cs) now starts every launch in borderless fullscreen at native resolution. Screen arguments on the command line still win, and the benchmark keeps its explicit `-screen-*` flags.
  - Windowed mode is the largest standard 16:9 window that fits.
- **Pause menu** — Esc or Start opens a menu with Windowed, Fullscreen and Quit. It replaces the old instant quit. [PauseMenu](../game/Assets/_Project/Runtime/PauseMenu.cs) stops time and disables every other Player action while it is open. A confirming Enter or a cancelling B therefore never attacks or dodges.
  - The input action `Player/Quit` is renamed `Player/Pause` and keeps its ID and bindings.
  - The HUD now reads "Pause Esc · Menu".
- **Bone arrows** — The thin wooden arrow was hard to see, especially in a window. The fired arrow and the nocked arrow are now one pale bone mesh with a knuckled end and a dark binding. It is about 0.16 units tall and 0.78 long, with a slightly emissive `Bone` material. The hitbox is unchanged.
  - [phase3a_blockout.py](../art/blender/phase3a_blockout.py) gained `-- --only <models>` and rewrote only `Arrow.fbx` and `GoblinArcher.fbx` and their `.blend` sources.
  - **Tools > AIGC > Forest > Refresh Model Materials** is a new non-destructive entry point in [ForestEncounterBuilder](../game/Assets/_Project/Editor/ForestEncounterBuilder.cs). It created `Bone.mat` and added the two remaps, without touching other materials, prefabs or the scene.

**Phase 3B knight** — The user picked the designs in `scratch/art-demo/agy-neon-03/`, which AGY generated, and asked for the male protagonist first. The knight pass is committed, and the user played it and found it working. It has a closed helmet with a T visor and a red crest, a fur collar, layered pauldrons, a cuirass, a split surcoat lined in vermilion, a saber with a brass knuckle bow and 8186 triangles. Its optional `Crest` joint under `Headwear` springs back while running.

**Phase 3B Opus pass** — Then the user asked for the female protagonist on the same joints and for both goblins, with "opus" in the names of the key files so they can be told apart from other tools' versions. This pass is committed.

- **Names** — The Blender scripts are `phase3b_opus_*.py`. The sources are `*_opus.blend`, and the models are `KnightOpus.fbx`, `DuelistOpus.fbx`, `GoblinBladeOpus.fbx` and `GoblinArcherOpus.fbx` in [Forest/Models](../game/Assets/_Project/Forest/Models). The knight's script and source were renamed with Git from `phase3b_knight.py` and `hunter_knight.blend`, and its geometry is unchanged. Prefabs and materials keep plain names. The pause menu shows the looks as "Knight (Opus)" and "Duelist (Opus)".
- **Removed** — The old `Hunter.fbx`, `GoblinBlade.fbx` and `GoblinArcher.fbx` and their `.meta` files. Nothing references them any more. The 3A `_blockout.blend` sources remain. [phase3a_blockout.py](../art/blender/phase3a_blockout.py) now builds only the arrow and the props, plus the geometry kit.
- **Shared module** — [phase3b_opus_common.py](../art/blender/phase3b_opus_common.py) holds the lofting helpers, the hunter skeleton, coat panels, the previews and the export. Each script takes `-- --preview <folder>`.
- **Duelist** — [phase3b_opus_duelist.py](../art/blender/phase3b_opus_duelist.py) builds 7636 triangles on the knight's skeleton. The legs and hips match the knight's to the millimetre, and the shoulders are 2.5 cm narrower. She wears a wide-brimmed black hat with an ash feather and a cream coat with tan lining. Her coat has front and back tails, a stand collar, a brown capelet with shoulder caps, a baldric, a belt with a brass buckle, a vermilion neckerchief, cuffs and boots. She has a brown ponytail, and her saber and boots are the knight's. New optional joints are `Feather` under `Headwear` and `Ponytail` under `Head`. The model is 1.80 m tall per the sheet, measured at 356.667 px/m.
- **Goblins** — [phase3b_opus_goblins.py](../art/blender/phase3b_opus_goblins.py) builds both on one lean body.
  - The body has a bald head with a heavy brow, a hooked nose, yellow eyes, an underbite with fangs and long swept ears, plus a hunched back, clawed hands, bare splayed feet, cloth wraps, a rope belt and a ragged loincloth.
  - The melee goblin (1.40 m, 7082 triangles) adds a shoulder pad, a strap and a notched cleaver.
  - The archer (1.36 m, 7970 triangles) adds a quiver of bone arrows, a strap, a bracer and a plain bow. Its nocked arrow is the shared bone arrow.
  - The joint names and lengths that the goblin posers use are unchanged. New optional joints `Loincloth.Front` and `Loincloth.Back` pivot at the thighs.
- **Materials** — `DuelistCoat`, `DuelistLining`, `DuelistCapelet`, `DuelistHat`, `DuelistFeather`, `DuelistSkin`, `DuelistHair`, `GoblinOlive`, `GoblinWrap` and `GoblinStrap`, as flat colors from the sheet palette. The cream coat is slightly darker than on the sheet.
- **Runtime**
  - [BlockoutPoser](../game/Assets/_Project/Runtime/Presentation/BlockoutPoser.cs) can bind a different model with `Rebind`. It resets the old model's joints to rest first. It also swings optional loincloth flaps with the thighs, like the coat tails.
  - [HunterPoser](../game/Assets/_Project/Runtime/Presentation/HunterPoser.cs) springs the feather and the ponytail back while running, and up or down in jumps and dodges.
  - [HunterLook](../game/Assets/_Project/Runtime/Presentation/HunterLook.cs) on the hunter's Visual holds both models, each with its own blade trail. Only the chosen one is active. It saves the choice by name in PlayerPrefs key `AIGC.HunterLook`. `HunterLook.Pinned` lets tests fix a look without saving.
  - [PauseMenu](../game/Assets/_Project/Runtime/PauseMenu.cs) gains a fourth option, Hunter, shown only when looks exist. It switches the look and keeps the menu open.
  - Gameplay, colliders, hurtboxes and the archer's muzzle are unchanged.
- **Integration** — **Tools > AIGC > Forest > Install Opus Character Models** in [ForestEncounterBuilder](../game/Assets/_Project/Editor/ForestEncounterBuilder.cs) is new and can be run again. It refreshed the materials, then replaced the model children of the Hunter, GoblinBlade and GoblinArcher prefabs and rewired the posers, trails, weapon tints and looks. The scene was not touched, since its instances override only root fields. A reseed builds the same setup.
- **Provenance** — See rows `knight-01`, `duelist-01` and `goblins-01` in the [asset manifest](asset-manifest.md). The sheets were only viewed and measured, never imported, traced or uploaded. Their notes name Dark Souls II and Goblin Slayer characters as inspirations, so the models keep to generic elements. The duelist has no mask.

**Stone arrowhead** — After playing the Opus build, the user said the bone arrow looked like a missile and asked for a sharp, roughly triangular stone tied onto the bone. This change is uncommitted.

- **Shape** — `arrow_part` in [phase3a_blockout.py](../art/blender/phase3a_blockout.py) is shared by the flying arrow and the archer's nocked arrow. It now builds a slightly slimmer bone shaft with the knuckled end. A flat, knapped stone head is lashed into its split front end with dark leather, with two wraps and an X over the head's notches on each face.
  - The head lies in the gameplay plane, so its triangle shows in side view and in flight. It is 0.26 long and about 0.16 across its backward barbs. Its edges alternate small chips, and uneven facets on each face catch the light.
  - The arrow is 0.80 long, and the hitbox is unchanged.
- **Material** — `Flint` is a warm grey with a waxy sheen (`Lit("Flint", ...)` in [ForestEncounterBuilder](../game/Assets/_Project/Editor/ForestEncounterBuilder.cs)). **Refresh Model Materials** created it and added the remap to `Arrow.fbx` and `GoblinArcherOpus.fbx`.
- **Exports** — `Arrow.fbx`, `arrow_blockout.blend`, `GoblinArcherOpus.fbx` and `goblin_archer_opus.blend` were rewritten. The archer now has 8298 triangles. The melee goblin's re-export was identical and was reverted.

The older image requests in [art/concepts/phase3b/requests.md](../art/concepts/phase3b/requests.md) remain for the background.

**Ownership** — Antigravity was the single Unity integrator for the cleaver and 4-character material pass, and that role ends with this handoff. Earlier Phase 3A/3B passes were integrated by Claude Code. At the user's request, ForestEncounter is the startup scene. FirstRoom, CombatRoom, their prefabs and materials are unchanged. The benchmark still measures CombatRoom.

## Phase 3A changes

- **Scene** — The 40-unit room has a road at y = 0, a ledge from x = 26.5 at a height of 1.9, walls at both ends and a fall zone. The melee goblin patrols the road between x = 10.5 and 25.9. The archer stands on the ledge at x = 28.2. Clearing both lights an exit lantern at x = 38.2. Depth layers are one near trunk, mid pines with bare lower trunks, far ridges and three mist bands. The pitchers hang on a rope. Lighting is real time: trilight ambient, moonlight, a rim light and linear fog. There are no bakes. ForestEncounter comes first in the build list, followed by CombatRoom and FirstRoom. Tab or R3 cycles through them in that order.
- **Camera** — The camera keeps Phase 2 framing: a 10.2-unit view height at the player's plane, 20 units back. It uses a level Cinemachine Follow with Confiner2D, and a Recomposer adds 5° of tilt after confinement. Confiner2D needs a level rig.
- **Models** — [phase3a_blockout.py](../art/blender/phase3a_blockout.py) builds the arrow and the forest props in Blender 5.3.1. Since Phase 3B, the `phase3b_opus_*.py` scripts build the characters. They save the `.blend` sources under `art/characters/` and `art/environments/forest/` and export FBX to [Forest/Models](../game/Assets/_Project/Forest/Models).
  - Characters face +X with their right side toward the camera. Pivots sit at the feet. Joints are named transforms, so a replacement model must keep the joint names and axes. [ForestModelImport](../game/Assets/_Project/Editor/ForestModelImport.cs) sets import options for that folder.
- **Posers** — The [Presentation](../game/Assets/_Project/Runtime/Presentation) scripts pose the articulated rigs procedurally from gameplay state: gait, jump, three strikes, dodge, hurt, windup, draw and release. Gameplay reads none of them.
  - The gait is driven by distance travelled. The pelvis drops when a foot target is out of reach, so the stance foot stays planted.
  - The model yaws 18° toward the camera. It mirrors in Z when facing changes, so the saber side always faces the viewer.
- **Generator** — [ForestEncounterBuilder](../game/Assets/_Project/Editor/ForestEncounterBuilder.cs) is the one-time seed for the scene and the forest prefabs and materials. It also moves the scene to the top of the build list. It writes only under `Assets/_Project/Forest/` and to the scene. Treat the saved scene as the source from now on.
  - A reseed gives every scene object a new file ID, which rewrites the entire committed scene. The review fixes changed only `GoblinArcher.prefab` and kept the committed scene, whose archer instance overrides no Sentry fields.
  - A reseed also adds the `_EMISSION` keyword to `GoblinEye.mat`, which the committed asset lacks. That change was reverted to keep the reviewed look. The menu item **Tools > AIGC > Forest > Reseed Forest Encounter (overwrites)** asks before it overwrites authored edits.
- **Shared runtime additions** — These are opt-in, and CombatRoom behavior is unchanged:
  - [Sentry](../game/Assets/_Project/Runtime/Combat/Sentry.cs) gains two options, both off by default:
    - `aimAtTarget` aims shots at the hunter within 35°.
    - `knockable` turns on the hit reaction. Hits slide the sentry along X within a leash, here x = 27 to 37. A staggering hit adds a hop, cancels the aim and causes a 0.7 s `Stagger` before the next draw. A kinematic Rigidbody2D smooths the motion.
    - The forest archer turns both on and sets 4.5 units/s shots with a 2.5 s cooldown.
  - [FramePacingProbe](../game/Assets/_Project/Runtime/FramePacingProbe.cs) loads CombatRoom by name for `-benchmark`, whatever the startup scene is.
  - [Pursuer](../game/Assets/_Project/Runtime/Combat/Pursuer.cs) exposes its swing and recovery times to the poser.
  - [CombatFeedback](../game/Assets/_Project/Runtime/Combat/CombatFeedback.cs) can restrict the telegraph tint to weapon renderers.
  - [CombatRoom](../game/Assets/_Project/Runtime/Combat/CombatRoom.cs) has a configurable cleared hint. The default hint now names the correct retry and room-switch bindings.
- **Tests** — The new tests are [ForestAssetTests](../game/Assets/_Project/Tests/EditMode/ForestAssetTests.cs) in Edit Mode, and [ForestEncounterTests](../game/Assets/_Project/Tests/PlayMode/ForestEncounterTests.cs) with its [ForestRig](../game/Assets/_Project/Tests/PlayMode/ForestRig.cs) helper in Play Mode. The explicit [ForestCaptureTests](../game/Assets/_Project/Tests/PlayMode/ForestCaptureTests.cs) write review frames to `game/Recordings/Phase3A/`, which Git ignores.

## Evidence

All checks ran in batch mode with simulated input in Unity 6000.7.0f1 (URP 17.7.0, Input System 6.7.0, Cinemachine 3).

**Cleaver reshape, 4-character material tuning & painted forest backdrop** — Latest run on the uncommitted worktree:

- **Image pipeline & Blender** — Processed all eight Gemini Neon forest takes (`F1–F8`) via `tools/pipeline/process_forest_backdrop_neon.py`: `ForestBackdropFarNeon.png` (2688×1512), `ForestBackdropMidPinesNeon.png` (2688×1512 RGBA, 40.1% opaque, decontaminated edges), `ForestRoadDirtNeon.png` (2048×2048), plus five 1024×1024 prop albedo + derived normal map pairs (`Forest{Moss,Rock,Bark,Needles,Soil}Neon*.png`). Exported `GoblinBladeNeon.fbx` and `goblin_blade_neon.blend` via Blender 5.3.1 (`phase3b_neon_goblins.py`, 7158 triangles) while keeping all Opus scripts and models reverted to original `HEAD`.
- **Unity batch passes** — `ApplyCharacterMaterials` updated the 25 shared character `.mat` assets; `InstallNeonBladeModel` imported/remapped `GoblinBladeNeon.fbx` and switched only `GoblinBlade.prefab`; `ForestPaintedBackdrop.Install` configured all textures/normal maps, compiled `ForestBackdrop.shader` and `ForestTriplanarLit.shader`, textured moss/rock/bark/needles/soil/dirt materials, removed `Pitcher line` and updated `ForestEncounter.unity`.
- **Edit Mode** — 69 of 69 passed (`game/Logs/EditMode.xml`), covering both `GoblinBladeOpus` and `GoblinBladeNeon` plus the cleaver breadth, edge placement and iron-vs-edge contrast checks.
- **Play Mode** — 46 passed, 0 failed, 8 explicit captures skipped (`game/Logs/PlayMode.xml`), including stance-foot planting, knight crest lift and duelist feather/ponytail sway with the new forward-leaning jog gait.
- **Captures** — 8 of 8 passed (`game/Logs/ForestCapture.xml`). Inspected `31_blade_raised_full.png`, `03_ledge_archer_draw.png`, `10_run.png` and `52_duelist_run.png`: moss, masonry rock, pine bark, pine needles and cut-face soil read with crisp painterly detail and soft shadows, pitchers are gone, and both Knight and Duelist run in a natural forward-leaning jog.
- **ProjectChecks** passed (`ForestEncounter`, `CombatRoom`, `FirstRoom`).
- **Windows build** — Rebuilt `game/Builds/Phase3B-Neon/AIGC.exe` cleanly (`game/Logs/BuildPhase3BNeon.log`). `game/Builds/Phase3B/AIGC.exe` keeps the prior Opus blockout build for comparison.
- **Untested** — Interactive playtest of the rebuilt `game/Builds/Phase3B-Neon/AIGC.exe` with the prop textures, pitcher removal and forward-leaning jog gait, physical gamepad check, and forest frame-pacing measurement.

**Stone arrowhead** — These results are from the earlier run, now committed (`c67e4b6`).

- **Blender** — Close orthographic renders showed a chipped triangle with backward barbs and the lashing. The first version looked like a steel broadhead, so the edges got chips and the faces uneven facets.
- **Edit Mode** — 66 of 66 passed. The arrow test now also checks that the `Flint` part is the point, sits at the front, spans 0.13–0.18 across the barbs and is less than 0.04 thick.
- **Play Mode** — 46 passed, 0 failed, 8 captures skipped. The archer draw, knockback and arrow-flight captures passed. In `40_archer_draw_release` and `42_bone_arrow_flight` the dark triangular head reads against the mist, ahead of the pale bone.
- **ProjectChecks** passed, and `game/Builds/Phase3B/AIGC.exe` was rebuilt.
- **Untested** — Nobody has played the arrowhead change.

**Phase 3B Opus pass** — These results are from the run with all four Opus models installed.

- **Blender** — Preview renders laid over the blueprints matched the sheets' proportions in side, front and back views, as a first pass. The duelist preview needed narrower shoulders and a raised jaw. The goblins needed a neck reaching into the head, slimmer ankle wraps and a shorter archer. After the move to the shared module, the knight's previews were identical to before, sample for sample.
- **Edit Mode** — 66 of 66 passed. New or changed checks:
  - the coat tails and the loincloths clear the thighs at rest, for all four models;
  - the duelist has every joint the hunter poser binds, and her legs match the knight's within 1 mm;
  - the feather sits on the hat and tops the model, the hat crown is at 1.68–1.82 and the ponytail hangs behind and below the head;
  - the prefabs pose the Opus models, and the Hunter prefab offers both looks, each with its own trail, with only the knight active.
- **Play Mode** — 46 passed, 0 failed, and 8 explicit capture tests skipped. Every earlier forest, pause-menu and Phase 2 test passed with the new goblins. Two new tests:
  - switching to the duelist rebinds the poser. She stands on the same ground line, keeps the stance boot planted while running, swings the feather and ponytail, and sweeps the saber through the front during a strike. Switching back restores the knight;
  - the pause menu's Hunter option switches the look both ways and keeps the menu open.
- **Captures** — All eight capture tests passed and wrote to `game/Recordings/Phase3A/`. The new `50`–`54` frames show the duelist at spawn, idle both ways, running and striking. `30`, `31`, `40` and `41` show the new goblins' windup, draw, release and knockback.
  - The duelist reads well. The hat, feather, cream coat and ponytail are clear against the forest.
  - The goblins read as goblins at game size. The ears, loincloth and quiver separate. The raised cleaver reads more like a plank than a notched blade.
- **ProjectChecks** passed with the scenes ForestEncounter, CombatRoom and FirstRoom.
- **Windows build** — `game/Builds/Phase3B/AIGC.exe` was rebuilt with this pass. Its managed code includes `HunterLook`.
- **Untested** — Nobody has played this build. No real-key smoke test ran, so the Hunter option has not been checked with a mouse or gamepad in the player. Frame pacing with the two hunter models in the scene is unmeasured.

**Phase 3B knight** — These figures are from the knight pass, before the Opus rename.

- **Blender** — Preview renders laid over the blueprints matched the sheet proportions closely in side, front and back. The export reported 8186 triangles.
- **Edit Mode** — 55 of 55 passed (`game/Logs/EditMode.xml`), including both knight tests.
- **Play Mode** — 44 passed, 0 failed, and 7 explicit capture tests skipped (`game/Logs/PlayMode.xml`). That includes the crest test and every earlier forest, pause-menu and Phase 2 test.
- **Captures** — All seven forest capture tests passed (`game/Logs/ForestCapture.xml`). They overwrote the frames in `game/Recordings/Phase3A/` with the knight, for example `01_spawn.png`, `10_run.png`, `11_turn.png`, `20_strikes.png` and `33_dodge_through.png`.
  - The frames show the visor, the crest, the fur, the pauldrons and the lined surcoat swinging with the legs. Turns mirror correctly. The strikes, the dodge tint and the jump are intact.
  - The steel reads slightly blue, because it picks up the sky and the fog. The fur reads as clumps, and the pauldron lames look a little frilly up close.
- **ProjectChecks** passed with the scenes ForestEncounter, CombatRoom and FirstRoom.
- **Windows build** — `game/Builds/Phase3B/AIGC.exe` built cleanly. `game/Builds/Phase3A/AIGC.exe` keeps the old hunter for comparison.
- **Untested** — Nobody has played the knight build, and no real-key smoke test ran on it. Frame pacing with the heavier model and a physical gamepad are also unchecked.

**Phase 3A** — These figures are from the run after the second review fixes.

- **Edit Mode** — 53 of 53 passed (`game/Logs/EditMode.xml`). Coverage:
  - the forest as the first build scene, with both test rooms still present;
  - model axes, facing, weapon direction and prop pivots after import;
  - forest materials only, with no imported cameras or lights;
  - the fired and nocked arrows as one pale bone mesh of the expected size;
  - the 16:9 windowed size for several displays, and command-line screen flags overriding fullscreen;
  - Esc and Start bound to `Player/Pause`, with no binding shared between gameplay actions;
  - two-bone IK reach, and spring settling at several frame rates.
- **Play Mode** — 43 passed, 0 failed, and 6 explicit capture tests skipped (`game/Logs/PlayMode.xml`). Every Phase 2 test passed, including the FirstRoom route and CombatRoom combat.
  - The new [PauseMenuTests](../game/Assets/_Project/Tests/PlayMode/PauseMenuTests.cs) cover the following:
    - Esc stops time and disables gameplay actions;
    - a held run and attack do nothing while paused;
    - the menu starts on the current window mode, never on Quit;
    - arrow keys move the highlight;
    - Enter confirms and closes without an attack, although Enter is also an attack key;
    - Start opens and B closes without a dodge, although B is also the dodge button;
    - a fresh attack works after resuming.
  - The forest tests cover the following:
  - grounded spawn on the XY plane, with Phase 2 framing;
  - a planted stance foot while running: per-frame drift up to 0.02 units, with a mean of no more than 0.006;
  - the ledge, reached with one jump;
  - all three strikes landing, with the saber in front during each active window;
  - the cleaver rising before the swing, and a dodge through it;
  - an undodged swing hitting once and playing the hurt pose;
  - a full draw before release, with arrows aimed at the hunter;
  - arrows at 4.5 units/s, at least 3.2 s apart;
  - a non-lethal finisher, with real chain input on the ledge. It knocks the archer more than 1.5 units back with a hop, within the leash. It cancels the draw, fires no shot during the stagger and hides the nocked arrow. The archer then faces the hunter and draws again;
  - a lethal finisher that still launches the archer;
  - defeat and retry resetting the spawn, camera and enemies;
  - the exit lantern lighting after the road is cleared;
  - no foreground object covering the feet line anywhere in the fighting span.
- **Captures** — All seven capture tests passed (`game/Logs/ForestCapture.xml` and `BoneCapture.xml`). They wrote frames and contact sheets at 1920×1080 and 60 FPS to `game/Recordings/Phase3A/`: overview, run, turn, jump, strikes, windup and hit, retry, dodge-through, archer draw and `41_archer_knockback`.
  - The new `42_bone_arrow_flight` shows a bone in mid-flight over the road at 1080p. `43_bone_arrow_flight_720p` renders the same frame at 1280×720.
  - In both, the bone reads as a white shape with a knuckle and a point against the mist. The old arrow shaft was about 2 px thick at 1080p.
- **ProjectChecks** passed with the scenes ForestEncounter, CombatRoom and FirstRoom.
- **Windows build** — The release build `game/Builds/Phase3A/AIGC.exe` was rebuilt with the second review fixes. A scripted smoke test sent real key presses on a 2560×1600 display at 150% scaling. The registry still held the windowed 1280×720 mode.
  - The player launched without arguments. It logged the restored windowed mode and opened borderless fullscreen at 2560×1600.
  - Esc, Up and Enter switched to a centred 1920×1080 window.
  - Esc, Down and Enter returned to fullscreen.
- **Earlier build checks**
  - In a windowed launch, it opened in the forest with the "Follow the forest road east." hint.
  - A short windowed benchmark (`-benchmark-warmup 1 -benchmark-seconds 3`) loaded CombatRoom by itself and wrote its report (`game/Logs/BenchmarkRedirect.txt`).
  - Both that run and the Phase 2 build show a stall of about 2.2 s just after a 1 s warm-up. The standard 5 s warm-up excludes it.
- **User playtest** — The first build held a steady 60 FPS in the forest. Resolution, device and frame times were not recorded.
- **Untested**
  - nobody has played the second review fixes;
  - there is no record of a physical gamepad;
  - mouse clicks on the pause menu have not run in the player;
  - more than one monitor and Alt+Enter have not been tried;
  - frame pacing in native 2560×1600 fullscreen has not been measured. The earlier benchmark used 1920×1080;
  - forest frame pacing was not measured, since the benchmark measures CombatRoom only, and memory was not measured;
  - the full 25 s benchmark has not run on the new build;
  - there is no audio.

## Known look issues

- The soil band below the road takes about a quarter of the frame. That comes from the Phase 2 camera height and tilt.
- The pine canopies are heavy at the top of the frame, and the stone ledge face is still fairly bright.
- The surcoat is four rigid panels that swing with the thighs, not cloth. A test checks that the panels clear the thighs at rest. Clipping while moving is not measured. In the run, the trailing saber still crosses in front of the surcoat on the camera side. Raise the low guard or carry the blade higher if it bothers the user.
- The knight uses flat colors with no textures (tuned in this pass to neutral forged steel and matte surcoat, resolving the blue-steel cast). The fur collar is built from teardrop tufts and reads as clumps, and the pauldron lames flare slightly up close. Tune geometry in [phase3b_opus_knight.py](../art/blender/phase3b_opus_knight.py) and materials via [ForestEncounterBuilder](../game/Assets/_Project/Editor/ForestEncounterBuilder.cs) + **Tools > AIGC > Forest > Apply Character Materials**.
- The duelist and the goblins use tuned flat colors without textures. The duelist's coat tails and the goblins' loincloth flaps are rigid panels that swing with the thighs, as on the knight. The melee goblin's cleaver plank issue is resolved in this pass.
- The scene file is about 2.4 MB, because generated meshes are serialized in it.

## Placeholder requests

None of these block the Phase 3A gameplay checks. The final column notes the visual checks each one prevents. The references live in the ignored local folder `scratch/art-demo/selection-01/`. Keep each replacement's pivot, facing (+X, right side toward the camera), scale, joint names and collider size.

| Asset | Purpose and reference | Views or poses | Size and framing | Transparency | Placeholder | Blocks |
| --- | --- | --- | --- | --- | --- | --- |
| Hunter turnaround | Delivered for both variants as `scratch/art-demo/agy-neon-03/` with its `blender-pack/`. Modelled in `knight_opus.blend` and `duelist_opus.blend` under `art/characters/hunter/`. `hunter_blockout.blend` is the superseded 3A source | Delivered | Full body, feet on a baseline. The 0.8 × 1.64 collider fits from the boots to the helmet crown, with the crest above | Transparent background | `KnightOpus.fbx` and `DuelistOpus.fbx` | Nothing |
| Melee goblin sheet | Delivered in agy-neon-03. Modelled in `art/characters/goblins/goblin_blade_opus.blend` | Delivered | Fits a 0.8 × 1.4 collider, with the cleaver extending about 0.55 units | Transparent | `GoblinBladeOpus.fbx` | Nothing. Pose sheets at full windup would still help tune the poser |
| Archer goblin sheet | Delivered in agy-neon-03. Modelled in `art/characters/goblins/goblin_archer_opus.blend` | Delivered | Hurtbox about 0.62 × 1.36. Bow about 1 unit tall | Transparent | `GoblinArcherOpus.fbx` | Nothing. Draw and release pose sheets would still help tune the poser |
| Forest background layers | Painterly far ridges, canopy and sky behind the mist. `03-forest-Neon.png` | Separate far, mid and canopy layers | Each strip about 3840 × 1080, covering camera travel over x = 0–40 plus parallax | Alpha on the mid and canopy layers | Pine and ridge props, `MistFar`, `MistMid` and `Sky` materials, `Forest/Meshes/SkyGradient.asset` | Mood match with the reference. Depth separation can be judged now |
| Ground textures | Road soil, moss lip and rock cut face | Tileable top-down swatches | 1024² each | None | `ForestFloor`, `Dirt`, `Moss`, `MossLip`, `Rock` and `RockShade` materials | Surface detail only |
| Slash and arrow trail sprites | Strike arcs and arrow trail | Strip textures | About 512 × 128 | Alpha | `BladeTrail` with the `Trail` material | Final hit feel. Readability can be judged now |

The 3C blacksmith portrait is not needed yet.

## Side effects to watch

- Batch Play Mode runs and builds re-serialize `PC_RPAsset`, `Mobile_RPAsset`, the URP global settings, `DefaultVolumeProfile`, `GraphicsSettings`, `MultiplayerManager`, `ProjectSettings` and `Materials/Vital.mat`. They can also add `ProjectSettings/Packages/com.unity.dedicated-server/`. These changes are format-only. Restore them before staging.
- [Combat room regeneration](../game/README.md#combat-room-regeneration) replaces the whole build list. It would drop ForestEncounter and make CombatRoom the startup scene again. Afterwards, put the forest back first in the list by hand. A forest reseed would also restore the entry, but it overwrites the scene.

## Next decision

**Art direction research** — [The forest comparison](rendering-study.md) and [concept plate](rendering-study/forest-directions.png) cover retro 2D, pixel actors on a 3D stage and the current rig with painted depth. Documentation only. The proposed next visual check is the same ledge fight with painted distance layers, followed by a pixel knight trial if desired. No style change has been approved or tested in Unity.

Next concrete steps:

- user playtests `game/Builds/Phase3B-Neon/AIGC.exe` (check parallax feel, moonlight framing, character/arrow readability, cleaver windup, Esc > Hunter look toggle and frame rate);
- refine backdrop/ground/ledge art or optionally replace the two remaining low-poly pitcher pine canopies based on playtest feedback;
- once satisfied, commit the Neon cleaver, material tuning and painted backdrop pass, then either start UV + stylized textures on `KnightOpus` or move into hit-stop/audio/second connected room.

If native fullscreen drops frames, cap the fullscreen render size at 1920×1080.

## Phase 2 baseline

The Phase 2 Windows build `game/Builds/Phase2/AIGC.exe` starts in CombatRoom. Its route runs from a training dummy to a pursuer, then a sentry, then both together.

The benchmark ran in the release build, fullscreen at 1920×1080 on a 165 Hz display, with an RTX 4060 Laptop GPU and D3D12. It recorded 20 s of bot-driven combat: average 59.9 FPS, p95 16.77 ms, p99 16.91 ms and max 18.25 ms (`game/Logs/FramePacing.txt`). [FramePacingProbe](../game/Assets/_Project/Runtime/FramePacingProbe.cs) loads CombatRoom by name for the benchmark.

Still open from Phase 2:

- device coverage was not recorded;
- timings are first-pass values;
- there is no audio or hit-stop;
- the template actions Previous and Next share D-pad left and right with Move.

**Later integration** — The proposed slice joins the border village and the forest at their horizontal edges. Follow the [collaboration rules](../AGENTS.md#parallel-work-and-scene-ownership), and test a round trip with entry points, camera bounds and retained state. If the startup scene changes again, check that the benchmark still loads CombatRoom.
