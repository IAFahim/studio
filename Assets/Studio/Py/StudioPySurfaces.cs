using System;
using System.Collections.Generic;
using Py;
using Py.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;
using Material = UnityEngine.Material;
using Object = UnityEngine.Object;
using PyMaterial = Py.Material;
using PyPose = Py.Pose;
using PyWorld = Py.World;

namespace Studio.PyDemo
{
    [AddComponentMenu("Studio/Py Surfaces"), DisallowMultipleComponent]
    public sealed unsafe class StudioPySurfaces : MonoBehaviour
    {
        const uint GroundLayer = 1u;
        const uint BodyLayer = 2u;

        [Tooltip("Surfaces, crates, cars, pair overrides, input and look. Every number of this demo lives in this asset.")]
        public StudioPySurfaceSettings Settings;
        [Tooltip("The camera that shows the lanes. The demo places it from the settings when it starts.")]
        public Camera View;

        VehicleSim sim;
        bool running;
        InputAction relaunch;
        ushort[] surfaceIds = new ushort[0];
        ushort[] crateIds = new ushort[0];
        int[] crateBodies = new int[0];
        Transform[] crateViews = new Transform[0];
        int[] carBodies = new int[0];
        Transform[] carViews = new Transform[0];
        Transform[] wheelViews = new Transform[0];
        bool[] overridden = new bool[0];
        readonly List<Object> made = new List<Object>();
        float clock;
        GUIStyle panelStyle;

        public bool IsRunning => running;
        public long Tick => running ? sim.World.Tick : 0;
        public ulong Digest => running ? sim.Digest() : 0;
        public int LaneCount => surfaceIds.Length;
        public int CrateKindCount => crateIds.Length;
        public bool HasCars => carBodies.Length > 0;
        public ushort SurfaceId(int lane) => surfaceIds[lane];
        public bool UsesPairOverride(int lane, int kind) => overridden[lane * crateIds.Length + kind];

        public float CrateDistance(int lane, int kind) => Distance(crateBodies[lane * crateIds.Length + kind]);

        public float CarDistance(int lane) => Distance(carBodies[lane]);

        public uint WheelSurface(int lane, int wheel) => sim.Contacts.Ptr[lane * VehiclePresets.CarWheelCount + wheel].Surface;

        public bool WheelOnGround(int lane, int wheel) => sim.Wheels.Ptr[lane * VehiclePresets.CarWheelCount + wheel].Grounded != 0;

        float Distance(int body) => sim.World.Bodies.Ptr[body].Pose.pos.z - Settings.StartDistance;

        void Start() => Begin();

        public void Begin()
        {
            if (running) return;
            if (Settings == null)
            {
                Debug.LogError("Py Surfaces has no settings. Assign a Py Surfaces settings asset to Settings on " + name + ".", this);
                return;
            }
            if (Settings.Surfaces.Count == 0)
            {
                Debug.LogError("Py Surfaces needs at least one entry in Surfaces on " + Settings.name + ".", Settings);
                return;
            }

            PlaceCamera();
            var lanes = Settings.Surfaces.Count;
            var kinds = Settings.Crates.Count;
            var cars = Settings.Cars ? lanes : 0;
            var world = PyWorld.Create(lanes * (kinds + 1) + 16);

            var transferred = false;
            try
            {
                surfaceIds = new ushort[lanes];
                for (var i = 0; i < lanes; i++) surfaceIds[i] = world.AddMaterial(MaterialOf(Settings.Surfaces[i].Friction, Settings.Surfaces[i].Restitution));
                crateIds = new ushort[kinds];
                for (var k = 0; k < kinds; k++) crateIds[k] = world.AddMaterial(MaterialOf(Settings.Crates[k].Friction, Settings.Crates[k].Restitution));
                overridden = new bool[lanes * kinds];
                foreach (var pair in Settings.Pairs)
                {
                    var lane = Settings.Surfaces.FindIndex(surface => surface.Name == pair.Surface);
                    var kind = Settings.Crates.FindIndex(crate => crate.Name == pair.Crate);
                    if (lane < 0 || kind < 0)
                    {
                        Debug.LogError("Py Surfaces pair " + pair.Surface + " and " + pair.Crate + " names no surface or no crate in " + Settings.name + ". Fix the names in Pairs.", Settings);
                        continue;
                    }
                    world.SetMaterialPair(surfaceIds[lane], crateIds[kind], pair.Friction, pair.Restitution);
                    overridden[lane * kinds + kind] = true;
                }

                var width = lanes * Settings.LaneWidth;
                var left = -width * 0.5f;
                BuildField(ref world, lanes, left);
                AddWall(ref world, new Vector3(0f, 0.5f, Settings.LaneLength + 0.5f), new Vector3(width + 2f, 1f, 1f));
                AddWall(ref world, new Vector3(left - 0.5f, 0.5f, Settings.LaneLength * 0.5f), new Vector3(1f, 1f, Settings.LaneLength));
                AddWall(ref world, new Vector3(-left + 0.5f, 0.5f, Settings.LaneLength * 0.5f), new Vector3(1f, 1f, Settings.LaneLength));
                AddWall(ref world, new Vector3(0f, 0.5f, -0.5f), new Vector3(width + 2f, 1f, 1f));

                var launch = new V3(0f, 0f, Settings.LaunchSpeed);
                crateBodies = new int[lanes * kinds];
                crateViews = new Transform[lanes * kinds];
                for (var lane = 0; lane < lanes; lane++)
                {
                    var laneLeft = left + lane * Settings.LaneWidth;
                    var spacing = Settings.LaneWidth * 0.5f / Mathf.Max(1, kinds);
                    for (var k = 0; k < kinds; k++)
                    {
                        var crate = Settings.Crates[k];
                        var start = new Vector3(laneLeft + (k + 0.5f) * spacing, crate.Size.y * 0.5f, Settings.StartDistance);
                        var shape = world.Shapes.AddBox(V3.Zero, ToPy(crate.Size * 0.5f), Q.Identity);
                        var body = world.AddDynamic(shape, new PyPose(Q.Identity, ToPy(start)), crate.Mass, new Filter(BodyLayer, ~0u), crateIds[k]);
                        world.MotionRef(body).Linear = launch;
                        crateBodies[lane * kinds + k] = body;
                        crateViews[lane * kinds + k] = MakeBox(Settings.Surfaces[lane].Name + " " + crate.Name, start, crate.Size, crate.Colour);
                    }
                }

                sim = VehicleSim.Create(world, Mathf.Max(1, cars), world.FixedDelta);
                transferred = true;
                sim.SurfaceGrip.Resize(sim.World.Materials.Length);
                for (var i = 0; i < sim.SurfaceGrip.Length; i++) sim.SurfaceGrip.Ptr[i] = 1f;
                for (var lane = 0; lane < lanes; lane++) sim.SurfaceGrip.Ptr[surfaceIds[lane]] = Settings.Surfaces[lane].TyreGrip;
                AddCars(cars, left, launch);
                sim.World.UpdateBroadphase();
                clock = 0f;
                running = true;
                relaunch = Settings.Relaunch == null ? null : Settings.Relaunch.action?.Clone();
                if (isActiveAndEnabled) relaunch?.Enable();
            }
            catch
            {
                if (!transferred) world.Dispose();
                else if (!running) sim.Dispose();
                End();
                surfaceIds = new ushort[0];
                crateIds = new ushort[0];
                overridden = new bool[0];
                throw;
            }
        }

        static PyMaterial MaterialOf(float friction, float restitution)
        {
            var material = PyMaterial.Default;
            material.Friction = friction;
            material.Restitution = restitution;
            return material;
        }

        void BuildField(ref PyWorld world, int lanes, float left)
        {
            var perLane = Mathf.Max(1, Mathf.RoundToInt(Settings.LaneWidth / Settings.CellSize));
            var across = perLane * lanes;
            var along = Mathf.Max(1, Mathf.RoundToInt(Settings.LaneLength / Settings.CellSize));
            var stepX = Settings.LaneWidth / perLane;
            var stepZ = Settings.LaneLength / along;
            var points = new Vector3[(across + 1) * (along + 1)];
            for (var j = 0; j <= along; j++)
                for (var i = 0; i <= across; i++)
                    points[j * (across + 1) + i] = new Vector3(left + i * stepX, 0f, j * stepZ);

            var indices = new int[across * along * 6];
            var materials = new ushort[across * along * 2];
            var laneTriangles = new List<int>[lanes];
            for (var lane = 0; lane < lanes; lane++) laneTriangles[lane] = new List<int>();
            var next = 0;
            for (var j = 0; j < along; j++)
                for (var i = 0; i < across; i++)
                {
                    var lane = i / perLane;
                    var a = j * (across + 1) + i;
                    var b = a + 1;
                    var c = a + across + 1;
                    var d = c + 1;
                    var cell = new[] { a, c, b, b, c, d };
                    for (var n = 0; n < 6; n++) indices[next * 6 + n] = cell[n];
                    materials[next * 2] = surfaceIds[lane];
                    materials[next * 2 + 1] = surfaceIds[lane];
                    laneTriangles[lane].AddRange(cell);
                    next++;
                }

            var vertices = new V3[points.Length];
            for (var v = 0; v < points.Length; v++) vertices[v] = ToPy(points[v]);
            var shape = world.Shapes.AddMesh(vertices, indices, materials);
            world.AddStatic(shape, PyPose.Identity, new Filter(GroundLayer, ~0u));

            var mesh = new Mesh { name = "Py Surfaces Field" };
            made.Add(mesh);
            mesh.vertices = points;
            mesh.subMeshCount = lanes;
            for (var lane = 0; lane < lanes; lane++) mesh.SetTriangles(laneTriangles[lane], lane);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var field = new GameObject("Field");
            made.Add(field);
            field.transform.SetParent(transform, false);
            field.AddComponent<MeshFilter>().sharedMesh = mesh;
            var looks = new Material[lanes];
            for (var lane = 0; lane < lanes; lane++) looks[lane] = Tinted(Settings.SurfaceMaterial, Settings.Surfaces[lane].Colour);
            field.AddComponent<MeshRenderer>().sharedMaterials = looks;
        }

        void AddWall(ref PyWorld world, Vector3 centre, Vector3 size)
        {
            var shape = world.Shapes.AddBox(V3.Zero, ToPy(size * 0.5f), Q.Identity);
            world.AddStatic(shape, new PyPose(Q.Identity, ToPy(centre)), new Filter(GroundLayer, ~0u));
            MakeBox("Wall", centre, size, Settings.WallColour);
        }

        void AddCars(int cars, float left, V3 launch)
        {
            carBodies = new int[cars];
            carViews = new Transform[cars];
            wheelViews = new Transform[cars * VehiclePresets.CarWheelCount];
            if (cars == 0) return;
            Span<float> table = stackalloc float[VehiclePresets.CarTableLength];
            VehiclePresets.WriteCarTable(table, 0);
            var tableStart = sim.AddTable(table);
            Span<WheelSpec> wheels = stackalloc WheelSpec[VehiclePresets.CarWheelCount];
            var size = new Vector3(VehiclePresets.CarSize.x, VehiclePresets.CarSize.y, VehiclePresets.CarSize.z);
            var chassis = sim.World.Shapes.AddBox(V3.Zero, VehiclePresets.CarSize * 0.5f, Q.Identity);
            for (var lane = 0; lane < cars; lane++)
            {
                VehiclePresets.WriteCarWheels(wheels, 0, true, false);
                for (var w = 0; w < wheels.Length; w++) wheels[w].Filter = new Filter(GroundLayer, GroundLayer);
                var start = new Vector3(left + (lane + 0.75f) * Settings.LaneWidth, 0.75f, Settings.StartDistance);
                var body = sim.World.AddDynamic(chassis, new PyPose(Q.Identity, ToPy(start)), VehiclePresets.CarMass, new Filter(BodyLayer, ~0u));
                sim.World.MotionRef(body).CenterOfMass = new PyPose(Q.Identity, VehiclePresets.CarCenterOfMass);
                sim.World.MotionRef(body).Linear = launch;
                var spec = VehiclePresets.Car(0, tableStart);
                spec.SwapThrottleAndBrakeInReverse = false;
                sim.AddCar(body, spec, wheels);
                sim.Inputs.Ptr[lane] = new VehicleInput { Brake = Settings.CarBrake };
                carBodies[lane] = body;

                var root = new GameObject(Settings.Surfaces[lane].Name + " car");
                made.Add(root);
                root.transform.SetParent(transform, false);
                root.transform.position = start;
                carViews[lane] = root.transform;
                MakeBox("Body", start, size, Settings.CarColour).SetParent(root.transform, true);
                for (var w = 0; w < wheels.Length; w++)
                {
                    var wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    made.Add(wheel);
                    wheel.name = "Wheel " + w;
                    Destroy(wheel.GetComponent<Collider>());
                    wheel.transform.SetParent(root.transform, false);
                    wheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    wheel.transform.localScale = new Vector3(wheels[w].Radius * 2f, wheels[w].Width * 0.5f, wheels[w].Radius * 2f);
                    wheel.GetComponent<MeshRenderer>().sharedMaterial = Tinted(Settings.BodyMaterial, Settings.WheelColour);
                    wheelViews[lane * wheels.Length + w] = wheel.transform;
                }
            }
        }

        Transform MakeBox(string title, Vector3 centre, Vector3 size, Color colour)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            made.Add(box);
            box.name = title;
            Destroy(box.GetComponent<Collider>());
            box.transform.SetParent(transform, false);
            box.transform.position = centre;
            box.transform.localScale = size;
            box.GetComponent<MeshRenderer>().sharedMaterial = Tinted(Settings.BodyMaterial, colour);
            return box.transform;
        }

        Material Tinted(Material look, Color colour)
        {
            if (look == null) return null;
            var tinted = new Material(look) { color = colour };
            made.Add(tinted);
            return tinted;
        }

        public void PlaceCamera()
        {
            if (View == null || Settings == null) return;
            View.transform.position = Settings.CameraPosition;
            View.transform.LookAt(Settings.CameraTarget);
            View.clearFlags = CameraClearFlags.SolidColor;
            View.backgroundColor = Settings.Background;
        }

        void OnEnable() => relaunch?.Enable();

        void OnDisable() => relaunch?.Disable();

        public void Relaunch()
        {
            End();
            Begin();
        }

        public void Step(int ticks = 1)
        {
            if (!running) return;
            for (var i = 0; i < ticks; i++) StepOnce();
            WriteTransforms();
        }

        void StepOnce()
        {
            sim.Workers = sim.World.WorkersFor(Settings.Workers);
            sim.Step();
        }

        void Update()
        {
            if (!running) return;
            if (relaunch != null && relaunch.WasPressedThisFrame())
            {
                Relaunch();
                return;
            }

            var dt = sim.World.FixedDelta;
            clock += Time.deltaTime;
            var ticks = 0;
            while (clock >= dt && ticks < Settings.MostTicksPerFrame)
            {
                StepOnce();
                clock -= dt;
                ticks++;
            }

            if (ticks == Settings.MostTicksPerFrame) clock = 0f;
            if (ticks > 0) WriteTransforms();
        }

        void WriteTransforms()
        {
            var bodies = sim.World.Bodies.Ptr;
            for (var i = 0; i < crateBodies.Length; i++) Place(crateViews[i], bodies[crateBodies[i]].Pose);
            for (var car = 0; car < carBodies.Length; car++)
            {
                Place(carViews[car], bodies[carBodies[car]].Pose);
                for (var w = 0; w < VehiclePresets.CarWheelCount; w++)
                {
                    var index = car * VehiclePresets.CarWheelCount + w;
                    var spec = sim.WheelSpecs.Ptr[index];
                    var state = sim.Wheels.Ptr[index];
                    wheelViews[index].localPosition = new Vector3(spec.SuspensionPosition.x, spec.SuspensionPosition.y - state.SuspensionLength, spec.SuspensionPosition.z);
                }
            }
        }

        static void Place(Transform view, PyPose pose) =>
            view.SetPositionAndRotation(new Vector3(pose.pos.x, pose.pos.y, pose.pos.z), new Quaternion(pose.rot.x, pose.rot.y, pose.rot.z, pose.rot.w));

        void OnGUI()
        {
            if (!running) return;
            panelStyle ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, padding = new RectOffset(12, 12, 10, 10), richText = true, wordWrap = true };
            panelStyle.fontSize = Settings.FontSize;
            var panel = new Rect(12f, 12f, Settings.PanelWidth, Settings.PanelHeight);
            GUI.Box(panel, PanelText(), panelStyle);
            if (GUI.Button(new Rect(panel.x + 12f, panel.yMax - 40f, 150f, 28f), "Launch again (Space)")) Relaunch();
        }

        string PanelText()
        {
            var text = "<b>" + Settings.Title + "</b>\n" + Settings.Help + "\n";
            for (var lane = 0; lane < LaneCount; lane++)
            {
                var surface = Settings.Surfaces[lane];
                text += "<b>" + surface.Name + "</b> friction " + surface.Friction.ToString("0.##") + ", tyre grip " + surface.TyreGrip.ToString("0.##") + ":";
                for (var k = 0; k < CrateKindCount; k++)
                    text += " " + Settings.Crates[k].Name + " " + CrateDistance(lane, k).ToString("0.0") + " m" + (UsesPairOverride(lane, k) ? " (pair)" : "");
                if (HasCars) text += ", car " + CarDistance(lane).ToString("0.0") + " m";
                text += "\n";
            }
            return text + "Tick " + Tick;
        }

        void End()
        {
            if (running)
            {
                sim.Dispose();
                running = false;
            }

            relaunch?.Dispose();
            relaunch = null;
            foreach (var item in made)
                if (item != null) Destroy(item);
            made.Clear();
            crateBodies = new int[0];
            crateViews = new Transform[0];
            carBodies = new int[0];
            carViews = new Transform[0];
            wheelViews = new Transform[0];
        }

        void OnDestroy() => End();

        static V3 ToPy(Vector3 v) => new V3(v.x, v.y, v.z);
    }
}
