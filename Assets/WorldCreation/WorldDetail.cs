#if UNITY_EDITOR_WIN || ((UNITY_ANDROID || UNITY_STANDALONE_WIN) && !UNITY_EDITOR)
using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;


namespace WorldCreation
{
    public sealed partial class LakeOverlook
    {
        readonly Dictionary<Texture,RenderTexture> reliefCache=new();
        readonly Light[] pool=new Light[2];
        Material bake;
        static int Strength(string surface,int power)=>power>=0?power:surface switch {
            "wood"=>36,"stone" or "brick"=>65,"sand" or "grass"=>45,"metal"=>15,_=>0
        };
        void Relief(Material m,int strength)
        {
            if(strength<=0 || !(m.GetTexture("_BaseMap") is Texture2D source))return;
            if(!reliefCache.TryGetValue(source,out var map))
            {
                if(!bake)
                {
                    var shader=Resources.Load<Shader>("ReliefBake");
                    if(!shader || !shader.isSupported)return;
                    bake=new Material(shader);
                }
                int n=Math.Min(512,source.width);
                map=new RenderTexture(n,n,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear)
                    {name="Surface gradient",useMipMap=true,wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear};
                if(!map.Create()){Destroy(map);return;}
                var old=RenderTexture.active;
                // Strong parallel grooves on glossy materials alias at grazing angles.
                bake.SetFloat("_Slope",source.name=="Local metal"?.22f:1.35f);
                try{Graphics.Blit(source,map,bake);}
                finally{RenderTexture.active=old;}
                reliefCache.Add(source,map);
            }
            m.SetTexture("_BumpMap",map);
            m.SetFloat("_BumpScale",strength*.01f);
            m.EnableKeyword("_NORMALMAP");
        }

        // These are bounded unshadowed lights. Only rebuild the list on a committed change.
        void RefreshLighting()
        {
            var nearby=walker?walker.position:Vector3.zero;
            var candidates=new List<(float score,Vector3 position,Color tint,int[] lamp)>();
            foreach(var region in regions.Values)
            {
                if(region.lamp==null || !region.renderer || !region.mesh)continue;
                var vertices=region.mesh.vertices;
                var bounds=new Bounds(vertices[region.corners[0]],Vector3.zero);
                foreach(int k in region.corners)bounds.Encapsulate(vertices[k]);
                var point=region.renderer.transform.TransformPoint(bounds.center);
                var tint=region.renderer.sharedMaterials[region.index].GetColor("_BaseColor");
                candidates.Add((region.lamp[1]/(1+(point-nearby).sqrMagnitude),point,tint,region.lamp));
            }
            candidates.Sort((x,y)=>y.score.CompareTo(x.score));
            for(int i=0;i<pool.Length;i++)
            {
                if(i>=candidates.Count){if(pool[i])pool[i].enabled=false;continue;}
                if(!pool[i])
                {
                    var bulb=new GameObject("Local light");
                    bulb.transform.SetParent(transform,false);
                    pool[i]=bulb.AddComponent<Light>();
                    pool[i].type=LightType.Point;
                    pool[i].shadows=LightShadows.None;
                }
                var c=candidates[i];
                var lamp=pool[i];
                lamp.transform.position=c.position;
                lamp.range=c.lamp[0]*.001f;
                // Compress the authored light flux for a non-HDR mobile display.
                lamp.intensity=2.8f*c.lamp[1]/(c.lamp[1]+440f);
                lamp.color=c.tint;
                lamp.enabled=true;
            }
            QueueCapture();
        }

        void ReleaseDetail()
        {
            foreach(var lamp in pool)if(lamp)Destroy(lamp.gameObject);
            foreach(var map in reliefCache.Values)Destroy(map);
            reliefCache.Clear();
            if(bake)Destroy(bake);
            ClearCapture();
        }
    }
}
#endif
