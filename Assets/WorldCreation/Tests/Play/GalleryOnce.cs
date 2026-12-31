#if UNITY_EDITOR_WIN
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine.SceneManagement;

namespace WorldCreation.Tests
{
    sealed class GalleryOnce : ICallbacks
    {
        const string FileName="Temp/GalleryLaunch.txt";
        const string Test="WorldCreation.Tests.LanternProof.Generate";
        [InitializeOnLoadMethod]
        static void Load()
        {
            if(!File.Exists(FileName)) return;
            TestRunnerApi.RegisterTestCallback(new GalleryOnce());
            if(File.ReadAllText(FileName)=="requested") EditorApplication.delayCall+=Start;
        }
        static void Start()
        {
            if(!File.Exists(FileName) || File.ReadAllText(FileName)!="requested") return;
            var scene=SceneManager.GetActiveScene();
            if((System.DateTime.UtcNow-File.GetLastWriteTimeUtc(FileName)).TotalSeconds>240 ||
                Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || SceneManager.sceneCount!=1 || scene.isDirty ||
                scene.path!="Assets/Scenes/WorldPrototype.unity")
            { File.WriteAllText(FileName,"guarded"); return; }
            File.WriteAllText(FileName,"starting");
            var api=ScriptableObject.CreateInstance<TestRunnerApi>();
            try { api.Execute(new ExecutionSettings(new Filter {testMode=TestMode.PlayMode,testNames=new[]{Test}})); }
            catch { File.WriteAllText(FileName,"runner error"); }
            finally { Object.DestroyImmediate(api); }
        }
        public void RunStarted(ITestAdaptor t) {}
        public void TestStarted(ITestAdaptor t) { if(t.FullName==Test) File.WriteAllText(FileName,"running"); }
        public void TestFinished(ITestResultAdaptor r)
        {
            if(r.FullName!=Test) return;
            var location=System.Text.RegularExpressions.Regex.Match(r.StackTrace??"", @"LanternProof.cs:[0-9]+").Value;
            File.WriteAllText(FileName,"test "+r.TestStatus+" "+location);
        }
        public void RunFinished(ITestResultAdaptor r)
        {
            if(File.Exists(FileName)) File.AppendAllText(FileName," / finished "+r.PassCount+" passed "+r.FailCount+" failed "+r.SkipCount+" skipped");
        }
    }
}
#endif
