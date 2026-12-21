using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Paint = UnityEngine.Material;
using Object = UnityEngine.Object;

namespace Py.Timeline
{
    sealed class RelayLook
    {
        readonly string folder;
        readonly Paint baseCoat;
        readonly Paint slate;
        readonly Paint steel;
        readonly Paint track;
        readonly Paint ice;
        readonly Paint teal;
        readonly Paint white;
        readonly Paint yellow;
        readonly Paint orange;
        readonly Paint violet;
        readonly Paint indigo;
        readonly Mesh bevel;

        public RelayLook(string path)
        {
            folder = path;
            baseCoat = Surface("Ink", "#131E32", 0.12f, 0.26f);
            slate = Surface("Slate", "#243553", 0.23f, 0.35f);
            steel = Surface("Steel", "#49617A", 0.38f, 0.45f);
            track = Surface("Porcelain", "#8BAAB4", 0.20f, 0.36f);
            ice = Surface("Signal", "#81FFF4", 0f, 0.38f, 1.2f);
            teal = Surface("Lagoon", "#14B9B5", 0.18f, 0.42f);
            white = Surface("Ivory", "#FFF4D6", 0.06f, 0.4f, 0.17f);
            yellow = Surface("Gold", "#FFCB4F", 0.08f, 0.43f, 0.26f);
            orange = Surface("Tangerine", "#FF5929", 0.08f, 0.43f, 0.09f);
            violet = Surface("Iris", "#9062FA", 0.07f, 0.34f, 0.04f);
            indigo = Surface("Cobalt", "#4A43D3", 0.12f, 0.36f, 0.05f);
            bevel = RoundedCube();
            AssetDatabase.CreateAsset(bevel, AssetDatabase.GenerateUniqueAssetPath(folder + "/Bevel.asset"));
        }

        Paint Surface(string label, string hex, float metal, float gloss, float glow = 0f)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            ColorUtility.TryParseHtmlString(hex, out var colour);
            var paint = new Paint(shader) { name = label, color = colour, enableInstancing = true };
            paint.SetFloat("_Metallic", metal);
            paint.SetFloat(paint.HasProperty("_Smoothness") ? "_Smoothness" : "_Glossiness", gloss);
            if (glow > 0f)
            {
                paint.EnableKeyword("_EMISSION");
                paint.SetColor("_EmissionColor", colour.linear * glow);
            }
            AssetDatabase.CreateAsset(paint, AssetDatabase.GenerateUniqueAssetPath(folder + "/" + label + ".mat"));
            return paint;
        }

        static Mesh RoundedCube()
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var faces = new List<int>();
            const float radius = 0.068f;
            float inner = 0.5f - radius;
            var grid = new[] { -0.5f, -inner, inner, 0.5f };
            var axes = new[] { Vector3.right, Vector3.up, Vector3.forward };
            for (int side = 0; side < 6; side++)
            {
                int axis = side % 3;
                float sign = side < 3 ? 1f : -1f;
                var n = axes[axis] * sign;
                var u = axes[(axis + 1) % 3] * sign;
                var v = axes[(axis + 2) % 3];
                int first = vertices.Count;
                for (int y = 0; y < 4; y++)
                for (int x = 0; x < 4; x++)
                {
                    var cube = n * 0.5f + u * grid[x] + v * grid[y];
                    var centre = Vector3.Min(Vector3.one * inner, Vector3.Max(Vector3.one * -inner, cube));
                    var normal = (cube - centre).normalized;
                    vertices.Add(centre + normal * radius);
                    normals.Add(normal);
                    if (x == 3 || y == 3) continue;
                    int k = first + 4 * y + x;
                    faces.AddRange(new[] { k, k + 1, k + 4, k + 1, k + 5, k + 4 });
                }
            }
            var result = new Mesh { name = "Bevel" };
            result.SetVertices(vertices);
            result.SetNormals(normals);
            result.SetTriangles(faces, 0);
            result.RecalculateBounds();
            return result;
        }

        Transform Part(Transform root, string label, Vector3 at, Vector3 size, Paint surface,
            PrimitiveType primitive = PrimitiveType.Cube, float angle = 0f)
        {
            var item = GameObject.CreatePrimitive(primitive);
            Object.DestroyImmediate(item.GetComponent<Collider>());
            item.name = label;
            if (primitive == PrimitiveType.Cube) item.GetComponent<MeshFilter>().sharedMesh = bevel;
            var node = item.transform;
            node.SetParent(root, false);
            node.localPosition = at;
            node.localScale = size;
            node.localRotation = Quaternion.Euler(0, 0, angle);
            item.GetComponent<MeshRenderer>().sharedMaterial = surface;
            return node;
        }

        Transform Box(Transform root, string label, Paint paint, float x, float y, float z, float w, float h, float d, float angle = 0f) =>
            Part(root, label, new Vector3(x, y, z), new Vector3(w, h, d), paint, PrimitiveType.Cube, angle);

        public void Bench()
        {
            var camera = new GameObject("Relay camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(3.9f, 7.5f, -20f);
            camera.transform.LookAt(new Vector3(0f, 0.97f, 0f));
            camera.orthographic = true;
            camera.orthographicSize = 4.12f;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 80f;
            camera.backgroundColor = new Color(0.032f, 0.052f, 0.1f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.79f, 0.86f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.41f, 0.53f, 0.7f);
            RenderSettings.ambientGroundColor = new Color(0.25f, 0.28f, 0.44f);
            var sun = new GameObject("Key light").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.position = new Vector3(-6, 9, -5);
            sun.shadows = LightShadows.Soft;
            sun.intensity = 1.65f;
            sun.color = new Color(1f, 0.96f, 0.9f);
            sun.transform.rotation = Quaternion.Euler(47f, -36f, 0f);
            var rim = new GameObject("Rim light").AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.transform.position = new Vector3(6, 9, 5);
            rim.intensity = 0.88f;
            rim.color = new Color(0.54f, 0.79f, 1f);
            rim.transform.rotation = Quaternion.Euler(29f, 151f, 0f);
            var root = new GameObject("Test bench").transform;
            Box(root, "Ground", baseCoat, 0f, -1.8f, 0f, 72f, 0.12f, 72f);
            Box(root, "Instrument base", slate, 0f, -1.54f, 0f, 14f, 0.46f, 4.3f);
            Box(root, "Deck", steel, 0f, -1.305f, 0f, 13.82f, 0.08f, 4.1f);
            Box(root, "Inlay", baseCoat, 0f, -1.24f, 0f, 13.45f, 0.09f, 3.7f);
            for (int i = -18; i <= 18; i++)
                Box(root, "Calibration", i % 4 == 0 ? ice : steel, i * 0.34f, -1.184f, -1.61f, 0.024f, 0.014f, i % 4 == 0 ? 0.25f : 0.12f);
            foreach (float x in new[] { -5.6f, -2.24f, 1.42f, 5.68f })
            {
                Box(root, "Stand", slate, x, -0.84f, 0f, 0.5f, 0.73f, 1.58f);
                Box(root, "Foot", steel, x, -1.11f, 0f, 0.78f, 0.18f, 1.95f);
                Box(root, "Indicator", teal, x, -0.85f, -0.795f, 0.1f, 0.3f, 0.025f);
            }
            Box(root, "Shutter guide", steel, 0.04f, -0.92f, 0f, 0.79f, 0.55f, 2.65f);
            Box(root, "Shutter well", baseCoat, 0.04f, -0.63f, 0f, 0.52f, 0.05f, 2.32f);
            foreach (float x in new[] { -0.29f, 0.37f }) Box(root, "Warning", yellow, x, -0.634f, 0f, 0.055f, 0.022f, 2.36f);
            for (int i = 0; i < 5; i++)
                Box(root, "Datum", slate, -4f + i * 2f, -1.726f, 4.8f, 0.028f, 0.018f, 5.15f);
            foreach (float z in new[] { 3f, 5f, 7f })
                Box(root, "Grid line", slate, 0f, -1.726f, z, 19f, 0.017f, 0.025f);
        }

        public void Runway(Transform root, Vector3 size, bool finish)
        {
            float width = size.x;
            Box(root, "Tread", track, 0f, 0.167f, 0f, width, 0.186f, 2.3f);
            Box(root, "Rail", slate, 0f, -0.075f, 0f, width, 0.37f, 2.3f);
            var marker = finish ? violet : teal;
            Box(root, "Band", marker, 0f, -0.094f, -1.15f, width - 0.36f, 0.15f, 0.038f);
            foreach (var z in new[] { -0.99f, 0.99f })
                Box(root, "Rail light", finish ? white : ice, 0f, 0.26f, z, width - 0.12f, 0.016f, 0.046f);
            float sign = finish ? 1f : -1f;
            Box(root, "End cap", marker, sign * (width * 0.5f - 0.15f), -0.01f, 0f, 0.3f, 0.52f, 2.37f);
            for (int i = 0; i < (finish ? 2 : 4); i++)
            {
                float x = (finish ? -2.3f : -1.38f) + i * 0.48f;
                foreach (var side in new[] { -1, 1 })
                {
                    var tip = Box(root, "Chevron", finish ? indigo : teal, x, 0.264f, 0.17f * side, 0.09f, 0.012f, 0.43f);
                    tip.localRotation = Quaternion.Euler(0f, -29f * side, 0f);
                }
            }
        }

        public void Gate(Transform root, Vector3 size)
        {
            Part(root, "Shutter", Vector3.zero, size, slate);
            Box(root, "Crown", yellow, 0f, 1.444f, 0f, 0.39f, 0.18f, 2.24f);
            Box(root, "Front edge", orange, 0f, -0.04f, -1.077f, 0.29f, 2.83f, 0.04f);
            for (int i = 0; i < 7; i++)
            {
                var bar = Box(root, "Chevron", yellow, 0f, -1.22f + i * 0.39f, -1.11f, 0.253f, 0.105f, 0.038f, 22f);
                Box(root, "Band", steel, 0.161f, bar.localPosition.y, 0f, 0.012f, 0.08f, 1.89f);
            }
        }

        public void Sensor(Transform root)
        {
            Box(root, "Launch pad", teal, 0f, -0.724f, 0f, 0.63f, 0.046f, 2.16f);
            for (int i = -1; i <= 1; i++)
                Box(root, "Boost strip", ice, i * 0.15f, -0.691f, 0f, 0.052f, 0.031f, 2.13f);
            foreach (var z in new[] { -1.032f, 1.032f })
            {
                Box(root, "Emitter", slate, 0f, -0.54f, z, 0.37f, 0.38f, 0.22f);
                Box(root, "Beam", ice, 0f, -0.14f, z, 0.115f, 0.82f, 0.103f);
                Box(root, "Tip", teal, 0f, 0.315f, z, 0.18f, 0.117f, 0.16f);
            }
        }

        public void Ball(Transform root, float radius)
        {
            Part(root, "Shell", Vector3.zero, Vector3.one * (2f * radius), orange, PrimitiveType.Sphere);
            for (int i = -1; i <= 1; i++)
            {
                var ring = Part(root, "Stripe", new Vector3(0f, 0f, i * 0.085f),
                    new Vector3(i == 0 ? 0.812f : 0.79f, i == 0 ? 0.041f : 0.011f, i == 0 ? 0.812f : 0.79f),
                    i == 0 ? white : yellow, PrimitiveType.Cylinder);
                ring.localRotation = Quaternion.Euler(67f, 17f, 0f);
            }
            Part(root, "Hub", new Vector3(0.095f, 0.12f, -0.357f), new Vector3(0.18f, 0.18f, 0.095f), white, PrimitiveType.Sphere);
        }

        public void Crate(Transform root, int row, int col)
        {
            Box(root, "Target", (row + col) % 2 == 0 ? violet : indigo, 0f, 0f, 0f, 0.64f, 0.64f, 0.64f);
            Box(root, "Mark", white, 0f, 0f, -0.323f, 0.235f, 0.235f, 0.018f, 45f);
            Box(root, "Core", indigo, 0f, 0f, -0.335f, 0.125f, 0.125f, 0.018f, 45f);
        }
    }
}
