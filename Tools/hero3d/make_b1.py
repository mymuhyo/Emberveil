"""B, part 1: VecShape makes a rough shape, Direct3D-V3 1.1 sharpens it."""
from common import *; import sys, time, numpy as np, trimesh; from PIL import Image; cut, out, seed = sys.argv[1], sys.argv[2], int(sys.argv[3])
from direct3d.utils.inputs import load_vecshape, generate_coarse_mesh; from direct3d import Direct3DV3Pipeline
t = time.time(); vs = load_vecshape('wushuang98/VecShape', 'cuda'); c = generate_coarse_mesh(vs, Image.open(cut), seed); print('rough shape', len(c.faces), round(time.time() - t), 's', flush=True); c.export(out + '_rough.ply'); del vs; torch.cuda.empty_cache()
t = time.time(); p = Direct3DV3Pipeline.from_pretrained('wushuang98/Direct3D-V3-1.1', image_encoder='cocktailpeanut/dinov3-vith16plus-pretrain-lvd1689m').to('cuda'); print('loaded', round(time.time() - t), 's', flush=True)
for tokens in (180_000, 110_000, 70_000):
    try: t = time.time(); m = p(Image.open(cut), c, resolution=1024, seed=seed, max_tokens=tokens, background_removed=True, target_faces=3_000_000); print('sharp shape', len(m.faces), round(time.time() - t), 's', 'peak GB', round(torch.cuda.max_memory_allocated() / 1e9, 1), 'tokens', tokens, flush=True); break
    except torch.cuda.OutOfMemoryError: print(tokens, 'needs more memory', flush=True); torch.cuda.empty_cache()
np.savez(out + '_full.npz', v=m.vertices.astype(np.float32), f=m.faces.astype(np.int32))
