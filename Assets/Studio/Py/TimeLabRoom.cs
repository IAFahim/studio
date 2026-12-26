using Py;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Studio.PyDemo
{
    sealed class TimeLabRoom
    {
        readonly StudioTimeLabSettings style;
        readonly Transform root;
        readonly Transform[] models;
        readonly Renderer[][] faces;
        readonly Color[][] colors;
        readonly MaterialPropertyBlock paint = new MaterialPropertyBlock();
        readonly Transform arrow;
        readonly Transform shaft;
        readonly Transform head;
        readonly Transform[] echoes = new Transform[14];
        readonly Transform[] sparks = new Transform[12];
        readonly Transform cursor;
        readonly Transform timer;
        readonly Transform hand;
        readonly Transform[] pips;

        Transform Group(Transform parent, string name)
        {
            var item = new GameObject(name).transform;
            item.SetParent(parent, false);
            return item;
        }

        Transform Part(Transform parent, PrimitiveType kind, Vector3 at, Vector3 size, Color color)
        {
            var item = GameObject.CreatePrimitive(kind);
            var collider = item.GetComponent<Collider>();
            collider.enabled = false;
            Object.Destroy(collider);
            var t = item.transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            t.localScale = size;
            var renderer = item.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = style.Paint;
            Tint(renderer, color);
            return t;
        }

        void Tint(Renderer renderer, Color color)
        {
            paint.SetColor("_Color", color);
            paint.SetColor("_BaseColor", color);
            renderer.SetPropertyBlock(paint);
        }

        Transform Box(Transform parent, Vector3 at, Vector3 size, Color color, float turn = 0)
        {
            var box = Part(parent, PrimitiveType.Cube, at, size, color);
            box.localRotation = Quaternion.Euler(0, 0, turn);
            return box;
        }

        void Dial(Transform parent, Vector3 center, float diameter, Color color, float height = 0.04f) =>
            Part(parent, PrimitiveType.Cylinder, center, new Vector3(diameter, height / 2, diameter), color);

        public TimeLabRoom(Transform parent, StudioTimeLabSettings settings, TimeLabSimulation lab)
        {
            style = settings;
            root = Group(parent, "Meridian chamber");
            var r = style.Physics;
            var gold = style.Brass;
            var dark = style.Ink;
            var white = style.Signal;
            float radius = r.RoomRadius;
            Dial(root, Vector3.down * 0.4f, radius * 2.05f, dark, 0.76f);
            Dial(root, Vector3.zero, radius * 2, gold);
            Dial(root, Vector3.up * 0.02f, radius * 1.95f, dark);
            Dial(root, Vector3.up * 0.03f, radius * 1.78f, style.Tile);
            for (int i = 0; i < 60; i++)
            {
                var tick = Group(root, "Minute");
                tick.localRotation = Quaternion.Euler(0, i * 6, 0);
                Box(tick, new Vector3(0, 0.08f, radius * 0.93f),
                    i % 5 == 0 ? new Vector3(0.24f, 0.09f, 0.68f) : new Vector3(0.1f, 0.06f, 0.32f), i % 5 == 0 ? white : gold);
            }
            foreach (int id in lab.Rim)
            {
                var arc = Group(root, "Parapet");
                Place(arc, lab.PoseOf(id));
                float height = arc.position.z > 0 ? 1.6f : 0.26f;
                Box(arc, Vector3.up * height / 2, new Vector3(radius * 0.198f, height, 0.42f), dark);
                Box(arc, Vector3.up * height, new Vector3(radius * 0.19f, 0.09f, 0.45f), gold);
            }
            var ramp = Group(root, "Launch track");
            Place(ramp, lab.PoseOf(lab.Ramp));
            Box(ramp, Vector3.zero, new Vector3(5.2f, 0.36f, 3.3f), dark);
            for (int i = -1; i <= 1; i += 2)
            {
                Box(ramp, new Vector3(0, 0.19f, i * 1.51f), new Vector3(5.2f, 0.07f, 0.19f), gold);
                Box(root, new Vector3(0, 0.08f, i * 1.51f), new Vector3(7.2f, 0.02f, 0.09f), gold);
                Box(root, new Vector3(r.GateX, 1.65f, i * 4.5f), new Vector3(0.48f, 3.3f, 6.4f), dark);
                Box(root, new Vector3(r.GateX, 3.32f, i * 4.5f), new Vector3(0.55f, 0.1f, 6.4f), gold);
                for (int j = 0; j < 5; j++)
                    Box(root, new Vector3(r.GateX, 3.4f, i * (1.65f + j * 1.35f)), new Vector3(0.62f, 0.16f, 0.55f), style.Vermilion);
                for (int j = -2; j <= 2; j++)
                    Box(root, new Vector3(j * 1.3f, 0.09f, i * 0.25f), new Vector3(0.18f, 0.04f, 0.72f), white)
                        .localRotation = Quaternion.Euler(0, -i * 40, 0);
            }
            Dial(root, style.Exit + Vector3.up * 0.08f, style.ExitRadius * 2, style.Mint);
            Dial(root, style.Exit + Vector3.up * 0.11f, style.ExitRadius * 1.7f, dark);
            for (int i = -1; i <= 1; i += 2)
                Box(root, style.Exit + new Vector3(0, 0.16f, i * 0.24f), new Vector3(0.22f, 0.04f, 0.8f), style.Mint)
                    .localRotation = Quaternion.Euler(0, -i * 45, 0);

            models = new Transform[lab.Last + 1];
            faces = new Renderer[models.Length][];
            colors = new Color[models.Length][];
            for (int i = lab.Rock; i <= lab.Last; i++)
            {
                var model = models[i] = Group(root, i == lab.Rock ? "Chronolith" : i == lab.Player ? "Pilot" : i == lab.Gate ? "Seal" : "Cargo");
                if (i == lab.Rock || i == lab.Player)
                {
                    float d = i == lab.Rock ? r.Radius * 2 : 1.1f;
                    Part(model, PrimitiveType.Sphere, Vector3.zero, Vector3.one * d, i == lab.Rock ? style.Vermilion : style.Mint);
                    for (int j = -1; j <= 1; j += 2)
                    {
                        var band = Group(model, "Band");
                        band.localRotation = Quaternion.Euler(0, 0, 90);
                        Dial(band, Vector3.up * (j * d * 0.23f), d * 0.93f, dark, d * 0.1f);
                        Dial(band, Vector3.up * (j * d * 0.22f), d * 0.955f, gold, d * 0.045f);
                    }
                    for (int j = 0; j < 8; j++)
                    {
                        var stud = Group(model, "Index");
                        stud.localRotation = Quaternion.Euler(j * 45, 0, 0);
                        Box(stud, Vector3.up * d * 0.49f, new Vector3(0.13f, 0.06f, 0.09f) * d, white);
                    }
                }
                else if (i == lab.Gate)
                {
                    Box(model, Vector3.zero, new Vector3(0.48f, 3.3f, 2.6f), style.Vermilion);
                    for (int j = -2; j <= 2; j++)
                        Box(model, new Vector3(0, 0.03f, j * 0.5f), new Vector3(0.56f, 3.4f, 0.12f), gold);
                    for (int j = -1; j <= 1; j += 2)
                        Box(model, Vector3.up * j, new Vector3(0.62f, 0.25f, 2.6f), dark);
                }
                else
                {
                    Box(model, Vector3.zero, Vector3.one * 1.08f, gold);
                    Box(model, Vector3.zero, new Vector3(0.91f, 0.91f, 1.11f), style.Vermilion);
                    for (int j = -1; j <= 1; j += 2)
                        Box(model, Vector3.zero, new Vector3(1.31f, 0.1f, 1.13f), gold, j * 45);
                }
                faces[i] = model.GetComponentsInChildren<Renderer>();
                colors[i] = new Color[faces[i].Length];
                for (int j = 0; j < faces[i].Length; j++)
                {
                    faces[i][j].GetPropertyBlock(paint);
                    colors[i][j] = paint.GetColor("_BaseColor");
                }
            }

            arrow = Group(root, "Stored impulse");
            shaft = Box(arrow, Vector3.zero, Vector3.one, gold);
            head = Group(arrow, "Tip");
            for (int j = -1; j <= 1; j += 2)
                Box(head, new Vector3(-0.36f, j * 0.26f, 0), new Vector3(1, 0.29f, 0.32f), gold, -j * 36);
            pips = new Transform[Mathf.Clamp(r.RequiredHits, 1, 9)];
            for (int i = 0; i < pips.Length; i++)
                pips[i] = Box(arrow, new Vector3(0.48f + i * 0.65f, 0, -0.21f), new Vector3(0.12f, 0.24f, 0.1f), dark);
            cursor = Group(root, "Sight");
            timer = Group(root, "Freeze clock");
            for (int j = 0; j < 16; j++)
            {
                float a = j * Mathf.PI / 8;
                var radial = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                Box(cursor, radial, new Vector3(0.19f, 0.055f, 0.06f), white, j * 22.5f);
                Box(timer, radial, new Vector3(0.1f, 0.23f, 0.09f), style.Ice, j * 22.5f);
            }
            hand = Box(timer, Vector3.zero, new Vector3(0.32f, 0.18f, 0.14f), white);
            for (int j = 0; j < echoes.Length; j++)
                echoes[j] = Part(root, PrimitiveType.Sphere, Vector3.zero, Vector3.one * (0.62f - j * 0.035f), j % 2 == 0 ? white : style.Mint);
            for (int j = 0; j < sparks.Length; j++)
                sparks[j] = Box(root, Vector3.zero, new Vector3(0.17f, 0.55f, 0.2f), j % 2 == 0 ? white : gold, j * 30);
        }

        static void Place(Transform item, Py.Pose pose)
        {
            var q = pose.rot;
            item.SetPositionAndRotation(Point(pose.pos), new Quaternion(q.x, q.y, q.z, q.w));
        }

        public static Vector3 Point(V3 p) => new Vector3(p.x, p.y, p.z);

        public void Draw(TimeLabSimulation lab, int hovered, bool back)
        {
            var tilt = Quaternion.Euler(style.Pitch, 0, 0);
            int focus = -1;
            for (int i = lab.Rock; i <= lab.Last; i++)
            {
                Place(models[i], lab.PoseOf(i));
                bool frozen = lab.Remaining(i) > 0;
                if (frozen && (focus < 0 || i == hovered)) focus = i;
                for (int j = 0; j < faces[i].Length; j++)
                    Tint(faces[i][j], frozen ? Color.Lerp(style.Ice, Color.white, j == 0 ? 0 : 0.58f) :
                        i == lab.Player && lab.Ghosting ? style.Signal : colors[i][j]);
            }
            cursor.gameObject.SetActive(hovered >= 0 && hovered != focus);
            if (hovered >= 0)
            {
                cursor.SetPositionAndRotation(models[hovered].position, tilt);
                cursor.localScale = Vector3.one * (hovered == lab.Rock ? style.Physics.Radius + 0.25f : 0.85f);
            }
            timer.gameObject.SetActive(focus >= 0);
            arrow.gameObject.SetActive(focus >= 0 && lab.Hits(focus) > 0);
            if (focus >= 0)
            {
                float size = focus == lab.Rock ? style.Physics.Radius : 0.75f;
                timer.SetPositionAndRotation(models[focus].position, tilt);
                timer.localScale = Vector3.one * (size + 0.22f);
                float a = Mathf.PI * 2 * lab.Remaining(focus) / style.Physics.FreezeTicks;
                hand.localPosition = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0);
                arrow.SetPositionAndRotation(models[focus].position + Vector3.right * (size + 0.4f), tilt);
                float length = 0.45f + Mathf.Min(9, lab.Hits(focus)) * 0.65f;
                shaft.localScale = new Vector3(length, 0.35f, 0.31f);
                shaft.localPosition = Vector3.right * (length / 2);
                head.localPosition = Vector3.right * (length + 0.54f);
                for (int j = 0; j < pips.Length; j++) pips[j].gameObject.SetActive(j < lab.Hits(focus));
            }
            int id = back ? lab.Rock : lab.Following;
            for (int j = 0; j < echoes.Length; j++)
            {
                bool visible = false;
                if (id >= 0 && lab.Past(id, 2 + j * 2, out var pose))
                {
                    echoes[j].position = Point(pose.pos);
                    visible = true;
                }
                echoes[j].gameObject.SetActive(visible);
            }
            float distance = Mathf.Abs(models[lab.Gate].position.x - style.Physics.GateX);
            for (int j = 0; j < sparks.Length; j++)
            {
                sparks[j].gameObject.SetActive(lab.Broken && distance < 4);
                sparks[j].position = new Vector3(style.Physics.GateX, 1.7f, 0) +
                    tilt * Quaternion.Euler(0, 0, j * 30) * Vector3.up * (1.2f + distance);
            }
        }

        public void Dispose()
        {
            if (root) Object.Destroy(root.gameObject);
        }
    }
}
