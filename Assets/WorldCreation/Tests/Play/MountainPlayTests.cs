#if UNITY_EDITOR_WIN
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Scenario = WorldCreation.Tests.MountainFixture.Scenario;

namespace WorldCreation.Tests
{
    public sealed class MountainPlayTests
    {
        const string Ticket = "WorldCreation.Tests.PaidMountainUntil";
        const string Offline = "Tools/World Prototype/Watch Mountain - Offline";
        const string Third = "Tools/World Prototype/Watch Mountain - Offline non-manifold rollback";
        const string Captured = "Tools/World Prototype/Watch Mountain - Offline captured ridge";
        const string Paid = "Tools/World Prototype/Watch Mountain - LIVE PAID (one request)";
        [MenuItem(Offline)] static void RunOffline() => StartSuite(false);
        [MenuItem(Third)] static void RunThird() => StartSuite(false,Scenario.ThirdFace);
        [MenuItem(Captured)] static void RunCaptured() => StartSuite(false,Scenario.Captured);
        [MenuItem(Paid)] static void RunPaid() => StartSuite(true);
        [MenuItem(Offline,true)] [MenuItem(Paid,true)] [MenuItem(Third,true)] [MenuItem(Captured,true)]
        static bool CanRun() => !EditorApplication.isPlayingOrWillChangePlaymode &&
            !EditorApplication.isCompiling && !Application.isBatchMode;

        static void StartSuite(bool live,Scenario scenario=Scenario.ReversedBand)
        {
            if (!CanRun()) return;
            SessionState.EraseFloat(Ticket);
            var api = ScriptableObject.CreateInstance<TestRunnerApi>();
            try
            {
                string method = live ? nameof(LivePaidMountain) :
                    scenario==Scenario.ThirdFace ? nameof(MockThirdFaceRollsBack) :
                    scenario==Scenario.Captured ? nameof(ReplayCapturedRidge) : nameof(MockMountain);
                var filter = new Filter { testMode=UnityEditor.TestTools.TestRunner.Api.TestMode.PlayMode,
                    testNames=new[]{typeof(MountainPlayTests).FullName+"."+method} };
                if (live) SessionState.SetFloat(Ticket,(float)EditorApplication.timeSinceStartup+120);
                api.Execute(new ExecutionSettings(filter));
            }
            catch { SessionState.EraseFloat(Ticket); throw; }
            finally { Object.DestroyImmediate(api); }
        }

        Scene previous, sandbox;
        SceneAgent agent;
        Camera view;
        Text header, footer;
        int rendered;
        string mode;

        [UnityTest] public IEnumerator MockMountain() => Watch(false,Scenario.ReversedBand);
        [UnityTest] public IEnumerator MockCleanMountain() => Watch(false,Scenario.Clean);
        [UnityTest] public IEnumerator MockMountainRollsBack() => Watch(false,Scenario.ProviderError);
        [UnityTest] public IEnumerator MockThirdFaceRollsBack() => Watch(false,Scenario.ThirdFace);
        [UnityTest] public IEnumerator ReplayCapturedRidge() => Watch(false,Scenario.Captured);

        [UnityTest, Explicit("One billable request only via the LIVE PAID menu"), Category("PaidMountainOnly")]
        public IEnumerator LivePaidMountain()
        {
            float deadline = SessionState.GetFloat(Ticket,-1);
            SessionState.EraseFloat(Ticket);
            if (Application.isBatchMode || deadline < EditorApplication.timeSinceStartup)
                Assert.Ignore("Use the LIVE PAID menu for this one-shot integration test.");
            yield return Watch(true,Scenario.Clean);
        }

        Text Caption(Transform root,bool top)
        {
            var go = new GameObject("Test caption",typeof(RectTransform),typeof(Text));
            go.transform.SetParent(root,false);
            var t=go.GetComponent<Text>();
            t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.supportRichText=false;
            t.alignment=TextAnchor.MiddleCenter;
            t.fontSize=top ? 26 : 22;
            t.resizeTextForBestFit=true;
            t.resizeTextMinSize=12;
            t.resizeTextMaxSize=t.fontSize;
            t.color=top ? Color.white : new Color(.5f,.94f,.92f);
            t.rectTransform.anchorMin=new Vector2(.03f,top ? .86f : .015f);
            t.rectTransform.anchorMax=new Vector2(.97f,top ? .99f : .14f);
            t.rectTransform.offsetMin=t.rectTransform.offsetMax=Vector2.zero;
            return t;
        }

        void CountRender(ScriptableRenderContext _,Camera camera)
        {
            if (camera==view) rendered++;
        }

        void SetupView()
        {
            previous=SceneManager.GetActiveScene();
            sandbox=SceneManager.CreateScene("Mountain integration");
            Assert.IsTrue(SceneManager.SetActiveScene(sandbox));
            view=new GameObject("Test camera").AddComponent<Camera>();
            view.stereoTargetEye=StereoTargetEyeMask.None;
            view.clearFlags=CameraClearFlags.SolidColor;
            view.backgroundColor=new Color(.034f,.067f,.12f);
            view.depth=100;
            view.fieldOfView=52;
            view.nearClipPlane=.03f;
            rendered=0;
            RenderPipelineManager.endCameraRendering+=CountRender;
            var sun=new GameObject("Key light").AddComponent<Light>();
            sun.type=LightType.Directional;
            sun.transform.rotation=Quaternion.Euler(38,155,0);
            sun.intensity=1.55f;
            var fill=new GameObject("Opposite fill").AddComponent<Light>();
            fill.type=LightType.Directional;
            fill.transform.rotation=Quaternion.Euler(24,-30,0);
            fill.intensity=.72f;
            var canvas=new GameObject("Mountain progress",typeof(Canvas)).GetComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder=1000;
            var scaler=canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1280,720);
            header=Caption(canvas.transform,true);
            footer=Caption(canvas.transform,false);
            var material=Resources.Load<Material>("WorldCreationLit");
            Assert.IsNotNull(material);
            agent=new GameObject("Test agent").AddComponent<SceneAgent>();
            agent.Initialize(view,material);
        }

        IEnumerator Hold(float seconds)
        {
            double until=Time.realtimeSinceStartupAsDouble+seconds;
            do { yield return null; } while (Time.realtimeSinceStartupAsDouble<until);
        }

        static void CheckStone(MeshRenderer renderer,Mesh mesh)
        {
            var props=new MaterialPropertyBlock();
            renderer.GetPropertyBlock(props);
            Assert.AreEqual("Local stone",props.GetTexture("_BaseMap")?.name);
            Assert.AreEqual(mesh.vertexCount,mesh.uv.Length);
        }

        IEnumerator Watch(bool live,Scenario scenario)
        {
            SetupView();
            bool third = scenario==Scenario.ThirdFace;
            bool captured = scenario==Scenario.Captured;
            bool interrupt = third || scenario==Scenario.ProviderError;
            mode=live ? "LIVE / PAID" : captured ? "OFFLINE / CAPTURED" : interrupt ? "OFFLINE / ROLLBACK" : "OFFLINE / MOCK";
            header.text=mode+"     LOW-POLY MOUNTAIN";
            footer.text=MountainFixture.Prompt;
            yield return Hold(1.5f);
            var stage=agent.Stage;
            var fixture=new MountainFixture(()=>Time.realtimeSinceStartupAsDouble,scenario);
            var source=new QuestMesh(MountainFixture.Prompt,fixture);
            Assert.AreEqual(0,stage.Revision);
            Assert.AreEqual(0,stage.Count);
            double start=Time.realtimeSinceStartupAsDouble;
            if (live) agent.SubmitPaid(MountainFixture.Prompt);
            else
            {
                agent.ConnectIncremental(source,null);
                agent.Submit(MountainFixture.Prompt);
            }

            // Move only the camera after the initial workspace heading has been captured.
            view.transform.position=new Vector3(0,.28f,0);
            view.transform.LookAt(new Vector3(0,0,1.25f));
            if (captured)
            {
                view.transform.position=new Vector3(.18f,.26f,2.26f);
                view.transform.LookAt(new Vector3(0,.18f,1.14f));
            }
            int patches=0, lastFaces=0;
            Mesh first=null;
            double firstMs=-1;
            while (agent.Busy && Time.realtimeSinceStartupAsDouble-start < QuestOpenAI.Timeout+20)
            {
                if (stage.StreamChunks>patches)
                {
                    patches=stage.StreamChunks;
                    if (!live && patches==1) Assert.AreEqual(captured?10:16,stage.StreamVertices);
                    if (source.Reoriented>0) header.text=$"OFFLINE     /     {source.Reoriented} TRIANGLES REORIENTED";
                    Assert.AreEqual(0,stage.Count);
                    Assert.AreEqual(0,stage.Revision);
                    Assert.IsNotNull(stage.PreviewMesh);
                    if (patches==1)
                    {
                        first=stage.PreviewMesh;
                        firstMs=(Time.realtimeSinceStartupAsDouble-start)*1000;
                        Debug.Log($"[Mountain test] {mode} / first patch {firstMs:F0} ms / {first.triangles.Length/3} triangles");
                    }
                    Assert.AreSame(first,stage.PreviewMesh);
                    Assert.Greater(first.triangles.Length,lastFaces);
                    lastFaces=first.triangles.Length;
                    var grab=agent.GetComponentInChildren<XRGrabInteractable>();
                    if (!live) CheckStone(grab.GetComponent<MeshRenderer>(),first);
                    Assert.IsFalse(grab.enabled);
                    Assert.IsFalse(grab.GetComponent<BoxCollider>().enabled);
                }
                footer.text=agent.Status+"   /   revision "+stage.Revision;
                yield return null;
            }
            Assert.IsFalse(agent.Busy,"Mountain suite timeout");
            double commitMs=(Time.realtimeSinceStartupAsDouble-start)*1000;
            if (!live)
            {
                Assert.AreEqual(1,fixture.Calls);
                Assert.AreEqual(MountainFixture.Prompt,fixture.Submitted);
                Assert.AreEqual(third?0:1,fixture.Reports);
                Assert.AreEqual(scenario==Scenario.ReversedBand ? 16 : 0,source.Reoriented);
            }
            Assert.IsFalse(stage.Streaming);
            Assert.IsNull(stage.PreviewMesh);
            if (interrupt)
            {
                Assert.AreEqual(third?1:2,patches);
                Assert.AreEqual(0,stage.Count);
                Assert.AreEqual(0,stage.Revision);
                StringAssert.Contains(third?"Non-manifold edge 1-8":"Request rejected",agent.Status);
                yield return null;
                Assert.IsTrue(first==null);
                footer.text=(third?"Third face on edge 1-8":"Synthetic rejection")+"   /   preview removed   /   revision 0";
                yield return Hold(1.8f);
                yield break;
            }
            if (stage.Count!=1)
            {
                footer.text="FAILED    "+agent.Status+"    /    Check Console";
                yield return Hold(3);
                Assert.Fail("No committed mesh: "+agent.Status);
            }
            Assert.GreaterOrEqual(patches,1);
            Assert.AreEqual(1,stage.Revision);
            var item=stage.Snapshot().objects.Single();
            Assert.AreEqual(item.id,stage.Focus);
            StringAssert.StartsWith("ai_",item.id);
            var target=agent.GetComponentInChildren<XRGrabInteractable>();
            Assert.IsTrue(target.enabled && target.GetComponent<BoxCollider>().enabled);
            Assert.AreSame(first,target.GetComponent<MeshFilter>().sharedMesh);
            var material=target.GetComponent<MeshRenderer>().sharedMaterial;
            bool solid=material.GetFloat("_Cull")==2;
            Assert.IsTrue(material.IsKeywordEnabled("_EMISSION"));
            Assert.AreEqual(solid || item.surface!="plain" ? item.triangles*3 : item.vertices,first.vertexCount);
            if (captured || live) Assert.IsTrue(solid,"Expected an all-around solid for this prompt");
            Assert.AreEqual(item.triangles*3,first.triangles.Length);
            Assert.Greater(first.triangles.Length,lastFaces);
            var size=first.bounds.size;
            Assert.IsTrue(size.x>.01f && size.y>.01f && size.z>.01f,"Expected a 3D relief mesh");
            if (!live)
            {
                Assert.AreEqual(3,patches);
                Assert.AreEqual(4,fixture.Batches);
                Assert.AreEqual(captured?46:33,item.vertices);
                Assert.AreEqual(captured?88:56,item.triangles);
                if (captured)
                {
                    Assert.Greater(size.z,.33f);
                    Assert.Greater(size.y,.43f);
                }
            }
            var renderer=target.GetComponent<MeshRenderer>();
            string stats=$"{item.surface}   /   {item.vertices} vertices   /   {item.triangles} triangles";
            header.text=mode+"     COMMITTED     /     REVISION 1";
            footer.text=stats+$"   /   first patch {firstMs:F0} ms   /   commit {commitMs:F0} ms";
            Debug.Log("[Mountain test] "+header.text+" "+footer.text);
            int before=rendered;
            yield return Hold(1.6f);
            if (!Application.isBatchMode)
            {
                Assert.Greater(rendered,before,"No Game camera frames. Keep Game visible in URP.");
                Assert.IsTrue(renderer.enabled && renderer.isVisible,"Mesh not visible to a camera");
            }
            var original=target.transform.localPosition;
            agent.AdjustFocus("shift","0 0 0.15");
            Assert.AreEqual(2,stage.Revision);
            Assert.AreEqual(original.z+.15f,target.transform.localPosition.z,.001f);
            Assert.AreSame(first,target.GetComponent<MeshFilter>().sharedMesh);
            Assert.AreEqual(item.id,stage.Focus);
            Assert.AreEqual(1,stage.Count);
            header.text=mode+"     MOVED 15 CM BACK     /     REVISION 2";
            footer.text=stats+"   /   editable mesh verified";
            yield return Hold(.75f);
            var center=renderer.bounds.center;
            var offset=view.transform.position-center;
            double orbit=Time.realtimeSinceStartupAsDouble;
            while (Time.realtimeSinceStartupAsDouble-orbit < 5)
            {
                float t=(float)(Time.realtimeSinceStartupAsDouble-orbit)/5;
                view.transform.position=center+Quaternion.Euler(0,Mathf.SmoothStep(0,360,t),0)*offset;
                view.transform.LookAt(center);
                yield return null;
            }
            Assert.AreEqual("stone",item.surface,"Requested stone surface");
            CheckStone(renderer,first);
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            RenderPipelineManager.endCameraRendering-=CountRender;
            if (agent) agent.Cancel();
            if (!sandbox.IsValid() || !sandbox.isLoaded) yield break;
            SceneManager.SetActiveScene(previous);
            yield return SceneManager.UnloadSceneAsync(sandbox);
        }
    }
}
#endif
