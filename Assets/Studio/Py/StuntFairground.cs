using Py;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Studio.PyDemo
{
    sealed class StuntFairground
    {
        readonly StudioStuntDummiesSettings style;
        readonly Transform root;
        readonly Transform barrel;
        readonly Transform paddle;
        readonly Transform ball;
        readonly Transform[] chain = new Transform[StuntSimulation.Links + 1];
        readonly Transform[] crew = new Transform[StuntSimulation.Parts];
        readonly Transform[] flyers = new Transform[5 * StuntSimulation.Parts];
        readonly MaterialPropertyBlock paint = new MaterialPropertyBlock();
        readonly Mesh net = new Mesh { name = "Trampoline" };
        readonly Vector3[] points = new Vector3[StuntSimulation.Grid * StuntSimulation.Grid];

        static Transform Group(Transform parent, string name, Vector3 at)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            return t;
        }

        Transform Shape(Transform parent, PrimitiveType kind, Vector3 at, Vector3 size, Color color)
        {
            var item = GameObject.CreatePrimitive(kind);
            var collider = item.GetComponent<Collider>();
            collider.enabled = false;
            Object.Destroy(collider);
            item.transform.SetParent(parent, false);
            item.transform.localPosition = at;
            item.transform.localScale = size;
            Tint(item.GetComponent<MeshRenderer>(), color);
            return item.transform;
        }

        void Tint(MeshRenderer renderer, Color color)
        {
            renderer.sharedMaterial = style.Paint;
            paint.SetColor("_BaseColor", color);
            paint.SetColor("_Color", color);
            renderer.SetPropertyBlock(paint);
        }

        Transform Box(Transform parent, Vector3 at, Vector3 size, Color color, float tilt = 0)
        {
            var t = Shape(parent, PrimitiveType.Cube, at, size, color);
            t.localRotation = Quaternion.Euler(0, 0, tilt);
            return t;
        }

        Transform Globe(Transform parent, Vector3 at, float diameter, Color color) =>
            Shape(parent, PrimitiveType.Sphere, at, Vector3.one * diameter, color);

        Transform Drum(Transform parent, Vector3 at, float diameter, float length, Color color, bool horizontal = false)
        {
            var t = Shape(parent, PrimitiveType.Cylinder, at, new Vector3(diameter, length / 2, diameter), color);
            t.localRotation = horizontal ? Quaternion.Euler(0, 0, 90) : Quaternion.Euler(90, 0, 0);
            return t;
        }

        public StuntFairground(Transform parent, StudioStuntDummiesSettings settings, StuntSimulation sim)
        {
            style = settings;
            root = Group(parent, "Sunset Pier", Vector3.zero);
            Scenery();
            var rules = settings.Physics;
            barrel = Group(root, "Confetti cannon", Point(sim.Muzzle));
            Drum(barrel, Vector3.left * 1.9f, 1.54f, 3.8f, style.Ink, true);
            Globe(barrel, Vector3.left * 3.7f, 1.55f, style.Ink);
            for (int i = 0; i < 4; i++)
                Drum(barrel, Vector3.left * (0.7f + i * 0.84f), 1.58f, 0.39f, style.Coral, true);
            Drum(barrel, Vector3.zero, 1.96f, 0.56f, style.Sun, true);
            Drum(barrel, Vector3.right * 0.29f, 1.46f, 0.04f, style.Ink, true);
            var baseAt = Point(sim.Muzzle) + Vector3.left * 2;
            Box(root, new Vector3(baseAt.x, 0.65f, 0), new Vector3(5, 1.3f, 2), style.Coral);
            for (int side = -1; side <= 1; side += 2)
            {
                var wheel = new Vector3(baseAt.x + side * 1.48f, 0.82f, -1);
                Drum(root, wheel, 1.7f, 0.55f, style.Ink);
                Drum(root, wheel + Vector3.back * 0.3f, 1.15f, 0.1f, style.Sun);
                Drum(root, wheel + Vector3.back * 0.4f, 0.52f, 0.18f, style.Coral);
            }
            var hub = Point(sim.Hub);
            Box(root, new Vector3(0, hub.y / 2, 1), new Vector3(0.62f, hub.y, 0.68f), style.Ink);
            paddle = Group(root, "Windmill", hub);
            Box(paddle, Vector3.zero, new Vector3(2 * rules.ArmLength, 0.52f, 0.56f), style.Coral);
            for (int i = -1; i <= 1; i += 2)
                for (int j = 0; j < 3; j++)
                    Box(paddle, Vector3.right * i * (rules.ArmLength - 0.32f - j * 0.5f), new Vector3(0.24f, 0.54f, 0.59f), style.Cream, -18);
            Drum(paddle, Vector3.back * 0.32f, 1.32f, 0.36f, style.Ink);
            Drum(paddle, Vector3.back * 0.55f, 0.92f, 0.15f, style.Sun);
            for (int i = 0; i < StuntSimulation.Links; i++)
                chain[i] = Shape(root, PrimitiveType.Capsule, Vector3.zero, new Vector3(0.24f, rules.LinkLength / 2, 0.24f), i % 2 == 0 ? style.Ink : style.Sun);
            chain[StuntSimulation.Links] = Globe(root, Vector3.zero, 1.08f, style.Ink);
            Drum(chain[StuntSimulation.Links], Vector3.back * 0.46f, 0.49f, 0.1f, style.Sun);
            ball = Globe(root, Vector3.zero, 0.58f, style.Coral);
            BuildNet(rules);
            for (int i = 0; i < crew.Length; i++) crew[i] = Part(sim.Bones[i], i, style.Reef);
            for (int i = 0; i < flyers.Length; i++)
            {
                int part = i % crew.Length;
                flyers[i] = Part(sim.Bones[part], part, i / crew.Length % 2 == 0 ? style.Sun : style.Coral);
            }
        }

        void Scenery()
        {
            Box(root, new Vector3(1, -0.42f, -14), new Vector3(96, 0.84f, 48), style.Reef);
            for (int i = -24; i <= 24; i++)
                Box(root, new Vector3(i, 0.3f, 10), new Vector3(1, 0.6f, 0.45f), i % 2 == 0 ? style.Cream : style.Coral);
            var wheel = Group(root, "Gondolas", new Vector3(-12, 3, 14));
            for (int i = 0; i < 12; i++)
            {
                var rotation = Quaternion.Euler(0, 0, i * 30);
                var edge = rotation * Vector3.right * 3.65f;
                Box(wheel, edge / 2, new Vector3(3.65f, 0.065f, 0.1f), style.Cream, 30 * i);
                Box(wheel, edge, new Vector3(0.13f, 2, 0.18f), style.Coral, 30 * i);
                Box(wheel, edge + Vector3.down * 0.23f, new Vector3(0.88f, 0.54f, 0.72f), i % 2 == 0 ? style.Sun : style.Coral);
            }
            Drum(wheel, Vector3.zero, 1.2f, 0.5f, style.Sun);
            for (int i = 0; i < 2; i++)
            {
                var tent = Group(root, "Big top", new Vector3(15 + 6 * i, 0, 13));
                for (int j = 0; j < 9; j++)
                {
                    var stripe = j % 2 == 0 ? style.Coral : style.Cream;
                    Box(tent, new Vector3((j - 4) * 0.6f, 0.92f, 0), new Vector3(0.6f, 1.84f, 2), stripe);
                    Box(tent, Vector3.up * (1.9f + j * 0.26f), new Vector3(6 - 0.65f * j, 0.27f, 3 - 0.31f * j), stripe);
                }
                Box(tent, Vector3.up * 4.6f, new Vector3(0.08f, 1.3f, 0.08f), style.Ink);
                Box(tent, new Vector3(0.55f, 5, 0), new Vector3(1.1f, 0.5f, 0.1f), style.Sun, 8);
            }
            for (int i = 0; i < 6; i++)
            {
                var cloud = new Vector3(-20 + i * 8, 5.4f + i % 3, 21);
                for (int j = -1; j <= 1; j++)
                    Globe(root, cloud + Vector3.right * j, j == 0 ? 2.2f : 1.45f, style.Cream);
            }
        }

        void BuildNet(StuntRules rules)
        {
            float half = rules.NetWidth / 2;
            var center = new Vector3(rules.NetX, rules.NetHeight, 0);
            for (int i = -1; i <= 1; i += 2)
            {
                Box(root, center + Vector3.right * half * i, new Vector3(0.24f, 0.26f, rules.NetWidth), style.Sun);
                Box(root, center + Vector3.forward * half * i, new Vector3(rules.NetWidth, 0.26f, 0.23f), style.Coral);
                for (int j = -1; j <= 1; j += 2)
                {
                    var corner = center + new Vector3(i * half, 0, j * half);
                    Box(root, corner - Vector3.up * rules.NetHeight / 2, new Vector3(0.28f, rules.NetHeight, 0.28f), style.Ink);
                    Globe(root, corner, 0.55f, style.Sun);
                }
            }
            const int n = StuntSimulation.Grid;
            var lines = new int[4 * n * (n - 1)];
            int at = 0;
            for (int i = 0; i < points.Length; i++)
            {
                if (i % n != n - 1)
                {
                    lines[at++] = i;
                    lines[at++] = i + 1;
                }
                if (i + n < points.Length)
                {
                    lines[at++] = i;
                    lines[at++] = i + n;
                }
            }
            var grid = Group(root, "Catch net", Vector3.zero).gameObject;
            net.MarkDynamic();
            net.vertices = points;
            net.SetIndices(lines, MeshTopology.Lines, 0);
            grid.AddComponent<MeshFilter>().sharedMesh = net;
            Tint(grid.AddComponent<MeshRenderer>(), style.Ink);
        }

        Transform Part(RagdollBone bone, int part, Color suit)
        {
            var joint = Group(root, "Crash crew", Vector3.zero);
            float d = 2 * bone.Radius * style.SuitThickness;
            var middle = Vector3.right * (bone.Length / 2);
            Shape(joint, PrimitiveType.Capsule, middle, new Vector3(d, Mathf.Max(d, bone.Length) / 2, d), suit).localRotation = Quaternion.Euler(0, 0, 90);
            Globe(joint, Vector3.zero, d * 0.91f, style.Ink);
            Drum(joint, Vector3.back * d * 0.49f, d * 0.76f, 0.026f, style.Sun);
            for (int i = -1; i <= 1; i += 2)
                Box(joint, new Vector3(i * d * 0.13f, i * d * 0.13f, -d * 0.57f), new Vector3(d * 0.25f, d * 0.25f, 0.016f), style.Ink);
            if (part == Ragdoll.Head)
            {
                Globe(joint, middle, d * 1.6f, suit);
                Box(joint, middle + Vector3.back * d * 0.71f, new Vector3(d * 0.46f, d * 1.3f, d * 0.4f), style.Ink);
            }
            return joint;
        }

        public static Vector3 Point(V3 v) => new Vector3(v.x, v.y, v.z);

        static void Place(Transform t, Py.Pose pose)
        {
            var q = pose.rot;
            t.SetPositionAndRotation(Point(pose.pos), new Quaternion(q.x, q.y, q.z, q.w));
        }

        public void Draw(StuntSimulation sim, float degrees)
        {
            if (!root) return;
            barrel.localRotation = Quaternion.Euler(0, 0, degrees);
            Place(paddle, sim.World.BodyRef(sim.Arm).Pose);
            for (int i = 0; i < chain.Length; i++) Place(chain[i], sim.World.BodyRef(sim.Chain[i]).Pose);
            for (int i = 0; i < crew.Length; i++) Place(crew[i], sim.World.BodyRef(sim.Standing[i]).Pose);
            for (int i = 0; i < flyers.Length; i++)
            {
                bool visible = i < sim.Count * crew.Length;
                if (flyers[i].gameObject.activeSelf != visible) flyers[i].gameObject.SetActive(visible);
                if (visible) Place(flyers[i], sim.World.BodyRef(sim.Flyers[i]).Pose);
            }
            if (ball.gameObject.activeSelf != (sim.Ball >= 0)) ball.gameObject.SetActive(sim.Ball >= 0);
            if (sim.Ball >= 0) Place(ball, sim.World.BodyRef(sim.Ball).Pose);
            for (int i = 0; i < points.Length; i++) points[i] = Point(sim.Net.Position(i));
            net.vertices = points;
            net.RecalculateBounds();
        }

        public void Dispose()
        {
            Object.Destroy(net);
            if (root) Object.Destroy(root.gameObject);
        }
    }
}
