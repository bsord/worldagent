using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace WorldCreation
{
    // Large decorative sets never enter the compact, grabbable ModelStage.
    public sealed partial class LakeOverlook : MonoBehaviour
    {
        [Serializable] sealed class Landmark
        {
            public string id,parent,displayName;
            public string[] componentIds,componentNames;
            public float[] pose;
            public string tint;
            public int triangles;
        }
        [Serializable] sealed class Request
        {
            public string requestId,prompt;
            public int revision;
            public Landmark[] landmarks;
        }
        sealed class Set
        {
            public GameObject root;
            public Material lit, sky;
            public Texture2D atlas, panorama;
            public readonly Dictionary<string,Transform> items=new();
            public readonly Dictionary<string,string> names=new();
            public readonly Dictionary<string,Dictionary<string,string>> components=new();
            public readonly List<UnityEngine.Object> library=new();
            public readonly List<Mesh> meshes=new();
            public readonly List<Material> finishes=new();
            public readonly SurfaceLibrary textures=new();
            public void Release()
            {
                if(root) { root.SetActive(false); Destroy(root); }
                foreach(var m in library) Destroy(m);
                foreach(var m in meshes) Destroy(m);
                foreach(var m in finishes) Destroy(m);
                textures.Release();
                if(lit) Destroy(lit);
                if(sky) Destroy(sky);
                if(atlas) Destroy(atlas);
                if(panorama) Destroy(panorama);
            }
        }
        readonly Dictionary<string,float[]> undo=new();
        readonly Dictionary<string,Mesh> oldGeometry=new();
        readonly Dictionary<string,MaterialPropertyBlock> oldPaint=new();
        Material lit, previousSky;
        Set current, draft;
        LandscapeStream stream;
        BinaryReader sample;
        string directory;
        double started,last,next;
        public int Revision {get;private set;}
        public bool Busy => stream!=null || agentEditing;
        bool agentEditing;
        public bool AgentEditing => agentEditing;
        public int Count => current?.items.Count ?? 0;
        internal bool LoadingSound=>sample!=null && current==null;
        internal int LoadedItems=>draft?.items.Count ?? 0;
        public string Status {get;private set;}="";
        public bool HasSky => current!=null && current.sky;
        public static string Root => Path.GetFullPath(Path.Combine(Application.dataPath,".."));
        public static string Example => Path.Combine(Root,"Tools","Cove","Lantern.lws");
        const string SampleId="00000000000000000000000000000000";

        internal bool GallerySetting;
        public void Build(Material material)
        {
            LoadBox();
            lit=material;
            previousSky=RenderSettings.skybox;
            Replay();
        }
        public void Replay()
        {
            if(Busy) return;
            try
            {
                if(GallerySetting)
                {
                    var setting=Resources.Load<TextAsset>("Gallery/setting");
                    if(!setting)throw new IOException();
                    sample=new BinaryReader(new MemoryStream(setting.bytes,false));
                    Resources.UnloadAsset(setting);
                    Begin(SampleId,0);
                    return;
                }
#if UNITY_ANDROID && !UNITY_EDITOR
                var resource=Resources.Load<TextAsset>("Lantern");
                if(!resource) { Status="Missing packaged Lantern Sound"; return; }
                sample=new BinaryReader(new MemoryStream(resource.bytes,false));
                Resources.UnloadAsset(resource);
#else
                sample=new BinaryReader(File.OpenRead(Example));
#endif
                Begin(SampleId,0);
            }
            catch(IOException) { Status="Sample unavailable"; }
        }
        void Begin(string token,int revision)
        {
            started=last=next=Time.realtimeSinceStartupAsDouble;
            stream=new LandscapeStream(token,revision,current?.items.Keys);
            Status=sample==null ? "Waiting for local world producer" : "Lantern Sound / offline";
        }
        static string Tint(Transform t)
        {
            var props=new MaterialPropertyBlock();
            t.GetComponent<MeshRenderer>().GetPropertyBlock(props);
            return props.isEmpty ? "atlas" : ColorUtility.ToHtmlStringRGB(props.GetColor("_BaseColor"));
        }
        static float[] Pose(Transform t)
        {
            var p=t.localPosition;
            return new[]{p.x,p.y,p.z,t.localEulerAngles.y,t.localScale.x};
        }
        static void Pose(Transform t,float[] p)
        {
            t.localPosition=new Vector3(p[0],p[1],p[2]);
            if(p.Length==5)
            {
                t.localRotation=Quaternion.Euler(0,p[3],0);
                t.localScale=Vector3.one*p[4];
            }
        }

        // Explicit local text handoff. No network or automatic provider selection.
        public bool RequestWorld(string prompt) => RequestAt(prompt,Path.Combine(Root,"WorldExchange","landscape"));
        internal bool RequestAt(string prompt,string path)
        {
            if(Busy) return false;
            if(string.IsNullOrWhiteSpace(prompt) || prompt.Length>600 || prompt.Any(char.IsControl))
            { Status="Use 1-600 printable characters"; return false; }
            var token=Guid.NewGuid().ToString("N");
            var request=new Request {requestId=token,prompt=prompt,revision=Revision,
                landmarks=current==null ? Array.Empty<Landmark>() : current.items.Select(k=>new Landmark {
                    id=k.Key,parent=k.Value.parent==current.root.transform ? "" : k.Value.parent.name,
                    displayName=current.names.TryGetValue(k.Key,out var label) ? label : k.Key,
                    componentIds=current.components.TryGetValue(k.Key,out var parts) ? parts.Keys.ToArray() : Array.Empty<string>(),
                    componentNames=parts?.Values.ToArray() ?? Array.Empty<string>(),
                    pose=Pose(k.Value),tint=Tint(k.Value),
                    triangles=k.Value.GetComponent<MeshFilter>().sharedMesh.vertexCount/3}).ToArray()};
            try
            {
                directory=Path.Combine(path,token);
                Directory.CreateDirectory(directory);
                using(File.Open(Path.Combine(directory,"open"),FileMode.CreateNew)) {}
                string tmp=Path.Combine(directory,"request.tmp"), dest=Path.Combine(path,"request.json");
                File.WriteAllText(tmp,JsonUtility.ToJson(request));
                if(File.Exists(dest)) File.Replace(tmp,dest,null);
                else File.Move(tmp,dest);
                Begin(token,Revision);
                return true;
            }
            catch(Exception e) when(e is IOException || e is UnauthorizedAccessException)
            { Stop("World exchange unavailable"); return false; }
        }

        void Update()
        {
#if UNITY_EDITOR_WIN || ((UNITY_ANDROID || UNITY_STANDALONE_WIN) && !UNITY_EDITOR)
            if(!Busy)SampleReflection();
            if(Reviewing) return;
            if(actions!=null) { TickActions(); return; }
            if(rebuilding!=null) { TickRebuild(); return; }
            if(agentEditing) { TickFinish(); return; }
#endif
            if(!Busy) return;
            double now=Time.realtimeSinceStartupAsDouble;
            if(now<next) return;
            int frameNumber=stream.Sequence+1;
            operation="read";
            try
            {
                LandscapeStream.Frame f;
                if(sample!=null)
                {
                    f=stream.Read(sample,false,0);
                    next=now+(stream.Sequence<8 ? .34 : stream.Sequence<25 ? .07 : .012);
                }
                else
                {
                    if(now-last>180 || now-started>600) {Stop("World producer timeout");return;}
                    string path=Path.Combine(directory,stream.Sequence.ToString("D3")+".part");
                    if(!File.Exists(path)) { next=now+.05; return; }
                    using var reader=new BinaryReader(File.OpenRead(path));
                    if(reader.BaseStream.Length>LandscapeStream.MaxFrame) throw new FormatException("Oversized frame");
                    f=stream.Read(reader,true,Revision);
                }
                last=now;
                operation="apply operation "+f.Kind;
                Apply(f);
            }
            catch(Exception e) when(e is FormatException || e is IOException || e is UnauthorizedAccessException ||
                                     e is UnityException || e is ArgumentException || e is InvalidOperationException)
            {
                Stop($"World frame {frameNumber} / {operation} / "+(e is FormatException ? e.Message : e.GetType().Name));
                Debug.LogWarning("[Landscape] "+Status);
            }
        }
        string operation;
        void Apply(LandscapeStream.Frame frame)
        {
            if(stream!=null) Status=$"World {stream.Sequence} / {frame.Name ?? (frame.Kind==2 ? "sky" : "paint")}";
            switch(frame.Kind)
            {
                case 0:
                    draft=new Set {root=new GameObject("Landscape preview")};
                    draft.root.transform.SetParent(transform,false);
                    operation=$"atlas 512x512 RGB24 / {frame.Pixels.Length} bytes";
                    draft.atlas=LandscapeTexture.Upload(512,frame.Pixels);
                    operation="atlas material";
                    draft.lit=new Material(lit);
                    draft.lit.SetTexture("_BaseMap",draft.atlas);
                    draft.lit.EnableKeyword("_EMISSION");
                    draft.lit.SetTexture("_EmissionMap",draft.atlas);
                    draft.lit.SetColor("_EmissionColor",Color.white*.23f);
                    break;
                case 7:
                case 1:
                    bool replace=frame.Kind==7;
                    var go=replace ? current.items[frame.Name].gameObject : new GameObject(frame.Name);
                    if(!replace)
                    {
                        go.transform.SetParent(frame.Parent=="" ? draft.root.transform : draft.items[frame.Parent],false);
                        Pose(go.transform,frame.Pose);
                        draft.items.Add(frame.Name,go.transform);
                    }
                    var v=frame.Vertices;
                    if(replace)
                    {
                        var old=go.GetComponent<MeshFilter>().sharedMesh;
                        if(current.items.Values.Sum(t=>t.GetComponent<MeshFilter>().sharedMesh.vertexCount)-old.vertexCount+v.Length/5>150000)
                            throw new FormatException("Replacement vertex budget");
                        oldGeometry.Add(frame.Name,old);
                    }
                    var points=new Vector3[v.Length/5];
                    var uv=new Vector2[points.Length];
                    var faces=new int[points.Length];
                    for(int i=0;i<points.Length;i++)
                    {
                        points[i]=new Vector3(v[5*i],v[5*i+1],v[5*i+2]);
                        uv[i]=new Vector2(v[5*i+3],v[5*i+4]);
                        faces[i]=i;
                    }
                    var mesh=new Mesh {name=frame.Name,vertices=points,uv=uv,triangles=faces};
                    if(replace)
                    {
                        current.meshes.Add(mesh);
                        go.GetComponent<MeshFilter>().sharedMesh=mesh;
                        mesh.RecalculateNormals();
                        break;
                    }
                    draft.meshes.Add(mesh);
                    mesh.RecalculateNormals();
                    go.AddComponent<MeshFilter>().sharedMesh=mesh;
                    go.AddComponent<MeshRenderer>().sharedMaterial=draft.lit;
#if UNITY_EDITOR_WIN || ((UNITY_ANDROID || UNITY_STANDALONE_WIN) && !UNITY_EDITOR)
                    if(sample!=null)
                    {
                        RegisterRegions(go,mesh,v);
                    }
#endif
                    if(draft.items.Count==1)
                    {
                        current?.root.SetActive(false);
                        Debug.Log($"[Landscape] {(sample==null?"local":"replay")} / first mesh submitted {(Time.realtimeSinceStartupAsDouble-started)*1000:F0} ms");
                    }
                    break;
                case 2:
                    var shader=Resources.Load<Shader>("WorldHorizon");
                    if(!shader || !shader.isSupported) throw new FormatException("Backdrop shader unavailable");
                    operation=$"sky 1024x512 RGB24 / {frame.Pixels.Length} bytes";
                    draft.panorama=LandscapeTexture.Upload(1024,frame.Pixels);
                    operation="sky material";
                    beforePreview=RenderSettings.skybox;
                    draft.sky=new Material(shader);
                    draft.sky.SetTexture("_Panorama",draft.panorama);
                    draft.sky.SetFloat("_UsePanorama",1);
                    RenderSettings.skybox=draft.sky;
                    break;
                case 6:
                    var renderer=current.items[frame.Name].GetComponent<MeshRenderer>();
                    var prior=new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(prior);
                    oldPaint.Add(frame.Name,prior);
                    var props=new MaterialPropertyBlock();
                    var rgb=frame.Pixels;
                    Color tint=new Color32(rgb[0],rgb[1],rgb[2],255);
                    props.SetColor("_BaseColor",tint);
                    props.SetColor("_EmissionColor",tint*.23f);
                    props.SetTexture("_BaseMap",Texture2D.whiteTexture);
                    props.SetTexture("_EmissionMap",Texture2D.whiteTexture);
                    renderer.SetPropertyBlock(props);
                    break;
                case 5:
                    var item=current.items[frame.Name];
                    undo.Add(frame.Name,Pose(item));
                    Pose(item,frame.Pose);
                    break;
                case 3:
                    if(!stream.Editing)
                    {
#if UNITY_EDITOR_WIN || ((UNITY_ANDROID || UNITY_STANDALONE_WIN) && !UNITY_EDITOR)
                        if(current!=null)ResetEnvironment();
                        Conversation.Clear();
                        regions=draftRegions;
                        draftRegions=new();
#endif
                        current?.Release();
                        current=draft; draft=null;
                        current.root.name=sample!=null ? "Lantern Sound" : "Local world";
                    }
#if UNITY_EDITOR_WIN || ((UNITY_ANDROID || UNITY_STANDALONE_WIN) && !UNITY_EDITOR)
                    foreach(var id in oldGeometry.Keys)
                    {
                        ForgetRegions(id);
                        current.names.Remove(id);
                        current.components.Remove(id);
                    }
#endif
                    foreach(var old in oldGeometry.Values) { current.meshes.Remove(old); Destroy(old); }
                    oldGeometry.Clear();
                    oldPaint.Clear();
                    undo.Clear();
                    Revision++;
                    Debug.Log($"[Landscape] {(sample==null?"local":"replay")} / {Count} landmarks / revision {Revision} / commit {(Time.realtimeSinceStartupAsDouble-started)*1000:F0} ms");
                    Stop($"World revision {Revision} / {Count} items");
                    break;
            }
        }
        public void Cancel()
        {
#if UNITY_EDITOR_WIN || ((UNITY_ANDROID || UNITY_STANDALONE_WIN) && !UNITY_EDITOR)
            if(Reviewing || actions!=null) { EndActions(false,Reviewing?"Discarded":"Cancelled"); return; }
            if(rebuilding!=null) { RollbackRebuild("Cancelled"); return; }
            if(agentEditing) { EndFinish(false,"Cancelled"); return; }
#endif
            if(Busy) Stop("World preview cancelled");
        }
        public void ShowBackdrop() { if(HasSky) RenderSettings.skybox=current.sky; }
        void Stop(string status)
        {
            if(draft!=null)
            {
                if(draft.sky && RenderSettings.skybox==draft.sky) RenderSettings.skybox=beforePreview;
#if UNITY_EDITOR_WIN || ((UNITY_ANDROID || UNITY_STANDALONE_WIN) && !UNITY_EDITOR)
                draftRegions.Clear();
#endif
                draft.Release(); draft=null;
                current?.root.SetActive(true);
            }
            foreach(var pair in oldGeometry)
            {
                var filter=current.items[pair.Key].GetComponent<MeshFilter>();
                var replacement=filter.sharedMesh;
                filter.sharedMesh=pair.Value;
                current.meshes.Remove(replacement);
                Destroy(replacement);
            }
            oldGeometry.Clear();
            foreach(var pair in oldPaint)
                current.items[pair.Key].GetComponent<MeshRenderer>().SetPropertyBlock(pair.Value);
            oldPaint.Clear();
            foreach(var pair in undo) Pose(current.items[pair.Key],pair.Value);
            undo.Clear();
            sample?.Dispose(); sample=null;
            if(directory!=null)
            {
                try {File.Delete(Path.Combine(directory,"open"));}
                catch(IOException) {} catch(UnauthorizedAccessException) {}
                directory=null;
            }
            stream=null;
            Status=status;
        }
        Material beforePreview;
        void OnDisable() { ClearDisplay(); Cancel(); }
        void OnDestroy()
        {
            Cancel();
            if(current!=null && RenderSettings.skybox==current.sky) RenderSettings.skybox=previousSky;
#if UNITY_EDITOR_WIN || ((UNITY_ANDROID || UNITY_STANDALONE_WIN) && !UNITY_EDITOR)
            ResetEnvironment();
#endif
            current?.Release();
        }
    }
}
