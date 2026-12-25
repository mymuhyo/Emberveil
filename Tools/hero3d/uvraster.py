"""Finds, for every texture pixel, which triangle covers it and where. Plain NumPy, written for this project."""
import numpy as np


def rasterize_uv(uv, faces, size, chunk=6_000_000):
    """Returns (face index or -1, barycentric weights) images. Row = v * size, column = u * size."""
    tri = uv[faces].astype(np.float64) * size - 0.5  # pixel centres land on whole numbers
    a, b, c = tri[:, 0], tri[:, 1], tri[:, 2]
    area = (b[:, 0] - a[:, 0]) * (c[:, 1] - a[:, 1]) - (b[:, 1] - a[:, 1]) * (c[:, 0] - a[:, 0])
    lo = np.clip(np.ceil(tri.min(1) - 1e-9), 0, size).astype(np.int64)
    hi = np.clip(np.floor(tri.max(1) + 1e-9), -1, size - 1).astype(np.int64)
    w, h = np.maximum(hi - lo + 1, 0).T
    w[np.abs(area) < 1e-12] = 0
    count = w * h
    face_img = np.full(size * size, -1, np.int64)
    bary_img = np.zeros((size * size, 3), np.float32)
    ids = np.nonzero(count)[0]
    ends = np.cumsum(count[ids])
    start = 0
    while start < len(ids):
        base = ends[start - 1] if start else 0
        stop = max(start + 1, int(np.searchsorted(ends, base + chunk, "right")))
        part = ids[start:stop]
        n = count[part]
        f = np.repeat(part, n)
        k = np.arange(n.sum()) - np.repeat(np.cumsum(n) - n, n)
        x, y = lo[f, 0] + k % w[f], lo[f, 1] + k // w[f]
        pa, pb, pc = a[f], b[f], c[f]
        wb = ((x - pa[:, 0]) * (pc[:, 1] - pa[:, 1]) - (y - pa[:, 1]) * (pc[:, 0] - pa[:, 0])) / area[f]
        wc = ((pb[:, 0] - pa[:, 0]) * (y - pa[:, 1]) - (pb[:, 1] - pa[:, 1]) * (x - pa[:, 0])) / area[f]
        wa = 1 - wb - wc
        inside = (wa >= -1e-9) & (wb >= -1e-9) & (wc >= -1e-9)
        at = (y * size + x)[inside]
        face_img[at] = f[inside]
        bary_img[at] = np.stack([wa, wb, wc], 1)[inside]
        start = stop
    return face_img.reshape(size, size), bary_img.reshape(size, size, 3)
