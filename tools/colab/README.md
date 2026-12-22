# Colab image-to-3D workflow

These scripts generate a sculpted character mesh from a turnaround sheet on a Colab GPU runtime. The machine only drives the run. Weights, caches and intermediate files stay on the VM. Uploading a project image and spending compute units need the user's go-ahead ([AGENTS.md](../../AGENTS.md#implementation)).

| File | Runs on | Role |
| --- | --- | --- |
| [setup_hunyuan3d.sh](setup_hunyuan3d.sh) | VM | Clones Hunyuan3D-2, pins `transformers<5`, `diffusers<0.36` and `huggingface_hub<1.0`, builds the rasterizer and the inpainting extension, and records the commit |
| [heroine_hunyuan3d.py](heroine_hunyuan3d.py) | VM | Cuts three views out of the H01 sheet, generates the 2mv shape, reduces it and paints it. Writes a run record. |
| [../blender/rig_ai_heroine.py](../blender/rig_ai_heroine.py) | Local | Fits and skins the painted mesh to the heroine rig, adds the ponytail and mantle bones, bakes the normal map, then exports `HeroineSculpt.fbx` and its textures |
| [../blender/heroine_face_paint.py](../blender/heroine_face_paint.py) | Local | Renders the head for an image-model repaint and projects the repaint back into the albedo |

## GPU

An **L4** (24 GB, about 2.7 compute units an hour) is enough. The shape peaks at about 7 GB, and painting a 40,000-face mesh peaks at 10.3 GB. The first run downloads about 27 GB of weights, which takes most of the setup time. A full pilot used 1.88 units. Ask the user before choosing an A100.

## Steps

The [Colab CLI](https://github.com/googlecolab/google-colab-cli) (`uv tool install google-colab-cli`) works on Windows from Git Bash with two adjustments:

- Prefix commands with `MSYS_NO_PATHCONV=1`, or remote paths such as `/content/x` become Windows paths.
- Pass scripts with `colab exec -f file.py`. Piping a script through standard input hangs.

```bash
colab usage                                    # the first command opens the sign-in; the token stays in the OS keyring
colab new -s hero --gpu L4                     # T4, L4, G4, H100 and A100 are offered
export MSYS_NO_PATHCONV=1
colab upload -s hero tools/colab/setup_hunyuan3d.sh /content/setup_hunyuan3d.sh
colab upload -s hero tools/colab/heroine_hunyuan3d.py /content/heroine_hunyuan3d.py
colab upload -s hero <H01 sheet>.jpeg /content/turnaround.jpeg   # upload into /content; a missing folder fails with HTTP 500
```

Long steps outlive a single `exec` call when they run detached, with a log on the VM. A helper script for `colab exec -f` can start `bash -lc "<command>"` with `subprocess.Popen(..., start_new_session=True)`, writing to `/content/bg.log`, and read the log back later. Run, in order:

1. `bash /content/setup_hunyuan3d.sh`. It ends with `hy3dgen ready <commit>`. The check fails if the inpainting extension did not land next to `mesh_processor.py`. Without it, painting falls back to pure Python and takes many minutes.
2. `cd /content && python3 heroine_hunyuan3d.py --sheet /content/turnaround.jpeg --out /content/out/hy2mv`. This writes the views, `shape_raw.glb`, `shape_clean.glb`, a 40,000-face `textured.glb` and `run.json`. `--skip-paint` stops after the shape, and `--reuse-shape` paints an existing `shape_clean.glb` and writes `run_paint.json`.
3. `colab download -s hero /content/out/hy2mv/textured.glb <local path>`, and the run record.
4. Stop the runtime with `colab stop -s hero`, then check `colab usage`. A running session bills even while idle.

## Into the game

```bash
blender -b --factory-startup --python tools/blender/rig_ai_heroine.py -- <textured.glb> <out_dir> --high <shape_clean.glb>
```

`--high` bakes the full-density shape into `HeroineSculpt_Normal.png`. Without it, the script writes no normal map.

1. Review `<out_dir>/rest_*.png` and `pose_*.png`. The pose previews swing the ponytail and the back of the capelet. In `fit.json`, `unweighted_vertices` must be 0, `max_joint_miss_m` close to 0, and `high_to_low_gap_mean_m` well under a millimetre.
2. Copy `HeroineSculpt.fbx`, `HeroineSculpt_Albedo.png` and `HeroineSculpt_Normal.png` to `game/Assets/_Project/Forest/Heroine/Sculpt/`. If the head was repainted, project the kept repaints again first, as the [head repaint README](../../art/characters/heroine/ai-sculpt/face/README.md) describes, and copy that albedo instead.
3. Run **Tools > AIGC > Heroine > Install Sculpt Look**. A second run leaves the prefab unchanged.
4. Record the run in [docs/asset-manifest.md](../../docs/asset-manifest.md) and [the sculpt README](../../art/characters/heroine/ai-sculpt/README.md).

## Licence

Hunyuan3D-2 and its weights are under the Tencent Hunyuan 3D 2.0 Community License. It does not apply in the EU, the UK or South Korea, and it requires a separate licence above 1 million monthly active users. The [sculpt README](../../art/characters/heroine/ai-sculpt/README.md#provenance-and-rights) lists the terms that matter for this project.
