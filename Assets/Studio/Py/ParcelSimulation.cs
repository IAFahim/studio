using System;
using System.Collections.Generic;
using Py;

namespace Studio.PyDemo
{
    [Serializable]
    public sealed class ParcelRules
    {
        public float Speed = 1.5f;
        public float MaxSpeed = 8f;
        public float Interval = 2.67f;
        public float Angle = 0.67f;
        public float Torque = 400f;
        public float LiftSpeed = 3f;
        public float CraneForce = 150f;
        public int Batch = 10;
    }

    public sealed class ParcelSimulation : IDisposable
    {
        public World World;
        readonly ParcelRules rules;
        readonly int belt, eye, arm, servo, lift, motor, shape;
        readonly ushort rubber;
        readonly Pose rest = new Pose(Q.Identity, new V3(-2, -0.15f, 0));
        public const int Capacity = 24;
        readonly List<int> boxes = new List<int>(Capacity);
        float next, hold;
        int grab = -1, held = -1, socket = -1;
        public IReadOnlyList<int> Boxes => boxes;
        public bool LastRed { get; private set; }
        public int Seen { get; private set; }
        public int BySlide { get; private set; }
        public int ByLift { get; private set; }
        public int Sent { get; private set; }
        public int Right { get; private set; }
        public int Wrong { get; private set; }
        public bool Swap;
        public float Speed;
        public float Travel { get; private set; }
        public Pose Arm => At(arm);
        public Pose Deck => At(lift);
        public Pose At(int id)
        {
            RequireLive();
            return ReadPose(id);
        }

        public bool Red(int id)
        {
            RequireLive();
            return ReadRed(id);
        }

        Pose ReadPose(int id) => World.BodyRef(id).Pose;
        bool ReadRed(int id) => World.BodyRef(id).User == 1;
        public int Held => held;
        private bool Diverting => World.Joints[servo].Drive.TargetPosition != 0;
        public bool Holding => grab >= 0;

        public ParcelSimulation(ParcelRules settings)
        {
            if (settings.Speed <= 0 || settings.Interval <= 0 || settings.MaxSpeed < settings.Speed)
                throw new ArgumentOutOfRangeException(nameof(settings), "Set positive Speed and Interval and keep Max Speed at or above Speed.");
            rules = settings;
            Speed = rules.Speed;
            World = World.Create(64);
            var grip = Material.Default;
            grip.Friction = 1f;
            rubber = World.AddMaterial(grip);
            var sensor = Material.Default;
            sensor.Response = CollisionResponse.RaiseTriggerEvents;
            eye = World.AddStatic(Box(.03f, .6f, .6f), new Pose(Q.Identity, new V3(-1.4f, .6f, 0)), new Filter(4, 2), World.AddMaterial(sensor));
            belt = World.AddKinematic(Box(4, .15f, .6f), rest, Filter.Default, rubber);
            var post = new V3(0, .4f, -.57f);
            var board = World.Shapes.AddBox(V3.Right, new V3(1, .28f, .05f), Q.Identity);
            var slick = Material.Default;
            slick.Friction = 0;
            arm = World.AddDynamic(board, new Pose(Q.Identity, post), 20, Filter.Default, World.AddMaterial(slick));
            var axis = M.AxisAngle(V3.Forward, -M.HalfPi);
            servo = World.AddJoint(Joint.Servo(Joint.World, new Pose(axis, post), arm, new Pose(axis, V3.Zero), 0, 4000, 400, rules.Torque));
            var basePose = new Pose(Q.Identity, new V3(3, -.19f, 0));
            lift = World.AddDynamic(Box(.97f, .15f, .85f), basePose, 50, Filter.Default, World.AddMaterial(slick));
            var slide = Joint.Prismatic(lift, new Pose(axis, V3.Zero), Joint.World, new Pose(axis, basePose.pos), 0, 2);
            slide.EnableMotor = 1;
            slide.MaxMotorTorque = 5000;
            motor = World.AddJoint(slide);
            World.AddStatic(Box(.1f, 2, .85f), new Pose(Q.Identity, new V3(4.1f, 1, 0)), Filter.Default);
            World.AddStatic(Box(1.8f, .1f, 1.7f), new Pose(M.AxisAngle(V3.Right, .81f), new V3(.7f, -1.6f, 2.1f)), Filter.Default);
            World.AddStatic(Box(8, .1f, 6), new Pose(Q.Identity, new V3(0, -2.1f, 0)), Filter.Default);
            shape = Box(.32f, .32f, .32f);
            Drop();
        }

        int Box(float x, float y, float z) => World.Shapes.AddBox(V3.Zero, new V3(x, y, z), Q.Identity);

        void RequireLive()
        {
            if (Disposed) throw new ObjectDisposedException(nameof(ParcelSimulation));
        }

        public void Drop()
        {
            RequireLive();
            if (boxes.Count >= Capacity) return;
            for (int i = 0; i < boxes.Count; i++)
            {
                var at = ReadPose(boxes[i]).pos;
                if (Math.Abs(at.x + 5.4f) < .65f && at.y > .4f && Math.Abs(at.z) < .65f) return;
            }
            int id = World.AddDynamic(shape, new Pose(Q.Identity, new V3(-5.4f, 1, 0)), 1, new Filter(2, uint.MaxValue), rubber, (ulong)(1 + Sent%2));
            World.BodyRef(id).Flags |= BodyFlags.ReportTriggers;
            boxes.Add(id);
            Sent++;
            next = rules.Interval;
        }

        public void Step()
        {
            RequireLive();
            next -= World.FixedDelta * Speed / rules.Speed;
            if (next <= 0 && Sent < rules.Batch) Drop();
            World.MotionRef(belt).Linear = V3.Right * Speed;
            World.Step();
            Travel = (Travel + Speed * World.FixedDelta) % 8;
            World.BodyRef(belt).Pose = rest;
            hold -= World.FixedDelta;
            if (hold <= 0 && Diverting) Aim(false);
            for (int i = 0; i < World.Events.Length; i++)
            {
                var hit = World.Events[i];
                if (hit.IsTrigger == 0 || hit.Kind != ContactKind.Enter || hit.BodyA != eye) continue;
                Seen++;
                LastRed = ReadRed(hit.BodyB);
                Aim(LastRed != Swap);
                hold = rules.Interval;
            }
            bool loaded = false;
            for (int i = boxes.Count - 1; i >= 0; i--)
            {
                int id = boxes[i];
                var p = ReadPose(id).pos;
                if (id == held) continue;
                bool chute = p.z > 3 && p.y < -1 && p.x > -1 && p.x < 3;
                bool truck = ReadPose(lift).pos.y > 1.5f && p.x > 2.25f && p.x < 4 && p.y > 2.15f && Math.Abs(p.z) < .9f;
                bool lost = p.y < -6;
                if (chute || truck || lost)
                {
                    if (!lost && chute == ReadRed(id))
                    {
                        Right++;
                        if (chute) BySlide++;
                        else ByLift++;
                    }
                    else Wrong++;
                    boxes.RemoveAt(i);
                    World.Remove(id);
                }
                else if (p.x < 4 && p.x > 2.54f && Math.Abs(p.z) < .65f && p.y > -.25f) loaded = true;
            }
            World.Joints[motor].MotorSpeed = loaded ? rules.LiftSpeed : -rules.LiftSpeed;
            World.Wake(lift);
        }

        void Aim(bool divert)
        {
            World.Joints[servo].Drive.TargetPosition = divert ? rules.Angle : 0;
            World.Wake(arm);
        }

        public void Grab(int id)
        {
            RequireLive();
            if (!boxes.Contains(id)) return;
            Release();
            held = id;
            var joint = Joint.Grab(id, V3.Zero, Joint.World, ReadPose(id).pos, 500, 40, rules.CraneForce);
            if (socket < 0) socket = World.AddJoint(joint);
            else
            {
                World.Joints[socket] = joint;
                World.Wake(id);
            }
            grab = socket;
        }

        public void Drag(V3 point)
        {
            if (Holding) World.SetGrabTarget(grab, point);
        }

        public void Release()
        {
            if (Holding) World.RemoveGrab(grab);
            held = grab = -1;
        }

        public bool Disposed { get; private set; }

        public void Dispose()
        {
            if (Disposed) return;
            Disposed = true;
            Release();
            World.Dispose();
        }
    }
}
