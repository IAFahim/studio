using System;
using Py;

namespace Studio.PyDemo
{
    [Serializable]
    public sealed class StuntRules
    {
        public float Height = 1.8f;
        public float Mass = 70f;
        public float Speed = 14f;
        public float Elevation = 42f;
        public float NetWidth = 9f;
        public float NetMass = 80f;
        public float NetX = 11f;
        public float NetHeight = 2f;
        public float ArmLength = 3.1f;
        public float TurnsPerSecond = 0.32f;
        public float LinkLength = 0.48f;
        public float WreckingMass = 14f;
        public float StrikeSpeed = 11f;
        public float Spring = 2400f;
        public float Damping = 330f;
        public float MaxForce = 3200f;
        public int CatchPoints = 100;
        public int ArmPoints = 250;
    }

    public sealed class StuntSimulation : IDisposable
    {
        public const int Grid = 40;
        public const int Links = 4;
        public const int Parts = Ragdoll.HumanoidBones;
        public World World;
        public Cloth Net;
        public readonly RagdollBone[] Bones = new RagdollBone[Parts];
        public readonly int[] Chain = new int[Links + 1];
        public readonly int Arm;
        public readonly int[] Standing = new int[Parts];
        public readonly int[] Flyers = new int[5 * Parts];
        public readonly V3 Hub = new V3(0, 3.6f, 0);
        public readonly V3 Muzzle = new V3(-10, 3, 0);
        public readonly Pose Target;
        public int Count { get; private set; }
        public int Ball { get; private set; } = -1;
        public int Catches { get; private set; }
        public int Hits { get; private set; }
        public int Score => Catches * rules.CatchPoints + Hits * rules.ArmPoints;
        public float Rate;
        public ulong Digest => World.Digest() ^ Net.Digest();
        public bool Disposed { get; private set; }

        readonly StuntRules rules;
        readonly int[] shapes = new int[Parts];
        readonly int[] joints = new int[Parts];
        readonly Pose[] poses = new Pose[Parts];
        readonly BoneGains[] gains = new BoneGains[Parts];
        readonly Q[] local = new Q[Parts];
        readonly bool[] caught = new bool[5];
        readonly bool[] struck = new bool[5];
        long impact = -100;
        float angle;

        public StuntSimulation(StuntRules settings)
        {
            rules = settings;
            Rate = rules.TurnsPerSecond;
            World = World.Create(128);
            try
            {
                World.AddStatic(World.Shapes.AddBox(new V3(0, -0.5f, 0), new V3(30, 0.5f, 12), Q.Identity), Pose.Identity, Filter.Default);
                Ragdoll.Humanoid(rules.Height, rules.Mass, Bones);
                Ragdoll.AddShapes(ref World.Shapes, Bones, shapes);
                Ragdoll.BindPose(Bones, new Pose(Q.Identity, new V3(-6, 0, -3)), poses);
                Target = poses[Ragdoll.Pelvis];
                Ragdoll.Create(ref World, Bones, shapes, poses, new Filter(~0u, ~0u, -1), Standing, joints);
                for (int i = 0; i < Parts; i++)
                {
                    float mass = Bones[i].Mass;
                    gains[i] = new BoneGains { Stiffness = 140 * mass, Damping = 15 * mass, MaxTorque = 60 * mass };
                    local[i] = Bones[i].Local.rot;
                }
                var box = World.Shapes.AddBox(V3.Zero, new V3(rules.ArmLength, 0.26f, 0.28f), Q.Identity);
                Arm = World.AddKinematic(box, new Pose(Q.Identity, Hub), new Filter(~0u, ~0u, -7));
                World.BodyRef(Arm).Flags |= BodyFlags.ReportContacts;
                AddChain();
                World.BodyRef(Chain[Links]).Flags |= BodyFlags.ReportContacts;
                Net = Cloth.Create(Grid * Grid, Grid * Grid * 6);
                Net.Flags = ClothFlags.Couple | ClothFlags.Swept;
                float width = rules.NetWidth;
                var corner = new V3(rules.NetX - width / 2, rules.NetHeight, -width / 2);
                var sheet = Net.Sheet(corner, V3.Right, V3.Forward, width, width, Grid, Grid, rules.NetMass, 0, 1e-4f, 0.1f);
                for (int i = 0; i < Grid; i++)
                {
                    Pin(sheet.At(i, 0));
                    Pin(sheet.At(i, Grid - 1));
                    if (i == 0 || i == Grid - 1) continue;
                    Pin(sheet.At(0, i));
                    Pin(sheet.At(Grid - 1, i));
                }
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        void Pin(int index) => Net.Pin(index, Net.Position(index));

        void AddChain()
        {
            float half = rules.LinkLength / 2;
            int link = World.Shapes.AddCapsule(V3.Up * -half, V3.Up * half, 0.08f);
            int weight = World.Shapes.AddSphere(V3.Zero, 0.54f);
            int previous = Arm;
            var hook = new V3(rules.ArmLength, 0, 0);
            var anchor = Hub + hook;
            for (int i = 0; i <= Links; i++)
            {
                bool end = i == Links;
                var offset = V3.Up * (end ? 0.54f : half);
                Chain[i] = World.AddDynamic(end ? weight : link, new Pose(Q.Identity, anchor - offset),
                    end ? rules.WreckingMass : 1, new Filter(~0u, ~0u, -7));
                World.AddJoint(Joint.Ball(previous, hook, Chain[i], offset));
                previous = Chain[i];
                hook = -offset;
                anchor -= offset * 2;
            }
        }

        public void Fire(int count, float degrees, float speed)
        {
            if (Count != 0 || count < 1 || count > 5) throw new InvalidOperationException("Start a new round and fire one to five dummies.");
            var rotation = M.AxisAngle(V3.Forward, (degrees - 90) * M.Pi / 180);
            for (int i = 0; i < count; i++)
            {
                var origin = Muzzle + V3.Forward * ((i - (count - 1) * 0.5f) * rules.Height);
                var bodies = Flyers.AsSpan(i * Parts, Parts);
                Ragdoll.BindPose(Bones, new Pose(rotation, origin), poses);
                Ragdoll.Create(ref World, Bones, shapes, poses, new Filter(~0u, ~0u, -2 - i), bodies, new int[Parts]);
                foreach (int body in bodies) World.MotionRef(body).Linear = rotation * V3.Up * speed;
            }
            Count = count;
        }

        public void Strike()
        {
            var start = Target.pos + new V3(-2, rules.Height * 0.22f, 0);
            if (Ball < 0)
            {
                Ball = World.AddDynamic(World.Shapes.AddSphere(V3.Zero, 0.29f), new Pose(Q.Identity, start), 5, Filter.Default);
                World.BodyRef(Ball).Flags |= BodyFlags.ReportContacts;
            }
            else
            {
                World.Wake(Ball);
                World.BodyRef(Ball).Pose = new Pose(Q.Identity, start);
                World.MotionRef(Ball).Angular = V3.Zero;
            }
            World.MotionRef(Ball).Linear = V3.Right * rules.StrikeSpeed;
        }

        public void Step()
        {
            float dt = World.FixedDelta;
            angle += 2 * M.Pi * Rate * dt;
            World.Follow(Arm, new Pose(M.AxisAngle(V3.Forward, angle), Hub), dt);
            float strength = M.Clamp((World.Tick - impact - 4) / 12f, 0, 1);
            Ragdoll.Drive(ref World, joints, local, gains, strength);
            Ragdoll.PullRoot(ref World, Standing[0], Target, dt, rules.Spring, rules.Damping, rules.MaxForce * strength);
            Cloth.Step(ref Net, World, dt, 16);
            Net.ApplyPushes(ref World);
            World.Step();
            for (int i = 0; i < World.Events.Length; i++)
            {
                var contact = World.Events[i];
                if (contact.Impulse <= 0) continue;
                CheckHit(contact.BodyA, contact.BodyB);
                CheckHit(contact.BodyB, contact.BodyA);
            }
            for (int i = 0; i < Net.Pushes.Length; i++)
            {
                var push = Net.Pushes[i];
                if (push.Impulse.y <= 0) continue;
                int index = Array.IndexOf(Flyers, push.Body, 0, Count * Parts);
                if (index < 0 || caught[index / Parts]) continue;
                caught[index / Parts] = true;
                Catches++;
            }
        }

        void CheckHit(int obstacle, int body)
        {
            if (obstacle == Ball && Array.IndexOf(Standing, body) >= 0) impact = World.Tick;
            if (obstacle != Arm && obstacle != Chain[Links]) return;
            int index = Array.IndexOf(Flyers, body, 0, Count * Parts);
            if (index < 0 || struck[index / Parts]) return;
            struck[index / Parts] = true;
            Hits++;
        }

        public void Dispose()
        {
            if (Disposed) return;
            Disposed = true;
            Net.Dispose();
            World.Dispose();
        }
    }
}
