import numpy as np, sys
from PIL import Image
z=np.load(sys.argv[1]); v,f=z['v'],z['f']
k=np.unique(np.round(v*20000).astype(np.int64),axis=0,return_inverse=True)[1].ravel(); g=k[f]
g=g[(g[:,0]!=g[:,1])&(g[:,1]!=g[:,2])&(g[:,0]!=g[:,2])]
e=np.concatenate([g[:,[0,1]],g[:,[1,2]],g[:,[2,0]]]); key=np.sort(e,1); u,c=np.unique(key,axis=0,return_counts=True)
print('edges',len(u),'open',int((c==1).sum()),'shared by 3+',int((c>2).sum()))
p=np.zeros((k.max()+1,3)); p[k]=v; o=u[c==1]
if len(o): m=p[o].mean(1); h=(m[:,1]-v[:,1].min())/np.ptp(v[:,1]); print('open edges by height (0 feet, 1 head)',np.histogram(h,10,(0,1))[0])
b=sys.argv[1][:-4]; a=np.asarray(Image.open(b+'_color.png').convert('RGB'))/255.; m=np.asarray(Image.open(b+'_mask.png'))/255.
L=a@[.2126,.7152,.0722]; on=L>0.02; print('brightness median',np.median(L[on]).round(3),'p10/p90',np.percentile(L[on],[10,90]).round(3),'metal',m[...,0][on].mean().round(2),'smooth',m[...,3][on].mean().round(2),'shade',m[...,1][on].mean().round(2))
