"""Draws the bark layer and the leaf cluster used by trees, bushes and hedges. Run it before pack.py, the same way and with scipy."""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy.ndimage import distance_transform_edt
from pack import blur

HERE = os.path.dirname(os.path.abspath(__file__))
rng = np.random.default_rng(5)


def bark(size=1024):
    y, x = np.mgrid[0:size, 0:size] / size
    def soft(cells, stretch, seed):
        g = np.random.default_rng(seed).normal(size=(size, size))
        n = blur(g, size / cells * stretch / 2.6, size / cells / 2.6); return n / n.std()
    bend = soft(4, 3, 1) * 0.02 + soft(9, 3, 2) * 0.008
    ridges = np.abs(np.sin((x + bend) * np.pi * 9)) ** 0.7
    plates = np.clip(0.5 + 0.35 * soft(14, 3.2, 3), 0, 1)
    fine = 0.5 + 0.2 * soft(60, 4, 4)
    h = np.clip(ridges * 0.62 + plates * 0.25 + fine * 0.13, 0, 1)
    dark, mid, light = np.array([52, 36, 32]), np.array([112, 80, 58]), np.array([172, 132, 92])
    c = np.where(h[..., None] < .55, dark + (mid - dark) * (h[..., None] / .55), mid + (light - mid) * ((h[..., None] - .55) / .45))
    moss = np.clip(soft(5, 1.4, 8) * 0.5 - 0.25 + (0.6 - h) * 0.9, 0, 1)[..., None] * 0.75
    c = c * (1 - moss) + np.array([92, 118, 48]) * (0.6 + 0.6 * h[..., None]) * moss
    Image.fromarray(np.clip(c, 0, 255).astype(np.uint8)).save(os.path.join(HERE, 'textures/bark.jpg'), quality=92)


def leaf(length, tone):
    """One painted leaf pointing up, four times larger than needed so its edge is smooth."""
    s = 4; w, h = int(length * 0.74 * s), int(length * s)
    im = Image.new('RGBA', (w, h)); d = ImageDraw.Draw(im)
    t = np.linspace(0, 1, 40); half = np.sin(np.pi * t ** 0.8) ** 0.9 * w * 0.47
    left = [(w / 2 - a, h * (1 - b)) for a, b in zip(half, t)]; right = [(w / 2 + a, h * (1 - b)) for a, b in zip(half, t)]
    base = np.array([74, 120, 40]) * tone + np.array([40, 26, -4]) * (tone - 0.8)
    d.polygon(left + right[::-1], fill=tuple(np.clip(base, 0, 255).astype(int)) + (255,))
    lit = np.clip(base * 1.22 + [12, 14, 0], 0, 255).astype(int)
    d.polygon(left + [(w / 2, 0), (w / 2, h)], fill=tuple(lit) + (255,))
    vein = tuple(np.clip(base * 1.5 + 20, 0, 255).astype(int)) + (255,)
    d.line([(w / 2, h), (w / 2, h * 0.06)], fill=vein, width=max(2, int(1.3 * s)))
    for b in np.linspace(0.18, 0.75, 5):
        r = np.interp(b, t, half) * 0.8
        for side in (-1, 1): d.line([(w / 2, h * (1 - b)), (w / 2 + side * r, h * (1 - b - 0.12))], fill=vein[:3] + (150,), width=s)
    a = im.getchannel('A'); shade = a.filter(ImageFilter.GaussianBlur(5 * s)).point(lambda v: int(v))
    k = np.asarray(im).astype(float); k[..., :3] *= (0.72 + 0.28 * np.asarray(shade)[..., None] / 255)
    return Image.fromarray(k.astype(np.uint8), 'RGBA')


def leaves(size=512):
    """Four different clusters in a 2 x 2 sheet. Lower leaves are darker, which gives every card its own depth."""
    out = Image.new('RGBA', (size, size)); half = size // 2
    for q in range(4):
        cell = Image.new('RGBA', (half, half)); n = 84
        for i in range(n):
            u = i / n
            r = half * (0.47 * (1 - u) ** 0.5 + 0.02) * rng.uniform(0.7, 1.05); a = rng.uniform(0, 2 * np.pi) if i else 0
            tone = 0.55 + 0.62 * u + rng.uniform(-0.08, 0.08)
            l = leaf(rng.uniform(34, 46), tone)
            turn = -np.degrees(a) + rng.uniform(-60, 60)
            l = l.rotate(turn, expand=True, resample=Image.BICUBIC); l = l.resize((l.width // 4, l.height // 4), Image.LANCZOS)
            px, py = half / 2 + np.sin(a) * r * 0.92, half / 2 - np.cos(a) * r * 0.92
            cell.alpha_composite(l, (int(np.clip(px - l.width / 2, 2, half - l.width - 2)), int(np.clip(py - l.height / 2, 2, half - l.height - 2))))
        out.paste(cell, (q % 2 * half, q // 2 * half))
    a = np.asarray(out).astype(float)
    # Spread the leaf colour into the empty area, so smaller sizes get no dark fringe.
    solid = a[..., 3] > 128; near = distance_transform_edt(~solid, return_distances=False, return_indices=True)
    a[..., :3] = a[..., :3][near[0], near[1]]
    Image.fromarray(a.astype(np.uint8), 'RGBA').save(os.path.join(HERE, '../../Assets/_Game/Art/Textures/leaves.png'))


bark(); leaves()
