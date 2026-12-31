// Compiled without Unity assemblies. These fakes cannot send requests.
using System;
using System.Text;
using System.IO;
using WorldCreation;
using UnityEngine.Networking;

namespace UnityEngine
{
    public static class Debug { public static string LogText; public static void Log(string s) => LogText+=s+"\n"; }
    public static class JsonUtility
    {
        public static string ToJson(object value)
        {
            object Field(object o,string name)=>o.GetType().GetField(name).GetValue(o);
            if((string)Field(value,"instructions")==WorldActions.Instructions &&
               !((string)Field(value,"input")).Contains("synthetic catalog")) throw new Exception("No world input");
            bool build=(string)Field(value,"instructions")==WorldBuild.Instructions;
            if(build && !((string)Field(value,"input")).Contains("Only replace ID house")) throw new Exception("Missing site");
            bool edit=(string)Field(value,"instructions")==WorldFinish.Instructions;
            if (edit && !((string)Field(value,"input")).Contains("house.walls = timber")) throw new Exception("No catalog");
            if ((string)Field(value,"model")!="gpt-6.3-astra" ||
                (string)Field(Field(value,"reasoning"),"effort")!=(edit?"low":"medium") ||
                (int)Field(value,"max_output_tokens")!=(edit?1536:8192) ||
                !(bool)Field(value,"stream") || (bool)Field(value,"store") ||
                !((string)Field(value,"instructions")).Contains("surface") || (!edit && !((string)Field(value,"instructions")).Contains("solid"))) throw new Exception("Body changed");
            return "{}";
        }
    }
}
namespace UnityEngine.Networking
{
    public class DownloadHandlerScript
    {
        public DownloadHandlerScript(byte[] b) {}
        protected virtual bool ReceiveData(byte[] data,int count) => false;
        public void Feed(byte b) { ReceiveData(new byte[]{b},1); }
    }
    public class UploadHandlerRaw { public UploadHandlerRaw(byte[] b) {} }
    public class UnityWebRequest : IDisposable
    {
        public static string Body;
        public static int Status, Calls;
        public enum Result { Success }
        public Result result;
        public int responseCode => Status;
        public int redirectLimit = 1, timeout;
        public bool isDone => true;
        readonly DownloadHandlerScript lines;
        public UnityWebRequest(string url,string method,DownloadHandlerScript d,UploadHandlerRaw u)
        {
            if (url!="https://api.openai.com/v1/responses" || method!="POST") throw new Exception();
            lines=d;
        }
        public void SetRequestHeader(string name,string value) {}
        public UnityWebRequest SendWebRequest()
        {
            if (redirectLimit!=0 || timeout!=120) throw new Exception();
            Calls++;
            foreach (byte b in Encoding.UTF8.GetBytes(Body)) lines.Feed(b);
            return this;
        }
        public string GetResponseHeader(string name) => "text/event-stream; charset=utf-8";
        public void Abort() {}
        public void Dispose() {}
    }
}
class DirectProbe : IKeySlot
{
    public bool Save(string s) => throw new Exception();
    public bool Remove() => throw new Exception();
    public string Load() => "synthetic-only";
    static WorldPlan state = new WorldPlan();
    static void Check(bool ok) { if (!ok) throw new Exception("Direct probe failed"); }
    static void Main()
    {
        string tmp=Path.GetTempFileName();
        try {
            File.WriteAllText(tmp,"synthetic-only\r\n",new UTF8Encoding(true));
            Check(WindowsKeySlot.ReadAt(tmp)=="synthetic-only");
            File.WriteAllText(tmp,"one\ntwo");
            Check(WindowsKeySlot.ReadAt(tmp)=="");
        } finally { File.Delete(tmp); }
        string line;
        while ((line=Console.ReadLine())!=null)
        {
            string[] input=line.Split('|');
            UnityWebRequest.Status=int.Parse(input[0]);
            UnityWebRequest.Body=Encoding.UTF8.GetString(Convert.FromBase64String(input[1]));
            UnityEngine.Debug.LogText="";
            if(input.Length==5 && input[4]=="agent")
            {
                var provider=new QuestOpenAI(new DirectProbe(),agent:true);
                var decoder=new WorldActions(new[]{"house","sailboat","lighthouse"},new System.Collections.Generic.Dictionary<string,string>{
                    {"house.keep","stone"}});
                int previous=UnityWebRequest.Calls;
                var result="ok";
                var ops=new System.Collections.Generic.List<string>();
                decoder.OnSkipped=(id,issue)=>result=issue;
                try
                {
                    foreach(var step in decoder.Read(QuestMesh.Records(provider,WorldActions.Input("Change the scene","synthetic catalog"))))
                        if(step!=null) ops.Add(step.Op+"/"+step.Id);
                }
                catch(FormatException e) {result=e.Message;}
                Console.WriteLine("agent "+result+" "+string.Join(",",ops));
                Check(result.Contains(input[2]) && string.Join(",",ops)==input[3] && UnityWebRequest.Calls==previous+1);
                continue;
            }
            if(input.Length==5 && input[4]=="build")
            {
                int previous=UnityWebRequest.Calls;
                string result="ok";
                var design=new WorldBuild();
                try
                {
                    var provider=new QuestOpenAI(new DirectProbe(),build:true);
                    var prompt=WorldBuild.Input("Replace this landmark","Timber lodge");
                    foreach(var part in design.Read(prompt,provider))
                    {
                        if(part==null) continue;
                        var uv=SurfacePalette.Project(part.Points,part.Faces);
                        double volume=0;
                        for(int i=0;i<part.Faces.Length;i+=3)
                        {
                            int k=i*2;
                            Check(Math.Abs((uv[k+2]-uv[k])*(uv[k+5]-uv[k+1])-(uv[k+4]-uv[k])*(uv[k+3]-uv[k+1]))>0);
                            double P(int v,int a)=>part.Points[part.Faces[i+v]*3+a];
                            for(int j=0;j<3;j++)
                            {
                                int x=(j+1)%3,y=(j+2)%3;
                                volume+=P(0,j)*(P(1,x)*P(2,y)-P(1,y)*P(2,x))/6;
                            }
                        }
                        Check(volume>0);
                    }
                }
                catch(FormatException e) { result=e.Message; }
                Console.WriteLine($"build {result} / {design.Parts.Count} previews / {design.Corners} corners");
                Check(result.Contains(input[2]) && design.Parts.Count==int.Parse(input[3]) && UnityWebRequest.Calls==previous+1);
                Check(!UnityEngine.Debug.LogText.Contains("synthetic-only"));
                continue;
            }
            if(input.Length>=5 && input[4]=="finish")
            {
                var catalog=new System.Collections.Generic.Dictionary<string,string>{
                    {"house.walls","timber"},{"sailboat.hull","red wood"},{"house.roof","slate"}};
                var provider=new QuestOpenAI(new DirectProbe(),true);
                var commands=new System.Collections.Generic.List<string>();
                int previous=UnityWebRequest.Calls;
                string result="ok";
                try
                {
                    foreach(var c in WorldFinish.Read(WorldFinish.Input("Convert the house from a log house to a brick house.",catalog),catalog,provider))
                        if(c!=null) commands.Add(c.Target+" "+c.Description);
                }
                catch(FormatException e) {result=e.Message;}
                Check(result.Contains(input[2]) && string.Join(",",commands)==input[3] && UnityWebRequest.Calls==previous+1);
                Check(!UnityEngine.Debug.LogText.Contains("synthetic-only"));
                Console.WriteLine("finish "+result);
                continue;
            }
            var request=SceneRequest.Describe(state);
            request.requestId=Guid.NewGuid().ToString("N");
            request.prompt="test";
            var assembly=new MeshAssembly(state,request.requestId);
            int before=state.Revision, calls=UnityWebRequest.Calls;
            string status="ok";
            try
            {
                var source=new QuestMesh("test",new QuestOpenAI(new DirectProbe()));
                using var chunks=source.Open(request);
                while(chunks.MoveNext())
                {
                    var chunk=chunks.Current;
                    if(chunk==null) continue;
                    var part=assembly.Accept(chunk);
                    if (input.Length==2)
                        Console.WriteLine($"seq {chunk.sequence} / {part.Points.Length/3} vertices / {part.Faces.Length/3} triangles / {source.Reoriented} flips so far");
                    if(chunk.final)
                    {
                        UnityEngine.Debug.Log($"part {part.Points.Length/3}v {part.Faces.Length/3}t surface={part.Surface}");
                        state.CommitStreamPart(part); break;
                    }
                }
            }
            catch(FormatException e) { status=e.Message; assembly.Cancel(); }
            var log=UnityEngine.Debug.LogText;
            if (input.Length>2)
            {
                Check(status.Contains(input[2]));
                foreach (var marker in input[3].Split('~')) Check(log.Contains(marker));
            }
            Check(!log.Contains("synthetic-only") && !log.Contains("hidden") && !log.Contains("Bearer"));
            if (input.Length==5 && input[4]=="trace")
                foreach (var entry in log.Split('\n'))
                    if (entry.StartsWith("[Mesh batch] ")) Console.WriteLine(entry);
            Check(UnityWebRequest.Calls==calls+1 && state.Revision==before+(status=="ok"?1:0));
            Check(state.Parts.Count==state.Revision);
            Console.WriteLine(status+" / revision "+state.Revision);
        }
    }
}
