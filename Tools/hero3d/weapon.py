"""Puts a generated weapon into the hand and writes the file HeroImporter reads: python weapon.py <name>.npz <name> <name>.bytes
The big oak goes the same way, held at its foot. weapons.json: height in metres, where the hand holds it (0 bottom, 1 top), 'bow' for weapons that lie along z with the string toward +x,
'string' for a new bow string: its x, lowest and highest point, and a point on the gem that lends it its colour."""
import sys, json, os, numpy as np
from rig import load, save
c = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'weapons.json')))[sys.argv[2]]
v, n, t, uv, f = load(sys.argv[1], c['height']); w = np.ones(3); w[[0, 2]] = c.get('thick', 1); v = v * w; n = n / w; n /= np.linalg.norm(n, axis=1, keepdims=True)
if 'string' in c:  # the generated string is broken: cut it off and stretch a new one that shines like the gem at 'like'
    x, low, high, like = c['string']; old = (v[f][:, :, 0].max(1) < x + .03) & (v[f][:, :, 1].min(1) > low + .06) & (v[f][:, :, 1].max(1) < high - .06); f = f[~old]
    gem = uv[np.argmin(np.linalg.norm(v - like, axis=1))]; ring = np.array([[np.cos(a), 0, np.sin(a)] for a in np.arange(5) * 2 * np.pi / 5]); b = len(v)
    v = np.r_[v, ring * .011 + [x, low, 0], ring * .011 + [x, high, 0]]; n = np.r_[n, ring, ring]; t = np.r_[t, np.tile([0, 1., 0, 1], (10, 1))]; uv = np.r_[uv, np.tile(gem, (10, 1))]
    f = np.r_[f, [q for i in range(5) for j in [(i + 1) % 5] for q in ([b + i, b + 5 + i, b + j], [b + j, b + 5 + i, b + 5 + j])]]
at = c['grip'] * c['height']; near = np.abs(v[:, 1] - at) < c['height'] * .04
middle = np.array([(v[near, 0].min() + v[near, 0].max()) / 2, at, (v[near, 2].min() + v[near, 2].max()) / 2])
if c.get('kind') == 'bow': grip = v[near & (v[:, 0] > np.percentile(v[near, 0], 40))]; middle[0] = np.median(grip[:, 0])  # the string is on the other side
if c.get('kind') == 'shield': middle[2] = v[:, 2].min() - c.get('gap', .06)
v = v - middle
if c.get('kind') == 'bow': R = np.array([[-1., 0, 0], [0, 0, 1], [0, 1, 0]]); v, n = v @ R.T, n @ R.T; t = np.c_[t[:, :3] @ R.T, t[:, 3]]
print(sys.argv[2], len(f), 'triangles, from', v.min(0).round(2), 'to', v.max(0).round(2))
i = np.zeros((len(v), 4), int); k = np.zeros((len(v), 4)); k[:, 0] = 1; save(sys.argv[3], v, n, t, uv, f, ['grip'], {'grip': (np.zeros(3), None)}, i, k)
