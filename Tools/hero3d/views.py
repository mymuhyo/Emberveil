# HERO names the model without its ending, for example results/b
import os, sys, numpy as np
from PIL import Image, ImageDraw
z=np.load(os.environ['HERO']+'.npz'); v,f,uv=z['v'].astype(float),z['f'],z['uv']; v=v*[-1,1,1]; v-= [ (v[:,0].min()+v[:,0].max())/2, v[:,1].min(), (v[:,2].min()+v[:,2].max())/2]; v*=2.55/np.ptp(v[:,1])
tex=np.asarray(Image.open(os.environ['HERO']+'_color.png').convert('RGB'))/255.
rng=np.random.default_rng(0); a,b,c=v[f[:,0]],v[f[:,1]],v[f[:,2]]; ar=np.linalg.norm(np.cross(b-a,c-a),axis=1); n=2500000
t=rng.choice(len(f),n,p=ar/ar.sum()); r=rng.random((n,2)); m=r.sum(1)>1; r[m]=1-r[m]; w=np.c_[1-r.sum(1),r]
p=(v[f[t]]*w[...,None]).sum(1); q=(uv[f[t]]*w[...,None]).sum(1); h,W=tex.shape[:2]; col=tex[np.clip(((1-q[:,1])*h).astype(int),0,h-1),np.clip((q[:,0]*W).astype(int),0,W-1)]**.6
K=330; H=int(2.75*K)
def draw(ax,depth,joints=None):
    w2=int(1.8*K); im=np.full((H,w2,3),.12); zb=np.full((H,w2),-9.)
    x=((p@ax+.9)*K).astype(int); y=H-1-((p[:,1]+.1)*K).astype(int); d=p@depth; ok=(x>=0)&(x<w2)&(y>=0)&(y<H); o=np.argsort(d[ok]); im[y[ok][o],x[ok][o]]=col[ok][o]
    I=Image.fromarray((im*255).astype(np.uint8)); D=ImageDraw.Draw(I)
    for k in range(0,27):
        yy=H-1-int((k*.1+.1)*K); D.line([(0,yy),(w2,yy)],fill=(255,255,255) if k%5==0 else (90,90,120)); D.text((2,yy-10),f'{k/10:.1f}',fill=(255,255,0))
    for k in range(-8,9): xx=int((k*.1+.9)*K); D.line([(xx,0),(xx,H)],fill=(255,255,255) if k==0 else (90,90,120)); D.text((xx+1,2),f'{k/10:.1f}',fill=(0,255,255))
    if joints:
        for (nm,(j,par)) in joints.items():
            j=np.array(j); X=lambda q:(int((q@ax+.9)*K),H-1-int((q[1]+.1)*K)); s=X(j)
            if par: D.line([s,X(np.array(joints[par][0]))],fill=(0,255,0),width=3)
            D.ellipse([s[0]-5,s[1]-5,s[0]+5,s[1]+5],fill=(255,0,0))
    return I
def sheet(out,joints=None):
    a=draw(np.array([-1.,0,0]),np.array([0,0,1.]),joints); b=draw(np.array([0,0,1.]),np.array([1.,0,0]),joints); o=Image.new('RGB',(a.width*2+6,a.height)); o.paste(a,(0,0)); o.paste(b,(a.width+6,0)); o.save(out)
if __name__=='__main__': sheet('grid.png')
