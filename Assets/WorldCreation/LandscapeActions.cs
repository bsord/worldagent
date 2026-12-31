#if UNITY_EDITOR_WIN || ((UNITY_ANDROID || UNITY_STANDALONE_WIN) && !UNITY_EDITOR)
using System;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace WorldCreation
{
    public sealed partial class LakeOverlook
    {
        IEnumerator<WorldActions.Step> actions;
        readonly Dictionary<string,Rebuild> pendingBuilds=new();
        readonly List<string> actionSummary=new();
        WorldActions decoder;
        internal readonly WorldConversation Conversation=new();
        readonly Dictionary<string,bool> deletions=new();
        readonly List<string> targets=new();
        readonly List<string> descriptions=new();
        string requestText,confirmedReply;
        internal string LatestAction=>descriptions.Count>0?descriptions[descriptions.Count-1]:"";
        internal string LatestAnswer=>Conversation.Count>0?Conversation.At(0).Answer:"";
        internal bool HasDeletes=>deletions.Count!=0;
        readonly List<string> skipped=new();
        string originalInput;
        int budgetBeforeBuild;
        public bool CanReplan {get;private set;}
        public bool Reviewing {get;private set;}
        public bool PartialPreview {get;private set;}
        public bool CanKeep=>Reviewing && (nextFloor==null || Supports(nextFloor.Area)) && reviewSafe && Revision==baseRevision && actionSummary.Count>0;
        int created,cornerBudget;

        static double Mm(float x)=>Math.Round((double)x*1000);
        static string XYZ(Vector3 p)=>$"{Mm(p.x)},{Mm(p.y)},{Mm(p.z)}";
        static bool ProfileTarget(Transform t)=>t.GetComponent<MeshFilter>().sharedMesh.subMeshCount==1 &&
            t.GetComponent<MeshRenderer>().sharedMaterial!=null;

        internal bool StartActions(string prompt,IResponseLines provider,bool preserveValidParts=false)
        {
            if(Busy || current==null) return false;
            RestLife();
            var catalog=regions.Where(p=>Tint(p.Value.renderer.transform)=="atlas")
                .ToDictionary(p=>p.Key,p=>p.Value.description);
            var snapshot=new StringBuilder($"Revision {Revision}. View box +/-{XYZ(WorldHalfSize)} mm around origin. ID parent worldXYZmm sizeXYZmm / optional name and state\n");
            snapshot.Append(EnvironmentInfo());
            foreach(var pair in current.items)
            {
                string id=pair.Key;
                var t=pair.Value;
                var parent=t.parent==current.root.transform ? "-" : t.parent.name;
                snapshot.Append($"{id} {parent} {XYZ(t.position)} {XYZ(t.GetComponent<MeshRenderer>().bounds.size)}");
                if(current.names.TryGetValue(id,out var name)) snapshot.Append(" / "+name);
                if(parent!="-") snapshot.Append(" local="+XYZ(t.localPosition));
                if(t.childCount>0) snapshot.Append(" parent-no-replace");
                var bounds=t.GetComponent<MeshFilter>().sharedMesh.bounds;
                snapshot.Append(" centerLocal="+XYZ(bounds.center));
                if(ProfileTarget(t) && t.GetComponent<MeshRenderer>().sharedMaterial==current.lit)
                    snapshot.Append(" profile");
                var tint=Tint(t);
                if(tint!="atlas") snapshot.Append(" tint="+tint);
                snapshot.AppendLine();
            }
            snapshot.AppendLine("Editable regions (ID.part / name / finish / at=center and size in the owner's LOCAL mm, usable for attachment positions):");
            var corners=new Dictionary<Mesh,Vector3[]>();
            foreach(var pair in catalog)
            {
                string owner=pair.Key.Split('.')[0];
                var label=current.components.TryGetValue(owner,out var parts) && parts.TryGetValue(pair.Key,out var part) ? part : "";
                var region=regions[pair.Key];
                string light=region.lamp==null?"":" lamp "+string.Join(",",region.lamp);
                string place="";
                if(region.mesh && region.corners.Length>0)
                {
                    if(!corners.TryGetValue(region.mesh,out var points)) corners[region.mesh]=points=region.mesh.vertices;
                    var extent=new Bounds(points[region.corners[0]],Vector3.zero);
                    foreach(int k in region.corners) extent.Encapsulate(points[k]);
                    place=" at="+XYZ(extent.center)+" size="+XYZ(extent.size);
                }
                snapshot.AppendLine(pair.Key+" "+label+" "+pair.Value+light+" relief "+region.relief+place);
            }
            snapshot.Append(LifeInfo());
            snapshot.Append(PointingInfo());
            snapshot.Append(SketchInfo());
            snapshot.Append(ShelfInfo());
            string input;
            try { input=Conversation.Context(current.items.Keys)+WorldActions.Input(prompt,snapshot.ToString()); }
            catch(FormatException e) { notice=e.Message; noticeUntil=Time.realtimeSinceStartupAsDouble+6;return false; }
            requestText=prompt;
            Debug.Log($"[Scene agent] request {input.Length} characters / {current.items.Count} entities / {catalog.Count} regions / {LifeCount} attachments / pointing {PointingLabel} / sketch {SketchCount} strokes");
            ClearPointing();
            if(provider is QuestOpenAI direct)imageFactory=direct.Image;
            originalInput=input;
            return StartSteps(QuestMesh.Records(provider,input),catalog,false,preserveValidParts);
        }

        public void DemoMesh()
        {
            if(Busy || current==null) return;
            StartSteps(new[]{"{\"profile\":\"boathouse\",\"source\":\"house\",\"level\":1000,\"inset\":45,\"span\":450,\"rise\":-320,\"cap\":8,\"side\":9,\"overlay\":3,\"offset\":-35}",
                "{\"commit\":true}"},new Dictionary<string,string>(),true);
        }

        bool StartSteps(IEnumerable<string> lines,Dictionary<string,string> catalog,bool offline,bool preserveValidParts=false)
        {
            confirmedReply=null;
            decoder=new WorldActions(current.items.Keys,catalog){OnSkipped=SkipAction,PreserveValidParts=preserveValidParts,Shelf=new HashSet<string>(shelf.Keys)};
#if UNITY_EDITOR_WIN
            if(CaptureLine!=null)lines=Capture(lines);
#endif
            FirstActionSeconds=0;RequestSeconds=0;
            actions=decoder.Read(lines).GetEnumerator();
            baseRevision=Revision;
            created=0;
            cornerBudget=150000-current.meshes.Sum(m=>m.vertexCount);
            submitted=Time.realtimeSinceStartupAsDouble;
            Reviewing=PartialPreview=false;
            agentEditing=true;
            Status=offline ? "Local mesh test" : "Waiting for agent";
            Debug.Log("[Scene agent] "+(offline?"local mesh":QuestOpenAI.Model+" / cap "+QuestOpenAI.Cap)+" / world "+Revision);
            return true;
        }

        void TickActions()
        {
            if(Reviewing) return;
            bool applying=false;
            try
            {
                if(Revision!=baseRevision) throw new FormatException("Stale scene");
                if(Time.realtimeSinceStartupAsDouble-submitted>(pictures.Count==0?QuestOpenAI.Timeout+15:330))
                    throw new FormatException("Action timeout");
                if(PaintNext())return;
                if(!allRecords && actions.MoveNext())
                {
                    if(actions.Current!=null)
                    {
                        applying=true;
                        var step=actions.Current;
                        try { PreviewAction(step); }
                        catch(FormatException e) when(step.Op!="finish" && step.Op!="paint")
                        {
                            decoder.RuntimeFailure(step,e.Message);
                        }
                    }
                    return;
                }
                // The transport confirmed the entire response. Only now may a
                // second, explicitly requested attempt use the pending preview.
                allRecords=true;
                if(!PicturesComplete())return;
                if(artIssue!=null)skipped.Add(artIssue);
                confirmedReply=decoder.Reply;
                if(actionSummary.Count==0 && skipped.Count==0 && confirmedReply!=null)
                {
                    EndActions(false,"Answered",true);
                    return;
                }
                CanReplan=skipped.Count>0 && originalInput!=null && decoder.Remaining>0;
                ReviewActions(skipped.FirstOrDefault(),true);
            }
            catch(Exception e)
            {
                // Input errors cannot mutate the scene. Runtime failures may have
                // interrupted a Unity mutation, so never publish uncertain state.
                // An interrupted response cannot authorize a removal, even via Keep partial.
                RestoreDeletes();
                ReviewActions(e is FormatException ? e.Message : e.GetType().Name,
                    !applying || e is FormatException);
            }
        }

        void SkipAction(string open,string reason)
        {
            DropAssembly(open);
            skipped.Add(reason);
            Status="Skipped / "+reason+" / continuing";
            Debug.Log("[Scene agent] "+Status);
        }

        void DropAssembly(string open)
        {
            if(open==null || !pendingBuilds.TryGetValue(open,out var incomplete)) return;
            if(!incomplete.Original) created--;
            cornerBudget=budgetBeforeBuild;
            DiscardBuild(incomplete);
            pendingBuilds.Remove(open);
            RemoveSummary(actionSummary.Count-1);
        }

        internal bool Replan(IResponseLines provider)
        {
            if(!Reviewing || !CanReplan || !reviewSafe || Revision!=baseRevision) return false;
            string input=originalInput+"\nRepair pass. The snapshot above is BEFORE the following pending edits. "+
                "Keep them, do not repeat them. Address only remaining intent. Preserve requested dimensions. Correct invalid geometry, using surfaceMesh for open sheets. "+
                $"Remaining limits: {decoder.Remaining} operations, {decoder.PartsLeft} parts, {cornerBudget} display corners. "+
                "Pending edits: "+string.Join("; ",actionSummary)+"\nRejected: "+string.Join("; ",skipped);
            confirmedReply=null;
            allRecords=false;
            actions=decoder.Read(QuestMesh.Records(provider,input)).GetEnumerator();
            originalInput=null;
            skipped.Clear();
            CanReplan=Reviewing=PartialPreview=false;
            submitted=Time.realtimeSinceStartupAsDouble;
            Status="Replanning missing edits";
            return true;
        }

        void ReviewActions(string issue,bool safe)
        {
            actions.Dispose();
            actions=null;
            // An assembly is a single operation. A header or partial list of
            // solids without its validated end record is never a complete edit.
            DropAssembly(decoder.OpenAssembly);
            if(actionSummary.Count==0 && safe && (!CanReplan || decoder.PreserveValidParts))
            {
                EndActions(false,issue??"No changes");
                return;
            }
            Reviewing=true;
            PartialPreview=issue!=null;
            reviewSafe=safe;
            Status=(PartialPreview ? "Partial / "+issue : "Ready")+
                " / "+actionSummary.Count+" edits"+(CanKeep ? "" : CanReplan ? " / replan available" : " / unsafe to keep");
            Debug.Log("[Scene agent] "+Status+" / "+string.Join(", ",actionSummary));
        }

        bool reviewSafe;
        public void KeepActions()
        {
            if(CanKeep) EndActions(true,PartialPreview ? "Kept partial" : "Kept");
        }

        void DiscardBuild(Rebuild b)
        {
            if(b.Original) { RestoreBuild(b); return; }
            b.Renderer.gameObject.SetActive(false);
            Destroy(b.Renderer.gameObject);
            if(b.Preview) Destroy(b.Preview);
            foreach(var material in b.Slots) Destroy(material);
        }

        void PreviewAction(WorldActions.Step s)
        {
            string id=s.Id;
            if(s.Op=="image"){BeginPicture(s);return;}
            if(FirstActionSeconds==0 && s.Op!="create" && s.Op!="replace")
                FirstActionSeconds=Time.realtimeSinceStartupAsDouble-submitted;
            string summary=s.Op+" "+id;
            if(s.Op=="part")
            {
                var b=pendingBuilds[id];
                if((cornerBudget-=s.Part.Faces.Length)<0) throw new FormatException("World vertex budget");
                ShowPart(b,s.Part);
                return;
            }
            if(s.Life!=null)
            {
                PreviewLife(s.Life);
                summary=s.Op+" "+id+(s.Op=="animate"?"":" "+s.Life.Slot)+(s.Life.Remove?" off":" / "+s.Life.Brief);
            }
            else if(s.Shelf!=null) summary=PreviewShelf(s);
            else if(s.Op=="floor" || s.Op=="sky" || s.Op=="lighting")
            {
                EnvironmentPreview(s);
                summary=s.Op;
            }
            else if(s.Op=="create" || s.Op=="replace")
            {
                budgetBeforeBuild=cornerBudget;
                bool fresh=s.Op=="create";
                GameObject go;
                if(fresh)
                {
                    if(current.items.Count+created>=256) throw new FormatException("World entity budget");
                    created++;
                    go=new GameObject(id);
                    go.transform.SetParent(current.root.transform,false);
                    go.transform.position=Delta(s.Values);
                    go.AddComponent<MeshFilter>();
                    go.AddComponent<MeshRenderer>();
                }
                else
                {
                    go=current.items[id].gameObject;
                    if(go.transform.childCount!=0) throw new FormatException("Cannot replace parent mesh");
                }
                var b=new Rebuild {Target=id, Design=s.Design, Renderer=go.GetComponent<MeshRenderer>(),
                    Filter=go.GetComponent<MeshFilter>(), Remaining=24000};
                b.Original=b.Filter.sharedMesh;
                b.OriginalSlots=b.Renderer.sharedMaterials;
                b.Renderer.GetPropertyBlock(b.OriginalPaint);
                pendingBuilds.Add(id,b);
                if(b.Original) cornerBudget+=b.Original.vertexCount;
                summary+=" / "+s.Name;
            }
            else if(s.Op=="finish")
            {
                Preview(s.Finish);
                summary+=" / "+s.Finish.Surface;
            }
            else
            {
                var t=current.items[id];
                switch(s.Op)
                {
                    case "water":
                        Water(t.GetComponent<MeshRenderer>(),s);break;
                    case "ground":
                        var filterBounds=t.GetComponent<MeshFilter>().sharedMesh.bounds;
                        var offset=filterBounds.min.y*t.lossyScale.y;
                        if(!undo.ContainsKey(id))undo.Add(id,Pose(t));
                        var seated=t.position;
                        seated.y=(float)(((double)s.Values[0]-s.Values[1])*.001)-offset;
                        if(float.IsInfinity(seated.y) || float.IsNaN(seated.y))throw new FormatException("Non-finite contact");
                        t.position=seated;
                        break;
                    case "delete":
                        var renderer=t.GetComponent<MeshRenderer>();
                        deletions.Add(id,renderer.enabled);
                        InvalidateDisplay(renderer);
                        renderer.enabled=false;
                        break;
                    case "turn":
                        if(!undo.ContainsKey(id))undo.Add(id,Pose(t));
                        t.Rotate(0,s.Values[0],0,Space.World);
                        break;
                    case "profile":
                        if(!ProfileTarget(t) || t.GetComponent<MeshRenderer>().sharedMaterial!=current.lit ||
                            pendingBuilds.ContainsKey(s.Source) || undo.ContainsKey(s.Source) || oldGeometry.ContainsKey(s.Source))
                            throw new FormatException("Profile needs a single atlas mesh and unchanged source");
                        summary+=" / "+Profile(t,s)+" mm";
                        break;
                    case "brush":
                        var filter=t.GetComponent<MeshFilter>();
                        var original=filter.sharedMesh;
                        var vertices=original.vertices;
                        var adjusted=MeshOperations.Brush(vertices.SelectMany(v=>new[]{v.x,v.y,v.z}).ToArray(),s.Values);
                        for(int i=0;i<vertices.Length;i++)
                            vertices[i]=new Vector3(adjusted[i*3],adjusted[i*3+1],adjusted[i*3+2]);
                        var next=Instantiate(original);
                        if(closedSlots.TryGetValue(original,out var sourceSlots)) closedSlots[next]=sourceSlots;
                        oldGeometry.Add(id,original);
                        current.meshes.Add(next);
                        filter.sharedMesh=next;
                        next.vertices=vertices;
                        next.RecalculateNormals();
                        next.RecalculateBounds();
                        next.RecalculateTangents();
                        break;
                    case "paint":
                        var c=s.Color;
                        Apply(new LandscapeStream.Frame {Kind=6,Name=id,Pixels=new[]{Convert.ToByte(c.Substring(0,2),16),
                            Convert.ToByte(c.Substring(2,2),16),Convert.ToByte(c.Substring(4,2),16)}});
                        break;
                    case "move":
                    case "pose":
                        var p=s.Op=="move" ? t.position+Delta(s.Values) : t.position;
                        if(float.IsNaN(p.sqrMagnitude) || float.IsInfinity(p.sqrMagnitude))
                            throw new FormatException("Non-finite transform");
                        if(!undo.ContainsKey(id)) undo.Add(id,Pose(t));
                        if(s.Op=="move") t.position=p;
                        else
                        {
                            t.localRotation=Quaternion.Euler(0,s.Values[0],0);
                            t.localScale=Vector3.one*(s.Values[1]*.01f);
                        }
                        break;
                    default: throw new FormatException("Unsupported operation");
                }
            }
            if(s.Values!=null) summary+=" ["+string.Join(",",s.Values)+"]";
            actionSummary.Add(summary);
            var owner=s.Op=="finish"?id.Split('.')[0]:id;
            targets.Add(owner);
            string label=s.Name??(current.names.TryGetValue(owner,out var display)?display:owner.Replace('_',' '));
            if(s.Op=="floor")label="walking area";
            if(s.Op=="sky")label="sky";
            if(s.Op=="lighting")label="lighting";
            if(id=="@world")label="the world";
            if(s.Shelf!=null)
            {
                string thing=s.Op=="save"?s.Shelf.Name:shelf.TryGetValue(s.Shelf.Key,out var entry)?entry.Name:s.Shelf.Key;
                descriptions.Add(s.Op=="save"?"Saved "+thing+" to your library":s.Op=="place"?"Placed "+thing+" from your library":"Removed "+thing+" from your library");
                Status="Preview / "+summary;
                Debug.Log("[Scene agent] "+Status);
                return;
            }
            if(s.Life!=null)
            {
                if(s.Op=="walk")
                {
                    descriptions.Add(s.Life.Remove?"Closed "+label+" to walking":"Opened "+label+" for walking");
                    Status="Preview / "+summary;
                    Debug.Log("[Scene agent] "+Status);
                    return;
                }
                string what=s.Op switch {"animate"=>"motion","emit"=>s.Life.Slot.Replace('_',' ')+" effect","glow"=>s.Life.Slot.Replace('_',' ')+" light",_=>s.Life.Slot.Replace('_',' ')+" sound"};
                descriptions.Add(s.Life.Remove?"Removed "+what+" from "+label:s.Op=="animate"?"Animated "+label:"Added "+what+" to "+label);
                Status="Preview / "+summary;
                Debug.Log("[Scene agent] "+Status);
                return;
            }
            string verb=s.Op switch {
                "floor" or "sky" or "lighting"=>"Changed",
                "create"=>"Created", "replace"=>"Rebuilt", "delete"=>"Deleted", "pose"=>"Transformed",
                "water"=>"Resurfaced","ground"=>"Grounded","turn"=>"Turned", "move"=>"Moved", "paint"=>"Recolored", "finish"=>"Refinished", _=>"Reshaped"
            };
            string detail=s.Op=="turn"?" by "+s.Values[0]+"°":s.Op=="finish"?" in "+s.Finish.Surface:
                s.Op=="paint"?"  #"+s.Color:"";
            descriptions.Add(verb+" "+label+detail);
            Status="Preview / "+summary;
            Debug.Log("[Scene agent] "+Status);
        }

        static Vector3 Delta(int[] d)=>new Vector3(d[0],d[1],d[2])*.001f;

        int Profile(Transform terrain,WorldActions.Step s)
        {
            var source=current.items[s.Source];
            string id=terrain.name;
            var ground=terrain.GetComponent<MeshFilter>().sharedMesh;
            var xyz=ground.vertices;
            var uv=ground.uv;
            var raw=new float[xyz.Length*5];
            for(int i=0;i<xyz.Length;i++)
            {
                raw[5*i]=xyz[i].x;raw[5*i+1]=xyz[i].y;raw[5*i+2]=xyz[i].z;
                raw[5*i+3]=uv[i].x;raw[5*i+4]=uv[i].y;
            }
            var points=source.GetComponent<MeshFilter>().sharedMesh.vertices
                .Select(p=>terrain.InverseTransformPoint(source.TransformPoint(p)))
                .SelectMany(p=>new[]{p.x,p.y,p.z}).ToArray();
            var siblings=terrain.Cast<Transform>().Where(t=>t!=source)
                .SelectMany(t=>new[]{t.localPosition.x,t.localPosition.z}).ToArray();
            var result=MeshOperations.Profile(raw,points,s.Values[0]*.001f,siblings,s.Values,out int width);
            int remaining=cornerBudget+xyz.Length-result.Length/5;
            if(remaining<0) throw new FormatException("World vertex budget");
            Apply(new LandscapeStream.Frame {Kind=7,Name=id,Vertices=result});
            cornerBudget=remaining;
            return width;
        }

        void RemoveSummary(int i)
        {
            actionSummary.RemoveAt(i); targets.RemoveAt(i); descriptions.RemoveAt(i);
        }
        void RestoreDeletes()
        {
            foreach(var change in deletions)
            {
                current.items[change.Key].GetComponent<MeshRenderer>().enabled=change.Value;
                RemoveSummary(targets.IndexOf(change.Key));
            }
            deletions.Clear();
        }
        void CommitDeletes()
        {
            foreach(string id in deletions.Keys)
            {
                var item=current.items[id];
                // An entity owns its mesh slots, never another independent ID.
                while(item.childCount>0)item.GetChild(0).SetParent(current.root.transform,true);
                var mesh=item.GetComponent<MeshFilter>().sharedMesh;
                var material=item.GetComponent<MeshRenderer>().sharedMaterial;
                ForgetRegions(id);
                if(current.finishes.Remove(material))Destroy(material);
                current.names.Remove(id);
                current.components.Remove(id);
                current.items.Remove(id);
                current.meshes.Remove(mesh);
                closedSlots.Remove(mesh);
                item.SetParent(null,false);
                Destroy(mesh);
                Destroy(item.gameObject);
            }
            deletions.Clear();
        }
        void EndActions(bool commit,string reason,bool answerOnly=false)
        {
            actions?.Dispose();
            actions=null;
            if(requestText!=null)
            {
                var unique=targets.Where(k=>!k.StartsWith("@")).Distinct().ToArray();
                string focus=commit && unique.Length==1 && !deletions.ContainsKey(unique[0]) ? unique[0]:null;
                string outcome=answerOnly?"Answered":commit?(PartialPreview?"Partly applied":"Applied"):
                    reason=="Cancelled" || reason=="Discarded"?"Cancelled":"Not applied";
                string response=answerOnly?confirmedReply:commit?
                    (PartialPreview?"I could only make some of those changes.":confirmedReply??
                        (descriptions.Count==1?descriptions[0]+".":"I made "+descriptions.Count+" changes.")):
                    outcome=="Cancelled"?"I left the world as it was.":"I couldn’t make that change. Could you describe it another way?";
                Conversation.Add(requestText,response,outcome,focus,commit?actionSummary:Array.Empty<string>(),commit?descriptions:Array.Empty<string>());
            }
            requestText=confirmedReply=null;
            if(!commit)RestoreDeletes();
            Reviewing=PartialPreview=reviewSafe=false;
            decoder=null;
            originalInput=null;
            CanReplan=false;
            skipped.Clear();
            agentEditing=false;
            FinishEnvironment(commit);
            FinishMaterials(commit);
            FinishLife(commit);
            if(!commit) FinishShelf(false);
            if(sketchSent) ClearSketch();
            foreach(var pair in pendingBuilds)
            {
                var b=pair.Value;
                if(commit)
                {
                    if(!b.Original) current.items.Add(pair.Key,b.Filter.transform);
                    PublishBuild(b);
                }
                else DiscardBuild(b);
            }
            if(commit)
            {
                foreach(var region in regions.Values)
                    if(oldGeometry.ContainsValue(region.mesh)) region.mesh=region.renderer.GetComponent<MeshFilter>().sharedMesh;
                foreach(var mesh in oldGeometry.Values) { current.meshes.Remove(mesh);Destroy(mesh); }
                oldGeometry.Clear(); undo.Clear(); oldPaint.Clear();
                CommitDeletes();
                FinishShelf(true);
                Revision++;
                RefreshLighting();
                reason+=" "+string.Join(", ",actionSummary);
            }
            FinishPictures(commit);
            RequestSeconds=Time.realtimeSinceStartupAsDouble-submitted;
            Debug.Log($"[World timing] first {FirstActionSeconds:F2}s total {RequestSeconds:F2}s commit {commit} / {SessionTriangles} triangles / {SessionDrawSlots} slots");
            pendingBuilds.Clear();actionSummary.Clear();targets.Clear();descriptions.Clear();
            if(answerOnly)
            {
                notice=LatestAnswer;
                noticeUntil=Time.realtimeSinceStartupAsDouble+12;
                Stop("Answered");
                return;
            }
            notice=(commit?"":"Rolled back / ")+reason+" / world "+Revision;
            noticeUntil=Time.realtimeSinceStartupAsDouble+10;
            Stop(notice);
            Debug.Log("[Scene agent] "+notice);
        }
    }
}
#endif
