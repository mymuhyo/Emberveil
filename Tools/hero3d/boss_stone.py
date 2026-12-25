"""Paints the boss in lighter grey-green stone with calmer moss, like the approved picture of the Maw.

uv run --no-project --with numpy --with pillow python Tools/hero3d/boss_stone.py
Reads paint/boss_before.png (as it came from the model maker) and writes Art/Heroes/boss_color.png.
"""
import os
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
a = np.asarray(Image.open(os.path.join(HERE, 'paint/boss_before.png')).convert('RGB')).astype(np.float32) / 255
top, low = a.max(2), a.min(2)
strong = (top - low) / np.maximum(top, 0.02)
r, g, b = a[..., 0], a[..., 1], a[..., 2]
moss = np.clip((strong - 0.42) * 5, 0, 1) * (g >= r) * (g > b * 1.25)
gem = np.clip((strong - 0.38) * 5, 0, 1) * (b > g * 0.95) * (b > r * 0.9) * (top > 0.35)
# Horns are bright and warm. They keep their colour, a little stronger.
horn = np.clip((r - b - 0.12) * 12, 0, 1) * np.clip((top - 0.34) * 8, 0, 1) * (1 - moss)
stone = np.clip(1 - moss - gem - horn, 0, 1)[..., None]
lum = (a @ np.array([0.3, 0.59, 0.11], np.float32))[..., None]
# Lift the middle tones and keep the painted cracks dark, so the shape stays carved.
lift = np.clip(lum, 0, 1) ** 0.76 * 1.04
lift = lift * np.clip((lum - 0.05) / 0.13, 0.35, 1)
grey = (lum + (a - lum) * 0.55) / np.maximum(lum, 0.02) * lift * np.array([0.93, 1.02, 0.98], np.float32)
calm = (lum + (a - lum) * 0.62) * np.array([0.98, 0.94, 1.05], np.float32)
out = grey * stone + calm * moss[..., None] + a * gem[..., None] + a * np.array([1.18, 1.04, 0.80], np.float32) * horn[..., None]
Image.fromarray((np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8)).save(os.path.join(HERE, '../../Assets/_Game/Art/Heroes/boss_color.png'))
print('stone', round(float(stone.mean()), 2), 'moss', round(float(moss.mean()), 2), 'crystal', round(float(gem.mean()), 2))
