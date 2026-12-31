#if UNITY_EDITOR_WIN || ((UNITY_ANDROID || UNITY_STANDALONE_WIN) && !UNITY_EDITOR)
using System;
using System.Collections.Generic;
using UnityEngine;

namespace WorldCreation
{
    public sealed partial class LakeOverlook
    {
        [Serializable] sealed class Bindings
        {
            public string[] cards=null,banks=null;
        }
        // A material library is owned by the set. Deleting one instance must
        // never release the texture or material still referenced by its siblings.
        internal void Dress(byte[] bindings, byte[] cutout,byte[] rock)
        {
            var groups=JsonUtility.FromJson<Bindings>(System.Text.Encoding.UTF8.GetString(bindings));
            if(Busy || current==null)throw new InvalidOperationException("Setting not ready");
            Texture2D Image(byte[] png)
            {
                using var job=new ImageJob(new WorldActions.Step{Name="tile"},png);
                job.Poll();
                var result=job.Image;job.Image=null;
                current.library.Add(result);
                return result;
            }
            var shader=Resources.Load<Shader>("SceneCards");
            if(!shader || !shader.isSupported)throw new FormatException("No cutout shader");
            var canopy=new Material(shader);
            current.library.Add(canopy);
            canopy.SetTexture("_BaseMap",Image(cutout));
            var ground=new Material(current.lit);
            current.library.Add(ground);
            ground.SetTexture("_BaseMap",rock==null?current.textures.Get("stone"):Image(rock));
            ground.SetColor("_BaseColor",new Color(.78f,.83f,.81f));
            ground.DisableKeyword("_EMISSION");
            ground.SetFloat("_Smoothness",.16f);
            Relief(ground,72);
            foreach(var id in groups.cards)
            {
                var t=current.items[id];
                t.GetComponent<MeshRenderer>().sharedMaterial=canopy;
                current.names[id]="Spruce";
            }
            foreach(var id in groups.banks)
            {
                var t=current.items[id];
                var mesh=t.GetComponent<MeshFilter>().sharedMesh;
                var vertices=mesh.vertices;
                var normals=mesh.normals;
                var tex=new Vector2[vertices.Length];
                var sums=new Dictionary<Vector3,Vector3>();
                for(int j=0;j<vertices.Length;j++)
                {
                    var p=vertices[j];
                    var n=normals[j];
                    // Keep steep fractured rock faces sharp. Blend seams on gentle grades.
                    if(n.y>.32f)
                    {
                        sums.TryGetValue(p,out var total);
                        sums[p]=total+n;
                    }
                    tex[j]=.26f*(Mathf.Abs(n.y)>.48f?new Vector2(p.x,p.z):
                        new Vector2(Mathf.Abs(n.x)>Mathf.Abs(n.z)?p.z:p.x,p.y));
                }
                for(int i=0;i<vertices.Length;i++)if(normals[i].y>.32f)normals[i]=sums[vertices[i]].normalized;
                mesh.uv=tex;
                mesh.normals=normals;
                mesh.RecalculateTangents();
                t.GetComponent<MeshRenderer>().sharedMaterial=ground;
            }
        }
    }
}
#endif
