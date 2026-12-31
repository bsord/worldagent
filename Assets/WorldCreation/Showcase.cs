#if UNITY_EDITOR_WIN || ((UNITY_ANDROID || UNITY_STANDALONE_WIN) && !UNITY_EDITOR)
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace WorldCreation
{
    public sealed partial class LakeOverlook
    {
        // One-shot editor preview. The normal Game camera stays live until the user stops Play.
#if UNITY_EDITOR_WIN
        const string Flag="WorldCreation.Gallery";
        [UnityEditor.MenuItem("Tools/Lantern Sound/Explore saved world")]
        static void Explore()
        {
            if(UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode ||
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().path!="Assets/Scenes/WorldPrototype.unity")
            {
                Debug.LogWarning("Open WorldPrototype with Play off first.");
                return;
            }
            UnityEditor.SessionState.SetBool(Flag,true);
            UnityEditor.EditorApplication.EnterPlaymode();
        }
#endif
        internal void SelectSetting()
        {
#if UNITY_EDITOR_WIN
            GallerySetting=UnityEditor.SessionState.GetBool(Flag,false);
            UnityEditor.SessionState.EraseBool(Flag);
#elif UNITY_ANDROID
            GallerySetting=true;
#endif
        }
        internal void WatchShowcase(){if(GallerySetting)StartCoroutine(Showcase());}
        static byte[] Asset(string key)
        {
            var data=Resources.Load<TextAsset>("Gallery/"+key);
            if(!data) throw new FormatException("Showcase data missing");
            byte[] result=data.bytes;
            Resources.UnloadAsset(data);
            return result;
        }
        internal IEnumerator Showcase(Func<string,byte[]> assets=null, Action<string> trace=null)
        {
            while(Busy)yield return null;
            if(Revision!=1 || current==null)yield break;
            assets??=Asset;
            Dress(assets("bindings"),assets("foliage"),assets("stone"));
            foreach(string turn in new[]{"design","refinement","chalet","tower","site","panel","kiln"})
            {
                var lines=System.Text.Encoding.UTF8.GetString(assets(turn)).Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries);
                if(!ReplayDesign(lines,s=>new ImageJob(s,assets(turn switch {"design"=>s.Name,"refinement"=>"facade","chalet"=>"siding","tower"=>"masonry",_=>"interior"}))))yield break;
                while(Busy && !Reviewing)yield return null;
                trace?.Invoke(turn+" "+Status+" "+SessionTriangles);
                if(Reviewing && CanKeep && !PartialPreview) KeepActions();
                else { if(Busy)Cancel(); break; }
            }
            Conversation.Clear();
            if(Revision==8) { notice="";Status="World revision 8"; }
            Debug.Log($"[Gallery] revision {Revision} items {Count} triangles {SessionTriangles} slots {SessionDrawSlots}");
#if UNITY_ANDROID && !UNITY_EDITOR
            if(Revision>1)yield return FrameSample();
#endif
        }
#if UNITY_ANDROID && !UNITY_EDITOR
        IEnumerator FrameSample()
        {
            var displays=new List<XRDisplaySubsystem>();
            SubsystemManager.GetSubsystems(displays);
            var sample=new float[240];
            int n=0,gpuCount=0;
            float gpu=0,rate=0;
            int startDrops=-1,endDrops=-1;
            var display=displays.Find(x=>x.running);
            if(display!=null)
            {
                display.TryGetDisplayRefreshRate(out rate);
                if(display.TryGetDroppedFrameCount(out int total))startDrops=total;
            }
            while(n<sample.Length)
            {
                yield return null;
                if(!Application.isFocused)continue;
                sample[n++]=1000*Time.unscaledDeltaTime;
                if(display!=null && display.TryGetAppGPUTimeLastFrame(out float seconds) && seconds>0 && seconds<.1f)
                {gpu+=seconds;gpuCount++;}
            }
            if(display!=null && display.TryGetDroppedFrameCount(out int final))endDrops=final;
            Array.Sort(sample);
            Debug.Log($"[Gallery frames] refresh {rate:F1} median {sample[120]:F2} p95 {sample[227]:F2} GPU {(gpuCount==0?-1:1000*gpu/gpuCount):F2} drops {(startDrops<0||endDrops<0?-1:endDrops-startDrops)}");
        }
#endif
    }
}
#endif
