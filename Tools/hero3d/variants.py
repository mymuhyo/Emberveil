"""Paints other versions of a finished body from its colour texture, so one model gives several creatures: python variants.py
The forest guardian becomes the young one of the packs, with fresh green leaves, and the elder, with pale bark and crimson leaves."""
import os, numpy as np
from PIL import Image
H = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Assets/_Game/Art/Heroes/')

def hsv(a):
    top, low = a.max(-1), a.min(-1); d = np.maximum(top - low, 1e-6); r, g, b = a[..., 0], a[..., 1], a[..., 2]
    h = np.where(top == r, (g - b) / d % 6, np.where(top == g, (b - r) / d + 2, (r - g) / d + 4)) / 6
    return h, (top - low) / np.maximum(top, 1e-6), top
def rgb(h, s, v):
    k = (np.stack([h * 6 + 5, h * 6 + 3, h * 6 + 1], -1)) % 6
    return v[..., None] * (1 - s[..., None] * np.clip(np.minimum(k, 4 - k), 0, 1))
def ramp(x, *stops):
    at = [s[0] for s in stops]; return np.stack([np.interp(x, at, [s[1][i] for s in stops]) for i in range(3)], -1)
def soft(x, a, b): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

a = np.asarray(Image.open(H + 'camp_color.png').convert('RGB')) / 255.
h, s, v = hsv(a)
leaf = soft(s, 0.45, 0.68) * soft(v, 0.18, 0.34)            # leaves and moss: strong colours that are not dark
warm = soft(-h, -0.14, -0.08)                                # orange leaves, as against green moss
def save(name, bark, leaves):
    out = bark * (1 - leaf[..., None]) + leaves * leaf[..., None]
    Image.fromarray((np.clip(out, 0, 1) * 255).round().astype(np.uint8)).save(H + name); print(name, f'{leaf.mean():.0%} leaves')
grey = a.mean(-1)
save('camp_young_color.png', ramp(grey, (0, (.05, .035, .03)), (.18, (.30, .21, .13)), (.5, (.62, .50, .34)), (1, (.95, .88, .72))),
     ramp(v, (.2, (.10, .20, .05)), (.6, (.38, .62, .16)), (1, (.78, .92, .42))) * (1 - warm[..., None]) + ramp(v, (.2, (.35, .10, .16)), (.7, (.93, .50, .58)), (1, (1, .84, .84))) * warm[..., None])
save('camp_elder_color.png', ramp(grey, (0, (.05, .045, .07)), (.12, (.27, .25, .28)), (.4, (.66, .63, .60)), (1, (1, .97, .90))),
     ramp(v, (.2, (.22, .02, .03)), (.6, (.70, .10, .05)), (1, (1, .42, .10))) * (1 - warm[..., None]) + ramp(v, (.2, (.40, .12, .02)), (.7, (1, .50, .08)), (1, (1, .84, .36))) * warm[..., None])
