using System.Collections.Generic;
using UnityEngine;

namespace WorldCreation
{
    // Owned by the stage or the landscape, never mutate the shared URP resource.
    internal sealed class SurfaceLibrary
    {
        readonly Dictionary<string,Texture2D> tiles = new();

        public Texture2D Get(string name)
        {
            if (tiles.TryGetValue(name, out var existing)) return existing;
            var rgb = SurfacePalette.Tile(name);
            var pixels = new Color32[rgb.Length];
            for (int i=0; i<pixels.Length; i++)
                pixels[i] = new Color32((byte)(rgb[i]>>16),(byte)(rgb[i]>>8),(byte)rgb[i],255);
            var tile = new Texture2D(SurfacePalette.Size,SurfacePalette.Size,TextureFormat.RGBA32,true,false)
            {
                name="Local "+name, wrapMode=TextureWrapMode.Repeat, filterMode=FilterMode.Trilinear, anisoLevel=4
            };
            tile.SetPixels32(pixels);
            tile.Apply(true,true);
            tiles.Add(name,tile);
            return tile;
        }

        public void Bind(Renderer renderer,string name,Color tint,bool generated)
        {
            var props = new MaterialPropertyBlock();
            props.SetColor("_BaseColor",tint);
            if (name!="plain")
            {
                var tile=Get(name);
                props.SetTexture("_BaseMap",tile);
                bool metal=name=="metal";
                props.SetFloat("_Smoothness",metal ? .65f : name=="wood" ? .32f : .14f);
                props.SetFloat("_Metallic",metal ? .72f : 0);
                if (generated) props.SetTexture("_EmissionMap",tile);
            }
            if (generated) props.SetColor("_EmissionColor",tint*.42f);
            renderer.SetPropertyBlock(props);
        }

        public void Release()
        {
            foreach (var texture in tiles.Values) Object.Destroy(texture);
            tiles.Clear();
        }
    }
}
