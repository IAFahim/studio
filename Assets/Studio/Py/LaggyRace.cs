using System;
using Py;
using Py.Vehicles;

namespace Studio.PyDemo
{
    [Serializable]
    public sealed class RaceCourse
    {
        [UnityEngine.Header("Circuit dimensions in metres")]
        [UnityEngine.Range(25, 70)] public float Radius = 36;
        [UnityEngine.Range(10, 22)] public float RoadWidth = 14;
        [UnityEngine.Range(0.5f, 4)] public float MudWidth = 2;
        [UnityEngine.Range(0.01f, 1)] public float GrassGrip = 0.7f;
        [UnityEngine.Range(0.01f, 1)] public float MudGrip = 0.55f;
        [UnityEngine.Tooltip("Maximum offset of the rival from the centre in metres.")]
        [UnityEngine.Min(0)] public float LaneReach = 2;
        [UnityEngine.Tooltip("Fraction of full steering lock at maximum stick deflection.")]
        [UnityEngine.Range(0.1f, 1)] public float SteeringLock = 0.32f;
        [UnityEngine.Range(8, 20)] public float Speed = 17;
        [UnityEngine.Range(8, 20)] public float RivalSpeed = 14;
        [UnityEngine.Tooltip("How far the rival looks down the road in metres.")]
        [UnityEngine.Range(5, 12)] public float LookAhead = 10;
        [UnityEngine.Range(1, 3)] public float SteeringGain = 1.4f;
        [UnityEngine.Min(1)] public int Seed = 6047;
        [UnityEngine.Range(0, 4)] public int JitterTicks = 2;

        public bool Valid => Radius >= 25 && Radius <= 70 && RoadWidth >= 10 && RoadWidth <= 22 &&
            MudWidth >= 0.5f && MudWidth <= 4 && LaneReach >= 0 && LaneReach <= RoadWidth &&
            SteeringLock >= 0.1f && SteeringLock <= 1 && GrassGrip > 0 && GrassGrip <= 1 && MudGrip > 0 && MudGrip <= 1 &&
            Speed >= 8 && Speed <= 20 && RivalSpeed >= 8 && RivalSpeed <= 20 &&
            LookAhead >= 5 && LookAhead <= 12 && SteeringGain >= 1 && SteeringGain <= 3 &&
            JitterTicks >= 0 && JitterTicks <= 4 && Seed > 0;

        static V3 Point(float radius, float angle) =>
            new V3(-radius * MathF.Cos(angle), 0, radius * MathF.Sin(angle));

        internal Gate[] Gates()
        {
            var gates = new Gate[12];
            for (int i = 0; i < gates.Length; i++)
            {
                float angle = i * (2 * MathF.PI / gates.Length);
                gates[i] = new Gate(new Pose(new Q(0, MathF.Sin(angle / 2), 0, MathF.Cos(angle / 2)),
                    Point(Radius, angle)), RoadWidth + MudWidth, 4);
            }
            return gates;
        }

        internal VehicleInput Drive(Pose pose, float lane, float pedal, float speed)
        {
            float angle = MathF.Atan2(pose.pos.z, -pose.pos.x);
            float safeWidth = RoadWidth / 2 - Math.Clamp((speed - 7) * 0.33f, -1, RoadWidth / 3);
            lane = Math.Clamp(lane, -safeWidth, safeWidth);
            var target = Point(Radius - lane, angle + LookAhead / Radius);
            var local = pose.InverseApply(target);
            float radius = MathF.Sqrt(pose.pos.x * pose.pos.x + pose.pos.z * pose.pos.z);
            float distance = MathF.Abs(radius - Radius);
            float limit = MathF.Sqrt(Radius * 9) - MathF.Max(0, distance - RoadWidth / 4) * 2;
            if (speed > Math.Max(6, limit)) pedal = Math.Min(pedal, -0.32f);
            return new VehicleInput
            {
                Steering = Math.Clamp(SteeringGain * MathF.Atan2(local.x, local.z), -0.55f, 0.65f),
                Throttle = Math.Clamp(pedal, 0, 1),
                Brake = Math.Clamp(-pedal, 0, 1)
            };
        }

        public const int Sectors = 96;

        internal const float RailHalfWidth = 0.24f;
        internal float RailOffset => RoadWidth / 2 + MudWidth + 1;

        static float RailHalfLength(float radius) => 2 * radius * MathF.Tan(MathF.PI / Sectors);

        internal float InnerRailExtent()
        {
            float radius = Radius - RailOffset;
            float face = radius + RailHalfWidth;
            float end = RailHalfLength(radius);
            return MathF.Sqrt(face * face + end * end);
        }

        internal unsafe VehicleSim Build()
        {
            var world = World.Create(Sectors + 18);
            var sim = default(VehicleSim);
            try
            {
                var grass = world.AddMaterial(Material.Default);
                var mud = world.AddMaterial(Material.Default);
                var road = world.AddMaterial(Material.Default);
                float inner = Radius - RoadWidth / 2;
                float outer = Radius + RoadWidth / 2;
                float[] radii = { 0.1f, inner - MudWidth, inner, outer, Radius * 3 };
                ushort[] surfaces = { grass, mud, road, grass };
                var points = new V3[Sectors * radii.Length];
                var indices = new int[Sectors * surfaces.Length * 6];
                var materials = new ushort[indices.Length / 3];
                int next = 0;
                for (int i = 0; i < Sectors; i++)
                {
                    for (int j = 0; j < radii.Length; j++)
                        points[i * radii.Length + j] = Point(radii[j], i * (2 * MathF.PI / Sectors));
                    for (int j = 0; j < surfaces.Length; j++)
                    {
                        int a = i * radii.Length + j;
                        int b = ((i + 1) % Sectors) * radii.Length + j;
                        materials[next / 3] = surfaces[j];
                        materials[next / 3 + 1] = surfaces[j];
                        indices[next++] = a;
                        indices[next++] = a + 1;
                        indices[next++] = b + 1;
                        indices[next++] = a;
                        indices[next++] = b + 1;
                        indices[next++] = b;
                    }
                }
                world.AddStatic(world.Shapes.AddMesh(points, indices, materials), Pose.Identity, new Filter(1, 1));
                int floor = world.Shapes.AddBox(V3.Zero, new V3(Radius * 3, 1, Radius * 3), Q.Identity);
                world.AddStatic(floor, new Pose(Q.Identity, new V3(0, -1, 0)), new Filter(4, 2));
                for (int side = -1; side <= 1; side += 2)
                {
                    float radius = Radius + side * RailOffset;
                    float halfLength = RailHalfLength(radius);
                    int fence = world.Shapes.AddBox(V3.Zero, new V3(RailHalfWidth, 2, halfLength), Q.Identity);
                    for (int i = 0; i < Sectors; i += 2)
                    {
                        float angle = (i + 0.5f) * (2 * MathF.PI / Sectors);
                        var rotation = new Q(0, MathF.Sin(angle / 2), 0, MathF.Cos(angle / 2));
                        world.AddStatic(fence, new Pose(rotation, Point(radius, angle)), new Filter(4, 2));
                    }
                }
                int body = world.Shapes.AddBox(V3.Zero, VehiclePresets.CarSize * 0.5f, Q.Identity);
                sim = VehicleSim.Create(world, 2, LaggyRace.Delta);
                sim.SurfaceGrip.Resize(sim.World.Materials.Length);
                sim.SurfaceGrip.Ptr[grass] = GrassGrip;
                sim.SurfaceGrip.Ptr[mud] = MudGrip;
                sim.SurfaceGrip.Ptr[road] = 1;
                Span<float> gears = stackalloc float[VehiclePresets.CarTableLength];
                VehiclePresets.WriteCarTable(gears, 0);
                int table = sim.AddTable(gears);
                Span<WheelSpec> wheels = stackalloc WheelSpec[VehiclePresets.CarWheelCount];
                VehiclePresets.WriteCarWheels(wheels, 0, true, false);
                for (int i = 0; i < wheels.Length; i++) wheels[i].Filter = new Filter(1, 1);
                for (int car = 0; car < 2; car++)
                {
                    var start = new V3(-Radius + (car == 0 ? -2 : 2), 0.75f, -3);
                    int id = sim.World.AddDynamic(body, new Pose(Q.Identity, start), VehiclePresets.CarMass, new Filter(2, 5));
                    ref var motion = ref sim.World.MotionRef(id);
                    motion.CenterOfMass = new Pose(Q.Identity, VehiclePresets.CarCenterOfMass);
                    motion.LinearDamping = motion.AngularDamping = 0;
                    var spec = VehiclePresets.Car(0, table);
                    spec.SwapThrottleAndBrakeInReverse = false;
                    spec.SpeedLimit = car == 0 ? Speed : RivalSpeed;
                    sim.AddCar(id, spec, wheels);
                }
                sim.World.UpdateBroadphase();
                return sim;
            }
            catch
            {
                if (sim.BodyIds.IsCreated) sim.Dispose();
                else world.Dispose();
                throw;
            }
        }
    }

    public sealed unsafe class LaggyRace : IDisposable
    {
        public const float Delta = 1f / 60;
        public const int Laps = 3;
        readonly RaceCourse course;
        readonly float innerStallRadius;
        readonly float outerStallRadius;
        int stalledTicks;
        readonly Gate[] gates;
        readonly RaceProgress[] progress = new RaceProgress[2];
        readonly V3[] positions = new V3[2];
        readonly int[] order = new int[2];
        VehicleNetServer server;
        VehicleNetClient client;
        NetLink upstream;
        NetLink downstream;
        Buf<byte> packet;
        public bool Predict = true;
        public bool HasStorage => packet.IsCreated || upstream.IsCreated || downstream.IsCreated ||
            client.Sim.BodyIds.IsCreated || server.Sim.BodyIds.IsCreated;
        public bool Disposed { get; private set; }
        public long Tick => server.Tick;
        public long PredictedTick => client.Tick;
        public long ReceivedTick => client.Applied;
        public long Lost => upstream.Lost + downstream.Lost;
        public long Replayed => client.ResimTicks;
        public long Packets => server.EntityPackets;
        public long Bytes => server.EntityBytes;
        public long OriginalBytes => server.FullBytes;
        public int Lap => Math.Clamp(progress[0].Lap, 1, Laps);
        public int Place => order[0] == 0 ? 1 : 2;
        public bool Finished => Race.Finished(progress[0], Laps);
        public long FinishTick => Finished ? progress[0].LastTick : 0;
        ref VehicleSim Authority
        {
            get
            {
                RequireLive();
                return ref server.Sim;
            }
        }

        void RequireLive()
        {
            if (Disposed) throw new ObjectDisposedException(nameof(LaggyRace));
        }

        public Pose Ghost => Authority.CarPose(0);
        public Pose Player
        {
            get
            {
                RequireLive();
                return Predict ? client.Rendered : Confirmed;
            }
        }
        public Pose Confirmed { get; private set; }
        public Pose Rival { get; private set; }
        public float Gap => M.Distance(Player.pos, Ghost.pos);
        public float Correction { get; private set; }
        public float Grip
        {
            get
            {
                RequireLive();
                float grip = 1;
                for (int wheel = 0; wheel < VehiclePresets.CarWheelCount; wheel++)
                    grip = Math.Min(grip, server.Sim.Contacts.Ptr[wheel].Grip);
                return grip;
            }
        }
        public float Steer => Authority.Inputs.Ptr[0].Steering;
        public float Brake => Authority.Inputs.Ptr[0].Brake;
        public float Throttle => Authority.Inputs.Ptr[0].Throttle;
        public Pose Predicted
        {
            get
            {
                RequireLive();
                return client.Rendered;
            }
        }
        public float Speed => Authority.Telemetry.Ptr[0].RelativeForwardSpeed;
        public ulong ServerDigest => Authority.Digest();
        public ulong ClientDigest
        {
            get
            {
                RequireLive();
                return client.Sim.Digest();
            }
        }

        public LaggyRace(RaceCourse course)
        {
            if (course == null || !course.Valid) throw new ArgumentException("Check the track and driving ranges in Race Settings.");
            this.course = course;
            gates = course.Gates();
            try
            {
                var settings = VehicleNetSettings.Production(128 * 1024, Delta, course.Radius * 4, 1200);
                server = VehicleNetServer.Create(course.Build(), settings, new int[] { 0 });
                float reach = M.Length(VehiclePresets.CarSize) / 2 + server.Sim.World.CollisionTolerance;
                innerStallRadius = course.InnerRailExtent() + reach;
                outerStallRadius = course.Radius + course.RailOffset - RaceCourse.RailHalfWidth - reach;
                var clientSim = course.Build();
                client = TakeClient(ref clientSim, settings);
                int size = Math.Max(server.MaxSnapshotPacket, client.MaxInputPacket);
                packet = new Buf<byte>(size);
                packet.Resize(size);
                var link = NetLinkSettings.Lossless(0, size, settings.History);
                link.Seed = (uint)course.Seed;
                upstream = NetLink.Create(link);
                link.Seed ^= 0x9e3779b9u;
                downstream = NetLink.Create(link);
                positions[0] = Ghost.pos;
                Rival = server.Sim.CarPose(1);
                positions[1] = Rival.pos;
                int join = server.WriteSnapshot(0, packet.Ptr, size);
                if (join <= 0 || !client.Receive(packet.Ptr, join)) throw new InvalidOperationException("Could not join the grid.");
                client.Step(default);
                Confirmed = Ghost;
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        internal static VehicleNetClient TakeClient(ref VehicleSim sim, in VehicleNetSettings settings)
        {
            try
            {
                return VehicleNetClient.Create(sim, settings, 0);
            }
            catch
            {
                sim.Dispose();
                throw;
            }
            finally { sim = default; }
        }

        public static int DelayTicks(int ms) => (int)MathF.Round(Math.Clamp(ms, 0, 300) * 0.06f);

        void RecoverAtLastGate()
        {
            var pose = Ghost;
            bool overturned = (pose.rot * V3.Up).y < 0;
            float radius = MathF.Sqrt(pose.pos.x * pose.pos.x + pose.pos.z * pose.pos.z);
            float offset = MathF.Abs(radius - course.Radius);
            bool stuck = Throttle > 0 && MathF.Abs(Speed) < 1 &&
                (offset > course.RoadWidth / 2 || radius <= innerStallRadius || radius >= outerStallRadius);
            stalledTicks = overturned || stuck ? stalledTicks + 1 : 0;
            if (stalledTicks < 60) return;
            var checkpoint = progress[0].Lap == 0 ? gates[0].Pose : Race.Respawn(gates, progress[0]);
            checkpoint.pos.y = 0.75f;
            if (progress[0].Lap == 0) checkpoint.pos.z = -3;
            if (!server.Sim.Despawn(0) || !server.Sim.Spawn(0, checkpoint, V3.Zero, V3.Zero))
                throw new InvalidOperationException("Could not return the kart to the last gate.");
            positions[0] = checkpoint.pos;
            stalledTicks = 0;
        }

        public void Step(float steer, float pedal, int delayMs, int lossPercent)
        {
            RequireLive();
            if (Finished) return;
            int delay = DelayTicks(delayMs);
            upstream.Settings.Latency = downstream.Settings.Latency = delay;
            upstream.Settings.Jitter = downstream.Settings.Jitter = Math.Min(delay, course.JitterTicks);
            upstream.Settings.Loss = downstream.Settings.Loss = Math.Clamp(lossPercent, 0, 30) * 0.01f;
            long time = Tick;
            int length;
            while ((length = upstream.Receive(time, packet.Ptr, packet.Length)) >= 0)
                server.Receive(0, packet.Ptr, length);
            RecoverAtLastGate();
            server.Sim.Inputs.Ptr[1] = course.Drive(server.Sim.CarPose(1), course.LaneReach, 1, server.Sim.Telemetry.Ptr[1].RelativeForwardSpeed);
            if (!server.Step()) throw new InvalidOperationException("Py could not record the race.");
            for (int car = 0; car < positions.Length; car++)
            {
                var current = server.Sim.CarPose(car).pos;
                Race.Advance(gates, ref progress[car], positions[car], current, Tick, Laps);
                positions[car] = current;
            }
            Race.Rank(gates, progress, positions, Laps, order);
            if (server.SendTick(Tick))
            {
                length = server.WriteSnapshot(0, packet.Ptr, packet.Length);
                if (length <= 0) throw new InvalidOperationException("Py could not encode the race snapshot.");
                downstream.Send(time, packet.Ptr, length);
            }
            while ((length = downstream.Receive(time, packet.Ptr, packet.Length)) >= 0)
                client.Receive(packet.Ptr, length);
            var wheel = new VehicleInput
            {
                Steering = Math.Clamp(steer, -1, 1) * course.SteeringLock,
                Throttle = Math.Clamp(pedal, 0, 1),
                Brake = Math.Clamp(-pedal, 0, 1)
            };
            client.Step(wheel);
            if (client.PoseAt(0, client.Applied, 0, out var received)) Confirmed = received;
            if (client.RemotePose(1, out var remote)) Rival = remote;
            Correction = client.LastResimTicks > 0 ? client.LastError : 0;
            length = client.WriteInput(packet.Ptr, packet.Length);
            if (length <= 0) throw new InvalidOperationException("Py could not encode the steering input.");
            upstream.Send(time, packet.Ptr, length);
        }

        public void Dispose()
        {
            if (Disposed) return;
            Disposed = true;
            upstream.Dispose();
            downstream.Dispose();
            packet.Dispose();
            client.Dispose();
            server.Dispose();
            server = default;
            client = default;
            upstream = downstream = default;
            packet = default;
        }
    }
}
