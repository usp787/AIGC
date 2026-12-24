# Can our AI pipeline make a character as good as a hand-made one?

Research note · 23 December 2026 · [Offline mock-up](character-quality-study/gap_test.py) · Companion: [level design study](level-design-study.md) · Earlier: [modeling routes](character-modeling-ai.md), [forest rendering study](rendering-study.md)

**At our gameplay camera, probably. In close-up, no.** I found no shipped game, study or independent test that shows an AI-generated 3D hero equal to an excellent artist-made one. I also found no fair test that rules it out. The strongest hand-made characters rest on decisions a generator does not make: which shapes read at game size, where shadows fall, which parts move separately and how each attack is posed.

**Most of what looks wrong with our heroine sits in those decisions, and we can change them with tools we already have.** An offline mock-up with the same AI mesh and the same pose gets much closer to [plate C](../art/concepts/royal-incognito/c-first-rustle.png) by changing only the shading and adding a separate mantle and ponytail. Try that in Unity before generating another model or repainting the face again.

**Update, same day:** the shading now runs in Unity as a third look, without the separate parts. [Results in the game](#first-result-in-the-game).

**One blocker, if the game is ever released.** The licence of the model behind the current heroine forbids using or distributing its output in the EU, the UK and South Korea. [Details below](#licence-problem-in-the-current-heroine).

## What is wrong with the current heroine

![Four versions of the same lunge at 1080p game size, in colour and in greyscale: the current game, the same mesh with new shading, the same with a separate mantle and hair, and the concept painting.](character-quality-study/gap-at-game-size.png)

*View at 100% to see the real game size. B and C are Blender mock-ups placed on a game capture. They have no fog, bloom or grading, and the forest behind them is a different stretch from A. [Larger view of the mesh](character-quality-study/gap-close.png).*

| Cause | Evidence in our project | Visible at game size? |
| --- | --- | --- |
| **Realistic material on an illustrated design.** | [HeroineSurface](../game/Assets/_Project/Forest/Heroine/HeroineSurface.shader) is 72% standard PBR and 28% painted shading, with one material for skin, hair, cloth and leather. The *Shin Megami Tensei V* team names this failure: PBR on an illustration-like character gives a ["doll-like look"](https://cgworld.jp/article/unique-characters-and-demons-aimed-at-reproducing-the-original-illustrations-shin-megami-tensei-v.html). | Yes |
| **She blends into the forest.** | In the idle capture her average lightness is L* 34, against 35 around her. The trousers are 12 points darker than their surroundings and only the tunic stands out. In the lunge, 44% of her pixels are close in colour to the average around her. | Yes |
| **The design shrank at each step.** | Plate C has a long streaming mantle and a full ponytail. The H01 turnaround cut the mantle to hip length. The generated mesh fused it into a capelet and curled the hair into a short lump. | Yes, most of all in motion |
| **The rig is too simple for the poses.** | 19 bones: one spine joint, no collarbones, fingers or twist bones. When the sword arm rises, tunic-coloured skin stretches onto the sleeve. The fingers splay instead of gripping the saber. | Partly |
| **Strikes arrive late and land softly.** | Hits count from 60 ms, but [the pose](../game/Assets/_Project/Runtime/Presentation/HunterPoser.cs) eases in over the whole 100 ms active window and reaches full extension as it closes. There is no freeze on impact. | Yes |
| **The face.** | Soft paint, hair colour on the forehead, a Western semi-realistic face instead of plate C's. On screen it is about 14 px wide. | Barely. Severe in close-up |

**These are not the cause:**

- **Triangle count.** We have 40,000. *Guilty Gear Xrd* used [about 40,000 per character](https://www.4gamer.net/games/216/G021678/20140703095/).
- **Size on screen.** She takes about 17% of the screen height. Rough measurements of store screenshots give 19–21% for *Bloodstained*, 15–19% for *The Lost Crown* and about 15% for *Dead Cells*.
- **The finisher's pose.** At full extension it already matches plate C.

### What the mock-up shows

| Version | Median colour distance from surroundings | Pixels close to the surroundings |
| --- | ---: | ---: |
| A · game now | 16.0 | 44% |
| B · new shading | 22.8 | 32% |
| C · plus mantle and hair | 27.6 | 23% |

The separate parts also enlarge the silhouette by about 30%. [compare.py](character-quality-study/compare.py) reproduces the numbers. The outline of A was traced by hand and the backgrounds differ, so treat them as a direction. The greyscale row shows what is still unsolved: the legs and mantle remain close to the forest in value.

B uses six hand-picked region colours, normals from a smoothed copy of the mesh, two tones per colour, a cool rim and a dark outline. The face keeps its current paint. The mantle and hair in C are simple scripted shapes, not finished assets. Nothing here has run in Unity or moved.

## What excellent teams decide by hand

| Decision | What they did | Meaning for us |
| --- | --- | --- |
| **Design for the game camera** | Arc System Works built a separate battle head because faces are drawn small in play. Millia's battle model has [deliberately larger eyes](https://www.4gamer.net/games/216/G021678/20140703095/). Hands and feet are [enlarged](https://www.famitsu.com/news/201508/27087024.html) so hits read. | Judge at 190 px. Enlarge hands, boots, hair mass and brow line. Keep a separate face for portraits. |
| **Value before colour** | Valve's [Dota 2 guide](https://help.steampowered.com/en/faqs/view/0688-7692-4D5A-1935): darkest at the feet, lightest at the upper body and head, contrast near the chest, large quiet areas. "Details that are too small simply become noise." | Rework her values in greyscale, inside our forest. |
| **Simple shadows on complex shapes** | Xrd kept the 40,000-triangle shape but copied normals from simpler ones. Sol's trousers take theirs from [a plain cylinder](https://www.4gamer.net/games/216/G021678/20140703095/). Its characters use no normal maps. | An AI mesh is noisy, so this matters more for us. Our baked normal map works against it. |
| **Shadow colour is chosen** | Xrd paints a [shadow tint](https://web.archive.org/web/20160303222647/http://www.ggxrd.com/Motomura_Junya_GuiltyGearXrd.pdf) per area. *Team Fortress 2* shadows [go cool, not black](https://cdn.cloudflare.steamstatic.com/apps/valve/2007/NPAR07_IllustrativeRenderingInTeamFortress2.pdf). | Warm red shadows on skin and mantle, cool ones on cloth. |
| **The hero has her own light** | Each Xrd character carries [a light vector](https://web.archive.org/web/20160303222647/http://www.ggxrd.com/Motomura_Junya_GuiltyGearXrd.pdf) set for its pose. *Team Fortress 2* adds a rim that ignores level lights. | Put a fixed key direction and a much stronger rim in our shader. |
| **Character and background are one problem** | *Bloodstained*'s 2019 overhaul was reported as [lighting, textures and backgrounds](https://www.gamesradar.com/bloodstained-art-style/). I found no source saying Miriam was remodelled. | Keep the area behind her calm and at a different value. |
| **Attacks are posed, not blended** | *Dead Cells* used a ["very basic"](https://www.gamedeveloper.com/production/art-design-deep-dive-using-a-3d-pipeline-for-2d-animation-in-i-dead-cells-i-) model and put the effort into key poses. Extra frames go before or after a key, "Never in-between". | Spend on contact poses before mesh detail. |

**Scale matters when picking a target.** Xrd had [25 in-house staff, 12 of them designers](https://www.4gamer.net/games/216/G021678/20140703095/), about 100 people with outsourcing, and 400–600 bones per character. *Hades*' sculpt, colour blocks and [painted line work](https://gamedeveloper.com/art/learn-how-supergiant-brought-i-hades-i-hand-painted-characters-to-life), or *Dead Cells*' simple model with strong poses, is the more useful bar. I found no confirmed cost per character for any of these games.

## Can AI match it today?

| Viewed | Verdict | Why |
| --- | --- | --- |
| Still, at game size | **Plausible with art direction** | Most generator flaws fall below what the player can see. Silhouette, values and parts still need a person or a script to decide them. |
| Moving, at game size | **Not straight from a generator** | Fused layers, missing joint loops and automatic weights show in runs and lunges. Separate parts and corrected weights should close much of this. That is our inference. |
| Close-up or cutscene | **No** | Faces, hands, hair and expressions still need an artist. |

- **Best independent evidence.** A [2026 HAW Hamburg thesis](https://reposit.haw-hamburg.de/bitstream/20.500.12738/19833/1/MA_A_comprehensive_study_of_the_processes.pdf) took one character from AI concept to Tripo mesh to Mixamo rig in about 3.5 hours. Sixteen game artists judged it, partly on video. Half were unsure whether AI was used, and half found its colour and shading "somewhat inconsistent" with the reference game. Shoulder deformation was visible up close but not from the game camera. There was no artist-made version to compare.
- **Shipped use is thin.** The one released game I found that discloses AI 3D people is [*Golf Course Architect Tycoon*](https://store.steampowered.com/app/5007720/), with small background figures and hand-made or licensed animation. I found no AI-generated 3D hero.
- **Generator tests skip our problem.** The most detailed [three-way comparison](https://hackernoon.com/how-i-stress-tested-3-ai-3d-generators-on-the-same-inputs-what-the-numbers-actually-show) is by a Meshy employee and leaves out rigging, animation and engine use. [Voyager's retopology test](https://voyager.so/blog/ai-retopology) found no automatic tool that gives animation-ready loops. Tencent itself is quoted calling Hy3D 3.6 output ["a high-quality starting draft"](https://blendedboris.com/our-blog/tpost/hunyuan-3d).
- **Players and artists care.** Steam requires disclosure of content ["created with the help of AI tools during development"](https://partner.steamgames.com/doc/gettingstarted/contentsurvey), so our heroine needs it, even after hand cleanup. In the [January 2026 GDC survey](https://gdconf.com/article/gdc-2026-state-of-the-game-industry-reveals-impact-of-layoffs-generative-ai-and-more/), 64% of visual and technical artists called generative AI negative for the industry.

### Licence problem in the current heroine

Section 5(c) of the [Hunyuan3D 2.0 licence](https://github.com/Tencent-Hunyuan/Hunyuan3D-2/blob/main/LICENSE) says you must not "use, reproduce, modify, distribute, or display" its output outside the licensed territory. The territory excludes the EU, the UK and South Korea. As I read it, a worldwide Steam release could not include this mesh. This is not legal advice.

It is fine as a test bed. A release model should come from a hand-made mesh or a tool with suitable terms, such as [TRELLIS.2](https://github.com/microsoft/TRELLIS.2) (MIT, with the renderer caveat in the [modeling note](character-modeling-ai.md#open-models-worth-testing-december-2026)). Tencent's HY-Motion carries the same regional limit.

## Motion

**The timing fix is free and comes first.** The best side-view action games reach the strong pose early and hold it. Ours arrives at the end of the hit window. Suggested starting values, to tune by feel:

| Change | Start with | Based on |
| --- | --- | --- |
| Reach the contact pose | 1–2 frames into the active window, then overshoot and hold | *Dead Cells* key poses |
| Freeze on hit | 3–4 frames on strikes 1 and 2, 6–8 on the finisher | [Sakurai](https://sourcegaming.info/2015/11/11/thoughts-on-hitstop-sakurais-famitsu-column-vol-490-1/): both sides freeze and stronger hits freeze longer. Versus fighters use [about 9–13](https://sonichurricane.com/?p=1043), too long against groups. |
| One exaggerated frame | A smear or stretched pose between wind-up and contact | [Bleja's animation tips](https://www.gamedeveloper.com/design/5-tips-to-make-your-game-animations-better) |

Freeze the combo clock and the poser together, not the global time scale, so input and pausing keep working.

**Then give the poser better poses to aim for.** Keep `ComboChain` in charge of time, and keep the foot IK and springs. Add five or six full-body key poses per strike, stored as joint rotations. Today's planar angles would discard most of an authored pose, so the poser needs full rotations first.

| Source of poses | Terms | Fit |
| --- | --- | --- |
| [Quaternius Universal Animation Library 2](https://quaternius.itch.io/universal-animation-library-2) | CC0 | Sword combos split into hits and recoveries. Try this first. |
| [Kimodo SOMA-RP v1.2](https://huggingface.co/nvidia/Kimodo-SOMA-RP-v1.2) (NVIDIA text-to-motion) | "Ready for commercial use" | Under 3 GB of VRAM with the text encoder on the CPU, so it may run on the laptop. No useful hands. Untested here. |
| [Cascadeur Indie](https://cascadeur.com/plans) | $96 a year at list price, revenue under $100k | For a person posing by hand. The free plan is non-commercial. |
| [Mixamo](https://helpx.adobe.com/creative-cloud/faq/mixamo-faq.html) | Reported royalty-free in games. I could not open the FAQ. | Familiar, generic clips |
| GVHMR, LaFAN1, Bandai Namco motion data | Non-commercial | Do not use |

AI and mocap clips usually run at 30 fps, so our 60 ms wind-up is under two frames. They can supply poses, not our timing. A recent [five-day sword animation test](https://khiet7.substack.com/p/cho-ai-agent-lam-fatality-mortal) with these tools found the same limits: key poses that looked right one by one but lost weight in motion, and trouble keeping the sword in the hand.

For weights, [SkinTokens](https://github.com/VAST-AI-Research/SkinTokens) (MIT) can skin a mesh to an existing skeleton, which would keep our joint names. It needs 14 GB, so a Colab L4. Expect to correct shoulders and hips by hand.

## What our pipeline can reproduce

| Route | Can we do it now? | Verdict |
| --- | --- | --- |
| **1 · Illustrated 3D** — current mesh, stylized shader, separate mantle and hair, better strike poses | Yes. Local, with no uploads or fees. The mock-up shows the direction. | **Do this first** |
| **2 · New sculpt built for route 1** — game-size turnaround, body and head without cape or ponytail, a generator with release-safe terms | Yes, with approval for Colab and uploads | Second, once route 1 has proved the look |
| **3 · 3D rendered to sprites**, as in *Dead Cells* | Yes, as the [rendering study](rendering-study.md#if-we-choose-pixel-characters) describes | A style choice. It does not repair a weak design or weak poses. |
| **4 · AI video or sprite sheets for the hero** | Not reliably. A sprite-tool vendor admits video models ["morph the character"](https://dev.to/1213181051/i-got-tired-of-drawing-24-frames-for-every-run-cycle-so-i-built-an-ai-tool-to-generate-2d-sprite-3oig), and I found no good evidence on turning or combos. | Skip |
| **5 · Arc System Works' level** — hundreds of bones, every frame posed | No | Borrow the shading rules only |
| **6 · Commission an artist** for the hero | Outside the pipeline | The fallback if route 1 is rejected. No quotes gathered. |

### Shader changes for route 1

Starting guesses. Try the first three together on one frame, since they only change existing values.

| Change | From → to | Purpose |
| --- | --- | --- |
| Painted share, `_Paint` | 0.28 → 0.75–0.9 | Removes the doll look and gives her a brightness floor |
| Rim, `_RimStrength` | 4–6 times brighter, narrower | Separates hair and shoulders from the dark forest. Needs a wider property range or a brighter rim colour in the shader. |
| Baked folds, `_BumpScale` | 0.85 → 0.2–0.3 | Calms noise that breaks up clean shadows |
| Region colours with chosen shadow tints | One albedo → about six regions | Value design. The largest gain in the mock-up |
| Smoothed normals for shading | None → from a smoothed copy, simpler still for face and hair | Clean shadow edges |
| Outline as an expanded back-face shell | None → about 1–1.5 px in a dark local colour | Restores plate C's ink line. A black line would vanish in the forest. |

- **Keep our shader.** It carries the hit flash and dodge tint. [NiloCat's URP example](https://github.com/ColinLeung-NiloCat/UnityURPToonLitShaderExample) (MIT) is a good reference for the outline pass. [Unity Toon Shader](https://github.com/Unity-Technologies/com.unity.toonshader) is worth an A/B test, and its changelog mentions a Unity 6.7 fix. Neither has been compiled here.
- **A hero-only Unity light will not work yet.** None of our shaders declares light layers, so it would also light the ground. Put the key direction in the hero shader first.
- **Leave out** face shadow maps, eye shading and hair highlight rings until there is a dialogue camera. They are nearly invisible at this size.

## Proposed order

Step 1 is approved: the user played it and said it has the feel of a popular indie game. Step 2 is built, together with matching goblins, and was changed after the user's first look. Step 3 has a first version for all three strikes. Both wait for a playtest. Step 4 has not started. Each step has a stop point.

1. **Shader test in ForestHeroine.** Add the changes as a third look beside the current two. *Pass:* you prefer it in a normal playthrough at 1080p, and the greyscale capture separates head, chest and legs from the forest. *Fail:* if she still looks wrong at game size, the design is the problem. Go to step 4.
2. **Separate mantle and ponytail** with their own bone chains on the existing springs. Hide the fused versions. *Pass:* run, stop, turn, lunge and dodge without clipping, in both directions, and the archer's arrow stays readable.
3. **One strike, done properly.** Early contact pose, hold and hit freeze on the finisher. *Pass:* it feels better blind, and the combat tests still pass with the same damage timing.
4. **New hero model** with release-safe terms. Draw a new turnaround first: larger hands and boots, simpler tunic, the mantle and hair on separate sheets, and collarbone, finger and twist joints planned in. Compare one AI sculpt with one commissioned quote.

**Stop repainting the face for now.** It has already taken several passes and is the least visible flaw in play. Use a 2D portrait for dialogue.

### First result in the game

![The sculpt look, the illustrated look and the illustrated look in greyscale, standing, by the campfire and in the lunge.](character-quality-study/looks-in-game.png)

*Game captures at 1080p, cropped. Same mesh, pose and place in each row.*

| Place | Look | Median colour distance from surroundings | Pixels close to the surroundings |
| --- | --- | ---: | ---: |
| Road | Sculpt | 18.3 | 36% |
| Road | Illustrated | 25.6 | 31% |
| Campfire | Sculpt | 12.7 | 59% |
| Campfire | Illustrated | 20.7 | 36% |

[compare_in_game.py](character-quality-study/compare_in_game.py) makes the figure and the numbers. They come from single frames and are not comparable with the mock-up table, which used another pose and a hand-traced outline. The greyscale column shows that head and chest now stand clear of the forest, while the legs still sit close to the ground. The frame rate did not change measurably. See the [game README](../game/README.md#illustrated-look) for how it is built.

Three starting guesses changed on the way. The rim is dimmer and wider than proposed, because a thin bright rim beside the ink line broke into dots at game size. The baked normal map is gone, not just weaker. The light colours are about 20% darker than in the mock-up, because the game's grading brightens it.

### Second result: mantle, ponytail and goblins

![Close views of the heroine from both sides and of both goblins, the heroine starting, running and stopping, and the goblins' attack warnings, chop and defeat.](character-quality-study/cast-in-game.png)

*Game captures at 1080p, cropped by [cast_in_game.py](character-quality-study/cast_in_game.py). The top row is a close camera. The rows below are enlarged from the game's own camera.*

- **Silhouette** — The mantle and ponytail stream behind her in a run and a lunge, and settle after a stop. Captures of run, stop, turn, lunge, dodge, jump and fall show no clipping that stands out at game size, in either direction.
- **Idle** — The mantle hangs mostly behind her, so she gains less when she stands still. Plate C shows more of it.
- **Goblins** — The same shader and ink line, on bodies fused from the old loose parts. The orange attack warnings and the archer's arrow stay readable.
- **Cost** — No measurable change in frame rate. See the [handoff](handoff.md) for the numbers.

### Third result: her moves and the first hit feel

![Close views of the heroine running, flinging her cape back, stepping into a dodge and landing each of her three strikes.](character-quality-study/motion-in-game.png)

*Game captures from a close camera, cropped by [motion_in_game.py](character-quality-study/motion_in_game.py). Rows: run and cape fling, dodge step, contact of the three strikes with the finisher in both directions.*

| Suggested above | First version |
| --- | --- |
| Contact pose 1–2 frames into the active window | Within 20 ms of its start, then an overshoot that settles |
| Freeze 3–4 frames, 6–8 on the finisher | About 4 frames (60 ms) and 7 frames (120 ms), for both sides |
| One exaggerated frame | A crescent smear behind the blade. Her body is not stretched. |
| Freeze the combo clock and the poser, not the time scale | Done. Presses during the freeze count, and a dodge breaks out of it. |

A spark, a shake and a recoil of the target were added. Hit windows and damage are unchanged, and the combat tests pass.

The user also asked for changes to step 2. Mantle and costume are now the same on both sides. The mantle lost its pale rim patch, and the saber no longer lights the road. The run keeps its speed with fewer, longer steps. A stop from a run ends with a cape fling, and the dodge is one step forward.

**Still missing from the hit feel:** sound, which the game does not have at all yet, a stop when she is hit, and any camera movement on impact.

## Limits of this study

- The mock-up is one still pose. The user has judged the illustrated look in play, and asked for changes to the mantle. The goblins, the new moves and the hit feel have not been judged yet.
- Screen-size percentages for other games come from one or two store screenshots each, with about 5 px of error.
- Several pages were read through a summarising tool. I checked the *Shin Megami Tensei V*, 4Gamer, Famitsu, *Dead Cells*, Steam, Hunyuan3D, SkinTokens, Kimodo and Quaternius wording against the page text.
- The Xrd slide deck's own host was down, and it was read from an Internet Archive copy.
- No primary source on character art turned up for *Metroid Dread*, *The Lost Crown* or *Silksong*, so they are absent from the craft table.
- Prices, licences and model versions change quickly. Check them again before spending or shipping.
