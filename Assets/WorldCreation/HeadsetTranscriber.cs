#if UNITY_EDITOR_WIN || ((UNITY_ANDROID || UNITY_STANDALONE_WIN) && !UNITY_EDITOR) || QUEST_PROBE
using System;
using System.Collections;
using System.Text;
using UnityEngine.Networking;

namespace WorldCreation
{
    // Invoked on deliberate release after push-to-talk. No request on initialization.
    internal sealed class HeadsetTranscriber : ITranscriber
    {
        internal const string Model="gpt-4o-mini-transcribe";
        const string Endpoint="https://api.openai.com/v1/audio/transcriptions";
        readonly IKeySlot slot;
        internal HeadsetTranscriber(IKeySlot slot) { this.slot=slot; }

        sealed class Reply : DownloadHandlerScript
        {
            readonly byte[] body=new byte[65536];
            int used;
            internal Reply():base(new byte[8192]) {}
            protected override bool ReceiveData(byte[] data,int n)
            {
                if(data==null || n<0 || n>body.Length-used) return false;
                Buffer.BlockCopy(data,0,body,used,n);
                used+=n;
                return true;
            }
            internal string Text()
            {
                var json=MeshJson.Parse(new UTF8Encoding(false,true).GetString(body,0,used));
                if(!json.TryGetValue("text",out var v) || !(v is string text)) return null;
                return text.Replace('\n',' ').Replace('\r',' ').Replace('\t',' ').Trim();
            }
        }

        public IEnumerator Transcribe(byte[] wav,Action<string> complete,Action<string> fail)
        {
            byte[] payload=null;
            try
            {
                if(wav==null || wav.Length<44 || wav.Length>1152044)
                { fail("Invalid recording"); yield break; }
                string key=slot.Load();
                if(string.IsNullOrEmpty(key) || key.Length>512 || Array.Exists(key.ToCharArray(),c=>c<'!'||c>'~'))
                { fail("Set up your OpenAI key before uploading");yield break; }
                string boundary="QuestAudio"+Guid.NewGuid().ToString("N");
                byte[] start=Encoding.ASCII.GetBytes("--"+boundary+"\r\nContent-Disposition: form-data; name=\"model\"\r\n\r\n"+
                    Model+"\r\n--"+boundary+"\r\nContent-Disposition: form-data; name=\"response_format\"\r\n\r\njson\r\n--"+
                    boundary+"\r\nContent-Disposition: form-data; name=\"file\"; filename=\"speech.wav\"\r\nContent-Type: audio/wav\r\n\r\n");
                byte[] end=Encoding.ASCII.GetBytes("\r\n--"+boundary+"--\r\n");
                payload=new byte[start.Length+wav.Length+end.Length];
                start.CopyTo(payload,0);wav.CopyTo(payload,start.Length);end.CopyTo(payload,start.Length+wav.Length);
                var reply=new Reply();
                using var request=new UnityWebRequest(Endpoint,"POST",reply,new UploadHandlerRaw(payload));
                request.timeout=45;
                request.redirectLimit=0;
                request.SetRequestHeader("Authorization","Bearer "+key);
                request.SetRequestHeader("Content-Type","multipart/form-data; boundary="+boundary);
                yield return request.SendWebRequest();
                if(request.result!=UnityWebRequest.Result.Success)
                {
                    fail(request.responseCode==0?"Transcription connection failed":"Transcription failed / HTTP "+request.responseCode);
                    yield break;
                }
                string text=null;
                try { text=reply.Text(); }
                catch(FormatException) {}
                catch(DecoderFallbackException) {}
                if(string.IsNullOrWhiteSpace(text) || text.Length>600 || Array.Exists(text.ToCharArray(),char.IsControl))
                { fail("No usable speech / try a shorter recording"); yield break; }
                complete(text);
            }
            finally
            {
                if(wav!=null) Array.Clear(wav,0,wav.Length);
                if(payload!=null) Array.Clear(payload,0,payload.Length);
            }
        }
    }
}
#endif
