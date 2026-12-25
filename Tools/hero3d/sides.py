"""Shows a model from the front, left, back and right with soft light: python sides.py <out.jpg> <model without ending>..."""
import sys, numpy as np
from PIL import Image
def views(b, K=300, height=2.55, n=1600000):
    z = np.load(b + '.npz'); v, f, uv = z['v'].astype(float) * [-1, 1, 1], z['f'], z['uv']; v -= (v.min(0) + v.max(0)) / 2; v *= height / np.ptp(v, 0).max(); tex = np.asarray(Image.open(b + '_color.png').convert('RGB')) / 255.
    m = np.asarray(Image.open(b + '_mask.png').convert('RGBA')) / 255. if __import__('os').path.exists(b + '_mask.png') else None
    rng = np.random.default_rng(0); a, p, q = v[f[:, 0]], v[f[:, 1]], v[f[:, 2]]; N = np.cross(p - a, q - a) * -1; ar = np.linalg.norm(N, axis=1); N /= np.maximum(ar, 1e-12)[:, None]; t = rng.choice(len(f), n, p=ar / ar.sum()); r = rng.random((n, 2)); o = r.sum(1) > 1; r[o] = 1 - r[o]; w = np.c_[1 - r.sum(1), r]
    P = (v[f[t]] * w[..., None]).sum(1); U = (uv[f[t]] * w[..., None]).sum(1); h, W = tex.shape[:2]; at = np.clip(((1 - U[:, 1]) * h).astype(int), 0, h - 1), np.clip((U[:, 0] * W).astype(int), 0, W - 1); c = tex[at] ** .7
    if m is not None: c = c * (.45 + .55 * m[at][:, 1:2]); c = c * (1 - m[at][:, 2:3]) + m[at][:, 2:3] * np.clip(tex[at] * 2.2 + .12, 0, 1) * 1.6
    H = int((height + .12) * K); out = []
    for deg in (0, 90, 180, 270):
        g = np.radians(deg); see = np.array([np.sin(g), 0, np.cos(g)]); right = np.array([-np.cos(g), 0, np.sin(g)]); light = see * .7 + right * -.35 + np.array([0, .65, 0]); s = np.clip(np.abs(N[t] @ (light / np.linalg.norm(light))), 0, 1) * .75 + .4
        im = np.full((H, H, 3), .23); x = (P @ right * K + H / 2).astype(int); y = (H / 2 - P[:, 1] * K).astype(int); ok = (x >= 0) & (x < H) & (y >= 0) & (y < H); d = np.argsort((P @ see)[ok]); im[y[ok][d], x[ok][d]] = np.clip(c * s[:, None], 0, 1)[ok][d]; e = int(H * .14) if np.ptp(v[:, 0]) < height * .72 else 0; out.append(im[:, e:H - e])
    return np.concatenate(out, 1)
if __name__ == '__main__':
    rows = [views(b) for b in sys.argv[2:]]; W = max(r.shape[1] for r in rows); rows = [np.pad(r, ((0, 6), (0, W - r.shape[1]), (0, 0)), constant_values=.1) for r in rows]; Image.fromarray((np.concatenate(rows) * 255).astype(np.uint8)).save(sys.argv[1], quality=88)
