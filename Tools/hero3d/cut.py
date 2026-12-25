"""Cuts figures out of their plain grey background: python cut.py <folder with .jpg pictures> <folder for .png results> <sheet.png> [names with gaps inside, such as oak,bow,staff]"""
import sys, glob, os, numpy as np
from PIL import Image
from scipy import ndimage as nd
src, out, sheet = sys.argv[1:4]; gaps = sys.argv[4].split(',') if len(sys.argv) > 4 else []; os.makedirs(out, exist_ok=True); done = []
for path in sorted(glob.glob(src + '/*.jpg')):
    a = np.asarray(Image.open(path).convert('RGB')).astype(np.float32); h, w = a.shape[:2]
    # The background is a soft gradient, so it is measured as a smooth surface through the border.
    y, x = np.mgrid[0:h, 0:w]; x = x / w - .5; y = y / h - .5; b = np.zeros((h, w), bool); e = max(8, w // 60); b[:e] = b[-e:] = True; b[:, :e] = b[:, -e:] = True
    terms = np.stack([np.ones_like(x), x, y, x * x, y * y, x * y], -1); fit = np.stack([np.linalg.lstsq(terms[b], a[b][:, c], rcond=None)[0] for c in range(3)], -1); back = terms @ fit
    away = np.linalg.norm(a - back, axis=-1); near = away < 13
    label, n = nd.label(near); size = nd.sum(near, label, range(1, n + 1)); border = set(np.unique(label[b])) - {0}
    empty = np.isin(label, list(border)); name = os.path.basename(path)[:-4]
    # Only pictures with real openings may have gaps inside. Pale steel or stone would look like background too.
    if name in gaps: label, n = nd.label((a.min(-1) > 196) & ~empty); size = nd.sum(label > 0, label, range(1, n + 1)); empty |= nd.binary_dilation(np.isin(label, [i + 1 for i in range(n) if size[i] > w * h * 1.2e-4]), iterations=2)
    solid = nd.binary_fill_holes(~empty) & ~empty; label, n = nd.label(solid); size = nd.sum(solid, label, range(1, n + 1)); solid = np.isin(label, [i + 1 for i in range(n) if size[i] > size.max() * .002])
    alpha = np.clip(nd.gaussian_filter(nd.binary_erosion(solid, iterations=1).astype(np.float32), .8) * 1.15, 0, 1)
    # Take the grey of the background out of the soft edge.
    core = nd.binary_erosion(solid, iterations=3); near_core = nd.distance_transform_edt(~core, return_indices=True)[1]; color = np.where(core[..., None], a, a[near_core[0], near_core[1]] * .7 + a * .3)
    Image.fromarray(np.dstack([color, alpha * 255]).clip(0, 255).astype(np.uint8), 'RGBA').save(f'{out}/{name}.png'); done.append(name); print(name, (w, h), 'figure', f'{solid.mean():.0%}', 'touches border', bool((solid & b).any()))
o = Image.new('RGB', (len(done[:14]) // 2 * 260 + 260, 700), (190, 60, 150))
for i, name in enumerate(done[:14]): p = Image.open(f'{out}/{name}.png'); p.thumbnail((255, 345)); o.paste(p, (i // 2 * 260, i % 2 * 350), p)
o.save(sheet)
