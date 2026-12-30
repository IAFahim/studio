using System;
using Py;
using Py.Character;
#if UNITY_5_3_OR_NEWER
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
#endif

namespace Studio.PyDemo
{
    [Serializable]
    public sealed class ParkRules
    {
        public int Fans = 5000;
        public float Speed = 8, JumpSpeed = 9, Near = 30, Far = 60;
        public float Spacing = 1.24f, Rise = 0.29f, BenchMass = 4;
        public int Workers = 8;
    }

    public sealed unsafe class StampedeRun : IDisposable
    {
        public const float Delta = 1f / 60;
        public const float Start = 10;
        public const float LogLine = 17;
        public const float StairLine = 22;
        public const int Steps = 5;
        public readonly int Count;
        public readonly int Workers;
        public readonly ParkRules Park;
        public V3 Truck { get; private set; }
        public int Tick { get; private set; }
        public int Resting { get; private set; }
        public bool Disposed { get; private set; }
        World world;
        CharacterSystem crowd;
        Buf<CharacterContext> contexts;
        BasicRules rules;
        int bench;

        public StampedeRun(ParkRules park, int count)
        {
            Park = park;
            Count = count;
            Workers = Math.Max(1, Math.Min(park.Workers, 32));
            world = World.Create(count + 32);
            try
            {
                world.FixedDelta = Delta;
                crowd = CharacterSystem.Create(count);
                contexts = new Buf<CharacterContext>(Workers);
                for (int i = 0; i < Workers; i++) contexts.Add(CharacterContext.Create(32, i));
                var inputs = new Buf<BasicInput>(count);
                inputs.Resize(count);
                rules = BasicRules.Create(inputs);
                rules.Base.StepAndSlope.StepHandling = true;
                rules.Base.StepAndSlope.MaxStepHeight = 0.38f;
                rules.Control.GroundMaxSpeed = rules.Control.AirMaxSpeed = park.Speed;
                rules.Control.JumpSpeed = park.JumpSpeed;

                Block(new V3(0, -1, -45), new V3(120, 1, 120));
                for (int i = 0; i < Steps; i++)
                {
                    float height = (i + 1) * park.Rise;
                    Block(new V3(0, height / 2, StairLine + i + 18), new V3(9, height / 2, 18));
                }
                Block(new V3(-7, 0.55f, LogLine), new V3(3, 0.55f, 0.52f));
                Block(new V3(14, 1, 16), new V3(0.3f, 1, 7));
                int seat = world.Shapes.AddBox(V3.Zero, new V3(1.8f, 0.55f, 0.55f), Q.Identity);
                bench = world.AddDynamic(seat, new Pose(Q.Identity, new V3(2, 0.56f, 15)), park.BenchMass, Filter.Default);
                int capsule = world.Shapes.AddCapsule(new V3(0, 0.4f, 0), new V3(0, 1.4f, 0), 0.4f);
                int columns = (int)MathF.Ceiling(MathF.Sqrt(count * 1.6f));
                for (int i = 0; i < count; i++)
                {
                    int row = i / columns;
                    float x = i % columns - (columns - 1) * 0.5f + (row % 2) * 0.35f;
                    var at = new V3(x * park.Spacing, 0.01f, Start - row * park.Spacing);
                    crowd.Add(ref world, capsule, new Pose(Q.Identity, at), Filter.Default, CharacterProperties.Default);
                }
                world.UpdateBroadphase();
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        void Block(V3 center, V3 half)
        {
            int shape = world.Shapes.AddBox(center, half, Q.Identity);
            world.AddStatic(shape, Pose.Identity, Filter.Default);
        }

        void RequireLive()
        {
            if (Disposed) throw new ObjectDisposedException(nameof(StampedeRun));
        }

        void CheckIndex(int i)
        {
            RequireLive();
            if (i < 0 || i >= Count) throw new ArgumentOutOfRangeException(nameof(i));
        }

        public CharacterState Fan(int i)
        {
            CheckIndex(i);
            return crowd.States[i];
        }

        public int Interval(int i)
        {
            CheckIndex(i);
            return crowd.UpdateEvery(i);
        }

        public Pose Bench
        {
            get
            {
                RequireLive();
                return world.Bodies[bench].Pose;
            }
        }

        public void Step(V3 goal, bool jump, bool rest)
        {
            RequireLive();
            Truck = goal;
            Resting = 0;
            for (int i = 0; i < Count; i++)
            {
                var at = crowd.States[i].Pose.pos;
                var way = goal - at;
                way.y = 0;
                float distance = M.Length(way);
                float gap = MathF.Abs(at.z - LogLine);
                bool hurdle = distance > 4 && gap > 0.85f && gap < 3.2f && at.x > -10.6f && at.x < -3.4f &&
                    at.z < LogLine != goal.z < LogLine;
                int every = !rest || jump || hurdle || distance < Park.Near ? 1 : distance < Park.Far ? 2 : 4;
                crowd.SetUpdateEvery(i, every);
                if (every > 1) Resting++;
                rules.Inputs[i] = new BasicInput
                {
                    Move = distance > 4 ? M.NormalizeSafe(way) : V3.Zero,
                    Jump = jump || hurdle
                };
            }
            crowd.BeginTick(world);
            fixed (World* scene = &world)
            fixed (CharacterSystem* system = &crowd)
            {
                var ranges = new Ranges
                {
                    Scene = scene,
                    Crowd = system,
                    Scratch = contexts.Ptr,
                    Inputs = rules.Inputs.Ptr,
                    Base = rules.Base,
                    Control = rules.Control,
                    InputCount = rules.Inputs.Length,
                    Workers = Workers
                };
#if UNITY_5_3_OR_NEWER
                ranges.Schedule(Workers, 1).Complete();
#else
                if (Workers == 1) ranges.Execute(0);
                else System.Threading.Tasks.Parallel.For(0, Workers, ranges.Execute);
#endif
                crowd.ApplyDeferredOrdered(ref world, contexts.Ptr, Workers);
                crowd.WriteBack(ref world);
#if UNITY_5_3_OR_NEWER
                new Py.Unity.PyStepJob { World = scene }.Run();
#else
                world.Step();
#endif
            }
            Tick++;
        }

#if UNITY_5_3_OR_NEWER
        [BurstCompile(FloatPrecision.High, FloatMode.Strict)]
        struct Ranges : IJobParallelFor
        {
            [NativeDisableUnsafePtrRestriction] public World* Scene;
            [NativeDisableUnsafePtrRestriction] public CharacterSystem* Crowd;
            [NativeDisableUnsafePtrRestriction] public CharacterContext* Scratch;
            [ReadOnly, NativeDisableUnsafePtrRestriction] public BasicInput* Inputs;
#else
        struct Ranges
        {
            public World* Scene;
            public CharacterSystem* Crowd;
            public CharacterContext* Scratch;
            public BasicInput* Inputs;
#endif
            public DefaultRules Base;
            public BasicControlParams Control;
            public int InputCount;
            public int Workers;

            public void Execute(int index)
            {
                var local = new BasicRules
                {
                    Base = Base,
                    Control = Control,
                    Inputs = new Buf<BasicInput> { Ptr = Inputs, Length = InputCount, Capacity = InputCount }
                };
                int count = Crowd->Count;
                int start = (int)((long)count * index / Workers);
                int end = (int)((long)count * (index + 1) / Workers);
                Crowd->UpdateRange(ref *Scene, ref local, ref Scratch[index], start, end, Delta);
            }
        }

        public void Dispose()
        {
            if (Disposed) return;
            Disposed = true;
            for (int i = 0; i < contexts.Length; i++) contexts[i].Dispose();
            contexts.Dispose();
            rules.Inputs.Dispose();
            crowd.Dispose();
            world.Dispose();
        }
    }
}
