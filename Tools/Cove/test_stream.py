"""Synthetic requests and on-disk producer, one decoded frame per handshake."""
import subprocess,sys,tempfile
from pathlib import Path
import edit
from publish import Writer,SAMPLE

with tempfile.TemporaryDirectory() as root, subprocess.Popen(
        sys.argv[1:]+[str(SAMPLE)],stdin=subprocess.PIPE,stdout=subprocess.PIPE,text=True,encoding="utf-8-sig") as app:
    print(app.stdout.readline().strip())
    def start(i):
        folder=Path(root)/str(i)
        token='a'*32
        (folder/token).mkdir(parents=True)
        (folder/token/'open').touch()
        print("start",file=app.stdin,flush=True)
        return Writer(dict(requestId=token,revision=8),directory=folder)
    def check(w,expected):
        p=w.folder/f'{w.seq-1:03}.part'
        print(p,file=app.stdin,flush=True)
        result=app.stdout.readline().strip()
        assert expected in result,(result,expected)
    tri=[(0,0,0,.12,.2),(1,0,0,.25,.2),(0,1,0,.24,.3)]
    w=start(0)
    w.atlas(bytes(512*512*3));check(w,"1 0  preview")
    for i in range(4):
        # Construct the next resource only after the last has been decoded.
        verts=[(x*(i+1),y,z,u,v) for x,y,z,u,v in tri]
        w.mesh('land_'+str(i),(0,0,i),verts,'land_0' if i else '')
        check(w,'land_'+str(i)+' preview')
    w.sky(bytes(1024*512*3));check(w,"preview")
    w.commit();check(w,"commit")
    w=start(1)
    w.pose('sailboat',(2,0,-10),10,1);check(w,'sailboat preview')
    w.tint('lighthouse',(15,85,235));check(w,'lighthouse preview')
    w.replace('house',tri);check(w,'house preview')
    w.commit();check(w,'commit')
    for i,op in enumerate([
        lambda w:w.mesh('bad',(0,0,0),tri,'unknown'),
        lambda w:w.mesh('bad',(0,0,0),[tri[0]]*3),
        lambda w:w.mesh('bad',(0,0,0),[(*p[:3],1.2,0) for p in tri]),
        lambda w:w.mesh('bad',(float('nan'),0,0),tri),
        lambda w:w.sky(b'x'),lambda w:w.cancel(),lambda w:w.commit(),
        lambda w:w.tint('house',(1,2,3)),lambda w:w.frame(99)]):
        w=start(2+i)
        w.atlas(bytes(512*512*3));check(w,'preview')
        op(w);check(w,'rejected')
    for i,prop in enumerate(('seq','revision','token')):
        w=start(20+i)
        setattr(w,prop,'b'*32 if prop=='token' else 99)
        w.pose('sailboat',(0,0,0),0,1);check(w,'rejected')
    w=start(30)
    w.tint('missing',(255,0,0));check(w,'rejected')
    w=start(31)
    w.pose('house',(0,0,0),0,8);check(w,'rejected')
    w=start(32)
    edit.Writer=lambda req:w
    edit.send(dict(revision=8,landmarks=[dict(id="sailboat",pose=[1,0,1,0,1]),dict(id="lighthouse")]),
              [("sailboat","1","0","0")],[("lighthouse","1155ff")])
    w.seq=1;check(w,"sailboat preview")
    w.seq=2;check(w,"lighthouse preview")
    w.seq=3;check(w,"commit")
    app.stdin.close()
    assert app.wait()==0
    print('3 incremental transactions and 14 rejection cases passed')
