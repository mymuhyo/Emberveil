# Labelled blueprint of the proposed map, drawn from the same grid the bots walked on.
import numpy as np, pathlib, sys
from PIL import Image, ImageDraw, ImageFont, ImageFilter
K=12; W,H=176,112; g=np.loadtxt('grid.csv',delimiter=',').astype(int)
A=np.zeros((H,W,6),int)
for x,y,k0,k1,lv,br,reg,bri in g: A[H-1-y,x]=(k0,k1,lv,br,reg,bri)
def mask(m,r=5):
    im=Image.fromarray((m*255).astype('uint8')).resize((W*K,H*K),Image.BICUBIC).filter(ImageFilter.GaussianBlur(r)); return im.point(lambda v:255 if v>127 else 0).filter(ImageFilter.GaussianBlur(1))
k0,k1,lv,br,reg,bri=[A[...,i] for i in range(6)]
land=(k0>0)|(k1>0)
im=Image.new('RGB',(W*K,H*K),(24,22,40))
def paint(m,c,r=5): im.paste(Image.new('RGB',im.size,c),(0,0),mask(m,r))
paint(land,(92,136,84)); half=np.zeros_like(land); half[H//2:]=True
paint(land&half,(124,128,104)); paint(reg==1,(196,168,128)); paint(reg==2,(172,166,190))
paint((lv==1),(178,204,104)); paint((lv==-1)&(reg==0),(84,152,176)); paint((k0==3)&(k1==3)|((k0==3)|(k1==3)),(44,30,84)); paint(((k0==2)|(k0==4)|(k1==2)),(70,64,82),3); paint((k0==4),(140,112,66),3)
paint((bri==0),(186,112,66),3); paint((bri==1),(255,176,64),3); paint((bri==2),(96,148,255),3); paint((br>=0),(34,92,46),3)
d=ImageDraw.Draw(im); F=str(pathlib.Path(__file__).resolve().parents[3]/'Assets/_Game/Art/Fonts/NotoSans-Bold.ttf'); f=lambda s:ImageFont.truetype(F,s)
P=lambda x,y:((x+88)*K,(56-y)*K)
def text(x,y,s,size=20,c=(255,255,255)): d.text(P(x,y),s,font=f(size),fill=c,anchor='mm',align='center',stroke_width=3,stroke_fill=(20,18,34))
def dot(x,y,r,c,ring=(20,18,34)):
    a,b=P(x,y); d.ellipse([a-r,b-r,a+r,b+r],fill=c,outline=ring,width=3)
T=(60,184,232),(240,85,63)
for l in open('layout.txt'):
    t=l.split('#')[0].split()
    if not t: continue
    if t[0]=='spot':
        x,y=float(t[2]),float(t[3])
        for s in ((1,0),(-1,1)):
            if t[1].startswith('tower') or t[1]=='guardian': dot(x*s[0],y,15,T[s[1]])
            if t[1]=='core': dot(x*s[0],y,30,T[s[1]],(255,255,255))
    if t[0]=='camp':
        for s in (1,-1): dot(float(t[1])*s,float(t[2]),11,(255,214,92))
extra=[('watch',-20,20),('watch',-12.3,-22),('spring',-20.8,-20),('spring',-46.5,11.8)]
for k,x,y in extra:
    for s in (1,-1): dot(x*s,y,13,(236,236,255) if k=='watch' else (126,232,150))
dot(0,24.5,26,(196,84,232),(255,255,255)); dot(0,-22,22,(92,220,232),(255,255,255))
for y in (12.5,-9.2): dot(0,y,11,(255,120,200))
text(-68.5,-5.4,'DAWN CORE',20); text(68.5,-5.4,'DUSK CORE',20)
text(0,47.6,'NORTH LANE',22); text(0,-46.4,'SOUTH LANE',22); text(0,0,'MIDDLE LANE',22)
text(0,20.6,'THE MAW',22); text(0,-25.4,'SUNKEN COURT',18)
for s in (1,-1):
    text(-20*s,17.4,'Overlook',17); text(-36*s,21.6,'Elder Grove',15); text(-20.8*s,-22.6,'Vault',17); text(-12.4*s,-26,'Long\nHall',15); text(-41.2*s,8,'Back Gate',14); text(-21.8*s,8.2,'Mid Door',14); text(-20*s,33.6,'North Door',14); text(-38*s,26.4,'Tower Path',14); text(-42*s,-8.2,'Broken Gate',14); text(-26.6*s,-8,'Colonnade',14); text(-24.6*s,-33.4,'South Door',14)
L=[((255,176,64),'opens in the Day tide'),((96,148,255),'opens in the Night tide'),((44,30,84),'chasm: see across, cannot walk'),((70,64,82),'wall or trees: blocks walking and sight'),((178,204,104),'high ground: sees down, unseen from below'),((84,152,176),'low ground: river'),((34,92,46),'tall grass: hides you'),((255,214,92),'forest camp'),((236,236,255),'watch stone'),((126,232,150),'healing spring'),((255,120,200),'tide rune')]
for i,(c,s) in enumerate(L):
    col,row=i%4,i//4; x=40+col*520; y=H*K-104+row*34; d.rectangle([x,y,x+24,y+20],fill=c,outline=(255,255,255)); d.text((x+34,y+10),s,font=f(18),fill=(236,232,246),anchor='lm')
im.save('blueprint.png'); print(im.size)
