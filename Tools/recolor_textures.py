"""Gives the CC0 base textures Emberveil's own colours.
Run: uv run --with pillow --with numpy Tools/recolor_textures.py"""
import pathlib
import numpy as np
from PIL import Image

DIR = pathlib.Path(__file__).resolve().parent.parent / "Assets/_Game/Art/Textures"

def to_hsv(a):
    mx, mn = a.max(-1), a.min(-1)
    d = mx - mn
    h = np.zeros_like(mx)
    m = d > 1e-6
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    i = m & (mx == r); h[i] = ((g - b)[i] / d[i]) % 6
    i = m & (mx == g) & (mx != r); h[i] = (b - r)[i] / d[i] + 2
    i = m & (mx == b) & (mx != r) & (mx != g); h[i] = (r - g)[i] / d[i] + 4
    return h * 60, np.where(mx > 0, d / np.maximum(mx, 1e-6), 0), mx

def to_rgb(h, s, v):
    h = (h % 360) / 60
    c = v * s
    x = c * (1 - abs(h % 2 - 1))
    z = np.zeros_like(c)
    k = h.astype(int) % 6
    pick = [(c, x, z), (x, c, z), (z, c, x), (z, x, c), (x, z, c), (c, z, x)]
    out = np.stack([np.choose(k, [p[i] for p in pick]) for i in range(3)], -1)
    return out + (v - c)[..., None]

def recolor(source, target, rules):
    """Each rule: hue from, hue to, saturation from, saturation to, new hue, saturation scale, saturation floor, value scale."""
    a = np.asarray(Image.open(DIR / f"{source}.png").convert("RGB")).astype(float) / 255
    h, s, v = to_hsv(a)
    nh, ns, nv = h.copy(), s.copy(), v.copy()
    for h0, h1, s0, s1, hue, scale, floor, value in rules:
        inside = (h >= h0) & (h <= h1) if h0 <= h1 else (h >= h0) | (h <= h1)
        m = inside & (s >= s0) & (s <= s1) & (v > 0.05)
        nh[m] = hue
        ns[m] = np.clip(np.maximum(s[m] * scale, floor), 0, 1)
        nv[m] = np.clip(v[m] * value, 0, 1)
    out = (to_rgb(nh, ns, nv) * 255).round().astype("uint8")
    Image.fromarray(out).save(DIR / f"{target}.png")

recolor("knight_texture", "hero_orrin", [(180, 220, 0.0, 0.3, 44, 1.0, 0.36, 1.06), (330, 12, 0.5, 1, 214, 0.85, 0, 0.9)])
recolor("barbarian_texture", "hero_brakka", [(190, 230, 0.2, 1, 8, 1.5, 0.55, 1.15), (10, 30, 0.35, 0.8, 12, 1.05, 0, 0.92)])
recolor("rogue_texture", "hero_sable", [(135, 200, 0.25, 1, 266, 0.72, 0, 0.95), (15, 40, 0.10, 0.42, 268, 1.0, 0.16, 0.8)])
recolor("mage_texture", "hero_ilyra", [(225, 262, 0.1, 1, 352, 1.35, 0.5, 0.95), (300, 340, 0.4, 1, 40, 0.9, 0, 1.15), (170, 200, 0.3, 1, 28, 1.0, 0, 1.2)])
recolor("ranger_texture", "hero_tamsin", [(185, 262, 0.45, 1, 152, 0.85, 0, 0.92), (20, 40, 0.0, 0.2, 150, 1.0, 0.18, 0.95)])

# Foliage: the pack leaves seven empty columns, so each becomes another season or mood.
size = 1024
atlas = np.asarray(Image.open(DIR / "forest_texture.png").convert("RGB")).copy()
def ramp(column, row, top, bottom):
    t = np.linspace(0, 1, size // 4)[:, None]
    band = np.array(top) * (1 - t) + np.array(bottom) * t
    x = column * size // 8
    atlas[row * size // 4:(row + 1) * size // 4, x:x + size // 8] = band[:, None, :]
leaves = [((146, 190, 92), (44, 104, 84)), ((104, 176, 128), (30, 88, 96)), ((236, 160, 184), (140, 78, 140)), ((250, 196, 96), (196, 98, 60)), ((178, 150, 230), (92, 72, 160))]
for i, (top, bottom) in enumerate(leaves):
    ramp(i, 0, top, bottom)
    ramp(i, 1, (168, 118, 98), (92, 60, 72))
    ramp(i, 2, (186, 176, 200), (98, 86, 122))
Image.fromarray(atlas).save(DIR / "foliage.png")
print("done")
