"""Shapes for many pictures. Each AI model is loaded once. python all_b1.py <seed> <name>..."""
from common import *; import sys, time, gc, traceback, numpy as np; from PIL import Image
from direct3d.utils.inputs import load_vecshape, generate_coarse_mesh; from direct3d import Direct3DV3Pipeline
seed, names = int(sys.argv[1]), [n for n in sys.argv[2:] if not os.path.lexists(f'out/{n}_full.npz')]  # a link is a repaint of a shape made elsewhere
t = time.time(); say = lambda *a: print(f'[{time.time() - t:5.0f}s]', *a, flush=True); vs = load_vecshape('wushuang98/VecShape', 'cuda'); rough = {}
for n in names:
    try: rough[n] = generate_coarse_mesh(vs, Image.open(f'in/{n}.png'), seed); say(n, 'rough shape', len(rough[n].faces))
    except Exception: traceback.print_exc(); say('FAILED', n, 'rough')
del vs; gc.collect(); torch.cuda.empty_cache()
p = Direct3DV3Pipeline.from_pretrained('wushuang98/Direct3D-V3-1.1', image_encoder='cocktailpeanut/dinov3-vith16plus-pretrain-lvd1689m').to('cuda'); say('loaded')
for n, c in rough.items():
    for tokens in ((450_000,) if n in ('oak2',) else ()) + (180_000, 110_000, 70_000):  # leaves have far more surface than a body
        try:
            m = p(Image.open(f'in/{n}.png'), c, resolution=1024, seed=seed, max_tokens=tokens, background_removed=True, target_faces=3_000_000)
            np.savez(f'out/{n}_part.npz', v=m.vertices.astype(np.float32), f=m.faces.astype(np.int32)); os.rename(f'out/{n}_part.npz', f'out/{n}_full.npz')
            say(n, 'sharp shape', len(m.faces), 'peak GB', round(torch.cuda.max_memory_allocated() / 1e9, 1), 'tokens', tokens); break
        except torch.cuda.OutOfMemoryError: say(n, tokens, 'needs more memory'); gc.collect(); torch.cuda.empty_cache()
        except Exception: traceback.print_exc(); say('FAILED', n, 'sharp'); break
say('B1-DONE')
