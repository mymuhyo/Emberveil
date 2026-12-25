"""Turns a huge generated mesh into a phone-size one, keeping the detail in textures."""
import json, time, numpy as np, torch, cv2, trimesh, cumesh
from PIL import Image
from uvraster import rasterize_uv

def norm(x): return x / x.norm(dim=-1, keepdim=True).clamp_min(1e-12)

def vertex_normals(v, f):
    t = v[f.long()]; n = torch.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0], dim=1); out = torch.zeros_like(v)
    for i in range(3): out.index_add_(0, f[:, i].long(), n)
    return norm(out)

def sphere(n, device='cuda'):
    i = torch.arange(n, device=device) + .5; z = 1 - 2 * i / n; a = i * np.pi * (1 + 5 ** .5); r = (1 - z * z).sqrt()
    return torch.stack([r * a.cos(), r * a.sin(), z], 1)

def keep_visible(v, f, rays=96):
    """Drops faces nobody can ever see, such as inner layers, so the triangle budget goes to the outside."""
    bvh = cumesh.cuBVH(v, f); t = v[f.long()]; c = t.mean(1); n = norm(torch.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0], dim=1)); seen = torch.zeros(len(f), dtype=torch.bool, device=v.device)
    for d in sphere(rays):
        side = (n * d).sum(1); at = torch.nonzero((side > .05) & ~seen)[:, 0]
        if len(at): seen[at] = bvh.ray_trace(c[at] + n[at] * 1e-3, d.expand(len(at), 3))[2] > 900
    hit = torch.zeros(len(v), dtype=torch.bool, device=v.device); hit[f[seen].long().reshape(-1)] = True  # keep the neighbours too, to avoid pinholes
    return hit[f.long()].any(1)

def fit(v, f, cut, name):
    """Compares outlines with the painting for all 24 orientations. Catches a model that faces the wrong way."""
    a = np.array(Image.open(cut))[..., 3] > 128; ys, xs = np.nonzero(a); a = a[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
    S = 192; h = S / a.shape[0]; want = cv2.resize(a.astype(np.uint8), (max(1, round(a.shape[1] * h)), S), interpolation=cv2.INTER_AREA) > 0
    t = v[f.long()]; w = torch.rand(2, 4_000_000, device=v.device); w = torch.where(w.sum(0) > 1, 1 - w, w); area = torch.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0], dim=1).norm(dim=1)
    i = torch.searchsorted(area.cumsum(0), torch.rand(4_000_000, device=v.device) * area.sum()).clamp_max(len(f) - 1); p = t[i, 0] + (t[i, 1] - t[i, 0]) * w[0, :, None] + (t[i, 2] - t[i, 0]) * w[1, :, None]
    best = []
    for perm in [(0, 1, 2), (0, 2, 1), (1, 0, 2), (1, 2, 0), (2, 0, 1), (2, 1, 0)]:
        for s in range(8):
            sg = [1 - 2 * (s >> k & 1) for k in range(3)]; R = np.zeros((3, 3)); R[range(3), perm] = sg
            if np.linalg.det(R) < 0: continue
            q = p @ torch.tensor(R.T, dtype=torch.float32, device=v.device); q = q[:, :2] - q[:, :2].amin(0); q = q / q[:, 1].max() * (S - 1); W = max(want.shape[1], int(q[:, 0].max()) + 1)
            im = np.zeros((S, W), bool); im[(S - 1 - q[:, 1]).long().cpu().numpy(), q[:, 0].long().cpu().numpy()] = True; o = (W - want.shape[1]) // 2; ref = np.zeros((S, W), bool); ref[:, o:o + want.shape[1]] = want
            best.append(((im & ref).sum() / (im | ref).sum(), R.tolist()))
    best.sort(key=lambda x: -x[0]); print(name, 'outline match, best three:', [(round(float(b[0]), 3), b[1]) for b in best[:3]], 'as delivered:', round(float(next(b[0] for b in best if np.allclose(b[1], np.eye(3)))), 3), flush=True); return best

def mend(v, f):
    """The rebuilding step sometimes leaves points without a position. One is enough to make a whole body count as a crumb, so they move to the middle of their neighbours."""
    bad = ~torch.isfinite(v).all(1); lost = int(bad.sum()); f = f.long()
    for _ in range(20):
        if not bad.any(): break
        total, count = torch.zeros_like(v), torch.zeros(len(v), 1, device=v.device)
        for i in range(3):
            for j in range(3):
                ok = bad[f[:, i]] & ~bad[f[:, j]]; total.index_add_(0, f[ok, i], v[f[ok, j]]); count.index_add_(0, f[ok, i], torch.ones(int(ok.sum()), 1, device=v.device))
        now = bad & (count[:, 0] > 0); v = torch.where(now[:, None], total / count.clamp_min(1), v); bad = bad & ~now
        if not now.any(): break
    return torch.where(bad[:, None], torch.zeros_like(v), v), lost

def make(hi_v, hi_f, sample, out, target=16000, size=2048, detail=None):
    """hi_*: full mesh, y up. sample(points on it) -> [colour rgb, metal, rough, alpha] in 0..1. detail: optional finer mesh for normals."""
    t0 = time.time(); say = lambda *a: print(f'[{time.time() - t0:5.0f}s] {out}', *a, flush=True)
    hi_v, hi_f = hi_v.float().cuda().contiguous(), hi_f.int().cuda().contiguous(); full = cumesh.cuBVH(hi_v, hi_f); say('full mesh', len(hi_v), len(hi_f))
    lo_, hi_ = hi_v.amin(0), hi_v.amax(0); res = 768; ext = (hi_ - lo_).max().item() * 1.02
    m = cumesh.CuMesh(); m.init(*cumesh.remeshing.remesh_narrow_band_dc(hi_v, hi_f, center=(lo_ + hi_) / 2, scale=(res + 3) / res * ext, resolution=res, band=1, project_back=.9, bvh=full))
    v, f = m.read(); v, lost = mend(v, f); m.init(v.contiguous(), f.contiguous()); say('rebuilt', m.num_faces, 'mended points', lost); m.simplify(700_000); v, f = m.read(); keep = keep_visible(v, f); say('visible', int(keep.sum()), 'of', len(f)); m.init(v.contiguous(), f[keep].contiguous())
    m.remove_unreferenced_vertices(); m.remove_small_connected_components(1e-5); m.fill_holes(max_hole_perimeter=5e-2); outer_v, outer_f = [x.clone() for x in m.read()]; shell = cumesh.cuBVH(outer_v, outer_f); on = vertex_normals(outer_v, outer_f)
    m.simplify(target); m.remove_duplicate_faces(); m.repair_non_manifold_edges(); m.remove_small_connected_components(2e-5); m.fill_holes(max_hole_perimeter=5e-2); lv, lf = [x.clone() for x in m.read()]; say('phone mesh', len(lv), len(lf)); ln = vertex_normals(lv, lf)
    m.init(lv.contiguous(), lf.contiguous()); v, f, uv, vm = m.uv_unwrap(compute_charts_kwargs=dict(threshold_cone_half_angle_rad=np.radians(75.), refine_iterations=2, global_iterations=2, smooth_strength=1), xatlas_pack_charts_kwargs=dict(padding=4, resolution=size), return_vmaps=True)
    v, f, uv = v.cuda(), f.cuda().long(), uv.cuda(); d, fi, w = cumesh.cuBVH(lv, lf).unsigned_distance(v, return_uvw=True); n = norm((ln[lf[fi].long()] * w[..., None]).sum(1)); say('texture layout', len(v), 'vertices, uv range', uv.min().item(), uv.max().item())
    # tangents, the usual way
    e1, e2 = v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]]; u1, u2 = uv[f[:, 1]] - uv[f[:, 0]], uv[f[:, 2]] - uv[f[:, 0]]; det = u1[:, :1] * u2[:, 1:] - u2[:, :1] * u1[:, 1:]; r = torch.where(det.abs() > 1e-14, 1 / det, 0.)
    T, B = torch.zeros_like(v), torch.zeros_like(v)
    for i in range(3): T.index_add_(0, f[:, i], norm((e1 * u2[:, 1:] - e2 * u1[:, 1:]) * r)); B.index_add_(0, f[:, i], norm((e2 * u1[:, :1] - e1 * u2[:, :1]) * r))
    T = norm(T - n * (n * T).sum(1, keepdim=True)); T = torch.where(T.norm(dim=1, keepdim=True) > .5, T, norm(torch.cross(n, n.roll(1, 1) + .1, dim=1))); sgn = torch.where((torch.cross(n, T, dim=1) * B).sum(1) < 0, -1., 1.)
    face, bary = rasterize_uv(uv.cpu().numpy(), f.cpu().numpy(), size); ok = face >= 0; fc = f[torch.tensor(face[ok]).cuda()]; wt = torch.tensor(bary[ok]).cuda()[..., None]; mix = lambda x: (x[fc] * wt).sum(1); say('covered', round(float(ok.mean()), 3))
    P, N, TT, S = mix(v), norm(mix(n)), norm(mix(T)), sgn[fc[:, 0]]
    # detail normals: look for the real surface along the phone mesh's own normal, else take the nearest point
    src_v, src_f = detail if detail is not None else (hi_v, hi_f); src_v, src_f = src_v.float().cuda().contiguous(), src_f.int().cuda().contiguous(); sb = cumesh.cuBVH(src_v, src_f); sn = vertex_normals(src_v, src_f); reach = ext * .012
    pos, hf, dist = sb.ray_trace(P + N * reach, -N); good = (hf >= 0) & (dist < 2 * reach); near, nf, nw = sb.unsigned_distance(P, return_uvw=True); hn = norm((sn[src_f[nf].long()] * nw[..., None]).sum(1)); idx = torch.nonzero(good)[:, 0]
    if len(idx): _, _, hw = (None, None, None); tri = src_v[src_f[hf[idx]].long()]; a, b, c = tri.unbind(1); q = pos[idx]; nn = torch.cross(b - a, c - a, dim=1); A = (nn * nn).sum(1).clamp_min(1e-30); wb = (torch.cross(q - a, c - a, dim=1) * nn).sum(1) / A; wc = (torch.cross(b - a, q - a, dim=1) * nn).sum(1) / A; ww = torch.stack([1 - wb - wc, wb, wc], 1); hn[idx] = norm((sn[src_f[hf[idx]].long()] * ww[..., None]).sum(1))
    hn = torch.where((hn * N).sum(1, keepdim=True) < 0, -hn, hn); flat = (hn * N).sum(1) < .25; hn[flat] = N[flat]; say('detail found by ray', round(good.float().mean().item(), 3), 'ignored', round(flat.float().mean().item(), 3))
    BT = torch.cross(N, TT, dim=1) * S[:, None]; tn = norm(torch.stack([(hn * TT).sum(1), (hn * BT).sum(1), (hn * N).sum(1).clamp_min(.05)], 1))
    # colour from the full mesh, soft shade from the outer shell
    _, cf, cw = full.unsigned_distance(P, return_uvw=True); at = (hi_v[hi_f[cf].long()] * cw[..., None]).sum(1); col = torch.cat([sample(x) for x in at.split(1_000_000)]).clamp(0, 1)
    ao = torch.zeros(len(P), device='cuda'); tot = torch.zeros_like(ao)
    for dr in sphere(64):
        c = (hn * dr).sum(1); i = torch.nonzero(c > 0)[:, 0]; t = shell.ray_trace(P[i] + N[i] * ext * .004, dr.expand(len(i), 3))[2]; ao[i] += c[i] * (t / (ext * .22)).clamp(0, 1); tot[i] += c[i]
    ao = (ao / tot.clamp_min(1e-6)).clamp(0, 1); say('light and shade')
    hole = (~ok).astype(np.uint8)
    def img(x, fill):
        im = np.zeros((size, size, x.shape[1]), np.uint8); im[ok] = (x.cpu().numpy() * 255 + .5).astype(np.uint8); _, lab = cv2.distanceTransformWithLabels(hole, cv2.DIST_L2, 5, labelType=cv2.DIST_LABEL_PIXEL); pts = np.zeros(lab.max() + 1, np.int64); pts[lab[ok]] = np.nonzero(ok.ravel())[0]
        return im.reshape(-1, x.shape[1])[pts[lab]].reshape(im.shape)
    flip = lambda a: a[::-1]  # stored with v = 0 at the bottom, as Unity expects
    base = img(col[:, :3], 0); mask = img(torch.stack([col[:, 3], ao, torch.zeros_like(ao), 1 - col[:, 4]], 1), 0); nor = img(tn * .5 + .5, 0)
    Image.fromarray(flip(base)).save(f'{out}_color.png'); Image.fromarray(flip(mask), 'RGBA').save(f'{out}_mask.png'); Image.fromarray(flip(nor)).save(f'{out}_normal.png')
    np.savez_compressed(f'{out}.npz', v=v.cpu().numpy().astype(np.float32), n=n.cpu().numpy().astype(np.float32), t=torch.cat([T, sgn[:, None]], 1).cpu().numpy().astype(np.float32), uv=uv.cpu().numpy().astype(np.float32), f=f.cpu().numpy().astype(np.int32))
    m.init(outer_v.contiguous(), outer_f.contiguous()); m.simplify(250_000); a, b = m.read(); trimesh.Trimesh(a.cpu().numpy(), b.cpu().numpy(), process=False).export(f'{out}_shape.ply'); say('saved')
