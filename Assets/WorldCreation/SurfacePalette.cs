using System;

namespace WorldCreation
{
    // Shared by the plan reader, streaming adapters and local renderer. No asset paths.
    internal static class SurfacePalette
    {
        public const string Names = "plain, stone, wood, grass, sand, brick, metal";
        public static string Validate(string name) => name switch {
            "plain" or "stone" or "wood" or "grass" or "sand" or "brick" or "metal" => name,
            _ => throw new FormatException("Unknown surface. Use " + Names)
        };

        // Older streams omit the tag. Match whole words only, never use user text as an asset ID.
        public static string Infer(string prompt)
        {
            foreach (string word in prompt.ToLowerInvariant().Split(' ','.',',','-','/','\n','\t','!','?'))
                switch (word)
                {
                    case "rocky": case "stone": case "rock": case "granite": case "slate": return "stone";
                    case "wooden": case "wood": case "oak": case "timber": return "wood";
                    case "grassy": case "grass": case "moss": return "grass";
                    case "sand": case "sandy": return "sand";
                    case "brick": case "bricks": return "brick";
                    case "metal": case "metallic": case "steel": case "iron": return "metal";
                }
            return "plain";
        }

        // Project each triangle onto its largest signed area plane, without normalizing
        // to transient mesh bounds. U and V are measured in repeating local-space tiles.
        public static float[] Project(float[] points, int[] faces, float repeats=3)
        {
            var uv = new float[faces.Length*2];
            for (int i=0; i<faces.Length; i+=3)
            {
                int a=3*faces[i], b=3*faces[i+1], c=3*faces[i+2];
                float Area(int u,int v) => Math.Abs((points[b+u]-points[a+u])*(points[c+v]-points[a+v])
                    -(points[b+v]-points[a+v])*(points[c+u]-points[a+u]));
                float xy=Area(0,1), xz=Area(0,2), zy=Area(2,1);
                int s=zy>xy && zy>xz ? 2 : 0, t=xz>xy && xz>=zy ? 2 : 1;
                for (int j=i;j<i+3;j++)
                {
                    uv[2*j]=points[3*faces[j]+s]*repeats;
                    uv[2*j+1]=points[3*faces[j]+t]*repeats;
                }
            }
            return uv;
        }

        public const int Size=128;
        static double Noise(int x,int y,int n)
        {
            int cell=Size/n, a=x/cell, b=y/cell;
            double u=x%cell/(double)cell, v=y%cell/(double)cell;
            u=u*u*(3-2*u); v=v*v*(3-2*v);
            double Hash(int i,int j)
            {
                unchecked {
                    uint h=(uint)((i%n)*15731+(j%n)*789221+n*31);
                    h=(h^61)^(h>>16); h*=9; h^=h>>4; h*=0x27d4eb2d; h^=h>>15;
                    return (h&65535)/65535.0-.5;
                }
            }
            return (Hash(a,b)*(1-u)+Hash(a+1,b)*u)*(1-v)+(Hash(a,b+1)*(1-u)+Hash(a+1,b+1)*u)*v;
        }

        // Periodic value noise, grain and staggered courses. Packed RGB in sRGB space.
        public static int[] Tile(string name)
        {
            Validate(name);
            var pixels=new int[Size*Size];
            for (int y=0;y<Size;y++)
            for (int x=0;x<Size;x++)
            {
                double broad=Noise(x,y,4), fine=Noise(x,y,16), grit=Noise(x,y,128);
                double wave=2*Math.PI*y/Size;
                int Mix(int rgb,double light)
                {
                    int Channel(int value) => Math.Max(0, Math.Min(255,(int)((value&255)*light)));
                    return Channel(rgb>>16)<<16 | Channel(rgb>>8)<<8 | Channel(rgb);
                }
                int row=y/16, offset=(x+row*16)%32;
                pixels[y*Size+x]=name switch {
                    "stone" => Mix(0x999799,1+.43*broad+.28*fine+.18*grit-
                        (Math.Abs(broad+.22*fine+.09*grit)<.022 ? .19 : 0)),
                    "wood" => Mix(0xc18149,1+.29*broad+.12*grit+.14*Math.Sin(12*wave+6*broad+fine)
                        -.18*Math.Pow(.5+.5*Math.Cos(31*wave+12*broad),5)),
                    "brick" => y%16<2 || offset<2 ? Mix(0xd2c4af,1+.11*grit) :
                        Mix(0xbb6245,1+.3*Noise(x-offset+8,y-y%16,8)+.15*fine+.2*grit),
                    "metal" => Mix(0xbac7ce,1+.18*Noise(0,y,128)+.10*grit+.08*Math.Sin(2*wave)),
                    "grass" => Mix(0x79924a,1+.39*broad+.38*fine+.51*grit),
                    "sand" => Mix(0xe4c28a,1+.18*grit+.09*fine+.06*Math.Sin(6*wave+4*broad)),
                    _ => 0xffffff
                };
            }
            return pixels;
        }
    }
}
