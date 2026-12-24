"""Tileable ground texture: r = broad patches, g = fine brush strokes, b = cobble shape, a = shade of each cobble.
Run: uv run --no-project --with pillow --with numpy Tools/make_ground.py"""
import pathlib
import numpy as np
from PIL import Image

N = 512
yy, xx = np.mgrid[0:N, 0:N] / N

def smooth(nx, ny, seed):
    g = np.random.default_rng(seed).random((ny, nx))
    x, y = xx * nx, yy * ny
    i, j = x.astype(int), y.astype(int)
    fx, fy = x - i, y - j
    fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    a, b = g[j % ny, i % nx], g[j % ny, (i + 1) % nx]
    c, d = g[(j + 1) % ny, i % nx], g[(j + 1) % ny, (i + 1) % nx]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy

def stretch(v, low=1, high=99):
    a, b = np.percentile(v, [low, high])
    return np.clip((v - a) / (b - a), 0, 1)

broad = stretch(smooth(4, 4, 1) * 0.5 + smooth(8, 8, 2) * 0.3 + smooth(16, 16, 3) * 0.2)

# Short strokes in a few directions, like a loaded brush, over soft noise.
rng = np.random.default_rng(5)
strokes = np.full((N, N), 0.5)
for _ in range(1500):
    cx, cy, angle = rng.random(), rng.random(), rng.normal(1.15, 0.45)
    length, width, tone = rng.uniform(0.012, 0.035), rng.uniform(0.003, 0.007), rng.uniform(0.15, 0.95)
    dx, dy = (xx - cx + 0.5) % 1 - 0.5, (yy - cy + 0.5) % 1 - 0.5
    u, v = dx * np.cos(angle) + dy * np.sin(angle), -dx * np.sin(angle) + dy * np.cos(angle)
    cover = np.clip(1.4 - (u / length) ** 2 - (v / width) ** 2, 0, 1) * 0.75
    strokes = strokes * (1 - cover) + tone * cover
fine = stretch(strokes * 0.6 + smooth(32, 32, 6) * 0.4)

# Rounded stones: distance to the border between the two nearest points.
cells = 11
r = np.random.default_rng(21)
points = [((i + 0.5 * (j % 2) + r.uniform(0.15, 0.75)) / cells % 1, (j + r.uniform(0.2, 0.8)) / cells, r.random()) for j in range(cells) for i in range(cells)]
first, second, shade = np.full((N, N), 9.0), np.full((N, N), 9.0), np.zeros((N, N))
for px, py, tone in points:
    dx, dy = (xx - px + 0.5) % 1 - 0.5, (yy - py + 0.5) % 1 - 0.5
    d = np.sqrt(dx * dx + dy * dy) * cells
    closer = d < first
    second = np.where(closer, first, np.minimum(second, d))
    shade = np.where(closer, tone, shade)
    first = np.where(closer, d, first)
cobble = np.clip((second - first - 0.06 + (fine - 0.5) * 0.08) * 3.2, 0, 1)

rgba = np.stack([broad, fine, cobble, shade], -1)
out = pathlib.Path(__file__).resolve().parent.parent / "Assets/_Game/Art/Textures/ground.png"
Image.fromarray((rgba * 255).astype("uint8"), "RGBA").save(out)
