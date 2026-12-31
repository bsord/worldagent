#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine;
using UnityEngine.Android;
namespace WorldCreation
{
    internal sealed class QuestDictation : System.IDisposable
    {
        readonly AndroidJavaObject activity;
        readonly AndroidJavaClass speech;
        internal bool Listening {get;private set;}
        internal bool Pending {get;private set;}
        internal string Caption {get;private set;}="";
        internal string Text {get;private set;}="";
        internal string Status {get;private set;}="Local voice";
        internal bool Ready {get;private set;}
        float deadline,next;
        public QuestDictation()
        {
            try
            {
                using var unity=new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                activity=unity.GetStatic<AndroidJavaObject>("currentActivity");
                using var setup=new AndroidJavaClass("world.prototype.QuestSetup");
                if(setup.CallStatic<bool>("check",activity))
                {
                    Status="USB setup / voice paused";
                    return;
                }
                speech=new AndroidJavaClass("world.prototype.QuestSpeech");
                Ready=speech.CallStatic<bool>("supported",activity);
                if(!Ready) Status="Local speech unavailable";
            }
            catch { Status="Voice plugin unavailable"; }
        }
        internal void Begin()
        {
            Text="";
            if(!Ready)return;
            if(!Permission.HasUserAuthorizedPermission(Permission.Microphone))
            {
                Status="Allow mic, then hold B again";
                Permission.RequestUserPermission(Permission.Microphone);
                return;
            }
            try
            {
                Status="Starting microphone";
                speech.CallStatic("begin",activity);
                Listening=true;
                next=Time.unscaledTime;
                deadline=next+12;
            }
            catch { Cancel("Microphone unavailable"); }
        }
        internal void Finish()
        {
            if(!Listening)return;
            Listening=false;
            Pending=true;
            deadline=Time.unscaledTime+8;
            try { speech.CallStatic("finish",activity); }
            catch { Cancel("Local recognition failed"); }
        }
        internal void Poll()
        {
            if(!Listening && !Pending)return;
            if(Time.unscaledTime>=deadline){ Cancel("Timed out / discarded");return; }
            if(Time.unscaledTime<next)return;
            next=Time.unscaledTime+.045f;
            try
            {
                string s=speech.CallStatic<string>("poll");
                if(s.StartsWith("!")) {Cancel(s.Substring(1));return;}
                if(Pending && s.StartsWith("="))
                {
                    string text=s.Substring(1).Replace('\n',' ').Replace('\r',' ').Replace('\t',' ').Trim();
                    Cancel("No usable speech");
                    if(text.Length>0 && text.Length<=600 && !System.Array.Exists(text.ToCharArray(),char.IsControl))
                        Text=text;
                    return;
                }
                string preview=speech.CallStatic<string>("caption");
                if(!string.IsNullOrWhiteSpace(preview) && preview.Length<=600) Caption=preview;
                if(s=="listening")Status="Listening";
                else if(s=="captured") Status="Release B to apply";
            }
            catch { Cancel("Speech service unavailable"); }
        }
        internal void Cancel(string status="Cancelled")
        {
            Text="";
            Caption="";
            Listening=Pending=false;
            Status=status;
            try { speech?.CallStatic("cancel",activity); } catch {}
        }
        public void Dispose(){Cancel();speech?.Dispose();activity?.Dispose();}
    }
}
#endif
