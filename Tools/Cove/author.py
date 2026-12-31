"""Lantern Sound • authoring source, run inside an unsaved Blender default session."""
import bpy, math, random
import numpy as np
from mathutils import Vector
from math import pi,sin,cos,tau
from pathlib import Path

root=Path(__file__).parent
assert not bpy.data.filepath and len(bpy.data.scenes)==1 and set(bpy.data.objects.keys())=={'Camera','Cube','Light'}
sc=bpy.data.scenes.new('Lantern Sound')
bpy.context.window.scene=sc
sc['lantern_version']=1
rng=random.Random(316)
R=rng.uniform
colors='143449 1e5360 297878 4aa89c 83ccbd f5eabe 537e55 99ad56 254955 426471 668391 93a6a5 344552 52332a 97532c c57d43 dfaa65 f2d49a ffe9c6 b33328 e55332 f69746 ffc750 ffe28a 123b40 175848 237558 43915c 91b34e d77822 e9a433 ffe599 162e46 23517a 4085a6 6eb5c4 fdf4d7 874431 ebac54 cfdacc'.split()
def rgb(c):return np.array(list(bytes.fromhex(c)),dtype=np.float32)/255
def image(name,data):
    h,w=data.shape[:2]
    im=bpy.data.images.new(name,w,h,alpha=False)
    im.pixels.foreach_set(np.concatenate((np.clip(data,0,1),np.ones((h,w,1))),axis=2).astype('f').ravel())
    im.update()
    im.pack()
    return im
def atlas():
    result=np.zeros((512,512,3))
    y,x=np.mgrid[:64,:64]/64
    noise=np.random.default_rng(49)
    for i,col in enumerate(colors):
        grit=noise.random(x.shape)-.5
        v=.98+.07*grit
        if i in range(13,18):
            grain=np.sin(tau*x+np.cos(tau*y))
            v+=.11*np.sin(58*y+grain*2)+.055*np.cos(167*y+grain*5)
            v-=.2*((x<.04)|(x>.96)|(y<.04)|(y>.96))
        elif i in (8,9,10,11):
            v+=.1*np.cos(x*15+y*12+np.sin(8*y))+.18*grit
        elif i in (6,7,24,25,26,27,28): v+=.19*grit
        elif i==2: v+=.035*np.sin(30*y+np.sin(tau*x))
        result[i//8*64:i//8*64+64,i%8*64:i%8*64+64]=v[:,:,None]*rgb(col)
    return image('Harbour pigments',result)
def horizon():
    h,w=512,1024
    y,x=np.mgrid[:h,:w]
    a=(x/w-.25)*tau
    v=(y/h-.5)*pi
    def lerp(c,d,k):
        return rgb(c)+(rgb(d)-rgb(c))*np.clip(k,0,1)[:,:,None]
    sky=lerp('ffcc90','498bc1',np.sin(v*1.5)**2+.58*v)
    sun=np.sqrt((a+.36)**2+(v-.24)**2)
    sky+=np.exp(-sun*7)[:,:,None]*np.array([.40,.23,.05])
    sky[sun<.054]=rgb('fffbd0')
    for i in range(44):
        cx,cy=R(-pi,pi),R(.28,.93)
        t=((a-cx)/R(.12,.64))**2+((v-cy)/R(.008,.028))**2
        sky[t<1]=sky[t<1]*.46+rgb('fff1d6')*.54
    for j,(alt,c1,c2) in enumerate([(.29,'a5a7c0','e3c6b7'),(.20,'637e99','97a2ab'),(.105,'3c6575','558183')]):
        def tent(n,k):return 1-np.abs(2*((a/tau*n+k)%1)-1)
        crest=alt*(.34+.58*tent(12+j*3,.1+j*.4)+.14*tent(37,.3)+.07*tent(96,.15))
        shade=(a/tau*(12+j*3)+.1+j*.4+.7*(crest-v)+.06*tent(80,0))%1<.5
        mask=v<crest
        sky[mask&shade]=rgb(c2)
        sky[mask&~shade]=rgb(c1)
        if j<2:
            snow=mask&(v>.268+.055*tent(64,.4))
            sky[snow&shade]=rgb('fff1cf')
            sky[snow&~shade]=rgb('d8d8e0')
    sky[v<0]=rgb('37797f')
    return image('Sunset Divide',sky)
pigments=atlas()
back=horizon()
mat=bpy.data.materials.new('Painted cedar • Harbour atlas')
mat.use_nodes=True
nodes=mat.node_tree.nodes
bs=next(n for n in nodes if n.type=='BSDF_PRINCIPLED')
tex=nodes.new('ShaderNodeTexImage');tex.image=pigments;tex.location=(-480,140)
mat.node_tree.links.new(tex.outputs[0],bs.inputs['Base Color'])
bs.inputs['Roughness'].default_value=.78
world=bpy.data.worlds.new('Distant sunset')
sc.world=world
world.use_nodes=True
nodes=world.node_tree.nodes
bg=next(n for n in nodes if n.type=='BACKGROUND')
env=nodes.new('ShaderNodeTexEnvironment');env.image=back;env.location=(-500,0)
world.node_tree.links.new(env.outputs[0],bg.inputs[0])
bg.inputs[1].default_value=1.32
def link(o):
    sc.collection.objects.link(o)
    return o
def group(name,x=0,y=0,z=0):
    global parent
    parent=link(bpy.data.objects.new(name,None))
    parent.location=(x,y,z)
    parent.empty_display_size=.4
    parent['landmark']=name
def mesh(name,pts,faces,col):
    m=bpy.data.meshes.new(name)
    m.from_pydata(pts,[],faces);m.update()
    obj=link(bpy.data.objects.new(name,m));obj.parent=parent
    m.materials.append(mat)
    uv=m.uv_layers.new(name='Paint')
    for f in m.polygons:
        c=col if isinstance(col,int) else col[f.index%len(col)]
        for j,k in enumerate(f.loop_indices):
            u,v=[(0,0),(1,0),(1,1),(0,1)][j] if len(f.vertices)==4 else (.5+.47*cos(tau*j/len(f.vertices)),.5+.47*sin(tau*j/len(f.vertices)))
            uv.data[k].uv=((c%8+.024+.952*u)/8,(c//8+.024+.952*v)/8)
    return obj
def box(name,p,size,c,rot=(0,0,0)):
    x,y,z=[s*.5 for s in size]
    o=mesh(name,[(-x,-y,-z),(x,-y,-z),(x,y,-z),(-x,y,-z),(-x,-y,z),(x,-y,z),(x,y,z),(-x,y,z)],[(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],c)
    o.location=p;o.rotation_euler=rot
    return o
def spar(p,q,w,c,name='Timber'):
    d=Vector(q)-Vector(p)
    o=box(name,(Vector(q)+Vector(p))*.5,(w,w,d.length),c)
    o.rotation_euler=d.to_track_quat('Z','Y').to_euler()
def drum(name,p,r,h,t,c,n=9,sy=1,rough=0):
    pts=[];faces=[]
    for i in range(n):
        a=tau*i/n
        w=r*(1+rough*sin(a*3+.9))
        pts.append((w*cos(a),sy*w*sin(a),0))
    if t:
        pts.extend([(x*t,y*t,h) for x,y,z in pts[:]])
        faces=[(i,(i+1)%n,n+(i+1)%n,n+i) for i in range(n)]+[tuple(range(n,2*n))]
    else:
        pts.append((0,0,h))
        faces=[(i,(i+1)%n,n) for i in range(n)]
    faces.append(tuple(reversed(range(n))))
    o=mesh(name,pts,faces,c);o.location=p
    return o
def pine(x,y,z,h,autumn=False):
    drum('Trunk',(x,y,z),h*.036,.55*h,.76,13,6)
    for j in range(3):
        o=drum('Crown',(x,y,z+(.2+j*.17)*h),h*(.215-.038*j),.47*h,0,([29,30,21] if autumn else [24+j,25+j,24+j]),7,1,.17)
        o.rotation_euler.z=j*.59
def island(r,z,count):
    drum('Reef',(0,0,-.07),r*1.38,.081,1,3,17,.76,.14)
    drum('Granite',(0,0,-.23),r,z+.15,.8,[8,9,10,9],15,.78,.13)
    drum('Turf',(0,0,z-.1),r*.79,.1,.94,7,15,.78,.13)
    for i in range(18):
        a=i*2.399
        b=R(.09,.27)*r
        drum('Scree',(.95*r*cos(a),.72*r*sin(a),-.24),b,R(.34,z+.53),R(.22,.73),[8,9,10],6,1,.17)
    for i in range(count):
        a=R(.12,pi-.12)
        pine(.56*r*cos(a),.42*r*sin(a),z-.08,R(1.7,4.9),R(0,1)<.18)

group('sound',0,0,-.46)
drum('Deep water',(0,0,-.3),95,.3,1,2,64)
for i in range(320):
    x,y=R(-34,34),R(-34,34)
    if abs(x)<5 and abs(y)<5: continue
    w=R(.1,1.6)
    mesh('Sun fleck',[(x-w,y,.016),(x,y-R(.02,.1),.016),(x+w,y,.016),(x,y+.06,.016)],[(0,1,2,3)],5 if abs(x+y*.38)<2 and y>0 else rng.choice([3,3,4]))
group('landing')
for i in range(25):
    box('Cedar board',(0,.10+i*.2,.073),(10,.198,.114),rng.choice([14,15,15,15,16]))
for side in (-1,1):
    for i in range(3):
        x=side*(1.68+i*1.6)
        drum('Bollard',(x,5.24,-.65),.11,1.46,1,13)
        drum('Brass collar',(x,5.24,.71),.12,.067,1,22)
        if i:
            for j in range(6):
                def pt(n):return (x-side*1.6*n/6,5.24,.66-.17*sin(pi*n/6))
                spar(pt(j),pt(j+1),.039,16,'Braided rope')
        if i==1:
            drum('Lantern foot',(x,5.24,.81),.18,.08,.95,12,6)
            drum('Amber glass',(x,5.24,.89),.14,.3,1,23,6)
            drum('Lantern roof',(x,5.24,1.19),.215,.16,.08,12,6)
group('beacon',9.6,18,-.46)
island(5.8,1.45,12)
for j in range(4):
    r=1.22-j*.11
    drum('Chalk' if j%2==0 else 'Vermilion',(0,0,1.45+j*1.28),r,1.28,(r-.11)/r,[36,19][j%2],14)
for z in (3.35,5.56):
    box('Arrow window',(0,-(1.22-(z-1.45)*.086),z),(.28,.17,.48),32)
drum('Gallery',(0,0,6.57),1.26,.2,1,12,14)
drum('Light',(0,0,6.77),.76,1.12,1,23,12)
for i in range(12):
    a=i*tau/12
    x,y=cos(a),sin(a)
    spar((.76*x,.76*y,6.77),(.76*x,.76*y,7.89),.062,12)
    spar((1.14*x,1.14*y,6.77),(1.14*x,1.14*y,7.22),.046,12)
    spar((1.14*x,1.14*y,7.22),(1.14*cos(a+tau/12),1.14*sin(a+tau/12),7.22),.05,12)
drum('Copper dome',(0,0,7.89),1.12,.83,.09,19,12)
drum('Finial',(0,0,8.72),.06,.64,.62,12)
group('boathouse',-8.6,14.5,-.46)
island(5.45,1,14)
box('Lodge',(0,-.55,2.08),(4.3,2.8,2.16),14)
for i in (-1,1):
    box('Blue slate',(i*1.2,-.55,3.75),(3,3.65,.21),32,(0,i*.55,0))
    spar((0,-2.41,4.58),(2.51*i,-2.41,3.05),.15,17)
    for x in (.72,1.38):
        box('Hearth glow',(x*i,-1.97,2.17),(.54,.08,.9),23)
        box('Sash',(x*i,-2.026,2.17),(.035,.04,.9),13)
        box('Sash',(x*i,-2.026,2.17),(.54,.04,.04),13)
mesh('Gables',[(-2.15,-1.95,3.15),(2.15,-1.95,3.15),(0,-1.95,4.5),(-2.15,.85,3.15),(2.15,.85,3.15),(0,.85,4.5)],[(0,1,2),(5,4,3)],15)
box('Door',(0,-2,1.78),(.61,.12,1.56),12)
box('Chimney',(1,.1,4.17),(.53,.59,1.8),9)
for i in range(9):
    box('Steps',(0,-2.2-i*.28,.89-.09*i),(1.86,.3,.2),16)
group('kestrel',-1.45,10.5,-.46)
drum('Hull',(0,0,-.1),.96,.43,1.46,19,10,.32)
drum('Gunwale',(0,0,.33),1.43,.07,1,17,10,.32)
spar((0,0,.38),(0,0,3.67),.064,13)
for s,c in ((-1,36),(1,22)):
    p=[(.05*s,0,.68),(1.14*s,0,.76),(.05*s,0,3.48 if s<0 else 2.96),(.39*s,-.25,1.48)]
    mesh('Canvas',p,[(0,1,3),(1,2,3),(2,0,3),(3,1,0),(3,2,1),(3,0,2)],c)
mesh('Pennant',[(0,0,3.58),(-.62,0,3.71),(0,0,3.86)],[(0,1,2),(2,1,0)],20)
for i,(x,y,r) in enumerate([(-10,1,3.3),(10,3,3.7),(8,-11,5),(-8,-13,5.4)]):
    group('grove_'+str(i),x,y,-.46)
    island(r,1.13,12)
for i in range(11):
    a=tau*i/11
    group('headland_'+str(i),35*cos(a),35*sin(a),-.46)
    island(R(6,10),R(.83,2.8),12)
group('gulls',0,19,4)
for i in range(8):
    x,y,z=R(-5,4),R(0,3),R(-.95,2.2)
    for s in (-1,1):
        spar((x,y,z),(x+.25*s,y,z+.13),.034,12)
        spar((x+.25*s,y,z+.13),(x+.43*s,y,z+.08),.03,12)

camera=link(bpy.data.objects.new('Landing view',bpy.data.cameras.new('Wide')))
camera.location=(0,-1,1.72)
camera.rotation_euler=(pi/2-.033,0,0)
camera.data.lens=18
camera.data.clip_end=200
sc.camera=camera
sun=link(bpy.data.objects.new('Last light',bpy.data.lights.new('Gold','SUN')))
sun.data.energy=3.4
sun.data.color=(1,.84,.68)
sun.rotation_euler=(.62,-.52,-.5)
sc.render.resolution_x=1280;sc.render.resolution_y=720;sc.render.resolution_percentage=100
try: sc.render.engine='CYCLES'
except TypeError as error: print(error); raise
sc.cycles.samples=12
sc.cycles.use_denoising=True
sc.render.image_settings.file_format='PNG'
sc.render.filepath=str(root/'Landing.png')
for a in bpy.context.screen.areas:
    if a.type=='VIEW_3D':
        space=a.spaces.active
        space.region_3d.view_perspective='CAMERA'
        space.shading.color_type='TEXTURE'
        space.shading.light='FLAT'
bpy.context.view_layer.update()
print(sc.name,len(sc.objects))

