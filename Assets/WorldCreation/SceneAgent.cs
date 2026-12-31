#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
#define LINK_CAPTURE
#endif
using System;
using System.Collections;
using UnityEngine;

namespace WorldCreation
{
    public sealed class SceneAgent : MonoBehaviour
    {
        ISceneProvider provider;
        IMeshSource incremental;
        int demoSerial;
        ITranscriber speech;
        Coroutine job;
        IEnumerator inFlight;
        int generation;
        public ModelStage Stage { get; private set; }
        public string Status { get; private set; } = "No provider connected";
        public string Transcript { get; private set; } = "";
        public bool Busy { get; private set; }
        public bool Recording { get; private set; }
        public bool Ready => provider != null || incremental != null;
        LocalMeshServer local;
        public int LocalPort => local?.Port ?? 0;

#if LINK_CAPTURE
        public void ToggleLocal()
        {
            if (local != null) { Cancel(); return; }
            StartLocal(null);
        }

        string pendingDraft;
        double shareUntil;
        const string ReviewLocal = "F8 again to share draft with local apps";
        public void ShareDraft(string draft)
        {
            if (local != null || Busy || Recording || AwaitingMic) return;
            if (pendingDraft != draft || Time.realtimeSinceStartupAsDouble >= shareUntil)
            {
                pendingDraft = draft;
                shareUntil = Time.realtimeSinceStartupAsDouble + 8;
                Status = ReviewLocal;
                return;
            }
            pendingDraft = null;
            try { StartLocal(new DraftOffer(draft, Stage.Revision)); }
            catch (FormatException) { Status = "Type a short description first (1-600)"; }
        }

        void StartLocal(DraftOffer offer)
        {
            pendingDraft = null;
            if (Busy || Recording || AwaitingMic) return;
            try
            {
                local = new LocalMeshServer(Stage, Time.realtimeSinceStartupAsDouble, offer);
                Stage.Cancel();
                Busy = true;
                Status = "Waiting for local producer";
            }
            catch (Exception) { Cancel(); Status = "Local input unavailable"; }
        }
#endif

        public void Initialize(Camera view, Material material)
        {
            Stage = gameObject.AddComponent<ModelStage>();
            Stage.Initialize(view, material);
        }

        public void Connect(ISceneProvider models, ITranscriber transcriber)
        {
            Cancel();
            incremental = null;
            provider = models;
            speech = transcriber;
            Status = Ready ? "Ready" : "No provider connected";
        }

        public void ConnectIncremental(IMeshSource source, ITranscriber transcriber)
        {
            Connect(null, transcriber);
            incremental = source;
            if (Ready) Status = "Streaming provider ready";
        }

        public void Demo(bool wrapped)
        {
            if (Busy || Recording || AwaitingMic) return;
            StartStream(StreamDemos.Create(wrapped, ++demoSerial), "Offline surface demo",
                wrapped ? .03 : .05);
        }

        public void DemoTerrain()
        {
            if (Busy || Recording || AwaitingMic) return;
            StartStream(TerrainDemo.Create(++demoSerial), "Offline terrain demo", .12, true);
        }

#if LINK_CAPTURE || (UNITY_ANDROID && !UNITY_EDITOR)
        internal void SubmitPaid(string description)
        {
            if (Busy || Recording || AwaitingMic) return;
            if (string.IsNullOrWhiteSpace(description) || description.Length > 600)
            { Status = "Type 1-600 characters"; return; }
#if LINK_CAPTURE
            var slot = new WindowsKeySlot();
#else
            var slot = new AndroidKeySlot();
#endif
            Debug.Log("[OpenAI] User submitted / " + QuestOpenAI.Model + " / cap " + QuestOpenAI.Cap);
            StartStream(new QuestMesh(description,new QuestOpenAI(slot)), description, 0);
        }
#endif
        void StartStream(IMeshSource source, string description, double interval, bool flatShading = false)
        {
            try
            {
                double started = Time.realtimeSinceStartupAsDouble;
                var snapshot = Stage.BeginStream(description, flatShading);
                Status = "Waiting for first patch";
                Run(Consume(source, snapshot, started, interval));
            }
            catch (FormatException e) { Fail(e.Message); }
        }

        IEnumerator Consume(IMeshSource source, SceneRequest request, double started, double interval)
        {
            double first = 0, last = started, next = started;
            int count = 0;
            using var chunks = source.Open(request);
            while (true)
            {
                double now = Time.realtimeSinceStartupAsDouble;
                double initial = 45;
#if LINK_CAPTURE
                if (source is QuestMesh) initial = QuestOpenAI.Timeout;
#endif
                if (now-last > (count == 0 ? initial : 10) || now-started > initial+15) throw new FormatException("Stream timeout");
                if (now >= next)
                {
                    if (!chunks.MoveNext()) throw new FormatException("Missing final chunk");
                    var patch = chunks.Current;
                    if (patch != null)
                    {
                        Stage.Push(patch);
                        last = Time.realtimeSinceStartupAsDouble;
                        if (++count == 1) first = (last-started)*1000;
                        if (patch.final)
                        {
                            Transcript = "";
                            Status = $"Mesh {first:F1} ms first / {(last-started)*1000:F0} ms done";
                            yield break;
                        }
                        Status = $"Patch {count}   /   {Stage.StreamVertices} vertices";
                        next = last + interval;
                    }
                }
                yield return null;
            }
        }

        public void Submit(string description)
        {
            if (Busy || Recording || AwaitingMic) return;
            if (!Ready) { Status = "Connect a provider first"; return; }
            if (incremental != null) { StartStream(incremental, description, 0); return; }
            try
            {
                var snapshot = Stage.Begin(description);
                Status = "Waiting for model";
                int current = ++generation;
                Run(provider.Generate(snapshot, plan => { if (current == generation) Apply(plan); },
                    error => { if (current == generation) Fail(error); }));
            }
            catch (FormatException e) { Fail(e.Message); }
            catch (Exception) { Fail("Provider unavailable"); }
        }

        public void SendTranscript()
        {
            if (string.IsNullOrWhiteSpace(Transcript)) { Status = "Record a request first"; return; }
            Submit(Transcript);
        }

        // A labelled offline asset import. This never interprets a request.
        public void ImportExample()
        {
            if (Busy || Recording || AwaitingMic) return;
            var asset = Resources.Load<TextAsset>("Sculpture");
            if (!asset) { Status = "Example missing"; return; }
            try
            {
                var s = Stage.Begin("Offline Blender import");
                Apply($"world {s.requestId} {s.revision}\n{asset.text.Trim()}\ncommit");
            }
            catch (FormatException e) { Fail(e.Message); }
        }

        void Apply(string plan)
        {
            if (plan != null && plan.Contains("\nclarify\n"))
            {
                Fail("Please specify the model or edit");
                return;
            }
            try { Stage.Apply(plan); Status = "Applied"; Transcript = ""; }
            catch (FormatException e) { Fail(e.Message); }
        }

        public void AdjustFocus(string operation, string amount)
        {
            if (Busy || Recording || AwaitingMic || Stage.Focus.Length == 0) return;
            try
            {
                var s = Stage.Begin("Manual adjustment");
                Apply($"world {s.requestId} {s.revision}\n{operation} {s.focus} {amount}\ncommit");
            }
            catch (FormatException e) { Fail(e.Message); }
        }

#if UNITY_EDITOR
        // Explicit, development-only file exchange. No file watcher or external process.
        public void Exchange(string draft, bool load)
        {
            if (Busy || Recording || AwaitingMic) return;
            try
            {
                string folder = System.IO.Path.Combine(Application.dataPath, "..", "WorldExchange");
                if (load)
                {
                    var file = new System.IO.FileInfo(System.IO.Path.Combine(folder, "response.txt"));
                    if (!file.Exists || file.Length > 262144) throw new FormatException("Missing or large response");
                    Apply(System.IO.File.ReadAllText(file.FullName));
                    return;
                }
                var request = Stage.Begin(draft);
                System.IO.Directory.CreateDirectory(folder);
                System.IO.File.WriteAllText(System.IO.Path.Combine(folder, "request.json"), JsonUtility.ToJson(request, true));
                Status = "WorldExchange/request.json saved";
            }
            catch (FormatException e) { Status = e.Message; }
            catch (System.IO.IOException) { Status = "File exchange unavailable"; }
            catch (UnauthorizedAccessException) { Status = "File access denied"; }
        }
#endif

        void Fail(string message)
        {
            Stage.Cancel();
            Status = message;
            Debug.LogWarning("[World creation] " + message);
        }

        void Run(IEnumerator action)
        {
            Busy = true;
            inFlight = action;
            job = StartCoroutine(Wait(action));
        }

        IEnumerator Wait(IEnumerator action)
        {
            try
            {
                while (true)
                {
                    bool more;
                    try { more = action.MoveNext(); }
                    catch (FormatException e) { Fail(e.Message); break; }
                    catch (Exception) { Fail("Provider unavailable"); break; }
                    if (!more) break;
                    yield return action.Current;
                }
            }
            finally
            {
                if (inFlight == action) ReleaseRequest();
            }
        }

        void ReleaseRequest()
        {
            var action = inFlight;
            inFlight = null;
            Busy = false;
            (action as IDisposable)?.Dispose();
        }

        public void Cancel()
        {
#if LINK_CAPTURE
            pendingDraft = null;
#endif
            generation++;
            local?.Dispose();
            local = null;
            if (job != null && Busy) StopCoroutine(job);
            job = null;
            ReleaseRequest();
            if (Stage) Stage.Cancel();
            StopCapture();
            DiscardClip();
            Transcript = "";
            Status = "Cancelled";
        }

        string device;
        public bool AwaitingMic => !Recording && !string.IsNullOrEmpty(device);
        internal void UseSpeech(ITranscriber source) { speech=source; }
        internal void SetDraft(string value) { Transcript=value; Status=value.Length==0?"Ready":"Speech ready"; }


        byte[] pendingClip;
        public bool HasClip => pendingClip != null;
        void DiscardClip()
        {
            if (HasClip) Array.Clear(pendingClip,0,pendingClip.Length);
            pendingClip=null;
        }
        internal void UploadClip()
        {
#if LINK_CAPTURE || (UNITY_ANDROID && !UNITY_EDITOR)
            if (!HasClip || Busy || Recording || speech==null) return;
            var wav=pendingClip;
            pendingClip=null;
            Status="Transcribing with OpenAI";
            TranscribeClip(wav);
#endif
        }

        public void ToggleCapture()
        {
#if LINK_CAPTURE || (UNITY_ANDROID && !UNITY_EDITOR)
            if (Busy) return;
            if (!UnityEngine.XR.XRSettings.isDeviceActive)
            {
                StopCapture();
                Status = "Active headset required";
                return;
            }
            if (speech == null) { Status = "Connect speech first"; return; }
#if LINK_CAPTURE
            string named = LinkInput.Candidate(Microphone.devices);
            if (named == null || (device != null && named != device))
            {
                StopCapture();
                Status = "Check Quest mic routing";
                return;
            }
            if (device == null)
            {
                device = named;
                confirmUntil = Time.realtimeSinceStartup + 10;
                Status = "Confirm " + named;
                return;
            }
#endif
            if (Recording) { FinishCapture(); return; }
            DiscardClip();
#if !LINK_CAPTURE
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))
            {
                Status = "Allow mic, then hold B again";
                UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone);
                return;
            }
#endif
            try
            {
                clip = Microphone.Start(device, false, 12, 16000);
                Recording = clip != null;
                if (!Recording) device = null;
                started = Time.realtimeSinceStartup;
                Status = Recording ? "Listening" : "No microphone";
            }
            catch (Exception) { StopCapture(); Status = "Mic unavailable"; }
#else
            Status = "Headset voice only";
#endif
        }

#if LINK_CAPTURE || (UNITY_ANDROID && !UNITY_EDITOR)
        AudioClip clip;
        float started;
#if LINK_CAPTURE
        float confirmUntil, checkDeviceAt;
#endif
        void Update()
        {
#if LINK_CAPTURE
            if (pendingDraft != null && Time.realtimeSinceStartupAsDouble >= shareUntil)
            {
                pendingDraft = null;
                if (Status == ReviewLocal) Status = "Draft sharing expired";
            }
            if (local != null)
            {
                try
                {
                    local.Tick(Time.realtimeSinceStartupAsDouble);
                    Status = local.Status;
                    if (local.Closed) { Cancel(); Status = "Local input expired"; }
                }
                catch (Exception)
                {
                    Cancel();
                    Status = "Local input stopped";
                }
                return;
            }
            if (AwaitingMic && Time.realtimeSinceStartup >= confirmUntil)
            {
                StopCapture();
                Status = "Confirmation expired";
            }
            if (Recording && Time.realtimeSinceStartup >= checkDeviceAt)
            {
                checkDeviceAt = Time.realtimeSinceStartup + .5f;
                if (!UnityEngine.XR.XRSettings.isDeviceActive || LinkInput.Candidate(Microphone.devices) != device)
                {
                    StopCapture();
                    Status = "Link input lost. Discarded";
                }
            }
#endif
            if (Recording && !UnityEngine.XR.XRSettings.isDeviceActive)
            {
                StopCapture();
                Status = "Headset inactive / discarded";
            }
            if (Recording && Time.realtimeSinceStartup-started >= 12)
            {
                StopCapture();
                Status = "Timed out. Recording discarded";
            }
        }

        void FinishCapture()
        {
            try
            {
                int frames = Microphone.GetPosition(device);
                Microphone.End(device);
                Recording = false;
                if (frames < clip.frequency/5) { Status = "Recording too short"; return; }
                var samples = new float[frames*clip.channels];
                if (!clip.GetData(samples,0)) { Status = "Capture failed"; return; }
                try
                {
                    if(!PushToTalk.Audible(samples)) { Status="No sound detected";return; }
                    pendingClip=VoiceWav.Encode(samples,clip.frequency,clip.channels);
                    Status="Recording stopped";
                }
                finally { Array.Clear(samples,0,samples.Length); }
            }
            catch (Exception) { Status = "Capture failed"; }
            finally { StopCapture(); }
        }

        internal void TranscribeClip(byte[] wav)
        {
                int current = ++generation;
                Run(speech.Transcribe(wav, text => {
                    if (current != generation) return;
                    if (string.IsNullOrWhiteSpace(text) || text.Length > 600) { Fail("Speak a shorter request (600 characters max)"); return; }
                    SetDraft(text.Replace('\n',' ').Replace('\r',' ').Replace('\t',' ').Trim());
                }, error => { if (current == generation) Fail(error); }));
        }
#endif

        void StopCapture()
        {
#if LINK_CAPTURE || (UNITY_ANDROID && !UNITY_EDITOR)
            if (Recording) Microphone.End(device);
            if (clip) Destroy(clip);
            clip = null;
#endif
            Recording = false;
            device = null;
        }

        void OnApplicationPause(bool paused) { if (paused) Cancel(); }
        void OnApplicationFocus(bool focused) { if (!focused && (Recording || AwaitingMic || HasClip)) Cancel(); }
#if UNITY_EDITOR_WIN
        void OnEnable() => UnityEditor.EditorApplication.pauseStateChanged += EditorPause;
        void EditorPause(UnityEditor.PauseState state) { if (Recording || AwaitingMic || local != null) Cancel(); }
#endif
        void OnDisable()
        {
#if UNITY_EDITOR_WIN
            UnityEditor.EditorApplication.pauseStateChanged -= EditorPause;
#endif
            Cancel();
        }
    }
}
