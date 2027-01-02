using System;
using Py;

namespace Studio.PyDemo
{
    [Serializable]
    public sealed class RapidsPhysics
    {
        public float Current = 1.5f;
        public float Wind = 12f;
        public float Drag = 20f;
        public float LogMass = 340f;
        public float BreakImpulse = 1200f;
        public float Steering = 950f;
        public float RockDistance = 7f;
        public float BeachDistance = 19f;
        public float WheelSpeed = 10f;
        public float MotorTorque = 80f;
        public float ReelSpeed = 1f;
    }

    public sealed unsafe class RapidsSimulation : IDisposable
    {
        public const int Grid = 12;
        public readonly int[] Logs = new int[5];
        public readonly int[] Crates = new int[3];
        public readonly int[] Wheels = new int[4];
        public readonly int Anvil;
        public readonly int Cart;
        public int Deck => Logs[2];
        public World World;
        public Cloth Sail;
        public ClothRange Sheet;
        public int Tow { get; private set; } = -1;
        public bool Raised { get; private set; }
        public int Broken { get; private set; }
        public bool Landed { get; private set; }
        public ulong Digest
        {
            get
            {
                RequireLive();
                return World.Digest() ^ Sail.Digest();
            }
        }
        readonly RapidsPhysics settings;
        readonly int[] glue = new int[4];
        readonly int[] motors = new int[4];
        VolumeSet valley;
        int rope = -1;
        float ropeLength;
        float shortestRope;
        bool disposed;

        public RapidsSimulation(RapidsPhysics physics)
        {
            settings = physics;
            World = World.Create(32);
            try
            {
                valley = VolumeSet.Create();
                var river = new Aabb(new V3(-5, -10, -10), new V3(5, 10, settings.BeachDistance));
                valley.Water.Add(new WaterVolume
                {
                    Region = river, Up = V3.Up, Surface = 0, Density = 1000,
                    LinearDrag = 1, AngularDrag = 2, Current = V3.Forward * settings.Current, Filter = Filter.Default
                });
                valley.Wind.Add(new WindVolume { Region = river, Velocity = V3.Forward * settings.Wind, Filter = Filter.Default });
                Bank(new V3(0, -3.5f, settings.BeachDistance / 2), new V3(5, 0.5f, settings.BeachDistance / 2 + 10));
                foreach (int side in new[] { -1, 1 })
                    Bank(new V3(side * 5.5f, 0, settings.BeachDistance / 2), new V3(0.5f, 3, settings.BeachDistance / 2 + 10));
                Bank(new V3(0, -0.5f, settings.BeachDistance + 10), new V3(5, 0.5f, 10));
                Bank(new V3(0, 0.5f, settings.BeachDistance + 20), new V3(5, 1, 0.2f));
                int rock = World.Shapes.AddSphere(V3.Zero, 0.86f);
                World.AddStatic(rock, At(new V3(0.93f, 0, settings.RockDistance)), Filter.Default);
                int log = World.Shapes.AddCylinder(V3.Zero, M.AxisAngle(V3.Right, M.HalfPi), 0.25f, 2);
                for (int i = 0; i < Logs.Length; i++)
                {
                    Logs[i] = World.AddDynamic(log, At(new V3((i - 2) * 0.5f, 0, 0)), settings.LogMass, new Filter(~0u, ~0u, -1));
                    if (i > 0) glue[i - 1] = World.AddJoint(Glue(i));
                }
                int crate = World.Shapes.AddBox(V3.Zero, new V3(0.42f), Q.Identity);
                for (int i = 0; i < Crates.Length; i++)
                    Crates[i] = World.AddDynamic(crate, At(new V3(i % 2 == 0 ? -2 : 2, 0, 1 + i * 2)), 210, Filter.Default);
                Anvil = World.AddDynamic(crate, At(new V3(2.5f, 1, 0)), 2400, Filter.Default);
                Cart = BuildCart(new V3(-1, 0.52f, settings.BeachDistance + 2));
                World.UpdateBroadphase();
                SetSail(false);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        void RequireLive()
        {
            if (disposed) throw new ObjectDisposedException(nameof(RapidsSimulation));
        }

        static Pose At(V3 position) => new Pose(Q.Identity, position);

        void Bank(V3 position, V3 halfSize)
        {
            int box = World.Shapes.AddBox(V3.Zero, halfSize, Q.Identity);
            World.AddStatic(box, At(position), Filter.Default);
        }

        Joint Glue(int i)
        {
            var joint = Joint.Fixed(Logs[i - 1], At(V3.Right * 0.25f), Logs[i], At(V3.Right * -0.25f));
            joint.BreakImpulse = settings.BreakImpulse;
            return joint;
        }

        public void Mend()
        {
            RequireLive();
            if (Broken == 0) return;
            for (int i = 0; i < Logs.Length; i++)
            {
                int log = Logs[i];
                World.Wake(log);
                World.BodyRef(log).Pose = At(Position(Deck) + V3.Right * ((i - Logs.Length / 2) * 0.5f));
                World.MotionRef(log).Linear = World.Motions[Deck].Linear;
                World.MotionRef(log).Angular = V3.Zero;
            }
            for (int i = 1; i < Logs.Length; i++) World.Joints[glue[i - 1]] = Glue(i);
            Broken = 0;
            if (Raised) SetSail(true);
        }

        int BuildCart(V3 start)
        {
            var group = new Filter(~0u, ~0u, -2);
            int plank = World.Shapes.AddBox(V3.Zero, new V3(0.8f, 0.1f, 1.5f), Q.Identity);
            int wheel = World.Shapes.AddCylinder(V3.Zero, M.AxisAngle(V3.Forward, M.HalfPi), 0.4f, 0.1f);
            int cart = World.AddDynamic(plank, At(start), 60, group);
            for (int i = 0; i < Wheels.Length; i++)
            {
                var axle = new V3(i % 2 == 0 ? -1.05f : 1.05f, -0.1f, i < 2 ? -1.1f : 1.1f);
                Wheels[i] = World.AddDynamic(wheel, At(start + axle), 10, group);
                var hinge = Joint.Hinge(cart, At(axle), Wheels[i], Pose.Identity);
                hinge.EnableMotor = 1;
                hinge.MaxMotorTorque = settings.MotorTorque;
                motors[i] = World.AddJoint(hinge);
            }
            return cart;
        }

        public void SetSail(bool raised)
        {
            RequireLive();
            var next = Cloth.Create(256, 1024);
            Sail.Dispose();
            Sail = next;
            Raised = raised;
            if (!raised)
            {
                Sheet = default;
                return;
            }
            Sail.Drag = settings.Drag;
            var deck = World.Bodies[Deck].Pose;
            Sheet = Sail.Sheet(deck.Apply(new V3(-1, 1, 0)), deck.Rotate(V3.Right), deck.Rotate(V3.Up),
                2, 2, Grid, Grid, 5, 0, 1e-4f);
            for (int y = 0; y < Grid; y += Grid - 1)
                for (int x = 0; x < Grid; x += Grid - 1)
                {
                    int corner = Sheet.At(x, y);
                    Sail.Attach(corner, Deck, deck.InverseApply(Sail.Position(corner)));
                }
        }

        public void Pick(V3 origin, V3 direction)
        {
            RequireLive();
            if (World.CastRay(new RayInput(origin, origin + direction * 100, Filter.Default), out RayHit hit))
                Tie(hit.Body);
        }

        public void Tie(int crate)
        {
            RequireLive();
            if (Array.IndexOf(Crates, crate) < 0) return;
            float distance = M.Distance(Position(Deck), Position(crate));
            shortestRope = M.Max(2.5f, distance * 0.8f);
            ropeLength = M.Max(shortestRope, distance);
            var tow = Joint.Rope(Deck, V3.Zero, crate, V3.Zero, ropeLength);
            if (rope < 0) rope = World.AddJoint(tow);
            else World.Joints[rope] = tow;
            Tow = crate;
        }

        void ReelIn()
        {
            if (rope < 0 || ropeLength <= shortestRope) return;
            ropeLength = M.Max(shortestRope, ropeLength - settings.ReelSpeed * World.FixedDelta);
            World.Wake(Deck);
            World.Wake(Tow);
            World.Joints[rope].MaxDistance = ropeLength;
        }

        public V3 Position(int body)
        {
            RequireLive();
            return World.Bodies[body].Pose.pos;
        }

        public void Step(float steer = 0, bool drive = false)
        {
            RequireLive();
            if (steer != 0 && !Landed)
            {
                var stern = World.Bodies[Deck].Pose;
                var force = stern.Rotate(V3.Right) * (-steer * settings.Steering);
                World.AddPush(new Push { Body = Deck, Force = force, Torque = M.Cross(stern.Rotate(V3.Forward) * -2, force) });
            }
            if (drive && Landed) World.Wake(Cart);
            foreach (int motor in motors)
                World.Joints[motor].MotorSpeed = drive && Landed ? settings.WheelSpeed : 0;
            ReelIn();
            valley.Apply(ref World);
            if (Raised)
            {
                Cloth.Step(ref Sail, World, valley, World.FixedDelta, 8, V3.Zero, 1);
                Sail.ApplyPushes(ref World);
            }
            World.Step();
            Broken = 0;
            foreach (int joint in glue) Broken += World.Joints[joint].Broken;
            if (Position(Deck).z >= settings.BeachDistance - 3) Landed = true;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            Sail.Dispose();
            valley.Dispose();
            World.Dispose();
        }
    }
}
