#if UNITY_EDITOR_WIN || (!UNITY_EDITOR && (UNITY_ANDROID || UNITY_STANDALONE_WIN)) || QUEST_PROBE
using System;
using System.Collections.Generic;

namespace WorldCreation
{
    // Direct model output only. Existing accepted triangles are fixed constraints.
    // Never weld, drop, invent, or reorder triangles. MeshAssembly still validates the result.
    internal sealed class GeneratedWinding
    {
        readonly List<int> prefix = new List<int>();

        // At most 384 faces / 192 vertices in this adapter. Rebuild the adjacency
        // graph per batch so an edge can constrain faces in any arrival order.
        internal int Orient(int[] faces, int batch, Action<string> report)
        {
            int fixedCount = prefix.Count / 3;
            int count = fixedCount + faces.Length / 3;
            if (count>384 || faces.Length%3!=0 || Array.Exists(faces,i=>i<0 || i>=192))
                throw new FormatException("Unexpected winding input");
            var incidence = new Dictionary<int,List<int>>();
            var unique = new Dictionary<int,int>();
            int At(int f, int j) => f < fixedCount ? prefix[3*f+j%3] : faces[3*(f-fixedCount)+j%3];
            string Face(int f) => $"t{f}=[{At(f,0)},{At(f,1)},{At(f,2)}]";
            int Edge(int a,int b) => (Math.Min(a,b)<<8) | Math.Max(a,b);

            for (int f=0; f<count; f++)
            {
                int a=At(f,0), b=At(f,1), c=At(f,2);
                if (a==b || b==c || c==a)
                    throw new FormatException($"Degenerate face / seq {batch} {Face(f)}");
                int lo=Math.Min(a,Math.Min(b,c)), hi=Math.Max(a,Math.Max(b,c));
                int key=(lo<<16) | ((a+b+c-lo-hi)<<8) | hi;
                if (unique.TryGetValue(key,out int other))
                    throw new FormatException($"Duplicate face / seq {batch} {Face(f)} repeats {Face(other)}");
                unique.Add(key,f);
                for (int j=0;j<3;j++)
                {
                    a=At(f,j); b=At(f,j+1);
                    int edge=Edge(a,b);
                    if (!incidence.TryGetValue(edge,out var hits))
                        incidence.Add(edge,hits=new List<int>(2));
                    if (hits.Count==2)
                        throw new FormatException($"Non-manifold edge {a}-{b} / seq {batch} " +
                            $"{Face(f)} third use after {Face(hits[0]/3)} {Face(hits[1]/3)}");
                    hits.Add(3*f+j);
                }
            }

            // +1 preserves order, -1 reverses it. Adjacent faces using an edge
            // in the same direction need opposite signs. Solve before mutating.
            var sign=new int[count];
            var queue=new Queue<int>();
            var reason=new string[count];
            for (int f=0;f<fixedCount;f++) { sign[f]=1; queue.Enqueue(f); }
            int seed=fixedCount;
            while (true)
            {
                if (queue.Count==0)
                {
                    while (seed<count && sign[seed]!=0) seed++;
                    if (seed==count) break;
                    // An unanchored component keeps its first supplied triangle.
                    sign[seed]=1;
                    queue.Enqueue(seed);
                }
                int f=queue.Dequeue();
                for (int j=0;j<3;j++)
                {
                    int a=At(f,j), b=At(f,j+1);
                    var hits=incidence[Edge(a,b)];
                    if (hits.Count<2) continue;
                    int slot=hits[0]/3==f ? hits[1] : hits[0];
                    int g=slot/3;
                    int required=At(g,slot%3)==a ? -sign[f] : sign[f];
                    if (sign[g]!=0)
                    {
                        if (sign[g]!=required)
                            throw new FormatException($"Contradictory winding / seq {batch} edge {a}-{b} {Face(f)} {Face(g)}");
                        continue;
                    }
                    sign[g]=required;
                    if (required<0) reason[g]=$"edge {a}-{b} {Face(f)} {Face(g)}";
                    queue.Enqueue(g);
                }
            }
            int flipped=0;
            string first=null;
            for (int f=fixedCount;f<count;f++)
            {
                if (sign[f]>0) continue;
                int i=3*(f-fixedCount);
                int temp=faces[i+1];
                faces[i+1]=faces[i+2];
                faces[i+2]=temp;
                first ??= reason[f]+" -> "+Face(f);
                flipped++;
            }
            if (flipped>0) report?.Invoke($"seq {batch} flipped {flipped} / first {first}");
            prefix.AddRange(faces);
            return flipped;
        }
    }
}
#endif
