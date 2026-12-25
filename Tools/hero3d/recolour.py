"""Repaints grey parts that came out in the wrong colour, such as streaks in black hair, following recolour.json: python recolour.py <folder>/<name>
from, to: the box it stays in, in metres on the measuring grid, sat: only colours weaker than this, dark and bright: the new colours of its darkest and brightest spots."""
import sys, os, json, numpy as np
from PIL import Image
from rig import load, step
from uvraster import rasterize_uv
b = sys.argv[1]; c = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'recolour.json')))[os.path.basename(b)]
a = np.asarray(Image.open(b + '_color.png').convert('RGB')) / 255.; v, _, _, uv, tri = load(b + '.npz'); f, w = rasterize_uv(uv, tri, len(a)); q = (v[tri[f]] * w[..., None]).sum(-2)[::-1]
k = np.ones(a.shape[:2])
for i in range(3): k *= step(q[..., i], c['from'][i], .03) * (1 - step(q[..., i], c['to'][i], .03))
top, low = a.max(-1), a.min(-1); k *= 1 - np.clip(((top - low) / np.maximum(top, 1e-6) - c['sat']) / .08, 0, 1)
new = np.array(c['dark']) + (np.array(c['bright']) - c['dark']) * a.mean(-1)[..., None] ** 1.3; new = np.minimum(new, np.maximum(a, new.min()))
Image.fromarray(((a + (new - a) * k[..., None]) * 255).round().astype(np.uint8)).save(b + '_color.png'); print(os.path.basename(b), 'repainted', f'{(k > .5).mean():.1%}', 'of the texture')
