#!/bin/bash
# run_all.sh <seed> <name>:<triangles>:<texture size>...   Pictures are read from in/<name>.png, results go to out/.
cd /content/job; until [ -f state_setup ] && grep -q FETCHED fetch.log; do grep -q FAILED state_setup 2>/dev/null && exit 1; sleep 2; done
. venv/bin/activate; mkdir -p out; rm -f state_b1 state_b2 state_b3; SEED=$1; shift; N=(); for j in "$@"; do N+=("${j%%:*}"); done
# VecShape asks for one exact version of its image reader.
python - <<'PY'
import glob, re
from huggingface_hub import snapshot_download
rev = None
for p in glob.glob('/root/.cache/huggingface/hub/models--wushuang98--VecShape/snapshots/**/*.json', recursive=True): m = re.search(r'revision"\s*:\s*"([0-9a-f]{40})"', open(p).read()); rev = m.group(1) if m else rev
for p in glob.glob('src/vecshape/**/*.py', recursive=True):
    for l in open(p): m = re.search(r'(?i)revision.*["\']([0-9a-f]{40})["\']', l); rev = m.group(1) if m else rev
for r in {None, rev}: print(snapshot_download('facebook/dinov2-large', revision=r, allow_patterns=['*.json', 'model.safetensors']))
PY
# Shapes need about 15 GB. On a big GPU they are painted while the next ones are still being made.
shapes(){ python all_b1.py $SEED "${N[@]}" > b1.log 2>&1; echo "exit $?" > state_b1; }
if [ "$(nvidia-smi --query-gpu=memory.total --format=csv,noheader,nounits)" -gt 36000 ]; then shapes & else shapes; fi
python all_b3.py "$@" > b3.log 2>&1 & B3=$!
python all_b2.py $SEED "${N[@]}" > b2.log 2>&1; echo "exit $?" > state_b2
wait $B3; echo "exit $?" > state_b3
