using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace WorldCreation.Tests
{
    public class BuilderTests
    {
        Scene previous, sandbox;

        [System.Serializable]
        sealed class PreviewInfo { public string requestId = ""; }
        [System.Serializable]
        sealed class Reply { public PreviewInfo preview = null; }

        [UnityTest]
        public IEnumerator ProducerSessionPromotesPreviewAndRollsBackConflict()
        {
            previous = SceneManager.GetActiveScene();
            sandbox = SceneManager.CreateScene("Producer test");
            SceneManager.SetActiveScene(sandbox);
            var camera = new GameObject("View", typeof(Camera)).GetComponent<Camera>();
            var stage = new GameObject("Stage").AddComponent<ModelStage>();
            stage.Initialize(camera, Resources.Load<Material>("WorldCreationLit"));
            var session = new ProducerSession(stage);
            string StartPart(string id, int revision)
            {
                var response = session.Handle($"QW1 BEGIN {revision} {id} EEA055 0 0 1 0 0 0 1 1 1",0);
                string token = JsonUtility.FromJson<Reply>(response).preview.requestId;
                var header = $"{token} {revision} {id}";
                StringAssert.Contains("accepted", session.Handle(
                    $"QW1 PATCH {header} 0 3 1 0 0 0 0 .2 0 .2 0 0 0 1 2",.1));
                return header;
            }
            var first = StartPart("p1",0);
            var mesh = stage.PreviewMesh;
            Assert.AreEqual(0,stage.Count);
            StringAssert.Contains("committed",session.Handle($"QW1 COMMIT {first} 1 1 1 .2 .2 0 2 1 3",.2));
            Assert.AreEqual(1,stage.Revision);
            var grab = stage.GetComponentInChildren<XRGrabInteractable>();
            Assert.AreSame(mesh,grab.GetComponent<MeshFilter>().sharedMesh);
            Assert.IsTrue(grab.enabled);
            StartPart("p2",1);
            session.Disconnect();
            yield return null;
            Assert.IsFalse(stage.Streaming);
            Assert.AreEqual(1,stage.Count);
            var second = StartPart("p3",1);
            grab.transform.position += Vector3.right*.25f;
            StringAssert.Contains("Scene changed",session.Handle($"QW1 COMMIT {second} 1 1 1 .2 .2 0 2 1 3",.3));
            Assert.IsFalse(stage.Streaming);
            Assert.AreEqual(1,stage.Count);
            Assert.AreEqual("p1",stage.Focus);
            Assert.AreEqual(2,stage.Revision);
            Assert.AreSame(mesh,grab.GetComponent<MeshFilter>().sharedMesh);
        }

        [UnityTest]
        public IEnumerator MountainCancelsThenCommitsOneEditablePart()
        {
            previous = SceneManager.GetActiveScene();
            sandbox = SceneManager.CreateScene("Terrain test");
            SceneManager.SetActiveScene(sandbox);
            var camera = new GameObject("View", typeof(Camera)).GetComponent<Camera>();
            var agent = new GameObject("Agent").AddComponent<SceneAgent>();
            agent.Initialize(camera, Resources.Load<Material>("WorldCreationLit"));
            var stage = agent.Stage;
            agent.DemoTerrain();
            var discarded = stage.PreviewMesh;
            Assert.AreEqual(36,stage.StreamVertices);
            Assert.AreEqual(52*3,discarded.vertexCount);
            Assert.AreEqual(discarded.vertexCount,discarded.uv.Length);
            agent.Cancel();
            yield return null;
            Assert.IsTrue(discarded == null);
            Assert.AreEqual(0,stage.Count);
            Assert.AreEqual(0,stage.Revision);

            agent.DemoTerrain();
            var mesh = stage.PreviewMesh;
            var limit = Time.realtimeSinceStartup + 12;
            while (agent.Busy && Time.realtimeSinceStartup < limit) yield return null;
            Assert.IsFalse(agent.Busy);
            Assert.AreEqual(1,stage.Revision);
            Assert.AreEqual(1,stage.Count);
            Assert.AreEqual("ridge_2",stage.Focus);
            Assert.AreEqual(968*3,mesh.vertexCount);
            Assert.AreEqual("stone",stage.Snapshot().objects.Single().surface);
            var grab = agent.GetComponentInChildren<XRGrabInteractable>();
            Assert.IsTrue(grab.enabled && grab.GetComponent<BoxCollider>().enabled);
            Assert.AreSame(mesh,grab.GetComponent<MeshFilter>().sharedMesh);
            agent.AdjustFocus("shift","0 0 .1");
            Assert.AreEqual(2.56f,grab.transform.localPosition.z,.001f);
            Assert.AreEqual(486,stage.Begin("Inspect").objects[0].vertices);
            stage.Cancel();
        }

        [UnityTest]
        public IEnumerator ChunksRenderImmediatelyAndCommitThePreview()
        {
            previous = SceneManager.GetActiveScene();
            sandbox = SceneManager.CreateScene("Streaming test");
            SceneManager.SetActiveScene(sandbox);
            var camera = new GameObject("View", typeof(Camera)).GetComponent<Camera>();
            var agent = new GameObject("Agent").AddComponent<SceneAgent>();
            agent.Initialize(camera, Resources.Load<Material>("WorldCreationLit"));
            var stage = agent.Stage;
            agent.Demo(true);
            var preview = stage.PreviewMesh;
            Assert.AreEqual(24, preview.vertexCount);
            Assert.AreEqual(24*3, preview.triangles.Length);
            Assert.AreEqual(0, stage.Count);
            Assert.IsFalse(agent.GetComponentInChildren<XRGrabInteractable>().enabled);
            yield return new WaitForSecondsRealtime(.1f);
            Assert.AreSame(preview, stage.PreviewMesh);
            Assert.Greater(preview.vertexCount,24);
            agent.Cancel();
            yield return null;
            Assert.IsTrue(preview == null);
            Assert.AreEqual(0, stage.Revision);
            Assert.IsFalse(stage.Streaming);
            Assert.IsFalse(agent.Busy);

            var source = StreamDemos.Create(false, 7);
            using var parts = source.Open(stage.BeginStream("surface"));
            Assert.IsTrue(parts.MoveNext());
            stage.Push(parts.Current);
            var first = stage.PreviewMesh;
            var grab = agent.GetComponentInChildren<XRGrabInteractable>();
            while (parts.MoveNext()) stage.Push(parts.Current);
            Assert.AreSame(first, grab.GetComponent<MeshFilter>().sharedMesh);
            Assert.IsTrue(grab.enabled && grab.GetComponent<BoxCollider>().enabled);
            Assert.AreEqual(2304*3, first.triangles.Length);
            Assert.AreEqual(1, stage.Count);
            Assert.AreEqual(1, stage.Revision);
            Assert.AreEqual("sheet_7", stage.Focus);
            agent.AdjustFocus("shift","0 0 .1");
            Assert.AreSame(first, grab.GetComponent<MeshFilter>().sharedMesh);
            Assert.AreEqual(1.35f, grab.transform.localPosition.z,.001f);

            using var interrupted = StreamDemos.Create(true, 9).Open(stage.BeginStream("another"));
            Assert.IsTrue(interrupted.MoveNext());
            stage.Push(interrupted.Current);
            grab.transform.position += Vector3.right*.1f;
            Assert.IsTrue(interrupted.MoveNext());
            Assert.Throws<System.FormatException>(() => stage.Push(interrupted.Current));
            Assert.IsFalse(stage.Streaming);
            Assert.AreEqual("sheet_7", stage.Focus);
            Assert.AreEqual(1,stage.Count);
        }

        sealed class Fixture : ISceneProvider
        {
            public SceneRequest Last;
            public IEnumerator Generate(SceneRequest request, System.Action<string> complete, System.Action<string> fail)
            {
                Last = request;
                yield return null;
                complete($"world {request.requestId} {request.revision}\nshift fluted 0 0 .25\nscale fluted 1.2\ncommit");
            }
        }

        [UnityTest]
        public IEnumerator ModelRevealsAndKeepsIdentityAcrossEdits()
        {
            previous = SceneManager.GetActiveScene();
            sandbox = SceneManager.CreateScene("Model test");
            SceneManager.SetActiveScene(sandbox);
            var camera = new GameObject("View", typeof(Camera)).GetComponent<Camera>();
            var agent = new GameObject("Agent").AddComponent<SceneAgent>();
            agent.Initialize(camera, Resources.Load<Material>("WorldCreationLit"));
            var fixture = new Fixture();
            agent.Connect(fixture, null);
            agent.ImportExample();
            var mesh = agent.GetComponentInChildren<MeshFilter>();
            Assert.IsTrue(agent.Stage.Building);
            Assert.AreEqual(0, mesh.sharedMesh.triangles.Length);
            yield return new WaitForSeconds(.4f);
            Assert.Greater(mesh.sharedMesh.triangles.Length, 0);
            Assert.Less(mesh.sharedMesh.triangles.Length, 416*3);
            yield return new WaitForSeconds(2.2f);
            Assert.IsTrue(mesh.GetComponent<XRGrabInteractable>().enabled);
            Assert.AreEqual(416*3, mesh.sharedMesh.triangles.Length);
            agent.Submit("Push it farther away and enlarge it");
            yield return null;
            yield return null;
            Assert.AreEqual("fluted",fixture.Last.focus);
            Assert.AreEqual(1,fixture.Last.revision);
            Assert.AreSame(mesh,agent.GetComponentInChildren<MeshFilter>());
            Assert.AreEqual(1.37f,mesh.transform.localPosition.z,.001f);
            Assert.AreEqual(1.2f,mesh.transform.localScale.x,.001f);
            var pending = agent.Stage.Begin("Change the finish");
            mesh.transform.position += Vector3.right*.1f;
            Assert.Throws<System.FormatException>(() => agent.Stage.Apply(
                $"world {pending.requestId} {pending.revision}\npaint fluted 000000\ncommit"));
            Assert.AreEqual(1, agent.Stage.Count);
        }

        [UnityTest]
        public IEnumerator BuildsGrabbableObjectsAndDeletesOnlyCreations()
        {
            previous = SceneManager.GetActiveScene();
            sandbox = SceneManager.CreateScene("Builder test");
            SceneManager.SetActiveScene(sandbox);
            var camera = new GameObject("Test camera", typeof(Camera));
            camera.tag = "MainCamera";
            var builder = new GameObject("Test builder").AddComponent<WorldBuilder>();
            yield return null;

            Assert.IsFalse(builder.SubmitTranscript("delete"));
            Assert.IsFalse(builder.SubmitTranscript("treehouse"));
            Assert.IsTrue(builder.SubmitTranscript("cube"));
            Assert.IsTrue(builder.SubmitTranscript("sphere"));
            Assert.IsTrue(builder.SubmitTranscript("make a tree"));
            var original = RenderSettings.skybox;
            Assert.IsTrue(builder.SubmitTranscript("show mountains"));
            var sky = RenderSettings.skybox;
            Assert.AreNotEqual(original, sky);
            Assert.AreEqual(0f, sky.GetFloat("_Ocean"));
            Assert.IsTrue(builder.SubmitTranscript("show ocean"));
            Assert.AreEqual(sky, RenderSettings.skybox);
            Assert.AreEqual(1f, sky.GetFloat("_Ocean"));
            Assert.IsFalse(builder.SubmitTranscript("show forest"));
            Assert.AreEqual(1f, sky.GetFloat("_Ocean"));
            Assert.IsTrue(builder.SubmitTranscript("reset scenery"));
            Assert.AreEqual(original, RenderSettings.skybox);
            Assert.AreEqual("Tree 3", builder.TargetName);
            var roots = sandbox.GetRootGameObjects();
            var grabs = roots.Select(root => root.GetComponent<XRGrabInteractable>()).Where(g => g).ToArray();
            Assert.AreEqual(3, grabs.Length);
            var tree = grabs.Single(g => g.name == "Tree 3");
            Assert.AreEqual(3, tree.colliders.Count);
            Assert.IsTrue(tree.GetComponent<Rigidbody>().isKinematic);
            Assert.IsFalse(tree.throwOnDetach);
            Assert.IsTrue(builder.SubmitTranscript("delete last"));
            yield return null;
            Assert.IsTrue(tree == null);
            Assert.AreEqual("Sphere 2", builder.TargetName);
            Assert.IsTrue(builder.SubmitTranscript("delete"));
            Assert.IsTrue(builder.SubmitTranscript("delete"));
            Assert.IsFalse(builder.SubmitTranscript("delete"));
            yield return null;
            Assert.IsTrue(grabs.All(g => g == null));
            Assert.IsTrue(camera != null);
        }

#if UNITY_EDITOR_WIN
        [UnityTest]
        public IEnumerator BrickPixelsChangeAndBadSurfaceKeepsPriorMesh()
        {
            previous=SceneManager.GetActiveScene();
            sandbox=SceneManager.CreateScene("Surface test");
            SceneManager.SetActiveScene(sandbox);
            var camera=new GameObject("UV camera").AddComponent<Camera>();
            camera.transform.position=new Vector3(0,100,0);
            camera.orthographic=true;
            camera.orthographicSize=.24f;
            camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=Color.black;
            camera.cullingMask=1<<30;
            camera.stereoTargetEye=StereoTargetEyeMask.None;
            var target=new RenderTexture(128,128,24);
            var read=new Texture2D(128,128,TextureFormat.RGB24,false);
            camera.targetTexture=target;
            var stage=new GameObject("Surface stage").AddComponent<ModelStage>();
            stage.Initialize(camera,Resources.Load<Material>("WorldCreationLit"));
            Color32[] Pixels()
            {
                var old=RenderTexture.active;
                try
                {
                    RenderTexture.active=target;
                    read.ReadPixels(new Rect(0,0,128,128),0,0);
                    return read.GetPixels32();
                }
                finally { RenderTexture.active=old; }
            }
            try
            {
                var request=stage.BeginStream("brick panel");
                stage.Push(new MeshChunk { requestId=request.requestId, id="wall",color="FFFFFF",
                    pose=new float[]{0,0,1,0,0,0,1,1,1}, surface="brick", generated=true,
                    points=new float[]{-.3f,-.3f,0,-.3f,.3f,0,.3f,-.3f,0}, faces=new[]{0,1,2} });
                var mesh=stage.PreviewMesh;
                var wall=stage.GetComponentInChildren<MeshRenderer>();
                wall.gameObject.layer=30;
                Assert.AreEqual(3,mesh.uv.Length);
                stage.Push(new MeshChunk { requestId=request.requestId,id="wall",sequence=1,final=true,generated=true,
                    points=new float[]{.3f,.3f,0},faces=new[]{2,1,3} });
                Assert.AreEqual(6,mesh.uv.Length);
                Assert.AreEqual(4,stage.Snapshot().objects.Single().vertices);
                var bad=stage.Begin("invalid surface");
                Assert.Throws<System.FormatException>(()=>stage.Apply($"world {bad.requestId} 1\nsurface wall ../bad\ncommit"));
                Assert.AreEqual(1,stage.Revision);
                Assert.AreEqual("brick",stage.Snapshot().objects.Single().surface);
                yield return null;
                yield return null;
                var textured=Pixels();
                var edit=stage.Begin("remove finish");
                stage.Apply($"world {edit.requestId} 1\nsurface wall plain\ncommit");
                Assert.AreSame(mesh,wall.GetComponent<MeshFilter>().sharedMesh);
                Assert.AreEqual(4,mesh.vertexCount);
                Assert.AreEqual(0,mesh.uv.Length);
                yield return null;
                yield return null;
                var plain=Pixels();
                Assert.Greater(textured.Max(c=>c.g)-textured.Min(c=>c.g),12,"Expected brick and mortar");
                Assert.Greater(textured.Zip(plain,(a,b)=>Mathf.Abs(a.b-b.b)).Average(),12f,"Texture must affect camera pixels");
            }
            finally
            {
                camera.targetTexture=null;
                Object.Destroy(target);
                Object.Destroy(read);
            }
        }

        sealed class MockFinish : IResponseLines
        {
            public bool fail,world;
            public string build,received;
            public int calls;
            public void Report(System.Collections.Generic.Dictionary<string,object> response) {}
            public System.Collections.Generic.IEnumerable<string> Post(string input)
            {
                received=input;
                calls++;
                if(world) StringAssert.Contains("World snapshot:",input);
                else if(build==null) StringAssert.Contains("house.walls = timber",input);
                else StringAssert.Contains("Only replace ID house",input);
                const string record="{\"target\":\"house.walls\",\"surface\":\"brick\",\"tileMm\":1800,\"tint\":\"FFFFFF\"}";
                string literal="\""+(build??record).Replace("\n","\\n").Replace("\"","\\\"")+"\\n\"";
                const string item="\"item_id\":\"one\",\"content_index\":0,";
                yield return "data: {\"type\":\"response.output_text.delta\",\"sequence_number\":0,"+item+"\"delta\":"+literal+"}";
                yield return "";
                if(fail) yield break;
                yield return "data: {\"type\":\"response.output_text.done\",\"sequence_number\":1,"+item+"\"text\":"+literal+"}";
                yield return "";
                yield return "data: {\"type\":\"response.completed\",\"sequence_number\":2,\"response\":{\"status\":\"completed\",\"output\":["+
                    "{\"type\":\"message\",\"id\":\"one\",\"status\":\"completed\",\"role\":\"assistant\","+
                    "\"content\":[{\"type\":\"output_text\",\"text\":"+literal+"}]}]}}";
                yield return "";
            }
        }

        [UnityTest]
        public IEnumerator SavedWorldAndFollowUp()
        {
            previous=SceneManager.GetActiveScene();
            sandbox=SceneManager.CreateScene("Saved design test");
            SceneManager.SetActiveScene(sandbox);
            var world=new GameObject("World").AddComponent<LakeOverlook>();
            new GameObject("Sun").AddComponent<Light>().type=LightType.Directional;
            var eye=new GameObject("Eye").transform;eye.position=new Vector3(0,1.6f,-1);
            world.BindFloor(new GameObject("Deck").AddComponent<BoxCollider>(),null,eye);
            world.GallerySetting=true;
            world.Build(Resources.Load<Material>("WorldCreationLit"));
            yield return world.Showcase();
            Assert.AreEqual(8,world.Revision,world.Status);
            Assert.AreEqual(232,world.Count);
            Assert.AreEqual(0,world.Conversation.Count);
            var root=world.transform.Find("Lantern Sound");
            var baseMesh=root.Find("planetarium").GetComponent<MeshRenderer>();
            var water=root.Find("sound").GetComponent<MeshRenderer>();
            Assert.AreEqual(-.61f,baseMesh.bounds.min.y,.002f);
            var material=water.sharedMaterial;
            Assert.AreEqual("WorldCreation/WaterSurface",material.shader.name);
            var source=new MockFinish{world=true,build="{\"water\":\"sound\",\"tint\":\"209987\",\"ripples\":18}\n{\"ground\":\"planetarium\",\"level\":100,\"embed\":0}\n{\"commit\":true}"};
            Assert.IsTrue(world.StartActions("Change the water and ground the observatory",source,true));
            while(world.Busy && !world.Reviewing)yield return null;
            Assert.IsTrue(world.CanKeep && !world.PartialPreview,world.Status);
            Assert.AreEqual(.1f,baseMesh.bounds.min.y,.002f);
            world.Cancel();
            Assert.AreSame(material,water.sharedMaterial);
            Assert.AreEqual(-.61f,baseMesh.bounds.min.y,.002f);
            Assert.AreEqual(8,world.Revision);
            IEnumerator Request(string data,bool keep=true)
            {
                var mock=new MockFinish{world=true,build=data+"\n{\"commit\":true}"};
                Assert.IsTrue(world.StartActions("Edit the test sculpture",mock,true));
                double limit=Time.realtimeSinceStartupAsDouble+8;
                while(world.Busy && !world.Reviewing && Time.realtimeSinceStartupAsDouble<limit)yield return null;
                Assert.IsTrue(world.CanKeep && !world.PartialPreview,world.Status);
                if(keep)world.KeepActions();else world.Cancel();
                yield return null;
            }
            yield return Request("{\"create\":\"coil_test\",\"name\":\"Burnished Carving\",\"at\":[1300,133,-2600]}\n"+
                "{\"id\":\"rim\",\"name\":\"Hammered copper rim\",\"surface\":\"metal\",\"tint\":\"DFA46C\",\"lamp\":[1900,75],\"relief\":45,\"shell\":[0,0,48,[[0,310,260],[60,330,269],[300,440,371]]]}\n{\"end\":true}");
            var obj=root.Find("coil_test");
            Assert.IsNotNull(obj);
            var mesh=obj.GetComponent<MeshFilter>().sharedMesh;
            Assert.AreEqual(576,mesh.triangles.Length/3);
            Assert.AreEqual(mesh.vertexCount,mesh.tangents.Length);
            Assert.IsTrue(obj.GetComponent<MeshRenderer>().sharedMaterial.IsKeywordEnabled("_NORMALMAP"));
            var light=world.GetComponentsInChildren<Light>().Single(l=>l.enabled && Mathf.Abs(l.range-1.9f)<.001f);
            Assert.AreEqual(.283f,light.transform.position.y,.002f);
            yield return Request("{\"move\":\"coil_test\",\"by\":[0,400,0]}");
            Assert.AreEqual(.683f,light.transform.position.y,.002f);
            string off="{\"finish\":\"coil_test.rim\",\"surface\":\"wood\",\"tileMm\":1100,\"tint\":\"FFFFFF\",\"lamp\":false,\"relief\":0}";
            yield return Request(off,false);
            Assert.IsTrue(light.enabled);
            yield return Request(off);
            Assert.IsFalse(light.enabled);
            Assert.IsFalse(obj.GetComponent<MeshRenderer>().sharedMaterial.IsKeywordEnabled("_NORMALMAP"));
            yield return Request("{\"delete\":\"coil_test\"}",false);
            Assert.IsTrue(obj);
            yield return Request("{\"delete\":\"coil_test\"}");
            Assert.IsFalse(obj);
            Assert.AreEqual(232,world.Count);
            double end=Time.realtimeSinceStartupAsDouble+6;
            while(world.Capturing && Time.realtimeSinceStartupAsDouble<end)yield return null;
            Assert.IsTrue(world.LocalReflection);
        }

        [UnityTest]
        public IEnumerator ConversationLifecycle()
        {
            previous=SceneManager.GetActiveScene();
            sandbox=SceneManager.CreateScene("Conversation test");
            SceneManager.SetActiveScene(sandbox);
            var world=new GameObject("World").AddComponent<LakeOverlook>();
            var sun=new GameObject("Sun").AddComponent<Light>();sun.type=LightType.Directional;
            var deck=new GameObject("Deck").AddComponent<BoxCollider>();
            var eye=new GameObject("Eye").transform;eye.position=new Vector3(0,1.6f,-1);
            world.BindFloor(deck,null,eye);
            world.Build(Resources.Load<Material>("WorldCreationLit"));
            double deadline=Time.realtimeSinceStartupAsDouble+75;
            IEnumerator Wait()
            {
                while(world.Busy && !world.Reviewing && Time.realtimeSinceStartupAsDouble<deadline)yield return null;
                Assert.Less(Time.realtimeSinceStartupAsDouble,deadline);
            }
            yield return Wait();
            Assert.AreEqual(229,world.Count);
            MockFinish source=null;
            IEnumerator Ask(string user,string lines,bool commit=true,bool fail=false)
            {
                source=new MockFinish{world=true,build=lines+"\n{\"commit\":true}",fail=fail};
                Assert.IsTrue(world.StartActions(user,source,true));
                yield return Wait();
                if(commit)
                {
                    Assert.IsTrue(world.CanKeep,world.Status);
                    Assert.IsFalse(world.PartialPreview,world.Status);
                    world.KeepActions();
                }
                yield return null;
            }
            const string create="{\"create\":\"azure_tide\",\"name\":\"Azure Tide\",\"at\":[0,1000,-3000]}\n"+
                "{\"id\":\"hull\",\"name\":\"Curved hull\",\"surface\":\"wood\",\"tint\":\"ABCDEF\",\"look\":[10,40,0],\"roundBox\":[-500,-200,-400,500,200,400,150,5]}\n"+
                "{\"id\":\"orb\",\"name\":\"Globe ornament\",\"surface\":\"metal\",\"tint\":\"BBAB55\",\"ellipsoid\":[0,600,0,300,300,300,48]}\n{\"end\":true}";
            yield return Ask("Create a pirate ship",create);
            var root=world.transform.Find("Lantern Sound");
            var obj=root.Find("azure_tide");
            Assert.IsTrue(obj);
            var mesh=obj.GetComponent<MeshFilter>().sharedMesh;
            Assert.AreEqual(2,mesh.subMeshCount);
            var mat=obj.GetComponent<MeshRenderer>().sharedMaterials[0];
            Assert.AreEqual(.6f,mat.GetFloat("_Smoothness"),.001f);
            Assert.AreEqual(.1f,mat.GetFloat("_Metallic"),.001f);
            Assert.IsTrue(mesh.normals.All(v=>Mathf.Abs(v.magnitude-1)<.001f));
            Assert.AreEqual("azure_tide",world.Conversation.At(0).Focus);
            var start=obj.position;
            var rotation=obj.rotation;
            yield return Ask("Turn it around","{\"turn\":\"azure_tide\",\"degrees\":180}");
            StringAssert.Contains("Referenced live ID: azure_tide",source.received);
            StringAssert.Contains("Create a pirate ship",source.received);
            StringAssert.Contains("Turn it around",source.received);
            Assert.AreEqual(180,Quaternion.Angle(rotation,obj.rotation),.01f);
            Assert.AreEqual(start,obj.position);
            Assert.AreSame(mesh,obj.GetComponent<MeshFilter>().sharedMesh);
            yield return Ask("Which one?","{\"reply\":\"Do you mean Azure Tide or the other boat?\"}",false);
            Assert.IsFalse(world.Busy);
            Assert.AreEqual(3,world.Revision);
            StringAssert.Contains("Azure Tide",world.LatestAnswer);
            const string remove="{\"delete\":\"azure_tide\"}";
            yield return Ask("Remove it",remove,false);
            Assert.IsFalse(obj.GetComponent<MeshRenderer>().enabled);
            world.Cancel();
            Assert.IsTrue(obj.GetComponent<MeshRenderer>().enabled);
            yield return Ask("Remove it",remove,false,true);
            Assert.IsTrue(obj.GetComponent<MeshRenderer>().enabled);
            Assert.AreEqual(3,world.Revision);
            yield return Ask("Delete the ship I made",remove);
            Assert.IsFalse(obj);
            Assert.IsFalse(mesh);
            Assert.AreEqual(229,world.Count);
            Assert.IsTrue(root.Find("sailboat"));
            var house=root.Find("boathouse/house");var pos=house.position;
            yield return Ask("Remove three meshes","{\"delete\":\"gulls\"}\n{\"delete\":\"sailboat\"}\n{\"delete\":\"boathouse\"}");
            Assert.IsFalse(root.Find("gulls"));Assert.IsFalse(root.Find("sailboat"));
            Assert.AreEqual(root,house.parent);Assert.AreEqual(pos,house.position);
            Assert.AreEqual(226,world.Count);
            var prior=RenderSettings.skybox.GetTexture("_Panorama");
            var size=deck.size;
            const string environment="{\"floor\":[-7000,-9000,7000,1000],\"surface\":\"stone\",\"tint\":\"CCAA88\"}\n"+
                "{\"sky\":[\"123456\",\"DDCCAA\",\"4267AB\",[\"FFFFEE\",100,256,320,60,60]]}\n"+
                "{\"lighting\":[30,40,170],\"sun\":\"FFEEDD\",\"ambient\":\"566688\"}";
            yield return Ask("Change the floor, light and sky",environment,false);
            Assert.AreNotSame(prior,RenderSettings.skybox.GetTexture("_Panorama"));
            Assert.AreEqual(size,deck.size);
            world.Cancel();
            Assert.AreSame(prior,RenderSettings.skybox.GetTexture("_Panorama"));
            Assert.AreEqual(size,deck.size);
            yield return Ask("Make it a stone deck",environment);
            Assert.AreEqual(14,deck.size.x,.001f);Assert.AreEqual(10,deck.size.z,.001f);
            Assert.AreEqual(1.7f,sun.intensity,.001f);
            yield return Ask("Invalid walking space","{\"floor\":[5000,0,8000,5000],\"surface\":\"sand\",\"tint\":\"AAAAAA\"}",false);
            Assert.AreEqual(14,deck.size.x,.001f);
            Assert.IsFalse(world.Busy);
            Assert.AreEqual(6,world.Conversation.Count);
        }

        [UnityTest]
        public IEnumerator LocalCastleProfileAndAgentRollback()
        {
            if(!System.IO.File.Exists(System.IO.Path.Combine(LakeOverlook.Root,"WorldExchange","landscape","rosebrick.jsonl")))
                Assert.Ignore("Private local castle replay unavailable");
            previous=SceneManager.GetActiveScene();
            sandbox=SceneManager.CreateScene("Agent mesh test");
            SceneManager.SetActiveScene(sandbox);
            var world=new GameObject("Landmarks").AddComponent<LakeOverlook>();
            world.Build(Resources.Load<Material>("WorldCreationLit"));
            double deadline=Time.realtimeSinceStartupAsDouble+80;
            IEnumerator WaitWorld()
            {
                while(world.Busy && Time.realtimeSinceStartupAsDouble<deadline) yield return null;
                Assert.IsFalse(world.Busy,world.Status);
            }
            yield return WaitWorld();
            world.ReplayCastle();
            yield return WaitWorld();
            Assert.AreEqual(2,world.Revision,world.Status);
            var ground=world.transform.Find("Lantern Sound/boathouse").GetComponent<MeshFilter>();
            var old=ground.sharedMesh;
            var castle=ground.transform.Find("house").GetComponent<MeshFilter>();
            var model=castle.sharedMesh;
            Assert.AreEqual(40,model.subMeshCount);
            var boat=world.transform.Find("Lantern Sound/sailboat");
            var pos=boat.position;
            var prior=world.GetComponentsInChildren<MeshFilter>().ToDictionary(m=>m,m=>m.sharedMesh);
            IEnumerator Review(bool partial)
            {
                while(world.Busy && !world.Reviewing && Time.realtimeSinceStartupAsDouble<deadline) yield return null;
                Assert.IsTrue(world.Reviewing,world.Status);
                Assert.IsTrue(world.CanKeep,world.Status);
                Assert.AreEqual(partial,world.PartialPreview);
                Assert.IsFalse(world.StartActions("Blocked while reviewing",new MockFinish()));
                yield return null;
                Assert.IsTrue(world.Reviewing);
            }
            world.DemoMesh();
            yield return null;
            yield return null;
            Assert.AreNotSame(old,ground.sharedMesh);
            world.Cancel();
            Assert.AreSame(old,ground.sharedMesh);
            const string cut="{\"profile\":\"boathouse\",\"source\":\"house\",\"level\":1000,\"inset\":45,\"span\":450,\"rise\":-320,\"cap\":8,\"side\":9,\"overlay\":3,\"offset\":-35}\n";
            const string move="{\"move\":\"sailboat\",\"by\":[1000,0,0]}\n";
            const string commit="{\"commit\":true}";
            Assert.IsTrue(world.StartActions("Synthetic rollback",new MockFinish {world=true,fail=true,build=move+cut+commit}));
            yield return Review(true);
            Assert.AreNotSame(old,ground.sharedMesh);
            Assert.AreEqual(pos.x+1,boat.position.x,.001f);
            world.Cancel();
            Assert.AreSame(old,ground.sharedMesh);
            Assert.AreEqual(pos,boat.position);
            Assert.AreEqual(2,world.Revision);
            Assert.IsTrue(world.StartActions("Synthetic terrain edit",new MockFinish {world=true,build=cut+commit}));
            yield return Review(false);
            world.KeepActions();
            Assert.AreEqual(3,world.Revision,world.Status);
            Assert.AreNotSame(old,ground.sharedMesh);
            foreach(var pair in prior) if(pair.Key!=ground) Assert.AreSame(pair.Value,pair.Key.sharedMesh);
            Assert.AreSame(model,castle.sharedMesh);
            Assert.AreEqual(229,world.Count);
            const string add="{\"create\":\"marker\",\"name\":\"Blue marker\",\"at\":[4000,500,-4000]}\n"+
                "{\"id\":\"stem\",\"name\":\"Stone marker\",\"surface\":\"stone\",\"tint\":\"4488FF\",\"box\":[-200,0,-200,200,700,200]}\n"+
                "{\"end\":true}\n";
            Assert.IsTrue(world.StartActions("Synthetic addition",new MockFinish {world=true,build=add+move+commit}));
            yield return Review(false);
            world.KeepActions();
            Assert.AreEqual(4,world.Revision,world.Status);
            Assert.AreEqual(230,world.Count);
            Assert.IsTrue(world.transform.Find("Lantern Sound/marker"));
            Assert.AreEqual(pos.x+1,boat.position.x,.001f);
            const string invalid="{\"paint\":\"missing\",\"rgb\":\"00FF00\"}\n";
            Assert.IsTrue(world.StartActions("Unknown target",new MockFinish {world=true,build=move+invalid+commit}));
            yield return Review(true);
            StringAssert.Contains("Unknown entity ID / paint #2",world.Status);
            yield return new WaitForSecondsRealtime(2);
            Assert.AreEqual(4,world.Revision);
            Assert.AreEqual(pos.x+2,boat.position.x,.001f);
            world.KeepActions();
            world.KeepActions();
            Assert.AreEqual(5,world.Revision);
            Assert.AreEqual(pos.x+2,boat.position.x,.001f);
            var unfinished=add.Replace("marker","spare").Replace("{\"end\":true}\n","");
            Assert.IsTrue(world.StartActions("Broken build",new MockFinish {world=true,build=move+unfinished+commit}));
            yield return Review(true);
            world.Cancel();
            yield return null;
            Assert.IsFalse(world.transform.Find("Lantern Sound/spare"));
            Assert.AreEqual(5,world.Revision);
            Assert.AreEqual(pos.x+2,boat.position.x,.001f);
            Assert.AreSame(model,castle.sharedMesh);

            // One valid part followed by an invalid radial must discard the
            // entire assembly. Keep both adjacent operations for review.
            const string header="{\"create\":\"terrace\",\"name\":\"Cliff terrace\",\"at\":[0,0,-14000]}\n";
            const string stone="{\"id\":\"rock\",\"name\":\"Rock shelf\",\"surface\":\"stone\",\"tint\":\"EEEEEE\",\"box\":[-500,0,-500,500,900,500]}\n";
            const string band="{\"id\":\"bank\",\"name\":\"Broad bank\",\"surface\":\"sand\",\"tint\":\"FFFFFF\",\"radial\":[0,-400,0,-7800,7500,500,16]}\n";
            const string end="{\"end\":true}\n";
            const string later="{\"move\":\"marker\",\"by\":[0,0,500]}\n";
            var marker=world.transform.Find("Lantern Sound/marker");
            var origin=marker.position;
            var first=new MockFinish{world=true,build=move+header+stone+band+end+later+commit};
            Assert.IsTrue(world.StartActions("Expand the cliffs",first));
            yield return Review(true);
            StringAssert.Contains("terrace / Radial dimensions",world.Status);
            Assert.AreEqual(1,first.calls);
            Assert.IsTrue(world.CanReplan);
            Assert.AreEqual(pos.x+3,boat.position.x,.001f);
            Assert.AreEqual(origin.z+.5f,marker.position.z,.001f);
            Assert.IsFalse(world.transform.Find("Lantern Sound/terrace"));
            var repair=new MockFinish{world=true,build=header+band.Replace("-7800","7800")+end+commit};
            Assert.IsTrue(world.Replan(repair));
            Assert.IsFalse(world.Replan(repair));
            yield return Review(false);
            Assert.AreEqual(1,repair.calls);
            StringAssert.Contains("Expand the cliffs",repair.received);
            StringAssert.Contains("move marker",repair.received);
            StringAssert.Contains("Radial dimensions",repair.received);
            Assert.AreEqual(5,world.Revision);
            var terrace=world.transform.Find("Lantern Sound/terrace").GetComponent<MeshFilter>();
            Assert.AreEqual(15.6f,terrace.sharedMesh.bounds.size.x,.001f);
            world.Cancel();
            yield return null;
            Assert.AreEqual(5,world.Revision);
            Assert.AreEqual(origin,marker.position);
            Assert.AreEqual(pos.x+2,boat.position.x,.001f);
            Assert.IsFalse(world.transform.Find("Lantern Sound/terrace"));

            // A pre-mutation runtime refusal must not suppress later work.
            const string miss="{\"brush\":\"marker\",\"center\":[9000,0,0],\"radius\":100,\"by\":[20,0,0]}\n";
            Assert.IsTrue(world.StartActions("Extend a platform",new MockFinish {world=true,build=miss+header+band.Replace("-7800","7800")+end+commit}));
            yield return Review(true);
            StringAssert.Contains("Brush missed",world.Status);
            world.KeepActions();
            Assert.AreEqual(6,world.Revision);
            Assert.AreEqual(231,world.Count);
            Assert.AreSame(model,castle.sharedMesh);
            Assert.AreEqual(Vector3.one*256,world.WorldHalfSize);

            // One object, one open floor, not a set of tiles.
            const string lunar="{\"create\":\"plain\",\"name\":\"Lunar lowlands\",\"at\":[0,0,0]}\n"+
                "{\"id\":\"basin\",\"name\":\"Basalt plain\",\"surface\":\"stone\",\"tint\":\"888888\",\"surfaceMesh\":{\"v\":[[-620000,-15000,-490000],[580000,25000,-540000],[470000,-22000,520000],[-490000,34000,460000],[0,-17000,0]],\"f\":[[0,4,1],[1,4,2],[2,4,3],[3,4,0]]}}\n";
            const string tall="{\"create\":\"shaft\",\"name\":\"Vertical geode\",\"at\":[0,0,0]}\n"+
                "{\"id\":\"core\",\"name\":\"Mineral core\",\"surface\":\"metal\",\"tint\":\"888888\",\"box\":[-600000,-920000,-430000,700000,810000,490000]}\n";
            Assert.IsTrue(world.StartActions("World scale geometry",new MockFinish {world=true,build=lunar+end+tall+end+commit}));
            yield return Review(false);
            world.KeepActions();
            yield return null;
            var plain=world.transform.Find("Lantern Sound/plain").GetComponent<MeshRenderer>();
            var shaft=world.transform.Find("Lantern Sound/shaft").GetComponent<MeshRenderer>();
            var originalFloor=plain.GetComponent<MeshFilter>().sharedMesh;
            var originalSolid=shaft.GetComponent<MeshFilter>().sharedMesh;
            Assert.AreEqual(1,originalFloor.subMeshCount);
            Assert.AreEqual(12,originalFloor.vertexCount);
            Assert.AreEqual(0f,plain.sharedMaterial.GetFloat("_Cull"));
            Assert.AreEqual(1200f,originalFloor.bounds.size.x,.01f);
            Assert.AreEqual(-920f,originalSolid.bounds.min.y,.01f);
            Assert.AreEqual(810f,originalSolid.bounds.max.y,.01f);
            Assert.IsTrue(plain.forceRenderingOff && shaft.forceRenderingOff);
            Assert.AreEqual(512f,world.DisplayMesh(plain).bounds.size.x,.01f);
            Assert.AreEqual(Vector3.one*512,world.DisplayMesh(shaft).bounds.size);
            world.WorldHalfSize=new Vector3(400,300,350);
            yield return null;
            yield return null;
            Assert.AreEqual(world.WorldHalfSize*2,world.DisplayMesh(shaft).bounds.size);
            world.WorldHalfSize=Vector3.one*1000;
            yield return null;
            yield return null;
            Assert.AreSame(originalFloor,world.DisplayMesh(plain));
            Assert.AreSame(originalSolid,world.DisplayMesh(shaft));
            Assert.IsFalse(plain.forceRenderingOff || shaft.forceRenderingOff);
            Assert.AreEqual(7,world.Revision);
            Assert.AreSame(model,castle.sharedMesh);

            // A pinch in the first slot must not hide later slots or stop edits.
            string sections="{\"create\":\"sections\",\"name\":\"Cut study\",\"at\":[0,0,256000]}\n"+
                ClipFixture.Make("saddle")+"\n"+ClipFixture.Make("tunnels")+"\n"+
                ClipFixture.Make("fork")+"\n"+ClipFixture.Make("concave")+"\n"+end+commit;
            Assert.IsTrue(world.StartActions("Complex sections",new MockFinish {world=true,build=sections}));
            yield return Review(false);
            world.KeepActions();
            var study=world.transform.Find("Lantern Sound/sections").GetComponent<MeshRenderer>();
            var original=study.GetComponent<MeshFilter>().sharedMesh;
            var beforePoints=original.vertices;
            var beforeFaces=original.triangles;
            var beforeUv=original.uv;
            Assert.AreEqual(4,original.subMeshCount);
            LogAssert.Expect(LogType.Warning,"[World box] sections / part 1 / Branched cut contour / source retained");
            world.WorldHalfSize=new Vector3(256,256,257);
            yield return null;
            yield return null;
            var cutStudy=world.DisplayMesh(study);
            Assert.AreNotSame(original,cutStudy);
            Assert.AreEqual(0u,cutStudy.GetIndexCount(0));
            for(int i=1;i<4;i++) Assert.Greater(cutStudy.GetIndexCount(i),0u);
            StringAssert.Contains("Branched",world.BoxNotice);
            var priorPosition=marker.position;
            Assert.IsTrue(world.StartActions("Continue after failed cut",new MockFinish {world=true,build=later+commit}));
            yield return Review(false);
            world.KeepActions();
            Assert.AreEqual(9,world.Revision);
            Assert.AreEqual(priorPosition.z+.5f,marker.position.z,.001f);
            world.WorldHalfSize=new Vector3(256,256,257.125f);
            yield return null;
            yield return null;
            Assert.IsEmpty(world.BoxNotice);
            for(int i=0;i<4;i++) Assert.Greater(world.DisplayMesh(study).GetIndexCount(i),0u);
            world.WorldHalfSize=Vector3.one*1000;
            yield return null;
            yield return null;
            Assert.AreSame(original,world.DisplayMesh(study));
            Assert.IsFalse(study.forceRenderingOff);
            CollectionAssert.AreEqual(beforePoints,original.vertices);
            CollectionAssert.AreEqual(beforeFaces,original.triangles);
            CollectionAssert.AreEqual(beforeUv,original.uv);
            Assert.AreSame(model,castle.sharedMesh);
        }

        [UnityTest]
        public IEnumerator RebuildRestoresOrReplacesOnlyTheSelectedLandmark()
        {
            previous=SceneManager.GetActiveScene();
            sandbox=SceneManager.CreateScene("Rebuild test");
            SceneManager.SetActiveScene(sandbox);
            var env=new GameObject("Rebuild").AddComponent<LakeOverlook>();
            env.Build(Resources.Load<Material>("WorldCreationLit"));
            double deadline=Time.realtimeSinceStartupAsDouble+55;
            while(env.Busy && Time.realtimeSinceStartupAsDouble<deadline) yield return null;
            Assert.AreEqual(1,env.Revision);
            var prior=env.GetComponentsInChildren<MeshFilter>().ToDictionary(m=>m,m=>m.sharedMesh);
            var house=env.transform.Find("Lantern Sound/boathouse/house").GetComponent<MeshFilter>();
            var pose=house.transform.localPosition;
            var renderer=house.GetComponent<MeshRenderer>();
            var slots=renderer.sharedMaterials;
            var sky=RenderSettings.skybox;
            const string design="{\"replace\":\"house\",\"name\":\"Lime Pavilion\"}\n"+
                "{\"id\":\"plinth\",\"name\":\"Stone foundation\",\"surface\":\"stone\",\"tint\":\"FFFFFF\",\"box\":[-1300,0,-900,1300,500,900]}\n"+
                "{\"id\":\"pier\",\"name\":\"Round pier\",\"surface\":\"brick\",\"tint\":\"FFFFFF\",\"radial\":[0,500,0,600,500,1800,8]}\n"+
                "{\"id\":\"beam\",\"name\":\"Cross beam\",\"surface\":\"wood\",\"tint\":\"FFFFFF\",\"box\":[-1300,2300,-400,1300,2500,400]}\n"+
                "{\"id\":\"spire\",\"name\":\"Copper spire\",\"surface\":\"metal\",\"tint\":\"88AABB\",\"radial\":[0,2500,0,700,0,1200,6]}\n"+
                "{\"commit\":true}";
            foreach(int mode in new[]{0,1,2})
            {
                Assert.IsTrue(env.StartRebuild("New pavilion",new MockFinish {build=design,fail=mode==0}));
                while(house.sharedMesh==prior[house] && env.Busy && Time.realtimeSinceStartupAsDouble<deadline) yield return null;
                Assert.AreNotSame(prior[house],house.sharedMesh);
                Assert.AreEqual(1,env.Revision);
                if(mode==1) env.Cancel();
                while(env.Busy && Time.realtimeSinceStartupAsDouble<deadline) yield return null;
                Assert.IsFalse(env.Busy);
                if(mode<2)
                {
                    Assert.AreSame(prior[house],house.sharedMesh);
                    CollectionAssert.AreEqual(slots,renderer.sharedMaterials);
                    Assert.AreEqual(1,env.Revision);
                }
            }
            Assert.AreEqual(2,env.Revision);
            Assert.AreEqual(229,env.Count);
            Assert.AreEqual(pose,house.transform.localPosition);
            Assert.AreSame(sky,RenderSettings.skybox);
            foreach(var pair in prior) if(pair.Key!=house) Assert.AreSame(pair.Value,pair.Key.sharedMesh);
            Assert.AreEqual(4,house.sharedMesh.subMeshCount);
            Assert.AreEqual(house.sharedMesh.vertexCount,house.sharedMesh.uv.Length);
            Assert.AreEqual("Local brick",renderer.sharedMaterials[1].GetTexture("_BaseMap").name);
            var directory=System.IO.Path.Combine(Application.temporaryCachePath,System.Guid.NewGuid().ToString("N"));
            Assert.IsTrue(env.RequestAt("Inspect",directory));
            var snapshot=System.IO.File.ReadAllText(System.IO.Path.Combine(directory,"request.json"));
            env.Cancel();
            System.IO.Directory.Delete(directory,true);
            StringAssert.Contains("Lime Pavilion",snapshot);
            StringAssert.Contains("house.pier",snapshot);
            StringAssert.Contains("Round pier",snapshot);
        }

        [UnityTest]
        public IEnumerator FinishRollsBackThenCommitsOnlyWalls()
        {
            previous=SceneManager.GetActiveScene();
            sandbox=SceneManager.CreateScene("Finish test");
            SceneManager.SetActiveScene(sandbox);
            var env=new GameObject("Test").AddComponent<LakeOverlook>();
            env.Build(Resources.Load<Material>("WorldCreationLit"));
            double deadline=Time.realtimeSinceStartupAsDouble+45;
            while(env.Busy && Time.realtimeSinceStartupAsDouble<deadline) yield return null;
            Assert.AreEqual(1,env.Revision);
            var house=env.transform.Find("Lantern Sound/boathouse/house");
            var tower=env.transform.Find("Lantern Sound/beacon/lighthouse").GetComponent<MeshRenderer>();
            var renderer=house.GetComponent<MeshRenderer>();
            var mesh=house.GetComponent<MeshFilter>().sharedMesh;
            var original=mesh.uv;
            var atlas=renderer.sharedMaterial;
            foreach(int mode in new[]{0,1,2})
            {
                Assert.IsTrue(env.StartFinish("Convert the house from a log house to a brick house.",new MockFinish {fail=mode==0}));
                yield return null;
                Assert.AreEqual(1,env.Revision);
                Assert.AreEqual(1,renderer.sharedMaterials.Count(m=>m!=atlas));
                if(mode==1) env.Cancel();
                while(env.Busy && Time.realtimeSinceStartupAsDouble<deadline) yield return null;
                Assert.IsFalse(env.Busy);
                if(mode<2)
                {
                    CollectionAssert.AreEqual(original,mesh.uv);
                    Assert.IsTrue(renderer.sharedMaterials.All(m=>m==atlas));
                    Assert.AreEqual(1,env.Revision);
                }
            }
            Assert.AreEqual(2,env.Revision);
            Assert.AreEqual(229,env.Count);
            Assert.IsTrue(tower.sharedMaterials.All(m=>m==atlas));
            Assert.AreSame(mesh,house.GetComponent<MeshFilter>().sharedMesh);
            var slots=renderer.sharedMaterials;
            int index=System.Array.FindIndex(slots,m=>m!=atlas);
            Assert.AreEqual("Local brick",slots[index].GetTexture("_BaseMap").name);
            var selected=mesh.GetTriangles(index);
            Assert.AreEqual(42,selected.Length);
            var after=mesh.uv;
            for(int i=0;i<original.Length;i++)
                if(!selected.Contains(i)) Assert.AreEqual(original[i],after[i]);
        }

        [UnityTest]
        public IEnumerator LakeOverlookHasNoInteractionOrPhysicsAndReleasesMeshes()
        {
            previous=SceneManager.GetActiveScene();
            sandbox=SceneManager.CreateScene("Overlook test");
            SceneManager.SetActiveScene(sandbox);
            var env=new GameObject("Lake").AddComponent<LakeOverlook>();
            env.Build(Resources.Load<Material>("WorldCreationLit"));
            double until=Time.realtimeSinceStartupAsDouble+45;
            while(env.Busy && Time.realtimeSinceStartupAsDouble<until) yield return null;
            Assert.AreEqual(1,env.Revision,env.Status);
            Assert.IsTrue(env.HasSky);
            var meshes=env.GetComponentsInChildren<MeshFilter>().Select(m=>m.sharedMesh).ToArray();
            Assert.AreEqual(229,meshes.Length);
            Assert.IsTrue(meshes.All(m=>m.uv.Length==m.vertexCount));
            Assert.IsTrue(env.transform.Find("Lantern Sound/beacon/trunk"));
            env.Replay();
            yield return new WaitForSecondsRealtime(.8f);
            env.Cancel();
            yield return null;
            Assert.AreEqual(1,env.Revision);
            Assert.AreEqual(229,env.GetComponentsInChildren<MeshFilter>().Length);
            Assert.IsTrue(meshes.All(m=>m.vertexCount>0 && m.vertexCount<65535));
            Assert.AreEqual(0,env.GetComponentsInChildren<Collider>().Length);
            Assert.AreEqual(0,env.GetComponentsInChildren<XRGrabInteractable>().Length);
            Assert.IsTrue(env.GetComponentsInChildren<MeshFilter>().SelectMany(m=>m.sharedMesh.vertices.Select(v=>m.transform.TransformPoint(v))).All(v=>v.y<.14f || Mathf.Abs(v.x)>5 || Mathf.Abs(v.z)>5));
            var boat=env.transform.Find("Lantern Sound/sailboat");
            var tower=env.transform.Find("Lantern Sound/beacon/lighthouse").GetComponent<MeshRenderer>();
            var house=env.transform.Find("Lantern Sound/boathouse/house").GetComponent<MeshFilter>();
            var originalHouse=house.sharedMesh;
            var atlas=tower.sharedMaterial.GetTexture("_BaseMap");
            Assert.AreEqual(512,atlas.width);
            var panorama=RenderSettings.skybox.GetTexture("_Panorama");
            Assert.AreEqual(1024,panorama.width);
            foreach(var texture in new[]{atlas,panorama})
            {
                Assert.AreEqual(512,texture.height);
                Assert.Greater(texture.mipmapCount,1);
                Assert.IsFalse(((Texture2D)texture).isReadable);
            }
            var originalBoat=boat.localPosition;
            var folder=System.IO.Path.Combine(Application.temporaryCachePath,System.Guid.NewGuid().ToString("N"));
            var props=new MaterialPropertyBlock();
            foreach(bool commit in new[]{false,true})
            {
                Assert.IsTrue(env.RequestAt("Synthetic landmark edits",folder));
                var token=JsonUtility.FromJson<PreviewInfo>(System.IO.File.ReadAllText(System.IO.Path.Combine(folder,"request.json"))).requestId;
                void Frame(int index,byte op,string name,System.Action<System.IO.BinaryWriter> payload)
                {
                    using var w=new System.IO.BinaryWriter(System.IO.File.Create(System.IO.Path.Combine(folder,token,$"{index:D3}.part")));
                    w.Write(System.Text.Encoding.ASCII.GetBytes("LWS1"+token));
                    w.Write(1); w.Write(index); w.Write(op);
                    if(name!=null) w.Write(System.Text.Encoding.ASCII.GetBytes(name.PadRight(32,'\0')));
                    payload?.Invoke(w);
                }
                Frame(0,5,"sailboat",w=>{
                    w.Write(originalBoat.x+1); w.Write(originalBoat.y); w.Write(originalBoat.z);
                    w.Write(0f); w.Write(1f);
                });
                Frame(1,6,"lighthouse",w=>w.Write(new byte[]{15,85,235}));
                Frame(2,7,"house",w=>{
                    w.Write(3);
                    foreach(float x in new float[]{0,0,0,0,0,1,0,0,1,0,0,1,0,0,1}) w.Write(x);
                });
                double deadline=Time.realtimeSinceStartupAsDouble+3;
                while(house.sharedMesh==originalHouse && Time.realtimeSinceStartupAsDouble<deadline) yield return null;
                Assert.AreEqual(3,house.sharedMesh.vertexCount);
                Assert.AreEqual(1,env.Revision);
                Assert.AreEqual(originalBoat.x+1,boat.localPosition.x);
                tower.GetPropertyBlock(props);
                Assert.Greater(props.GetColor("_BaseColor").b,.8f);
                if(commit)
                {
                    Frame(3,3,null,null);
                    while(env.Busy && Time.realtimeSinceStartupAsDouble<deadline) yield return null;
                    Assert.AreEqual(2,env.Revision,env.Status);
                }
                else
                {
                    env.Cancel();
                    Assert.AreEqual(originalBoat,boat.localPosition);
                    Assert.AreSame(originalHouse,house.sharedMesh);
                    tower.GetPropertyBlock(props);
                    Assert.IsTrue(props.isEmpty);
                }
            }
            System.IO.Directory.Delete(folder,true);
            Object.Destroy(env.gameObject);
            yield return null;
            yield return null;
            Assert.IsTrue(meshes.All(m=>m==null));
        }
#endif

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (!sandbox.isLoaded) yield break;
            SceneManager.SetActiveScene(previous);
            yield return SceneManager.UnloadSceneAsync(sandbox);
        }
    }
}
