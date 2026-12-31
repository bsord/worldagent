#if UNITY_EDITOR_WIN
using System;
using System.Collections;
using System.IO;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.SceneManagement;
namespace WorldCreation.Tests
{
    public sealed class LanternProof
    {
        const string root="Builds/Gallery/";
        const string token="Temp/GalleryLaunch.txt";
        static void Log(string msg)=>File.AppendAllText(root+"optics.txt",msg+"\n");
        [UnityTest] public IEnumerator Generate()
        {
            if(!File.Exists(token)||File.ReadAllText(token)!="running"||File.Exists(root+"optics.txt"))
                Assert.Ignore("One shot only");
            Directory.CreateDirectory(root);
            Log("start");
            var x=new GameObject("Showcase");
            var world=x.AddComponent<LakeOverlook>();
            var eye=new GameObject("Eye").AddComponent<Camera>();
            eye.transform.position=new Vector3(0,1.68f,-1.3f);
            eye.transform.LookAt(new Vector3(0,2.45f,-10.3f));
            eye.clearFlags=CameraClearFlags.Skybox;
            eye.fieldOfView=62;
            eye.allowHDR=true;
            eye.nearClipPlane=.05f;eye.farClipPlane=300;
            var rt=RenderTexture.GetTemporary(1536,864,24);
            eye.targetTexture=rt;
            var game=new GameObject("Watch").AddComponent<Camera>();game.transform.SetParent(eye.transform,false);game.CopyFrom(eye);game.targetTexture=null;
            var sun=new GameObject("Key").AddComponent<Light>();sun.type=LightType.Directional;
            sun.transform.rotation=Quaternion.Euler(45,-30,0);sun.intensity=.95f;sun.shadows=LightShadows.Soft;
            var deck=new GameObject("Floor").AddComponent<BoxCollider>();
            world.BindFloor(deck,null,eye.transform);
            string phase="kiln";var lines=new List<string>();
            
            world.CaptureImage=job=>{
                if(job.Input>0)File.WriteAllBytes(root+phase+".png",job.Png);
                Log($"{job.Spec.Name} seconds={job.Seconds:F2} tokens={job.Input}/{job.Output}");
            };
            void Save(string name)
            {
                var prev=RenderTexture.active;
                RenderTexture.active=rt;
                var image=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
                image.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
                image.Apply();
                File.WriteAllBytes(root+name+".png",image.EncodeToPNG());
                RenderTexture.active=prev;
                UnityEngine.Object.Destroy(image);
            }
            try{
                world.GallerySetting=true;
                world.Build(Resources.Load<Material>("WorldCreationLit"));
                double start=Time.realtimeSinceStartupAsDouble;
                while(world.Busy && Time.realtimeSinceStartupAsDouble-start<50)yield return null;
                Log("Baseline "+world.Count);
                Assert.AreEqual(229,world.Count);
                yield return world.Showcase();
                Assert.AreEqual(7,world.Revision,world.Status);
                IEnumerator Settle(){
                    for(int i=0;i<160 && world.Capturing;i++)yield return null;
                    yield return null; yield return null;
                    Log("Local reflection "+world.LocalReflection);
                }
                yield return Settle();
                Save("newshore");
                eye.transform.position=new Vector3(1.14f,1.53f,-3.4f);
                eye.transform.LookAt(new Vector3(2.25f,.81f,-4.62f));
                eye.fieldOfView=game.fieldOfView=51;
                lines.Clear();world.CaptureLine=lines.Add;
                string prompt="Create a luxurious 1.4m brass and dark carved stone garden lantern sculpture on the dock at [2250,133,-4620]. Footprint 0.94m. Realistic stacked Art Nouveau turned metal, flared base, thin raised polished trims, real hollow shell pierced by light, open cage with delicate posts and amber glowing central sphere with lamp [2500,85] shining on nearby floor. Use relief 75 stone and 20 bronze. Rich material contrasts. 14-19 precise parts, 4500 triangles maximum. No image calls. Keep all other objects.";
                start=Time.realtimeSinceStartupAsDouble;
                string path=root+"kiln.jsonl";
                if(File.Exists(path))Assert.IsTrue(world.ReplayDesign(File.ReadAllLines(path),null));
                else Assert.IsTrue(world.StartActions(prompt,new QuestOpenAI(new WindowsKeySlot(),agent:true),true));
                bool first=false;
                while(world.Busy && !world.Reviewing && Time.realtimeSinceStartupAsDouble-start<160){
                    if(!first && world.FirstActionSeconds>0){first=true;Log($"first {world.FirstActionSeconds:F2}s");}
                    yield return null;
                }
                if(!File.Exists(path))File.WriteAllLines(path,lines);
                Log($"Ready {world.CanKeep} partial {world.PartialPreview} records {lines.Count}");
                Assert.IsTrue(world.CanKeep);
                world.KeepActions();
                Log($"Committed {world.RequestSeconds:F2}s count {world.Count} triangles {world.SessionTriangles}");
                yield return Settle();
                var original=RenderSettings.customReflectionTexture;
                var lights=x.GetComponentsInChildren<Light>();
                var normals=new HashSet<Material>();
                foreach(var r in x.GetComponentsInChildren<MeshRenderer>())foreach(var m in r.sharedMaterials)
                    if(m && m.IsKeywordEnabled("_NORMALMAP"))normals.Add(m);
                Log($"Normal slots {normals.Count} lights {lights.Length}");
                var sky=(Texture)typeof(LakeOverlook).GetField("skyCube",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(world);
                RenderSettings.customReflectionTexture=sky;
                foreach(var l in lights)l.enabled=false;
                foreach(var m in normals)m.DisableKeyword("_NORMALMAP");
                yield return null;yield return null;
                Save("kilnbefore");
                RenderSettings.customReflectionTexture=original;
                foreach(var l in lights)l.enabled=true;
                foreach(var m in normals)m.EnableKeyword("_NORMALMAP");
                yield return null;yield return null;
                Save("kilnafter");
                Log("rendered");
            } finally {
                eye.targetTexture=null;RenderTexture.ReleaseTemporary(rt);
                foreach(var go in new[]{x,deck.gameObject,sun.gameObject,eye.gameObject})UnityEngine.Object.Destroy(go);
            }
        }
    }
}
#endif
