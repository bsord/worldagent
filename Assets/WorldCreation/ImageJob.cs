#if UNITY_EDITOR_WIN || ((UNITY_ANDROID || UNITY_STANDALONE_WIN) && !UNITY_EDITOR)
using System;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace WorldCreation
{
    // Fixed provider, no model-supplied endpoints or file names.
    internal sealed class ImageJob : IDisposable
    {
        internal const string Model="gpt-image-2.6-flare";
        [Serializable] sealed class Request
        {
            public string model=Model,prompt,size,quality="medium",output_format="png";
            public int n=1;
        }
        [Serializable] sealed class Item { public string b64_json=""; }
        [Serializable] sealed class Usage { public int input_tokens=0,output_tokens=0; }
        [Serializable] sealed class Result { public Item[] data=null;public Usage usage=null; }
        sealed class Body:DownloadHandlerScript
        {
            internal readonly MemoryStream buffer=new();
            internal Body():base(new byte[32768]){}
            protected override bool ReceiveData(byte[] data,int count)
            {
                if(data==null || count<0 || buffer.Length+count>8388608)return false;
                buffer.Write(data,0,count);
                return true;
            }
        }
        readonly double start=Time.realtimeSinceStartupAsDouble;
        readonly Body body;
        UnityWebRequest request;
        internal readonly WorldActions.Step Spec;
        internal Texture2D Image;
        internal bool Settled;
        internal double Seconds;
        internal int Input,Output;
        internal byte[] Png;
        internal ImageJob(WorldActions.Step spec,byte[] png){Spec=spec;Png=png;}
        internal ImageJob(WorldActions.Step spec,IKeySlot slot)
        {
            Spec=spec;
            string token=slot.Load();
            if(string.IsNullOrEmpty(token)||token.Length>512||Array.Exists(token.ToCharArray(),c=>c<'!'||c>'~'))
                throw new FormatException("Check private OpenAI key setup");
            bool sky=spec.Name=="sky";
            var payload=new Request {size=sky?"1536x768":"1024x1024",
                prompt=(sky?"Create a seamless full 360 by 180 degree equirectangular sky panorama. Eye-level horizon halfway up. Match left and right edges. Sparse poles. No close foreground, no borders, no typography. ":
                spec.Name=="panel" ? "Produce a detailed square architectural photograph edge-to-edge, no border, no text. ":
                spec.Name=="cutout" ? "Produce a photographic isolated asset on pure white (#ffffff), soft overcast illumination. No ground plane, scene, shadows, borders or text. ":
                "Produce a square edge-to-edge seamlessly repeating physically plausible albedo texture. Orthographic straight on, uniform illumination. No shadows, borders or text. ")+spec.Source};
            body=new Body();
            request=new UnityWebRequest("https://api.openai.com/v1/images/generations","POST",body,
                new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(payload))));
            request.redirectLimit=0;request.timeout=180;
            request.SetRequestHeader("Content-Type","application/json");
            request.SetRequestHeader("Authorization","Bearer "+token);
            try {request.SendWebRequest();}catch{Dispose();throw new FormatException("Image connection failed");}
        }
        internal bool Poll()
        {
            if(Settled)return true;
            if(request!=null)
            {
                if(!request.isDone)return false;
                if(request.result!=UnityWebRequest.Result.Success)throw new FormatException("Image HTTP "+request.responseCode);
                var json=Encoding.UTF8.GetString(body.buffer.GetBuffer(),0,(int)body.buffer.Length);
                // Keep multi-megabyte base64 outside Unity's native serialization buffer.
                const string field="\"b64_json\"";
                int key=json.IndexOf(field,StringComparison.Ordinal);
                int colon=key<0?-1:json.IndexOf(':',key+field.Length);
                int first=colon<0?-1:json.IndexOf('"',colon+1);
                int last=first<0?-1:json.IndexOf('"',first+1);
                if(first<0 || last<=first+1 || json.IndexOf(field,last,StringComparison.Ordinal)>=0)
                    throw new FormatException("Image envelope");
                var result=JsonUtility.FromJson<Result>(json.Substring(0,first+1)+"payload"+json.Substring(last));
                if(result?.data==null || result.data.Length!=1 || result.data[0]==null)throw new FormatException("Image response");
                Input=result.usage?.input_tokens??0;Output=result.usage?.output_tokens??0;
                if(result.data[0].b64_json!="payload")throw new FormatException("Image field");
                Png=Convert.FromBase64String(json.Substring(first+1,last-first-1).Replace("\\/","/"));
                request.Dispose();request=null;body.buffer.Dispose();
            }
            bool sky=Spec.Name=="sky";
            int width=sky?1536:1024,height=sky?768:1024;
            if(Png==null||Png.Length<32||Png.Length>6291456||BitConverter.ToString(Png,0,8)!="89-50-4E-47-0D-0A-1A-0A"||
                Png[16]!=0||Png[17]!=0||Png[18]*256+Png[19]!=width||Png[20]!=0||Png[21]!=0||Png[22]*256+Png[23]!=height)
                throw new FormatException("Unexpected PNG size");
            Image=new Texture2D(2,2,TextureFormat.RGBA32,true,false);
            if(!ImageConversion.LoadImage(Image,Png,!sky)||Image.width!=width||Image.height!=height)
                throw new FormatException("Unreadable PNG");
            Image.wrapModeU=TextureWrapMode.Repeat;Image.wrapModeV=sky?TextureWrapMode.Clamp:TextureWrapMode.Repeat;
            Image.filterMode=FilterMode.Trilinear;
            Seconds=Time.realtimeSinceStartupAsDouble-start;
            Settled=true;
            Debug.Log($"[World art] {Spec.Name} {Image.width}x{Image.height} {Seconds:F2}s input {Input} output {Output}");
            return true;
        }
        public void Dispose()
        {
            if(request!=null){if(!request.isDone)request.Abort();request.Dispose();request=null;}
            body?.buffer.Dispose();
            if(Image)UnityEngine.Object.Destroy(Image);
            Image=null;Png=null;
        }
    }
}
#endif
