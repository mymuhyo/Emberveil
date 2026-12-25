"""Makes the phone-size models from the painted ones. python all_b3.py <name>:<triangles>:<texture size>..."""
from common import *; import sys, time, gc, traceback, numpy as np; import phone; from flex_gemm.ops.grid_sample import grid_sample_3d
t = time.time(); say = lambda *a: print(f'[{time.time() - t:5.0f}s]', *a, flush=True)
for job in sys.argv[1:]:
    n, tri, size = job.split(':')
    while not os.path.exists(f'out/{n}_paint.pt') and not os.path.exists('state_b2'): time.sleep(2)
    if not os.path.exists(f'out/{n}_paint.pt'): say('skip', n); continue
    for attempt in range(4):
        try:
            d = torch.load(f'out/{n}_paint.pt', weights_only=False); at, co, sh = d['at'].cuda(), d['co'].cuda(), torch.Size(d['sh'])
            sample = lambda q: grid_sample_3d(at, co, shape=sh, grid=((z_up(q) + .5) * 1024).reshape(1, -1, 3), mode='trilinear').reshape(-1, at.shape[1])
            phone.make(y_up(torch.tensor(d['v']).cuda()), torch.tensor(d['f']).cuda(), sample, f'out/{n}', target=int(tri), size=int(size)); say('READY', n); break
        except torch.cuda.OutOfMemoryError: say(n, 'waits for memory'); at = co = None; gc.collect(); torch.cuda.empty_cache(); time.sleep(30)
        except Exception: traceback.print_exc(); say('FAILED', n, 'phone'); break
    at = co = d = None; gc.collect(); torch.cuda.empty_cache()
say('B3-DONE')
