import sys, numpy as np
from PIL import Image, ImageDraw
src,out=sys.argv[1:3]; S=10
g=np.loadtxt(src,delimiter=','); W=int(g[:,0].max())+1; H=int(g[:,1].max())+1
walk=np.zeros((H,W)); heat=np.zeros((H,W)); kill=np.zeros((H,W))
for x,y,w,h,k in g: walk[H-1-int(y),int(x)]=w; heat[H-1-int(y),int(x)]=h; kill[H-1-int(y),int(x)]=k
stops=[(0,(38,44,66)),(0.12,(44,72,120)),(0.35,(60,140,150)),(0.6,(235,190,80)),(1,(250,80,50))]
def col(t):
    for (a,ca),(b,cb) in zip(stops,stops[1:]):
        if t<=b: u=(t-a)/(b-a); return tuple(int(p+(q-p)*u) for p,q in zip(ca,cb))
    return stops[-1][1]
im=Image.new('RGB',(W,H),(14,14,22)); px=im.load()
for y in range(H):
    for x in range(W):
        if walk[y,x]: px[x,y]=col(min(1,(heat[y,x]/4)**0.6))
im=im.resize((W*S,H*S),Image.NEAREST); d=ImageDraw.Draw(im)
for y in range(H):
    for x in range(W):
        if kill[y,x]>=3: r=min(8,1+kill[y,x]**0.5*0.6); d.ellipse([x*S+5-r,y*S+5-r,x*S+5+r,y*S+5+r],fill=(255,255,255))
im.save(out)
