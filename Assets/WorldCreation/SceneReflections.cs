#if UNITY_EDITOR_WIN || ((UNITY_ANDROID || UNITY_STANDALONE_WIN) && !UNITY_EDITOR)
using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace WorldCreation
{
    public sealed partial class LakeOverlook
    {
        const int Resolution=64;
        RenderTexture front,back,faceBuffer,flipped;
        Camera capture;
        double refreshAt,captureStarted;
        float worstSubmit;
        int face=-1;
        internal bool LocalReflection=>front && RenderSettings.customReflectionTexture==front;
        internal bool Capturing=>face>=0;
        static readonly Vector3[] axes={Vector3.right,Vector3.left,Vector3.up,Vector3.down,Vector3.forward,Vector3.back};

        void QueueCapture()
        {
            if(!skyCube || SystemInfo.copyTextureSupport==CopyTextureSupport.None)return;
            refreshAt=Time.realtimeSinceStartupAsDouble+.25;
            face=0;
        }
        RenderTexture Buffer(bool cube,int depth)
        {
            var rt=new RenderTexture(Resolution,Resolution,depth,RenderTextureFormat.ARGB32){
                name="Local environment",dimension=cube?TextureDimension.Cube:TextureDimension.Tex2D,
                useMipMap=cube,autoGenerateMips=false,filterMode=FilterMode.Trilinear};
            if(!rt.Create()){Destroy(rt);throw new InvalidOperationException();}
            return rt;
        }
        // Only committed meshes, no UI, passthrough, transcripts or headset view.
        // One face per frame, with scratch storage isolated from the last complete map.
        void SampleReflection()
        {
            if(face<0 || Busy || current==null || !current.root || Time.realtimeSinceStartupAsDouble<refreshAt)return;
            var previous=RenderTexture.active;
            try
            {
                if(!capture)
                {
                    var go=new GameObject("Offline reflection");
                    go.transform.SetParent(transform,false);
                    capture=go.AddComponent<Camera>();capture.enabled=false;
                    capture.stereoTargetEye=StereoTargetEyeMask.None;
                    var data=go.AddComponent<UniversalAdditionalCameraData>();
                    data.allowXRRendering=false;data.renderShadows=false;data.renderPostProcessing=false;
                    capture.fieldOfView=90;capture.aspect=1;
                    capture.nearClipPlane=.07f;capture.farClipPlane=180;
                    capture.clearFlags=CameraClearFlags.Skybox;
                    capture.allowHDR=false;capture.allowMSAA=false;
                    capture.cullingMask=1<<30;
                    faceBuffer=Buffer(false,24);flipped=Buffer(false,0);
                }
                if(!back)back=Buffer(true,0);
                if(face==0)
                {
                    captureStarted=Time.realtimeSinceStartupAsDouble;
                    worstSubmit=0;
                    capture.transform.position=deck?deck.transform.TransformPoint(deck.center)+Vector3.up*1.4f:Vector3.up*1.5f;
                }
                double began=Time.realtimeSinceStartupAsDouble;
                capture.transform.rotation=Quaternion.LookRotation(axes[face],face==2?Vector3.back:face==3?Vector3.forward:Vector3.up);
                var request=new UniversalRenderPipeline.SingleCameraRequest{destination=faceBuffer};
                if(!RenderPipeline.SupportsRenderRequest(capture,request))throw new NotSupportedException();
                // Scope the capture layer strictly to this synchronous render.
                var objects=current.root.GetComponentsInChildren<MeshRenderer>();
                var layers=new int[objects.Length];
                int count=0;
                var surface=floor?.Root;
                int prior=surface?surface.layer:0;
                try
                {
                    foreach(var obj in objects){layers[count++]=obj.gameObject.layer;obj.gameObject.layer=30;}
                    if(surface)surface.layer=30;
                    RenderPipeline.SubmitRenderRequest(capture,request);
                }
                finally
                {
                    if(surface)surface.layer=prior;
                    for(int i=0;i<count;i++)objects[i].gameObject.layer=layers[i];
                }
                Graphics.Blit(faceBuffer,flipped,new Vector2(1,-1),new Vector2(0,1));
                Graphics.CopyTexture(flipped,0,0,back,face,0);
                worstSubmit=Math.Max(worstSubmit,(float)((Time.realtimeSinceStartupAsDouble-began)*1000));
                if(++face!=6)return;
                back.GenerateMips();
                RenderSettings.customReflectionTexture=back;
                (front,back)=(back,front);
                face=-1;
                Debug.Log($"[Local reflection] 6 faces total {(Time.realtimeSinceStartupAsDouble-captureStarted)*1000:F1} ms peak submit {worstSubmit:F2} ms");
            }
            catch(Exception e)
            {
                Debug.LogWarning("[Local reflection] fallback "+e.GetType().Name);
                ClearCapture();
            }
            finally{RenderTexture.active=previous;}
        }
        void ClearCapture()
        {
            face=-1;
            if(front && RenderSettings.customReflectionTexture==front)RenderSettings.customReflectionTexture=skyCube;
            foreach(var rt in new[]{front,back,faceBuffer,flipped})if(rt)Destroy(rt);
            if(capture)Destroy(capture.gameObject);
        }
    }
}
#endif
