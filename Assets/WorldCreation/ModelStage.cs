using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace WorldCreation
{
    // The anchor is fixed when the first request is made, independent of later head motion.
    public sealed class ModelStage : MonoBehaviour, IProducerStage
    {
        sealed class Display
        {
            public GameObject Root;
            public Mesh Mesh;
            public XRGrabInteractable Grab;
            public bool Generated, Flat;
            public int[] Indices;
            public int Shown, Start;
            public float Began;
        }

        readonly Dictionary<string, Display> views = new();
        WorldPlan state = new();
        readonly SurfaceLibrary surfaces = new();
        Material material;
        Material generatedLit, generatedOpen;
        Material GeneratedMaterial(bool open)
        {
            ref Material variant = ref (open ? ref generatedOpen : ref generatedLit);
            if (!variant)
            {
                variant=new Material(material);
                variant.EnableKeyword("_EMISSION");
                variant.SetFloat("_Cull",open ? 0 : 2);
            }
            return variant;
        }
        Transform anchor;
        Camera view;
        string pending;
        MeshAssembly stream;
        Display preview;
        bool flatPreview;
        public int StreamVertices { get; private set; }
        public bool Streaming => stream != null;
        public int StreamChunks => stream?.Sequence ?? 0;
        public Mesh PreviewMesh => preview?.Mesh;
        public string Focus => state.Focus;
        public int Revision => state.Revision;
        public int Count => views.Count;
        public bool Building => Streaming || views.Any(v => v.Value.Shown < state.Parts[v.Key].Faces.Length);

        public void Initialize(Camera camera, Material lit)
        {
            material = lit;
            view = camera;
        }

        public SceneRequest Begin(string prompt)
        {
            if (Streaming) throw new FormatException("Cancel the stream first");
            if (string.IsNullOrWhiteSpace(prompt) || prompt.Length > 1200) throw new FormatException("Use 1 to 1200 characters");
            if (!anchor)
            {
                anchor = new GameObject("Model workspace").transform;
                anchor.SetParent(transform, false);
                anchor.SetPositionAndRotation(view.transform.position, Quaternion.Euler(0, view.transform.eulerAngles.y, 0));
            }
            if (views.Values.Any(v => v.Grab.isSelected)) throw new FormatException("Release the model first");
            SyncTransforms();
            pending = Guid.NewGuid().ToString("N");
            var snapshot = SceneRequest.Describe(state);
            snapshot.requestId = pending;
            snapshot.prompt = prompt;
            return snapshot;
        }

        public SceneRequest Snapshot()
        {
            if (!views.Values.Any(v => v.Grab.isSelected)) SyncTransforms();
            return SceneRequest.Describe(state);
        }

        public void Cancel()
        {
            pending = null;
            stream?.Cancel();
            stream = null;
            StreamVertices = 0;
            if (preview == null) return;
            if (preview.Root)
            {
                preview.Root.SetActive(false);
                Destroy(preview.Root);
            }
            if (preview.Mesh) Destroy(preview.Mesh);
            preview = null;
        }

        public SceneRequest BeginStream(string prompt, bool flatShading = false)
        {
            var request = Begin(prompt);
            stream = new MeshAssembly(state, pending);
            flatPreview = flatShading;
            return request;
        }

        public void Push(MeshChunk chunk)
        {
            if (!Streaming) throw new FormatException("No open stream");
            try
            {
                SyncTransforms();
                if (pending == null || views.Values.Any(v => v.Grab.isSelected))
                    throw new FormatException("Scene changed during stream");
                var part = stream.Accept(chunk);
                bool flat = flatPreview || (chunk.generated && chunk.solid);
                int displayCount = flat || part.Surface!="plain" ? part.Faces.Length : part.Points.Length / 3;
                if (displayCount > 4096 || displayCount + views.Values.Sum(d => d.Mesh.vertexCount) > 12000)
                    throw new FormatException("Display vertex limit");
                preview ??= Create(part.Id);
                if (chunk.generated)
                {
                    preview.Generated=true;
                    preview.Root.GetComponent<MeshRenderer>().sharedMaterial=GeneratedMaterial(!chunk.solid || !chunk.final);
                    if (chunk.final)
                        Debug.Log($"[Mesh result] {(chunk.solid?"solid":"open")} / {part.Points.Length/3} vertices / {part.Faces.Length/3} triangles / {part.Surface}");
                }
                SetAppearance(preview, part);
                Upload(preview, part, flat);
                StreamVertices = part.Points.Length / 3;
                preview.Shown = part.Faces.Length;
                preview.Grab.enabled = stream.Complete;
                preview.Root.GetComponent<BoxCollider>().enabled = stream.Complete;
                preview.Root.SetActive(true);
                if (!stream.Complete) return;

                // Promote the exact preview mesh and GameObject. Only this step changes the world.
                state.CommitStreamPart(part);
                views.Add(part.Id, preview);
                preview = null;
                stream = null;
                StreamVertices = 0;
                pending = null;
            }
            catch
            {
                Cancel();
                throw;
            }
        }

        public void Apply(string plan)
        {
            if (Streaming) throw new FormatException("Cannot mix plans and chunks");
            SyncTransforms();
            if (pending == null || views.Values.Any(v => v.Grab.isSelected)) throw new FormatException("Scene changed. Retry");
            var next = state.Prepare(plan, pending);
            int displayCount = 0;
            foreach (var part in next.Parts.Values)
            {
                bool split = part.Surface!="plain" || (views.TryGetValue(part.Id,out var display) && display.Flat);
                int count = split ? part.Faces.Length : part.Points.Length/3;
                if (count>4096) throw new FormatException("Display vertex limit");
                displayCount += count;
            }
            if (displayCount > 12000) throw new FormatException("Display vertex limit");
            pending = null;
            foreach (var id in views.Keys.Except(next.Parts.Keys).ToArray())
            {
                var old = views[id];
                old.Root.SetActive(false);
                Destroy(old.Root);
                Destroy(old.Mesh);
                views.Remove(id);
            }
            foreach (var pair in next.Parts)
            {
                state.Parts.TryGetValue(pair.Key, out var before);
                Render(pair.Value, before);
            }
            state = next;
        }

        void SyncTransforms()
        {
            foreach (var pair in views)
            {
                var model = state.Parts[pair.Key];
                var t = pair.Value.Root.transform;
                var p = model.Pose;
                var pos = anchor.InverseTransformPoint(t.position);
                var rot = Quaternion.Inverse(anchor.rotation)*t.rotation;
                if ((pos-Triplet(p,0)).sqrMagnitude < .000001f && Quaternion.Angle(rot,Quaternion.Euler(Triplet(p,3))) < .1f &&
                    (t.localScale-Triplet(p,6)).sqrMagnitude < .000001f) continue;
                var e = rot.eulerAngles;
                var s = t.localScale;
                model.Pose = new[] { pos.x,pos.y,pos.z,e.x,e.y,e.z,s.x,s.y,s.z };
                state.Revision++;
                pending = null;
            }
        }

        static Vector3 Triplet(float[] data, int i) => new(data[i],data[i+1],data[i+2]);

        Display Create(string id)
        {
            var root = new GameObject("Model " + id);
            root.SetActive(false);
            root.transform.SetParent(anchor, false);
            var mesh = new Mesh { name = id };
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            root.AddComponent<MeshRenderer>().sharedMaterial = material;
            root.AddComponent<BoxCollider>();
            var body = root.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.isKinematic = true;
            var grab = root.AddComponent<XRGrabInteractable>();
            grab.throwOnDetach = false;
            grab.useDynamicAttach = true;
            grab.retainTransformParent = true;
            grab.movementType = XRBaseInteractable.MovementType.Kinematic;
            grab.selectEntered.AddListener(_ => {
                state.Focus = id;
                state.Revision++;
                pending = null;
            });
            return new Display {Root=root, Mesh=mesh, Grab=grab};
        }

        void SetAppearance(Display d, WorldPlan.Part part)
        {
            var p = part.Pose;
            var t = d.Root.transform;
            t.SetLocalPositionAndRotation(Triplet(p,0), Quaternion.Euler(Triplet(p,3)));
            t.localScale = Triplet(p,6);
            ColorUtility.TryParseHtmlString("#"+part.Color, out Color tint);
            surfaces.Bind(d.Root.GetComponent<MeshRenderer>(),part.Surface,tint,d.Generated);
        }

        static void Upload(Display d, WorldPlan.Part part, bool flat = false)
        {
            d.Flat = flat;
            flat |= part.Surface!="plain";
            // Split only the display vertices for flat normals. Shared topology stays
            // intact for validation, subsequent patches and the editable part.
            var vertices = new Vector3[flat ? part.Faces.Length : part.Points.Length/3];
            var indices = flat ? new int[vertices.Length] : part.Faces;
            for (int i=0; i<vertices.Length; i++)
            {
                vertices[i] = Triplet(part.Points, (flat ? part.Faces[i] : i)*3);
                if (flat) indices[i] = i;
            }
            var mesh = d.Mesh;
            mesh.Clear(false);
            mesh.vertices = vertices;
            mesh.triangles = d.Indices = indices;
            if (part.Surface!="plain")
            {
                var coords=SurfacePalette.Project(part.Points,part.Faces);
                var uv=new Vector2[vertices.Length];
                for (int i=0;i<uv.Length;i++) uv[i]=new Vector2(coords[2*i],coords[2*i+1]);
                mesh.uv=uv;
            }
            mesh.RecalculateNormals();
            var box = d.Root.GetComponent<BoxCollider>();
            box.center = mesh.bounds.center;
            box.size = Vector3.Max(mesh.bounds.size, Vector3.one*.01f);
        }

        void Render(WorldPlan.Part part, WorldPlan.Part before)
        {
            if (!views.TryGetValue(part.Id, out var d)) views.Add(part.Id, d = Create(part.Id));
            SetAppearance(d, part);
            if (part.Points != before?.Points || part.Surface != before?.Surface)
            {
                Upload(d, part, d.Flat);
                if (part.Points == before?.Points)
                {
                    d.Mesh.SetTriangles(d.Indices, 0, d.Shown, 0, false);
                    return;
                }
                bool prefix = before != null && part.Faces.Length > before.Faces.Length &&
                    part.Faces.Take(before.Faces.Length).SequenceEqual(before.Faces) &&
                    part.Points.Take(before.Points.Length).SequenceEqual(before.Points);
                d.Start = d.Shown = prefix ? d.Shown : 0;
                d.Began = Time.time;
                d.Mesh.SetTriangles(d.Indices, 0, d.Shown, 0, false);
                d.Grab.enabled = false;
                d.Root.GetComponent<BoxCollider>().enabled = false;
            }
            d.Root.SetActive(true);
        }

        void Update()
        {
            foreach (var pair in views)
            {
                var d = pair.Value;
                var faces = state.Parts[pair.Key].Faces;
                if (d.Shown == faces.Length) continue;
                float t = Mathf.Clamp01((Time.time-d.Began)/2.4f);
                int visible = d.Start + 3*Mathf.CeilToInt((faces.Length-d.Start)/3 * t);
                if (visible == d.Shown) continue;
                d.Mesh.SetTriangles(d.Indices, 0, visible, 0, false);
                d.Shown = visible;
                if (visible == faces.Length)
                {
                    d.Root.GetComponent<BoxCollider>().enabled = true;
                    d.Grab.enabled = true;
                }
            }
        }

        void OnDestroy()
        {
            surfaces.Release();
            if (generatedLit) Destroy(generatedLit);
            if (generatedOpen) Destroy(generatedOpen);
            if (preview != null && preview.Mesh) Destroy(preview.Mesh);
            foreach (var d in views.Values) if (d.Mesh) Destroy(d.Mesh);
        }
    }
}
