using System.Collections.Generic;
using Py;
using UnityEngine;
using UnityEngine.InputSystem;
using Material = UnityEngine.Material;
using PyJoint = Py.Joint;
using PyJointDrive = Py.JointDrive;
using PyMaterial = Py.Material;
using PyPose = Py.Pose;
using PyWorld = Py.World;

namespace Studio.PyDemo
{
    [AddComponentMenu("Studio/Py Grab"), DisallowMultipleComponent]
    public sealed unsafe class StudioPyGrab : MonoBehaviour
    {
        [Tooltip("Crates, grab strength, input and look. Every number of this demo lives in this asset.")]
        public StudioPyGrabSettings Settings;
        [Tooltip("The camera the pointer looks through. The demo places it from the settings when it starts.")]
        public Camera View;

        PyWorld world;
        bool running;
        InputAction putBack;
        InputAction point;
        InputAction press;
        int[] crateBodies = new int[0];
        Transform[] crateViews = new Transform[0];
        readonly List<Object> made = new List<Object>();
        int grab = -1;
        int heldCrate = -1;
        Plane dragPlane;
        Vector3 target;
        float clock;
        GUIStyle panelStyle;

        public bool IsRunning => running;
        public long Tick => running ? world.Tick : 0;
        public ulong Digest => running ? world.Digest() : 0;
        public int CrateCount => crateBodies.Length;
        public bool IsHolding => grab >= 0;
        public int HeldCrate => heldCrate;
        public Vector3 Target => target;
        public float Gravity => running ? -world.Gravity.y : 0f;

        public Vector3 CratePosition(int crate)
        {
            var pose = world.Bodies.Ptr[crateBodies[crate]].Pose;
            return new Vector3(pose.pos.x, pose.pos.y, pose.pos.z);
        }

        public float WeightOf(int crate) => Settings.Crates[crate].Mass * Gravity;

        public bool CanLift(int crate) => WeightOf(crate) < Settings.MaxForce;

        void Start() => Begin();

        public void Begin()
        {
            if (running) return;
            if (Settings == null)
            {
                Debug.LogError("Py Grab has no settings. Assign a Py Grab settings asset to Settings on " + name + ".", this);
                return;
            }

            PlaceCamera();
            var crates = Settings.Crates;
            world = PyWorld.Create(crates.Count + 16);
            try
            {
                var material = PyMaterial.Default;
                material.Friction = Settings.Friction;
                var surface = world.AddMaterial(material);
                var half = Settings.FloorSize * 0.5f;
                var floor = world.Shapes.AddBox(new V3(0f, -0.5f, 0f), new V3(half, 0.5f, half), Q.Identity);
                world.AddStatic(floor, PyPose.Identity, Filter.Default, surface);
                MakeView("Floor", new Vector3(0f, -0.5f, 0f), new Vector3(Settings.FloorSize, 1f, Settings.FloorSize), Settings.FloorMaterial, null);

                crateBodies = new int[crates.Count];
                crateViews = new Transform[crates.Count];
                for (var i = 0; i < crates.Count; i++)
                {
                    var crate = crates[i];
                    var shape = world.Shapes.AddBox(V3.Zero, ToPy(crate.Size * 0.5f), Q.Identity);
                    crateBodies[i] = world.AddDynamic(shape, new PyPose(Q.Identity, ToPy(crate.Position)), crate.Mass, Filter.Default, surface);
                    crateViews[i] = MakeView(crate.Name, crate.Position, crate.Size, Settings.CrateMaterial, crate.Colour);
                }

                world.UpdateBroadphase();
                grab = -1;
                heldCrate = -1;
                clock = 0f;
                running = true;
                putBack = Own(Settings.PutBack);
                point = Own(Settings.Point);
                press = Own(Settings.Press);
                if (isActiveAndEnabled) EnableControls();
            }
            catch
            {
                if (!running) world.Dispose();
                End();
                throw;
            }
        }

        static InputAction Own(InputActionReference reference) => reference == null ? null : reference.action?.Clone();

        void OnEnable() => EnableControls();

        void EnableControls()
        {
            putBack?.Enable();
            point?.Enable();
            press?.Enable();
        }

        void OnDisable()
        {
            putBack?.Disable();
            point?.Disable();
            press?.Disable();
            EndGrab();
        }

        public void PlaceCamera()
        {
            if (View == null || Settings == null) return;
            View.transform.position = Settings.CameraPosition;
            View.transform.LookAt(Settings.CameraTarget);
            View.clearFlags = CameraClearFlags.SolidColor;
            View.backgroundColor = Settings.Background;
        }

        Transform MakeView(string title, Vector3 position, Vector3 size, Material look, Color? colour)
        {
            var view = GameObject.CreatePrimitive(PrimitiveType.Cube);
            view.name = title;
            Destroy(view.GetComponent<Collider>());
            view.transform.SetParent(transform, false);
            view.transform.position = position;
            view.transform.localScale = size;
            made.Add(view);
            if (look != null)
            {
                var renderer = view.GetComponent<MeshRenderer>();
                if (colour.HasValue)
                {
                    var tinted = new Material(look) { color = colour.Value };
                    made.Add(tinted);
                    renderer.sharedMaterial = tinted;
                }
                else renderer.sharedMaterial = look;
            }
            return view.transform;
        }

        public void PutBack()
        {
            End();
            Begin();
        }

        public bool BeginGrab(Ray ray)
        {
            if (!running) return false;
            EndGrab();
            var direction = ray.direction.normalized;
            var input = new RayInput(ToPy(ray.origin), ToPy(ray.origin + direction * Settings.Reach), Filter.Default);
            if (!world.CastRay(input, out RayHit hit)) return false;
            var crate = System.Array.IndexOf(crateBodies, hit.Body);
            if (crate < 0) return false;

            var pose = world.Bodies.Ptr[hit.Body].Pose;
            var rotation = new Quaternion(pose.rot.x, pose.rot.y, pose.rot.z, pose.rot.w);
            var point = new Vector3(hit.Position.x, hit.Position.y, hit.Position.z);
            var grip = Quaternion.Inverse(rotation) * (point - new Vector3(pose.pos.x, pose.pos.y, pose.pos.z));
            var level = default(PyJointDrive);
            if (Settings.HoldLevel)
                level = new PyJointDrive
                {
                    Target = ToPy(Quaternion.Euler(0f, rotation.eulerAngles.y, 0f)),
                    Stiffness = Settings.LevelStiffness,
                    Damping = Settings.LevelDamping,
                    MaxTorque = Settings.LevelMaxTorque,
                };
            grab = world.AddJoint(PyJoint.Grab(hit.Body, ToPy(grip), PyJoint.World, hit.Position,
                Settings.Stiffness, Settings.Damping, Settings.MaxForce, level));
            heldCrate = crate;
            target = point;
            dragPlane = new Plane(View != null ? -View.transform.forward : Vector3.back, point);
            return true;
        }

        public void DragAlong(Ray ray)
        {
            if (!IsHolding) return;
            if (dragPlane.Raycast(ray, out var enter)) target = ray.GetPoint(enter);
        }

        public void DragTo(Vector3 point)
        {
            if (IsHolding) target = point;
        }

        public void EndGrab()
        {
            if (!IsHolding) return;
            world.RemoveGrab(grab);
            grab = -1;
            heldCrate = -1;
        }

        public void Step(int ticks = 1)
        {
            if (!running) return;
            for (var i = 0; i < ticks; i++) StepOnce();
            WriteTransforms();
        }

        void StepOnce()
        {
            if (IsHolding) world.SetGrabTarget(grab, ToPy(target));
            world.Step(world.WorkersFor(Settings.Workers));
        }

        void Update()
        {
            if (!running) return;
            ReadInput();
            var dt = world.FixedDelta;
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

        void ReadInput()
        {
            if (putBack != null && putBack.WasPressedThisFrame())
            {
                PutBack();
                return;
            }

            if (point == null || press == null || View == null) return;
            var screen = point.ReadValue<Vector2>();
            var ray = View.ScreenPointToRay(screen);
            if (press.WasPressedThisFrame() && !PanelRect().Contains(new Vector2(screen.x, Screen.height - screen.y))) BeginGrab(ray);
            else if (press.IsPressed()) DragAlong(ray);
            if (press.WasReleasedThisFrame()) EndGrab();
        }

        void WriteTransforms()
        {
            var bodies = world.Bodies.Ptr;
            for (var i = 0; i < crateBodies.Length; i++)
            {
                var pose = bodies[crateBodies[i]].Pose;
                crateViews[i].SetPositionAndRotation(
                    new Vector3(pose.pos.x, pose.pos.y, pose.pos.z),
                    new Quaternion(pose.rot.x, pose.rot.y, pose.rot.z, pose.rot.w));
            }
        }

        Rect PanelRect() => new Rect(12f, 12f, Settings.PanelWidth, Settings.PanelHeight);

        void OnGUI()
        {
            if (!running) return;
            panelStyle ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, padding = new RectOffset(12, 12, 10, 10), richText = true, wordWrap = true };
            panelStyle.fontSize = Settings.FontSize;
            var panel = PanelRect();
            GUI.Box(panel, PanelText(), panelStyle);
            if (GUI.Button(new Rect(panel.x + 12f, panel.yMax - 40f, 160f, 28f), "Put crates back (E)")) PutBack();
        }

        string PanelText()
        {
            string held;
            if (!IsHolding)
                held = "Nothing held.";
            else
            {
                var crate = Settings.Crates[heldCrate];
                var weight = WeightOf(heldCrate);
                held = CanLift(heldCrate)
                    ? "<color=#7CFC9A>Holding " + crate.Name + ": " + crate.Mass.ToString("0.#") + " kg weighs " + weight.ToString("0") + " N, below the cap, so it lifts.</color>"
                    : "<color=#FFB35C>Holding " + crate.Name + ": " + crate.Mass.ToString("0.#") + " kg weighs " + weight.ToString("0") + " N, above the cap, so it stays down.</color>";
            }

            return "<b>" + Settings.Title + "</b>\n" + Settings.Help + "\n" +
                "Spring " + Settings.Stiffness.ToString("0") + " N/m, damping " + Settings.Damping.ToString("0") + " N·s/m, cap " + Settings.MaxForce.ToString("0") + " N\n" +
                held + "\n" +
                "Tick " + Tick;
        }

        void OnDrawGizmosSelected()
        {
            if (Settings == null) return;
            Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.8f);
            foreach (var crate in Settings.Crates) Gizmos.DrawWireCube(crate.Position, crate.Size);
            if (IsHolding)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawWireSphere(target, 0.1f);
            }
        }

        void End()
        {
            if (running)
            {
                world.Dispose();
                running = false;
            }

            putBack?.Dispose();
            point?.Dispose();
            press?.Dispose();
            putBack = point = press = null;
            grab = -1;
            heldCrate = -1;
            foreach (var item in made)
                if (item != null) Destroy(item);
            made.Clear();
            crateBodies = new int[0];
            crateViews = new Transform[0];
        }

        void OnDestroy() => End();

        static V3 ToPy(Vector3 v) => new V3(v.x, v.y, v.z);
        static Q ToPy(Quaternion q) => new Q(q.x, q.y, q.z, q.w);
    }
}
