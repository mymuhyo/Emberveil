import bpy, numpy as np, math, sys, os, time
S=os.path.dirname(os.path.abspath(__file__)); d=np.load(S+'/mesh.npz'); h,c,wn,brush=d['h'],d['c'],d['wn'],d['brush']; H,W=h.shape; R=4
bpy.ops.wm.read_factory_settings(use_empty=True); sc=bpy.context.scene
def mat(name,col,emit=0,attr=False,rough=.85):
    m=bpy.data.materials.new(name); m.use_nodes=True; b=m.node_tree.nodes['Principled BSDF']; b.inputs['Roughness'].default_value=rough; b.inputs['Base Color'].default_value=(*col,1)
    if attr: a=m.node_tree.nodes.new('ShaderNodeVertexColor'); a.layer_name='Col'; m.node_tree.links.new(a.outputs['Color'],b.inputs['Base Color'])
    if emit: b.inputs['Emission Color'].default_value=(*col,1); b.inputs['Emission Strength'].default_value=emit
    return m
X,Y=np.meshgrid((np.arange(W)+.5)/R-88,(np.arange(H)+.5)/R-56); v=np.stack([X,Y,h],-1).reshape(-1,3); i=np.arange(H*W).reshape(H,W); q=np.stack([i[:-1,:-1],i[:-1,1:],i[1:,1:],i[1:,:-1]],-1).reshape(-1,4); keep=h.reshape(-1)[q].max(1)>-12.5; q=q[keep]
me=bpy.data.meshes.new('land'); me.from_pydata(v.tolist(),[],q.tolist()); a=me.color_attributes.new('Col','FLOAT_COLOR','POINT'); a.data.foreach_set('color',np.concatenate([c.reshape(-1,3),np.ones((H*W,1))],1).ravel()); me.polygons.foreach_set('use_smooth',[True]*len(q)); me.materials.append(mat('land',(1,1,1),attr=True)); sc.collection.objects.link(bpy.data.objects.new('land',me))
z=lambda x,y:float(h[min(H-1,max(0,int((y+56)*R))),min(W-1,max(0,int((x+88)*R)))])
def inst(ob,x,y,zz,s=1,r=0,sz=None):
    o=bpy.data.objects.new('i',ob.data); o.location=(x,y,zz); o.scale=(s,s,sz or s); o.rotation_euler=(0,0,r); sc.collection.objects.link(o)
def proto(kind,m,**k): getattr(bpy.ops.mesh,'primitive_'+kind+'_add')(**k); o=bpy.context.object; o.data.materials.append(m); o.location=(0,0,-80); return o
leaf=[proto('ico_sphere',mat('leaf%d'%j,col),subdivisions=2,radius=1.25) for j,col in enumerate([(.07,.20,.06),(.10,.24,.07),(.05,.17,.09)])]; trunk=proto('cylinder',mat('trunk',(.14,.08,.05)),radius=.22,depth=2); blade=proto('cone',mat('blade',(.12,.34,.07)),radius1=.16,radius2=0,depth=1.7,vertices=5)
rng=np.random.default_rng(5); pts=[]
for _ in range(9000):
    x,y=rng.uniform(-60,60),rng.uniform(5,40); iy,ix=int((y+56)*R),int((x+88)*R)
    if wn[iy,ix]>.6 and all((x-a)**2+(y-b)**2>3.0 for a,b in pts): pts.append((x,y))
for x,y in pts:
    s=rng.uniform(.75,1.15); inst(trunk,x,y,z(x,y)+.9,s); l=leaf[rng.integers(3)]; inst(l,x,y,z(x,y)+2.3*s,s,rng.uniform(0,6)); inst(l,x+.6*s,y-.3,z(x,y)+1.9*s,s*.7)
ys,xs=np.where(brush>.6); sel=rng.choice(len(ys),min(len(ys),5200),replace=False)
for j in sel: x,y=xs[j]/R-88,ys[j]/R-56; inst(blade,x,y,z(x,y)+.7,rng.uniform(.8,1.25),rng.uniform(0,6))
stone=mat('stone',(.42,.38,.48)); gold=mat('gold',(.55,.34,.10),rough=.4); team=[mat('dawn',(.05,.45,.95),4),mat('dusk',(1,.13,.05),4)]
body=proto('cone',stone,radius1=1.7,radius2=1.0,depth=4.2,vertices=8); ring=proto('torus',gold,major_radius=1.2,minor_radius=.16); gems=[proto('ico_sphere',t,subdivisions=1,radius=.75) for t in team]
for l in open(S+'/layout.txt'):
    t=l.split('#')[0].split()
    if len(t)==4 and t[0]=='spot' and (t[1][:5]=='tower' or t[1] in('guardian','core')):
        for k,sx in ((0,1),(1,-1)):
            x,y=float(t[2])*sx,float(t[3]); s={'core':1.9,'guardian':1.25}.get(t[1],1); inst(body,x,y,2.1*s,s,.4); inst(ring,x,y,4.1*s,s); inst(gems[k],x,y,5.2*s,s,sz=s*1.5)
    if t and t[0]=='camp':
        for sx in (1,-1): inst(leaf_c:=globals().setdefault('beast',proto('ico_sphere',mat('beast',(.65,.38,.08)),subdivisions=2,radius=.9)),float(t[1])*sx,float(t[2]),z(float(t[1])*sx,float(t[2]))+.7)
boss=proto('ico_sphere',mat('boss',(.35,.06,.55),.6),subdivisions=2,radius=2.0); inst(boss,0,24.5,z(0,24.5)+1.5); horn=proto('cone',gold,radius1=.35,radius2=0,depth=2.2); [inst(horn,s*1.1,24.2,z(0,24.5)+3.7) for s in (1,-1)]
shr=proto('cone',mat('shr',(.1,.75,.95),3),radius1=.9,radius2=0,depth=4,vertices=6); inst(shr,0,-22,z(0,-22)+2); eye=proto('cylinder',mat('eye',(.8,.8,.95),.4),radius=.55,depth=3,vertices=6)
for x,y in ((-20,20),(20,20),(-12.3,-22),(12.3,-22)): inst(eye,x,y,z(x,y)+1.5)
man=[proto('cone',m,radius1=.55,radius2=.18,depth=1.9,vertices=10) for m in (mat('mb',(.08,.35,.8),.3),mat('mr',(.8,.12,.07),.3))]
for k,x,y in ((0,-5,1.5),(0,-3.4,-1.2),(0,-6.6,-.3),(1,4.2,.6),(1,6,-1.7),(0,-2.2,13.5),(0,1.4,12.2),(1,9.5,23.8),(0,-19,21.5),(1,-4.8,-16.8),(0,2.6,-20),(1,5.2,-23)): inst(man[k],x,y,z(x,y)+.95)
bpy.ops.mesh.primitive_plane_add(size=500,location=(0,0,-13)); cl=mat('cloud',(.62,.46,.66)); nt=cl.node_tree; no=nt.nodes.new('ShaderNodeTexNoise'); no.inputs['Scale'].default_value=9; no.inputs['Detail'].default_value=6; ra=nt.nodes.new('ShaderNodeValToRGB'); ra.color_ramp.elements[0].position=.35; ra.color_ramp.elements[0].color=(.20,.15,.42,1); ra.color_ramp.elements[1].position=.62; ra.color_ramp.elements[1].color=(.95,.68,.62,1); nt.links.new(no.outputs['Fac'],ra.inputs['Fac']); nt.links.new(ra.outputs['Color'],nt.nodes['Principled BSDF'].inputs['Base Color']); bpy.context.object.data.materials.append(cl)
su=bpy.data.lights.new('sun','SUN'); su.energy=4.2; su.angle=.03; su.color=(1,.82,.58); o=bpy.data.objects.new('sun',su); o.rotation_euler=(math.radians(48),0,math.radians(38+180)); o.rotation_euler=(math.radians(46),math.radians(-28),0); sc.collection.objects.link(o)
w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(.42,.36,.72,1); w.node_tree.nodes['Background'].inputs[1].default_value=.85
sc.render.engine='CYCLES'; sc.cycles.device='CPU'; sc.cycles.samples=12; sc.cycles.use_denoising=True; sc.cycles.max_bounces=3; sc.render.threads_mode='FIXED'; sc.render.threads=6; sc.view_settings.view_transform='AgX'; sc.view_settings.look='AgX - Medium High Contrast'; sc.view_settings.exposure=.35
cam=bpy.data.cameras.new('c'); co=bpy.data.objects.new('c',cam); sc.collection.objects.link(co); sc.camera=co; cam.sensor_fit='VERTICAL'
def shot(name,x,y,dist,pitch,fov,rx,ry):
    p=math.radians(pitch); co.location=(x,y-dist*math.cos(p),dist*math.sin(p)); co.rotation_euler=(math.radians(90-pitch),0,0); cam.angle_y=math.radians(fov); cam.clip_end=600; sc.render.resolution_x=rx; sc.render.resolution_y=ry; sc.render.filepath=S+'/'+name; t=time.time(); bpy.ops.render.render(write_still=True); print('SHOT',name,round(time.time()-t,1))
for a in sys.argv[sys.argv.index('--')+1:]:
    if a=='maw': shot('r_maw.png',0,22,30,53,38,1600,720)
    if a=='court': shot('r_court.png',-3,-20.5,30,53,38,1600,720)
    if a=='all': shot('r_all.png',0,-3,165,58,38,1600,900)
