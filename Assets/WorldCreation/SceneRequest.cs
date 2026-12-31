using System;
using System.Linq;

namespace WorldCreation
{
    [Serializable] public sealed class SceneRequest
    {
        [Serializable] public sealed class Item
        {
            public string id, color, surface;
            public float[] pose;
            public int vertices, triangles;
        }
        public string requestId, prompt, focus;
        public int revision;
        public Item[] objects;

        public static SceneRequest Describe(WorldPlan state) => new SceneRequest {
            revision = state.Revision, focus = state.Focus,
            objects = state.Parts.Values.Select(p => new Item {
                id = p.Id, color = p.Color, surface = p.Surface, pose = (float[])p.Pose.Clone(),
                vertices = p.Points.Length/3, triangles = p.Faces.Length/3
            }).ToArray()
        };
    }
}
