using System.Collections.Generic;
using Py.Unity;
using UnityEngine;
using UnityEngine.Rendering;
using Paint = UnityEngine.Material;

namespace Py.Timeline
{
    sealed class DriveLook
    {
        public static readonly Vector3 Focus = new Vector3(2f, 0.15f, 12.5f);
        readonly Paint black = Colour("Rubber", "#14182D");
        readonly Paint graphite = Colour("Graphite", "#292E48", 0.25f);
        readonly Paint pavement = Colour("Tarmac", "#424D69");
        readonly Paint steel = Colour("Alloy", "#BDDBED", 0.55f);
        readonly Paint milk = Colour("Porcelain", "#FFFBDF", 0, 0.15f);
        readonly Paint yellow = Colour("Lemon", "#FFDE36", 0.1f, 0.22f);
        readonly Paint red = Colour("Dragon fruit", "#F52256", 0.1f, 0.16f);
        readonly Paint orange = Colour("Tangerine", "#FF641E", 0, 0.24f);
        readonly Paint cyan = Colour("Lagoon", "#1DE6EE", 0.12f, 0.25f);
        readonly Paint blue = Colour("Petrol", "#125C79", 0.18f);
        readonly Paint green = Colour("Pistachio", "#A9F75D", 0, 0.25f);
        static readonly Quaternion Axle = Quaternion.Euler(0, 0, -90);
        Model tyre, cones, walls;

        static Paint Colour(string name, string hex, float metal = 0, float glow = 0)
        {
            ColorUtility.TryParseHtmlString(hex, out var colour);
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var paint = new Paint(shader) { color = colour, enableInstancing = true };
            paint.SetFloat("_Metallic", metal);
            paint.SetFloat(paint.HasProperty("_Smoothness") ? "_Smoothness" : "_Glossiness", 0.28f);
            if (glow > 0)
            {
                paint.EnableKeyword("_EMISSION");
                paint.SetColor("_EmissionColor", colour.linear * glow);
            }
            return PyDriveDemo.Store(paint, name, ".mat");
        }

        sealed class Model
        {
            readonly List<Vector3> vertices = new List<Vector3>();
            readonly Dictionary<Paint, List<int>> surfaces = new Dictionary<Paint, List<int>>();
            Mesh mesh;
            Paint[] palette;

            void Quad(Paint paint, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
            {
                if (!surfaces.TryGetValue(paint, out var faces)) surfaces.Add(paint, faces = new List<int>());
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0) (b, d) = (d, b);
                int first = vertices.Count;
                vertices.Add(a);
                vertices.Add(b);
                vertices.Add(c);
                vertices.Add(d);
                faces.Add(first);
                faces.Add(first + 1);
                faces.Add(first + 2);
                faces.Add(first);
                faces.Add(first + 2);
                faces.Add(first + 3);
            }

            public void Box(Paint paint, Vector3 centre, Vector3 size, Quaternion? turn = null)
            {
                var q = turn ?? Quaternion.identity;
                var x = q * Vector3.right * (0.5f * size.x);
                var y = q * Vector3.up * (0.5f * size.y);
                var z = q * Vector3.forward * (0.5f * size.z);
                void Face(Vector3 normal, Vector3 u, Vector3 v)
                {
                    var c = centre + normal;
                    Quad(paint, c - u - v, c + u - v, c + u + v, c - u + v, normal);
                }
                Face(x, y, z);
                Face(-x, y, z);
                Face(y, z, x);
                Face(-y, z, x);
                Face(z, x, y);
                Face(-z, x, y);
            }

            public void Drum(Paint paint, Vector3 centre, float radius, float height, float hole = 0,
                float top = -1f, Quaternion? turn = null, int sides = 16)
            {
                var q = turn ?? Quaternion.identity;
                var up = q * Vector3.up;
                var low = centre - up * (height * 0.5f);
                var high = centre + up * (height * 0.5f);
                if (top < 0) top = radius;
                Vector3 Spoke(int i) => q * new Vector3(Mathf.Cos(i * 2 * Mathf.PI / sides), 0, Mathf.Sin(i * 2 * Mathf.PI / sides));
                for (int i = 0; i < sides; i++)
                {
                    var a = Spoke(i);
                    var b = Spoke(i + 1);
                    Quad(paint, low + a * radius, low + b * radius, high + b * top, high + a * top, a + b);
                    Quad(paint, low + a * radius, low + b * radius, low + b * hole, low + a * hole, -up);
                    Quad(paint, high + a * top, high + b * top, high + b * hole, high + a * hole, up);
                    if (hole > 0) Quad(paint, low + a * hole, low + b * hole, high + b * hole, high + a * hole, -a - b);
                }
            }

            public void Attach(GameObject target, string name)
            {
                if (!mesh)
                {
                    mesh = new Mesh { subMeshCount = surfaces.Count };
                    mesh.SetVertices(vertices);
                    palette = new Paint[surfaces.Count];
                    int index = 0;
                    foreach (var pair in surfaces)
                    {
                        palette[index] = pair.Key;
                        mesh.SetTriangles(pair.Value, index++);
                    }
                    mesh.RecalculateNormals();
                    mesh.RecalculateBounds();
                    PyDriveDemo.Store(mesh, name);
                }
                target.AddComponent<MeshFilter>().sharedMesh = mesh;
                target.AddComponent<MeshRenderer>().sharedMaterials = palette;
            }
        }

        public void Road(GameObject deck)
        {
            var road = new Model();
            road.Box(pavement, Vector3.zero, new Vector3(13, 0.5f, 35));
            road.Box(black, Vector3.down * 0.3f, new Vector3(12.8f, 0.32f, 34.8f));
            void PaintLine(Paint paint, float x, float z, float width, float depth, float yaw = 0)
            {
                road.Box(paint, new Vector3(x - 2, 0.255f, z - 12.5f), new Vector3(width, 0.012f, depth), Quaternion.Euler(0, yaw, 0));
            }
            for (int side = -1; side <= 1; side += 2)
            {
                PaintLine(milk, 2 + side * 4.85f, 12.5f, 0.075f, 34.6f);
                PaintLine(blue, 2 + side * 5.65f, 12.5f, 1.32f, 35);
                for (int i = 0; i < 35; i++)
                    PaintLine(i % 2 == 0 ? cyan : milk, 2 + side * 6.4f, i - 4.5f, 0.2f, 1);
                PaintLine(green, side * 1.65f, PyDriveDemo.Bay, 0.13f, 5.6f);
                PaintLine(green, 0, PyDriveDemo.Bay + side * 2.8f, 3.43f, 0.13f);
                PaintLine(milk, side * 1.25f, 0, 0.08f, 4.4f);
                for (int j = 0; j < 3; j++)
                    PaintLine(yellow, 5.9f, 19f + j * 0.76f, 1.2f, 0.3f, -35f);
            }
            for (int x = 0; x < 12; x++)
                for (int z = 0; z < 2; z++)
                    PaintLine((x + z) % 2 == 0 ? milk : black, -2.2f + x * 0.4f, 2.65f + z * 0.4f, 0.4f, 0.4f);
            void Arrow(float x, float z, float heading)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    var d = Quaternion.Euler(0, heading, 0) * new Vector3(side * 0.29f, 0, 0);
                    PaintLine(cyan, x + d.x, z + d.z, 0.18f, 0.9f, heading - 46f * side);
                }
            }
            Arrow(1.55f, 4.65f, 29f);
            Arrow(3.05f, 7.3f, 20f);
            Arrow(4f, 11.3f, 0f);
            Arrow(3.6f, 14f, -22f);
            Arrow(2.5f, 17.1f, -38f);
            Arrow(0.8f, 19.5f, -25f);
            road.Attach(deck, "Painted circuit");
        }

        public void Wall(GameObject target)
        {
            if (walls == null)
            {
                walls = new Model();
                for (int i = 0; i < 4; i++)
                {
                    float z = i - 1.5f;
                    walls.Drum(black, new Vector3(0, -0.3f, z), 0.495f, 0.29f, 0.25f);
                    walls.Drum(i % 2 == 0 ? red : milk, new Vector3(0, 0, z), 0.495f, 0.29f, 0.25f);
                    walls.Drum(graphite, new Vector3(0, 0.3f, z), 0.495f, 0.29f, 0.25f);
                    walls.Drum(black, new Vector3(0, 0.45f, z), 0.44f, 0.012f, 0.31f);
                }
            }
            walls.Attach(target, "Tyre stacks");
        }

        public void Cone(GameObject target)
        {
            if (cones == null)
            {
                cones = new Model();
                cones.Box(black, Vector3.down * 0.36f, new Vector3(0.62f, 0.08f, 0.62f));
                cones.Box(orange, Vector3.down * 0.305f, new Vector3(0.57f, 0.04f, 0.57f));
                cones.Drum(orange, Vector3.down * 0.15f, 0.26f, 0.28f, top: 0.18f);
                cones.Drum(milk, Vector3.up * 0.08f, 0.18f, 0.18f, top: 0.13f);
                cones.Drum(orange, Vector3.up * 0.285f, 0.13f, 0.23f, top: 0.062f);
            }
            cones.Attach(target, "Striped cone");
        }

        Model Wheel()
        {
            var model = new Model();
            model.Drum(black, Vector3.zero, 0.35f, 0.25f, 0.204f, turn: Axle, sides: 24);
            model.Drum(steel, Vector3.zero, 0.207f, 0.26f, 0.172f, turn: Axle);
            model.Drum(graphite, Vector3.zero, 0.174f, 0.205f, turn: Axle);
            model.Drum(yellow, Vector3.zero, 0.073f, 0.292f, turn: Axle, sides: 8);
            for (int i = 0; i < 4; i++)
                model.Box(steel, Vector3.zero, new Vector3(0.239f, 0.36f, 0.035f), Quaternion.Euler(i * 45f, 0, 0));
            return model;
        }

        public void Kart(GameObject target, PyVehicleAsset profile)
        {
            var car = new Model();
            void Panel(Paint paint, float x, float y, float z, float width, float height, float depth, float angle = 0)
            {
                car.Box(paint, new Vector3(x, y, z), new Vector3(width, height, depth), Quaternion.Euler(angle, 0, 0));
            }
            Panel(black, 0, -0.37f, 0, 1.18f, 0.16f, 3.46f);
            Panel(red, 0, -0.13f, -0.38f, 1.18f, 0.42f, 2.65f);
            Panel(red, 0, -0.12f, 1.15f, 0.84f, 0.29f, 1.5f, 9);
            Panel(yellow, 0, 0.029f, 1.15f, 0.17f, 0.015f, 1.51f, 9);
            Panel(black, 0, -0.415f, 1.89f, 1.76f, 0.085f, 0.42f);
            Panel(red, 0, -0.32f, 1.91f, 1.7f, 0.12f, 0.32f, -12);
            Panel(black, 0, -0.02f, -0.12f, 0.86f, 0.32f, 1.13f);
            Panel(graphite, 0, 0.24f, -0.61f, 0.79f, 0.57f, 0.13f, -12);
            Panel(blue, 0, 0.19f, 0.41f, 0.83f, 0.25f, 0.1f, -25);
            Panel(cyan, 0, 0.314f, 0.35f, 0.85f, 0.04f, 0.105f, -25);
            Panel(black, 0, 0.41f, -1.8f, 1.81f, 0.1f, 0.44f, -8);
            Panel(yellow, 0, 0.465f, -1.81f, 1.75f, 0.026f, 0.22f, -8);
            for (int side = -1; side <= 1; side += 2)
            {
                Panel(red, side * 0.68f, -0.15f, -0.04f, 0.39f, 0.41f, 1.74f);
                Panel(yellow, side * 0.88f, -0.09f, -0.05f, 0.02f, 0.11f, 1.67f);
                Panel(black, side * 0.69f, 0.065f, -0.44f, 0.27f, 0.025f, 0.62f);
                for (int i = 0; i < 4; i++) Panel(steel, side * 0.69f, 0.09f, -0.66f + i * 0.14f, 0.22f, 0.04f, 0.044f, -23);
                Panel(cyan, side * 0.83f, -0.25f, 1.89f, 0.07f, 0.34f, 0.43f);
                Panel(milk, side * 0.28f, -0.2f, 1.895f, 0.21f, 0.1f, 0.032f);
                Panel(graphite, side * 0.42f, 0.15f, -1.68f, 0.075f, 0.59f, 0.19f, -19);
                Panel(red, side * 0.87f, 0.41f, -1.81f, 0.08f, 0.29f, 0.58f);
                car.Drum(steel, new Vector3(side * 0.33f, -0.28f, -1.8f), 0.113f, 0.48f, 0.075f, turn: Quaternion.Euler(90, 0, 0));
            }
            car.Drum(yellow, new Vector3(0, 0.235f, -0.2f), 0.3f, 0.25f, top: 0.23f);
            car.Drum(cyan, new Vector3(0, 0.443f, -0.21f), 0.241f, 0.2f, top: 0.27f);
            car.Drum(black, new Vector3(0, 0.575f, -0.19f), 0.278f, 0.149f);
            car.Drum(cyan, new Vector3(0, 0.717f, -0.21f), 0.276f, 0.16f, top: 0.176f);
            Panel(milk, 0, 0.803f, -0.21f, 0.06f, 0.018f, 0.328f);
            Panel(steel, -0.07f, 0.592f, 0.077f, 0.17f, 0.022f, 0.018f);
            car.Attach(target, "Kart body and pilot");
            tyre ??= Wheel();
            var visuals = target.AddComponent<PyWheelVisuals>();
            visuals.Hubs = new Transform[profile.Wheels.Length];
            for (int i = 0; i < profile.Wheels.Length; i++)
            {
                var hub = new GameObject("Wheel " + i);
                hub.transform.SetParent(target.transform, false);
                hub.transform.localPosition = profile.Wheels[i].Position - Vector3.up * profile.SuspensionLength;
                tyre.Attach(hub, "Kart wheel");
                visuals.Hubs[i] = hub.transform;
            }
        }

        public void Stage()
        {
            var camera = new GameObject("Circuit view", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.position = Focus + new Vector3(34f, 35f, -8f);
            camera.transform.LookAt(Focus);
            camera.orthographic = true;
            camera.orthographicSize = 11.55f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.047f, 0.12f, 0.18f);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.84f, 0.93f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.61f, 0.73f, 0.87f);
            RenderSettings.ambientGroundColor = new Color(0.32f, 0.29f, 0.47f);
            var key = new GameObject("Afternoon sun").AddComponent<Light>();
            key.type = LightType.Directional;
            key.transform.position = new Vector3(-10, 26, -7);
            key.shadows = LightShadows.Soft;
            key.color = new Color(1f, 0.92f, 0.82f);
            key.intensity = 1.56f;
            key.transform.rotation = Quaternion.Euler(48, -58, 0);
            var fill = new GameObject("Cool fill").AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.transform.position = new Vector3(8, 26, 8);
            fill.color = new Color(0.66f, 0.84f, 1f);
            fill.intensity = 0.62f;
            fill.transform.rotation = Quaternion.Euler(37, 122, 0);
        }
    }
}
