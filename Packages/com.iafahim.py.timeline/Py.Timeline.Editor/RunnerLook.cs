using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Paint = UnityEngine.Material;

namespace Py.Timeline
{
    sealed class RunnerLook
    {
        public static readonly Vector3 Focus = new Vector3(0, 1.18f, 0);
        readonly Paint night = Colour("Indigo", "#1E1C43");
        readonly Paint iron = Colour("Blue steel", "#3C426E");
        readonly Paint edge = Colour("Periwinkle", "#8189C0");
        readonly Paint jade = Colour("Lagoon", "#037783");
        readonly Paint pool = Colour("Pool", "#0CE1C8");
        readonly Paint ice = Colour("Glow", "#AFFFF2", true);
        readonly Paint shell = Colour("Apricot", "#FFA22F");
        readonly Paint lemon = Colour("Sunlight", "#FFDA48", true);
        readonly Paint red = Colour("Poppy", "#FF443D");
        readonly Paint cherry = Colour("Mulberry", "#A7295B");
        readonly Paint snow = Colour("Almond", "#FFF5D9", true);

        static Paint Colour(string name, string html, bool flat = false)
        {
            ColorUtility.TryParseHtmlString(html, out var value);
            var shader = Shader.Find(flat ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit")
                ?? Shader.Find(flat ? "Unlit/Color" : "Standard");
            var paint = new Paint(shader) { color = value, enableInstancing = true };
            if (!flat)
            {
                paint.SetFloat(paint.HasProperty("_Smoothness") ? "_Smoothness" : "_Glossiness", 0.23f);
                paint.EnableKeyword("_EMISSION");
                paint.SetColor("_EmissionColor", value.linear * 0.22f);
            }
            return PyRunnerDemo.Store(paint, name, ".mat");
        }

        sealed class Model
        {
            readonly List<Vector3> points = new List<Vector3>();
            readonly Dictionary<Paint, List<int>> faces = new Dictionary<Paint, List<int>>();

            void Face(Paint colour, Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
            {
                if (!faces.TryGetValue(colour, out var indices)) faces.Add(colour, indices = new List<int>());
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0) (b, c) = (c, b);
                int index = points.Count;
                points.Add(a);
                points.Add(b);
                points.Add(c);
                indices.Add(index);
                indices.Add(index + 1);
                indices.Add(index + 2);
            }

            public void Triangle(Paint colour, float z, float ax, float ay, float bx, float by, float cx, float cy) =>
                Face(colour, new Vector3(ax, ay, z), new Vector3(bx, by, z), new Vector3(cx, cy, z), Vector3.back);

            public void Plate(Paint colour, float x, float y, float z, float w, float h, float depth = 0.04f, float angle = 0f, float round = 0.03f)
            {
                float r = Mathf.Min(Mathf.Min(w, h) * 0.5f, round);
                var q = Quaternion.Euler(0f, 0f, angle);
                var centre = new Vector3(x, y, z - depth * 0.5f);
                var dz = Vector3.forward * depth;
                int steps = r == 0 ? 1 : r < 0.08f ? 3 : 8;
                Vector3 Rim(int i)
                {
                    int corner = i / steps;
                    float a = (corner + (steps == 1 ? 0 : (i % steps) / (steps - 1f))) * Mathf.PI * 0.5f;
                    float dx = (w * 0.5f - r) * (corner == 0 || corner == 3 ? 1 : -1);
                    float dy = (h * 0.5f - r) * (corner < 2 ? 1 : -1);
                    return centre + q * new Vector3(dx + r * Mathf.Cos(a), dy + r * Mathf.Sin(a), 0);
                }
                var a = Rim(steps * 4 - 1);
                for (int i = 0; i < steps * 4; i++)
                {
                    var b = Rim(i);
                    if ((a - b).sqrMagnitude > 1e-10f)
                    {
                        Face(colour, centre, a, b, Vector3.back);
                        if (depth > 0)
                        {
                            Face(colour, centre + dz, a + dz, b + dz, Vector3.forward);
                            var normal = Vector3.Cross(b - a, dz);
                            Face(colour, a, b, b + dz, normal);
                            Face(colour, b + dz, a + dz, a, normal);
                        }
                    }
                    a = b;
                }
            }

            public void Disc(Paint colour, float x, float y, float z, float diameter, float depth = 0.04f) =>
                Plate(colour, x, y, z, diameter, diameter, depth, 0, diameter * 0.5f);

            public void Attach(GameObject parent, string name, float yaw = 0)
            {
                var mesh = new Mesh { subMeshCount = faces.Count };
                mesh.SetVertices(points);
                var palette = new Paint[faces.Count];
                int i = 0;
                foreach (var pair in faces)
                {
                    palette[i] = pair.Key;
                    mesh.SetTriangles(pair.Value, i++);
                }
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                var child = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                child.transform.SetParent(parent.transform, false);
                child.transform.localRotation = Quaternion.Euler(0, yaw, 0);
                child.GetComponent<MeshFilter>().sharedMesh = PyRunnerDemo.Store(mesh, name);
                child.GetComponent<MeshRenderer>().sharedMaterials = palette;
            }
        }

        public void Stage()
        {
            var camera = new GameObject("Pass camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(1.55f, 4.4f, -24);
            camera.transform.LookAt(Focus);
            camera.orthographic = true;
            camera.orthographicSize = 4.25f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            ColorUtility.TryParseHtmlString("#FFA385", out var sky);
            camera.backgroundColor = sky;
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(1f, 0.91f, 0.86f);
            RenderSettings.ambientEquatorColor = new Color(0.72f, 0.76f, 0.94f);
            RenderSettings.ambientGroundColor = new Color(0.43f, 0.39f, 0.66f);
            var key = new GameObject("First light").AddComponent<Light>();
            key.type = LightType.Directional;
            key.transform.position = new Vector3(-12, 12, -9);
            key.transform.rotation = Quaternion.Euler(38, -28, 0);
            key.color = new Color(1f, 0.89f, 0.77f);
            key.intensity = 1.3f;
            key.shadows = LightShadows.Soft;
            RenderSettings.sun = key;
            var panorama = new GameObject("Morning on the ridge");
            panorama.transform.SetPositionAndRotation(Focus + camera.transform.forward * 9 - camera.transform.up * Focus.y,
                camera.transform.rotation);
            Valley(panorama);
            var guide = new Model();
            guide.Plate(night, -0.325f, 0.02f, 0.6f, 2.8f, 0.19f, 0.16f, 25.87f);
            guide.Plate(edge, -0.325f, 0.02f, 0.5f, 2.8f, 0.065f, 0.04f, 25.87f);
            for (int i = -1; i <= 1; i += 2)
            {
                float x = -0.325f + i * 1.19f, y = 0.02f + i * 0.578f;
                guide.Disc(night, x, y, 0.55f, 0.36f, 0.2f);
                guide.Disc(ice, x, y, 0.42f, 0.17f);
            }
            guide.Attach(new GameObject("Ferry guide"), "Diagonal rail");
        }

        void Valley(GameObject parent)
        {
            var m = new Model();
            var peach = Colour("Peach", "#FFBD8D", true);
            var mist = Colour("Honey", "#FFD29F", true);
            var cloud = Colour("Cloud", "#FFE6BE", true);
            var horizon = Colour("Heather", "#CD8DA6", true);
            var light = Colour("Rose quartz", "#EFABA4", true);
            var far = Colour("Orchid", "#AC7EAA", true);
            var rock = Colour("Bluebell", "#786DA1", true);
            var slope = Colour("Dusk", "#565687", true);
            var pines = Colour("Pines", "#3A3A66", true);
            var brush = Colour("Juniper", "#2B2A53", true);
            m.Plate(Colour("Dawn", "#FFA385", true), 0, 4f, 1.1f, 40, 30, 0);
            m.Plate(peach, 0, -1, 1, 40, 10.45f, 0);
            m.Plate(mist, 0, -1, 0.95f, 40, 8.5f, 0);
            m.Disc(cloud, -3.14f, 3.54f, 0.9f, 2.72f, 0);
            m.Disc(snow, -3.14f, 3.54f, 0.85f, 2.38f, 0);
            void Cloud(float x, float y, float size)
            {
                m.Plate(cloud, x, y, 0.8f, size * 2.5f, 0.18f * size, 0, 0, 0.2f);
                m.Plate(cloud, x - size * 0.2f, y + size * 0.1f, 0.79f, size, 0.26f * size, 0, 0, 0.2f);
                m.Plate(cloud, x + size * 1.6f, y, 0.78f, 0.46f * size, 0.055f * size, 0);
            }
            Cloud(-5.1f, 3.54f, 1.2f);
            Cloud(-1.65f, 2.87f, 0.73f);
            Cloud(1.5f, 4.43f, 1.1f);
            Cloud(6.1f, 3.76f, 0.8f);
            void Peak(float x, float y, float w, float z, Paint sun, Paint shade)
            {
                m.Triangle(sun, z, x - w, -4f, x, y, x + w * 0.2f, -4f);
                m.Triangle(shade, z, x + w * 0.2f, -4f, x, y, x + w, -4f);
            }
            Peak(-6.38f, 4.28f, 7.8f, 0.7f, light, horizon);
            Peak(1.15f, 3.68f, 8.9f, 0.65f, light, horizon);
            Peak(2.82f, 3.32f, 7.75f, 0.6f, light, horizon);
            Peak(-1.85f, 1.7f, 7.5f, 0.56f, horizon, far);
            Peak(-7.7f, 3.55f, 8.4f, 0.5f, far, rock);
            Peak(7.28f, 3.72f, 8.3f, 0.45f, far, rock);
            Peak(2.22f, 0.6f, 6.8f, 0.4f, far, rock);
            Peak(-4.35f, 0.72f, 8.1f, 0.35f, rock, slope);
            Peak(6f, 1.64f, 8f, 0.31f, slope, pines);
            for (int row = 0; row < 2; row++)
            {
                var colour = row == 0 ? pines : brush;
                float z = 0.2f - row * 0.1f;
                for (int i = -36; i <= 36; i++)
                {
                    float x = i * 0.3f + row * 0.13f;
                    float y = -2.2f + 0.033f * x * x + 0.38f * Mathf.Sin(x * 1.3f + row * 0.4f) - row * 0.82f;
                    float h = 0.52f + 0.42f * Mathf.Cos(i * 13.73f + row);
                    m.Plate(colour, x, y - 3f, z, 0.47f, 6f, 0, 0, 0);
                    m.Triangle(colour, z, x - 0.34f, y - 0.3f, x, y + h, x + 0.34f, y - 0.3f);
                }
            }
            m.Attach(parent, "Sunrise");
        }

        public void Station(GameObject actor, float width, bool finish)
        {
            var m = new Model();
            float length = finish ? 4.7f : 3.6f;
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * (width * 0.5f - 0.44f);
                m.Plate(night, x, -length * 0.5f, 0.16f, 0.39f, length, 0.66f);
                m.Plate(iron, x, -length * 0.5f, -0.2f, 0.17f, length);
                m.Plate(iron, 0, -1.26f, 0.25f + s * 0.05f, width, 0.15f, 0.08f, s * 35f);
                m.Plate(edge, x, -0.59f, -0.24f, 0.46f, 0.19f);
                m.Disc(iron, x, -0.56f, -0.29f, 0.13f);
            }
            m.Plate(night, 0, -0.12f, 0, width, 0.51f, 1.68f, 0, 0.1f);
            m.Plate(iron, 0, -0.098f, -0.845f, width - 0.2f, 0.23f);
            m.Plate(finish ? jade : cherry, 0, 0.11f, 0, width, 0.21f, 1.7f);
            m.Plate(finish ? pool : shell, 0, 0.2f, 0, width, 0.1f, 1.72f);
            m.Plate(finish ? ice : lemon, 0, 0.195f, -0.87f, width - 0.04f, 0.046f);
            for (int i = 0; i < 9; i++)
                m.Plate(night, (i - 4) * (width - 0.6f) / 8f, -0.105f, -0.88f, 0.16f, 0.13f, 0.04f, 26f);
            if (finish)
            {
                m.Plate(night, 1.46f, 1.45f, 0.63f, 0.09f, 2.4f);
                m.Disc(lemon, 1.46f, 2.69f, 0.63f, 0.18f, 0.1f);
                for (int i = 0; i < 5; i++)
                    for (int j = 0; j < 3; j++)
                        m.Plate((i + j) % 2 == 0 ? snow : night, 1.325f - i * 0.18f, 2.44f - j * 0.18f,
                            0.63f, 0.18f, 0.18f, 0.04f, 0, 0);
                m.Plate(ice, 1.03f, 0.26f, 0, 0.8f, 0.018f, 1.7f);
            }
            else
            {
                m.Plate(lemon, 1.41f, 0.26f, 0, 0.155f, 0.018f, 1.7f);
                m.Plate(lemon, 1.41f, 0.128f, -0.9f, 0.155f, 0.25f);
                for (int i = 0; i < 3; i++)
                    Chevron(m, snow, 0.32f + i * 0.34f, -0.1f, -0.92f, 0.8f);
            }
            m.Attach(actor, finish ? "Summit tower" : "Launch tower");
        }

        static void Chevron(Model m, Paint colour, float x, float y, float z, float size)
        {
            for (int s = -1; s <= 1; s += 2)
                m.Plate(colour, x, y + s * 0.067f * size, z, 0.21f * size, 0.075f * size, 0.032f, -s * 45f);
        }

        public void Ferry(GameObject actor)
        {
            var m = new Model();
            m.Plate(night, 0, -0.02f, 0, 2.2f, 0.46f, 1.68f, 0, 0.13f);
            m.Plate(jade, 0, -0.045f, -0.82f, 2.06f, 0.31f, 0.12f, 0, 0.09f);
            m.Plate(pool, 0, 0.165f, 0, 2.2f, 0.17f, 1.7f);
            m.Plate(ice, 0, 0.175f, -0.88f, 2.12f, 0.062f);
            m.Plate(night, 0, -0.36f, 0.48f, 0.74f, 0.42f, 0.28f);
            m.Disc(jade, 0, -0.53f, 0.27f, 0.45f, 0.18f);
            m.Disc(ice, 0, -0.53f, 0.16f, 0.19f);
            for (int i = -1; i <= 1; i++) Chevron(m, ice, 0.34f * i, -0.05f, -0.92f, 0.96f);
            for (int s = -1; s <= 1; s += 2) m.Disc(lemon, s * 0.835f, -0.047f, -0.91f, 0.15f);
            m.Attach(actor, "Cable shuttle");
        }

        public void Shutter(GameObject actor)
        {
            var m = new Model();
            for (int s = -1; s <= 1; s += 2)
            {
                m.Plate(night, s * 0.33f, 2.23f, 0.36f, 0.16f, 4.14f, 0.18f);
                m.Plate(edge, s * 0.33f, 2.23f, 0.24f, 0.065f, 4.14f);
                m.Plate(cherry, s * 0.33f, 0.46f, 0.31f, 0.31f, 0.35f, 0.49f);
            }
            m.Plate(night, 0, 0, 0, 1.15f, 0.7f, 1.7f, 0, 0.08f);
            m.Plate(red, 0, 0.04f, -0.84f, 1.08f, 0.53f, 0.13f, 0, 0.095f);
            m.Plate(cherry, 0, -0.245f, 0, 1.13f, 0.18f, 1.73f);
            m.Plate(lemon, 0, -0.293f, -0.89f, 1.055f, 0.065f);
            for (int i = -1; i <= 1; i += 2)
                m.Plate(snow, i * 0.105f, 0.05f, -0.945f, 0.38f, 0.108f, 0.045f, i * 43f);
            m.Attach(actor, "Clearance signal");
        }

        public void Rescue(GameObject actor)
        {
            var m = new Model();
            m.Plate(night, 0, -0.025f, 0, 3.8f, 0.27f, 1.68f, 0, 0.1f);
            m.Plate(cherry, 0, 0.08f, 0, 3.8f, 0.15f, 1.71f);
            m.Plate(red, 0, 0.141f, 0, 3.72f, 0.04f, 1.73f);
            m.Plate(cherry, 0, -0.062f, -0.88f, 0.6f, 0.42f, 0.086f, 0, 0.1f);
            m.Plate(snow, 0, -0.05f, -0.94f, 0.29f, 0.087f);
            m.Plate(snow, 0, -0.05f, -0.94f, 0.087f, 0.29f);
            for (int s = -1; s <= 1; s += 2)
                m.Plate(iron, s * 1.38f, -0.64f, 0, 0.16f, 1.12f, 0.4f);
            m.Attach(actor, "Safety stop");
        }

        public void Courier(GameObject actor)
        {
            var m = new Model();
            m.Disc(night, 0, 0.255f, 0, 0.51f, 0.38f);
            m.Disc(jade, 0, 0.255f, -0.2f, 0.33f);
            m.Disc(ice, 0, 0.255f, -0.23f, 0.245f);
            m.Disc(night, 0, 0.255f, -0.26f, 0.14f);
            m.Plate(red, -0.408f, 0.595f, 0, 0.59f, 0.135f, 0.17f, -12f);
            m.Plate(cherry, -0.647f, 0.68f, -0.015f, 0.26f, 0.115f, 0.16f, 16f);
            m.Plate(night, 0, 0.683f, 0, 0.81f, 0.714f, 0.49f, 0, 0.28f);
            m.Plate(shell, -0.012f, 0.701f, -0.02f, 0.746f, 0.629f, 0.53f, 0, 0.24f);
            m.Plate(lemon, -0.09f, 0.945f, -0.285f, 0.299f, 0.063f, 0.04f, 6f);
            m.Plate(night, 0.128f, 0.704f, -0.296f, 0.543f, 0.319f, 0.14f, 0, 0.158f);
            m.Plate(jade, 0.128f, 0.704f, -0.371f, 0.45f, 0.236f, 0.04f, 0, 0.117f);
            m.Plate(ice, 0.145f, 0.704f, -0.411f, 0.068f, 0.157f);
            m.Plate(ice, 0.278f, 0.704f, -0.411f, 0.068f, 0.157f);
            m.Disc(cherry, -0.267f, 0.69f, -0.31f, 0.304f, 0.1f);
            m.Disc(red, -0.267f, 0.69f, -0.37f, 0.226f);
            m.Disc(snow, -0.267f, 0.69f, -0.404f, 0.092f);
            m.Attach(actor, "Pip shell", -90);
        }
    }
}
