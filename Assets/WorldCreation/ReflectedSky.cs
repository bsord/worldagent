#if UNITY_EDITOR_WIN || ((UNITY_ANDROID || UNITY_STANDALONE_WIN) && !UNITY_EDITOR)
using UnityEngine;
using UnityEngine.Rendering;
using System;
using System.Collections.Generic;

namespace WorldCreation
{
    public sealed partial class LakeOverlook
    {
        Texture2D waves;
        readonly Dictionary<MeshRenderer,Material> beforeWater=new();
        Cubemap skyCube;
        Texture oldReflection;
        DefaultReflectionMode oldMode;
        void Reflect(Texture2D image)
        {
            if(!image.isReadable)return;
            const int side=64;
            var map=new Cubemap(side,TextureFormat.RGBA32,true);
            var pixels=new Color32[side*side];
            int w=image.width>>2,h=image.height>>2;
            var src=image.GetPixels32(2);
            for(int i=0;i<6;i++)
            {
                for(int y=0;y<side;y++)for(int x=0;x<side;x++)
                {
                    float u=(x+.5f)*2/side-1,v=(y+.5f)*2/side-1;
                    var d=(i switch {
                        0=>new Vector3(1,-v,-u),1=>new Vector3(-1,-v,u),
                        2=>new Vector3(u,1,v),3=>new Vector3(u,-1,-v),
                        4=>new Vector3(u,-v,1),_=>new Vector3(-u,-v,-1)
                    }).normalized;
                    int a=(int)(w*(.5f-Mathf.Atan2(-d.z,-d.x)/(2*Mathf.PI)));
                    int b=(int)(h*(.5f+Mathf.Asin(d.y)/Mathf.PI));
                    pixels[x+y*side]=src[a%w+Mathf.Clamp(b,0,h-1)*w];
                }
                map.SetPixelData(pixels,0,(CubemapFace)i);
            }
            map.Apply(true,true);
            image.Apply(false,true);
            if(!skyCube){oldReflection=RenderSettings.customReflectionTexture;oldMode=RenderSettings.defaultReflectionMode;}
            else Destroy(skyCube);
            skyCube=map;
            RenderSettings.defaultReflectionMode=DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture=map;
        }

        void Water(MeshRenderer r, WorldActions.Step s)
        {
            if(r.sharedMaterials.Length!=1 || !current.panorama)throw new FormatException("Water needs a single surface and sky");
            var shader=Resources.Load<Shader>("WaterSurface");
            if(!shader || !shader.isSupported)throw new FormatException("Water shader unavailable");
            if(!waves)
            {
                const int n=128;
                var data=new Color32[n*n];
                for(int i=0;i<data.Length;i++)
                {
                    float x=i%n*(Mathf.PI*2/n),y=i/n*(Mathf.PI*2/n);
                    float a=Mathf.Cos(x*6+3*y+2*Mathf.Sin(4*y+x)),b=Mathf.Cos(13*y-5*x+Mathf.Sin(7*x));
                    float c=Mathf.Sin(21*x+17*y+1.5f*Mathf.Cos(11*x-3*y));
                    data[i]=new Color(.5f+.16f*a-.1f*b+.07f*c,.5f+.11f*a+.21f*b+.09f*c,0);
                }
                waves=new Texture2D(n,n,TextureFormat.RGBA32,true,true);
                waves.SetPixels32(data);waves.Apply(true,true);
            }
            var mat=new Material(shader);
            mat.SetTexture("_Panorama",current.panorama);
            mat.SetTexture("_Ripples",waves);
            mat.SetFloat("_Strength",s.Values[0]*.01f);
            mat.SetColor("_BaseColor",Rgb(s.Color));
            beforeWater.Add(r,r.sharedMaterial);
            InvalidateDisplay(r);
            r.sharedMaterial=mat;
        }

        void ResolveWater(bool commit)
        {
            foreach(var entry in beforeWater)
            {
                if(commit)
                {
                    if(current.finishes.Remove(entry.Value))Destroy(entry.Value);
                    current.finishes.Add(entry.Key.sharedMaterial);
                }
                else
                {
                    InvalidateDisplay(entry.Key);
                    Destroy(entry.Key.sharedMaterial);
                    entry.Key.sharedMaterial=entry.Value;
                }
            }
            beforeWater.Clear();
        }

        void ReleaseSky()
        {
            if(waves) Destroy(waves);
            if(skyCube)
            {
                if(RenderSettings.customReflectionTexture==skyCube)
                {
                    RenderSettings.customReflectionTexture=oldReflection;
                    RenderSettings.defaultReflectionMode=oldMode;
                }
                Destroy(skyCube);
            }
        }
    }
}
#endif
