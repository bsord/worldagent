using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace WorldCreation
{
    internal static class ObjectFactory
    {
        // Assemble the whole hierarchy before XRI discovers the child colliders.
        public static XRGrabInteractable Build(Command shape, int serial, Pose pose, Material material)
        {
            var root = new GameObject($"{shape} {serial}");
            root.SetActive(false);
            root.transform.SetPositionAndRotation(pose.position, pose.rotation);
            var body = root.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;

            void Part(PrimitiveType type, Vector3 offset, Vector3 size, Color32 tint)
            {
                var child = GameObject.CreatePrimitive(type);
                child.transform.SetParent(root.transform, false);
                child.transform.localPosition = offset;
                child.transform.localScale = size;
                var renderer = child.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                var properties = new MaterialPropertyBlock();
                properties.SetColor("_BaseColor", tint);
                renderer.SetPropertyBlock(properties);
            }

            switch (shape)
            {
                case Command.Cube:
                    Part(PrimitiveType.Cube, Vector3.zero, Vector3.one * .18f, new Color32(72, 182, 255, 255));
                    break;
                case Command.Sphere:
                    Part(PrimitiveType.Sphere, Vector3.zero, Vector3.one * .2f, new Color32(255, 160, 66, 255));
                    break;
                case Command.Tree:
                    Part(PrimitiveType.Cylinder, Vector3.down * .075f, new Vector3(.056f, .105f, .056f),
                        new Color32(126, 74, 44, 255));
                    Part(PrimitiveType.Sphere, Vector3.up * .035f, Vector3.one * .25f,
                        new Color32(30, 144, 99, 255));
                    Part(PrimitiveType.Sphere, Vector3.up * .12f, Vector3.one * .18f,
                        new Color32(121, 205, 92, 255));
                    break;
            }

            var grab = root.AddComponent<XRGrabInteractable>();
            grab.throwOnDetach = false;
            grab.useDynamicAttach = true;
            grab.movementType = XRBaseInteractable.MovementType.Kinematic;
            root.SetActive(true);
            return grab;
        }
    }
}
