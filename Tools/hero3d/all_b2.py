"""TRELLIS.2 paints the shapes and keeps the paint on disk. Waits for shapes that are still being made. python all_b2.py <seed> <name>...
A name such as brakka_s11 paints with seed 11; link in/ and out/<name>_full.npz to the first one."""
from common import *; import sys, time, gc, traceback, numpy as np, trimesh; from PIL import Image; import phone
seed, names = int(sys.argv[1]), sys.argv[2:]; t = time.time(); say = lambda *a: print(f'[{time.time() - t:5.0f}s]', *a, flush=True)
trellis_parts(); from trellis2.pipelines import Trellis2TexturingPipeline
p = Trellis2TexturingPipeline.from_pretrained('microsoft/TRELLIS.2-4B', config_file='texturing_pipeline.json'); p.to(torch.device('cuda')); say('loaded')
b1_over = lambda: os.path.exists('state_b1')
for n in names:
    while not os.path.exists(f'out/{n}_full.npz') and not b1_over(): time.sleep(2)
    if not os.path.exists(f'out/{n}_full.npz') or os.path.exists(f'out/{n}_paint.pt'): say('skip', n); continue
    try:
        cut = f'in/{n}.png'; d = np.load(f'out/{n}_full.npz'); v, f = torch.tensor(d['v']).cuda(), torch.tensor(d['f']).cuda(); best = phone.fit(v, f, cut, n)
        if best[0][0] - next(b[0] for b in best if np.allclose(b[1], np.eye(3))) > .03: v = v @ torch.tensor(best[0][1], dtype=torch.float32).cuda().T; say(n, 'turned to face forward', best[0][1])
        with torch.no_grad():
            m = p.preprocess_mesh(trimesh.Trimesh(v.cpu().numpy().astype(np.float64), f.cpu().numpy(), process=False)); torch.manual_seed(int(n.rsplit('_s', 1)[1]) if n.rsplit('_s', 1)[-1].isdigit() else seed)
            cond = p.get_cond([p.preprocess_image(Image.open(cut))], 1024); x = p.decode_tex_slat(p.sample_tex_slat(cond, p.models['tex_slat_flow_model_1024'], p.encode_shape_slat(m, 1024)))
        torch.save(dict(at=x.feats.float().cpu(), co=x.coords.cpu(), sh=[*x.shape, *x.spatial_shape], v=np.asarray(m.vertices, np.float32), f=np.asarray(m.faces, np.int32)), f'out/{n}_part.pt'); os.rename(f'out/{n}_part.pt', f'out/{n}_paint.pt')
        say(n, 'painted', 'peak GB', round(torch.cuda.max_memory_allocated() / 1e9, 1)); del x, v, f, cond, m
    except Exception: traceback.print_exc(); say('FAILED', n, 'paint')
    gc.collect(); torch.cuda.empty_cache()
say('B2-DONE')
