"""B, part 2: TRELLIS.2 paints that shape."""
from common import *; import sys, time, numpy as np, trimesh; from PIL import Image; import phone; from flex_gemm.ops.grid_sample import grid_sample_3d
cut, out, seed = sys.argv[1], sys.argv[2], int(sys.argv[3]); d = np.load(out + '_full.npz'); v, f = torch.tensor(d['v']).cuda(), torch.tensor(d['f']).cuda(); best = phone.fit(v, f, cut, out)
if best[0][0] - next(b[0] for b in best if np.allclose(b[1], np.eye(3))) > .03: R = torch.tensor(best[0][1], dtype=torch.float32).cuda(); v = v @ R.T; print('turned to face forward', best[0][1], flush=True)
trellis_parts(); from trellis2.pipelines import Trellis2TexturingPipeline
p = Trellis2TexturingPipeline.from_pretrained('microsoft/TRELLIS.2-4B', config_file='texturing_pipeline.json'); p.to(torch.device('cuda')); t = time.time()
with torch.no_grad():
    m = p.preprocess_mesh(trimesh.Trimesh(v.cpu().numpy().astype(np.float64), f.cpu().numpy(), process=False)); torch.manual_seed(seed); cond = p.get_cond([p.preprocess_image(Image.open(cut))], 1024); sl = p.encode_shape_slat(m, 1024); print('read the shape', round(time.time() - t), 's', flush=True)
    vox = p.decode_tex_slat(p.sample_tex_slat(cond, p.models['tex_slat_flow_model_1024'], sl)); print('painted', round(time.time() - t), 's', 'peak GB', round(torch.cuda.max_memory_allocated() / 1e9, 1), flush=True)
del p; torch.cuda.empty_cache(); at, co, sh = vox.feats.float(), vox.coords, torch.Size([*vox.shape, *vox.spatial_shape]); sample = lambda q: grid_sample_3d(at, co, shape=sh, grid=((z_up(q) + .5) * 1024).reshape(1, -1, 3), mode='trilinear').reshape(-1, at.shape[1])
phone.make(y_up(torch.tensor(np.asarray(m.vertices)).float().cuda()), torch.tensor(np.asarray(m.faces)).cuda(), sample, out)
