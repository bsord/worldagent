#if UNITY_ANDROID && UNITY_EDITOR
using System.IO;
using System.Xml.Linq;
using UnityEditor.Android;

// Modify only the generated manifest. The app requests mic permission on Record.
internal sealed class QuestVoiceManifest : IPostGenerateGradleAndroidProject
{
    public int callbackOrder => 10000;
    public void OnPostGenerateGradleAndroidProject(string path)
    {
        var file=Path.Combine(path,"src","main","AndroidManifest.xml");
        var document=XDocument.Load(file);
        XNamespace android="http://schemas.android.com/apk/res/android";
        var manifest=document.Root;
        void Ensure(XElement parent,string tag,string name,string value=null)
        {
            XElement item=null;
            foreach(var node in parent.Elements(tag))
                if((string)node.Attribute(android+"name")==name) { item=node; break; }
            if(item==null)
            {
                item=new XElement(tag,new XAttribute(android+"name",name));
                parent.Add(item);
            }
            if(value!=null) item.SetAttributeValue(android+"value",value);
        }
        Ensure(manifest,"uses-permission","android.permission.RECORD_AUDIO");
        Ensure(manifest,"uses-permission","android.permission.INTERNET");
        Ensure(manifest.Element("application"),"meta-data","unityplayer.SkipPermissionsDialog","true");
        var queries=manifest.Element("queries");
        if(queries==null) { queries=new XElement("queries");manifest.Add(queries); }
        queries.Add(new XElement("intent",new XElement("action",new XAttribute(android+"name","android.speech.RecognitionService"))));
        document.Save(file);
    }
}
#endif
