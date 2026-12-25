"""Packs the painted world textures into two layered pictures for Unity, and makes the ripples for water.

uv run --no-project --with numpy --with pillow python Tools/world3d/pack.py
terrain_color.png : one square per layer from top to bottom, RGB colour, A height
terrain_normal.png: RG surface normal, B cavity (dark joints), A shine
water.png         : RG ripple normal, B foam noise, A light net on the river bed
cloudsea.png      : the cloud in the Maw, RGB colour, A how high it stands
"""
import os
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '../../Assets/_Game/Art/Textures/')
SIZE = 1024
# name, colour gain, contrast around the mean, bump strength, shine
LAYERS = [
    ('grass',    (1.06, 1.20, 0.92), 0.95, 1.6, 0.10),
    ('grass2',   (1.02, 1.12, 1.05), 0.85, 1.8, 0.08),
    ('earth',    (0.88, 0.90, 0.92), 0.95, 1.8, 0.12),
    ('cobble',   (1.02, 1.00, 1.00), 1.00, 3.2, 0.38),
    ('slab',     (1.22, 1.16, 1.18), 1.00, 2.8, 0.42),
    ('riverbed', (0.95, 1.05, 1.10), 0.90, 3.0, 0.70),
    ('cliff',    (1.02, 1.03, 1.08), 1.05, 3.4, 0.25),
    ('masonry',  (0.98, 0.97, 1.00), 1.00, 3.2, 0.28),
    ('bark',     (1.00, 1.00, 1.00), 1.05, 3.0, 0.10),
]


def blur(a, s, t=None):
    """A soft blur that wraps around the edges. s and t are its size down and across, in pixels."""
    fy, fx = np.fft.fftfreq(a.shape[0])[:, None], np.fft.rfftfreq(a.shape[1])[None]
    k = np.exp(-2 * np.pi ** 2 * ((s * fy) ** 2 + ((s if t is None else t) * fx) ** 2))
    return np.fft.irfft2(np.fft.rfft2(a) * k, s=a.shape).astype(np.float32)


def close_seam(a, w=20):
    """Fades each border into its neighbour across the edge, so the last small jump disappears."""
    for axis in (1, 0):
        b = np.moveaxis(a, axis, 0).copy()
        middle = (b[0] + b[-1]) / 2
        for i in range(w):
            t = 0.5 * (1 + np.cos(np.pi * i / w))
            b[i] += (middle - b[0]) * t if i else 0
            b[-1 - i] += (middle - b[-1]) * t if i else 0
        b[0] = b[-1] = middle
        a = np.moveaxis(b, 0, axis)
    return a


def layer(name, gain, contrast, bump, shine):
    path = os.path.join(HERE, 'textures', name + '.jpg')
    a = np.asarray(Image.open(path).convert('RGB').resize((SIZE, SIZE), 3)).astype(np.float32) / 255
    a = close_seam(a)
    lum = a @ np.array([0.3, 0.59, 0.11], np.float32)
    # Even out slow light and dark areas, because they give the repetition away.
    slow = blur(lum, 90)
    a = a * (lum.mean() / np.maximum(slow, 0.05))[..., None] ** 0.7
    lum = a @ np.array([0.3, 0.59, 0.11], np.float32)
    height = blur(lum, 2.0) - blur(lum, 46)
    lo, hi = np.percentile(height, [2, 98])
    height = np.clip((height - lo) / (hi - lo), 0, 1)
    h = blur(height, 1.0) * 0.55 + blur(height, 3.0) * 0.45
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * bump * 6
    dy = (np.roll(h, 1, 0) - np.roll(h, -1, 0)) * bump * 6
    n = 1 / np.sqrt(dx * dx + dy * dy + 1)
    cavity = np.clip(1 - (blur(height, 9) - height) * 1.6, 0, 1)
    a = np.clip((a - a.mean((0, 1))) * contrast + a.mean((0, 1)), 0, 1) * np.array(gain, np.float32)
    color = np.dstack([np.clip(a, 0, 1), height])
    normal = np.dstack([-dx * n * 0.5 + 0.5, -dy * n * 0.5 + 0.5, cavity, np.clip(shine * (0.7 + 0.6 * height), 0, 1)])
    return color, normal


def noise(size, cells, seed):
    """Smooth noise that repeats."""
    g = np.random.default_rng(seed).normal(size=(size, size))
    n = blur(g, size / cells / 2.6)
    return n / n.std()


def water(size=512):
    h = noise(size, 9, 1) + 0.6 * noise(size, 19, 2) + 0.3 * noise(size, 40, 3)
    dx, dy = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 1.1, (np.roll(h, 1, 0) - np.roll(h, -1, 0)) * 1.1
    n = 1 / np.sqrt(dx * dx + dy * dy + 1)
    foam = np.clip(0.5 + 0.22 * noise(size, 26, 4) + 0.16 * noise(size, 60, 5), 0, 1)
    # Bright lines where two noises cross zero look like light through waves.
    net = np.exp(-np.abs(noise(size, 10, 6)) * 5) + 0.7 * np.exp(-np.abs(noise(size, 14, 7)) * 6)
    return np.dstack([-dx * n * 0.5 + 0.5, -dy * n * 0.5 + 0.5, foam, np.clip(net / 1.4, 0, 1)])


def cloudsea():
    a = close_seam(np.asarray(Image.open(os.path.join(HERE, 'textures', 'cloudsea.jpg')).convert('RGB')).astype(np.float32) / 255, 28)
    lum = blur(a @ np.array([0.3, 0.59, 0.11], np.float32), 2.5)
    lo, hi = np.percentile(lum, [4, 90])
    return np.dstack([np.clip(a, 0, 1), np.clip((lum - lo) / (hi - lo), 0, 1)])


def save(a, name):
    Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8), 'RGBA').save(os.path.join(OUT, name), compress_level=1)


if __name__ == '__main__':
    from concurrent.futures import ThreadPoolExecutor
    have = [l for l in LAYERS if os.path.exists(os.path.join(HERE, 'textures', l[0] + '.jpg'))]
    print('layers:', [l[0] for l in have])
    with ThreadPoolExecutor(4) as pool:
        made = list(pool.map(lambda l: layer(*l), have))
    with ThreadPoolExecutor(3) as pool:
        list(pool.map(lambda job: save(*job), [(np.concatenate([m[0] for m in made]), 'terrain_color.png'),
                                               (np.concatenate([m[1] for m in made]), 'terrain_normal.png'), (water(), 'water.png'),
                                               (cloudsea(), 'cloudsea.png')]))
