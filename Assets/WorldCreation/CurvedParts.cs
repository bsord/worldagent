#if UNITY_EDITOR_WIN || (!UNITY_EDITOR && (UNITY_ANDROID || UNITY_STANDALONE_WIN)) || QUEST_PROBE
using System;
using System.Collections.Generic;

namespace WorldCreation
{
    // Compact parameters become one closed indexed mesh, in local millimetres.
    // UV splits happen later. Normals belong to corners so rims can stay sharp.
    internal sealed class CurvedParts
    {
        readonly Action<double,double,double> point;
        readonly Action<int,int,int> tri;
        readonly List<float> normals=new();
        int capStart=int.MaxValue,lipStart=int.MaxValue,lowerLip;
        internal sealed class Wrap
        {
            public float X,Z,Radius,Base;
            public void Apply(float[] uv,float[] xyz,int[] indices,float repeats)
            {
                double turns=Math.Max(1,Math.Round(2*Math.PI*Radius*repeats));
                var phase=new double[3];
                for(int i=0;i<indices.Length;i+=3)
                {
                    float y=xyz[3*indices[i]+1];
                    if(y==xyz[3*indices[i+1]+1] && y==xyz[3*indices[i+2]+1])continue; // planar cap
                    double min=1,max=0;
                    for(int j=0;j<3;j++)
                    {
                        int k=3*indices[i+j];
                        double u=.5+Math.Atan2(xyz[k+2]-Z,xyz[k]-X)/(2*Math.PI);
                        phase[j]=u;min=Math.Min(min,u);max=Math.Max(max,u);
                    }
                    for(int j=0;j<3;j++)
                    {
                        double u=phase[j];
                        if(max-min>.5 && u<.5)u++;
                        uv[2*(i+j)]=(float)(u*turns);
                        uv[2*(i+j)+1]=(xyz[3*indices[i+j]+1]-Base)*repeats;
                    }
                }
            }
        }
        internal Wrap Mapping;

        public CurvedParts(Action<double,double,double> point,Action<int,int,int> tri)
        { this.point=point;this.tri=tri; }
        static void Check(bool ok,string reason)
        { if(!ok)throw new FormatException(reason); }
        int Add(double x,double y,double z,double nx,double ny,double nz)
        {
            int index=normals.Count/3;
            Check(index<2002,"Curve budget - reduce segments or profile points");
            point(x,y,z);
            double length=Math.Sqrt(nx*nx+ny*ny+nz*nz);
            Check(length>0,"Invalid curve normal");
            normals.Add((float)(nx/length));normals.Add((float)(ny/length));normals.Add((float)(nz/length));
            return index;
        }
        public float[] CornerNormals(int[] indices)
        {
            var output=new float[indices.Length*3];
            // Cap triangles start with a centre point and have a distinct planar normal.
            for(int i=0;i<indices.Length;i++)
            {
                if(i>=lipStart){output[i*3+1]=i<lowerLip?1:-1;continue;}
                int first=indices[i-i%3];
                int src=3*(first>=capStart?first:indices[i]);
                for(int k=0;k<3;k++)output[3*i+k]=normals[src+k];
            }
            return output;
        }

        public void Ellipsoid(int[] a)
        {
            int n=a[6];
            Check(a[3]>0 && a[4]>0 && a[5]>0 && n>=12 && n<=64,"Ellipsoid radii or segments");
            int bands=n/2, prior=0;
            for(int i=0;i<=bands;i++)
            {
                double lat=Math.PI*(i/(double)bands-.5);
                bool pole=i==0 || i==bands;
                int start=normals.Count/3;
                for(int j=0;j<(pole?1:n);j++)
                {
                    double t=2*Math.PI*j/n;
                    double x=pole?0:Math.Cos(lat)*Math.Cos(t), y=Math.Sin(lat), z=pole?0:Math.Cos(lat)*Math.Sin(t);
                    Add(a[0]+a[3]*x,a[1]+a[4]*y,a[2]+a[5]*z,x/a[3],y/a[4],z/a[5]);
                }
                if(i>0)Join(prior,start,n,i==1,pole);
                prior=start;
            }
        }
        void Join(int lower,int upper,int n,bool bottomPoint,bool topPoint)
        {
            for(int i=0;i<n;i++)
            {
                int next=(i+1)%n;
                if(!bottomPoint)tri(lower+i,topPoint?upper:upper+i,lower+next);
                if(!topPoint)tri(bottomPoint?lower:lower+next,upper+i,upper+next);
            }
        }
        // Follow the outside wall upwards, the inside downwards, then join the rims.
        // The rims share topological vertices but have separate shading normals.
        internal void Shell(double x,double z,int n,int[][] rows)
        {
            Check(n>=12 && n<=96 && (long)n*rows.Length<=1000,"Shell budget: segments times rows <=1000");
            Mapping=new Wrap{X=(float)(x*.001),Z=(float)(z*.001),Base=rows[0][0]*.001f};
            for(int i=0;i<rows.Length;i++)
            {
                var row=rows[i];
                Check(row[1]>row[2] && row[2]>0 && (i==0 || row[0]>rows[i-1][0]),"Shell needs rising rows and outer > inner > 0");
                Mapping.Radius=Math.Max(Mapping.Radius,row[1]*.001f);
            }
            int last=rows.Length-1;
            for(int wall=1;wall<=2;wall++)
            for(int i=0;i<=last;i++)
            {
                int k=wall==1?i:last-i;
                var row=rows[k];
                int lo=Math.Max(0,k-1),hi=Math.Min(last,k+1);
                double sign=wall==1?1:-1;
                double rise=((double)rows[hi][0]-rows[lo][0])*sign;
                double slope=((double)rows[lo][wall]-rows[hi][wall])*sign;
                int start=normals.Count/3;
                for(int j=0;j<n;j++)
                {
                    double angle=2*Math.PI*j/n,c=Math.Cos(angle),s=Math.Sin(angle);
                    Add(x+c*row[wall],row[0],z+s*row[wall],rise*c,slope,rise*s);
                }
                if(i>0)Join(start-n,start,n,false,false);
            }
            lipStart=12*last*n;
            lowerLip=lipStart+6*n;
            Join(last*n,(last+1)*n,n,false,false);
            Join((2*last+1)*n,0,n,false,false);
        }

        public void Revolve(double x,double z,int n,double[] heights,double[] radii)
        {
            int last=heights.Length-1;
            Mapping=new Wrap {X=(float)(x/1000),Z=(float)(z/1000),Base=(float)(heights[0]/1000)};
            foreach(double radius in radii)Mapping.Radius=Math.Max(Mapping.Radius,(float)(radius/1000));
            Check(n>=4 && n<=96 && last>=1 && last<=31,"Curve segments or profile size");
            int prior=0;
            for(int i=0;i<=last;i++)
            {
                bool pole=radii[i]==0;
                Check(radii[i]>0 || pole && (i==0 || i==last),"Invalid profile radius");
                Check(i==0 || heights[i]>heights[i-1] && (radii[i-1]>0 || !pole),"Profile must rise");
                int lo=Math.Max(0,i-1),hi=Math.Min(last,i+1);
                double rise=heights[hi]-heights[lo],slope=radii[lo]-radii[hi];
                int start=normals.Count/3;
                if(pole) Add(x,heights[i],z,0,i==0?-1:1,0);
                else for(int j=0;j<n;j++)
                {
                    double t=2*Math.PI*j/n,dx=Math.Cos(t),dz=Math.Sin(t);
                    Add(x+radii[i]*dx,heights[i],z+radii[i]*dz,rise*dx,slope,rise*dz);
                }
                if(i>0)Join(prior,start,n,radii[i-1]==0,pole);
                prior=start;
            }
            capStart=normals.Count/3;
            void Cap(int row,int first,bool top)
            {
                if(radii[row]==0)return;
                int center=Add(x,heights[row],z,0,top?1:-1,0);
                for(int j=0;j<n;j++)
                {
                    int a=first+j,b=first+(j+1)%n;
                    tri(center,top?b:a,top?a:b);
                }
            }
            Cap(0,0,false);
            Cap(last,prior,true);
        }

        // Sample six welded grids around a smaller core. Project each offset onto
        // a sphere of radius r around its nearest core point. Flat faces, cylindrical
        // edge fillets and spherical corners meet with the same analytic normal.
        public void RoundedBox(int[] a)
        {
            int r=a[6],steps=a[7];
            Check(steps>=1 && steps<=8 && r>0,"Corner radius or subdivision count");
            var center=new double[3];var core=new double[3];var grid=new List<double>[3];
            for(int k=0;k<3;k++)
            {
                center[k]=((double)a[k]+a[k+3])*.5;
                core[k]=center[k]-a[k]-r;
                Check(core[k]>=0,"Radius exceeds half the narrowest dimension");
                var axis=grid[k]=new List<double>();
                for(int j=-steps;j<=steps;j++)
                {
                    double offset=r*Math.Tan(j*Math.PI/(4*steps));
                    if(j<=0)axis.Add(-core[k]+offset);
                    if(j>0 || j==0 && core[k]>0)axis.Add(core[k]+offset);
                }
            }
            var ids=new Dictionary<int,int>();
            var q=new int[3];var basePoint=new double[3];var delta=new double[3];
            int Vertex(int k,int side,int i,int j)
            {
                q[k]=side;q[(k+1)%3]=i;q[(k+2)%3]=j;
                int key=q[0]+32*(q[1]+32*q[2]);
                if(ids.TryGetValue(key,out int found))return found;
                double sum=0;
                for(int d=0;d<3;d++)
                {
                    double pos=grid[d][q[d]],nearest=Math.Min(core[d],Math.Max(-core[d],pos));
                    basePoint[d]=center[d]+nearest;
                    delta[d]=pos-nearest;
                    sum+=delta[d]*delta[d];
                }
                double scale=r/Math.Sqrt(sum);
                int index=Add(basePoint[0]+delta[0]*scale,basePoint[1]+delta[1]*scale,basePoint[2]+delta[2]*scale,
                    delta[0],delta[1],delta[2]);
                ids.Add(key,index);
                return index;
            }
            for(int k=0;k<3;k++)
            foreach(int side in new[]{0,grid[k].Count-1})
            for(int i=1;i<grid[(k+1)%3].Count;i++)
            for(int j=1;j<grid[(k+2)%3].Count;j++)
            {
                int a0=Vertex(k,side,i-1,j-1),b=Vertex(k,side,i,j-1),c=Vertex(k,side,i,j),d=Vertex(k,side,i-1,j);
                if(side==0){tri(a0,c,b);tri(a0,d,c);}
                else {tri(a0,b,c);tri(a0,c,d);}
            }
        }
    }
}
#endif
