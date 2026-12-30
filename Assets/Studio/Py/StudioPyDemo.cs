using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Py;
using UnityEngine;
using PyMaterial = Py.Material;
using PyPose = Py.Pose;
using PyWorld = Py.World;

namespace Studio.PyDemo
{
    /// <summary>
    /// Runs every <see cref="StudioPyBody"/> under this object in one py world. Clicks push bodies, and every tick's
    /// digest and push are recorded, so Rewind replays the run from the start and checks it gives the same bits.
    /// </summary>
    [AddComponentMenu("Studio/Py Demo"), DisallowMultipleComponent]
    public sealed unsafe class StudioPyDemo : MonoBehaviour
    {
        const int MostStepsPerFrame = 4;

        [Tooltip("The most threads one step may use. py picks fewer when few bodies are awake.")]
        [Range(1, 16)] public int Workers = 4;
        [Tooltip("Metres per second a click adds to the body it hits, along the click's ray.")]
        [Min(0f)] public float PushSpeed = 9f;
        [Tooltip("Stops stepping. Rewind, clicks and Step still work.")]
        public bool Paused;
        [Tooltip("Draws the panel with the live numbers and the Rewind button.")]
        public bool ShowPanel = true;

        public bool IsRunning => running;
        public long Tick => running ? world.Tick : 0;
        public ulong Digest { get; private set; }
        public int BodyCount => running ? world.BodyCount : 0;
        public int AwakeCount => running ? world.AwakeCount : 0;
        public double StepMilliseconds { get; private set; }
        /// <summary>Ticks stepped since the last rewind that had a recorded digest to compare with.</summary>
        public int ReplayedTicks { get; private set; }
        /// <summary>Replayed ticks whose digest differed from the recording. py is deterministic, so this stays 0.</summary>
        public int MismatchedTicks { get; private set; }
        public int RecordedTicks => digests.Count;
        public int RecordedPushes => pushes.Count;

        struct TimedPush
        {
            public long Tick;
            public Push Push;
        }

        readonly List<ulong> digests = new List<ulong>();
        readonly List<TimedPush> pushes = new List<TimedPush>();
        readonly List<Push> clicked = new List<Push>();
        readonly Stopwatch stopwatch = new Stopwatch();
        PyWorld world;
        bool running;
        IntPtr start;
        StudioPyBody[] bodies = Array.Empty<StudioPyBody>();
        int nextPush;
        float clock;
        GUIStyle panelStyle;

        void Start() => Begin();

        /// <summary>Builds the py world from the bodies under this object. Start calls it; calling it again does nothing.</summary>
        public void Begin()
        {
            if (running || this == null) return;
            bodies = GetComponentsInChildren<StudioPyBody>();
            world = PyWorld.Create(bodies.Length + 16);
            foreach (var body in bodies)
            {
                var t = body.transform;
                var shape = AddShape(ref world, body.Shape, t.lossyScale);
                var material = PyMaterial.Default;
                material.Friction = body.Friction;
                material.Restitution = body.Restitution;
                var materialId = world.AddMaterial(material);
                var pose = new PyPose(ToPy(t.rotation), ToPy(t.position));
                body.Id = body.IsStatic
                    ? world.AddStatic(shape, pose, Filter.Default, materialId)
                    : world.AddDynamic(shape, pose, body.Mass, Filter.Default, materialId);
            }

            world.UpdateBroadphase();
            start = Marshal.AllocHGlobal(world.SnapshotSize);
            world.Capture((byte*)start);
            running = true;
            Rewind();
        }

        static int AddShape(ref PyWorld world, StudioPyShape shape, Vector3 scale)
        {
            switch (shape)
            {
                case StudioPyShape.Sphere:
                    return world.Shapes.AddSphere(V3.Zero, 0.5f * Mathf.Max(scale.x, Mathf.Max(scale.y, scale.z)));
                case StudioPyShape.Capsule:
                {
                    var radius = 0.5f * Mathf.Max(scale.x, scale.z);
                    var half = Mathf.Max(0f, scale.y - radius);
                    return world.Shapes.AddCapsule(new V3(0f, -half, 0f), new V3(0f, half, 0f), radius);
                }
                default:
                    return world.Shapes.AddBox(V3.Zero, ToPy(scale * 0.5f), Q.Identity);
            }
        }

        /// <summary>Puts every body back where it started. The ticks after it replay the recorded pushes and compare digests.</summary>
        public void Rewind()
        {
            if (!running) return;
            world.Restore((byte*)start);
            nextPush = 0;
            clock = 0f;
            clicked.Clear();
            ReplayedTicks = 0;
            MismatchedTicks = 0;
            Digest = world.Digest();
            WriteTransforms();
        }

        /// <summary>Forgets the recording, so the next ticks record a new run from the current tick.</summary>
        public void Forget()
        {
            if (!running) return;
            Branch(world.Tick);
        }

        /// <summary>Steps py by whole ticks and moves the GameObjects.</summary>
        public void Step(int ticks = 1)
        {
            if (!running) return;
            for (var i = 0; i < ticks; i++) StepOnce();
            WriteTransforms();
        }

        /// <summary>Pushes the first moving body the ray hits on the next tick. Returns whether it hit one.</summary>
        public bool PushAlong(Ray ray, float distance = 200f)
        {
            if (!running) return false;
            var direction = ray.direction.normalized;
            var input = new RayInput(ToPy(ray.origin), ToPy(ray.origin + direction * distance), Filter.Default);
            if (!world.CastRay(input, out RayHit hit) || (uint)hit.Body >= (uint)world.BodyCount || !world.Bodies.Ptr[hit.Body].IsDynamic)
                return false;
            PushBody(hit.Body, direction * PushSpeed);
            return true;
        }

        /// <summary>Adds a velocity change to a py body on the next tick. It is recorded with that tick.</summary>
        public void PushBody(int body, Vector3 velocityChange)
        {
            if (!running) return;
            clicked.Add(new Push { Body = body, VelocityChange = ToPy(velocityChange) });
        }

        void Update()
        {
            if (!running || Paused) return;
            var dt = world.FixedDelta;
            clock += Time.deltaTime;
            var steps = 0;
            while (clock >= dt && steps < MostStepsPerFrame)
            {
                StepOnce();
                clock -= dt;
                steps++;
            }

            if (steps == MostStepsPerFrame) clock = 0f;
            if (steps > 0) WriteTransforms();
        }

        void StepOnce()
        {
            var tick = world.Tick;
            if (clicked.Count > 0)
            {
                if (tick < digests.Count) Branch(tick);
                foreach (var push in clicked) pushes.Add(new TimedPush { Tick = tick, Push = push });
                clicked.Clear();
            }

            while (nextPush < pushes.Count && pushes[nextPush].Tick < tick) nextPush++;
            while (nextPush < pushes.Count && pushes[nextPush].Tick == tick)
            {
                world.AddPush(pushes[nextPush].Push);
                nextPush++;
            }

            stopwatch.Restart();
            world.Step(world.WorkersFor(Workers));
            stopwatch.Stop();
            StepMilliseconds = stopwatch.Elapsed.TotalMilliseconds;

            Digest = world.Digest();
            if (tick < digests.Count)
            {
                ReplayedTicks++;
                if (digests[(int)tick] != Digest) MismatchedTicks++;
            }
            else
                digests.Add(Digest);
        }

        void Branch(long tick)
        {
            if (tick < digests.Count) digests.RemoveRange((int)tick, digests.Count - (int)tick);
            var keep = 0;
            while (keep < pushes.Count && pushes[keep].Tick < tick) keep++;
            pushes.RemoveRange(keep, pushes.Count - keep);
            nextPush = Mathf.Min(nextPush, pushes.Count);
        }

        void WriteTransforms()
        {
            var all = world.Bodies.Ptr;
            foreach (var body in bodies)
            {
                if (body == null || body.IsStatic || body.Id < 0) continue;
                var pose = all[body.Id].Pose;
                body.transform.SetPositionAndRotation(
                    new Vector3(pose.pos.x, pose.pos.y, pose.pos.z),
                    new Quaternion(pose.rot.x, pose.rot.y, pose.rot.z, pose.rot.w));
            }
        }

        void OnGUI()
        {
            if (!running || !ShowPanel) return;
            panelStyle ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, padding = new RectOffset(12, 12, 10, 10), fontSize = 14, richText = true };
            var panel = new Rect(12f, 12f, 380f, 228f);
            var e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0 && !panel.Contains(e.mousePosition) && Camera.main != null)
            {
                PushAlong(Camera.main.ScreenPointToRay(new Vector3(e.mousePosition.x, Screen.height - e.mousePosition.y, 0f)));
                e.Use();
            }
            else if (e.type == EventType.KeyDown && e.keyCode == KeyCode.R)
            {
                Rewind();
                e.Use();
            }

            GUI.Box(panel, PanelText(), panelStyle);
            var buttons = new Rect(panel.x + 12f, panel.yMax - 40f, 0f, 28f);
            buttons.width = 170f;
            if (GUI.Button(buttons, "Rewind and replay (R)")) Rewind();
            buttons.x += buttons.width + 8f;
            buttons.width = 80f;
            if (GUI.Button(buttons, Paused ? "Play" : "Pause")) Paused = !Paused;
            buttons.x += buttons.width + 8f;
            buttons.width = 70f;
            if (GUI.Button(buttons, "Forget")) Forget();
        }

        string PanelText()
        {
            string replay;
            if (ReplayedTicks == 0)
                replay = "Recording a new run.";
            else if (MismatchedTicks == 0)
                replay = "<color=#7CFC9A>Replay: " + ReplayedTicks + " of " + ReplayedTicks + " ticks gave the same bits.</color>";
            else
                replay = "<color=#FF7A7A>Replay: " + MismatchedTicks + " of " + ReplayedTicks + " ticks differ.</color>";
            return "<b>py: deterministic rigid bodies</b>\n" +
                "Bodies " + BodyCount + ", awake " + AwakeCount + "\n" +
                "Tick " + Tick + ", step " + StepMilliseconds.ToString("0.00") + " ms on up to " + Workers + " workers\n" +
                "Digest 0x" + Digest.ToString("X16") + "\n" +
                "Recorded " + RecordedTicks + " ticks and " + RecordedPushes + " pushes\n" +
                replay + "\n" +
                "Click a body to push it.";
        }

        void OnDestroy()
        {
            if (running)
            {
                world.Dispose();
                running = false;
            }

            if (start != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(start);
                start = IntPtr.Zero;
            }

            foreach (var body in bodies)
                if (body != null) body.Id = -1;
        }

        static V3 ToPy(Vector3 v) => new V3(v.x, v.y, v.z);
        static Q ToPy(Quaternion q) => new Q(q.x, q.y, q.z, q.w);
    }
}
