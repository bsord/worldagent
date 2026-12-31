using System;
using System.Text;
using UnityEngine.Networking;
using WorldCreation;

// No Unity microphone or HTTP implementation is linked into this process.
namespace UnityEngine { static class JsonUtility { public static string ToJson(object o)=>throw new Exception(); } }
namespace UnityEngine.Networking
{
    class DownloadHandlerScript
    {
        public DownloadHandlerScript(byte[] b){}
        protected virtual bool ReceiveData(byte[] data,int n)=>false;
        public bool Feed(byte[] b)=>ReceiveData(b,b.Length);
    }
    class UploadHandlerRaw { internal byte[] data; public UploadHandlerRaw(byte[] b){data=b;} }
    class UnityWebRequest : IDisposable
    {
        public enum Result { Success, Failure }
        internal static int calls,code;
        internal static byte[] reply,body;
        internal static bool disposed;
        internal Result result;
        internal int timeout,redirectLimit,responseCode;
        DownloadHandlerScript receiver;
        bool auth,multipart;
        public UnityWebRequest(string url,string method,DownloadHandlerScript d,UploadHandlerRaw u)
        {
            Probe.Check(url=="https://api.openai.com/v1/audio/transcriptions" && method=="POST");
            receiver=d;body=u.data;disposed=false;
        }
        public void SetRequestHeader(string name,string value)
        {
            if(name=="Authorization") auth=value=="Bearer synthetic";
            else multipart=value.StartsWith("multipart/form-data; boundary=QuestAudio");
        }
        public object SendWebRequest()
        {
            ++calls;
            var text=Encoding.ASCII.GetString(body);
            Probe.Check(auth && multipart && timeout==45 && redirectLimit==0 && text.Contains("gpt-4o-mini-transcribe") &&
              text.Contains("audio/wav\r\n\r\nRIFF") && !text.Contains("synthetic"));
            responseCode=code;
            result=code==200 && receiver.Feed(reply)?Result.Success:Result.Failure;
            return null;
        }
        public void Dispose(){disposed=true;}
    }
}
namespace WorldCreation
{
    public class SceneRequest {}
    interface IKeySlot { string Load(); }
}
class Probe : IKeySlot
{
    int reads;
    public string Load(){reads++;return "synthetic";}
    internal static void Check(bool x){if(!x) throw new Exception("Speech contract failed");}
    static void Main()
    {
        var flow=new PushToTalk();
        void Frame(PushToTalk.Step expected,bool b=false,bool rec=false,bool wait=false,bool text=false,
                   bool editing=false,bool review=false,bool partial=false,bool keep=false,bool cancel=false,bool device=true)
        { Check(flow.Tick(device,b,cancel,true,rec,wait,text,editing,review,partial,keep)==expected); }
        void Hold(){
            Frame(PushToTalk.Step.None);
            Frame(PushToTalk.Step.Record,true);
            Frame(PushToTalk.Step.None,true,true);
        }
        void Release(){
            Hold();
            Frame(PushToTalk.Step.FinishSpeech,rec:true);
            Frame(PushToTalk.Step.None,wait:true);
        }
        Frame(PushToTalk.Step.None,true);
        Release();
        Frame(PushToTalk.Step.Edit,text:true);
        Frame(PushToTalk.Step.None,editing:true);
        Frame(PushToTalk.Step.Apply,editing:true,review:true,keep:true);
        Frame(PushToTalk.Step.None,text:true);
        Hold();Frame(PushToTalk.Step.Cancel,rec:true,device:false);
        Hold();Frame(PushToTalk.Step.Cancel,rec:true,cancel:true);
        Release();Frame(PushToTalk.Step.Cancel,wait:true,cancel:true);
        Frame(PushToTalk.Step.None,text:true);
        Release();Frame(PushToTalk.Step.None);
        Hold();Frame(PushToTalk.Step.None,b:true);
        Release();Frame(PushToTalk.Step.Edit,text:true);
        Frame(PushToTalk.Step.None,editing:true,review:true,partial:true,keep:true);
        Frame(PushToTalk.Step.Apply,b:true,editing:true,review:true,partial:true,keep:true);
        Release();Frame(PushToTalk.Step.Edit,text:true);
        Frame(PushToTalk.Step.None,editing:true,review:true,partial:true);
        Frame(PushToTalk.Step.Cancel,editing:true,review:true,cancel:true);
        Check(!PushToTalk.Audible(new float[6000]));
        Check(PushToTalk.Caption("Move the", -1)=="Move the");
        Check(PushToTalk.Caption("Move the boat left", -1)=="Move the boat left");
        Check(PushToTalk.Caption(new string('x',80)+"finish",-1).EndsWith("finish"));
        Check(PushToTalk.Caption(new string('x',80)+"finish",0).StartsWith("x"));
        Check(PushToTalk.Caption(new string('x',80)+"finish",3).EndsWith("finish"));
        Release();Frame(PushToTalk.Step.Edit,text:true);
        Check(!flow.CancelPressed(true,.02f) && !flow.CancelPressed(false,.02f));
        Frame(PushToTalk.Step.Apply,editing:true,review:true,keep:true,device:false);
        Release();Frame(PushToTalk.Step.Edit,text:true);
        for(int i=0;i<7;i++)Check(!flow.CancelPressed(true,.1f));
        Check(flow.CancelPressed(true,.1f));
        Frame(PushToTalk.Step.Cancel,cancel:true,editing:true);
        var pixels=VoiceGlass.Paint();
        Check(pixels[3]==0 && pixels[4*(88*720+360)+3]==240);
        Console.WriteLine("Push-to-talk transitions, interruption, partial review, silence and capsule passed");
        var slot=new Probe();
        var speech=new HeadsetTranscriber(slot);
        void Test(int code,string json,string expected=null,bool cancel=false)
        {
            UnityWebRequest.code=code;
            UnityWebRequest.reply=Encoding.UTF8.GetBytes(json);
            string transcript=null,error=null;
            var clip=VoiceWav.Encode(new float[8000],16000,1);
            Check(clip.Length==16044);
            int before=slot.reads;
            var task=speech.Transcribe(clip,x=>transcript=x,x=>error=x);
            Check(slot.reads==before && task.MoveNext() && slot.reads==before+1 && transcript==null);
            if(!cancel) Check(!task.MoveNext());
            ((IDisposable)task).Dispose();
            Check(UnityWebRequest.disposed && Array.TrueForAll(clip,x=>x==0) && Array.TrueForAll(UnityWebRequest.body,x=>x==0));
            Check(transcript==expected && (error!=null)==(!cancel && expected==null) && !(error??"").Contains("synthetic"));
        }
        Test(200,"{\"text\":\" Move the boat\\nto the left. \"}","Move the boat to the left.");
        Test(200,"{\"text\":\"Add an arch over the road\"}","Add an arch over the road");
        Test(401,"synthetic");Test(0,"");Test(200,"{");Test(200,"{}");
        Test(200,"{\"text\":\""+new string('a',601)+"\"}");
        Test(200,new string('a',65537));Test(200,"{}",null,true);
        var bad=speech.Transcribe(new byte[1],x=>Check(false),x=>{});
        Check(!bad.MoveNext() && slot.reads==9 && UnityWebRequest.calls==9);
        try { VoiceWav.Encode(new float[192001],16000,1); Check(false); } catch(FormatException){}
        Console.WriteLine("11 offline speech cases passed");
    }
}
