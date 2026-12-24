import sys; sys.path[:0] = ['/content/job/compat', '/content/job']
import torch, flash_attn as fa, numpy as np
torch.manual_seed(0); d = 'cuda'
def slow(q, k, v): return torch.einsum('hqk,khc->qhc', (torch.einsum('qhc,khc->hqk', q, k) / q.shape[-1] ** .5).softmax(-1), v)
lq, lk = [5, 0, 33, 7, 1, 33], [9, 3, 2, 7, 40, 33]
q = torch.randn(sum(lq), 4, 16, device=d); k = torch.randn(sum(lk), 4, 16, device=d); v = torch.randn_like(k)
cu = lambda l: torch.tensor([0] + list(np.cumsum(l)), device=d).int()
want = torch.cat([slow(a, b, c) for a, b, c in zip(q.split(lq), k.split(lk), v.split(lk))])
err = (fa.flash_attn_varlen_func(q, k, v, cu(lq), cu(lk)) - want).abs().max().item(); print('attention error', err); assert err < 1e-4
import cumesh, o_voxel, flex_gemm, cudavoxelize, fillhole_cpp, vecshape, trimesh
s = trimesh.creation.icosphere(subdivisions=5); bvh = cumesh.cuBVH(torch.tensor(s.vertices).float().cuda(), torch.tensor(s.faces).int().cuda())
_, f, t = bvh.ray_trace(torch.tensor([[0., 0, 3], [0, 0, 3]]).cuda(), torch.tensor([[0., 0, -1], [0, 0, 1]]).cuda()); print('ray hit/miss', f.tolist(), t.tolist()); assert f[0] >= 0 and t[1] >= 999
print('selftest ok')
