using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Studio.PyDemo
{
    sealed class LaggyCircuit : IDisposable
    {
        readonly StudioLaggyRaceSettings art;
        readonly Transform root, player, rival, ghost;
        readonly Dictionary<Color, Material> paints = new Dictionary<Color, Material>();
        readonly Dictionary<Color, List<CombineInstance>> batches = new Dictionary<Color, List<CombineInstance>>();
        readonly List<Mesh> meshes = new List<Mesh>();
        readonly Mesh cube, drum, ball;
        readonly Material hologram;

        public LaggyCircuit(Transform parent, StudioLaggyRaceSettings settings)
        {
            art = settings;
            root = Group(parent, "Orchard Circuit");
            cube = Primitive(PrimitiveType.Cube);
            drum = Primitive(PrimitiveType.Cylinder);
            ball = Primitive(PrimitiveType.Sphere);
            hologram = new Material(art.Paint) { color = new Color(art.Server.r, art.Server.g, art.Server.b, 0.46f) };
            hologram.SetFloat("_Surface", 1);
            hologram.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            hologram.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            hologram.SetInt("_ZWrite", 0);
            hologram.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            hologram.renderQueue = (int)RenderQueue.Transparent;
            Orchard();
            Bake(Group(root, "Sunrise Speedway"));
            player = Kart("You", art.Player, false);
            rival = Kart("Rival", art.Rival, false);
            ghost = Kart("Server", art.Server, true);
        }

        static Mesh Primitive(PrimitiveType kind)
        {
            var item = GameObject.CreatePrimitive(kind);
            item.SetActive(false);
            var mesh = item.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(item);
            return mesh;
        }

        static Transform Group(Transform parent, string title)
        {
            var child = new GameObject(title).transform;
            child.SetParent(parent, false);
            return child;
        }

        void Add(Mesh mesh, Vector3 at, Vector3 size, Color color, float yaw = 0, float roll = 0)
        {
            if (!batches.TryGetValue(color, out var list))
                batches.Add(color, list = new List<CombineInstance>());
            list.Add(new CombineInstance
            {
                mesh = mesh,
                transform = Matrix4x4.TRS(at, Quaternion.Euler(0, yaw, roll), size)
            });
        }

        void Bake(Transform owner, bool echo = false)
        {
            foreach (var pair in batches)
            {
                if (!paints.TryGetValue(pair.Key, out var paint))
                {
                    paint = new Material(art.Paint) { color = pair.Key };
                    paints.Add(pair.Key, paint);
                }
                var mesh = new Mesh { name = owner.name, indexFormat = IndexFormat.UInt32 };
                meshes.Add(mesh);
                mesh.CombineMeshes(pair.Value.ToArray());
                var child = Group(owner, owner.name + " paint").gameObject;
                child.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = child.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = echo && pair.Key != art.Cream ? hologram : paint;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            batches.Clear();
        }

        void Orchard()
        {
            var course = art.Course;
            float radius = course.Radius;
            float half = course.RoadWidth / 2;
            Add(cube, Vector3.down * 0.19f, new Vector3(radius * 6, 0.3f, radius * 6), art.Grass);
            for (int i = 0; i < RaceCourse.Sectors; i++)
            {
                float yaw = (i + 0.5f) * 360 / RaceCourse.Sectors;
                var rotation = Quaternion.Euler(0, yaw, 0);
                Vector3 At(float r, float y, float z = 0) => rotation * new Vector3(-r, y, z);
                float Chord(float r) => 2 * r * Mathf.Tan(Mathf.PI / RaceCourse.Sectors);
                void Strip(float r, float width, float y, Color tint)
                {
                    Add(cube, At(r, y), new Vector3(width, 0.02f, Chord(r + width / 2) + 0.02f), tint, yaw);
                }
                Strip(radius, course.RoadWidth, -0.01f, art.Asphalt);
                Strip(radius - half - course.MudWidth / 2, course.MudWidth, -0.014f, art.Mud);
                foreach (int side in new[] { -1, 1 })
                {
                    float rim = radius + side * half;
                    Strip(rim, 0.7f, 0.018f, i % 2 == 0 ? art.Cream : art.Rival);
                    Strip(rim - side * 0.65f, 0.11f, 0.016f, art.Cream);
                    if (i % 3 == 1)
                        Add(cube, At(radius + side * half / 2, 0.02f), new Vector3(0.16f, 0.018f, 1.4f), art.Cream, yaw);
                    if (i % 2 == 0)
                    {
                        float rail = rim + side * (course.MudWidth + 1);
                        Add(cube, At(rail, 0.45f), new Vector3(0.48f, 0.9f, Chord(rail) * 1.98f), art.Ink, yaw);
                        Add(cube, At(rail, 0.94f), new Vector3(0.52f, 0.11f, Chord(rail) * 1.98f), art.Lime, yaw);
                    }
                }
                if (i % 4 == 1)
                {
                    for (int sign = -1; sign <= 1; sign += 2)
                        Add(cube, At(radius, 0.023f, sign * 0.3f), new Vector3(1.45f, 0.02f, 0.36f), art.Lime, yaw - sign * 30);
                }
                if (i % 4 != 0) continue;
                float garden = radius - half - course.MudWidth - 4;
                Add(drum, At(garden, 0.14f), new Vector3(0.64f, 2, 0.64f), art.Ink, yaw);
                Add(ball, At(garden, 2.8f), new Vector3(3.6f, 4.6f, 3.6f), i % 8 == 0 ? art.Lime : art.Grass, yaw);
                Add(ball, At(garden + 1.25f, 3.4f), Vector3.one * 1.25f, art.Player, yaw);
                float signpost = radius + half + course.MudWidth + 2;
                Add(cube, At(signpost, 1.8f), new Vector3(0.24f, 3.6f, 0.24f), art.Ink, yaw);
                Add(cube, At(signpost, 2.55f), new Vector3(0.32f, 1.8f, 3.5f), art.Violet, yaw);
                for (int arrow = -1; arrow <= 1; arrow++)
                    for (int side = -1; side <= 1; side += 2)
                        Add(cube, At(signpost - 0.2f, 2.55f + side * 0.26f, arrow), new Vector3(0.16f, 0.72f, 0.25f), art.Cream, yaw + 90, side * 35);
            }
            int squares = Mathf.RoundToInt(course.RoadWidth);
            float tile = course.RoadWidth / squares;
            for (int i = 0; i < squares; i++)
                for (int row = 0; row < 2; row++)
                    Add(cube, new Vector3(-radius - half + (i + 0.5f) * tile, 0.048f, (row - 0.5f) * tile),
                        new Vector3(tile, 0.02f, tile), (i + row) % 2 == 0 ? art.Ink : art.Cream);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = -radius + side * (half + 1);
                Add(cube, new Vector3(x, 2.6f, 0), new Vector3(0.5f, 5.2f, 0.5f), art.Ink);
                for (int i = 0; i < 4; i++)
                    Add(cube, new Vector3(x + side * 1.35f, 4.8f - i * 0.55f, 0), new Vector3(2.3f, 0.56f, 0.2f),
                        i % 2 == 0 ? art.Player : art.Rival);
            }
        }

        Transform Kart(string title, Color paint, bool echo)
        {
            var kart = Group(root, title);
            var trim = echo ? art.Server : art.Ink;
            Add(cube, new Vector3(0, -0.23f, 0), new Vector3(1.8f, 0.33f, 3.7f), trim);
            Add(cube, new Vector3(0, 0, 0.35f), new Vector3(1.42f, 0.42f, 2.9f), paint);
            Add(cube, new Vector3(0, 0.22f, 1.18f), new Vector3(0.28f, 0.05f, 1.35f), art.Cream);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int end = -1; end <= 1; end += 2)
                {
                    var axle = new Vector3(0.96f * side, -0.24f, end * 1.35f);
                    Add(drum, axle, new Vector3(0.83f, 0.24f, 0.83f), trim, 0, 90);
                    Add(drum, axle + Vector3.right * (0.24f * side), new Vector3(0.49f, 0.025f, 0.49f), paint, 0, 90);
                }
                Add(cube, new Vector3(0.86f * side, 0, 0), new Vector3(0.38f, 0.48f, 1.65f), paint);
                Add(cube, new Vector3(0.61f * side, 0.38f, -1.45f), new Vector3(0.12f, 0.9f, 0.16f), trim);
                Add(cube, new Vector3(0.71f * side, 0.05f, -1.86f), new Vector3(0.35f, 0.2f, 0.12f), art.Cream);
            }
            Add(cube, new Vector3(0, 0.84f, -1.48f), new Vector3(2.24f, 0.2f, 0.5f), paint);
            Add(ball, new Vector3(0, 0.34f, -0.24f), new Vector3(1.13f, 0.95f, 1.25f), trim);
            Add(ball, new Vector3(0, 0.98f, -0.3f), Vector3.one * 1.16f, paint);
            Add(ball, new Vector3(0, 1.03f, -0.07f), new Vector3(1.19f, 0.55f, 1.01f), trim);
            Add(cube, new Vector3(0, 1.54f, -0.3f), new Vector3(0.26f, 0.07f, 0.65f), art.Cream);
            if (echo)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    Add(cube, new Vector3(1.37f * side, -0.51f, 0), new Vector3(0.12f, 0.07f, 4.3f), art.Server);
                    Add(cube, new Vector3(0, -0.51f, 2.15f * side), new Vector3(2.86f, 0.07f, 0.12f), art.Server);
                }
            }
            Bake(kart, echo);
            return kart;
        }

        static void Place(Transform kart, Py.Pose pose)
        {
            var p = pose.pos;
            var q = pose.rot;
            kart.SetPositionAndRotation(new Vector3(p.x, p.y, p.z), new Quaternion(q.x, q.y, q.z, q.w));
        }

        public void Draw(LaggyRace race, Camera view)
        {
            Place(player, race.Player);
            Place(rival, race.Rival);
            Place(ghost, race.Ghost);
            var at = player.position;
            float yaw = Mathf.Atan2(at.z, -at.x) * Mathf.Rad2Deg;
            var rotation = Quaternion.Euler(art.Pitch, yaw, 0);
            var aim = Quaternion.Euler(-art.Pitch, 0, 0) * new Vector3(art.Pan, 0, art.Lead);
            const float margin = 3;
            float aspect = view.aspect;
            float height = art.HalfHeight;
            if (art.ShowHud)
            {
                var offset = Quaternion.Inverse(rotation) * (ghost.position - at);
                height = Mathf.Max(height, (Mathf.Abs(offset.x) / 2 + margin) / aspect);
                float clear = StudioLaggyRace.ClearHeight;
                height = Mathf.Max(height, (Mathf.Abs(offset.y) / 2 + margin) / clear);
                aim.x = Frame(aim.x, offset.x, height * aspect - margin);
                aim.y = Frame(aim.y, offset.y, height * clear - margin);
            }
            view.orthographicSize = height;
            var target = at + rotation * aim;
            view.transform.SetPositionAndRotation(target - rotation * Vector3.forward * (art.Course.Radius * 2), rotation);
        }

        static float Frame(float aim, float gap, float room)
        {
            float middle = gap / 2;
            float freedom = Mathf.Max(0, room - Mathf.Abs(middle));
            return Mathf.Clamp(aim, middle - freedom, middle + freedom);
        }

        public void Dispose()
        {
            if (root) Object.Destroy(root.gameObject);
            foreach (var mesh in meshes) Object.Destroy(mesh);
            foreach (var paint in paints.Values) Object.Destroy(paint);
            Object.Destroy(hologram);
        }
    }
}
