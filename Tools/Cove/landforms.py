"""Offline, deterministic LWS1 remeshing tools. Coordinates in Unity metres."""
from pathlib import Path
import random, struct, math, io, json
from math import sin,cos,tau,hypot
from publish import Writer,SAMPLE,ROOT

def unpack(path):
    with path.open('rb') as f:
        while True:
            head=f.read(45)
            assert head[:4]==b'LWS1'
            kind=head[-1]
            if kind==3:break
            if kind==1:
                key,parent,x,y,z,count=struct.unpack('<32s32s3fi',f.read(80))
                rows=list(struct.iter_unpack('<5f',f.read(count*20)))
                yield key.rstrip(b'\0').decode(),parent.rstrip(b'\0').decode(),(x,y,z),rows
            else:
                yield kind,None,None,f.read({0:512,2:1024}[kind]*512*3)

def patch(rx,rz,h,seed,sectors,rings,flat):
    # One continuous eroded bank, gentle shelf around the anchor.
    rng=random.Random(seed)
    phase=rng.random()*tau
    def land(t,a):
        rim=1+.09*sin(5*a+phase)+.054*sin(9*a)+.046*sin(3*a)
        radius=t*(1+(rim-1)*t)
        x=rx*cos(a)*radius
        z=rz*sin(a)*radius
        q=max(0,min(1,(radius-flat)/(1-flat)))
        y=h-(h+.46)*q*q*(3-2*q)
        y+=min(1,q*6+.07)*(.18*sin(2*x+z)+.1*sin(x-4*z)+.24*cos(2*z+phase)+rng.uniform(-.093,.093))
        return (x,y,z,(x/rx+1.4)/2.8,(z/rz+1.4)/2.8)
    out=[]
    prev=[land(0,0)]*sectors
    for i in range(1,rings+1):
        strip=[land(1.16*i/rings,tau*(k+.33*(i%2))/sectors) for k in range(sectors)]
        for k in range(sectors):
            # XZ counter-clockwise has -Y normal.
            out.extend([prev[k-1],strip[k],strip[k-1]])
            if i>1:out.extend([prev[k-1],prev[k],strip[k]])
        prev=strip
    # Offset fractured rock clusters buried in the bank, no vertical retaining wall.
    for i in range(sectors//2):
        a=rng.random()*tau
        x,y,z,*_=land(rng.uniform(.62,.88),a)
        w=rng.uniform(.22,.93)
        last=None
        for b,r in [(-1.2,.92),(.04,1),(.47,.63),(.58,.27)]:
            ring=[]
            for k in range(5):
                d=a+k*tau/5
                ring.append((x+w*r*cos(d),y+w*(b+.16*sin(d*2)),z+.74*w*r*sin(d),.2,.2))
            if last:
                for k in range(5):out.extend([last[k-1],ring[k-1],ring[k],last[k-1],ring[k],last[k]])
            last=ring
        for k in range(1,4):out.extend([last[0],last[k+1],last[k]])
    return out

def spray(height,seed,cards=3):
    # Fixed intersecting planes have parallax in stereo and never rotate with the head.
    rng=random.Random(seed)
    out=[]
    for i in range(cards):
        angle=rng.random()*.27+seed+i*math.pi/cards
        dx,dz=height*.25*cos(angle),height*.25*sin(angle)
        u=(i+seed)%2*.5
        a=(-dx,-.35,-dz,u,0)
        b=(dx,-.35,dz,u+.5,0)
        c=(dx,height-.35,dz,u+.5,1)
        d=(-dx,height-.35,-dz,u,1)
        out.extend([a,b,c,a,c,d])
    return out

def remesh(source,output,profiles):
    buf=io.BytesIO()
    w=Writer(bundle=buf)
    total=0
    groups={'banks':[],'cards':[]}
    for seed,(name,parent,pos,v) in enumerate(unpack(source)):
        if name==0:w.atlas(v);continue
        if name==2:w.sky(v);continue
        if name in profiles:
            near=hypot(pos[0],pos[2])<24
            radius,ht,flat=profiles[name]
            v=patch(radius,radius*.81,ht,seed,48 if near else 26,14 if near else 8,flat)
            groups['banks'].append(name)
        elif parent in profiles and name.startswith('trunk'):
            h=max(p[1] for p in v)
            v=spray(h*(1.36+sin(seed)*.27),seed)
            groups['cards'].append(name)
        elif name=='sound':
            # Retain the actual lake. Old painted flecks become redundant.
            v=[p for p in v if p[1]<.01]
        assert len(v)%3==0 and len(v)<=24000
        total+=len(v)
        w.mesh(name,pos,v,parent)
    assert total<=150000
    w.commit()
    print('vertices',total,'triangles',total//3,'trees',len(groups['cards']))
    output.write_bytes(buf.getvalue())
    output.with_name('bindings.bytes').write_text(json.dumps(groups),encoding='ascii')

if __name__=='__main__':
    profiles={'boathouse':(6.6,1,.49),'beacon':(6.9,1.45,.35)}
    for name,parent,pos,v in unpack(SAMPLE):
        if isinstance(name,str) and name.startswith(('grove_','headland_')):
            profiles[name]=(max(abs(p[0]) for p in v)*.84,max(p[1] for p in v if int(p[3]*8)+8*int(p[4]*8)==7),.41)
    remesh(SAMPLE,ROOT/'Builds/Gallery/setting.bytes',profiles)

