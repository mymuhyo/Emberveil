import sys, os; sys.path[:0] = ['/content/job/compat', '/content/job', '/content/job/src/trellis', '/content/job/src/direct3d']
os.environ['PYTORCH_CUDA_ALLOC_CONF'] = 'expandable_segments:True'; os.environ['HF_HUB_OFFLINE'] = '1'; os.environ['TOKENIZERS_PARALLELISM'] = 'false'
import torch
def trellis_parts():
    """Swaps the two access-restricted helpers: Meta's image reader for an identical copy, and the background remover for nothing (the pictures are already cut out)."""
    from trellis2.pipelines import rembg
    from trellis2.modules import image_feature_extractor as e
    rembg.BiRefNet = lambda *a, **k: None; real = e.DinoV3FeatureExtractor; e.DinoV3FeatureExtractor = lambda model_name, **k: real('camenduru/dinov3-vitl16-pretrain-lvd1689m', **k)
def y_up(p): return torch.stack([p[:, 0], p[:, 2], -p[:, 1]], 1)
def z_up(p): return torch.stack([p[:, 0], -p[:, 2], p[:, 1]], 1)
