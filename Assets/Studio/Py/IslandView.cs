using Py;
using Py.Character;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Studio.PyDemo
{
    sealed class IslandView
    {
        readonly StudioPipsIslandSettings style;
        readonly IslandCourse course;
        readonly MaterialPropertyBlock paint = new MaterialPropertyBlock();
        readonly Transform root, pip, sail, rope, sky, stars, water, flag, left, right;
        readonly Color ink = new Color32(30, 24, 69, 255);
        readonly Color gold = new Color32(255, 199, 53, 255);
        readonly Color cream = new Color32(255, 246, 205, 255);
        readonly Color peach = new Color32(255, 147, 122, 255);
        readonly Color jade = new Color32(0, 119, 124, 255);
        readonly Color mint = new Color32(127, 255, 217, 255);

        public IslandView(Transform parent, StudioPipsIslandSettings settings)
        {
            style = settings;
            course = settings.Course;
            root = Group(parent, "Tide pools");
            sky = Group(root, "Afterglow");
            Horizon();
            stars = Group(root, "The night sky");
            stars.localPosition = new Vector3(course.Pad, course.WallHeight + 28, 0);
            Box(stars, 0, 0, 9, 46, 36, ink);
            for (int i = 0; i < 72; i++)
            {
                float x = Mathf.Sin(i * 6.8f) * 13, y = Mathf.Sin(i * 3.19f) * 17;
                Box(stars, x, y, 8.8f, 0.08f, i % 6 == 0 ? 0.52f : 0.08f, cream, 45);
                if (i % 6 == 0) Box(stars, x, y, 8.6f, 0.52f, 0.08f, gold, 45);
            }
            Reef(-6, course.BeachEnd, 0);
            Reef(course.BeachEnd, course.CliffEdge, course.VineHeight);
            Reef(course.BayRock, course.BayEnd, 2);
            Reef(course.Shore, course.Takeoff, course.RockHeight);
            Reef(course.Landing, course.Stripes + 1, course.RockHeight);
            Reef(course.Ledge, course.Pad + 3, course.WallHeight);
            Beach();
            water = Group(root, "Lagoon");
            water.localScale = new Vector3((course.Shore - course.BayEnd) / 10, 1, 1);
            Box(water, 0, -2, 1, 10, 4, style.Sea);
            Box(water, 0, -0.08f, 0.9f, 10, 0.16f, mint);
            for (int i = 0; i < 16; i++)
                Disc(water, i * 0.57f - 4.4f, -1.8f + Mathf.Cos(i * 2), 0.7f, 0.14f, mint);
            float span = course.Ledge - course.Stripes;
            Box(root, course.Stripes + span / 2, 1, 0.68f, span, 10, style.Rock);
            for (int i = 0; i < 8; i++)
            {
                Box(root, course.Stripes + (i + 0.5f) * span / 8, 1, 0.56f, span * 0.115f, 9.6f, i % 2 == 0 ? jade : style.Sea);
                Box(root, course.Stripes + (i + 0.5f) * span / 8, 1, 0.44f, 0.63f, 0.22f, i >= 6 ? gold : cream, 42);
            }
            var hook = Point(course.Hook);
            Box(root, hook.x, hook.y + 4, 0.3f, 0.15f, 8, ink);
            Disc(root, hook.x, hook.y, 0, 1, gold);
            Disc(root, hook.x, hook.y, -0.1f, 0.5f, ink);
            rope = Box(root, hook.x, hook.y, 0, 0.1f, 1, gold);
            Pennant(new Vector3(course.Shore + 2, course.RockHeight, 0));
            Pennant(new Vector3(course.Ledge + 2, course.WallHeight, 0));
            Box(root, course.Pad, course.WallHeight, -0.4f, 2, 0.48f, style.Signal);
            for (int i = 0; i < 3; i++)
                Box(root, course.Pad - 0.6f + i * 0.6f, course.WallHeight, -0.55f, 0.32f, 0.28f, gold);
            Moon();
            flag = Pennant(Point(course.Flag));
            pip = Group(root, "Pip");
            Courier();
            left = Disc(pip, -0.22f, 0.22f, 0, 0.48f, ink);
            right = Disc(pip, 0.22f, 0.22f, 0, 0.48f, ink);
            sail = Group(pip, "Sunfish glider");
            for (int i = -1; i <= 1; i++)
            {
                var wing = Disc(sail, i * 0.95f, 2.45f - i * i * 0.24f, 0, 1, i == 0 ? cream : style.Signal);
                wing.localScale = new Vector3(1.6f, 0.7f, 0.24f);
                Box(sail, i * 0.62f, 1.8f, 0.1f, 0.045f, 1.35f, ink, -i * 52);
            }
        }

        static Transform Group(Transform parent, string label)
        {
            var node = new GameObject(label).transform;
            node.SetParent(parent, false);
            return node;
        }

        Transform Shape(Transform parent, PrimitiveType kind, float x, float y, float z, float width, float height, Color color, float angle = 0)
        {
            var part = GameObject.CreatePrimitive(kind);
            var collider = part.GetComponent<Collider>();
            collider.enabled = false;
            Object.Destroy(collider);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = new Vector3(x, y, z);
            part.transform.localScale = new Vector3(width, height, 0.14f);
            part.transform.localRotation = Quaternion.Euler(0, 0, angle);
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = style.Paint;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            paint.SetColor("_Color", color);
            paint.SetColor("_BaseColor", color);
            renderer.SetPropertyBlock(paint);
            return part.transform;
        }

        Transform Disc(Transform parent, float x, float y, float z, float size, Color color) =>
            Shape(parent, PrimitiveType.Sphere, x, y, z, size, size, color);

        Transform Box(Transform parent, float x, float y, float z, float width, float height, Color color, float angle = 0) =>
            Shape(parent, PrimitiveType.Cube, x, y, z, width, height, color, angle);

        void Horizon()
        {
            Box(sky, 0, 0, 18, 46, 36, style.Sky);
            Box(sky, 0, -5, 17, 46, 16, peach);
            Disc(sky, -4, 2.7f, 16, 5.3f, gold);
            Disc(sky, -4, 2.7f, 15.8f, 4.75f, cream);
            for (int i = -8; i <= 8; i++)
            {
                float crest = 1.8f * Mathf.Sin(i * 3.7f);
                Disc(sky, i * 2, crest - 5, 14, 9, new Color32(165, 97, 170, 255));
                Disc(sky, i * 2 + 1, -6 - crest, 12, 9, new Color32(99, 79, 149, 255));
                Box(sky, i * 2, 3.8f + Mathf.Sin(i * 14), 11, 1.6f, 0.09f, peach);
                Disc(sky, i * 1.5f, 5 + 2 * Mathf.Sin(i * 4), 10, 0.11f, cream);
            }
        }

        void Reef(float start, float end, float top)
        {
            float width = end - start;
            float x = (start + end) / 2;
            Box(root, x, top - 6, 0, width, 12, ink);
            Box(root, x, top - 3, -0.16f, width - 0.3f, 5, style.Rock);
            Box(root, x, top - 0.35f, -0.3f, width, 0.62f, peach);
            Box(root, x, top - 0.11f, -0.5f, width, 0.22f, gold);
            for (int i = 0; i < width; i++)
            {
                Disc(root, start + i + 0.5f, top - 0.85f - Mathf.Abs(Mathf.Sin(i * 6.6f)), -0.32f, 0.57f, ink);
                Disc(root, start + i + 0.5f, top - 0.5f, -0.46f, 0.46f, peach);
            }
        }

        void Beach()
        {
            for (int i = 0; i < course.VineHeight * 2; i++)
            {
                float y = i * 0.5f;
                Box(root, course.BeachEnd + 0.15f, y, -0.55f, 0.14f, 0.8f, jade);
                Shape(root, PrimitiveType.Sphere, course.BeachEnd + 0.26f, y, -0.68f, 0.88f, 0.39f,
                    i % 2 == 0 ? style.Leaf : mint, i % 2 == 0 ? 38 : -38);
            }
            Palm(-2, 0);
            Palm(course.BeachEnd + 1, course.VineHeight);
            Palm(course.BayRock + 1, 2);
            Palm(course.Shore + 3, course.RockHeight);
            for (int i = 0; i < 8; i++)
                Disc(root, 8 + i * 1.6f, course.VineHeight + 1 - i * 0.28f, 0.5f, 0.24f, gold);
        }

        void Palm(float x, float y)
        {
            Box(root, x, y + 1.6f, 2, 0.28f, 3.6f, ink, 12);
            for (int i = -3; i <= 3; i++)
            {
                float a = i * 34 * Mathf.Deg2Rad;
                Shape(root, PrimitiveType.Sphere, x - 0.7f + Mathf.Sin(a), y + 3.2f + Mathf.Cos(a), 1.7f,
                    0.73f, 2.8f, i % 2 == 0 ? jade : style.Leaf, -34 * i);
            }
            Disc(root, x - 0.5f, y + 3, 1.4f, 0.52f, style.Signal);
            Disc(root, x - 1, y + 3.19f, 1.4f, 0.4f, gold);
        }

        Transform Pennant(Vector3 at)
        {
            var pole = Group(root, "Race flag");
            pole.localPosition = at + Vector3.forward;
            Box(pole, 0, 1.25f, 0, 0.1f, 2.5f, cream);
            Disc(pole, 0, 2.55f, 0, 0.22f, gold);
            Box(pole, 0.66f, 1.93f, 0, 1.3f, 0.82f, style.Signal);
            Box(pole, 0.56f, 1.93f, -0.16f, 0.39f, 0.39f, cream, 45);
            return pole;
        }

        void Moon()
        {
            var moon = Group(root, "Pearl moon");
            moon.localPosition = Point(course.Moon);
            float radius = course.MoonRadius;
            Disc(moon, 0, 0, 0, radius * 2, cream);
            Disc(moon, 0, 0, -0.2f, radius * 1.94f, new Color32(165, 202, 254, 255));
            for (int i = 0; i < 11; i++)
            {
                float arm = radius * (i % 2 == 0 ? 0.72f : 0.32f);
                float x = Mathf.Cos(i * 2.4f) * arm, y = Mathf.Sin(i * 2.4f) * arm;
                float size = radius * (0.14f + 0.08f * (i % 3));
                Disc(moon, x, y, -0.4f, size, cream);
                Disc(moon, x, y + 0.1f, -0.55f, size, style.Sky);
            }
        }

        void Courier()
        {
            Disc(pip, 0, 0.62f, 0, 0.89f, ink);
            Disc(pip, 0, 0.62f, -0.16f, 0.62f, jade);
            Disc(pip, 0, 0.62f, -0.32f, 0.39f, mint);
            Box(pip, -0.68f, 1.04f, 0, 1, 0.26f, style.Signal, -12);
            Box(pip, -1.19f, 1.18f, 0, 0.44f, 0.2f, style.Signal, 16);
            Shape(pip, PrimitiveType.Sphere, 0, 1.34f, -0.2f, 1.53f, 1.38f, ink);
            Shape(pip, PrimitiveType.Sphere, 0, 1.37f, -0.36f, 1.39f, 1.24f, new Color32(255, 162, 47, 255));
            Box(pip, -0.22f, 1.8f, -0.5f, 0.47f, 0.12f, gold, 6);
            Shape(pip, PrimitiveType.Sphere, 0.22f, 1.37f, -0.54f, 1.09f, 0.67f, ink);
            Shape(pip, PrimitiveType.Sphere, 0.22f, 1.37f, -0.69f, 0.91f, 0.5f, jade);
            for (int i = 0; i < 2; i++)
                Box(pip, 0.26f + i * 0.25f, 1.37f, -0.86f, 0.13f, 0.29f, cream);
            Disc(pip, -0.51f, 1.31f, -0.9f, 0.48f, style.Signal);
            Disc(pip, -0.51f, 1.31f, -1.06f, 0.16f, cream);
        }

        static Vector3 Point(V3 p) => new Vector3(p.x, p.y, p.z);

        public void Draw(IslandRun run, Camera camera)
        {
            Vector3 feet = Point(run.Feet);
            Vector3 up = Point(run.State.Up);
            var orientation = Quaternion.Euler(0, 0, Mathf.Atan2(-up.x, up.y) * Mathf.Rad2Deg);
            pip.SetPositionAndRotation(feet, orientation);
            float stride = run.Grounded ? 0.15f * Mathf.Sin(run.Ticks * 0.32f) : 0.21f;
            if (run.Finished) stride = 0;
            left.localPosition = new Vector3(-0.22f - stride, 0.22f, 0);
            right.localPosition = new Vector3(0.22f + stride, 0.22f, 0);
            sail.gameObject.SetActive(run.Mode == PlatformerMode.Glide);
            var hook = Point(course.Hook);
            var end = run.Mode == PlatformerMode.Rope ? feet + Vector3.up : hook + Vector3.down * 4;
            rope.position = (end + hook) / 2;
            rope.up = hook - end;
            rope.localScale = new Vector3(0.09f, (end - hook).magnitude, 0.09f);
            float tide = Mathf.Clamp((feet.y - course.SeaLevel) * 0.6f, -1.5f, 0);
            var focus = feet + Vector3.up * (1.6f + tide) + Vector3.right * style.LookAhead;
            if (run.Mode == PlatformerMode.Rope) focus = Vector3.Lerp(feet, hook, 0.45f) + Vector3.right * style.LookAhead;
            else if (run.Landed) focus = Vector3.Lerp(feet, Point(course.Moon), 0.4f);
            else if (run.Launched) focus = feet + Vector3.up * 1.8f;
            camera.transform.SetPositionAndRotation(focus + Vector3.back * 30, run.Landed ? orientation : Quaternion.identity);
            sky.position = focus;

            float waterDepth = run.Mode == PlatformerMode.Swim || feet.y < course.SeaLevel ? 1 : -1.8f;
            water.localPosition = new Vector3((course.Shore + course.BayEnd) / 2, course.SeaLevel, waterDepth);
            flag.localScale = Vector3.one * (run.Finished ? 1.4f : 1);
        }

        public void Dispose() => Object.Destroy(root.gameObject);
    }
}