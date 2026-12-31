using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace WorldCreation
{
    public interface ISceneProvider
    {
        IEnumerator Generate(SceneRequest request, Action<string> complete, Action<string> fail);
    }

    public interface ITranscriber
    {
        IEnumerator Transcribe(byte[] wav, Action<string> complete, Action<string> fail);
    }

    // Inject an expiring user session at runtime, never a model provider key.
    public sealed class HttpsWorldProvider : ISceneProvider, ITranscriber
    {
        readonly string origin;
        readonly Func<string> session;
        public HttpsWorldProvider(string baseUrl, Func<string> sessionToken)
        {
            var uri = new Uri(baseUrl, UriKind.Absolute);
            if (uri.Scheme != "https" || uri.UserInfo.Length + uri.Query.Length + uri.Fragment.Length != 0)
                throw new ArgumentException("HTTPS relay URL required");
            origin = uri.AbsoluteUri.TrimEnd('/');
            session = sessionToken ?? throw new ArgumentNullException(nameof(sessionToken));
        }

        public IEnumerator Generate(SceneRequest request, Action<string> complete, Action<string> fail) =>
            Post("/scene", Encoding.UTF8.GetBytes(JsonUtility.ToJson(request)), "application/json", 262144, complete, fail);

        public IEnumerator Transcribe(byte[] wav, Action<string> complete, Action<string> fail) =>
            Post("/speech", wav, "audio/wav", 4800, complete, fail);

        sealed class LimitedBody : DownloadHandlerScript
        {
            readonly MemoryStream buffer = new();
            readonly int limit;
            public LimitedBody(int max) : base(new byte[8192]) => limit = max;
            protected override bool ReceiveData(byte[] bytes, int count)
            {
                if (bytes == null || buffer.Length + count > limit) return false;
                buffer.Write(bytes, 0, count);
                return true;
            }
            public string ReadText() => Encoding.UTF8.GetString(buffer.ToArray());
        }

        IEnumerator Post(string route, byte[] body, string type, int limit, Action<string> done, Action<string> fail)
        {
            string token = session();
            if (string.IsNullOrWhiteSpace(token)) { fail("Relay sign-in needed"); yield break; }
            var response = new LimitedBody(limit);
            using var req = new UnityWebRequest(origin+route, "POST", response, new UploadHandlerRaw(body));
            req.timeout = 60;
            req.redirectLimit = 0;
            req.SetRequestHeader("Content-Type", type);
            req.SetRequestHeader("Authorization", "Bearer " + token);
            yield return req.SendWebRequest();
            if (req.result == UnityWebRequest.Result.Success) done(response.ReadText());
            else fail($"Relay failed ({req.responseCode})");
        }
    }

    public static class VoiceWav
    {
        public static byte[] Encode(float[] samples, int rate, int channels)
        {
            if (rate < 8000 || rate > 48000 || channels < 1 || channels > 8 || samples.Length == 0 ||
                samples.Length % channels != 0 || samples.Length/channels > rate*12)
                throw new FormatException("Unsupported recording");
            using var data = new MemoryStream();
            using var writer = new BinaryWriter(data);
            int bytes = samples.Length/channels*2;
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36+bytes);
            writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16); writer.Write((short)1); writer.Write((short)1);
            writer.Write(rate); writer.Write(rate*2);
            writer.Write((short)2); writer.Write((short)16);
            writer.Write(Encoding.ASCII.GetBytes("data")); writer.Write(bytes);
            for (int i=0; i<samples.Length; i+=channels)
            {
                float sum = 0;
                for (int c=0; c<channels; c++) sum += samples[i+c];
                writer.Write((short)(Math.Max(-1, Math.Min(1,sum/channels))*32767));
            }
            return data.ToArray();
        }
    }
}

