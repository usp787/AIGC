# Character modeling: from the Phase 3D heroine to a Bloodstained-like finish

Research note · 21 December 2026 · web research only. Nothing was uploaded, bought or downloaded. Prices and licences change often. Check them again before spending money or credits.

## Why the heroine reads as a block toy

The user is happy with her motion but not with her model, and the model matters more than the textures. The Phase 3D heroine has 9,222 triangles in [phase3d_heroine.py](../art/blender/phase3d_heroine.py). She is built from lofted tubes on named joints, and every part is a rigid mesh moved by its joint. The project has no `SkinnedMeshRenderer` at all. That produces the toy look:

- constant-section arms and legs with hard breaks at elbows, knees and shoulders, and no muscle or cloth volume between joints;
- hands that read as simple blocks at game size, a blank face and hair made of a few large locks;
- a silhouette of primitives, where *Ritual of the Night* shows sculpted anatomy, layered costume folds and anime faces on skinned meshes.

New textures will not fix this. The next model needs **sculpted forms and one skinned mesh** whose bones keep our joint names: `Hips`, `Spine`, `Neck`, `Head`, `UpperArm/Forearm/Hand.L/R`, `Thigh/Shin/Foot.L/R`, `Headwear`, `Ponytail(.Tip)`, `Mantle.Back/Tail`, `Saber(.Tip/.Holster)` and `Scabbard`. [HunterPoser](../game/Assets/_Project/Runtime/Presentation/HunterPoser.cs) already drives those transforms, and a skinned mesh deforms from the same transforms. The motion the user approved can stay as it is. Gameplay colliders stay unchanged too.

## Routes

| Route | What it is good at | Weak spot | Cost per character | Time per character |
| --- | --- | --- | --- | --- |
| 1 · LLM-written Blender scripts (current) | Exact joint names, scale, pivots, hard-surface parts (saber, scabbard, buckles), repeatable builds | Organic sculpting: faces, hands, hair, cloth folds. More iterations make it neater, not more sculpted. | No fees | Days per revision, and the result stays stylized-primitive |
| 2 · Open image-to-3D, self-hosted on Colab | Sculpted high-poly from a turnaround, private by default, no vendor terms on outputs beyond the model licence | Setup work, A100-class GPU, triangle soup that needs the same cleanup as route 3 | About 10–45 Colab compute units (1–3 A100 hours) | About 2.5–4 days after a first setup |
| 3 · Paid image-to-3D service | Fastest first mesh, multi-view input, optional quad remesh and auto-rig | Least control over style; data terms vary; fees | About $5–30 in API calls | About 1.5–2.5 days |

Every route ends in Blender. No generator delivers a rig-ready anime character. Reports from 2025–26 agree on the fixes: merge and repair the mesh, retopologize, unwrap and bake, repaint the texture (generated albedo carries baked-in lighting), rig, then fix weights at armpits, hair and hands.

**Recommendation: a hybrid of route 2 or 3 for the sculpt and route 1 for everything after it.** Generate the body and head, the hair and the saber as separate parts from an A-pose turnaround. Keep the rest local and scripted: cleanup and retopology, bake, texture paint-over, skinning to our joint names, Unity import and capture tests. LLMs stay useful for writing that pipeline and for the hard-surface parts. They are unlikely to reach sculpted anime forms by themselves.

## Open models worth testing (December 2026)

| Model | Licence | GPU | Fit |
| --- | --- | --- | --- |
| [TRELLIS.2-4B](https://github.com/microsoft/TRELLIS.2) (Microsoft, Dec 2025) | MIT. The official pipeline uses NVIDIA's non-commercial [nvdiffrast](https://github.com/NVlabs/nvdiffrast/blob/main/LICENSE.txt). ComfyUI's native nodes remove it. | ≥ 24 GB, Linux | Best open quality with PBR textures. Single image officially, multi-view through community nodes. Use an A100 on Colab. |
| [Pixal3D](https://github.com/TencentARC/Pixal3D) (TencentARC, 2026) | MIT on the repository today. Coverage in June 2026 said academic-only, so read the LICENSE file again. | Not stated, has a low-VRAM mode | Built on TRELLIS.2, with multi-view inference since September 2026. |
| [Hunyuan3D-2mv / 2.1](https://github.com/Tencent-Hunyuan/Hunyuan3D-2.1) (Tencent, 2025) | Tencent community licence. It excludes the EU, the UK and South Korea and adds terms above 1M monthly users. | 6–10 GB for shape, 21 GB for 2.1 texture | 2mv is the mature open **multi-view** shape model and fits a front, side and back turnaround. The shape step even runs on the local RTX 4060 (8 GB). |

The local laptop GPU suits shape-only tests: TripoSR, TripoSG and Hunyuan3D-2/2mv shape. Avoid NVIDIA's PartPacker (non-commercial) and the StdGEN checkpoints (research only) for game assets. Tencent's newer 2.5, 3.x and Hy3D 3.6 models are hosted only.

## Paid services (list prices on 2026-12-21)

- **[Tripo API](https://developers.tripo3d.ai/en/pricing)** — pay as you go from $1. A textured multi-view generation costs about $0.30, or $1.10 with the quad-oriented P2 model. Add $0.25 for auto-rig with a Unity Humanoid or Mixamo preset. Web plans start at about $20 a month. The free tier is public and non-commercial.
- **[Rodin Gen-2.5 through fal](https://fal.ai/models/fal-ai/hyper3d/rodin/v2.5/llms.txt)** — $0.40 per generation, with up to five input images, a T- or A-pose option, quad output from 4k to 200k faces and de-lighting.
- **[Meshy](https://docs.meshy.ai/en/api/pricing)** — Pro at $20 a month (1,000 credits) is needed for the API. A textured multi-image model costs 30 credits, rigging 5. Its [terms](https://www.meshy.ai/terms-of-use) of 2026-12-04 allow training on non-Enterprise inputs and outputs unless you opt out by email.
- **[Tencent HY 3D global API](https://www.tencentcloud.com/document/product/1281/74121)** — $0.02 a credit. Multi-view with PBR comes to about $0.90.
- CSM was acquired by Google in January 2026, and its site did not resolve on 2026-12-21.

## Colab under Google AI Pro

- **200 compute units a month, not a week** ([Google One help](https://support.google.com/googleone/answer/14534406?hl=en), [Colab FAQ](https://research.google.com/colaboratory/faq.html)). Units expire after 90 days. Eligibility depends on the country of the account. The help page lists 66 countries.
- Google publishes no burn rates. Third-party measurements from December 2026 give about 10–15 units an hour for an A100, 3–5 for an L4 and 1.5–2 for a T4. 200 units therefore buy roughly 13–19 A100 hours.
- Units are spent while a runtime is allocated, even when it is idle. AI Pro has no background execution. The FAQ forbids connecting to remote proxies, so run inference from notebook cells, write meshes to Drive and download them, rather than tunnelling a web UI.
- The Colab CLI is documented for Linux and macOS only. Version 0.8.1 still works from Git Bash on this Windows machine, with the adjustments in [tools/colab](../tools/colab/README.md).

## Proposed pilot

1. **Inputs (local)** — an A-pose turnaround of the heroine with arms clear of the body, fingers apart and flat lighting, plus a separate saber sheet. The existing H01 turnaround stays a style reference.
2. **Generate** — run the same inputs through Hunyuan3D-2mv (shape) and TRELLIS.2 or Pixal3D (shape and texture) on a Colab A100, and through one paid service (Tripo or Rodin) for comparison. Budget: at most 40 compute units and $10.
3. **Judge at game size** — render each raw result beside the current heroine at 190 px tall, the size she has on screen at 1080p. Check the face, hands, hair mass and silhouette. Count the cleanup the mesh needs.
4. **Finish one** — retopologize the winner to 15–30k triangles, bake, paint over the texture and skin it to our joint names. Import it as a `SkinnedMeshRenderer` under the existing poser. Then rerun the heroine Play Mode tests and captures and the 1080p benchmark.

**Needs the user's go-ahead before it starts.** Uploading the turnaround or Plate C to Colab or a vendor, spending compute units or credits, and accepting a vendor's terms are all decisions for the user under [AGENTS.md](../AGENTS.md#implementation). Record any generated mesh in the [asset manifest](asset-manifest.md) with its model, licence and inputs.

## Pilot result (2026-12-21)

The user approved uploading H01 to Colab and spending compute units on an L4 or G4, with an A100 only after a report. Paid vendors were not approved.

- **Hunyuan3D-2mv and Hunyuan3D-2 paint on a Colab L4** ran on the existing H01 turnaround, with no new inputs. An L4 was enough: the shape peaked at about 7 GB and the paint at 10.3 GB. The pilot used 1.88 compute units in total. TRELLIS.2 and Pixal3D were not tried.
- **At game size** the sculpt reads as a person, not a toy. It has a real face, a draped capelet, a quilted tunic, a belt and pouch, and boot cuffs. The flaws: the ponytail came out shorter than in the concept, the face texture is soft with seam marks, and there was no normal map yet.
- **Finish.** Instead of retopology, [rig_ai_heroine.py](../tools/blender/rig_ai_heroine.py) reduced the mesh to 40,000 triangles and skinned it to our joint names. Under the existing poser, the moves needed no code change. In game it is the default look, **Heroine sculpt (AI)**, and the original stays one menu entry away.
- **Records.** The heroine Play Mode tests, captures and 1080p benchmark ran again, and the benchmark held 60 FPS with 18.5 ms at worst. The [sculpt README](../art/characters/heroine/ai-sculpt/README.md) and the [asset manifest](asset-manifest.md) record the inputs, models and licence.
- **Follow-up.** The same day, the sculpt got a normal map baked from the full-density shape and swing weights on the existing ponytail and mantle joints, all locally in Blender. The soft face needs new paint rather than cleanup, so [heroine_face_paint.py](../tools/blender/heroine_face_paint.py) renders orthographic head views for an image model and projects the repaint back by 3D position. The prompts are in the [head repaint README](../art/characters/heroine/ai-sculpt/face/README.md). Gemini redrew the views instead of editing them in place, with a longer face and no forelocks, so the projection needed hand-placed landmarks for a thin-plate warp and hair polygons where the mesh has strands the repaint left out. The result is in the game as run v1.

## Sources

Retrieved on 2026-12-21 unless dated. Vendor claims are marked as such in the research log. Model pages: [TRELLIS.2](https://huggingface.co/microsoft/TRELLIS.2-4B), [ComfyUI native TRELLIS.2 and Pixal3D](https://blog.comfy.org/p/trellis2-and-pixal3d-are-now-native) (2026-08-31), [Hunyuan3D-2](https://github.com/Tencent-Hunyuan/Hunyuan3D-2), [Hunyuan3D-2.1 licence](https://huggingface.co/tencent/Hunyuan3D-2.1/blob/main/LICENSE), [Hy3D 3.6 launch](https://technode.com/2026/11/27/tencent-launches-hy3d-3-6-for-professional-3d-asset-generation/) (2026-11-27). Post-processing: [AI retopology test](https://voyager.so/blog/ai-retopology) (2026-11-19), [AutoRemesher goes MIT](https://digitalproduction.com/2026/07/28/autoremesher-final-goes-mit/) (2026-07-28), [UniRig](https://github.com/VAST-AI-Research/UniRig), [AccuRIG 2.0](https://www.cgchannel.com/2025/07/rig-and-animate-3d-characters-for-free-with-accurig-2-0/) (2025-07-17), [end-to-end character lesson](https://www.top3d.ai/learn/create-3d-character-with-ai-full-lesson) (2026). Colab: [AI plan announcement](https://developers.googleblog.com/colab-is-now-part-of-your-google-ai-plan/) (2026-09-22), [measured GPU rates](https://flaviocopes.com/google-ai-ultra-gpus/) (2026-12-05), [Colab CLI](https://raw.githubusercontent.com/googlecolab/google-colab-cli/main/README.md).
