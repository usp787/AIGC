# From one forest road to a connected world

Level design study · 23 December 2026 · Companion: [character quality study](character-quality-study.md) · World: [outline](worldview.md), [village concepts](../art/concepts/border-village/README.md)

**Build a 12-room gray-box slice before dressing more scenery.** It runs village, forest, castle gatehouse, then back to the village roofs with a new ability. That tests the promise in our [README](../README.md): beat a boss, earn a movement ability, return to a place seen earlier. The current forest road can become one of its rooms.

**The rule to take from every source:** show the lock before the key. Players should want to reach a place before they can.

## What developers say

| Idea | Source | Use in our game |
| --- | --- | --- |
| **Show the locked place first, somewhere memorable.** Teach early that an ability widens the map. | Koji Igarashi on *Symphony of the Night*, GDC 2014, reported by [4Gamer](https://www.4gamer.net/games/999/G999903/20140322009/) and [Dengeki](https://dengekionline.com/elem/000/000/826/826253/) | A lit church loft with a chest, visible in the first minute and out of reach |
| **A dead end must pay.** | Igarashi, [Gamasutra](https://www.gamedeveloper.com/design/father-and-s-o-n-iga-talks-metroidvania-) | Every side path ends in an item or a shortcut |
| **A boss must be beatable without damage by the person who built it**, with every attack readable from its wind-up. | Igarashi, [Famitsu](https://www.famitsu.com/news/201403/22050353.html) | Acceptance test for the gatehouse boss |
| **Hub near the top, crossroads under it, everything wrapped around that.** Block out in plain tiles, test jumps, then art, then enemies. | Team Cherry on *Hollow Knight*, [PC Gamer](https://www.pcgamer.com/how-to-design-a-great-metroidvania-map/) | Village, then a shrine crossroads one short trip away |
| **Think of a place, not a level.** Let one landmark be felt from far away. | Team Cherry on *Silksong*, [ACMI](https://www.acmi.net.au/stories-and-ideas/from-ludum-dare-to-pharloom/) | The castle silhouette appears at the crossroads and grows |
| **Four steps:** learn safely, use it in a harder case, twist it, show mastery. | Koichi Hayashida on *Super Mario 3D Land*, [Gamasutra](https://www.gamedeveloper.com/design/the-structure-of-fun-learning-from-i-super-mario-3d-land-i-s-director) | Rooms R10 to R12 teach the new ability in this order |
| **Checkpoints about one per area, never more than seven screens apart.** A boss sits near a shortcut back. | The Game Kitchen on *Blasphemous*, [Game Developer](https://gamedeveloper.com/design/how-i-blasphemous-i-level-design-iterates-on-classic-metroidvanias) | Our save spacing limit |
| **Let players pin a picture of a blocked path to the map.** Once taught, every playtester used it. | Rémi Boutin on *The Lost Crown*, [Microsoft](https://developer.microsoft.com/en-us/games/articles/2025/03/prince-of-persia-the-lost-crown-accessibility/) | A cheap memory aid when we add a map |
| **Fix the world by hand.** Pure procedural layout was "illogical, chaotic". Budget enemies by density and let tight rooms change the fight. | Sébastien Bénard on *Dead Cells*, [Game Developer](https://www.gamedeveloper.com/design/building-the-level-design-of-a-procedurally-generated-metroidvania-a-hybrid-approach-) | Hand-made rooms. No generator for 12 rooms. |
| **Keep ordinary jumps from moving the camera**, look ahead on runs, zoom out to frame a boss. | Itay Keren, [Scroll Back](https://www.gamedeveloper.com/design/scroll-back-the-theory-and-practice-of-cameras-in-side-scrollers) | Our camera only follows with damping today |

## Our moves set the room sizes

Calculated from [PlayerMotor](../game/Assets/_Project/Runtime/PlayerMotor.cs), [DodgeRules](../game/Assets/_Project/Runtime/Combat/DodgeRules.cs) and the prefab's gravity, stepped at 50 Hz. Confirm in Unity.

| Move | Reach |
| --- | --- |
| Single jump | 2.4 units up, 5.8 across |
| Jump with a dodge at the top | 8.6 across, up to 9.7 with perfect timing |
| Double jump, if the second equals the first | 4.8 up, 11.5 across |
| Double jump with a dodge | Up to 15.6 across |
| View | 18.1 × 10.2 units. The heroine stands 1.64 tall. |

Coyote time and the width of her body can add up to about 1.5 units to any gap.

- **Lock by height, not by width.** The dodge already works as an air dash, so wide gaps leak. A single jump can never climb 3 units.
- **Comfortable sizes.** Steps up to 1.0, ledges of 1.9, gaps of 3 to 4.5. A gap of 7.5 asks for the dodge.
- **Avoid ambiguous sizes.** Ledges of 2.3–2.9 and gaps of 8.5–11 look possible and usually are not.

## What to fix in the current forest road

- **The archer can shoot from off screen.** The encounter starts at x = 10 and he stands at x = 28.2, about 18 units away. The player sees about 9 units to each side. [Sentry](../game/Assets/_Project/Runtime/Combat/Sentry.cs) begins aiming at once and never checks whether he is visible. Hold fire until he is on screen.
- **Both enemies wake together.** One trigger engages the melee goblin and the archer. Introduce each alone, then combine them.
- **The road is one flat line.** The room is 40 units long, a little over two screens, with a single ledge. There is nothing to read, choose or come back for.

## Rooms that show the character

These are proposals. I found no published figures for camera zoom or character size.

| Moment | View height | What it is for |
| --- | --- | --- |
| Fighting and exploring | 10.2, as now | The heroine fills about 16% of the height |
| Quiet rooms, village, dialogue | 7.5–8 | About 21%. Idle, hair and mantle movement read best here. |
| Vista or boss | 12–14 | Shows scale and the edges of the fight |

- Change the view between rooms or at rest, never during a jump or a fight.
- Give each quiet room a flat stretch of 6–8 units, a calm darker background and one warm light. This is where the new shading will be judged.
- Igarashi warned that a larger hero makes a weapon [reach too far across the screen](https://www.famitsu.com/news/201403/22050353.html). Keep the saber's reach in mind before zooming in on fights.
- Check every room in greyscale. The walkable edge and the heroine should read first.

## Proposed slice

The new ability is a **double jump**: one number to tune, a clear "too high" signal and a strong pose. A wall kick would suit the castle, but it needs wall poses and marked surfaces.

```text
R1 Village ── R2 Fields ── R3 Forest road ── R4 Fallen trees ── R5 Shrine ── R6 Ravine ── R8 Broken bridge ── R9 Boss
▲                          ▲                                    │   ▲                     │                   │
│                          └── R7 Hollow ───────────────────────┘   └── R10 Stair shaft ──┼───────────────────┘
│                                                                                         └── R12 Crossing ──► Castle
└── R11 Canopy walk ◄── from the upper ledge at R5
```

| Room | Screens | Purpose | Enemies | Lock or shortcut |
| --- | ---: | --- | --- | --- |
| R1 · Village street | 3 | Hub and save. Smith, church, tavern. | None | **Church loft 3.6 up**, chest in plain sight |
| R2 · Fields and gate | 2 | Safe run, first ledges, saber on a post | None | Drop of 3–4 on the way out, ladder back |
| R3 · Forest road | 2.2 | Dodge and three-hit chain | Melee alone, then archer alone | Barred door seen from the wrong side |
| R4 · Fallen trees | 2.5 | Gaps of 3, 4.5 and 7.5. Falling costs time, not health. | One melee at the end | A small secret on the low path |
| R5 · Wayside shrine | 1.5 | Save, rest, first castle silhouette | None | **Upper ledge 3.6 up** |
| R6 · Ravine | 2 | Jump while reading arrows | Archer, then archer and melee | Main path |
| R7 · Charcoal burners' hollow | 2 | Optional, hard but fair | Two melee, one archer | Item, then opens the R3 door |
| R8 · Broken bridge | 2 | Quiet vista and save. The camera pulls out. | None | **Gap of 11.5 with the far side 3.0 higher.** A side stair leads on. |
| R9 · Gatehouse yard | 1.3 | Boss with three readable attacks, no pits | Boss | Gives the double jump |
| R10 · Collapsed stair | 1 × 2 | **Learn:** the only way out is a 3.6 ledge | None | Drops to the R5 upper ledge |
| R11 · Canopy walk | 3 | **Develop and twist:** double jump, archers, then with the dodge | Two archers, one melee | Ends on the village roofs, at the **church loft** |
| R12 · Bridge crossing | 1.5 | **Master:** double jump and dodge over the R8 gap | One melee on landing | Castle gate, end of the slice |

R8 holds before the boss because a single jump cannot climb 3 units. After it, a double jump alone covers about 9.4 units at that height, or about 10.9 with coyote time and body width. With a dodge it covers 12.9. The gap is therefore 11.5, so that both moves are needed.

The R1 street matches the tavern-to-gate stretch in the [handoff's next village check](handoff.md#starting-village-concepts).

### Pass before any art

1. Without the double jump, nobody reaches the loft, the upper shrine ledge or the far side of the bridge, including by knockback or by standing on enemies.
2. Every required jump works from a take-off 0.3 units early.
3. No save is more than seven screens from the last. The boss is at most 10 seconds from a save.
4. From gaining the ability to landing at the shrine takes about a minute or less.
5. No enemy attack starts outside the view.
6. The builder beats the boss without taking damage.
7. Every exit works in both directions without bouncing back.
8. At least four of five new players mention the loft or the bridge unprompted after getting the ability.

**Build order.** One test room for measuring jumps, then R3 to R5, then R8 to R10, then the rest. Keep each room in its own scene, as [AGENTS.md](../AGENTS.md#rooms-and-reusable-assets) asks.

## Where AI helps with levels

- **Useful now.** Drafting and criticising the room graph as data, mood paintings, and far background layers like the ones we already have. An ordinary script can check that each room is reachable with and without the ability, and a scripted jumper can test gaps in Play Mode.
- **Not worth it yet.** Generated collision, enemy placement or fun ratings. A December 2026 benchmark says full game-building agents are ["far from reliably producing complete games"](https://arxiv.org/abs/2612.01413) (abstract only).
- **How studios use it.** In a [November 2026 survey](https://www.gamedeveloper.com/production/genai-using-developers-say-they-mostly-use-it-for-research-and-brainstorming-), 40% of developers used generative AI at work. Of those, 73% used it for research and brainstorming and 6% for content players see.

## Limits of this study

- Igarashi's talk comes from press reports, not the recording. For *Celeste* only the talk abstract was readable, so it is not used. Nothing usable turned up for *Nine Sols*, and *Boss Keys* transcripts could not be opened.
- The room list, zoom levels, timing limits and the slice itself are our own design. None of it has been built or played.
