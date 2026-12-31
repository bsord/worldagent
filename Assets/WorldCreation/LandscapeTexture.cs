using System;
using UnityEngine;

namespace WorldCreation
{
    internal static class LandscapeTexture
    {
        internal static Texture2D Upload(int width, byte[] pixels)
        {
            if ((width != 512 && width != 1024) || pixels == null || pixels.Length != width*512*3)
                throw new FormatException("Invalid landscape RGB24 dimensions");

            var texture = new Texture2D(width,512,TextureFormat.RGB24,true,false);
            try
            {
                texture.wrapModeU=TextureWrapMode.Repeat;
                texture.wrapModeV=TextureWrapMode.Clamp;
                texture.filterMode=FilterMode.Trilinear;
                // LWS1 supplies only mip zero. LoadRawTextureData would require the full chain.
                texture.SetPixelData<byte>(pixels,0);
                texture.Apply(updateMipmaps:true,makeNoLongerReadable:true);
                return texture;
            }
            catch
            {
                UnityEngine.Object.Destroy(texture);
                throw;
            }
        }
    }
}
