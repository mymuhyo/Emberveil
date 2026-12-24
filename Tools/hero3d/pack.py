# Turns the Colab mesh file into the simple layout HeroImporter reads: counts, positions, normals, tangents, uv, triangles.
import sys, numpy as np
z = np.load(sys.argv[1]); v, n, t, uv, f = (z[k] for k in ('v', 'n', 't', 'uv', 'f'))
assert v.shape[1] == n.shape[1] == f.shape[1] == 3 and t.shape[1] == 4 and uv.shape[1] == 2 and f.max() < len(v)
with open(sys.argv[2], 'wb') as o:
    np.array([len(v), f.size], np.int32).tofile(o)
    for a in (v, n, t, uv): a.astype(np.float32).tofile(o)
    f.astype(np.int32).tofile(o)
print(len(v), 'vertices', len(f), 'triangles', 'size', np.ptp(v, axis=0).round(3))
