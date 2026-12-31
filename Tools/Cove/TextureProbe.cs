// Offline contract double. Compiled only into Landscape.exe, never into Unity.
using System;

namespace UnityEngine
{
    enum TextureFormat { RGB24 }
    enum TextureWrapMode { Repeat, Clamp }
    enum FilterMode { Trilinear }
    static class Object
    {
        public static void Destroy(Texture2D t) { t.destroyed=true; }
    }
    sealed class Texture2D
    {
        public TextureWrapMode wrapModeU, wrapModeV;
        public FilterMode filterMode;
        public static Texture2D last;
        public static bool failApply;
        public bool destroyed, applied;
        public byte[] levelZero;
        readonly int size;
        public Texture2D(int width,int height,TextureFormat format,bool mipChain,bool linear)
        {
            if(!mipChain || linear || height!=512 || format!=TextureFormat.RGB24) throw new Exception("Texture setup");
            size=width*height*3;
            last=this;
        }
        public void SetPixelData<T>(T[] data,int level)
        {
            if(level!=0 || data.Length!=size || typeof(T)!=typeof(byte)) throw new Exception("Incorrect mip payload");
            levelZero=(byte[])(object)data;
        }
        public void Apply(bool updateMipmaps,bool makeNoLongerReadable)
        {
            if(!updateMipmaps || !makeNoLongerReadable || levelZero==null) throw new Exception("Mip generation");
            if(failApply) throw new InvalidOperationException("Synthetic failure");
            applied=true;
        }
    }
}
