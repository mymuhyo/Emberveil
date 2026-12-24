"""A: TRELLIS.2 makes both the shape and the colours."""
from common import *; import sys, time; from PIL import Image; import phone; from flex_gemm.ops.grid_sample import grid_sample_3d
cut, out, seed = sys.argv[1], sys.argv[2], int(sys.argv[3]); trellis_parts(); from trellis2.pipelines import Trellis2ImageTo3DPipeline
t = time.time(); p = Trellis2ImageTo3DPipeline.from_pretrained('microsoft/TRELLIS.2-4B'); p.to(torch.device('cuda')); print('loaded', round(time.time() - t), 's', flush=True)
for kind in ('1536_cascade', '1024_cascade'):
    try: t = time.time(); m = p.run(Image.open(cut), seed=seed, pipeline_type=kind)[0]; print(kind, round(time.time() - t), 's', 'peak GB', round(torch.cuda.max_memory_allocated() / 1e9, 1), flush=True); break
    except torch.cuda.OutOfMemoryError: print(kind, 'needs more memory'); torch.cuda.empty_cache()
del p; torch.cuda.empty_cache(); at, co, org, vs, sh = m.attrs.float(), m.coords, torch.as_tensor(m.origin).float().cuda(), float(m.voxel_size), m.voxel_shape; co = torch.cat([torch.zeros_like(co[:, :1]), co], 1)
sample = lambda q: grid_sample_3d(at, co, shape=sh, grid=((z_up(q) - org) / vs).reshape(1, -1, 3), mode='trilinear').reshape(-1, at.shape[1])
v = y_up(m.vertices); phone.fit(v, m.faces, cut, out); phone.make(v, m.faces, sample, out)
