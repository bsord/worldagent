"""Synthetic HTTP/SSE only. The C# probe contains no networking implementation."""
import base64
import json
import subprocess
import sys
from mock_sse import MockSSE,fragments,stream_events
from replay_batches import replay_input

def sse(events):
    return b"".join(MockSSE(events).lines)

cases = []
def add(body, status, text="", code=200):
    cases.append(f"{code}|{base64.b64encode(body).decode()}|{status}|{text}\n")

raw="".join(fragments()).replace('{"seq":0','{"seq":0,"solid":false',1)
good = list(stream_events(raw[i:i+41] for i in range(0,len(raw),41)))
add(sse(good),"ok","response.completed")
import copy
astra=copy.deepcopy(good)
astra[-1]["response"]["output"].insert(0,dict(type="reasoning",id="rs_test",summary=["hidden"]))
astra[-1]["response"]["output"][1]["phase"]="final_answer"
astra[1:1]=[dict(type="response.output_item.added",item=dict(type="reasoning")),
            dict(type="response.reasoning_summary_text.delta",delta="hidden"),
            dict(type="response.reasoning_summary_text.done",text="hidden")]
add(sse(astra),"ok","response.completed")
extra=copy.deepcopy(astra)
extra[-1]["response"]["output"].append(dict(type="function_call"))
add(sse(extra),"Unexpected response item")
add(sse(stream_events(fragments())),"schema/order")
error = dict(type="error",code="unsupported_value",param="reasoning.effort",
             message="Unsupported setting synthetic-only sk-hidden",Authorization="Bearer hidden")
add(sse([error]),"Request rejected","Unsupported setting")
add(sse(good[:-1]+[dict(type="error",error=error)]),"Request rejected","reasoning.effort")
add(sse([dict(type="error",code=None,message="Actual message Authorization: Bearer hidden")]),
    "Provider stream error","Actual message")
add(json.dumps(dict(error=error)).encode(),"Provider HTTP 400","unsupported_value",400)
add(b'{"error":{"message":"synthetic\\u002donly","headers":{"Authorization":"hidden"}}}',"HTTP 401","redacted",401)
add(b"hidden","HTTP 502","withheld",502)
for code, label in [("insufficient_quota","quota"),("rate_limit_exceeded","rate limit"),
                    ("model_not_found","model access"),("invalid_api_key","rejected API key")]:
    add(sse(good[:-1]+[dict(type="response.failed",response=dict(error=dict(code=code)))]),label,code)
add(sse(good[:-1]),"disconnected")
add(sse(good[:-1]+[dict(type="response.incomplete",response=dict(incomplete_details=dict(reason="max_output_tokens")))]),"token limit")
add(sse([dict(type="response.refusal.done")]),"refusal")
add(sse([dict(type="other")]),"Unsupported")
for suffix,label in [('{"seq":1,"seq":1}',"Malformed JSON"),('{"seq":1,"f":[[0,6,7]],"v":[],"last":true}',"Duplicate face"),
                     ('{"seq":1,"f":[[0,6,100]],"v":[],"last":true}',"range")]:
    add(sse(stream_events([raw.splitlines()[0]+"\n"+suffix+"\n"])),label)
def geometry(rows, status, expected, solid=False, surface=..., late=False):
    lines = [json.dumps(dict(seq=i,v=v,f=f,last=i==len(rows)-1),separators=(",",":"))+"\n"
             for i,(v,f) in enumerate(rows)]
    lines[0]=lines[0].replace('{"seq":','{"solid":'+json.dumps(solid)+',"seq":')
    if surface is not ...:
        i = int(late)
        lines[i] = lines[i].replace('{','{"surface":'+json.dumps(surface)+',',1)
    add(sse(stream_events(lines)),status,expected)

p = [[0,0,0],[100,0,0],[0,100,0],[100,100,0],[200,100,0],[200,0,0]]
first = (p[:3],[[0,1,2]])
panel=[first,(p[3:4],[[2,1,3]])]
geometry(panel,"ok","part 4v 2t",False)
geometry(panel,"ok","surface=wood",True,"wood")
geometry(panel,"ok","surface=brick",False,"brick")
for malformed in (None, 1, ["stone"], {"path":0}, "sand.png", "../rock", "https://example.invalid"):
    geometry(panel,"Unknown surface","[Mesh rejection]",False,malformed)
geometry(panel,"Batch schema/order","[Mesh rejection]",False,"wood",True)
geometry(panel,"ok","part 8v 12t",True)
geometry(panel,"requires solid","[Mesh rejection]","yes")
geometry([first,([[0,0,100]],[[1,0,3],[2,1,3],[0,2,3]])],"ok","part 4v 4t",True)
geometry([first,([[0,0,0]],[[1,0,3],[2,1,3],[0,2,3]])],"Degenerate","[Mesh batch]",True)
geometry([first,(p[3:],[[3,4,5]])],"disconnected components","[Mesh batch]",True)
geometry([first,([[20,20,0]],[[2,1,3]])],"folded","[Mesh batch]",True)
geometry([first,(p[3:4],[[1,0,3],[2,1,3],[0,2,3]])],"zero enclosed volume","[Mesh batch]",True)
# Five strips forming one flat rectangular grid, with collinear boundary samples.
def grid_rows(width,height):
    def row(y):
        return [[x*20,y*20,0] for x in range(width)]
    for y in range(height-1):
        faces=[]
        for a in range(y*width,(y+1)*width-1):
            faces.extend([[a,a+1,a+width],[a+1,a+width+1,a+width]])
        yield ((row(0) if y==0 else [])+row(y+1),faces)
geometry(list(grid_rows(4,6)),"ok","part 48v 92t",True)
geometry(list(grid_rows(10,10)),"closure over budget","[Mesh batch]",True)
geometry([first,([[0,0,100]],[[1,0,3],[2,1,3]])],"ok","part 4v 3t",False)
geometry([first,([[0,0,100]],[[1,0,3],[2,1,3]])],"grazing","[Mesh batch]",True)
# Test an anchored flip, a late anchor in the same batch and a non-final rejection.
geometry([first, (p[3:4],[[1,2,3]])],"ok",
         '[Mesh batch]~"f":[[1,2,3]]~[Mesh winding]~flipped 1~edge 1-2~t1=[1,3,2]')
geometry([first,(p[3:5],[[1,3,4],[1,2,3]])],"ok","flipped 2")
geometry([(p[:4],[[0,1,2],[1,2,3]]),(p[4:5],[[1,4,3]])],"ok","seq 0 flipped 1")
geometry([(p[:4],[[0,1,2],[2,1,3]]),([[0,0,100]],[[1,2,4]]),([],[[1,3,4]])],
         "Non-manifold edge",'[Mesh batch]~"f":[[1,2,4]]~[Mesh rejection]~third use~t0=[0,1,2]~t1=[2,1,3]')
geometry([(p[:5],[[0,1,2],[3,1,4]]),([],[[0,1,3]])],"Contradictory winding","[Mesh rejection]~edge")
geometry([(p,[[0,2,1],[1,2,3],[2,4,3],[3,4,5],[4,1,5],[5,1,0]]),([],[[0,1,2]])],
         "Contradictory winding","[Mesh rejection]~edge")
geometry([first,([],[[2,1,0]])],"Duplicate face","t1=[2,1,0] repeats t0=[0,1,2]")
geometry([first,([],[[0,1,7]])],"Index range","[Mesh batch]~[Mesh rejection]~[0,1,7]")
geometry([first,([],[[0,0,1]])],"Degenerate face","t1=[0,0,1]")
geometry([first,([[200,0,0]],[[1,0,3]])],"Degenerate face","[Mesh batch]")
geometry([first,(p[3:5],[[0,3,4]])],"Disconnected vertex fan at 0","[Mesh batch]")
geometry([first,(p[3:5],[[1,2,3]])],"Unreferenced vertex 4","[Mesh winding]")
geometry([first,([[100,430,20]],[[2,1,3]])],"ok","[Mesh fit]~Y range 0..430 mm / total shift -30 mm")
geometry([first,([[-500,500,420]],[[2,1,3]])],"ok",
         "X range -500..100 mm / total shift 100 mm~Y range 0..500 mm / total shift -100 mm~Z range 0..420 mm")
geometry([first,([[50,410,0]],[[2,1,3]]),([[130,480,20]],[[3,1,4]])],
         "ok","total shift -10 mm~total shift -80 mm")
geometry([first,([[100,501,5]],[[2,1,3]])],"Coordinate range","[Mesh rejection]~vertex 3 Y=501")
geometry([first,([[100,-501,5]],[[2,1,3]])],"Coordinate range","vertex 3 Y=-501")
geometry([([[-400,0,0],[0,0,0],[0,100,0]],[[0,1,2]]),([[401,0,0]],[[2,1,3]])],
         "Coordinate range","X span -400..401 mm exceeds 800 mm")
geometry([([[-370,0,0],[0,0,0],[0,100,0]],[[0,1,2]]),([[430,0,0]],[[2,1,3]])],
         "ok","X range -370..430 mm")
add(sse(stream_events(['{"seq":0,"solid":false,"v":[],"last":false,"f":[["hidden",1,2]]}\n'])),
    "Integer required","[Mesh rejection]")
def finish(ops,expected="ok",preview="",disconnect=False):
    raw="".join(json.dumps(op,separators=(",",":"))+"\n" for op in ops)
    events=list(stream_events(list(raw)))
    if disconnect:events.pop()
    cases.append("200|"+base64.b64encode(sse(events)).decode()+"|"+expected+"|"+preview+"|finish\n")
wall=dict(target="house.walls",surface="brick",tileMm=1800,tint="FFFFFF")
boat=dict(target="sailboat.hull",surface="metal",tileMm=900,tint="BBAA88")
first_finish="house.walls brick 1800mm FFFFFF"
second_finish="sailboat.hull metal 900mm BBAA88"
finish([wall],preview=first_finish)
finish([boat],preview=second_finish)
finish([wall,boat],preview=first_finish+","+second_finish)
finish([wall,wall],"duplicate",first_finish)
finish([wall],"disconnected",first_finish,True)
finish([wall,dict(boat,tileMm=-1)],"Invalid finish",first_finish)
finish([{"unsupported":True}],"cannot resolve")
finish([dict(wall,target="other")],"Unknown")
finish([dict(wall,path="unsafe")],"Unknown")
finish([dict(wall,surface="fake")],"Unknown surface")
finish([dict(wall,tint="xyz")],"Expected RGB")
finish([dict(wall,tileMm=3201)],"Invalid finish")
def build(parts,result,count,header=None,close=True,disconnect=False):
    records=[header or dict(replace="house",name="Whistler Hall"),*parts]
    if close: records.append(dict(commit=True))
    body="".join(json.dumps(row,separators=(",",":"))+"\n" for row in records)
    events=list(stream_events(body[i:i+37] for i in range(0,len(body),37)))
    if disconnect:events.pop()
    cases.append("200|"+base64.b64encode(sse(events)).decode()+"|"+result+"|"+str(count)+"|build\n")
block=dict(id="hall",name="Main hall",surface="brick",tint="FFFFFF",box=[-1800,0,-1000,1800,2400,1600])
spire=dict(id="spire",name="Copper spire",surface="metal",tint="66AABB",radial=[0,2400,100,700,0,2000,8])
column=dict(id="pillar",name="East pillar",surface="stone",tint="EEEEEE",radial=[1800,0,1600,400,350,3000,12])
gable=dict(id="ridge",name="Slate ridge",surface="stone",tint="875050",extrude=[-1200,1700,[[-1900,2400],[1900,2400],[100,3600]]])
fin=dict(id="fin",name="Bronze fin",surface="metal",tint="FFAABB",mesh=dict(
    v=[[0,0,0],[0,1000,0],[300,0,0],[0,0,700]],f=[[0,1,2],[0,3,1],[1,3,2],[2,3,0]]))
design=[block,spire,column,gable,fin]
build(design,"ok",5)
build([fin,column,dict(spire,radial=[400,3000,200,600,200,1200,6]),dict(gable,surface="wood")],"ok",4)
build(design,"Unauthorized",0,dict(replace="lighthouse",name="Wrong tower"))
build(design,"Missing name",0,dict(replace="house"))
build([block,block],"duplicate",1)
build([block,dict(column,name="Main hall")],"duplicate",1)
build([block,dict(column,name="")],"descriptive",1)
build([block,dict(column,radial=[2200,0,0,500,0,1800,8])],"site bounds",1)
build([block,dict(gable,extrude=[0,150,[[0,0],[100,100],[0,100],[100,0]]])],"Self-intersecting outline",1)
build([block,dict(fin,mesh=dict(v=fin["mesh"]["v"],f=[[0,1,2],[2,1,3],[1,0,3],[0,1,3]]))],"Duplicate",1)
build([block,dict(spire,path="invalid")],"schema",1)
build([block,dict(column,surface="unknown")],"Unknown surface",1)
build([block],"grounded",1)
build(design,"Missing build commit",5,close=False)
build(design,"disconnected",5,disconnect=True)
build([*design,dict(commit=True)],"Unexpected data",5)
build([block,dict(column,name="Part 01")],"meaningful",1)
build([block,dict(block,name="Second mass",id="duplicate")],"identical",1)
build([dict(block,name="Layer "+str(i),id="piece_"+str(i),box=[-500,0,-1000+40*i,500,500,-970+40*i]) for i in range(41)],"limit",40)
def agent(steps,result="ok",ops="",disconnect=False):
    raw="".join(json.dumps(row,separators=(",",":"))+"\n" for row in steps)
    events=list(stream_events(raw[i:i+21] for i in range(0,len(raw),21)))
    if disconnect:events.pop()
    cases.append("200|"+base64.b64encode(sse(events)).decode()+"|"+result+"|"+ops+"|agent\n")
profile=dict(profile="house",source="sailboat",level=1000,inset=45,span=450,rise=-320,cap=8,side=9,overlay=3,offset=-35)
brush=dict(brush="lighthouse",center=[0,500,0],radius=1200,by=[50,0,-120])
agent([brush,dict(commit=True)],ops="brush/lighthouse")
agent([dict(brush,by=[0,0,0]),dict(commit=True)],"displacement")
agent([dict(profile,source="house"),dict(commit=True)],"Invalid source")
paint=dict(paint="lighthouse",rgb="00AAFF")
move=dict(move="sailboat",by=[900,0,0])
add=dict(create="obelisk",name="Moon Stone",at=[6000,0,-8700])
done=dict(commit=True)
end=dict(end=True)
agent([dict(delete="sailboat"),done],ops="delete/sailboat")
agent([dict(delete="not_found"),done],"Unknown entity")
agent([dict(delete="sailboat",all=True),done],"Delete schema")
agent([dict(delete="sailboat"),move,done],"Already marked","delete/sailboat")
agent([move,dict(delete="sailboat"),done],"Conflicting","move/sailboat")
agent([dict(turn="sailboat",degrees=180),done],ops="turn/sailboat")
agent([dict(reply="Which one?"),done])
agent([dict(reply="Which one?")],"Unconfirmed")
agent([dict(reply=""),done],"Invalid reply")
agent([dict(image="tile",prompt="Real grain pattern",targets=["@floor"]),done],ops="image/@tile")
agent([dict(image="tile",prompt="Real grain pattern",targets=[]),done],"Tile targets")
agent([dict(sky=["FF0099","993300","220033",["CCCCDD",100,200,100,-1,20]]),done],"Sky ellipse radius")
agent([profile,done],ops="profile/house")
agent([move,paint,done],ops="move/sailboat,paint/lighthouse")
agent([add,fin,end,move,done],ops="create/obelisk,part/obelisk,move/sailboat")
agent([dict(replace="sailboat",name="Ferry Boat"),fin,spire,end,done],ops="replace/sailboat,part/sailboat,part/sailboat")
agent([dict(finish="house.keep",surface="wood",tint="CCBBAA",tileMm=1100),done],ops="finish/house.keep")
agent([dict(pose="house",yaw=60,percent=125),done],ops="pose/house")
agent([move,dict(paint="missing",rgb="CCCCCC"),done],"Unknown entity ID / paint #2","move/sailboat")
agent([add,fin,end,dict(brush,brush="missing"),done],"Unknown entity ID / brush #2","create/obelisk,part/obelisk")
agent([move,paint,dict(replace="missing",name="Grass field"),end,done],"Unknown entity ID / replace #3","move/sailboat,paint/lighthouse")
agent([dict(unsupported=True)],"Unsupported")
agent([dict(replace="house"),end,done],"Assembly header")
agent([dict(profile,span=0),done],"number")
agent([dict(add,create="house"),end,done],"occupied")
agent([dict(move,by=[10001,-850000,1000000]),done],ops="move/sailboat")
agent([move,move,done],"Conflicting","move/sailboat")
agent([profile,done],"disconnected","profile/house",True)
agent([paint],"Unconfirmed","paint/lighthouse")
agent([add,end,done],"Empty assembly","create/obelisk")
agent([dict(code="no"),done],"Unsupported")
wide=dict(block,box=[-22000,-22000,-22000,22000,22000,22000])
ring=dict(column,radial=[3200,-500,200,7800,7600,800,16])
over=dict(column,radial=[18000,-500,200,-1,7600,800,16])
lunar=dict(id="basin",name="Lunar floor",surface="stone",tint="BBBBBB",surfaceMesh=dict(v=[[-620000,-15000,-490000],[580000,25000,-540000],[470000,-22000,520000],[-490000,34000,460000],[0,-17000,0]],f=[[0,4,1],[1,4,2],[2,4,3],[3,4,0]]))
agent([add,lunar,end,done],ops="create/obelisk,part/obelisk")
agent([add,dict(lunar,surfaceMesh=dict(v=lunar["surfaceMesh"]["v"],f=[[0,4,22]])),end,move,done],"Part index range","create/obelisk,move/sailboat")
agent([dict(add,at=[-4200000,8700000,6400000]),dict(wide,box=[-600000,-920000,-430000,700000,810000,490000]),end,done],ops="create/obelisk,part/obelisk")
agent([add,dict(wide,box=[-4500000,-5000000,-6000000,4500000,5000000,6000000]),end,done],ops="create/obelisk,part/obelisk")
agent([add,wide,end,done],ops="create/obelisk,part/obelisk")
agent([add,ring,end,done],ops="create/obelisk,part/obelisk")
agent([add,dict(gable,extrude=[-8000,8000,[[-22000,-22000],[22000,-22000],[22000,22000],[-22000,22000]]]),end,done],ops="create/obelisk,part/obelisk")
agent([move,add,over,fin,end,paint,done],"Radial dimensions","move/sailboat,create/obelisk,paint/lighthouse")
agent([move,dict(paint="ghost",rgb="AAAAAA"),paint,done],"Unknown entity","move/sailboat,paint/lighthouse")
agent([add,over,end,add,ring,end,done],"Radial dimensions","create/obelisk,create/obelisk,part/obelisk")
agent([add,over,done],"Missing assembly end","create/obelisk")
agent([move,dict(paint="ghost",rgb="FFFFFF"),paint],"Unconfirmed","move/sailboat,paint/lighthouse")
agent([dict(paint="missing",rgb="AAAAAA")]*7+[done],"Too many invalid")
agent([move,dict(move,by=[1,2,3]),paint,done],"Conflicting","move/sailboat,paint/lighthouse")
subprocess.run(sys.argv[1:],input="".join(cases).encode(),check=True)
print(len(cases),"synthetic direct adapter cases passed")

# Round-trip actual development diagnostics emitted before a non-final rejection.
bad = next(c for c in cases if "|Non-manifold edge|" in c)
capture = subprocess.check_output(sys.argv[1:],input=(bad.rstrip()+"|trace\n").encode()).decode("utf-8-sig")
batch_lines = [s for s in capture.splitlines() if s.startswith("[Mesh batch] ")]
assert len(batch_lines)==2
replay_input([batch_lines[0].replace('"v":','"surface":"stone","v":'),batch_lines[1]])
result = subprocess.check_output(sys.argv[1:],input=replay_input(batch_lines)).decode("utf-8-sig")
assert result.splitlines()[-1] == capture.splitlines()[-1] and "third use" in result
for lines in (batch_lines[1:],batch_lines[::-1],[batch_lines[0]]*2,["unrelated text"],
              [batch_lines[0].replace('"v":','"untrusted":true,"v":')]):
    try:
        replay_input(lines)
    except ValueError:
        continue
    raise AssertionError("Invalid replay input accepted")
print("Offline reproduction from captured pre-rejection batches passed")

