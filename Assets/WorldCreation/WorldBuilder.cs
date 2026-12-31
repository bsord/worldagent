using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace WorldCreation
{
    public sealed class WorldBuilder : MonoBehaviour
    {
        BoxCollider deckSurface;
        readonly List<BoxCollider> edges=new();
        const int Limit = 24;
        readonly List<XRGrabInteractable> creations = new();
        XRGrabInteractable target;
        Material material;
        Material originalSky, scenery;
        int serial;
        public LakeOverlook Landscape { get; private set; }

        public Camera View { get; private set; }
        public string Status { get; private set; } = "Ready";
        public string TargetName => target ? target.name : "none";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            SceneManager.sceneLoaded -= Install;
            SceneManager.sceneLoaded += Install;
        }

        static void Install(Scene scene, LoadSceneMode mode)
        {
            if (scene.path != "Assets/Scenes/WorldPrototype.unity") return;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.GetComponentInChildren<WorldBuilder>()) return;
            }
            var host = new GameObject("World Builder");
            SceneManager.MoveGameObjectToScene(host, scene);
            // The Lantern landing spans X +/-5 and Z -5..0. Give the rig
            // immediate footing before the first streamed board is visible.
            var footing=new GameObject("Lantern Sound dock footing");
            footing.SetActive(false);
            footing.transform.SetParent(host.transform,false);
            var deck=footing.AddComponent<BoxCollider>();
            deck.center=new Vector3(0,.065f,-2.5f);
            deck.size=new Vector3(10,.13f,5);
            var teleport=footing.AddComponent<TeleportationArea>();
            teleport.interactionLayers=int.MinValue; // Existing XRI teleport layer 31.
            teleport.matchDirectionalInput=true;
            teleport.filterSelectionByHitNormal=true;
            footing.SetActive(true);
#if UNITY_ANDROID && !UNITY_EDITOR
            // Contain joystick locomotion on the only walkable surface.
            void Rail(float x,float z,float width,float depth)
            {
                var rail=new GameObject("Dock locomotion edge");
                rail.transform.SetParent(host.transform,false);
                rail.layer=2; // Ignore Raycast
                rail.transform.localPosition=new Vector3(x,0,z);
                rail.AddComponent<BoxCollider>().size=new Vector3(width,2.4f,depth);
            }
            Rail(-5.1f,-2.5f,.2f,5); Rail(5.1f,-2.5f,.2f,5);
            Rail(0,.1f,10,.2f); Rail(0,-5.1f,10,.2f);
#endif
            var builder=host.AddComponent<WorldBuilder>();
            builder.deckSurface=deck;
#if UNITY_ANDROID && !UNITY_EDITOR
            builder.edges.AddRange(System.Array.FindAll(host.GetComponentsInChildren<BoxCollider>(),c=>c!=deck));
#endif
        }

        void Start()
        {
            View = Camera.main;
            material = Resources.Load<Material>("WorldCreationLit");
            if (!View || !material)
            {
                Debug.LogError("World Builder needs a MainCamera and WorldCreationLit material.", this);
                return;
            }
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN || (UNITY_ANDROID && !UNITY_EDITOR)
            if (gameObject.scene.path == "Assets/Scenes/WorldPrototype.unity")
            {
                var shore=new GameObject("Lake overlook");
                shore.transform.SetParent(transform,false);
                Landscape=shore.AddComponent<LakeOverlook>();
                Landscape.BindFloor(deckSurface,edges.ToArray(),View.transform);
                Landscape.SelectSetting();
                Landscape.Build(material);
                Landscape.WatchShowcase();
                Status="Ready";
            }
#endif
            gameObject.AddComponent<SceneAgent>().Initialize(View, material);
            gameObject.AddComponent<CreationPanel>();
        }

        // Supply one final transcript on Unity's main thread after Start.
        public bool SubmitTranscript(string transcript)
        {
            Command command = WorldCommands.Parse(transcript);
            if (command == Command.Invalid) return Fail("Try make a tree or show ocean");
            if (!View || !material) return Fail("Builder unavailable");
            if (command == Command.Mountains || command == Command.Ocean || command == Command.ResetScenery)
                return SetScenery(command);

            creations.RemoveAll(item => !item);
            if (command == Command.Delete || command == Command.DeleteLast)
            {
                var victim = command == Command.DeleteLast ? Latest : target;
                if (!victim) return Fail("Nothing to delete");
                creations.Remove(victim);
                if (target == victim) target = Latest;
                Status = $"Deleted {victim.name}";
                victim.gameObject.SetActive(false);
                Destroy(victim.gameObject);
                return true;
            }

            if (creations.Count >= Limit) return Fail("24 objects max. Delete one first");
            if (!TryPlacement(out Pose pose)) return Fail("Move or turn for more space");

            var item = ObjectFactory.Build(command, ++serial, pose, material);
            SceneManager.MoveGameObjectToScene(item.gameObject, gameObject.scene);
            creations.Add(item);
            target = item;
            item.selectEntered.AddListener(_ =>
            {
                target = item;
                Status = $"Selected {item.name}";
            });
            Status = $"Created {item.name}";
            return true;
        }

        XRGrabInteractable Latest => creations.Count == 0 ? null : creations[creations.Count - 1];

        bool SetScenery(Command command)
        {
            if (command == Command.ResetScenery)
            {
                RestoreSky();
                Landscape?.ShowBackdrop();
                Status = "Original scenery";
                return true;
            }
            if (!scenery)
            {
                var shader = Resources.Load<Shader>("WorldHorizon");
                if (!shader || !shader.isSupported) return Fail("Scenery shader unavailable");
                originalSky = RenderSettings.skybox;
                scenery = new Material(shader) { name = "World horizon (runtime)" };
            }
            scenery.SetFloat("_Ocean", command == Command.Ocean ? 1 : 0);
            RenderSettings.skybox = scenery;
            Status = $"{command} scenery";
            return true;
        }

        void RestoreSky()
        {
            if (!scenery) return;
            if (RenderSettings.skybox == scenery) RenderSettings.skybox = originalSky;
            Destroy(scenery);
            scenery = null;
        }

        void OnDisable() => RestoreSky();

        bool Fail(string message)
        {
            Status = message;
            return false;
        }

        internal Quaternion Heading => Quaternion.Euler(0, View.transform.eulerAngles.y, 0);

        bool TryPlacement(out Pose pose)
        {
            var heading = Heading;
            // Keep the middle row within reach of the far ray and above the controls.
            foreach (float y in new[] { -.045f, .365f })
            {
                foreach (float x in new[] { 0f, -.32f, .32f })
                {
                    var center = View.transform.position + heading * new Vector3(x, y, .9f);
                    if (creations.Exists(other => (other.transform.position - center).sqrMagnitude < .31f * .31f))
                        continue;
                    pose = new Pose(center, heading);
                    return true;
                }
            }
            pose = default;
            return false;
        }
    }
}


