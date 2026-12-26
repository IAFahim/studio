using UnityEngine;

namespace Studio.PyDemo
{
    sealed class PinballView : System.IDisposable
    {
        readonly StudioPinballSettings style;
        readonly PinballSimulation game;
        readonly Transform root;
        readonly MeshRenderer[] faces = new MeshRenderer[3];
        readonly Transform[] caps = new Transform[3];
        readonly Transform[] balls = new Transform[3];
        readonly Transform[] bats = new Transform[2];
        readonly Transform[] warnings = new Transform[3];
        readonly MaterialPropertyBlock paint = new MaterialPropertyBlock();
        readonly Transform spring;

        public PinballView(Transform parent, StudioPinballSettings settings, PinballSimulation table)
        {
            game = table;
            style = settings;
            root = Group(parent, "Night flight");
            Backdrop();
            for (int i = 0; i < game.Rails.Length; i++)
            {
                var rail = Group(root, "Cushion");
                Follow(rail, game.Rails[i]);
                var size = game.Sizes[i];
                Box(rail, 0, 0, 0, size.x + 0.1f, size.y + 0.1f, style.Ink);
                Box(rail, 0, 0, -0.03f, size.x, size.y, i == 3 ? style.Gold : style.Mint);
                Box(rail, 0, 0, -0.06f, size.x * 0.99f, size.y * 0.46f, style.Pearl);
            }
            for (int i = 0; i < caps.Length; i++)
            {
                var cap = Group(root, "Pop bumper");
                Follow(cap, game.Bumpers[i]);
                caps[i] = cap;
                var color = i == 2 ? style.Gold : style.Pink;
                Disc(cap, 0, 0, 0, 1.2f, style.Ink);
                Disc(cap, 0, 0, -0.03f, 1.12f, color);
                Disc(cap, 0, 0, -0.06f, 1, style.Pearl);
                Disc(cap, 0, 0, -0.09f, 0.89f, color);
                faces[i] = cap.GetChild(3).GetComponent<MeshRenderer>();
                Disc(cap, 0, 0, -0.12f, 0.68f, style.Ink);
                Star(cap, 0, 0, -0.15f, 0.52f, color);
            }
            for (int i = 0; i < bats.Length; i++)
            {
                var bat = Group(root, i == 0 ? "Left flipper" : "Right flipper");
                bats[i] = bat;
                float x = i == 0 ? 0.58f : -0.58f;
                Box(bat, x, 0, -0.06f, 1.16f, 0.24f, style.Pink);
                Box(bat, x, 0, -0.09f, 1.1f, 0.15f, style.Gold);
                Disc(bat, 0, 0, -0.12f, 0.37f, style.Pink);
                Disc(bat, 0, 0, -0.15f, 0.23f, style.Pearl);
                Disc(bat, 2 * x, 0, -0.08f, 0.22f, style.Gold);
            }
            spring = Box(root, 3.6f, 0, 0.12f, 0.28f, 1, style.Pink);
            for (int i = 0; i < balls.Length; i++)
            {
                var ball = Group(root, "Silver comet");
                balls[i] = ball;
                Disc(ball, 0, 0, -0.32f, 1.25f, style.Ink);
                Disc(ball, 0, 0, -0.35f, 1, style.Mint);
                Disc(ball, -0.06f, 0.08f, -0.38f, 0.82f, style.Pearl);
                Disc(ball, -0.14f, 0.18f, -0.42f, 0.3f, Color.white);
                ball.localScale = Vector3.one * (style.Rules.Radius * 2);
            }
        }

        static Transform Group(Transform parent, string title)
        {
            var item = new GameObject(title).transform;
            item.SetParent(parent, false);
            return item;
        }

        Transform Piece(Transform parent, PrimitiveType kind, Vector3 position, Vector3 size, Color color)
        {
            var item = GameObject.CreatePrimitive(kind);
            var collider = item.GetComponent<Collider>();
            collider.enabled = false;
            Object.Destroy(collider);
            item.transform.SetParent(parent, false);
            item.transform.localPosition = position;
            item.transform.localScale = size;
            var renderer = item.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = style.Paint;
            paint.SetColor("_BaseColor", color);
            paint.SetColor("_Color", color);
            renderer.SetPropertyBlock(paint);
            return item.transform;
        }

        Transform Box(Transform parent, float x, float y, float z, float width, float height, Color color, float angle = 0)
        {
            var item = Piece(parent, PrimitiveType.Cube, new Vector3(x, y, z), new Vector3(width, height, 0.02f), color);
            item.localRotation = Quaternion.Euler(0, 0, angle);
            return item;
        }

        void Disc(Transform parent, float x, float y, float z, float diameter, Color color)
        {
            var item = Piece(parent, PrimitiveType.Cylinder, new Vector3(x, y, z), new Vector3(diameter, 0.01f, diameter), color);
            item.localRotation = Quaternion.Euler(90, 0, 0);
        }

        void Star(Transform parent, float x, float y, float z, float size, Color color)
        {
            Box(parent, x, y, z, size, size * 0.22f, color, 45);
            Box(parent, x, y, z - 0.01f, size, size * 0.22f, color, -45);
            Box(parent, x, y, z - 0.02f, size * 0.46f, size * 0.46f, color);
        }

        void Backdrop()
        {
            Box(root, 0, 0, 0.7f, 8, 8, style.Field);
            Box(root, -0.3f, -1.8f, 0.63f, 7.4f, 4.4f, style.Ink);
            Disc(root, -0.3f, 1.9f, 0.6f, 3.8f, style.Violet);
            Disc(root, -0.3f, 1.9f, 0.57f, 3.42f, style.Pink);
            for (int i = 0; i < 6; i++)
            {
                Box(root, -0.3f, 1.9f - i * 0.28f, 0.54f, 3.52f, 0.035f + i * 0.029f, style.Field);
                Box(root, -0.3f, -0.4f - i * i * 0.12f, 0.46f, 7.1f, 0.025f, style.Violet);
            }
            for (int i = -4; i <= 4; i++)
                Box(root, -0.3f + i * 0.55f, -2.2f, 0.49f, 0.024f, 5, style.Field, i * 10);
            for (int side = -1; side <= 1; side += 2)
            {
                float edge = side < 0 ? -3.15f : 2.55f;
                Box(root, edge, -1.8f, 0.35f, 1.2f, 3.8f, style.Field);
                for (int j = 0; j < 3; j++)
                {
                    Box(root, edge, -0.55f - j * 0.37f, 0.29f, 0.64f, 0.15f, style.Pink, side * 30);
                    Box(root, side * 5.1f, 2.2f - j * 0.53f, 0.3f, 1.05f, 0.27f, style.Gold, side * 33);
                    Box(root, side * 5.1f, -2.2f + j * 0.53f, 0.3f, 1.05f, 0.27f, style.Mint, -side * 33);
                }
                for (int j = 0; j < 10; j++)
                    Disc(root, side * 4.04f, -3.6f + j * 0.8f, -0.13f, 0.115f, style.Gold);
                for (int j = 0; j < 6; j++)
                {
                    float x = side * (6 + j * 0.56f);
                    Box(root, x, 0, 0.42f, 0.21f, 4 + j, style.Field, -side * 23);
                }
                Star(root, side * 5.1f, 0, 0.1f, 0.84f, style.Pink);
                Star(root, -0.3f + side * 2.24f, 2.12f, 0.24f, 0.29f, style.Gold);
                Star(root, -0.3f + side * 1.32f, 3.22f, 0.24f, 0.19f, style.Pearl);
            }
            for (int i = 0; i < 3; i++)
            {
                float x = -0.3f + (i - 1) * 0.47f;
                Disc(root, x, -1.2f, 0.24f, 0.32f, style.Violet);
                warnings[i] = Box(root, x, -1.2f, 0.19f, 0.18f, 0.18f, style.Pink, 45);
            }
            for (int j = 0; j < 8; j++)
                Box(root, 3.6f, -2.8f + j * 0.52f, 0.17f, 0.19f, 0.19f, style.Gold, 45);
            Box(root, -0.3f, -3.92f, 0.27f, 5.4f, 0.06f, style.Pink);
        }

        void Follow(Transform target, int body)
        {
            var pose = game.World.BodyRef(body).Pose;
            target.localPosition = new Vector3(pose.pos.x, pose.pos.y, pose.pos.z);
            target.localRotation = new Quaternion(pose.rot.x, pose.rot.y, pose.rot.z, pose.rot.w);
        }

        public void Draw()
        {
            for (int i = 0; i < balls.Length; i++)
            {
                bool live = i < game.Count;
                if (balls[i].gameObject.activeSelf != live) balls[i].gameObject.SetActive(live);
                if (live)
                {
                    var at = game.World.BodyRef(game.Balls[i]).Pose.pos;
                    balls[i].localPosition = new Vector3(at.x, at.y, at.z);
                }
                int elapsed = game.Tick - game.LastHit[i];
                float flash = game.LastHit[i] == 0 ? 0 : Mathf.Clamp01(1 - elapsed * game.World.FixedDelta / style.FlashSeconds);
                caps[i].localScale = Vector3.one * (style.Rules.BumperRadius * 2 * (1 + flash * style.Swell));
                var color = Color.Lerp(i == 2 ? style.Gold : style.Pink, style.Pearl, flash);
                paint.SetColor("_BaseColor", color);
                paint.SetColor("_Color", color);
                faces[i].SetPropertyBlock(paint);
                if (warnings[i].gameObject.activeSelf != (i < game.Nudges))
                    warnings[i].gameObject.SetActive(i < game.Nudges);
            }
            for (int i = 0; i < bats.Length; i++) Follow(bats[i], game.Bats[i]);
            spring.localScale = new Vector3(0.28f, game.Charge * 4.9f, 0.02f);
            spring.localPosition = new Vector3(3.6f, -3.35f + spring.localScale.y / 2, 0.12f);
        }

        public void Dispose()
        {
            if (root) Object.Destroy(root.gameObject);
        }
    }
}
