#if UNITY_ANDROID && STUDIO_PHONE_FIELDS
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Phone.Fields
{
    sealed class FieldMarkers : VisualElement
    {
        readonly List<(Vector2 point, Color32 color, float radius)> points = new(640);
        static readonly Color32 Edge = new(7, 19, 33, 245);

        public FieldMarkers()
        {
            pickingMode = PickingMode.Ignore;
            this.StretchToParentSize();
            generateVisualContent += Paint;
        }

        public int Count => points.Count;

        public void ClearPoints() => points.Clear();

        public void Place(Camera view, Vector3 position, Color32 color, float radius)
        {
            var uv = view.WorldToViewportPoint(position);
            if (points.Count == 8191 || uv.z <= 0 || uv.x < 0 || uv.x > 1 || uv.y < 0 || uv.y > 1) return;
            points.Add((new Vector2(uv.x, 1 - uv.y), color, radius));
        }

        void Paint(MeshGenerationContext context)
        {
            if (points.Count == 0) return;
            var size = contentRect.size;
            var mesh = context.Allocate(points.Count * 8, points.Count * 12);
            int cursor = 0;
            foreach (var (point, color, radius) in points)
            {
                var center = Vector2.Scale(point, size);
                Diamond(mesh, cursor, center, radius + 1.6f, Edge);
                Diamond(mesh, cursor + 4, center, radius, color);
                cursor += 8;
            }
        }

        static void Diamond(MeshWriteData mesh, int index, Vector2 p, float r, Color32 tint)
        {
            mesh.SetNextVertex(new Vertex { position = new Vector3(p.x, p.y - r, Vertex.nearZ), tint = tint });
            mesh.SetNextVertex(new Vertex { position = new Vector3(p.x + r, p.y, Vertex.nearZ), tint = tint });
            mesh.SetNextVertex(new Vertex { position = new Vector3(p.x, p.y + r, Vertex.nearZ), tint = tint });
            mesh.SetNextVertex(new Vertex { position = new Vector3(p.x - r, p.y, Vertex.nearZ), tint = tint });
            mesh.SetNextIndex((ushort)index);
            mesh.SetNextIndex((ushort)(index + 1));
            mesh.SetNextIndex((ushort)(index + 2));
            mesh.SetNextIndex((ushort)(index + 2));
            mesh.SetNextIndex((ushort)(index + 3));
            mesh.SetNextIndex((ushort)index);
        }
    }
}
#endif
