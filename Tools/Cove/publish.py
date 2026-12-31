"""Local producer for Unity. No sockets, remote calls or code in the data format."""
from pathlib import Path
import json, os, re, struct
ROOT = Path(__file__).resolve().parents[2]
EXCHANGE = ROOT/'WorldExchange'/'landscape'
SAMPLE = Path(__file__).with_name('Lantern.lws')
def ident(name):
    if not re.fullmatch('[a-z0-9_]{1,32}',name):
        raise ValueError('Expected stable landmark ID')
    return name.encode().ljust(32,b'\0')

class Writer:
    """Call each method as the corresponding resource becomes available."""
    def __init__(self, request=None, *, bundle=None, directory=EXCHANGE):
        self.seq=0
        self.bundle=bundle
        self.request=request or {}
        self.token=self.request.get('requestId','0'*32)
        self.revision=self.request.get('revision',0)
        if not re.fullmatch('[a-f0-9]{32}',self.token) or (not request and not bundle):
            raise ValueError('Expected a local request or a bundled output')
        self.folder=directory/self.token

    def frame(self,kind,payload=b''):
        body=struct.pack('<4s32siiB',b'LWS1',self.token.encode(),self.revision,self.seq,kind)+payload
        if self.bundle:
            self.bundle.write(body)
        else:
            if not (self.folder/'open').is_file():
                raise RuntimeError('Unity closed the request')
            path=self.folder/f'{self.seq:03}.part'
            tmp=path.with_suffix('.writing')
            with tmp.open('xb') as f:
                f.write(body)
            if path.exists():
                raise ValueError('Duplicate frame')
            tmp.rename(path)
        self.seq+=1

    def atlas(self, rgb): self.frame(0,rgb)
    def sky(self, rgb): self.frame(2,rgb)
    def commit(self): self.frame(3)
    def cancel(self): self.frame(4)
    def mesh(self,name,origin,vertices,parent=''):
        # Local Unity metres and atlas UV pairs. Consecutive triples are triangles.
        header=ident(name)+(ident(parent) if parent else bytes(32))+struct.pack('<3fi',*origin,len(vertices))
        self.frame(1,header+b''.join(struct.pack('<5f',*v) for v in vertices))

    def tint(self,name,rgb):
        self.frame(6,ident(name)+struct.pack('<3B',*rgb))

    def replace(self,name,vertices):
        self.frame(7,ident(name)+struct.pack('<i',len(vertices))+b''.join(struct.pack('<5f',*v) for v in vertices))

    def pose(self,name,position,yaw,scale):
        self.frame(5,ident(name)+struct.pack('<5f',*position,yaw,scale))

def current():
    return json.loads((EXCHANGE/'request.json').read_text(encoding='utf-8-sig'))

def rgb(image,w,h):
    import numpy as np
    assert tuple(image.size)==(w,h)
    data=np.empty(w*h*4,dtype='f')
    image.pixels.foreach_get(data)
    return np.rint(np.clip(data.reshape(-1,4)[:,:3],0,1)*255).astype('uint8').tobytes()

def emit_mesh(writer,name,origin,objects,parent='',offset=(0,0,0)):
    from mathutils import Vector
    def unity(p):return (-p.x,p.z,-p.y)
    rows=[]
    for obj in objects:
        if obj.hide_render: continue
        mesh=obj.data
        mesh.calc_loop_triangles()
        uv=mesh.uv_layers['Paint'].data
        for tri in mesh.loop_triangles:
            for i in reversed(tri.loops):
                p=obj.matrix_world@mesh.vertices[mesh.loops[i].vertex_index].co-origin
                rows.append((*unity(p),*uv[i].uv))
    writer.mesh(name,unity(origin-Vector(offset)),rows,parent)

def publish(writer):
    import bpy
    sc=bpy.context.scene
    assert sc.get('lantern_version')==1
    bpy.context.view_layer.update()
    writer.atlas(rgb(bpy.data.images['Harbour pigments'],512,512))
    groups={g['landmark']:g for g in sc.objects if 'landmark' in g}
    trees=[]
    for name in ['landing','beacon','sound',*[k for k in groups if k not in ('landing','beacon','sound')]]:
        group=groups[name]
        parts=[]
        # Stable object names preserve tree identities when the outliner is reordered.
        for obj in group.children:
            if obj.type!='MESH':continue
            if obj.name.startswith('Trunk'):
                crowns=[o for o in group.children if o.name.startswith('Crown') and
                        (o.location.xy-obj.location.xy).length<.0001]
                if len(crowns)!=3:raise ValueError('Keep each trunk and its crowns together')
                trees.append((name,obj,[obj]+crowns))
            elif not obj.name.startswith('Crown'):
                parts.append(obj)
        origin=group.matrix_world.translation
        if name in ('beacon','boathouse'):
            ground=[o for o in parts if o.name.split('.')[0] in ('Reef','Granite','Turf','Scree')]
            emit_mesh(writer,name,origin,ground)
            from mathutils import Vector
            pivot=origin+Vector((0,0,1.45 if name=='beacon' else 1))
            emit_mesh(writer,'lighthouse' if name=='beacon' else 'house',pivot,
                      [o for o in parts if o not in ground],name,origin)
        else:
            emit_mesh(writer,'sailboat' if name=='kestrel' else name,origin,parts)
        if name=='sound':
            writer.sky(rgb(bpy.data.images['Sunset Divide'],1024,512))
    for parent,trunk,objects in trees:
        emit_mesh(writer,trunk.name.lower().replace('.','_'),trunk.matrix_world.translation,
                  objects,parent,groups[parent].matrix_world.translation)
    writer.commit()
    print('Frames',writer.seq,'trees',len(trees))

def bundle():
    tmp=SAMPLE.with_suffix('.tmp')
    with tmp.open('wb') as f: publish(Writer(bundle=f))
    os.replace(tmp,SAMPLE)

if __name__=='__main__':
    bundle()

