#!/bin/bash
# Downloads the model files onto the Colab machine (not the laptop).
cd /content/job; until [ -x venv/bin/hf ]; do sleep 3; done; . venv/bin/activate; export HF_HUB_ENABLE_HF_TRANSFER=1
g(){ hf download "$@" >/dev/null 2>>fetch.err && echo "got $1" || echo "FAILED $1"; }
g microsoft/TRELLIS.2-4B & g microsoft/TRELLIS-image-large --include 'ckpts/ss_dec*' & g camenduru/dinov3-vitl16-pretrain-lvd1689m & wait
g wushuang98/Direct3D-V3-1.1 --exclude 'assets/*' & g wushuang98/VecShape & g cocktailpeanut/dinov3-vith16plus-pretrain-lvd1689m & g facebook/dinov2-large --include '*.json' 'model.safetensors' & wait; echo FETCHED
