using System;
using Py;

namespace Studio.PyDemo
{
    [Serializable]
    public sealed class PinballRules
    {
        public float Gravity = 5f;
        public int Hertz = 120;
        public float Radius = 0.145f;
        public float Mass = 1f;
        public float Launch = 9.253f;
        public float FullLaunch = 15f;
        public float ChargeSeconds = 0.8f;
        public float Nudge = 2.5f;
        public int TiltAt = 3;
        public float RestSeconds = 5f;
        public float BatMass = 5f;
        public float Swing = 0.5f;
        public float FlipSpeed = 21f;
        public float ReturnSpeed = 9f;
        public float Torque = 3500f;
        public float Kick = 5f;
        public int Points = 100;
        public float Friction = 0.08f;
        public float RailBounce = 0.65f;
        public float BatBounce = 0.35f;
        public float BumperBounce = 0.8f;
        public float BumperRadius = 0.48f;
    }

    public sealed class PinballSimulation : IDisposable
    {
        const float RestSpeed = 0.05f;
        const float BatReach = 1.5f;
        public World World;
        public readonly int[] Bumpers = new int[3];
        public readonly int[] Bats = new int[2];
        public readonly int[] Balls = new int[3];
        public readonly int[] LastHit = new int[3];
        public readonly int[] Rails = new int[10];
        public readonly V3[] Sizes = new V3[10];
        public int Tick { get; private set; }
        public int Score { get; private set; }
        public int Nudges { get; private set; }
        public int Count { get; private set; }
        public bool Ready { get; private set; }
        public bool Tilt => Nudges >= rules.TiltAt;
        public float Charge { get; private set; }
        public int Saves { get; private set; }
        readonly PinballRules rules;
        readonly int[] restingSince = new int[3];
        readonly int sphere;
        readonly ushort rubber;
        readonly ushort steel;

        public PinballSimulation(PinballRules tuning)
        {
            rules = tuning;
            World = World.Create(32);
            try
            {
                World.Gravity = new V3(0, -rules.Gravity, 0);
                World.FixedDelta = 1f / rules.Hertz;
                steel = World.AddMaterial(new Material { Friction = rules.Friction });
                rubber = World.AddMaterial(new Material { Friction = rules.Friction });
                World.SetMaterialPair(steel, 0, rules.Friction, rules.RailBounce);
                World.SetMaterialPair(steel, rubber, rules.Friction, rules.BumperBounce);
                World.SetMaterialPair(steel, steel, rules.Friction, rules.BatBounce);
                Rail(0, -4, 0, 0.2f, 8);
                Rail(1, 4, 0, 0.2f, 8);
                Rail(2, 0, 4, 8, 0.2f);
                Rail(3, 3.25f, -1.1f, 0.16f, 5.7f);
                Rail(4, 3.6f, -3.65f, 0.8f, 0.18f);
                Rail(5, 3.12f, 3.25f, 2.45f, 0.18f, -0.72f);
                Rail(6, -2.85f, -1.78f, 2.55f, 0.18f, -0.52f);
                Rail(7, 2.25f, -1.78f, 2.25f, 0.18f, 0.59f);
                Rail(8, -3.15f, 3.3f, 2.1f, 0.18f, 0.7f);
                Rail(9, -3.4f, 0, 1.6f, 0.16f, -0.9f);
                Bumpers[0] = Bumper(-1.65f, 1.1f);
                Bumpers[1] = Bumper(1.05f, 1.1f);
                Bumpers[2] = Bumper(-0.3f, 2.35f);
                Bats[0] = Bat(-1.75f, 1);
                Bats[1] = Bat(1.15f, -1);
                sphere = World.Shapes.AddSphere(V3.Zero, rules.Radius);
                Serve();
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        void Rail(int index, float x, float y, float length, float width, float angle = 0)
        {
            Sizes[index] = new V3(length, width, 0.4f);
            int shape = World.Shapes.AddBox(V3.Zero, Sizes[index] * 0.5f, Q.Identity);
            Rails[index] = World.AddStatic(shape, new Pose(M.AxisAngle(V3.Forward, angle), new V3(x, y, 0)), Filter.Default);
        }

        int Bumper(float x, float y)
        {
            int shape = World.Shapes.AddSphere(V3.Zero, rules.BumperRadius);
            return World.AddStatic(shape, new Pose(Q.Identity, new V3(x, y, 0)), Filter.Default, rubber);
        }

        int Bat(float x, int side)
        {
            var pivot = new V3(x, -2.44f, 0);
            int shape = World.Shapes.AddBox(new V3(side * 0.58f, 0, 0), new V3(0.58f, 0.11f, 0.17f), Q.Identity);
            int body = World.AddDynamic(shape, new Pose(Q.Identity, pivot), rules.BatMass, Filter.Default, steel);
            var axis = M.AxisAngle(V3.Up, -M.HalfPi);
            var joint = Joint.Hinge(Joint.World, new Pose(axis, pivot), body, new Pose(axis, V3.Zero), -rules.Swing, rules.Swing);
            joint.EnableMotor = 1;
            joint.MaxMotorTorque = rules.Torque;
            World.AddJoint(joint);
            return body;
        }

        int Ball(V3 at)
        {
            int id = World.AddDynamic(sphere, new Pose(Q.Identity, at), rules.Mass, Filter.Default, steel);
            var plane = Joint.Dof(Joint.World, new Pose(Q.Identity, at), id, Pose.Identity, JointLocks.LinearZ);
            int slot = Bats.Length;
            while (slot < World.Joints.Length && World.Joints[slot].Enabled != 0) slot++;
            if (slot == World.Joints.Length) World.AddJoint(plane);
            else World.Joints[slot] = plane;
            World.BodyRef(id).Flags |= BodyFlags.ReportContacts;
            World.SetBullet(id, true);
            restingSince[Count] = Tick;
            Balls[Count++] = id;
            return id;
        }

        void Serve()
        {
            Ball(new V3(3.6f, -3.56f + rules.Radius, 0));
            Ready = true;
            Nudges = 0;
            Charge = 0;
        }

        public void Step(bool charge = false, bool left = false, bool right = false, bool nudge = false, bool multi = false)
        {
            Tick++;
            if (Ready && charge) Charge = MathF.Min(1, Charge + World.FixedDelta / rules.ChargeSeconds);
            if (Ready && (Charge > 0 && !charge || multi))
            {
                World.Wake(Balls[0]);
                World.MotionRef(Balls[0]).Linear = V3.Up * (rules.Launch + (rules.FullLaunch - rules.Launch) * Charge);
                Ready = false;
                Charge = 0;
            }
            if (multi && !Tilt)
            {
                while (Count < Balls.Length)
                {
                    int side = Count == 1 ? -1 : 1;
                    int id = Ball(new V3(-0.3f + side * 2.25f, 2.25f, 0));
                    World.MotionRef(id).Linear = new V3(-side * rules.Kick, -rules.Kick, 0);
                }
            }
            if (nudge && !Tilt && !Ready)
            {
                Nudges++;
                for (int i = 0; i < Count; i++)
                    World.AddPush(new Push { Body = Balls[i], VelocityChange = V3.Up * rules.Nudge });
            }
            Drive(0, left && !Tilt, 1);
            Drive(1, right && !Tilt, -1);
            World.Step();
            Contacts();
            for (int i = Count - 1; i >= 0; i--)
            {
                var at = World.BodyRef(Balls[i]).Pose.pos;
                var speed = World.MotionRef(Balls[i]).Linear;
                bool held = left && !Tilt && IsNear(at, Bats[0]) || right && !Tilt && IsNear(at, Bats[1]);
                if (Ready || held || M.Length(speed) > RestSpeed) restingSince[i] = Tick;
                bool stuck = Tick - restingSince[i] >= rules.RestSeconds * rules.Hertz;
                if (!stuck && at.y > -4.25f && (Ready || at.x < 3.33f || at.y > -3.39f || speed.y > 0)) continue;
                World.Remove(Balls[i]);
                Balls[i] = Balls[--Count];
                restingSince[i] = restingSince[Count];
            }
            if (Count == 0) Serve();
        }

        bool IsNear(V3 ball, int bat) => M.Length(ball - World.BodyRef(bat).Pose.pos) < BatReach;

        void Drive(int index, bool held, int direction)
        {
            ref var hinge = ref World.Joints[index];
            hinge.MotorSpeed = direction * (held ? rules.FlipSpeed : -rules.ReturnSpeed);
            World.Wake(Bats[index]);
        }

        void Contacts()
        {
            for (int i = 0; i < World.Events.Length; i++)
            {
                var hit = World.Events[i];
                if (hit.Kind != ContactKind.Enter) continue;
                for (int j = 0; j < Count; j++)
                {
                    int ball = Balls[j];
                    if (hit.BodyA != ball && hit.BodyB != ball) continue;
                    int other = hit.BodyA == ball ? hit.BodyB : hit.BodyA;
                    if (other == Bats[0] || other == Bats[1]) Saves++;
                    if (Tilt) continue;
                    for (int k = 0; k < Bumpers.Length; k++)
                    {
                        if (other != Bumpers[k]) continue;
                        V3 away = M.Normalize(World.BodyRef(ball).Pose.pos - World.BodyRef(other).Pose.pos);
                        World.AddPush(new Push { Body = ball, VelocityChange = away * rules.Kick });
                        LastHit[k] = Tick;
                        Score += rules.Points;
                    }
                }
            }
        }

        public void Dispose()
        {
            World.Dispose();
            World = default;
        }
    }
}
