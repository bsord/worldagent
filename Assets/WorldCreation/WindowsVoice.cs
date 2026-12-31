#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
#define LOCAL_WINDOWS
using System;
using UnityEngine.Windows.Speech;
#endif
using UnityEngine;

namespace WorldCreation
{
    // Owned by the desktop palette. Never starts as a side effect of loading a scene.
    internal sealed class WindowsVoice
    {
#if LOCAL_WINDOWS
        KeywordRecognizer recognizer;
        VoiceInbox inbox;
        float started;
        volatile bool failed;
        public bool Active => recognizer != null;
        public string Status { get; private set; } = "Mic off";
        public string Heard { get; private set; } = "Press F8 or click to listen for 60 seconds";

        public void Toggle()
        {
            if (Active)
            {
                Stop();
                return;
            }
            if (!Application.isFocused) return;
            try
            {
                if (!PhraseRecognitionSystem.isSupported)
                {
                    Status = "Unavailable";
                    Heard = "Windows speech unsupported. Type below.";
                    return;
                }
                failed = false;
                var session = new VoiceInbox();
                inbox = session;
                recognizer = new KeywordRecognizer(VoiceInbox.Keywords, ConfidenceLevel.Medium);
                recognizer.OnPhraseRecognized += args => session.ReceiveFinal(args.text);
                PhraseRecognitionSystem.OnError += OnError;
                started = Time.realtimeSinceStartup;
                Status = "Starting";
                Heard = "Waiting for Windows speech";
                recognizer.Start();
            }
            catch (Exception)
            {
                Unavailable();
            }
        }

        void OnError(SpeechError error) => failed = true;

        public void Poll(WorldBuilder builder)
        {
            if (!Active) return;
            float elapsed = Time.realtimeSinceStartup - started;
            if (!Application.isFocused || elapsed >= 60)
            {
                Stop();
                return;
            }
            bool running;
            try
            {
                running = recognizer.IsRunning && PhraseRecognitionSystem.Status == SpeechSystemStatus.Running;
            }
            catch (Exception)
            {
                Unavailable();
                return;
            }
            if (failed || (!running && elapsed > 5))
            {
                Unavailable();
                return;
            }
            if (!running) return;
            if (Status == "Starting")
            {
                Heard = "Try show mountains or make a tree";
            }
            int remaining = Mathf.CeilToInt(60 - elapsed);
            if (remaining != secondsLeft || Status == "Starting")
            {
                secondsLeft = remaining;
                Status = $"Listening {remaining}s";
            }
            while (inbox.TryRead(out var phrase))
            {
                Heard = $"Heard   /   {phrase}";
                builder.SubmitTranscript(phrase);
            }
        }

        int secondsLeft;

        void Unavailable()
        {
            Stop();
            Status = "Unavailable";
            Heard = "Check local speech and mic. Typing works.";
        }

        public void Stop()
        {
            if (!Active) return;
            var old = recognizer;
            recognizer = null;
            inbox = null;
            PhraseRecognitionSystem.OnError -= OnError;
            Status = "Mic off";
            Heard = "Press F8 or click to listen for 60 seconds";
            try { old.Stop(); }
            catch (Exception) { /* Dispose also releases a failed recognizer. */ }
            try { old.Dispose(); }
            catch (Exception) { Debug.LogWarning("Speech cleanup failed. End Play mode."); }
        }
#else
        public bool Active => false;
        public string Status => "Mic off";
        public string Heard => "Voice requires Windows. Type below.";
        public void Toggle() { }
        public void Poll(WorldBuilder builder) { }
        public void Stop() { }
#endif
    }
}
