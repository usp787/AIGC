# The heroine's face: fix it, leave it blank, or use portraits?

Research note · 30 December 2026 · [Offline mock-up](character-face-study/face_options.py) · Earlier: [character quality study](character-quality-study.md), [modeling routes](character-modeling-ai.md)

**Do both, with one method.** Remove the painted face from the mesh, so she has clean flat skin in play. Lay a drawn face on top as a separate, swappable layer for moments when the camera comes close. Let 2D portraits with expression variants carry the emotion in dialogue.

**ComfyUI helps with the portraits, not with the 3D face.** Its 3D nodes run the same kind of generator that made the current head. Its image tools suit portrait variants well. We do not need it to fix the model.

**No generator I found makes a finished anime face in 3D.** The approaches that look right do not generate the face as sculpted detail with a baked texture. They start from a clean anime head and add eyes, brows and lashes as flat separate layers. The mock-up below does that on our own mesh.

**Status** — Version E is in the game since 30 December 2026, as the look [Drawn face (AI)](../game/README.md#drawn-face-look). The user has made it the default. The same portrait prompts ran in Gemini and GPT, and [Gemini was chosen](../art/concepts/heroine-portraits/README.md#result). For this study, nothing was installed or bought.

## What we can do with the current mesh

![Five versions of the heroine's face: the current paint, a blank face, a brow and eye stroke, a drawn face card, and the card with a smaller nose. Each is shown at game size on the forest road, from the side and in three-quarter view.](character-face-study/face-options.png)

*Blender renders of the mesh the game uses now. The top row is enlarged 1.3 times from 1080p game size and placed on an empty game capture. The card is a placeholder drawn by a [script](../tools/pipeline/draw_face_card.py), not final art.*

| Version | In play | Close up |
| --- | --- | --- |
| **A · Now** | Muddy. A realistic face on a drawn body. | Reads as another art style. This is the main fault. |
| **B · Blank** | Cleaner than A | Works from the side. Looks unfinished from the front. |
| **C · Brow and eye stroke** | Same as B | Reads as closed, smiling eyes. Not worth keeping. |
| **D · Drawn card** | Same as B | Matches the drawn body. The nose is still too large. |
| **E · Card and smaller nose** | Same as D, with a softer profile | The best of the five |

**In play, the choice between blank and drawn hardly shows.** At 1080p, eyes, brows and mouth visibly change about 14 pixels, because the camera sees her almost from the side. With the drawn forelocks it is about 80. Her outline matters more there than her eyes. Removing the current paint changes about 280 pixels.

**The same card gives expressions.** Only the picture changes. The mesh and the rig stay the same.

![The same head with neutral, angry, startled and soft expressions.](character-face-study/face-card-expressions.png)

### Why the current face looks wrong

- **The mesh has no eyes.** The [clay view](../art/characters/heroine/ai-sculpt/face/views/front_clay.png) shows a nose and two shallow dents. A [project on anime heads](https://github.com/dfeng111/style-matched-3d-head) names the same fault in general generators: "blank concave eye dents".
- **The paint is semi-realistic.** Our own [repaint prompt](../art/characters/heroine/ai-sculpt/face/README.md#f1-front) asked for a "semi-realistic" face with freckles and natural skin. The body was later redrawn in flat colours, and the face kept its paint.
- **The sculpt's bumps break the shadow.** From B onward, the mock-up bends the shading normals of the face toward a ball. That gives one clean shadow edge.

### What changed on the way into the game

The first mock-up had a jagged hairline and a lock that stuck out in profile. Seen in the game, its forehead also looked too large. [face_heroine.py](../tools/blender/face_heroine.py) now pushes the tips of two locks back, and the card also draws the forelocks, so the hairline is sharp. The figures above show this version.

![The painted face and the drawn face in the game, from the side and from the front.](character-face-study/face-in-game.png)

*Close-ups rendered by the game on the forest road. The play camera is much farther away.*

**Still wrong** — The jaw is flat underneath, the ears are blotchy, and the hair behind the forelocks is still the painted sculpt. That needs a new head.

## Does ComfyUI help?

ComfyUI is not installed on this laptop. It has an RTX 4060 with 8 GB of video memory, 16 GB of RAM and about 476 GB of free disk space.

| Job | Verdict | Why |
| --- | --- | --- |
| **Generate a better 3D face** | No | [TRELLIS.2 and Pixal3D](https://blog.comfy.org/p/trellis2-and-pixal3d-are-now-native) run natively since August 2026, but they are general generators. Comfy itself says closed services "still produce better results". I found no verified run on 8 GB. |
| **Expression variants of a portrait** | Yes | It can change only a masked face and leave the rest of the picture alone. That is what a portrait set needs. |
| **Split a portrait into layers** | Yes, worth a test | [See-through](https://github.com/shitagaki-lab/see-through) turns one anime picture into up to 23 layers, with eyes, brows, lashes and mouth apart. |
| **Drive it from Claude Code** | Possible | Comfy has an official [local MCP server](https://github.com/Comfy-Org/comfy-mcp), in beta. |

**It is not needed for her portraits.** Gemini drew all five expressions from one base portrait and [changed only the face](../art/concepts/heroine-portraits/README.md#result). ComfyUI pays off with many characters, or when the pictures must stay on this machine.

### Tools to use in ComfyUI

| Tool | Use | Fits 8 GB? | Terms |
| --- | --- | --- | --- |
| [FLUX.2 klein 4B](https://huggingface.co/black-forest-labs/FLUX.2-klein-4B) | Edit a portrait from reference images | Close. Comfy lists [8.4 GB](https://docs.comfy.org/tutorials/flux/flux-2-klein), so part of it would move to RAM. Files are about 12 GB. | Apache 2.0 |
| [Anima](https://huggingface.co/circlestone-labs/Anima) | Draw anime pictures from text | Not stated. It is a small model, with 2 billion parameters. | Model is non-commercial. Its pictures may be used in a paid game. |
| [See-through](https://github.com/shitagaki-lab/see-through) | Split a portrait into layers | Yes, with its own 8 GB scripts. The [ComfyUI version](https://github.com/jtydhr88/ComfyUI-See-through) needs about 16 GB by default. | Code Apache 2.0. [Weights](https://huggingface.co/layerdifforg/seethroughv0.0.2_layerdiff3d) allow commercial use with some use limits. |
| [VNCCS](https://github.com/AHEKOT/ComfyUI_VNCCS) | Full workflow for visual-novel sprites. Accepts an existing character. | Not stated | MIT. Its models have [their own terms](https://github.com/AHEKOT/ComfyUI_VNCCS/blob/main/MODEL_LICENSES.md). |
| [Qwen-Image-Edit-2511](https://huggingface.co/unsloth/Qwen-Image-Edit-2511-GGUF) | Edit while keeping the identity | Tight. The smallest advised version is 9.3 GB, shared between video memory and RAM. | Apache 2.0 |

**Avoid for a release:** Qwen-Image-2.1, which VNCCS uses for its emotion step. Its [licence](https://raw.githubusercontent.com/QwenLM/Qwen-Image-2.1/main/README.md) is for research. VNCCS can use Anima or Illustrious instead, but warns that Anima "can change character details too much".

A [hands-on test](https://lilting.ch/en/articles/see-through-anime-layer-decomposition) of See-through got clean eyes, brows and lashes. It merged the side ponytail into the back hair, which matters for our heroine.

### NovelAI and other anime models

**We could run the open NovelAI model, but it is not worth it.** The open one is old and may not be used commercially. The good one runs only on NovelAI's own site.

| | Open weights | NovelAI's site |
| --- | --- | --- |
| **Model** | [Anime V2](https://huggingface.co/NovelAI/nai-anime-v2), built on Stable Diffusion 1.5 | [V5](https://docs.novelai.net/en/image/models/) is current. "All newer models" than V2 [stay closed](https://journal.novelai.net/novelai-diffusion-v2-weights-release-b9d5fef5b9a4/). |
| **On our hardware** | Should fit in 8 GB, at 0.9 billion parameters. Colab is not needed. | Nothing to install |
| **Terms** | CC BY-NC-SA 4.0 on top of CreativeML Open RAIL-M. Non-commercial. | NovelAI [claims no ownership](https://docs.novelai.net/en/faq/) of the pictures and leaves the check before a commercial use to you |
| **Price** | Free | [$10, $15 or $25 a month](https://docs.novelai.net/en/subscription/) |
| **Same person, new expression** | Not built in | [Character Reference](https://docs.novelai.net/en/image/precisereference/), and an [Emotion tool](https://docs.novelai.net/en/image/directortools). Its page says that the changes "are not limited to the face". |

That last line is why it would not replace Gemini here. Gemini changed only the face.

**If we want an open anime model later, start with Anima.** It is newer, has 2 billion parameters, and its [terms](https://huggingface.co/circlestone-labs/Anima) allow its pictures in a paid game. ComfyUI [offloads to RAM](https://github.com/comfyanonymous/ComfyUI) when video memory is short, so the laptop should manage it. That is a reading of the pages, not a test. It would suit many side characters in one style, or work that must stay on this machine.

**Colab** has more than enough memory for any of these on an L4. Its [FAQ](https://research.google.com/colaboratory/faq.html) lists generating content through a web page instead of the notebook as a reason for ending free sessions, and says a paid plan can lift that. Notebook cells avoid the question.

## Anime faces in 3D: what exists today

| Route | How it makes the face | Fit for us |
| --- | --- | --- |
| **1 · Face card on our mesh** | Drawn layer over flat skin, as in D and E | **Do this first.** Local and free. Rig, moves and costume stay. |
| **2 · A VRoid head on our body** | A ready anime head from [VRoid Studio](https://vroid.com/en/studio) | The fallback if E is not enough. Needs a new neck seam, hair and the ink shading. She may look like a stock VRoid character. |
| **3 · [Charakuru 2.0](https://github.com/nanocle/Charakuru)** | Tripo makes the head and body as separate meshes. An agent then fits 26 eye, mouth and brow shapes to the face. | The most complete kit I found, and it works with Claude Code. Best kept for a **new** character. See below. |
| **4 · A new general generator** (Tripo, Hunyuan3D, Rodin, TRELLIS.2) | Sculpt and baked texture, as we have now | May improve the body. Expect to redo the face. |
| **5 · Research code** | [StdGEN++](https://arxiv.org/html/2601.07660v1) handles the face in its own pass and separates iris, skin and brows. [HairDeck](https://arxiv.org/abs/2610.40599) makes hair cards with spring bones. | Watch. I found no released code for either. |
| **6 · Commission an artist** | A head made by hand | The best quality for close-ups. No quotes gathered. |

**Charakuru in detail**

- **Needs** a full-body picture, Node.js 22, Blender 5.2 or later and a Tripo account. We have Blender 5.3.1.
- **Time** — Its developer reports [about 1.5 hours](https://ai-on-x.takushio2525.com/en/articles/20261207-charakuru-v2-claude-tripo-mcp/) for one test. Nobody else has measured it.
- **Result** — A VRM avatar of about 100,000 polygons. Ours has 40,000, and our moves expect our own joint names, so it needs reduction and a new rig.
- **Terms** — The kit is free below ¥100 million in revenue or funding. Models made with it may be used in games.
- **Privacy** — It uploads the artwork to Tripo. According to a [third-party reading of Tripo's terms](https://marcandrews.com/tripo-commercial-use-2026-can-you-sell-a-game-with-tripo-models/), models from the free plan are public and free for anyone to use. Use a paid plan if we try it.

**There is no fair comparison of anime faces.** I searched in English, Chinese and Japanese and found none between Tripo, Hunyuan3D and Rodin. A [2026 survey](https://arxiv.org/html/2603.28365v1) lists "misaligned eyes or blurred expressions" among the usual faults.

## A blank face with portraits is an accepted approach

*Hades* does something close. Its 3D artist [skips facial animation](https://rockpapershotgunco.pages.dev/posts/supergiant-artist-explains-how-to-build-a-god-in-hades), and the game relies on "shifting visual-novel style portraits". Our camera shows even less of the face.

For our portraits:

- **One approved base portrait first.** Every variant starts from it, so her identity cannot drift from picture to picture.
- **Start with six:** neutral, determined, angry, startled, hurt and a soft smile.
- **Change only brows, eyes and mouth.** Keep hair, clothes and pose identical, so the switch reads as acting and not as a new picture.
- **Match the 3D model.** Same hair colour, ponytail, capelet and collar, in the style of [plate C](../art/concepts/royal-incognito/c-first-rustle.png).

The game has no dialogue screen yet. The portraits need one before they can appear.

## Proposed order

1. **Done: put version E in the game.** The user chose it as the default look.
2. **Done, except the jaw: clean the head** while the mesh is open.
3. **Done: draw the base portrait and five expressions** with the same [prompts](../art/concepts/heroine-portraits/README.md) in GPT and Gemini. Gemini kept everything outside the face, so no copy-back and no ComfyUI are needed.
4. **Next: build the dialogue screen** and connect the portraits.
5. **Redraw the face card** in the style of the portrait.

**Needs a separate go-ahead:** installing ComfyUI or a model, a NovelAI subscription, or uploading her art to Tripo.

## Limits of this study

- The figures show one standing pose in Blender, without the game's fog and grading. The look itself was checked in the game, see the [handoff](handoff.md).
- The pixel counts compare single renders at 1080p. On the laptop's 2560 × 1600 screen she is drawn larger, so the eyes will show slightly more.
- No ComfyUI model was run here. Memory figures come from the linked pages, and I found no speed measured on an RTX 4060 laptop.
- Tripo's pages and VRoid's help pages refused automatic reading. Read [VRoid's guidelines](https://vroid.com/en/studio/guidelines) before using route 2. A search summary says commercial use is allowed, with limits for apps that let players build avatars.
- The *Hades* article was read from a mirror of Rock Paper Shotgun.
- The current mesh still carries the [Hunyuan3D licence limit](character-quality-study.md#licence-problem-in-the-current-heroine). A new face does not remove it.

To rebuild the figures, run the three commands named in [face_card.py](character-face-study/face_card.py) and [face_options.py](character-face-study/face_options.py). They need the local captures in `game/Recordings/Phase3F-Illustrated/`, which Git ignores.
