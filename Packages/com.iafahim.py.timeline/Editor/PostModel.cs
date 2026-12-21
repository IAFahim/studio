using System.Collections.Generic;
using UnityEngine;
using Paint = UnityEngine.Material;

namespace Py.Timeline
{
    sealed class PostModel
    {
        readonly Dictionary<Paint, List<int>> faces = new Dictionary<Paint, List<int>>();
        readonly List<Vector3> points = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();

        List<int> Triangles(Paint paint)
        {
            if (!faces.TryGetValue(paint, out var list)) faces.Add(paint, list = new List<int>());
            return list;
        }

        void Vertex(Vector3 point, Vector3 normal)
        {
            points.Add(point);
            normals.Add(normal);
        }

        static void Triangle(List<int> indices, int a, int b, int c)
        {
            indices.Add(a);
            indices.Add(b);
            indices.Add(c);
        }

        public void Plate(Paint paint, float x, float y, float z, float w, float h, float d = 0.04f, float angle = 0, float round = 0.035f)
        {
            var indices = Triangles(paint);
            var centre = new Vector3(x, y, z);
            float r = Mathf.Min(round, Mathf.Min(w, h) * 0.5f);
            int steps = r < 0.08f ? 4 : 9;
            var rotation = Quaternion.Euler(0, 0, angle);
            var depth = Vector3.forward * (d * 0.5f);
            int origin = points.Count;
            Vertex(centre - depth, Vector3.back);
            Vertex(centre + depth, Vector3.forward);
            Vector3 Rim(int at)
            {
                int corner = at / steps;
                float a = (corner + at % steps / (steps - 1f)) * Mathf.PI * 0.5f;
                float dx = (w * 0.5f - r) * (corner == 0 || corner == 3 ? 1 : -1);
                float dy = (h * 0.5f - r) * (corner < 2 ? 1 : -1);
                return centre + rotation * new Vector3(dx + r * Mathf.Cos(a), dy + r * Mathf.Sin(a), 0);
            }
            var previous = Rim(4 * steps - 1);
            for (int i = 0; i < 4 * steps; i++)
            {
                var next = Rim(i);
                if ((next - previous).sqrMagnitude > 1e-10f)
                {
                    var normal = Vector3.Cross(next - previous, depth).normalized;
                    int k = points.Count;
                    Vertex(previous - depth, Vector3.back);
                    Vertex(next - depth, Vector3.back);
                    Vertex(previous + depth, Vector3.forward);
                    Vertex(next + depth, Vector3.forward);
                    Vertex(previous - depth, normal);
                    Vertex(next - depth, normal);
                    Vertex(previous + depth, normal);
                    Vertex(next + depth, normal);
                    Triangle(indices, origin, k + 1, k);
                    Triangle(indices, origin + 1, k + 2, k + 3);
                    Triangle(indices, k + 4, k + 5, k + 6);
                    Triangle(indices, k + 5, k + 7, k + 6);
                }
                previous = next;
            }
        }

        public void Disc(Paint paint, float x, float y, float z, float size, float d = 0.04f) =>
            Plate(paint, x, y, z, size, size, d, 0, size * 0.5f);

        public void Oval(Paint paint, float x, float y, float z, float w, float h, float d, float angle = 0)
        {
            var indices = Triangles(paint);
            var centre = new Vector3(x, y, z);
            var rotation = Quaternion.Euler(0, 0, angle);
            int rows = w > 0.75f ? 16 : 10, columns = rows * 2;
            int origin = points.Count;
            for (int j = 0; j <= rows; j++)
            {
                float a = (j / (float)rows - 0.5f) * Mathf.PI;
                for (int i = 0; i < columns; i++)
                {
                    float b = i * 2 * Mathf.PI / columns;
                    float u = Mathf.Cos(a) * Mathf.Cos(b), v = Mathf.Sin(a), t = Mathf.Cos(a) * Mathf.Sin(b);
                    Vertex(centre + rotation * new Vector3(w * u, h * v, d * t) * 0.5f,
                        rotation * new Vector3(u / w, v / h, t / d).normalized);
                    if (j == rows) continue;
                    int k = origin + j * columns + i;
                    int next = origin + j * columns + (i + 1) % columns;
                    if (j > 0) Triangle(indices, k, k + columns, next);
                    if (j + 1 < rows) Triangle(indices, next, k + columns, next + columns);
                }
            }
        }

        public void AttachArtwork(GameObject actor, string name, float scale)
        {
            var local = new int[points.Count];
            foreach (var pair in faces)
            {
                var vertices = new List<Vector3>();
                var directions = new List<Vector3>();
                var indices = new List<int>(pair.Value.Count);
                foreach (int index in pair.Value)
                {
                    if (local[index] == 0)
                    {
                        vertices.Add(points[index] * scale);
                        directions.Add(normals[index]);
                        local[index] = vertices.Count;
                    }
                    indices.Add(local[index] - 1);
                }
                var mesh = new Mesh();
                mesh.SetVertices(vertices);
                mesh.SetNormals(directions);
                mesh.SetTriangles(indices, 0);
                Attach(actor, name + " " + pair.Key.name, mesh, new[] { pair.Key });
            }
        }

        public void Attach(GameObject actor, string label)
        {
            var mesh = new Mesh { subMeshCount = faces.Count };
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            var materials = new Paint[faces.Count];
            int slot = 0;
            foreach (var pair in faces)
            {
                materials[slot] = pair.Key;
                mesh.SetTriangles(pair.Value, slot++);
            }
            Attach(actor, label, mesh, materials);
        }

        static void Attach(GameObject actor, string label, Mesh mesh, Paint[] materials)
        {
            mesh.RecalculateBounds();
            var child = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
            child.transform.SetParent(actor.transform, false);
            child.GetComponent<MeshFilter>().sharedMesh = PyPostDemo.Store(mesh, label);
            child.GetComponent<MeshRenderer>().sharedMaterials = materials;
        }
    }
}
