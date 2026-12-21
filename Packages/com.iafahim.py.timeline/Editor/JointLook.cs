using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Paint = UnityEngine.Material;
using Object = UnityEngine.Object;

namespace Py.Timeline
{
    sealed class JointLook
    {
        public static readonly Vector3 Focus = new Vector3(0, 1.95f, 0);
        readonly Paint ink = Colour("Midnight", "#10242F", 0.12f);
        readonly Paint jade = Colour("Jade", "#0F5051", 0.22f);
        readonly Paint sea = Colour("Enamel", "#189791", 0.18f);
        readonly Paint mint = Colour("Sea glass", "#81FFDB", 0.06f, 0.32f);
        readonly Paint gold = Colour("Brass", "#FFBE57", 0.46f, 0.12f);
        readonly Paint copper = Colour("Copper", "#B76538", 0.4f);
        readonly Paint cream = Colour("Bone", "#FFF1CB", 0.08f, 0.12f);
        readonly Paint red = Colour("Vermilion", "#FF5129", 0.13f, 0.19f);
        readonly Mesh bevel = Bevel();

        static Paint Colour(string name, string code, float metal, float glow = 0)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            ColorUtility.TryParseHtmlString(code, out var colour);
            var paint = new Paint(shader) { color = colour, enableInstancing = true };
            paint.SetFloat("_Metallic", metal);
            paint.SetFloat(paint.HasProperty("_Smoothness") ? "_Smoothness" : "_Glossiness", 0.38f);
            if (glow > 0)
            {
                paint.EnableKeyword("_EMISSION");
                paint.SetColor("_EmissionColor", colour.linear * glow);
            }
            return PyJointDemo.Store(paint, name, ".mat");
        }

        static Mesh Bevel()
        {
            var points = new List<Vector3>();
            var indices = new List<int>();
            Vector3 Corner(int mask, int side)
            {
                var p = Vector3.zero;
                for (int i = 0; i < 3; i++)
                    p[i] = ((mask & (1 << i)) == 0 ? -1 : 1) * (side == i ? 0.5f : 0.46f);
                return p;
            }
            void Facet(Vector3 a, Vector3 b, Vector3 c)
            {
                int first = points.Count;
                if (Vector3.Dot(a, Vector3.Cross(b - a, c - a)) < 0) (b, c) = (c, b);
                points.Add(a);
                points.Add(b);
                points.Add(c);
                indices.Add(first);
                indices.Add(first + 1);
                indices.Add(first + 2);
            }
            void Panel(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                Facet(a, b, c);
                Facet(c, d, a);
            }
            for (int corner = 0; corner < 8; corner++)
            {
                Facet(Corner(corner, 0), Corner(corner, 1), Corner(corner, 2));
                for (int i = 0; i < 3; i++)
                {
                    int u = (i + 1) % 3, v = (i + 2) % 3;
                    int opposite = corner | (1 << i);
                    if (corner != opposite)
                        Panel(Corner(corner, u), Corner(corner, v), Corner(opposite, v), Corner(opposite, u));
                    if ((corner & ~(1 << i)) != 0) continue;
                    int right = corner | (1 << u), top = corner | (1 << v);
                    Panel(Corner(corner, i), Corner(right, i), Corner(right | top, i), Corner(top, i));
                }
            }
            var mesh = new Mesh();
            mesh.SetVertices(points);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return PyJointDemo.Store(mesh, "Chamfer");
        }

        Transform Part(Transform root, string name, Paint finish, Vector3 at, Vector3 size, PrimitiveType type = PrimitiveType.Cube)
        {
            var part = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(part.GetComponent<Collider>());
            part.name = name;
            if (type == PrimitiveType.Cube) part.GetComponent<MeshFilter>().sharedMesh = bevel;
            part.GetComponent<MeshRenderer>().sharedMaterial = finish;
            var t = part.transform;
            t.SetParent(root, false);
            t.localPosition = at;
            t.localScale = size;
            return t;
        }

        void Plate(Transform parent, string name, Paint finish, float x, float y, float z, float width, float height, float depth, float angle = 0)
        {
            var item = Part(parent, name, finish, new Vector3(x, y, z), new Vector3(width, height, depth));
            item.localRotation = Quaternion.Euler(0, 0, angle);
        }

        void Disc(Transform parent, string name, Paint finish, float x, float y, float z, float diameter, float thickness)
        {
            var item = Part(parent, name, finish, new Vector3(x, y, z), new Vector3(diameter, thickness / 2, diameter), PrimitiveType.Cylinder);
            item.localRotation = Quaternion.Euler(90, 0, 0);
        }

        public void Stage()
        {
            var camera = new GameObject("Cascade camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(4.8f, 6.25f, -22);
            camera.transform.LookAt(Focus);
            camera.orthographic = true;
            camera.orthographicSize = 4.46f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.025f, 0.065f, 0.09f);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.96f, 0.93f, 0.84f);
            RenderSettings.ambientEquatorColor = new Color(0.5f, 0.68f, 0.72f);
            RenderSettings.ambientGroundColor = new Color(0.26f, 0.29f, 0.4f);
            var key = new GameObject("Warm key").AddComponent<Light>();
            key.type = LightType.Directional;
            key.transform.position = new Vector3(-6, 10, -5);
            key.color = new Color(1f, 0.93f, 0.83f);
            key.shadows = LightShadows.Soft;
            key.intensity = 1.65f;
            key.transform.rotation = Quaternion.Euler(43, -35, 0);
            var fill = new GameObject("Cool rim").AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.transform.position = new Vector3(6, 10, 5);
            fill.color = new Color(0.51f, 0.86f, 1f);
            fill.intensity = 0.9f;
            fill.transform.rotation = Quaternion.Euler(34, 147, 0);
            var root = new GameObject("Clockmaker’s bench").transform;
            Plate(root, "Floor", ink, 0, -1.35f, 0, 60, 0.1f, 70);
            Plate(root, "Backdrop", ink, 0, 3, 5, 45, 16, 0.3f);
            Plate(root, "Pedestal", jade, 0, -0.86f, 0, 13.15f, 0.75f, 2.65f);
            Plate(root, "Lower trim", copper, 0, -1.14f, 0, 13.38f, 0.12f, 2.76f);
            Plate(root, "Foot", ink, 0, -1.26f, 0, 13.61f, 0.17f, 2.95f);
            for (int i = -10; i <= 10; i++)
                Plate(root, "Fluting", i % 10 == 0 ? gold : ink, i * 0.62f, -0.79f, -1.329f, 0.078f, 0.4f, 0.055f);
            for (int i = 0; i < 3; i++)
            {
                float x = 1.2f + i * 1.37f;
                float y = i == 1 ? 3.08f : 3.82f;
                Gear(root, x, y, i == 1 ? 0.94f : 0.65f);
            }
        }

        void Gear(Transform root, float x, float y, float radius)
        {
            Disc(root, "Gear rim", copper, x, y, 2.6f, radius * 1.84f, 0.14f);
            Disc(root, "Recess", jade, x, y, 2.5f, radius * 1.56f, 0.09f);
            Disc(root, "Bearing", gold, x, y, 2.4f, radius * 0.55f, 0.18f);
            Disc(root, "Pin", ink, x, y, 2.29f, radius * 0.25f, 0.08f);
            for (int i = 0; i < 16; i++)
            {
                float angle = i * 22.5f;
                float a = angle * Mathf.Deg2Rad;
                Plate(root, "Tooth", copper, x + Mathf.Sin(a) * radius * 0.945f, y - Mathf.Cos(a) * radius * 0.945f,
                    2.6f, radius * 0.16f, radius * 0.2f, 0.135f, angle);
                if (i % 2 == 0) Disc(root, "Cutout", ink, x + Mathf.Sin(a) * radius * 0.54f,
                    y - Mathf.Cos(a) * radius * 0.54f, 2.44f, 0.26f * radius, 0.05f);
            }
        }

        public void Deck(Transform deck)
        {
            Plate(deck, "Base rail", ink, 0, -0.055f, 0, 13.8f, 0.39f, 2.9f);
            Plate(deck, "Green felt", sea, 0, 0.185f, 0, 13.8f, 0.13f, 2.86f);
            Plate(deck, "Brass trim", gold, 0, 0.109f, -1.453f, 13.69f, 0.062f, 0.038f);
            for (int i = -24; i <= 24; i++)
                Plate(deck, "Scale", i % 4 == 0 ? cream : jade, i * 0.267f, 0.257f, -1.17f,
                    0.034f, 0.016f, i % 4 == 0 ? 0.27f : 0.14f);
            for (int i = 0; i < PyJointDemo.TileCount; i++)
                Plate(deck, "Domino mark", i == 0 ? red : mint, -0.14f + i * 0.61f, 0.255f, -0.61f, 0.21f, 0.012f, 0.07f);
        }

        public void Dial(Transform hub)
        {
            Plate(hub, "Bearing stand", jade, 0, -1.87f, 1.12f, 0.98f, 4.15f, 0.44f);
            foreach (float x in new[] { -0.38f, 0.38f })
                Plate(hub, "Brass fillet", copper, x, -1.9f, 0.9f, 0.044f, 3.8f, 0.08f);
            Disc(hub, "Case", copper, 0, 0, 0.79f, 3.12f, 0.44f);
            Disc(hub, "Bezel", gold, 0, 0, 0.55f, 3.02f, 0.15f);
            Disc(hub, "Face", ink, 0, 0, 0.46f, 2.88f, 0.08f);
            Disc(hub, "Inner ring", jade, 0, 0, 0.4f, 2.18f, 0.06f);
            for (int i = 0; i < 72; i++)
            {
                float angle = i * 5;
                float a = angle * Mathf.Deg2Rad;
                bool major = i % 6 == 0;
                float radius = major ? 1.23f : 1.314f;
                bool stop = i == 61 || i == 8;
                Plate(hub, "Minute track", stop ? red : major ? cream : gold, Mathf.Sin(a) * radius, -Mathf.Cos(a) * radius, 0.39f,
                    stop ? 0.09f : major ? 0.066f : 0.028f, stop ? 0.43f : major ? 0.32f : 0.13f, 0.056f, angle);
            }
            Disc(hub, "Socket", gold, 0, 0, 0.22f, 0.61f, 0.28f);
            for (int i = -11; i <= 8; i++)
            {
                float a = i * 5 * Mathf.Deg2Rad;
                Disc(hub, "Sweep", i == -11 || i == 8 ? red : mint, Mathf.Sin(a) * 3, -Mathf.Cos(a) * 3, 0.58f, i % 4 == 0 ? 0.1f : 0.053f, 0.048f);
            }
        }

        public void Pendulum(Transform arm)
        {
            Plate(arm, "Rod", gold, 0, 1.62f, 0, 0.194f, 2.88f, 0.14f);
            Plate(arm, "Spine", jade, 0, 1.65f, -0.075f, 0.082f, 2.45f, 0.022f);
            Disc(arm, "Hub", ink, 0, 3, -0.1f, 0.495f, 0.22f);
            Disc(arm, "Bearing", red, 0, 3, -0.214f, 0.38f, 0.08f);
            Disc(arm, "Index", cream, 0, 3, -0.263f, 0.156f, 0.04f);
            Part(arm, "Bob", red, Vector3.zero, Vector3.one * 0.94f, PrimitiveType.Sphere);
            Disc(arm, "Medallion", gold, 0, 0, -0.403f, 0.57f, 0.18f);
            Disc(arm, "Enamel", ink, 0, 0, -0.495f, 0.43f, 0.038f);
            Plate(arm, "Diamond", cream, 0, 0, -0.53f, 0.2f, 0.2f, 0.035f, 45);
        }

        public void Tile(Transform tile, int i)
        {
            var finish = i == 0 ? red : i == PyJointDemo.TileCount - 1 ? gold : i % 2 == 0 ? cream : jade;
            var dots = finish == jade || finish == red ? cream : ink;
            Plate(tile, "Tile", finish, 0, 0, 0, 0.24f, 1.82f, 0.75f);
            Plate(tile, "Divider", dots, 0, 0, -0.378f, 0.195f, 0.034f, 0.015f);
            for (int half = 0; half < 2; half++)
            {
                int n = (i + half) % 3 + 1;
                for (int k = 0; k < n; k++)
                    Disc(tile, "Pip", dots, 0, (half == 0 ? 0.45f : -0.45f) + (k - (n - 1) * 0.5f) * 0.215f, -0.38f, 0.109f, 0.02f);
            }
        }
    }
}
