#if UNITY_EDITOR_WIN || ((UNITY_ANDROID || UNITY_STANDALONE_WIN) && !UNITY_EDITOR)
using UnityEngine;
using UnityEngine.Rendering;
using System;
using System.Collections.Generic;
using System.Linq;

namespace WorldCreation
{
    public sealed partial class LakeOverlook
    {
        BoxCollider deck;
        BoxCollider[] rails;
        Transform walker;
        int[] footprint={-5000,-5000,5000,0};
        sealed class Flooring
        {
            internal GameObject Root;
            internal Mesh Mesh;
            internal Material Material;
            internal int[] Area;
            internal string Finish;
            internal int Relief;
            internal void Release()
            {
                Root.SetActive(false);
                UnityEngine.Object.Destroy(Root);
                UnityEngine.Object.Destroy(Mesh);
                UnityEngine.Object.Destroy(Material);
            }
        }
        Flooring floor,nextFloor;
        Light sun;
        sealed class LightState
        {
            readonly Quaternion rotation;
            readonly float intensity;
            readonly Color color,ambient;
            readonly AmbientMode mode;
            public LightState(Light light)
            {
                rotation=light.transform.rotation; intensity=light.intensity;color=light.color;
                mode=RenderSettings.ambientMode;ambient=RenderSettings.ambientLight;
            }
            public void Restore(Light light)
            {
                if(light){light.transform.rotation=rotation;light.intensity=intensity;light.color=color;}
                RenderSettings.ambientMode=mode;RenderSettings.ambientLight=ambient;
            }
        }
        LightState initialLight,priorLight;
        Texture2D nextSky;
        PanoramaArt art;
        IEnumerator<int> painting;
        Material previousBackground;

        internal void BindFloor(BoxCollider support,BoxCollider[] edges,Transform camera)
        {
            deck=support; rails=edges; walker=camera;
        }
        string EnvironmentInfo()
        {
            string info=deck && walker ? $"Walking floor [{string.Join(",",footprint)}] at Y 130 mm, walker {XYZ(walker.position)}, spawn 0,130,-1000. {floor?.Finish}":"No walkable floor binding.";
            return info+" Sky panorama and directional light are separate from landmark IDs.\n";
        }
        bool Supports(int[] v)
        {
            if(!deck || !walker)return false;
            var p=walker.position;
            bool Inside(double x,double z)=>x>=v[0]+450d && x<=v[2]-450d && z>=v[1]+450d && z<=v[3]-450d;
            return Inside(0,-1000) && Inside(p.x*1000,p.z*1000) &&
                v[0]>=-WorldHalfSize.x*1000 && v[2]<=WorldHalfSize.x*1000 &&
                v[1]>=-WorldHalfSize.z*1000 && v[3]<=WorldHalfSize.z*1000;
        }
        void SetFootprint(int[] v)
        {
            footprint=v;
            if(!deck)return;
            float x0=v[0]*.001f,x1=v[2]*.001f,z0=v[1]*.001f,z1=v[3]*.001f;
            float cx=(x0+x1)/2,cz=(z0+z1)/2,w=x1-x0,d=z1-z0;
            deck.center=new Vector3(cx,.065f,cz);
            deck.size=new Vector3(w,.13f,d);
            if(rails?.Length!=4)return;
            void Edge(int i,float x,float z,float width,float depth)
            {
                rails[i].transform.localPosition=new Vector3(x,0,z);
                rails[i].size=new Vector3(width,2.4f,depth);
            }
            Edge(0,x0-.1f,cz,.2f,d);Edge(1,x1+.1f,cz,.2f,d);
            Edge(2,cx,z1+.1f,w,.2f);Edge(3,cx,z0-.1f,w,.2f);
        }

        static Color Rgb(string hex)
        {
            ColorUtility.TryParseHtmlString("#"+hex,out Color color);return color;
        }

        void EnvironmentPreview(WorldActions.Step s)
        {
            int[] v=s.Values;
            if(s.Op=="floor")
            {
                if(!Supports(v))throw new FormatException("Keep player and spawn inside walking surface and within world");
                var tile=current.textures.Get(s.Name);
                var go=new GameObject("Walkable surface");
                go.transform.SetParent(transform,false);
                float x0=v[0]*.001f,x1=v[2]*.001f,z0=v[1]*.001f,z1=v[3]*.001f;
                var mesh=new Mesh();
                var mat=new Material(current.lit);
                nextFloor=new Flooring{Relief=Strength(s.Name,-1),Root=go,Mesh=mesh,Material=mat,Area=v,Finish=s.Name+" "+s.Color};
                mesh.vertices=new[]{new Vector3(x0,.133f,z0),new Vector3(x0,.133f,z1),new Vector3(x1,.133f,z1),new Vector3(x1,.133f,z0)};
                mesh.uv=new[]{new Vector2(x0,z0),new Vector2(x0,z1),new Vector2(x1,z1),new Vector2(x1,z0)};
                mesh.triangles=new[]{0,1,2,0,2,3};mesh.RecalculateNormals();
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                mat.SetTexture("_BaseMap",tile);
                mat.SetColor("_BaseColor",Rgb(s.Color));
                Physical(mat,s.Name,Rgb(s.Color),null);
                go.AddComponent<MeshRenderer>().sharedMaterial=mat;
                // Keep collision and the actual walking surface paired until commit.
                go.SetActive(false);
            }
            else if(s.Op=="lighting")
            {
                if(!sun)sun=FindObjectsByType<Light>(FindObjectsSortMode.None).FirstOrDefault(
                    l=>l.type==LightType.Directional && l.isActiveAndEnabled && l.gameObject.scene==gameObject.scene);
                if(!sun)throw new FormatException("Scene needs a directional light");
                priorLight=new LightState(sun);initialLight??=priorLight;
                sun.transform.rotation=Quaternion.Euler(v[1],v[0],0);
                sun.intensity=v[2]*.01f;sun.color=Rgb(s.Name);
                RenderSettings.ambientMode=AmbientMode.Flat;
                RenderSettings.ambientLight=Rgb(s.Color);
            }
            else
            {
                if(!current.sky)throw new FormatException("No sky material");
                art=s.Sky;
                painting=art.Paint().GetEnumerator();
            }
        }
        bool PaintNext()
        {
            if(painting==null)return false;
            double limit=Time.realtimeSinceStartupAsDouble+.0015;
            while(painting.MoveNext())
                if(Time.realtimeSinceStartupAsDouble>=limit)return true;
            painting.Dispose();painting=null;
            nextSky=LandscapeTexture.Upload(1024,art.Pixels);
            art=null;
            previousBackground=RenderSettings.skybox;
            current.sky.SetTexture("_Panorama",nextSky);
            RenderSettings.skybox=current.sky;
            return true;
        }
        void FinishEnvironment(bool commit)
        {
            painting?.Dispose();painting=null;art=null;
            ResolveWater(commit);
            if(nextSky)
            {
                if(commit)
                {
                    Destroy(current.panorama);current.panorama=nextSky;
                    foreach(var mat in current.finishes)
                        if(mat && mat.HasProperty("_Panorama"))mat.SetTexture("_Panorama",current.panorama);
                    Reflect(nextSky);
                }
                else {current.sky.SetTexture("_Panorama",current.panorama);RenderSettings.skybox=previousBackground;Destroy(nextSky);}
                nextSky=null;
            }
            if(!commit)priorLight?.Restore(sun);
            priorLight=null;
            if(nextFloor!=null)
            {
                if(commit)
                {
                    floor?.Release();floor=nextFloor;
                    floor.Mesh.RecalculateTangents();
                    Relief(floor.Material,floor.Relief);
                    SetFootprint(floor.Area);
                    floor.Root.SetActive(true);
                }
                else nextFloor.Release();
                nextFloor=null;
            }
        }
        void ResetEnvironment()
        {
            ReleaseDetail();
            ReleaseSky();
            ClearLife();
            ClearPointing();
            ClearSketch();
            floor?.Release();floor=null;
            SetFootprint(new[]{-5000,-5000,5000,0});
            initialLight?.Restore(sun);initialLight=null;
            foreach(var tile in tiles)if(tile)Destroy(tile);
            tiles.Clear();
        }
    }
}
#endif
