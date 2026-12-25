import sys, numpy as np
from PIL import Image
S=8; g=np.loadtxt(sys.argv[1],delimiter=',').astype(int); W,H=176,112
im=Image.new('RGB',(W,H)); px=im.load()
for x,y,k0,k1,lv,br,reg,bri in g:
    c={0:(16,16,26),2:(92,88,104),3:(52,34,92),4:(150,120,70)}.get(k0 if k0==k1 else 1)
    if c is None:
        c=(190,160,118) if reg==1 else (170,164,186) if reg==2 else {0:(96,142,80),1:(172,200,96),-1:(78,150,170)}[lv]
        if k0!=k1: c=(255,170,60) if k0==1 else (90,140,255)
        elif bri==0: c=(200,120,70)
        if br>=0: c=(38,96,48)
    px[int(x),H-1-int(y)]=c
im.resize((W*S,H*S),Image.NEAREST).save(sys.argv[2])
