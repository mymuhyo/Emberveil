#!/bin/bash
cd /content/job; . venv/bin/activate; rm -f state
python - <<'PY'
import json, glob, subprocess, re
rev = None
for p in glob.glob('/root/.cache/huggingface/hub/models--wushuang98--VecShape/snapshots/*/*.json') + glob.glob('/root/.cache/huggingface/hub/models--wushuang98--VecShape/snapshots/*/*/*.json'):
    t = open(p).read()
    if 'dino' in t.lower(): print(p.split('/')[-2:], re.findall(r'"[^"]*(?:dino|revision)[^"]*"\s*:\s*"[^"]*"', t, re.I)); m = re.search(r'revision"\s*:\s*"([0-9a-f]{40})"', t); rev = m.group(1) if m else rev
for p in glob.glob('src/vecshape/**/*.py', recursive=True):
    for l in open(p):
        if 'dinov2' in l.lower() and ('/' in l or 'revision' in l): print(p, l.strip()[:200])
        m = re.search(r'(?i)revision.*["\']([0-9a-f]{40})["\']', l); rev = m.group(1) if m else rev
print('revision', rev)
from huggingface_hub import snapshot_download
for r in {None, rev}: print(snapshot_download('facebook/dinov2-large', revision=r, allow_patterns=['*.json', 'model.safetensors']))
PY
python make_b1.py cut.png out/b 7 > b1.log 2>&1; echo "b1 exit $?" >> state
[ -f out/b_full.npz ] && { python make_b2.py cut.png out/b 7 > b2.log 2>&1; echo "b2 exit $?" >> state; }
echo DONE >> state
