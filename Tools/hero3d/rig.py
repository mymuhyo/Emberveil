"""Gives a generated hero joints, skin weights and bolder proportions, and writes the file HeroImporter reads.
Units are metres in Unity's axes: the hero faces +z, his left side is -x."""
import sys, json, numpy as np

def load(path, height=2.55):
    z = np.load(path); flip = np.array([-1., 1, 1]); v = z['v'].astype(float) * flip; n = z['n'].astype(float) * flip; t = z['t'].astype(float) * [-1, 1, 1, -1]
    v -= [(v[:, 0].min() + v[:, 0].max()) / 2, v[:, 1].min(), (v[:, 2].min() + v[:, 2].max()) / 2]; v *= height / np.ptp(v[:, 1])
    return v, n, t, z['uv'].astype(float), z['f'][:, [0, 2, 1]]

def step(x, at, band): s = np.clip((x - at) / band + .5, 0, 1); return s * s * (3 - 2 * s)

def rig(v, c):
    """c: the joints of the left side and centre plus the cut lines, measured on the front and side views."""
    J = {}
    for name, (p, parent) in c['joints'].items():
        if name.endswith('.l'):
            J[name] = (np.array(p, float), parent); J[name[:-1] + 'r'] = (np.array(p, float) * [-1, 1, 1], parent[:-1] + 'r' if parent.endswith('.l') else parent)
        else: J[name] = (np.array(p, float), parent)
    names = list(J); ix = {n: i for i, n in enumerate(names)}; W = np.zeros((len(v), len(names))); x, y, z = v.T; out = np.abs(x); at = lambda n: J[n][0]
    left = np.where(x < 0, 1., 0.)
    head_out = c.get('head_out', c['pad_in']); head_out = np.interp(y, *np.array(head_out).T) if isinstance(head_out, list) else head_out  # or by height, for antlers: [[height, out], ...]
    def give(name, w, side=None): W[:, ix[name]] += w if side is None else w * side
    line = np.interp(-y, -np.array([p[1] for p in c['arm_line']]), [p[0] for p in c['arm_line']])
    arm = step(out, line, .02) * step(y, c['arm_low'], .01) * (1 - step(y, c['pad_low'] + .02, .02))
    pad = np.zeros(len(v))
    for side, s in (('l', x < 0), ('r', x >= 0)):
        p = np.array(c['pad'][side]); low = np.interp(out, p[:, 0], p[:, 1]); pad = np.where(s, step(y, low, .03) * step(out, c['pad_in'] + np.clip(2.12 - y, 0, .3) * -.05, .025), pad)
    if 'pad_top' in c: pad = pad * (1 - step(y, c['pad_top'], .03))  # a wide hat above the shoulders
    if 'head_line' in c: h = np.array(c['head_line']); ahead = step(z, np.interp(y, h[:, 0], h[:, 1]), .06) * step(y, c['head_low'], .03) * (1 - step(out, head_out, .03)); pad = pad * (1 - ahead)  # horns belong to the head
    arm = arm * (1 - pad); rest = np.clip(1 - arm - pad, 0, 1)
    for s, side in (('l', left), ('r', 1 - left)):
        give('pad.' + s, pad, side); q = np.c_[-out if s == 'l' else out, y, z]
        def along(a, b): d = at(b) - at(a); return (q - at(b)) @ d / np.linalg.norm(d)
        el = step(along('upperarm.' + s, 'lowerarm.' + s), 0, .10); wr = step(along('lowerarm.' + s, 'wrist.' + s), 0, .05)
        give('upperarm.' + s, arm * (1 - el), side); give('lowerarm.' + s, arm * el * (1 - wr), side); give('hand.' + s, arm * el * wr, side)
    head = rest * step(y, c['head_low'], c.get('head_band', .03)) * (1 - step(out, head_out, .03))
    if 'head_line' in c: h = np.array(c['head_line']); head = head * step(z, np.interp(y, h[:, 0], h[:, 1]), .06)  # a head that sticks out in front: [height, how far forward it starts]
    rest = rest - head; give('head', head)
    leg_r = np.hypot(out - np.interp(y, [at('lowerleg.r')[1], at('upperleg.r')[1]], [at('lowerleg.r')[0], at('upperleg.r')[0]]), z - .0)
    if 'leg_line' in c: h = np.array(c['leg_line']); leg = 1 - step(y, np.interp(out, h[:, 0], h[:, 1]), .05)  # bare hips: [distance from the middle, where the leg starts]
    else: leg = np.maximum(1 - step(y, c['skirt_low'], .01), (1 - step(y, c.get('leg_top', c['skirt_low'] + .12), .05)) * (1 - step(leg_r, c['thigh'], .015)))
    legs = rest * leg; rest = rest - legs
    for s, side in (('l', left), ('r', 1 - left)):
        kn = 1 - step(y, at('lowerleg.' + s)[1], .11); an = 1 - step(y, at('foot.' + s)[1] + .02, .05); to = step(z, at('toes.' + s)[2], .06)
        give('upperleg.' + s, legs * (1 - kn), side); give('lowerleg.' + s, legs * kn * (1 - an), side); give('foot.' + s, legs * kn * an * (1 - to), side); give('toes.' + s, legs * kn * an * to, side)
    belt = 1 - step(y, c['belt'], .10); skirt = rest * belt; torso = rest - skirt; mid = step(-x, 0, .12)
    if c.get('skirt', True): give('skirt.l', skirt * mid); give('skirt.r', skirt * (1 - mid))
    else: torso = torso + skirt
    if 'hair' in c: loose = torso * (1 - step(z, c['hair'][0], .05)) * step(y, c['hair'][1], .04); give('chest', loose); torso = torso - loose  # long hair moves with the back: [how far behind, how low]
    ch = step(y, at('chest')[1], .16); sp = step(y, at('spine')[1], .10); give('chest', torso * ch); give('spine', torso * (1 - ch) * sp); give('hips', torso * (1 - ch) * (1 - sp))
    return names, J, W

def smooth(v, f, W, rounds):
    """Spreads weights along the surface only, so an arm never pulls on the hip beside it."""
    k = np.unique(np.round(v * 20000).astype(np.int64), axis=0, return_inverse=True)[1].ravel(); m = k.max() + 1; g = k[f]; e = np.concatenate([g[:, [0, 1]], g[:, [1, 2]], g[:, [2, 0]]]); e = np.concatenate([e, e[:, ::-1]]); e = np.unique(e[e[:, 0] != e[:, 1]], axis=0)
    c = np.bincount(k, minlength=m); w = np.stack([np.bincount(k, W[:, b], m) / c for b in range(W.shape[1])], 1); deg = np.maximum(np.bincount(e[:, 0], minlength=m), 1)
    for _ in range(rounds): w = .5 * w + .5 * np.stack([np.bincount(e[:, 0], w[e[:, 1], b], m) / deg for b in range(w.shape[1])], 1)
    return w[k]

def top(W, k=4):
    i = np.argsort(-W, 1)[:, :k]; w = np.take_along_axis(W, i, 1); w[w < .02] = 0; return i, w / w.sum(1, keepdims=True)

def reshape(v, n, names, J, W, sizes, lengths):
    """Makes parts bigger around their joint, or longer toward the next one, carrying every joint further out along with them."""
    M, new = {}, {}
    for b in names:
        p, par = J[b]; s = np.array(sizes.get(b.split('.')[0], [1, 1, 1]), float)
        new[b] = M[par][0] @ (p - J[par][0]) * lengths.get(b.split('.')[0], 1) + new[par] if par else p * lengths.get(b, 1); M[b] = (np.diag(s),)
        # A joint further out keeps its place on the bigger part, but its own size starts afresh.
    q = sum(W[:, [i]] * ((v - J[b][0]) @ M[b][0].T + new[b]) for i, b in enumerate(names))
    r = sum(W[:, [i]] * (n @ np.linalg.inv(M[b][0])) for i, b in enumerate(names)); r /= np.linalg.norm(r, axis=1, keepdims=True)
    low = q[:, 1].min(); q[:, 1] -= low; return q, r, {b: (new[b] - [0, low, 0], J[b][1]) for b in names}

def save(path, v, n, t, uv, f, names, J, i, w):
    with open(path, 'wb') as o:
        np.array([len(v), f.size, len(names)], np.int32).tofile(o)
        for a in (v, n, t, uv): a.astype(np.float32).tofile(o)
        f.astype(np.int32).tofile(o); i.astype(np.int32).tofile(o); w.astype(np.float32).tofile(o)
        np.array([J[b][0] for b in names], np.float32).tofile(o)
        for b in names: s = b.encode(); o.write(bytes([len(s)]) + s)

if __name__ == '__main__':
    c = json.load(open(sys.argv[2])); v, n, t, uv, f = load(sys.argv[1]); names, J, W = rig(v, c); print('unassigned', int((W.sum(1) < .99).sum()), 'over', int((W.sum(1) > 1.01).sum()))
    W = smooth(v, f, W / W.sum(1, keepdims=True), 3); i, w = top(W); W4 = np.zeros_like(W); np.put_along_axis(W4, i, w, 1)
    print({b: int((W4[:, k] > .5).sum()) for k, b in enumerate(names)})
    q, r, K = reshape(v, n, names, J, W4, c['sizes'], c['lengths']); a = t[:, :3] - r * (t[:, :3] * r).sum(1, keepdims=True); t = np.c_[a / np.maximum(np.linalg.norm(a, axis=1, keepdims=True), 1e-6), t[:, 3]]
    print('height', np.ptp(v[:, 1]).round(2), '->', np.ptp(q[:, 1]).round(2)); save(sys.argv[3], q, r, t, uv, f, names, K, i, w)
    np.savez(sys.argv[3] + '.dbg.npz', v=v, q=q, f=f, uv=uv, W=W4, names=names, J=np.array([J[b][0] for b in names]), K=np.array([K[b][0] for b in names]), par=[J[b][1] or '' for b in names])
