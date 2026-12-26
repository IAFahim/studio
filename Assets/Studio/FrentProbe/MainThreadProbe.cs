using System;
using Frent.Native;
using Frent.Native.UnityBridge;
using Unity.Burst;
using Unity.Collections;
using Debug = UnityEngine.Debug;

namespace Studio.Frent.Probe
{
    using JobHandle = global::Unity.Jobs.JobHandle;

    public struct Extra { public int Value; }
    public struct Friend { public Entity Value; }
    public struct Squad : ISharedComponentData { public byte Id; public int Color; }
    public struct Note : IBufferElementData { public int Value; }

    /// <summary>Main-thread code in a player, as Burst compiled it ahead of time. Returns who ran it, or a negative number that names the step that failed.</summary>
    [BurstCompile]
    public static class FromBurst
    {
        [BurstCompile]
        public static int StartJobs(ref NativeWorld world, ref NativeQuery all)
        {
            new Forget().Run(all);
            JobHandle job = new SeeEach().ScheduleParallel(all);
            job = new SeeEntity().Schedule(all, job);
            job = new SeeOne().ScheduleParallel(world, job);
            job = new SeeJob { Speeds = world.GetComponentLookup<Speed>(readOnly: true) }.ScheduleParallel(all, job);
            job = new SeeChunk { Type = ComponentType<Seen>.Value }.Schedule(all, job);
            job = new SeeRun().ScheduleParallel(world.Query<Seen>().Build(), job);
            job.Complete();
            new SeeEach().Run(all);
            return Who.Runs();
        }

        [BurstCompile]
        public static int ChangeWorld(ref NativeWorld world, ref NativeQuery all)
        {
            int count = world.EntityCount;
            Entity one = world.CreateEntity(new Extra { Value = 3 });
            world.GetComponent<Extra>(one).Value++;
            world.AddComponent(one, new Friend { Value = one });
            world.AddBuffer<Note>(one);
            DynamicBuffer<Note> notes = world.GetBuffer<Note>(one);
            for (int i = 0; i < 100; i++)
                notes.Add(new Note { Value = i });
            world.AddSharedComponent(one, new Squad { Id = 2, Color = 7 });
            if (world.GetSharedComponent<Squad>(one).Color != 7) return -1;
            Entity copy = world.Instantiate(one);
            if (world.GetComponent<Extra>(copy).Value != 4 || world.GetBuffer<Note>(copy).Length != 100) return -2;
            if (world.GetComponent<Friend>(copy).Value != copy) return -3;

            new SeeEach().ScheduleParallel(all); // the playback waits for it
            EntityCommandBuffer commands = world.CreateCommandBuffer();
            commands.AddComponent(commands.CreateEntity(world.EmptyArchetype), new Extra { Value = 4 });
            commands.DestroyEntity(copy);
            commands.Playback(ref world);
            commands.Dispose();
            if (world.CountRunningJobs() != 0) return -4;
            NativeQuery extras = world.Query().With<Extra>().Build();
            if (extras.CalculateEntityCount() != 2) return -5;
            world.DestroyEntities(extras);
            return world.EntityCount == count ? Who.Runs() : -6;
        }

        [BurstCompile]
        public static int Cost(ref NativeQuery all, int schedules)
        {
            for (int i = 0; i < schedules; i++)
                new SeeEach().Schedule(all).Complete();
            return Who.Runs();
        }

        [BurstCompile]
        public static int CostOfRow(ref NativeQuery all, int schedules)
        {
            for (int i = 0; i < schedules; i++)
            {
                JobHandle job = default;
                for (int k = 0; k < 10; k++)
                    job = new SeeEach().Schedule(all, job);
                job.Complete();
            }
            return Who.Runs();
        }
    }

    [BurstCompile]
    public struct SeeSystem : IFrentJobSystem
    {
        public NativeQuery All;
        public int RanAs;
        public void OnCreate(ref FrentSystemContext context) => All = context.World.Query().With<Seen>().Build();
        [BurstCompile]
        public JobHandle OnUpdate(ref FrentSystemContext context)
        {
            RanAs = Who.Runs();
            return new SeeEach().ScheduleParallel(All, context.Access, context.Dependency);
        }
        public void OnDestroy(ref FrentSystemContext context) { }
    }

    public static class MainThreadProbe
    {
        const int Count = 5000;

        public static void Run(int expected, Action<string, bool, string> check)
        {
            EntityReferences.Register<Friend>();
            NativeWorld world = FrentWorlds.Create("Burst main thread");
            for (int i = 0; i < Count; i++)
                world.CreateEntity(new Seen(), new Speed());
            NativeQuery all = world.Query().With<Seen>().Build();
            string As(int ran) => ran == 2 ? "as Burst code" : ran == 1 ? "as managed code" : "step " + ran + " failed";

            int ran = FromBurst.StartJobs(ref world, ref all);
            int right = 0;
            foreach (ChunkRun<Seen> run in world.Query<Seen>().Build().Chunks)
                foreach (ref Seen s in run.Span1)
                    right += s.By == expected ? 1 : 0;
            check("starting every kind of job on the main thread", ran == expected && right == Count, As(ran) + ", " + right + " of " + Count);
            ran = FromBurst.ChangeWorld(ref world, ref all);
            check("changing a world on the main thread", ran == expected, As(ran));

            var group = new FrentSystemGroup(world);
            SystemId id = group.Add(new SeeSystem(), default(SystemDesc).Write<Seen>());
            group.Update(0f);
            group.CompleteAndPlayBack();
            ran = group.Get<SeeSystem>(id).RanAs;
            check("FrentSystemGroup, a [BurstCompile] update", ran == expected, As(ran));
            group.Dispose();
            world.Dispose();

            world = FrentWorlds.Create("Cost");
            for (int i = 0; i < 4; i++)
                world.CreateEntity(new Seen(), new Speed());
            all = world.Query().With<Seen>().Build();
            Debug.Log("FRENT_PROBE schedule cost inside Burst code, ns for one schedule and complete: IForEach "
                + VerbProbe.Best(() => FromBurst.Cost(ref all, 20), 20) + ", ten in a row " + VerbProbe.Best(() => FromBurst.CostOfRow(ref all, 2), 20)
                + ", in Entities " + TogetherProbe.ScheduleCost(burst: true));
            world.Dispose();
        }
    }
}
