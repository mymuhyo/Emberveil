import numpy as np
from PIL import Image, ImageFilter
g=np.loadtxt('grid.csv',delimiter=',').astype(int); W,H=176,112; R=4
A=np.zeros((H,W,6),int)
for x,y,k0,k1,lv,br,reg,bri in g: A[y,x]=(k0,k1,lv,br,reg,bri)
k0,k1,lv,br,reg,bri=[A[...,i] for i in range(6)]
def m(b,s=2.6): return np.asarray(Image.fromarray((b*255).astype('uint8')).resize((W*R,H*R),Image.BICUBIC).filter(ImageFilter.GaussianBlur(s)),float)/255
def st(a,lo=.42,hi=.58): t=np.clip((a-lo)/(hi-lo),0,1); return t*t*(3-2*t)
k=k0 # show the Day tide
land=st(m((k==1)|(k==2)|(k==4))); river=st(m((lv==-1)&(reg==0)),.35,.65); high=st(m(lv==1)); wall=st(m(k==2,2.0)); ledge=m(k==4)
north=np.repeat(np.repeat(np.arange(H)[:,None]>=56,W,1),1,1); wn=st(m((k==2)&north,2)); ws=st(m((k==2)&~north,2))
lane=st(m(reg==1),.35,.65); base=st(m(reg==2)); br_=st(m(bri==0,1.6)); bd=st(m((bri>0)&(k0==1),1.6)); brush=st(m(br>=0,1.6))
rng=np.random.default_rng(3); n=np.asarray(Image.fromarray((rng.random((H//2,W//2))*255).astype('uint8')).resize((W*R,H*R),Image.BICUBIC),float)/255; n2=np.asarray(Image.fromarray((rng.random((H*2,W*2))*255).astype('uint8')).resize((W*R,H*R),Image.BICUBIC),float)/255
h=-13+13*land; h+=land*(-1.1*river*(1-br_)*(1-bd)+1.9*high+wn*(0.9+0.7*n)+ws*2.5+0.12*base+0.10*(n2-.5)*(1-lane)*(1-base)); h=np.maximum(h,np.where((br_>.5)|(bd>.5),0.12,-99))
def mix(a,b,t): return a*(1-t[...,None])+np.array(b)*t[...,None]
c=np.ones((H*R,W*R,3))*np.array((.10,.21,.07)); yy=np.linspace(0,1,H*R)[:,None]*np.ones((1,W*R)); c=mix(c,(.17,.18,.11),st(1-yy,.48,.56)); c*= (0.75+0.5*n)[...,None]
c=mix(c,(.36,.25,.15),lane); c=mix(c,(.36,.33,.42),base); c=mix(c,(.08,.26,.33),river); c=mix(c,(.25,.36,.10),high); c=mix(c,(.10,.15,.07),wn); c=mix(c,(.30,.27,.34),ws); c=mix(c,(.33,.17,.08),br_); c=mix(c,(.16,.36,.75),bd); c=mix(c,(.05,.20,.05),brush); c=mix(c,(.16,.12,.20),1-st(land,.75,.98)); c*=(0.85+0.3*n2)[...,None]
np.savez('mesh.npz',h=h,c=c,wn=wn,brush=brush)
