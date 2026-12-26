using Py;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Studio.PyDemo
{
    sealed class ParcelWorkshop
    {
        readonly StudioParcelFactorySettings style;
        readonly Transform root, flap, deck, beam, hook, cable;
        readonly Transform[] rollers = new Transform[20];
        readonly Transform[] parcels = new Transform[ParcelSimulation.Capacity];
        readonly MeshRenderer[] cartons = new MeshRenderer[ParcelSimulation.Capacity];
        readonly MaterialPropertyBlock paint = new MaterialPropertyBlock();
        readonly Transform[] cleats = new Transform[16];
        int scans;

        public ParcelWorkshop(Transform owner, StudioParcelFactorySettings settings)
        {
            style = settings;
            root = Group(owner, "Mint Street Dispatch");
            var dark = style.Ink;
            var trim = style.Cream;
            var gold = style.Gold;
            var mint = style.Mint;
            Box(root, "Plinth", 0, -2.35f, 0, 16, .7f, 12, dark);
            Box(root, "Tiles", 0, -2.05f, 0, 16, .1f, 12, mint);
            for (int i = -7; i < 8; i++) Box(root, "Grout", i, -2, 0, .018f, .01f, 12, dark);
            for (int i = -5; i < 6; i++) Box(root, "Grout", 0, -2, i, 16, .01f, .018f, dark);
            for (int i = -6; i <= 1; i++)
            {
                Box(root, "Stand", i, -1.2f, 0, .2f, 1.6f, .81f, dark);
                Box(root, "Boot", i, -1.86f, 0, .41f, .27f, 1.14f, gold);
            }
            Box(root, "Belt", -2, -.15f, 0, 8, .3f, 1.2f, dark);
            for (int i = 0; i < rollers.Length; i++)
            {
                float x = -5.8f+.4f*i;
                rollers[i] = Round(root, "Drum", x, -.21f, 0, .39f, 1.29f, trim);
                Round(root, "Hub", x, -.21f, .67f, .23f, .08f, dark);
                Box(rollers[i], "Spoke", 0, .52f, 0, .84f, .04f, .16f, gold);
            }
            for (int i = 0; i < cleats.Length; i++)
                cleats[i] = Box(root, "Tread", 0, 0, 0, .055f, .01f, 1.15f, mint);
            Box(root, "Sill", -2, -.45f, 0, 8, .13f, 1.36f, gold);
            Box(root, "Feed tower", -5.4f, .22f, -.75f, 1.28f, 4.42f, .28f, dark);
            Box(root, "Hopper", -5.4f, 1.65f, 0, 1.23f, .93f, 1.15f, gold);
            Box(root, "Rim", -5.4f, 2.15f, 0, 1.54f, .22f, 1.44f, trim);
            Box(root, "Mouth", -5.4f, 2.27f, 0, 1.23f, .04f, 1.18f, dark);
            Box(root, "Add", -5.4f, 1.65f, .59f, .59f, .13f, .04f, dark);
            Box(root, "Add", -5.4f, 1.65f, .59f, .13f, .59f, .04f, dark);
            for (int i = -1; i <= 1; i += 2)
            {
                Box(root, "Scanner", -1.4f, .56f, i*.7f, .21f, 1.53f, .17f, dark);
                Box(root, "Lens", -1.4f, .64f, i*.65f, .24f, .29f, .24f, mint);
            }
            beam = Box(root, "Beam", -1.4f, .59f, 0, .06f, .06f, 1.23f, trim);
            flap = Group(root, "Diverter");
            Box(flap, "Paddle", 1, 0, 0, 2, .56f, .1f, gold);
            for (int i = 0; i < 4; i++) Box(flap, "Caution", .3f+i*.41f, 0, .055f, .15f, .54f, .02f, dark).localRotation = Quaternion.Euler(0, 0, 22);
            Box(flap, "Pivot", 0, 0, 0, .24f, .9f, .24f, dark);
            var slide = Box(root, "Slide", .7f, -1.6f, 2.1f, 3.6f, .2f, 3.4f, style.Coral);
            slide.localRotation = Quaternion.Euler(.81f*Mathf.Rad2Deg, 0, 0);
            for (int i = -1; i <= 1; i += 2)
                Box(slide, "Edge", i*.49f, .65f, 0, .035f, .35f, 1, trim);
            Box(root, "Receiving bin", 1, -1.87f, 3.62f, 3.9f, .24f, 1.4f, style.Coral);
            Box(root, "Lip", 1, -1.53f, 4.25f, 3.9f, .52f, .17f, style.Coral);
            deck = Group(root, "Elevator");
            Box(deck, "Platform", 0, 0, 0, 1.94f, .3f, 1.7f, style.Blue);
            Box(deck, "Edge", 0, 0, .86f, 1.94f, .18f, .05f, trim);
            for (int i = 0; i < 2; i++)
            {
                Box(root, "Rail", 2.12f+i*1.76f, .46f, -.97f, .19f, 4.92f, .18f, dark);
                Round(root, "Tyre", 3.96f+i*1.48f, .44f, .08f, .82f, 1.5f, dark);
                Round(root, "Chrome", 3.96f+i*1.48f, .44f, .85f, .4f, .1f, trim);
            }
            Box(root, "Truck bed", 4.83f, 1, 0, 1.75f, .3f, 1.75f, dark);
            Box(root, "Cab", 5.43f, 1.7f, 0, 1.33f, 1.27f, 1.56f, style.Blue);
            Box(root, "Glass", 5.54f, 1.95f, 0, 1.14f, .51f, 1.61f, dark);
            Box(root, "Roof", 5.43f, 2.36f, 0, 1.43f, .15f, 1.71f, trim);
            Box(root, "Stop", 4.1f, 1, 0, .2f, 4, 1.7f, style.Blue);
            Box(root, "Landing", 4.5f, 1.91f, 0, .8f, .17f, 1.69f, style.Blue);
            hook = Box(root, "Magnet", 0, 0, 0, .51f, .2f, .51f, gold);
            cable = Box(root, "Cable", 0, 0, 0, .04f, 1, .04f, dark);
            for (int i = 0; i < parcels.Length; i++)
            {
                parcels[i] = Group(root, "Parcel");
                cartons[i] = Box(parcels[i], "Carton", 0, 0, 0, .64f, .64f, .64f, trim).GetComponent<MeshRenderer>();
                Box(parcels[i], "Tape", 0, 0, 0, .12f, .65f, .65f, trim);
                Box(parcels[i], "Label", .17f, .33f, 0, .16f, .02f, .28f, trim);
                parcels[i].gameObject.SetActive(false);
            }
        }

        static Transform Group(Transform parent, string title)
        {
            var item = new GameObject(title).transform;
            item.SetParent(parent, false);
            return item;
        }

        Transform Box(Transform parent, string title, float x, float y, float z, float width, float height, float depth, Color color)
            => Make(parent, title, PrimitiveType.Cube, new Vector3(x, y, z), new Vector3(width, height, depth), color);

        Transform Round(Transform parent, string title, float x, float y, float z, float diameter, float length, Color color)
        {
            var wheel = Make(parent, title, PrimitiveType.Cylinder, new Vector3(x, y, z), new Vector3(diameter, length*.5f, diameter), color);
            wheel.localRotation = Quaternion.Euler(90, 0, 0);
            return wheel;
        }

        Transform Make(Transform parent, string title, PrimitiveType type, Vector3 at, Vector3 size, Color color)
        {
            var item = GameObject.CreatePrimitive(type);
            item.name = title;
            Object.Destroy(item.GetComponent<Collider>());
            item.transform.SetParent(parent, false);
            item.transform.localPosition = at;
            item.transform.localScale = size;
            var renderer = item.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = style.Paint;
            Tint(renderer, color);
            return item.transform;
        }

        void Tint(MeshRenderer renderer, Color color)
        {
            paint.SetColor("_BaseColor", color);
            paint.SetColor("_Color", color);
            renderer.SetPropertyBlock(paint);
        }

        public static Vector3 Position(V3 p) => new Vector3(p.x, p.y, p.z);

        static void Place(Transform item, Py.Pose pose)
        {
            var q = pose.rot;
            item.SetPositionAndRotation(Position(pose.pos), new Quaternion(q.x, q.y, q.z, q.w));
        }

        public void Draw(ParcelSimulation line)
        {
            Place(flap, line.Arm);
            Place(deck, line.Deck);
            float angle = line.Travel * Mathf.Rad2Deg / .195f;
            var rotation = Quaternion.Euler(0, 0, -angle) * Quaternion.Euler(90, 0, 0);
            for (int i = 0; i < cleats.Length; i++)
                cleats[i].localPosition = new Vector3(-6 + (line.Travel + i * .5f) % 8, .005f, 0);
            foreach (var drum in rollers) drum.localRotation = rotation;
            if (scans != line.Seen)
            {
                scans = line.Seen;
                Tint(beam.GetComponent<MeshRenderer>(), line.LastRed ? style.Coral : style.Blue);
            }
            for (int i = 0; i < parcels.Length; i++)
            {
                bool live = i < line.Boxes.Count;
                if (parcels[i].gameObject.activeSelf != live) parcels[i].gameObject.SetActive(live);
                if (!live) continue;
                int id = line.Boxes[i];
                Place(parcels[i], line.At(id));
                Tint(cartons[i], line.Red(id) ? style.Coral : style.Blue);
            }
            hook.gameObject.SetActive(line.Holding);
            cable.gameObject.SetActive(line.Holding);
            if (!line.Holding) return;
            var top = Position(line.At(line.Held).pos) + Vector3.up*.43f;
            hook.position = top;
            cable.position = top + Vector3.up*3;
            cable.localScale = new Vector3(.04f, 6, .04f);
        }

        public void Dispose()
        {
            if (!root) return;
            root.gameObject.SetActive(false);
            Object.Destroy(root.gameObject);
        }
    }
}
