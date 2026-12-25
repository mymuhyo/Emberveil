#!/bin/bash
# Prepares a Colab GPU machine. Every source is the project's own repository, fixed to one version.
set -euo pipefail
cd /content/job
say(){ echo "[$(date +%T)] $*"; }
nvidia-smi --query-gpu=name,memory.total --format=csv,noheader; nproc; free -g | sed -n 2p; df -h /content | tail -1
command -v uv >/dev/null || pip install -q uv
# Colab points uv at its own system Python; use the separate environment instead.
unset UV_SYSTEM_PYTHON UV_BREAK_SYSTEM_PACKAGES UV_PYTHON UV_PROJECT_ENVIRONMENT UV_CONSTRAINT UV_BUILD_CONSTRAINT UV_PRERELEASE
export CUDA_HOME=/usr/local/cuda PATH=/usr/local/cuda/bin:$PATH
nvcc --version | tail -2
[ -d venv ] || uv venv -q --python 3.12 venv
. venv/bin/activate
python -c "import sys; assert sys.prefix.startswith('/content/job/venv'), sys.prefix"
say torch; uv pip install -q torch==2.14.1 torchvision==0.29.1 --index-url https://download.pytorch.org/whl/cu130
python -c "import torch; print(torch.__version__, torch.__file__, torch.cuda.is_available())"
say packages; uv pip install -q setuptools wheel ninja numpy pillow opencv-python-headless trimesh plyfile zstandard easydict tqdm transformers==4.57.3 'huggingface-hub<1' hf_transfer safetensors 'scikit-image>=0.22,<0.27' pyfqmr timm kornia einops accelerate
mkdir -p src; cd src
get(){ [ -d $2 ] || { git init -q $2; git -C $2 fetch -q --depth 1 https://github.com/$1.git $3; git -C $2 checkout -q FETCH_HEAD; git -C $2 submodule update -q --init --recursive --depth 1; }; }
get microsoft/TRELLIS.2 trellis 75fbf0183001ed9876c8dbb35de6b68552ee08bd & get JeffreyXiang/CuMesh cumesh 12289e1062f0603f2f0d0771b02e1395d247f26f & get JeffreyXiang/FlexGEMM flexgemm 6dd94a859c26ee8246888502eada3dd8ad85532e &
get DreamTechAI/Direct3D-V3 direct3d 9429fd8d11ceaea421c8d80f233a675115764431 & get DreamTechAI/VecShape vecshape d92b1cb522ff1b5979ffd671cdbc343807f21bc4 & wait
uv pip install -q "git+https://github.com/EasternJournalist/utils3d.git@9a4eb15e4021b67b12c460c7057d642626897ec8"
# This PyTorch needs C++20.
grep -rlE 'c\+\+(14|17)' --include=setup.py --include=pyproject.toml --include=CMakeLists.txt . | xargs -r sed -i -E 's/c\+\+(14|17)/c++20/g' || true
grep -rnE 'c\+\+[0-9]+' --include=setup.py . | cut -c1-140 || true
export TORCH_CUDA_ARCH_LIST=$(python -c "import torch;a=torch.cuda.get_device_capability();print(f'{a[0]}.{a[1]}')") MAX_JOBS=4
# Wheels are built side by side; installing straight from source would make them wait for each other.
build(){ say "build $1"; uv build -q --wheel --no-build-isolation -o /content/job/wheels $2 > /content/job/build_$1.log 2>&1 && say "built $1" || { say "FAILED $1"; grep -E "error|Error" /content/job/build_$1.log | head -20; return 1; }; }
P=(); mkdir -p /content/job/wheels
for one in "flexgemm ./flexgemm" "cumesh ./cumesh" "ovoxel ./trellis/o-voxel" "voxelization ./direct3d/third_party/voxelization" "fillholes ./direct3d/third_party/fill_holes" "vecshape ./vecshape"; do set -- $one; compgen -G "/content/job/wheels/$1.done" >/dev/null && continue; { build $one && touch /content/job/wheels/$1.done; } & P+=($!); done
BAD=0; for p in "${P[@]}"; do wait $p || BAD=1; done; [ $BAD = 0 ]
uv pip install -q --no-deps /content/job/wheels/*.whl
cd /content/job; python selftest.py; say READY
