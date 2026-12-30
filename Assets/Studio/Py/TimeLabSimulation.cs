using System;
using System.Runtime.CompilerServices;
using Py;

namespace Studio.PyDemo
{
    [Serializable]
    public sealed class TimeLabRules
    {
        public int FreezeTicks = 120;
        public int GhostTicks = 60;
        public int HistoryTicks = 480;
        public float RockMass = 100;
        public float HitImpulse = 320;
        public float RollSpeed = 6;
        public float MaxSpeed = 24;
        public float BreakSpeed = 14;
        public int RequiredHits = 5;
        public float Radius = 1.32f;
        public float GateX = 4;
        public float RoomRadius = 10;
    }

    public sealed unsafe class TimeLabSimulation : IDisposable
    {
        public World World;
        public readonly int Rock;
        public readonly int Player;
        public readonly int Gate;
        public readonly int Last;
        public readonly int Ramp;
        internal readonly int[] Rim = new int[32];
        public const uint Walls = 2;
        public const int Crates = 6;
        internal const int RoomEchoCount = 14;
        public bool Disposed { get; private set; }
        public bool Broken => state.Broken;
        public int Hits(int body) => charges[body].Count;
        public long Remaining(int body) => Math.Max(0, charges[body].Until - World.Tick);
        public bool Ghosting => state.GhostUntil > World.Tick;
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Pose PoseOf(int id)
        {
            RequireLive();
            return World.Bodies[id].Pose;
        }
        public int Following => state.Target;
        public long Oldest { get; private set; }

        struct Charge
        {
            public long Until;
            public int Count;
            public bool Refreeze;
        }

        struct Clock
        {
            public long GhostUntil;
            public bool Broken;
            public int RockHits;
            public int Target;
            public long Cursor;
        }

        readonly TimeLabRules rules;
        readonly Buf<byte>[] saves;
        readonly Clock[] clocks;
        readonly Charge[] savedCharges;
        readonly Charge[] charges;
        PoseHistory history;
        Clock state;

        public TimeLabSimulation(TimeLabRules settings)
        {
            rules = settings;
            int capacity = Math.Max(2, rules.HistoryTicks);
            saves = new Buf<byte>[capacity];
            clocks = new Clock[capacity];
            World = World.Create(48);
            try
            {
                Box(new V3(0, -0.4f, 0), new V3(12, 0.4f, 12), Q.Identity, Filter.Default);
                var wall = new Filter(Walls, ~0u);
                for (int i = 0; i < Rim.Length; i++)
                {
                    float a = i * 2 * MathF.PI / Rim.Length;
                    Rim[i] = Box(new V3(MathF.Sin(a), 0, MathF.Cos(a)) * rules.RoomRadius,
                        new V3(rules.RoomRadius * 0.1f, 2, 0.2f), new Q(0, MathF.Sin(a / 2), 0, MathF.Cos(a / 2)), Filter.Default);
                }
                Ramp = Box(new V3(-5.9f, 0.55f, 0), new V3(2.6f, 0.18f, 1.65f),
                    new Q(0, 0, -MathF.Sin(0.14f), MathF.Cos(0.14f)), Filter.Default);
                int panel = World.Shapes.AddBox(V3.Zero, new V3(0.24f, 1.65f, 1.3f), Q.Identity);
                for (int i = -1; i <= 1; i += 2)
                    Box(new V3(rules.GateX, 1.65f, i * 4.5f), new V3(0.24f, 1.65f, 3.2f), Q.Identity, wall);
                Rock = Ball(rules.Radius, new V3(-6.6f, 2.4f + rules.Radius, 0), rules.RockMass);
                Player = Ball(0.55f, new V3(-2, 0.56f, -3.6f), 1);
                Gate = World.AddDynamic(panel, At(rules.GateX, 1.65f, 0), 2, wall);
                int crate = World.Shapes.AddBox(V3.Zero, new V3(0.55f), Q.Identity);
                for (int i = 0; i < Crates; i++)
                    World.AddDynamic(crate, At(-2 + i % 3 * 1.13f, 0.56f + i / 3 * 1.12f, 3.4f), 3, Filter.Default);
                Last = World.BodyCount - 1;
                charges = new Charge[World.BodyCount];
                savedCharges = new Charge[charges.Length * capacity];
                history = PoseHistory.Create(capacity, Last - Rock + 1);
                for (int i = Rock; i <= Last; i++)
                {
                    history.Track(i);
                    World.MotionRef(i).MaxLinearSpeed = rules.MaxSpeed;
                }
                state.Target = -1;
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void RequireLive()
        {
            if (Disposed) throw CreateDisposedException();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static ObjectDisposedException CreateDisposedException() => new ObjectDisposedException(nameof(TimeLabSimulation));

        static Pose At(float x, float y, float z) => new Pose(Q.Identity, new V3(x, y, z));

        int Box(V3 center, V3 half, Q rotation, Filter filter) =>
            World.AddStatic(World.Shapes.AddBox(V3.Zero, half, Q.Identity), new Pose(rotation, center), filter);

        int Ball(float radius, V3 center, float mass) =>
            World.AddDynamic(World.Shapes.AddSphere(V3.Zero, radius), new Pose(Q.Identity, center), mass, Filter.Default);

        public void Freeze(int id)
        {
            RequireLive();
            if (!Selectable(id) || Remaining(id) > 0) return;
            if (charges[id].Count > 0)
            {
                // The previous window has expired, but its stored impulse has not been stepped yet.
                charges[id].Refreeze = true;
                return;
            }
            BeginFreeze(id, World.Tick);
        }

        void BeginFreeze(int id, long start)
        {
            charges[id].Until = start + rules.FreezeTicks;
            World.AddSpan(new ModeSpan { Body = id, StartTick = start, EndTick = charges[id].Until, SetMode = Modes.Frozen });
        }

        public bool Selectable(int id) => id >= Rock && id <= Last && (id != Gate || Broken);

        public void Hit(int id)
        {
            RequireLive();
            if (Selectable(id) && Remaining(id) > 0) charges[id].Count++;
        }

        public void Ghost()
        {
            RequireLive();
            if (Ghosting) return;
            state.GhostUntil = World.Tick + rules.GhostTicks;
            var filter = World.Bodies[Player].Filter;
            filter.CollidesWith &= ~Walls;
            World.AddSpan(new ModeSpan { Body = Player, StartTick = World.Tick, EndTick = state.GhostUntil,
                Filter = filter, ReplaceFilter = 1 });
        }

        void Save()
        {
            int slot = (int)(World.Tick % saves.Length);
            ref var save = ref saves[slot];
            save.Reserve(World.SnapshotSize);
            World.Capture(save.Ptr);
            clocks[slot] = state;
            Array.Copy(charges, 0, savedCharges, slot * charges.Length, charges.Length);
            Oldest = Math.Max(Oldest, World.Tick - saves.Length + 1);
            history.Record(World);
        }

        public bool Back()
        {
            RequireLive();
            if (World.Tick <= Oldest) return false;
            int slot = (int)((World.Tick - 1) % saves.Length);
            World.Restore(saves[slot].Ptr);
            state = clocks[slot];
            Array.Copy(savedCharges, slot * charges.Length, charges, 0, charges.Length);
            return true;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Past(int id, int ago, out Pose pose)
        {
            RequireLive();
            return history.TryGetPose((Following == id ? state.Cursor : World.Tick) - ago, id, out pose);
        }

        internal uint CopyRoomFrame(bool back, Span<Pose> poses, Span<Pose> echoes)
        {
            RequireLive();
            int count = Last - Rock + 1;
            if (poses.Length != count || echoes.Length != RoomEchoCount)
                throw new ArgumentException("Room readback buffers must match the body and echo counts.");
            var bodies = World.Bodies.AsSpan().Slice(Rock, count);
            for (int i = 0; i < bodies.Length; i++)
                poses[i] = bodies[i].Pose;

            int target = back ? Rock : Following;
            if (target < 0) return 0;
            long tick = Following == target ? state.Cursor : World.Tick;
            uint visible = 0;
            for (int i = 0; i < echoes.Length; i++)
                if (history.TryGetPose(tick - (2 + i * 2), target, out echoes[i]))
                    visible |= 1u << i;
            return visible;
        }

        public void Step(int rewind = -1, float x = 0, float z = 0)
        {
            RequireLive();
            Save();
            if (rewind != Following)
            {
                state.Cursor = World.Tick;
                state.Target = Selectable(rewind) ? rewind : -1;
            }
            if (!Broken)
            {
                var rock = PoseOf(Rock).pos;
                int released = Remaining(Rock) == 0 ? Hits(Rock) : 0;
                if (released > 0) state.RockHits = released;
                float incoming = World.Motions[Rock].Linear.x + released * rules.HitImpulse / rules.RockMass;
                state.Broken = Remaining(Rock) == 0 && state.RockHits >= rules.RequiredHits && incoming >= rules.BreakSpeed
                    && rock.x >= rules.GateX - rules.Radius - 0.65f && rock.x < rules.GateX
                    && MathF.Abs(rock.z) < 1.25f && rock.y < 3.3f;
                if (!Broken) Span(Gate, Modes.Frozen);
            }
            if (Remaining(Player) == 0 && Following != Player && (x != 0 || z != 0))
            {
                var v = World.Motions[Player].Linear;
                World.AddPush(new Push { Body = Player, VelocityChange = new V3(x * rules.RollSpeed - v.x, 0, z * rules.RollSpeed - v.z) });
            }
            for (int i = Rock; i <= Last; i++)
            {
                if (Remaining(i) > 0) continue;
                if (charges[i].Count > 0)
                {
                    World.AddPush(new Push { Body = i, Impulse = V3.Right * (charges[i].Count * rules.HitImpulse) });
                    bool refreeze = charges[i].Refreeze;
                    charges[i] = default;
                    if (refreeze) BeginFreeze(i, World.Tick + 1);
                }
                if (i != Following) continue;
                state.Cursor = Math.Max(Oldest, state.Cursor - 1);
                if (history.TryGetPose(state.Cursor, i, out var pose))
                {
                    Span(i, Modes.NoGravity);
                    World.Follow(i, pose, World.FixedDelta);
                }
            }
            World.Step();
            World.ApplySpans(World.Tick);
            World.PruneSpans(World.Tick);
        }

        void Span(int id, uint mode) => World.AddSpan(new ModeSpan
        {
            Body = id, StartTick = World.Tick, EndTick = World.Tick + 1, SetMode = mode
        });

        public void Dispose()
        {
            if (Disposed) return;
            Disposed = true;
            for (int i = 0; i < saves.Length; i++) saves[i].Dispose();
            history.Dispose();
            World.Dispose();
        }
    }
}
