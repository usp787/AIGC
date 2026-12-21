#!/usr/bin/env bash
# Installs Hunyuan3D-2 (hy3dgen: 2mv shape and 2.0 paint) on a Colab GPU runtime, keeping Colab's own PyTorch.
# Run on the VM from /content. Writes the cloned commit to /content/hunyuan3d2.commit for the run record.
set -euo pipefail
cd /content
if [ ! -d Hunyuan3D-2 ]; then
  git clone --depth 1 https://github.com/Tencent-Hunyuan/Hunyuan3D-2.git
fi
cd Hunyuan3D-2
git rev-parse HEAD > /content/hunyuan3d2.commit
grep -v -i -E '^(torch|torchvision|torchaudio)([<>=~ ]|$)' requirements.txt > /tmp/hy3d-req.txt
pip install -q -r /tmp/hy3d-req.txt
pip install -q -e .
# hy3dgen loads DINOv2 weights with the module names of transformers 4.x, and transformers 4.x needs a 0.x hub.
pip install -q "transformers>=4.48,<5" "diffusers>=0.32,<0.36" "huggingface_hub<1.0"
# Texture stage: CUDA rasterizer and the mesh inpainting extension.
(cd hy3dgen/texgen/custom_rasterizer && pip install -q --no-build-isolation .)
(cd hy3dgen/texgen/differentiable_renderer && pip install -q --no-build-isolation .)
# The package imports .mesh_processor relatively, so the extension must sit beside mesh_processor.py.
# Without it, inpainting runs the pure-Python fallback, which takes many minutes on a dense mesh.
cp "$(python -c 'import glob, site; print(glob.glob(site.getsitepackages()[0] + "/mesh_processor*.so")[0])')" \
  hy3dgen/texgen/differentiable_renderer/
(cd /tmp && python -c "import torch, custom_rasterizer, hy3dgen.texgen.differentiable_renderer.mesh_processor as m; \
assert m.__file__.endswith('.so'), m.__file__; print('hy3dgen ready', open('/content/hunyuan3d2.commit').read().strip())")
