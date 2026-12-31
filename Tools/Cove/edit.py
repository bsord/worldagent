"""Manual inspector for a single outstanding local world request. No model or network."""
import argparse
import math
import re
from publish import Writer, current

def send(request, moves, paints):
    items={row["id"]:row for row in request["landmarks"]}
    frames=[]
    for name,dx,dy,dz in moves:
        if name not in items:
            raise ValueError("Unknown landmark")
        p=list(items[name]["pose"])
        for i,delta in enumerate((dx,dy,dz)):
            p[i]+=float(delta)
            if not math.isfinite(p[i]) or not (-32 if i==1 else -128)<=p[i]<=(80 if i==1 else 128):
                raise ValueError("Position outside bounds")
        frames.append(("pose",name,p[:3],*p[3:]))
    for name,color in paints:
        if name not in items or not re.fullmatch("[0-9a-fA-F]{6}",color):
            raise ValueError("Expected object ID and six hex digits")
        frames.append(("tint",name,bytes.fromhex(color)))
    if not frames or len({f[:2] for f in frames})!=len(frames):
        raise ValueError("Provide a unique operation per target")
    writer=Writer(request)
    for method,*args in frames:
        getattr(writer,method)(*args)
    writer.commit()
    print("Submitted",len(frames),"edits for revision",writer.revision,"- verify the result in Unity")

if __name__=="__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--move",nargs=4,action="append",default=[],metavar=("ID","X","Y","Z"))
    parser.add_argument("--tint",nargs=2,action="append",default=[],metavar=("ID","RGB"))
    options=parser.parse_args()
    send(current(),options.move,options.tint)
