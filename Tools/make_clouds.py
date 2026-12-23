"""Tileable cloud texture: r = puffy height, g = light falling from the upper left.
Run: uv run --with pillow --with numpy Tools/make_clouds.py"""
import pathlib
import numpy as np
from PIL import Image

N = 512
rng = np.random.default_rng(11)
yy, xx = np.mgrid[0:N, 0:N] / N

def puffs(cells, seed_shift):
    """Rounded bumps: 1 at each feature point, falling away in a dome; wraps at the borders."""
    r = np.random.default_rng(11 + seed_shift)
    points = [((i + r.uniform(0.1, 0.9)) / cells, (j + r.uniform(0.1, 0.9)) / cells, r.uniform(0.75, 1.25)) for i in range(cells) for j in range(cells)]
    best = np.zeros((N, N))
    for px, py, size in points:
        dx, dy = np.abs(xx - px), np.abs(yy - py)
        dx, dy = np.minimum(dx, 1 - dx), np.minimum(dy, 1 - dy)
        d = np.sqrt(dx * dx + dy * dy) * cells / size
        best = np.maximum(best, np.sqrt(np.clip(1 - d * d, 0, 1)))
    return best

def smooth(cells, seed_shift):
    r = np.random.default_rng(99 + seed_shift)
    g = r.random((cells, cells))
    x, y = xx * cells, yy * cells
    i, j = x.astype(int), y.astype(int)
    fx, fy = x - i, y - j
    fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    a, b = g[j % cells, i % cells], g[j % cells, (i + 1) % cells]
    c, d = g[(j + 1) % cells, i % cells], g[(j + 1) % cells, (i + 1) % cells]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy

banks = np.clip((smooth(4, 1) * 0.65 + smooth(8, 2) * 0.35 - 0.28) * 2.1, 0, 1)
height = banks * (0.12 + 0.52 * puffs(6, 3) + 0.24 * puffs(12, 4) + 0.10 * puffs(24, 5))
height = (height - height.min()) / (height.max() - height.min())
shift = 7
slope = height - np.roll(np.roll(height, shift, 0), shift, 1)
light = np.clip(0.5 + slope * 2.6, 0, 1)
rgb = np.stack([height, light, np.zeros_like(height)], -1)
out = pathlib.Path(__file__).resolve().parent.parent / "Assets/_Game/Art/Textures/clouds.png"
Image.fromarray((rgb * 255).astype("uint8")).save(out)
