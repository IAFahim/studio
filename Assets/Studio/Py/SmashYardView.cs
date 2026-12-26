using System.Collections.Generic;
using Py;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Studio.PyDemo
{
    sealed unsafe class SmashYardView
    {
        readonly StudioSmashYardSettings style;
        readonly SmashSimulation yard;
        readonly Transform root;
        readonly MaterialPropertyBlock paint = new MaterialPropertyBlock();
        readonly List<Object> assets = new List<Object>();
        readonly Transform[] intact = new Transform[3];
        readonly Transform[] crates = new Transform[6];
        readonly Transform[] pieces;
        readonly Transform stone;
        readonly Transform grenade;
        readonly Transform arrow;
        readonly Transform[] dust = new Transform[22];
        readonly AudioSource speaker;
        readonly AudioClip crash;
        readonly AudioClip chime;
        float age;
        float force;
        Vector3 center;

        public SmashYardView(Transform parent, StudioSmashYardSettings settings, SmashSimulation simulation)
        {
            style = settings;
            yard = simulation;
            root = Group(parent, "Sunbreak Foundry");
            speaker = root.gameObject.AddComponent<AudioSource>();
            crash = Sound(false);
            chime = Sound(true);
            BuildYard();
            pieces = new Transform[yard.Walls.Pieces.Length];
            for (int i = 0; i < intact.Length; i++) BuildTarget(i);
            foreach (var piece in pieces) piece.gameObject.SetActive(false);
            for (int i = 0; i < crates.Length; i++) crates[i] = Crate();
            stone = Make(root, "Iron ball", PrimitiveType.Sphere, Vector3.zero, Vector3.one * (2 * style.Physics.BoulderRadius), style.Steel);
            grenade = Make(root, "Grenade", PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.28f, style.Clay);
            Box(grenade, Vector3.up * 0.52f, new Vector3(0.38f, 0.3f, 0.38f), style.Steel);
            arrow = Group(root, "Arrow");
            Box(arrow, Vector3.back * 0.46f, new Vector3(0.05f, 0.05f, 0.92f), style.Steel);
            Box(arrow, Vector3.back * 0.85f, new Vector3(0.2f, 0.05f, 0.24f), style.Clay);
            for (int i = 0; i < dust.Length; i++)
                dust[i] = Make(root, "Dust", PrimitiveType.Sphere, Vector3.zero, Vector3.one, i % 4 == 0 ? style.Honey : style.Concrete);
            ClearEffects();
        }

        static Transform Group(Transform parent, string name)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        Transform Make(Transform parent, string name, PrimitiveType kind, Vector3 position, Vector3 scale, Color color)
        {
            var item = GameObject.CreatePrimitive(kind);
            var collider = item.GetComponent<Collider>();
            collider.enabled = false;
            Object.Destroy(collider);
            item.name = name;
            item.transform.SetParent(parent, false);
            item.transform.localPosition = position;
            item.transform.localScale = scale;
            Tint(item, color);
            return item.transform;
        }

        void Tint(GameObject item, Color color)
        {
            var renderer = item.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = style.Paint;
            paint.SetColor("_BaseColor", color);
            paint.SetColor("_Color", color);
            renderer.SetPropertyBlock(paint);
        }

        Transform Box(Transform parent, Vector3 at, Vector3 size, Color paint, float tilt = 0)
        {
            var box = Make(parent, "Panel", PrimitiveType.Cube, at, size, paint);
            box.localRotation = Quaternion.Euler(0, 0, tilt);
            return box;
        }

        void BuildYard()
        {
            Box(root, new Vector3(0, -0.1f, -8), new Vector3(40, 0.2f, 24), style.Concrete);
            Box(root, new Vector3(0, 0.005f, -10), new Vector3(40, 0.01f, 12), style.Steel);
            Box(root, new Vector3(0, 0.015f, -4), new Vector3(40, 0.01f, 0.16f), style.Honey);
            var track = Color.Lerp(style.Steel, style.Sky, 0.2f);
            for (int lane = -1; lane <= 1; lane++)
            {
                float x = lane * 5;
                Box(root, new Vector3(x, 0.02f, -8), new Vector3(4.7f, 0.01f, 7.5f), track);
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Box(root, new Vector3(x + sign * 2.3f, 0.03f, -8), new Vector3(0.06f, 0.01f, 7.5f), style.Honey);
                    Box(root, new Vector3(x + sign * 2.3f, 0.01f, -1.9f), new Vector3(0.08f, 0.01f, 3.8f), Color.white);
                    for (int row = 0; row < 2; row++)
                    {
                        var stripe = Box(root, new Vector3(x + sign * 0.55f, 0.04f, -6 - row * 1.35f),
                            new Vector3(1.38f, 0.01f, 0.32f), row == 0 ? style.Honey : Color.white);
                        stripe.localRotation = Quaternion.Euler(0, sign * 35, 0);
                    }
                }
            }
            BuildSkyline();
            Box(root, new Vector3(0, 0.6f, 4), new Vector3(40, 1.2f, 0.25f), style.Steel);
            Box(root, new Vector3(0, 1.23f, 4), new Vector3(40, 0.08f, 0.3f), style.Honey);
            for (int i = -24; i <= 24; i++)
                Box(root, new Vector3(i * 0.56f, 0.95f, 3.85f), new Vector3(0.23f, 0.36f, 0.04f), style.Honey, -35);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 8.7f;
                Box(root, new Vector3(x, 2.4f, 4), new Vector3(0.18f, 4.8f, 0.2f), style.Steel);
                Box(root, new Vector3(x - side * 0.68f, 4.45f, 4), new Vector3(1.32f, 0.69f, 0.1f), style.Clay);
                Box(root, new Vector3(x - side * 0.68f, 4.45f, 3.92f), new Vector3(1.32f, 0.13f, 0.05f), Color.white);
            }
        }

        void BuildSkyline()
        {
            for (int layer = 0; layer < 2; layer++)
            {
                var facade = Color.Lerp(style.Sky, layer == 0 ? Color.white : style.Steel, 0.28f);
                for (int i = -10; i <= 10; i++)
                {
                    float x = i * 1.4f + layer * 0.7f;
                    float z = 10 - layer * 3;
                    float height = 1.2f + Mathf.Sin(i * 2.7f + layer) * 0.72f;
                    Box(root, new Vector3(x, height / 2, z), new Vector3(1.42f, height, 1), facade);
                    if (layer == 0 || height < 1.4f) continue;
                    for (int window = -1; window <= 1; window++)
                        Box(root, new Vector3(x + window * 0.35f, height - 0.28f, z - 0.52f),
                            new Vector3(0.2f, 0.25f, 0.04f), style.Sky);
                }
            }
            var sun = Make(root, "Sun", PrimitiveType.Cylinder, new Vector3(2.7f, 2.5f, 8),
                new Vector3(1.46f, 0.05f, 1.46f), Color.Lerp(style.Honey, Color.white, 0.4f));
            sun.localRotation = Quaternion.Euler(73, 0, 0);
            sun.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 3; i++)
                {
                    var cloud = Make(root, "Cloud", PrimitiveType.Sphere, new Vector3(side * (4.8f + i), 3.2f, 6),
                        new Vector3(1.95f, i == 1 ? 1.24f : 0.62f, 0.8f), Color.white);
                    cloud.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
        }

        Transform Crate()
        {
            var box = Box(root, Vector3.zero, Vector3.one * 0.94f, style.Timber);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Box(box, new Vector3(0, sign * 0.42f, -0.51f), new Vector3(1, 0.1f, 0.05f), style.Honey);
                Box(box, new Vector3(sign * 0.44f, 0, -0.51f), new Vector3(0.1f, 1, 0.05f), style.Honey);
                Box(box, new Vector3(0, 0, -0.52f), new Vector3(1.12f, 0.09f, 0.04f), style.Honey, 45 * sign);
            }
            return box;
        }

        void BuildTarget(int id)
        {
            var target = yard.Walls[id];
            bool glass = id == SmashSimulation.Glass;
            Color color = glass ? style.Glass : id == 0 ? style.Clay : style.Honey;
            var panel = Box(root, Vector3.zero, Position(target.HalfExtents) * 2, color);
            intact[id] = panel;
            if (glass)
            {
                for (int i = 0; i < 2; i++)
                    Box(panel, new Vector3(-0.18f + i * 0.14f, 0.1f, -0.55f), new Vector3(0.066f, 0.69f, 0.04f), Color.white, -28);
            }
            else
            {
                for (int i = 1; i < 6; i++)
                    Box(panel, new Vector3(0, i / 6f - 0.5f, -0.505f), new Vector3(1, 0.013f, 0.01f), style.Concrete);
                for (int i = 1; i < 8; i++)
                    Box(panel, new Vector3(i / 8f - 0.5f, 0, -0.505f), new Vector3(0.009f, 1, 0.01f), style.Concrete);
                for (int i = 0; i < 3; i++)
                {
                    float radius = 0.44f - i * 0.15f;
                    Make(panel, "Bullseye", PrimitiveType.Cylinder, new Vector3(0, 0, -0.53f - i * 0.02f),
                        new Vector3(radius, 0.01f, radius * 4 / 3), i == 1 ? style.Steel : Color.white).localRotation = Quaternion.Euler(90, 0, 0);
                }
            }
            for (int i = target.FirstPiece; i < target.FirstPiece + target.PieceCount; i++)
            {
                var tint = Color.Lerp(color, Color.white, (i * 17 % 7) * 0.034f);
                pieces[i] = glass ? Shard(yard.Walls.Pieces.Ptr[i].Shape, tint) : Box(root, Vector3.zero, Vector3.one * 0.486f, tint);
            }
        }

        Transform Shard(int index, Color color)
        {
            ref var store = ref yard.World.Shapes;
            var shape = store[index];
            var vertices = new List<Vector3>();
            var indices = new List<int>();
            for (int i = 0; i < shape.Count2; i++)
            {
                var face = store.Faces.Ptr[shape.Data2 + i];
                int start = vertices.Count;
                for (int k = 0; k < face.Count; k++)
                {
                    int vertex = store.FaceIndices.Ptr[face.FirstIndex + k];
                    vertices.Add(Position(store.Vertices.Ptr[shape.Data + vertex]));
                    if (k < 2) continue;
                    indices.Add(start);
                    indices.Add(start + k - 1);
                    indices.Add(start + k);
                }
            }
            var mesh = new Mesh { name = "Yard glass", vertices = vertices.ToArray(), triangles = indices.ToArray() };
            mesh.RecalculateNormals();
            assets.Add(mesh);
            var shard = Group(root, "Glass shard");
            shard.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            shard.gameObject.AddComponent<MeshRenderer>();
            Tint(shard.gameObject, color);
            return shard;
        }

        public static Vector3 Position(V3 p) => new Vector3(p.x, p.y, p.z);

        void Follow(Transform item, int body)
        {
            var pose = yard.World.BodyRef(body).Pose;
            var q = pose.rot;
            item.SetPositionAndRotation(Position(pose.pos), new Quaternion(q.x, q.y, q.z, q.w));
        }

        public void Draw()
        {
            for (int i = 0; i < crates.Length; i++) Follow(crates[i], yard.Crates[i]);
            for (int i = 0; i < intact.Length; i++)
            {
                var wall = yard.Walls[i];
                if (intact[i].gameObject.activeSelf != wall.IsIntact)
                {
                    intact[i].gameObject.SetActive(wall.IsIntact);
                    for (int j = wall.FirstPiece; j < wall.FirstPiece + wall.PieceCount; j++)
                        pieces[j].gameObject.SetActive(!wall.IsIntact);
                }
                if (wall.IsIntact) Follow(intact[i], wall.Body);
                else
                    for (int j = wall.FirstPiece; j < wall.FirstPiece + wall.PieceCount; j++)
                        Follow(pieces[j], yard.Walls.PieceBodies.Ptr[j]);
            }
            stone.gameObject.SetActive(yard.Rock >= 0);
            if (yard.Rock >= 0) Follow(stone, yard.Rock);
            bool live = yard.Shots.IsAlive(0);
            bool dart = yard.LastTool == YardTool.Arrow;
            grenade.gameObject.SetActive(live && !dart);
            arrow.gameObject.SetActive(live && dart);
            if (!live) return;
            var shot = dart ? arrow : grenade;
            shot.position = Position(yard.Shots.Position(0));
            if (dart) shot.forward = Position(yard.Shots.Velocity(0));
        }

        AudioClip Sound(bool glass)
        {
            var clip = AudioClip.Create(glass ? "Splinters" : "Rubble", 16000, 1, 32000, false);
            assets.Add(clip);
            var samples = new float[clip.samples];
            uint seed = 52;
            float low = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                seed = unchecked(seed * 1664525u + 1013904223u);
                float noise = (seed >> 8) / 8388608f - 1;
                low += (noise - low) * 0.12f;
                float t = i / 32000f;
                samples[i] = glass ? (noise + Mathf.Sin(15100 * t)) * Mathf.Exp(-10 * t) * 0.44f :
                    (low * 2 + Mathf.Sin(t * 440 / (1 + t * 3)) * 0.5f) * Mathf.Exp(-9 * t);
            }
            clip.SetData(samples, 0);
            return clip;
        }

        public void Break(V3 point, float impulse)
        {
            center = Position(point);
            force = Mathf.Clamp(impulse / 600f, 0.2f, 1f);
            age = 0;
            speaker.PlayOneShot(center.x > 2.5f ? chime : crash, style.Volume * force);
        }

        public void ClearEffects()
        {
            speaker.Stop();
            force = 0;
            age = float.MaxValue;
            foreach (var puff in dust) puff.gameObject.SetActive(false);
        }

        public void Animate(Camera camera, float delta)
        {
            if (force == 0) return;
            age += delta;
            float t = Mathf.Clamp01(age / Mathf.Max(0.01f, style.DustSeconds));
            camera.transform.position = style.CameraPosition + Vector3.up * (style.Shake * force * (1 - t) * Mathf.Sin(age * 90));
            for (int i = 0; i < dust.Length; i++)
            {
                var puff = dust[i];
                puff.gameObject.SetActive(t < 1);
                var outward = new Vector3(Mathf.Cos(i * 2.4f), 0.45f + (i % 5) * 0.25f, Mathf.Sin(i * 2.4f));
                puff.position = center + outward * (0.2f + t * force * 2);
                puff.localScale = Vector3.one * ((1 - t) * (0.32f + 0.1f * (i % 4)));
            }
            if (t >= 1) force = 0;
        }

        public void Dispose()
        {
            if (root) Object.Destroy(root.gameObject);
            foreach (var asset in assets) Object.Destroy(asset);
        }
    }
}
