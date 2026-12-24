import sys, numpy as np, views as V
d=np.load(sys.argv[1],allow_pickle=True); names=list(d['names']); par=list(d['par']); rng=np.random.default_rng(1); pal=np.array([[1,.2,.2],[.2,.9,.3],[.3,.5,1],[1,.8,.1],[.9,.3,.9],[.2,.9,.9],[1,.5,.1],[.6,.6,.6],[.6,.9,.2],[.5,.3,.9],[.9,.6,.6],[.3,.6,.4]])
C=np.array([pal[(names.index(n.replace('.r','.l'))*5+(n.endswith('.r'))*3)%12] for n in names]); f=d['f']; w=V.w; t=V.t
def go(key,J,out,cols):
    V.p=(d[key][f[t]]*w[...,None]).sum(1)
    if cols is not None: V.col=(( d['W']@cols)[f[t]]*w[...,None]).sum(1)*(.35+.65*tex.mean(1,keepdims=True))
    else: V.col=tex
    V.sheet(out,{n:(J[i],par[i] or None) for i,n in enumerate(names)})
tex=V.col.copy(); go('v',d['J'],'weights.png',C); go('q',d['K'],'bold.png',None)
