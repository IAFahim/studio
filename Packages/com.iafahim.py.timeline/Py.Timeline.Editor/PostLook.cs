using UnityEngine;
using UnityEngine.Rendering;
using Paint = UnityEngine.Material;

namespace Py.Timeline
{
    sealed class PostLook
    {
        public static readonly Vector3 Focus = new Vector3(0, 1.9f, 0);
        readonly Paint ink = Colour("Midnight", "#182649");
        readonly Paint denim = Colour("Harbour", "#285A96");
        readonly Paint cobalt = Colour("Sailor", "#297DE9");
        readonly Paint reef = Colour("Reef", "#008B8B");
        readonly Paint mint = Colour("Spearmint", "#14E7CF");
        readonly Paint gold = Colour("Brass", "#FB982B");
        readonly Paint sun = Colour("Lemon", "#FFD34C");
        readonly Paint red = Colour("Pillar box", "#EB3652");
        readonly Paint plum = Colour("Wine", "#A01C48");
        readonly Paint cream = Colour("Vanilla", "#FFF3C9");
        readonly Paint white = Colour("Foam", "#FFFBEF", true);

        static Paint Colour(string name, string html, bool flat = false)
        {
            ColorUtility.TryParseHtmlString(html, out var value);
            var shader = Shader.Find(flat ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit")
                ?? Shader.Find(flat ? "Unlit/Color" : "Standard");
            var paint = new Paint(shader) { color = value, enableInstancing = true };
            if (!flat)
            {
                paint.SetFloat(paint.HasProperty("_Smoothness") ? "_Smoothness" : "_Glossiness", 0.27f);
                paint.EnableKeyword("_EMISSION");
                paint.SetColor("_EmissionColor", value.linear * 0.22f);
            }
            return PyPostDemo.Store(paint, name, ".mat");
        }

        public Transform Fish(GameObject actor, bool folded)
        {
            var model = new PostModel();
            for (int s = -1; s <= 1; s += 2)
            {
                model.Oval(gold, -0.697f, s * 0.079f, 0.08f, 0.32f, 0.19f, 0.15f, -s * 32);
                model.Oval(red, -0.752f, s * 0.114f, 0.06f, 0.19f, 0.15f, 0.16f, -s * 32);
            }
            model.Oval(sun, 0, 0, 0, 1.42f, 1.41f, 1.36f);
            model.Oval(cream, 0.045f, -0.245f, -0.145f, 1.214f, 0.919f, 1.16f);
            model.Oval(gold, -0.456f, -0.11f, -0.502f, 0.41f, 0.24f, 0.16f, folded ? 8 : 28);
            model.Oval(sun, -0.466f, -0.081f, -0.545f, 0.325f, 0.14f, 0.108f, folded ? 8 : 28);
            for (int i = 0; i < 3; i++)
                model.Oval(gold, -0.52f + 0.084f * i, 0.15f + (i % 2) * 0.082f, -0.42f - i * 0.058f, 0.091f, 0.092f, 0.088f);
            for (int s = -1; s <= 1; s += 2)
            {
                float x = 0.137f + s * 0.225f;
                float z = -0.625f + s * 0.049f;
                if (folded)
                {
                    model.Plate(ink, x, 0.1f, z - 0.08f, 0.18f, 0.058f, 0.06f, 23 * s);
                    model.Plate(ink, x, 0.032f, z - 0.08f, 0.18f, 0.058f, 0.06f, -23 * s);
                }
                else
                {
                    model.Oval(ink, x, 0.09f, z, 0.166f, 0.222f, 0.18f);
                    model.Oval(white, x + 0.016f, 0.136f, z - 0.082f, 0.068f, 0.071f, 0.046f);
                }
                model.Oval(red, x + s * 0.10f, -0.065f, z + s * 0.036f, 0.129f, 0.074f, 0.099f);
            }
            model.Oval(gold, 0.15f, -0.143f, -0.711f, 0.217f, 0.138f, 0.16f);
            model.Oval(plum, 0.16f, -0.145f, -0.787f, 0.114f, 0.069f, 0.041f);
            model.Oval(cobalt, -0.093f, 0.577f, -0.205f, 0.934f, 0.335f, 0.72f, 9);
            model.Oval(ink, -0.002f, 0.463f, -0.33f, 0.91f, 0.152f, 0.687f, 9);
            model.Oval(denim, 0.113f, 0.454f, -0.532f, 0.69f, 0.084f, 0.415f, 9);
            model.Disc(sun, 0.067f, 0.594f, -0.566f, 0.185f);
            model.Disc(gold, 0.067f, 0.594f, -0.592f, 0.111f);
            var pivot = new GameObject(folded ? "Letter size" : "Puffed up");
            pivot.transform.SetParent(actor.transform, false);
            model.AttachArtwork(pivot, folded ? "Finn folded" : "Finn", folded ? 0.31f / 0.72f : 1);
            return pivot.transform;
        }

        void Envelope(PostModel m, float x, float y, float z, float scale)
        {
            m.Plate(ink, x, y, z, 1.33f * scale, 0.92f * scale, 0.08f, 0, 0.09f);
            m.Plate(cream, x, y, z - 0.045f, 1.19f * scale, 0.78f * scale);
            for (int s = -1; s <= 1; s += 2)
                m.Plate(ink, x + s * 0.28f * scale, y + 0.145f * scale, z - 0.073f, 0.715f * scale, 0.065f * scale, 0.028f, 36 * s);
            m.Disc(red, x, y - 0.069f * scale, z - 0.108f, 0.237f * scale);
        }

        public void Postbox(GameObject actor, bool upper)
        {
            var m = new PostModel();
            float direction = upper ? -1 : 1;
            float lip = upper ? -0.84f : 1.02f;
            float h = 2 * Mathf.Abs(lip);
            m.Plate(plum, 0, -0.05f * direction, 0, 0.62f, h - 0.1f, 1.98f, 0, 0.13f);
            m.Plate(red, 0, -0.12f * direction, -0.99f, 0.61f, h - 0.32f, 0.12f, 0, 0.10f);
            m.Plate(ink, 0, lip - 0.24f * direction, 0, 0.64f, 0.48f, 2.22f, 0, 0.21f);
            m.Disc(gold, 0, lip - 0.246f * direction, -1.13f, 0.416f, 0.12f);
            m.Disc(sun, 0, lip - 0.246f * direction, -1.2f, 0.31f);
            m.Disc(plum, 0, lip - 0.246f * direction, -1.23f, 0.128f);
            if (upper)
            {
                m.Plate(plum, 0, 0.363f, 0, 1.70f, 1.19f, 1.76f, 0, 0.41f);
                m.Plate(red, 0, 0.39f, -0.98f, 1.69f, 1.17f, 0.25f, 0, 0.39f);
                m.Plate(ink, 0, 0.915f, -0.05f, 1.96f, 0.172f, 2.1f, 0, 0.09f);
                Envelope(m, 0, 0.35f, -1.13f, 0.89f);
                for (int s = -1; s <= 1; s += 2)
                for (int j = 0; j < 3; j++)
                    m.Plate(cream, s * (0.82f + 0.09f * j), 0.27f + j * 0.16f, -0.12f, 0.56f + j * 0.19f, 0.161f, 0.32f, s * 16, 0.08f);
            }
            else
            {
                m.Plate(ink, 0, -1.04f, 0, 0.91f, 0.246f, 2.23f);
                m.Plate(plum, 0, -1.68f, 0, 0.59f, 1.22f, 1.9f);
                for (int i = 0; i < 4; i++)
                    m.Plate(cream, 0, -0.59f + i * 0.27f, -1.059f, 0.61f, 0.118f, 0.045f, 24);
                m.Plate(ink, 0, -2.36f, 0, 1.44f, 0.3f, 2.22f);
                m.Plate(red, 0, -2.25f, -1.01f, 1.29f, 0.16f, 0.32f);
            }
            m.Attach(actor, upper ? "Flying letter" : "Postbox");
        }

        public void Pier(GameObject actor, float width, bool finish)
        {
            var m = new PostModel();
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * (width * 0.5f - 0.52f);
                m.Plate(ink, x, -1.58f, 0, 0.35f, 3.23f, 0.88f);
                m.Plate(denim, x, -1.61f, -0.43f, 0.19f, 3.23f);
                m.Plate(ink, 0, -1.14f, 0.25f + s * 0.08f, width - 0.53f, 0.167f, 0.21f, s * 24);
                m.Plate(gold, x, -0.462f, 0, 0.47f, 0.17f, 1f);
            }
            m.Plate(ink, 0, -0.04f, 0, width, 0.52f, 2, 0, 0.10f);
            m.Plate(finish ? reef : cobalt, 0, 0.175f, 0, width, 0.25f, 2.06f);
            m.Plate(finish ? mint : cream, 0, 0.25f, -1.045f, width - 0.08f, 0.075f);
            for (int i = 0; i < 15; i++)
                m.Plate(i % 3 == 0 ? red : i % 3 == 1 ? white : cobalt, (i - 7) * 0.27f, -0.104f, -1.016f, 0.17f, 0.23f, 0.045f, 26);
            if (finish)
            {
                m.Plate(ink, 0.92f, 0.56f, 1.36f, 1.83f, 1.07f, 0.37f, 0, 0.11f);
                m.Plate(reef, 0.92f, 0.59f, 0.91f, 1.76f, 1.05f, 0.38f, 0, 0.14f);
                m.Plate(mint, 0.92f, 1.05f, 1.0f, 1.88f, 0.155f, 0.66f);
            }
            else
            {
                m.Disc(ink, 1.3f, -0.35f, -0.975f, 1.43f, 0.22f);
                m.Disc(reef, 1.3f, -0.35f, -1.053f, 1.305f, 0.16f);
                m.Disc(ink, 1.3f, -0.35f, -1.153f, 1.13f, 0.066f);
                for (int i = 0; i < 6; i++) m.Plate(mint, 0.84f + i * 0.184f, 0.303f, 0, 0.08f, 0.022f, 1.69f);
            }
            m.Attach(actor, finish ? "Arrivals" : "Departures");
        }

        public void Fan(GameObject actor)
        {
            var m = new PostModel();
            for (int i = 0; i < 5; i++)
            {
                float a = i * 72f * Mathf.Deg2Rad;
                m.Oval(mint, 0.29f * Mathf.Cos(a), 0.29f * Mathf.Sin(a), -0.205f, 0.48f, 0.209f, 0.108f, i * 72f - 17f);
            }
            m.Disc(gold, 0, 0, -0.25f, 0.312f, 0.097f);
            m.Disc(sun, 0, 0, -0.32f, 0.159f);
            m.Attach(actor, "Propeller");
        }

        public void Air(GameObject actor)
        {
            var m = new PostModel();
            for (int i = 0; i < 3; i++)
            {
                float y = -1.68f + i * 0.52f;
                for (int s = -1; s <= 1; s += 2)
                {
                    m.Plate(reef, s * 0.175f, y, 0.83f, 0.59f, 0.205f, 0.08f, -s * 33f, 0.1f);
                    m.Plate(white, s * 0.175f, y + 0.026f, 0.78f, 0.524f, 0.109f, 0.08f, -s * 33f, 0.06f);
                }
            }
            m.Attach(actor, "Updraft");
        }

        public void Returns(GameObject actor)
        {
            var m = new PostModel();
            m.Plate(plum, 0, -0.04f, 0.02f, 2.7f, 0.52f, 1.94f, 0, 0.11f);
            m.Plate(gold, 0, 0.235f, 0, 2.68f, 0.13f, 2.03f);
            for (int i = 0; i < 3; i++)
            for (int s = -1; s <= 1; s += 2)
                m.Plate(cream, -0.5f + 0.35f * i, -0.048f + s * 0.074f, -0.96f, 0.248f, 0.092f, 0.04f, s * 40f);
            m.Attach(actor, "Return chute");
        }

        public void Bell(GameObject actor)
        {
            var m = new PostModel();
            m.Plate(ink, 0, 0, 0, 0.36f, 1.9f, 2, 0, 0.14f);
            m.Plate(red, 0, -0.18f, -1.02f, 0.25f, 1.24f);
            m.Disc(gold, 0, 0.798f, -1.08f, 0.65f, 0.24f);
            m.Disc(sun, 0, 0.798f, -1.22f, 0.45f);
            m.Disc(plum, 0, 0.798f, -1.26f, 0.158f);
            m.Attach(actor, "Ding");
        }

        public void Flag(GameObject actor)
        {
            var m = new PostModel();
            m.Plate(ink, 0, -1.45f, 0, 0.12f, 2.84f, 0.12f);
            m.Plate(ink, 0, -0.405f, 0, 1.73f, 1.13f, 0.18f, 0, 0.24f);
            m.Plate(mint, 0, -0.405f, -0.107f, 1.58f, 0.984f, 0.084f, 0, 0.16f);
            m.Plate(ink, -0.224f, -0.53f, -0.17f, 0.466f, 0.176f, 0.074f, -44f, 0.089f);
            m.Plate(ink, 0.127f, -0.404f, -0.17f, 0.823f, 0.176f, 0.074f, 46f, 0.089f);
            m.Attach(actor, "Received");
        }

        public void Stage()
        {
            var camera = new GameObject("Post camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(2.01f, 4.96f, -24f);
            camera.transform.LookAt(Focus);
            camera.orthographic = true;
            camera.orthographicSize = 4.4f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            ColorUtility.TryParseHtmlString("#61C7EF", out var sky);
            camera.backgroundColor = sky;
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(1f, 0.94f, 0.85f);
            RenderSettings.ambientEquatorColor = new Color(0.71f, 0.83f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.51f, 0.48f, 0.71f);
            var light = new GameObject("July sun").AddComponent<Light>();
            light.type = LightType.Directional;
            light.transform.position = new Vector3(-9, 13, -8);
            light.transform.rotation = Quaternion.Euler(38, -29, 0);
            light.color = new Color(1f, 0.94f, 0.82f);
            light.intensity = 1.25f;
            light.shadows = LightShadows.Soft;
            RenderSettings.sun = light;
            var harbour = new GameObject("Along the breakwater");
            harbour.transform.SetPositionAndRotation(Focus + camera.transform.forward * 11 - camera.transform.up * Focus.y, camera.transform.rotation);
            Bay(harbour);
        }

        void Bay(GameObject parent)
        {
            var m = new PostModel();
            var sky = Colour("Summer sky", "#63C7F1", true);
            var haze = Colour("Salt air", "#98E2F7", true);
            var mist = Colour("Horizon", "#C1F2F6", true);
            var sea = Colour("Sea", "#1FAACB", true);
            var water = Colour("Surf", "#61DAD9", true);
            var deep = Colour("Deep", "#1478B6", true);
            var rocks = Colour("Island", "#66B5CA", true);
            var light = Colour("Beacon", "#FA8377", true);
            m.Plate(sky, 0, 0, 1.6f, 48, 36);
            m.Plate(haze, 0, -1f, 1.5f, 48, 10.07f);
            m.Plate(mist, 0, -1f, 1.4f, 48, 7.61f);
            m.Disc(Colour("Halo", "#FFF1BC", true), 4.25f, 4.72f, 1.34f, 2.4f);
            m.Disc(white, 4.25f, 4.72f, 1.28f, 2.12f);
            void Cloud(float x, float y, float width)
            {
                m.Plate(white, x, y, 1.16f, width, 0.1f * width, 0.035f, 0, 0.24f);
                m.Oval(white, x - width * 0.097f, y + width * 0.045f, 1.14f, width * 0.4f, width * 0.208f, 0.105f);
                m.Oval(white, x + width * 0.103f, y + width * 0.044f, 1.13f, width * 0.234f, width * 0.14f, 0.11f);
                m.Plate(white, x + width * 0.64f, y, 1.13f, width * 0.18f, width * 0.022f);
            }
            Cloud(-6.54f, 4.04f, 3.84f);
            Cloud(-3.58f, 4.94f, 2.65f);
            Cloud(3.5f, 3.78f, 3.81f);
            Cloud(7.41f, 5.02f, 2.43f);
            for (int i = 0; i < 16; i++)
                m.Oval(rocks, i * 1.1f - 8.42f, 0.68f, 0.96f, 2.92f, 1.99f + Mathf.Sin(i * 0.93f), 0.12f);
            for (int i = 0; i < 5; i++)
                m.Plate(i % 2 == 0 ? white : light, -5.39f, 1.8f + i * 0.34f, 0.81f, 0.75f - i * 0.061f, 0.354f);
            m.Plate(deep, -5.39f, 3.39f, 0.77f, 0.85f, 0.147f);
            m.Plate(deep, -5.39f, 3.655f, 0.75f, 0.482f, 0.484f);
            m.Plate(white, -5.39f, 3.655f, 0.68f, 0.332f, 0.302f);
            m.Disc(light, -5.39f, 3.89f, 0.81f, 0.497f);
            m.Plate(light, -5.39f, 3.89f, 0.62f, 0.648f, 0.108f);
            m.Oval(rocks, -5.39f, 1.43f, 0.6f, 3.28f, 1.15f, 0.15f);
            m.Plate(water, 0, -3.53f, 0.46f, 48, 10);
            m.Plate(sea, 0, -4.26f, 0.38f, 48, 10);
            m.Plate(deep, 0, -5.83f, 0.29f, 48, 10);
            for (int i = 0; i < 38; i++)
            {
                float x = (i * 6.831f) % 17f - 8.5f;
                float y = (i * 0.785f) % 4f - 2.65f;
                m.Plate(y > 0.2f ? mist : water, x, y, 0.17f, 0.578f + 0.4f * Mathf.Sin(i * 13f), 0.041f);
            }
            for (int i = 0; i < 3; i++)
            for (int s = -1; s <= 1; s += 2)
                m.Plate(rocks, 1.62f + i * 0.65f + s * 0.108f, 4.42f + Mathf.Sin(i) * 0.51f, 0.15f, 0.296f, 0.069f, 0.03f, s * 23f);
            m.Attach(parent, "Summer harbour");
        }
    }
}
