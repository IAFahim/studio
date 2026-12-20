using Inp;
using Inp.UnityHost;
using Unity.Burst;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Entities;
using static Inp.UnityHost.StarterMoves;

namespace Studio.InputLab
{
    [InternalBufferCapacity(0)]
    public struct LabMember : IBufferElementData { public Recipient Value; }

    [InternalBufferCapacity(0)]
    public struct LabOutput : IBufferElementData { public Signal Value; }

    [InternalBufferCapacity(0)]
    public struct LabUnit : IBufferElementData
    {
        public int Hits;
        public long HitTick;
        public uint Move;
    }

    public struct LabState : IComponentData
    {
        public int SquadSize, BlockTicks, AssistGap, InitialBlocks;
        public int Delivered, LastRecipients, SpecialMoves;
        public uint Target, LastMove;
        public long LastTick, BlockUntil, AssistUntil;
        public Status DeliveryStatus;

        public static void Attach(EntityManager manager, Entity entity, InputLabSettings settings)
        {
            int size = settings.SquadSize;
            if (size < 2 || size > 100 || settings.AssistGap < 2 || settings.BlockTicks < 1)
                throw new System.ArgumentException("Check squad size, block duration and assist gap in Lab Settings.");
            manager.AddComponentData(entity, new LabState
            {
                Target = 1, LastTick = -1, SquadSize = size, BlockTicks = settings.BlockTicks,
                AssistGap = settings.AssistGap, InitialBlocks = manager.GetBuffer<InputBlock>(entity).Length
            });
            manager.GetBuffer<InputBlock>(entity).EnsureCapacity(manager.GetBuffer<InputBlock>(entity).Length + 12);
            var members = manager.AddBuffer<LabMember>(entity);
            members.ResizeUninitialized(size + 2);
            for (int i = 0; i < size + 2; i++)
                members[i] = new LabMember { Value = new Recipient { Target = (uint)i + 1, TargetGeneration = 1 } };
            manager.AddBuffer<LabOutput>(entity).ResizeUninitialized(size);
            var units = manager.AddBuffer<LabUnit>(entity);
            units.ResizeUninitialized(size + 2);
            for (int i = 0; i < units.Length; i++) units[i] = new LabUnit { HitTick = -1 };
        }
    }

    [BurstCompile]
    [UpdateInGroup(typeof(FixedStepSimulationSystemGroup))]
    [UpdateAfter(typeof(InputSimulationSystem))]
    public unsafe partial struct InputLabSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state) => state.RequireForUpdate<LabState>();

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            foreach (var (data, runtime, clock, entity) in SystemAPI.Query<RefRW<LabState>, RefRW<InputRuntime>, RefRO<InputClock>>().WithEntityAccess())
            {
                ref LabState lab = ref data.ValueRW;
                ref Inp.World simulation = ref runtime.ValueRW.State;
                long next = simulation.Tick;
                if (clock.ValueRO.LastStatus != Status.Ok || next == 0 || next - 1 == lab.LastTick) continue;
                lab.LastTick = next - 1;
                var blocks = SystemAPI.GetBuffer<InputBlock>(entity);
                for (int i = blocks.Length - 1; i >= lab.InitialBlocks; i--)
                    if (blocks[i].Value.End <= next) blocks.RemoveAt(i);
                var signals = SystemAPI.GetBuffer<InputSignal>(entity);
                uint target = lab.Target;
                for (int i = 0; i < signals.Length; i++)
                {
                    Signal signal = signals[i].Value;
                    switch (signal.Id)
                    {
                        case ChangeTarget:
                            target = target % 3 + 1;
                            break;
                        case ClearBuffer:
                            ClearAt(blocks, next);
                            break;
                        case Lock:
                            if (next < lab.BlockUntil) break;
                            lab.BlockUntil = next + lab.BlockTicks;
                            ClearAt(blocks, next);
                            Filter(blocks, BlockKind.Block, next, lab.BlockUntil);
                            break;
                        case Demonstrate:
                            if (next < lab.AssistUntil || next < lab.BlockUntil) break;
                            lab.AssistUntil = next + lab.AssistGap + 1;
                            ClearAt(blocks, next);
                            Filter(blocks, BlockKind.Takeover, next, lab.AssistUntil);
                            Supply(blocks, next, Light);
                            Supply(blocks, next + lab.AssistGap, Heavy);
                            break;
                        default:
                            Deliver(ref lab, signal, SystemAPI.GetBuffer<LabMember>(entity),
                                SystemAPI.GetBuffer<LabOutput>(entity), SystemAPI.GetBuffer<LabUnit>(entity));
                            break;
                    }
                }
                if (target == lab.Target) continue;
                if (!simulation.Bind(0, 0, 1, target, 1))
                {
                    lab.DeliveryStatus = Status.StaleSource;
                    continue;
                }
                lab.Target = target;
                lab.LastMove = 0;
                lab.LastRecipients = 0;
                lab.BlockUntil = lab.AssistUntil = 0;
                blocks.ResizeUninitialized(lab.InitialBlocks);
            }
        }

        static void ClearAt(DynamicBuffer<InputBlock> blocks, long tick)
        {
            blocks.Add(new InputBlock { Value = new Block { Kind = BlockKind.Clear, Action = -1, Start = tick, End = tick + 1 } });
        }

        static void Filter(DynamicBuffer<InputBlock> blocks, BlockKind kind, long start, long end)
        {
            for (int action = Light; action <= Guard; action++)
                blocks.Add(new InputBlock { Value = new Block { Kind = kind, Action = action, Start = start, End = end } });
        }

        static void Supply(DynamicBuffer<InputBlock> blocks, long tick, ushort action)
        {
            blocks.Add(new InputBlock { Value = new Block
            {
                Kind = BlockKind.Provide, Start = tick, End = tick + 1, Value = Sample.Button(action, true)
            } });
        }

        static void Deliver(ref LabState lab, Signal signal, DynamicBuffer<LabMember> members,
            DynamicBuffer<LabOutput> output, DynamicBuffer<LabUnit> units)
        {
            var audience = new Audience
            {
                Target = lab.Target, TargetGeneration = 1, First = (int)lab.Target - 1,
                Count = lab.Target == 3 ? lab.SquadSize : 1
            };
            lab.DeliveryStatus = Fanout.Expand(&signal, 1, &audience, 1,
                (Recipient*)members.GetUnsafeReadOnlyPtr(), members.Length,
                (Signal*)output.GetUnsafePtr(), output.Length, out int delivered);
            if (lab.DeliveryStatus != Status.Ok) return;
            for (int i = 0; i < delivered; i++)
            {
                int index = (int)output[i].Value.Target - 1;
                var unit = units[index];
                unit.Hits++;
                unit.HitTick = signal.Tick;
                unit.Move = signal.Id;
                units[index] = unit;
            }
            lab.LastMove = signal.Id;
            lab.LastRecipients = delivered;
            lab.Delivered += delivered;
            if (signal.Id == Chain || signal.Id == Counter || signal.Id == Flurry) lab.SpecialMoves++;
        }
    }
}
