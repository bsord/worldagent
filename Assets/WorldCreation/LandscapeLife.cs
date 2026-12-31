#if UNITY_EDITOR_WIN || ((UNITY_ANDROID || UNITY_STANDALONE_WIN) && !UNITY_EDITOR)
using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace WorldCreation
{
    // Looping motion, particles, flickering lights and synthesized sound attached to entities.
    // Attachments live beside the editable hierarchy so entity meshes, children and deletion stay untouched.
    public sealed partial class LakeOverlook
    {
        sealed class Attachment
        {
            internal LifeSpec Spec;
            internal Transform Owner;
            internal MeshRenderer Body;
            internal GameObject Go;
            internal Vector3 Local;
            internal Light Light;
            internal float Brightness,Seed;
            internal AudioSource Audio;
            internal AudioClip Clip;
            internal Task<float[]> Pending;
            internal MeshCollider Ground;
            internal double NextPlay;
        }
        sealed class Motion
        {
            internal LifeSpec Spec;
            internal Transform T;
            internal Vector3 Pos;
            internal Quaternion Rot;
        }
        readonly Dictionary<string,LifeSpec> lifeSpecs=new();
        readonly Dictionary<string,Attachment> life=new();
        readonly Dictionary<string,Motion> motions=new();
        readonly Dictionary<string,LifeSpec> lifeUndo=new();
        readonly List<string> lifeDead=new();
        Transform lifeRoot;
        Material haze,ember;
        bool resting=true;
        float liveSince;
        internal int LifeCount=>lifeSpecs.Count;
        internal IEnumerable<string> LifeKeys=>lifeSpecs.Keys;

        Transform LifeOwner(string id)
        {
            if(id=="@world") return null;
            if(current.items.TryGetValue(id,out var t)) return t;
            if(pendingBuilds.TryGetValue(id,out var b)) return b.Filter.transform;
            throw new FormatException("Unknown entity ID");
        }

        string LifeInfo()
        {
            if(lifeSpecs.Count==0) return "";
            var sb=new System.Text.StringBuilder("Attachments (owner kind slot / summary):\n");
            foreach(var spec in lifeSpecs.Values)
                sb.AppendLine(spec.Owner+" "+spec.Kind+" "+spec.Slot+" / "+spec.Brief);
            return sb.ToString();
        }

        void PreviewLife(LifeSpec spec)
        {
            var owner=LifeOwner(spec.Owner);
            if(!spec.Remove)
            {
                int limit=spec.Kind switch {"emit"=>12,"glow"=>6,"sound"=>12,"walk"=>24,_=>48};
                if(lifeSpecs.Values.Count(s=>s.Kind==spec.Kind && s.Key!=spec.Key)>=limit)
                    throw new FormatException("Too many "+spec.Kind+" attachments");
            }
            else if(!lifeSpecs.ContainsKey(spec.Key)) throw new FormatException("No such attachment");
            if(!lifeUndo.ContainsKey(spec.Key)) lifeUndo.Add(spec.Key,lifeSpecs.TryGetValue(spec.Key,out var old)?old:null);
            ApplyLife(spec,owner);
        }

        void FinishLife(bool commit)
        {
            if(!commit)
                foreach(var pair in lifeUndo)
                {
                    var old=pair.Value;
                    Transform owner=null;
                    if(old==null || (old.Owner!="@world" && !current.items.TryGetValue(old.Owner,out owner))) RemoveLife(pair.Key);
                    else ApplyLife(old,owner);
                }
            lifeUndo.Clear();
        }

        void RemoveLife(string key)
        {
            if(!lifeSpecs.TryGetValue(key,out var spec)) return;
            lifeSpecs.Remove(key);
            if(spec.Kind=="animate") { motions.Remove(spec.Owner); return; }
            if(!life.TryGetValue(key,out var a)) return;
            life.Remove(key);
            if(a.Go) { a.Go.SetActive(false); Destroy(a.Go); }
            if(a.Clip) Destroy(a.Clip);
        }

        void ApplyLife(LifeSpec spec,Transform owner)
        {
            RemoveLife(spec.Key);
            if(spec.Remove) return;
            if(spec.Kind=="animate")
            {
                motions[spec.Owner]=new Motion {Spec=spec,T=owner,Pos=owner.localPosition,Rot=owner.localRotation};
                lifeSpecs[spec.Key]=spec;
                return;
            }
            if(!lifeRoot)
            {
                lifeRoot=new GameObject("World life").transform;
                lifeRoot.SetParent(transform,false);
            }
            var go=new GameObject(spec.Key);
            go.transform.SetParent(lifeRoot,false);
            var a=new Attachment {Spec=spec,Owner=owner,Go=go,Local=Delta(spec.At),Body=owner?owner.GetComponent<MeshRenderer>():null};
            try
            {
                if(spec.Kind=="walk") BuildGround(a);
                else if(spec.Kind=="emit") BuildEmitter(a);
                else if(spec.Kind=="glow") BuildGlow(a);
                else BuildSound(a);
            }
            catch { Destroy(go); throw; }
            life[spec.Key]=a;
            lifeSpecs[spec.Key]=spec;
            Place(a);
        }

        // A walkable entity gets a collider twin that the headset teleport ray can land on.
        // filterSelectionByHitNormal keeps walls and undersides from being valid landing spots.
        void BuildGround(Attachment a)
        {
            if(!a.Owner) throw new FormatException("walk needs an entity");
            a.Go.SetActive(false);
            a.Ground=a.Go.AddComponent<MeshCollider>();
            a.Ground.sharedMesh=a.Owner.GetComponent<MeshFilter>().sharedMesh;
            var area=a.Go.AddComponent<TeleportationArea>();
            area.interactionLayers=int.MinValue; // Existing XRI teleport layer 31, same as the dock.
            area.matchDirectionalInput=true;
            area.filterSelectionByHitNormal=true;
            a.Go.SetActive(true);
        }

        static void Place(Attachment a)
        {
            if(a.Ground)
            {
                var mesh=a.Owner.GetComponent<MeshFilter>().sharedMesh;
                if(a.Ground.sharedMesh!=mesh) a.Ground.sharedMesh=mesh;
                a.Go.transform.localScale=a.Owner.lossyScale;
            }
            if(a.Owner) a.Go.transform.SetPositionAndRotation(a.Owner.TransformPoint(a.Local),a.Owner.rotation);
            else a.Go.transform.position=a.Local;
        }

        Material ParticleMaterial(bool additive)
        {
            if(additive ? ember : haze) return additive ? ember : haze;
            var shader=Resources.Load<Shader>("WorldParticle");
            if(!shader || !shader.isSupported) throw new FormatException("Particle shader unavailable");
            var m=new Material(shader) {name=additive?"World embers":"World haze"};
            m.SetFloat("_Dst",additive?1:10);
            if(additive) ember=m; else haze=m;
            return m;
        }

        void BuildEmitter(Attachment a)
        {
            var s=a.Spec;
            var material=ParticleMaterial(s.Glow);
            a.Go.SetActive(false);
            var ps=a.Go.AddComponent<ParticleSystem>();
            var main=ps.main;
            main.loop=true;
            main.playOnAwake=true;
            main.prewarm=true;
            main.duration=5;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.startLifetime=new ParticleSystem.MinMaxCurve(s.Life[0]*.001f,s.Life[1]*.001f);
            main.startSpeed=new ParticleSystem.MinMaxCurve(s.Speed[0]*.001f,s.Speed[1]*.001f);
            main.startSize=s.Size[0]*.001f;
            main.startColor=Color.white;
            main.gravityModifier=s.Gravity*.01f;
            main.maxParticles=Mathf.Clamp(Mathf.CeilToInt(s.Rate*s.Life[1]*.001f)+8,8,400);
            var emission=ps.emission;
            emission.rateOverTime=s.Rate;
            var shape=ps.shape;
            shape.shapeType=ParticleSystemShapeType.Cone;
            shape.angle=s.Spread;
            shape.radius=Mathf.Max(.005f,s.Area*.0005f);
            shape.radiusThickness=1;
            shape.rotation=Quaternion.LookRotation(new Vector3(s.Dir[0],s.Dir[1],s.Dir[2]).normalized).eulerAngles;
            var tint=ps.colorOverLifetime;
            tint.enabled=true;
            var gradient=new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(Rgb(s.Colors[0]),0),new GradientColorKey(Rgb(s.Colors[1]),1)},
                new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(s.Alpha[0]*.01f,.12f),new GradientAlphaKey(s.Alpha[1]*.01f,1)});
            tint.color=gradient;
            var size=ps.sizeOverLifetime;
            size.enabled=true;
            size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,1,1,(float)s.Size[1]/s.Size[0]));
            var renderer=a.Go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            a.Go.SetActive(true);
        }

        void BuildGlow(Attachment a)
        {
            var s=a.Spec;
            a.Light=a.Go.AddComponent<Light>();
            a.Light.type=LightType.Point;
            a.Light.shadows=LightShadows.None;
            a.Light.range=s.Range*.001f;
            a.Light.color=Rgb(s.Rgb);
            // Same display compression as lamps on surfaces.
            a.Brightness=a.Light.intensity=2.8f*s.Lumens/(s.Lumens+440f);
            a.Seed=(s.Key.GetHashCode()&1023)*.37f;
        }

        void BuildSound(Attachment a)
        {
            var s=a.Spec;
            if(!FindAnyObjectByType<AudioListener>() && walker) walker.gameObject.AddComponent<AudioListener>();
            a.Audio=a.Go.AddComponent<AudioSource>();
            a.Audio.playOnAwake=false;
            a.Audio.loop=s.Every==null;
            a.Audio.volume=s.Volume*.01f;
            a.Audio.spatialBlend=a.Owner?1:0;
            a.Audio.rolloffMode=AudioRolloffMode.Linear;
            a.Audio.minDistance=Mathf.Max(.3f,s.Range*.0001f);
            a.Audio.maxDistance=s.Range*.001f;
            a.Audio.dopplerLevel=0;
            a.Audio.spread=70;
            a.Pending=Task.Run(()=>WorldSynth.Render(s));
        }

        // Entities return to their rest pose for the whole of an edit, so snapshots, moves and undo
        // always work on authored positions. Motion resumes from zero offset when the edit ends.
        void RestLife()
        {
            if(resting) return;
            resting=true;
            foreach(var m in motions.Values)
                if(m.T) { m.T.localPosition=m.Pos; m.T.localRotation=m.Rot; }
        }

        void TickLife()
        {
            if(lifeSpecs.Count==0) { resting=Busy; return; }
            if(Busy) RestLife();
            else
            {
                if(resting)
                {
                    foreach(var m in motions.Values)
                        if(m.T) { m.Pos=m.T.localPosition; m.Rot=m.T.localRotation; }
                    liveSince=Time.time;
                    resting=false;
                }
                float t=Time.time-liveSince;
                foreach(var pair in motions)
                {
                    if(!pair.Value.T) lifeDead.Add(pair.Value.Spec.Key);
                    else Animate(pair.Value,t);
                }
            }
            double now=Time.realtimeSinceStartupAsDouble;
            foreach(var pair in life)
            {
                var a=pair.Value;
                if(a.Spec.Owner!="@world" && !a.Owner) { lifeDead.Add(pair.Key); continue; }
                bool show=!a.Owner || (a.Owner.gameObject.activeInHierarchy && (!a.Body || a.Body.enabled));
                if(a.Go.activeSelf!=show) a.Go.SetActive(show);
                if(!show) continue;
                Place(a);
                if(a.Light && a.Spec.Flicker>0)
                {
                    float f=a.Spec.Flicker*.01f;
                    float n=Mathf.PerlinNoise(Time.time*7.3f,a.Seed)*.65f+Mathf.PerlinNoise(Time.time*23f,a.Seed+9)*.35f;
                    a.Light.intensity=a.Brightness*(1-f*.75f*(1-n));
                }
                if(!a.Audio) continue;
                if(a.Pending!=null)
                {
                    if(!a.Pending.IsCompleted) continue;
                    var task=a.Pending;
                    a.Pending=null;
                    if(task.IsFaulted || task.Result==null || task.Result.Length==0)
                    {
                        Debug.LogWarning("[World life] sound synthesis failed / "+pair.Key);
                        continue;
                    }
                    a.Clip=AudioClip.Create(pair.Key,task.Result.Length,1,WorldSynth.Rate,false);
                    a.Clip.SetData(task.Result,0);
                    a.Audio.clip=a.Clip;
                    a.NextPlay=now+UnityEngine.Random.Range(.2f,1.5f);
                }
                if(!a.Clip || a.Audio.isPlaying) continue;
                if(a.Spec.Every==null) a.Audio.Play();
                else if(now>=a.NextPlay)
                {
                    a.Audio.pitch=UnityEngine.Random.Range(.96f,1.04f);
                    a.Audio.Play();
                    a.NextPlay=now+a.Clip.length+UnityEngine.Random.Range(a.Spec.Every[0],a.Spec.Every[1])*.001;
                }
            }
            if(lifeDead.Count==0) return;
            foreach(string key in lifeDead) RemoveLife(key);
            lifeDead.Clear();
        }

        static Vector3 Spline(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float f)=>
            .5f*(2*b+(c-a)*f+(2*a-5*b+4*c-d)*f*f+(3*b-a-3*c+d)*f*f*f);

        static Vector3 PathPoint(int[] v,float u)
        {
            int count=(v.Length-1)/3+1;
            Vector3 P(int i)
            {
                i=((i%count)+count)%count;
                return i==0 ? Vector3.zero : new Vector3(v[i*3-2],v[i*3-1],v[i*3])*.001f;
            }
            float x=Mathf.Repeat(u,1)*count;
            int k=Mathf.FloorToInt(x);
            return Spline(P(k-1),P(k),P(k+1),P(k+2),x-k);
        }

        static void Animate(Motion m,float t)
        {
            var offset=Vector3.zero;
            var local=Quaternion.identity;
            float heading=0;
            const float Turn=2*Mathf.PI;
            foreach(var move in m.Spec.Moves)
            {
                var v=move.V;
                switch(move.Kind)
                {
                    case "bob": offset.y+=v[0]*.001f*Mathf.Sin(Turn*t*1000/v[1]); break;
                    case "sway":
                        float w=Turn*t*1000/v[1];
                        local*=Quaternion.Euler(v[0]*Mathf.Sin(w),0,v[0]*.6f*Mathf.Sin(w*.83f));
                        break;
                    case "spin":
                        local*=Quaternion.AngleAxis(v[0]*t,move.Axis==0?Vector3.right:move.Axis==1?Vector3.up:Vector3.forward);
                        break;
                    case "swing": offset+=new Vector3(v[0],v[1],v[2])*.001f*Mathf.Sin(Turn*t*1000/v[3]); break;
                    case "orbit":
                        var center=new Vector3(v[0],0,v[1])*.001f;
                        if(m.T.parent) center=m.T.parent.InverseTransformPoint(center);
                        var arm=m.Pos-center;
                        arm.y=0;
                        float degrees=360*t*1000/v[2];
                        offset+=Quaternion.AngleAxis(degrees,Vector3.up)*arm-arm+Vector3.up*(v[3]*.001f*Mathf.Sin(degrees*Mathf.Deg2Rad));
                        heading+=degrees;
                        break;
                    case "path":
                        float u=t*1000/v[0];
                        offset+=PathPoint(v,u);
                        var ahead=PathPoint(v,u+.004f)-PathPoint(v,u);
                        var first=PathPoint(v,.004f);
                        if(ahead.x*ahead.x+ahead.z*ahead.z>1e-10f && first.x*first.x+first.z*first.z>1e-10f)
                            heading+=Mathf.DeltaAngle(Mathf.Atan2(first.x,first.z)*Mathf.Rad2Deg,Mathf.Atan2(ahead.x,ahead.z)*Mathf.Rad2Deg);
                        break;
                }
            }
            m.T.localPosition=m.Pos+offset;
            m.T.localRotation=Quaternion.AngleAxis(heading,Vector3.up)*m.Rot*local;
        }

#if UNITY_EDITOR_WIN
        // Development entry points for the editor command bridge. Same request path as the panels.
        public bool AskFromEditor(string prompt)=>StartActions(prompt,new QuestOpenAI(new WindowsKeySlot(),agent:true),true);
        public string PointFromEditor(float u,float v,bool whole=false)
        {
            var eye=Camera.allCameras.Where(c=>c.enabled && c.targetTexture==null).OrderByDescending(c=>c.depth).FirstOrDefault();
            return eye?(Point(eye.ViewportPointToRay(new Vector3(u,v,0)),whole:whole)??"miss")+" / pointing "+PointingLabel+" / "+PointingInfo():"no camera";
        }
        public string SketchFromEditor(float[] uv)
        {
            var eye=Camera.allCameras.Where(c=>c.enabled && c.targetTexture==null).OrderByDescending(c=>c.depth).FirstOrDefault();
            if(!eye) return "no camera";
            for(int i=0;i+1<uv.Length;i+=2)
                for(int k=0;k<12 && i+3<uv.Length;k++)
                    SketchTo(eye.ViewportPointToRay(new Vector3(Mathf.Lerp(uv[i],uv[i+2],k/12f),Mathf.Lerp(uv[i+1],uv[i+3],k/12f),0)));
            EndStroke();
            return SketchCount+" strokes";
        }
        public string LibraryReport=>ShelfInfo();
        public string PlaceFromEditor(string key,float u,float v)
        {
            var eye=Camera.allCameras.Where(c=>c.enabled && c.targetTexture==null).OrderByDescending(c=>c.depth).FirstOrDefault();
            return eye?PlaceFromLibrary(key,eye.ViewportPointToRay(new Vector3(u,v,0)))??"placed":"no camera";
        }
        public string EditorReport=>$"revision {Revision} items {Count} life {LifeCount} busy {Busy} reviewing {Reviewing} partial {PartialPreview} canKeep {CanKeep} / {Status} / answer: {LatestAnswer} / first {FirstActionSeconds:F1}s total {RequestSeconds:F1}s / {string.Join(", ",lifeSpecs.Values.Select(s=>s.Key+" ("+s.Brief+")"))}";
#endif

        void ClearLife()
        {
            foreach(string key in lifeSpecs.Keys.ToArray()) RemoveLife(key);
            lifeSpecs.Clear(); life.Clear(); motions.Clear(); lifeUndo.Clear();
            if(lifeRoot) Destroy(lifeRoot.gameObject);
            if(haze) Destroy(haze);
            if(ember) Destroy(ember);
            resting=true;
        }
    }
}
#endif
