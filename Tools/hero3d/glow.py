"""Marks what shines, such as runes, eyes and cracks, in the blue part of <name>_mask.png, following glow.json: python glow.py <folder>/<name>
hue and width in degrees, sat and light: the least colour strength and brightness, balls: only inside these [x, y, z, radius], in heights of the model, y from the feet, z to the front."""
import sys, os, json, numpy as np
from PIL import Image, ImageFilter
from uvraster import rasterize_uv
b = sys.argv[1]; c = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'glow.json'))).get(os.path.basename(b))
if c is None: sys.exit(f'{os.path.basename(b)} has nothing that glows')
a = np.asarray(Image.open(b + '_color.png').convert('RGB')) / 255.; m = np.asarray(Image.open(b + '_mask.png').convert('RGBA')).copy()
top, low = a.max(-1), a.min(-1); d = np.maximum(top - low, 1e-6); r, g, l = a[..., 0], a[..., 1], a[..., 2]
h = np.where(top == r, (g - l) / d % 6, np.where(top == g, (l - r) / d + 2, (r - g) / d + 4)) * 60; away = np.abs((h - c.get('hue', 0) + 180) % 360 - 180)
s = lambda x, p, q: np.clip((x - p) / (q - p), 0, 1); k = s(c.get('width', 0) - away, 0, max(c.get('width', 0), 1) * .3) * s(d / np.maximum(top, 1e-6), c.get('sat', 1), c.get('sat', 1) + .15) * s(top, c.get('light', 0), c.get('light', 0) + .2)
if 'white' in c: k = s(low, c['white'], c['white'] + .08)  # white light: every colour at least this bright
if 'balls' in c:
    z = np.load(b + '.npz'); v = z['v'] * [-1, 1, 1]; v = (v - [(v[:, 0].min() + v[:, 0].max()) / 2, v[:, 1].min(), (v[:, 2].min() + v[:, 2].max()) / 2]) / np.ptp(v[:, 1]); f, w = rasterize_uv(z['uv'], z['f'], len(a)); q = (v[z['f'][f]] * w[..., None]).sum(-2)[::-1]; near = np.zeros(len(a) * len(a), bool).reshape(f.shape)
    for x in c['balls']: near |= np.linalg.norm(q - x[:3], axis=-1) < x[3]
    k = k * near
k = np.asarray(Image.fromarray((k * 255).astype(np.uint8)).filter(ImageFilter.MedianFilter(3)).filter(ImageFilter.GaussianBlur(len(a) / 2048)))
m[..., 2] = k; Image.fromarray(m, 'RGBA').save(b + '_mask.png'); print(os.path.basename(b), 'glows on', f'{(k > 60).mean():.2%}', 'of the texture')
