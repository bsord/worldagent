using System;

namespace WorldCreation
{
    // A single non-interactive, antialiased glass capsule. Generated once, no custom
    // shader or per-eye render target. The level bars are a recording timer animation.
    internal static class VoiceGlass
    {
        internal const int Width=720, Height=176;
        static float Clamp(float t)=>t<0?0:t>1?1:t;
        internal static byte[] Paint()
        {
            var rgba=new byte[Width*Height*4];
            int i=0;
            for(int y=0;y<Height;y++)
            for(int x=0;x<Width;x++)
            {
                float u=x-360, v=y-88;
                float dx=Math.Max(Math.Abs(u)-272,0);
                float d=(float)Math.Sqrt(dx*dx+v*v)-73;
                float distance=(float)Math.Sqrt((x-88)*(x-88)+v*v);
                float glass=Clamp(.5f-d);
                float rim=Clamp(1.8f-Math.Abs(d+1))*(.45f+v*.003f);
                float halo=Clamp(1-distance/215);
                float glow=halo*halo;
                float ring=Clamp(1.7f-Math.Abs(distance-48));
                float core=Clamp(46-distance);
                float light=Clamp(.5f+v/145);
                float accent=ring*.7f+core*.12f+glow*.23f;
                rgba[i++]=(byte)((7+light*6+rim*93+accent*46)*glass);
                rgba[i++]=(byte)((18+light*17+rim*140+accent*155)*glass);
                rgba[i++]=(byte)((34+light*20+rim*155+accent*140)*glass);
                rgba[i++]=(byte)(240*glass+(1-glass)*74*Clamp(1-d/14));
            }
            return rgba;
        }
    }
}
