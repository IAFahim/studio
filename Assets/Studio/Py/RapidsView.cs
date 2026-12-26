using Py;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Studio.PyDemo
{
    sealed class RapidsView
    {
        readonly StudioRaftRapidsSettings art;
        readonly Transform root;
        readonly Transform[] bodies;
        readonly Transform[] ripples = new Transform[72];
        readonly MaterialPropertyBlock tint = new MaterialPropertyBlock();
        readonly Mesh canvas;
        readonly Vector3[] points = new Vector3[2 * RapidsSimulation.Grid * RapidsSimulation.Grid];
        readonly Transform rig;
        readonly Transform line;
        readonly Transform shadow;

        public RapidsView(Transform parent, StudioRaftRapidsSettings settings, RapidsSimulation river)
        {
            art = settings;
            root = Group(parent, "Sunfish Bend");
            bodies = new Transform[river.World.BodyCount];
            Canyon();
            foreach (int log in river.Logs)
            {
                var timber = Body(log, "Cedar");
                Round(timber, Vector3.zero, 0.49f, 4, art.Bark, Vector3.forward);
                for (int side = -1; side <= 1; side += 2)
                {
                    Round(timber, Vector3.forward * (2 * side), 0.43f, 0.02f, art.Sand, Vector3.forward);
                    Round(timber, Vector3.forward * (1.44f * side), 0.51f, 0.14f, art.Gold, Vector3.forward);
                }
            }
            foreach (int crate in river.Crates)
            {
                var freight = Body(crate, "Citrus");
                Box(freight, Vector3.zero, Vector3.one * 0.84f, art.Gold);
                foreach (int side in new[] { -1, 1 })
                {
                    Box(freight, Vector3.right * (0.29f * side), new Vector3(0.09f, 0.88f, 0.88f), art.Bark);
                    Box(freight, Vector3.forward * (0.29f * side), new Vector3(0.88f, 0.89f, 0.09f), art.Bark);
                }
            }
            var iron = Body(river.Anvil, "Anvil");
            Box(iron, Vector3.zero, new Vector3(0.46f, 0.8f, 0.44f), art.Rock);
            Box(iron, Vector3.up * 0.3f, new Vector3(0.82f, 0.24f, 0.8f), art.Rock);
            Box(iron, Vector3.down * 0.32f, new Vector3(0.8f, 0.2f, 0.8f), art.Rock);
            var bed = Body(river.Cart, "Sand runner");
            Box(bed, Vector3.zero, new Vector3(1.6f, 0.2f, 3), art.Canvas);
            Box(bed, Vector3.up * 0.28f, new Vector3(1.4f, 0.36f, 2.8f), art.Gold);
            Box(bed, new Vector3(0, 0.66f, -0.46f), new Vector3(1.2f, 0.4f, 0.3f), art.Bark);
            foreach (int wheel in river.Wheels)
            {
                var rim = Body(wheel, "Paddle wheel");
                Round(rim, Vector3.zero, 0.8f, 0.2f, art.Rock, Vector3.right);
                Round(rim, Vector3.zero, 0.49f, 0.22f, art.Sand, Vector3.right);
                Box(rim, Vector3.zero, new Vector3(0.24f, 0.12f, 0.56f), art.Canvas);
            }
            line = Box(root, Vector3.zero, Vector3.one, art.Sand);
            shadow = Round(root, Vector3.zero, 1, 0.01f, art.Pine, Vector3.up);
            rig = Group(bodies[river.Deck], "Sunfish");
            Box(rig, Vector3.up * 1.7f, new Vector3(0.11f, 3.4f, 0.11f), art.Bark);
            for (int y = 1; y <= 3; y += 2)
                Box(rig, Vector3.up * y, new Vector3(2.3f, 0.09f, 0.09f), art.Bark);
            canvas = Weave();
        }

        Transform Body(int id, string title) => bodies[id] = Group(root, title);

        static Transform Group(Transform parent, string title)
        {
            var item = new GameObject(title).transform;
            item.SetParent(parent, false);
            return item;
        }

        void Paint(GameObject item, Color color)
        {
            var surface = item.GetComponent<MeshRenderer>();
            surface.sharedMaterial = art.Paint;
            tint.SetColor("_BaseColor", color);
            tint.SetColor("_Color", color);
            surface.SetPropertyBlock(tint);
        }

        Transform Shape(Transform parent, PrimitiveType shape, Vector3 at, Vector3 size, Color color)
        {
            var item = GameObject.CreatePrimitive(shape);
            var collider = item.GetComponent<Collider>();
            collider.enabled = false;
            Object.Destroy(collider);
            item.transform.SetParent(parent, false);
            item.transform.localPosition = at;
            item.transform.localScale = size;
            Paint(item, color);
            return item.transform;
        }

        Transform Box(Transform parent, Vector3 at, Vector3 size, Color color) =>
            Shape(parent, PrimitiveType.Cube, at, size, color);

        Transform Round(Transform parent, Vector3 at, float diameter, float length, Color color, Vector3 axis)
        {
            var cylinder = Shape(parent, PrimitiveType.Cylinder, at, new Vector3(diameter, length / 2, diameter), color);
            cylinder.localRotation = Quaternion.FromToRotation(Vector3.up, axis);
            return cylinder;
        }

        void Canyon()
        {
            var course = art.Physics;
            float beach = course.BeachDistance;
            Box(root, new Vector3(0, -0.11f, beach / 2 - 5), new Vector3(10, 0.2f, beach + 10), art.Water);
            Box(root, new Vector3(0, -0.5f, beach + 10), new Vector3(10, 1, 20), art.Sand);
            var snag = new Vector3(0.93f, 0, course.RockDistance);
            Shape(root, PrimitiveType.Sphere, snag, Vector3.one * 1.72f, art.Rock);
            Round(root, snag, 2.1f, 0.045f, art.Foam, Vector3.up);
            Box(root, snag + Vector3.up, new Vector3(0.12f, 1.25f, 0.12f), art.Rock);
            Box(root, snag + Vector3.up * 1.5f, new Vector3(0.72f, 0.72f, 0.12f), art.Gold)
                .localRotation = Quaternion.Euler(0, 0, 45);
            Box(root, snag + new Vector3(0, 1.54f, -0.07f), new Vector3(0.12f, 0.4f, 0.04f), art.Rock);
            for (int side = -1; side <= 1; side += 2)
            {
                Box(root, new Vector3(side * 8, -0.4f, beach / 2 + 4), new Vector3(6, 1.8f, beach + 32), art.Sand);
                for (int i = 0; i < (beach + 30) / 3; i++)
                {
                    float z = i * 3 - 9;
                    float height = 2 + (i * 7 + side) % 5 * 0.37f;
                    var mesa = new Vector3(side * 8.7f, 0, z);
                    Round(root, mesa, 5, height * 2, art.Cliff, Vector3.up);
                    Round(root, mesa + Vector3.up * height, 4.6f, 0.36f, art.Sand, Vector3.up);
                    var tree = new Vector3(side * 5.75f, 0.5f, z + side);
                    Round(root, tree, 0.18f, 1.6f, art.Bark, Vector3.up);
                    for (int tier = 0; tier < 3; tier++)
                        Box(root, tree + Vector3.up * (1 + tier * 0.47f), Vector3.one * (1.04f - tier * 0.2f),
                            tier == 2 ? Color.Lerp(art.Pine, art.Foam, 0.28f) : art.Pine).localRotation = Quaternion.Euler(45, 35, 45);
                }
                Box(root, new Vector3(side * 3, 1.6f, beach + 17), new Vector3(0.25f, 3.2f, 0.25f), art.Bark);
            }
            for (int i = 0; i < 12; i++)
                Box(root, new Vector3(i * 0.5f - 2.75f, 3, beach + 17), new Vector3(0.5f, 0.6f, 0.1f),
                    i % 2 == 0 ? art.Gold : art.Canvas);
            for (int i = 0; i < ripples.Length; i++)
                ripples[i] = Box(root, Vector3.zero, new Vector3(0.045f + i % 3 * 0.025f, 0.014f, 0.35f + i % 5 * 0.18f),
                    i % 3 == 0 ? art.Foam : Color.Lerp(art.Water, art.Foam, 0.4f));
        }

        Mesh Weave()
        {
            int n = RapidsSimulation.Grid;
            var mesh = new Mesh { name = "Sunfish canvas", vertices = points, subMeshCount = 3 };
            mesh.MarkDynamic();
            var bands = new[] { new System.Collections.Generic.List<int>(), new System.Collections.Generic.List<int>(), new System.Collections.Generic.List<int>() };
            for (int y = 0; y < n - 1; y++)
                for (int x = 0; x < n - 1; x++)
                {
                    int i = x + y * n;
                    int radius = Mathf.Abs(x - 5) + Mathf.Abs(y - 5);
                    var band = bands[radius <= 2 ? 1 : radius == 3 || y == 1 || y == 9 ? 2 : 0];
                    band.AddRange(new[] { i, i + n, i + 1, i + 1, i + n, i + n + 1 });
                    int j = i + n * n;
                    band.AddRange(new[] { j, j + 1, j + n, j + 1, j + n + 1, j + n });
                }
            for (int i = 0; i < bands.Length; i++) mesh.SetTriangles(bands[i], i);
            var panel = Group(rig, "Cloth").gameObject;
            panel.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = panel.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = new[] { art.Paint, art.Paint, art.Paint };
            int index = 0;
            foreach (var color in new[] { art.Canvas, art.Gold, art.Foam })
            {
                tint.SetColor("_BaseColor", color);
                tint.SetColor("_Color", color);
                renderer.SetPropertyBlock(tint, index++);
            }
            return mesh;
        }

        public static Vector3 Point(V3 p) => new Vector3(p.x, p.y, p.z);

        public void Draw(RapidsSimulation river, float time)
        {
            for (int i = 0; i < bodies.Length; i++)
            {
                if (!bodies[i]) continue;
                var pose = river.World.BodyRef(i).Pose;
                var q = pose.rot;
                bodies[i].SetPositionAndRotation(Point(pose.pos), new Quaternion(q.x, q.y, q.z, q.w));
            }
            rig.gameObject.SetActive(river.Raised);
            if (river.Raised)
            {
                for (int i = 0; i < points.Length / 2; i++)
                    points[i + points.Length / 2] = points[i] = rig.InverseTransformPoint(Point(river.Sail.Position(i)));
                canvas.SetVertices(points);
                canvas.RecalculateNormals();
                canvas.RecalculateBounds();
            }
            var deck = bodies[river.Deck].position;
            shadow.position = new Vector3(deck.x, 0.01f, deck.z);
            shadow.localScale = new Vector3(2.5f, 0.005f, 4.1f);
            line.gameObject.SetActive(river.Tow >= 0);
            if (river.Tow >= 0)
            {
                var end = bodies[river.Tow].position;
                line.position = (deck + end) / 2 + Vector3.up * 0.37f;
                line.localScale = new Vector3(0.055f, 0.055f, Vector3.Distance(deck, end));
                line.LookAt(end + Vector3.up * 0.37f);
            }
            float length = art.Physics.BeachDistance + 10;
            for (int i = 0; i < ripples.Length; i++)
                ripples[i].localPosition = new Vector3(i * 3.73f % 9.8f - 4.9f, 0,
                    Mathf.Repeat(i * 7.13f + time * art.Physics.Current, length) - 10);
        }

        public void Dispose()
        {
            Object.Destroy(canvas);
            if (root) Object.Destroy(root.gameObject);
        }
    }
}
