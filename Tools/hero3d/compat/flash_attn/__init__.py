"""The flash_attn functions these generators call, written with PyTorch's built-in attention."""
import torch
import torch.nn.functional as F


def _attend(q, k, v, mask=None):  # [B, L, H, C]
    k, v = k.to(q.dtype), v.to(q.dtype)
    out = F.scaled_dot_product_attention(q.transpose(1, 2), k.transpose(1, 2), v.transpose(1, 2), attn_mask=mask)
    return out.transpose(1, 2)


def flash_attn_func(q, k, v, *a, **kw):
    return _attend(q, k, v)


def flash_attn_qkvpacked_func(qkv, *a, **kw):
    return _attend(*qkv.unbind(2))


def flash_attn_varlen_func(q, k, v, cu_q, cu_k, max_q=None, max_k=None, *a, **kw):
    sq, sk = cu_q.long(), cu_k.long()
    lq, lk = sq.diff(), sk.diff()
    if len(lq) == 1:
        return _attend(q[None], k[None], v[None])[0]
    out = q.new_empty(q.shape[0], q.shape[1], v.shape[2])
    # Group sequences of similar length so padding stays small.
    order = torch.argsort(torch.maximum(lq, lk), descending=True)
    lengths = torch.maximum(lq, lk)[order].tolist()
    i = 0
    while i < len(lengths):
        n = max(1, min(4096, int(6e7 // max(1, lengths[i]) ** 2)))
        ids = order[i:i + n]
        i += n
        a_, b_ = lq[ids], lk[ids]
        mq, mk = int(a_.max()), int(b_.max())
        if mq == 0:
            continue
        rq, rk = torch.arange(mq, device=q.device)[None], torch.arange(mk, device=q.device)[None]
        inq, ink = rq < a_[:, None], rk < b_[:, None]
        gq = (sq[ids][:, None] + rq).clamp_max(q.shape[0] - 1)
        gk = (sk[ids][:, None] + rk).clamp_max(k.shape[0] - 1)
        mask = None if bool(ink.all()) else ink[:, None, None, :]
        res = _attend(q[gq], k[gk], v[gk], mask)
        out[gq[inq]] = res[inq].to(out.dtype)
    return out


def flash_attn_varlen_qkvpacked_func(qkv, cu, max_len=None, *a, **kw):
    q, k, v = qkv.unbind(1)
    return flash_attn_varlen_func(q, k, v, cu, cu)


def flash_attn_varlen_kvpacked_func(q, kv, cu_q, cu_k, max_q=None, max_k=None, *a, **kw):
    k, v = kv.unbind(1)
    return flash_attn_varlen_func(q, k, v, cu_q, cu_k)
