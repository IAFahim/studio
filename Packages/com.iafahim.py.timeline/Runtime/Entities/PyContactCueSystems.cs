using Py.Unity;
using Tl;
using Tl.Unity;
using global::Unity.Burst;
using global::Unity.Burst.Intrinsics;
using global::Unity.Collections;
using global::Unity.Collections.LowLevel.Unsafe;
using global::Unity.Entities;
using global::Unity.Jobs;

namespace Py.Timeline
{
    [BurstCompile(FloatPrecision.High, FloatMode.Strict)]
    [UpdateInGroup(typeof(FixedStepSimulationSystemGroup))]
    [UpdateAfter(typeof(PyVehicleSystem))]
    [UpdateBefore(typeof(PyStepSystem))]
    public unsafe partial struct PyContactCueReportSystem : ISystem
    {
        EntityQuery worlds;
        EntityQuery reporting;
        ComponentTypeHandle<PyBody> bodies;
        BufferTypeHandle<PyContactCue> rules;
        BufferTypeHandle<PyContactSignal> signals;

        public void OnCreate(ref SystemState state)
        {
            worlds = state.GetEntityQuery(ComponentType.ReadWrite<PyWorld>());
            reporting = state.GetEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<PyBody>() },
                Any = new[] { ComponentType.ReadWrite<PyContactCue>(), ComponentType.ReadOnly<PyDriven>() }
            });
            bodies = state.GetComponentTypeHandle<PyBody>(true);
            rules = state.GetBufferTypeHandle<PyContactCue>();
            signals = state.GetBufferTypeHandle<PyContactSignal>();
            state.RequireForUpdate(state.GetEntityQuery(ComponentType.ReadOnly<PyBody>(), ComponentType.ReadWrite<PyContactCue>()));
            state.RequireForUpdate(worlds);
        }

        [BurstCompile(FloatPrecision.High, FloatMode.Strict)]
        public void OnUpdate(ref SystemState state)
        {
            if (worlds.CalculateEntityCount() != 1) return;
            var world = worlds.GetSingleton<PyWorld>().Value;
            if (world == null) return;
            bodies.Update(ref state);
            rules.Update(ref state);
            signals.Update(ref state);
            state.Dependency = new EnableReports
            {
                World = world,
                Bodies = bodies,
                Rules = rules,
                Signals = signals
            }.Schedule(reporting, state.Dependency);
        }

        [BurstCompile(FloatPrecision.High, FloatMode.Strict)]
        struct EnableReports : IJobChunk
        {
            [NativeDisableUnsafePtrRestriction] public World* World;
            [ReadOnly] public ComponentTypeHandle<PyBody> Bodies;
            public BufferTypeHandle<PyContactCue> Rules;
            public BufferTypeHandle<PyContactSignal> Signals;

            public void Execute(in ArchetypeChunk chunk, int index, bool useEnabledMask, in v128 mask)
            {
                var bodies = chunk.GetComponentDataPtrRO(ref Bodies);
                bool hasRules = chunk.Has(ref Rules);
                var cues = hasRules ? chunk.GetBufferAccessor(ref Rules) : default;
                bool hasSignals = chunk.Has(ref Signals);
                var signals = hasSignals ? chunk.GetBufferAccessor(ref Signals) : default;
                for (int i = 0; i < chunk.Count; i++)
                {
                    if (hasSignals) signals[i].Clear();
                    int id = bodies[i].Id;
                    if ((uint)id >= (uint)World->BodyCount) continue;
                    ref var body = ref World->Bodies[id];
                    if (!body.IsAlive) continue;
                    if ((body.Flags & BodyFlags.Kinematic) != 0) body.Flags |= BodyFlags.ReportTriggers;
                    if (!hasRules) continue;
                    var rules = cues[i];
                    for (int r = 0; r < rules.Length; r++)
                    {
                        var rule = rules[r];
                        if ((rule.Policy.Contacts & PyContactType.Trigger) != 0) body.Flags |= BodyFlags.ReportTriggers;
                        if ((rule.Policy.Contacts & PyContactType.Collision) != 0) body.Flags |= BodyFlags.ReportContacts;
                        if (rule.SentTo == 0) continue;
                        rule.SentTo = 0;
                        rules[r] = rule;
                    }
                }
            }
        }
    }

    [BurstCompile(FloatPrecision.High, FloatMode.Strict)]
    [UpdateInGroup(typeof(FixedStepSimulationSystemGroup))]
    [UpdateAfter(typeof(PyStepSystem))]
    [UpdateAfter(typeof(TlSimulationGroup))]
    public unsafe partial struct PyContactCueSystem : ISystem, ISystemStartStop
    {
        struct Owner
        {
            public Entity Entity;
            public long Tick;
            public ulong Frame;
            public bool Continued;
        }

        EntityQuery worlds;
        EntityQuery bodies;
        ComponentTypeHandle<PyBody> bodyIds;
        EntityTypeHandle entities;
        BufferTypeHandle<PyContactCue> rules;
        BufferLookup<PyContactCue> ruleLookup;
        BufferLookup<PyContactSignal> signalLookup;
        ComponentLookup<Disabled> disabled;
        BufferLookup<TimelineRequest> requests;
        NativeList<Owner> owners;
        NativeReference<bool> includeStays;
        ulong frame;

        public void OnCreate(ref SystemState state)
        {
            worlds = state.GetEntityQuery(ComponentType.ReadOnly<PyWorld>());
            bodies = state.GetEntityQuery(ComponentType.ReadOnly<PyBody>());
            bodyIds = state.GetComponentTypeHandle<PyBody>(true);
            entities = state.GetEntityTypeHandle();
            rules = state.GetBufferTypeHandle<PyContactCue>(true);
            ruleLookup = state.GetBufferLookup<PyContactCue>();
            signalLookup = state.GetBufferLookup<PyContactSignal>();
            disabled = state.GetComponentLookup<Disabled>(true);
            requests = state.GetBufferLookup<TimelineRequest>();
            state.RequireForUpdate(state.GetEntityQuery(ComponentType.ReadOnly<PyBody>(), ComponentType.ReadWrite<PyContactCue>()));
            state.RequireForUpdate(worlds);
        }

        public void OnStartRunning(ref SystemState state)
        {
            owners = new NativeList<Owner>(Allocator.Persistent);
            includeStays = new NativeReference<bool>(Allocator.Persistent);
        }

        public void OnStopRunning(ref SystemState state) => Release(ref state);
        public void OnDestroy(ref SystemState state) => Release(ref state);

        void Release(ref SystemState state)
        {
            if (!owners.IsCreated) return;
            state.Dependency.Complete();
            owners.Dispose();
            includeStays.Dispose();
        }

        [BurstCompile(FloatPrecision.High, FloatMode.Strict)]
        public void OnUpdate(ref SystemState state)
        {
            frame++;
            if (worlds.CalculateEntityCount() != 1) return;
            var world = worlds.GetSingleton<PyWorld>().Value;
            if (world == null) return;
            bodyIds.Update(ref state);
            entities.Update(ref state);
            rules.Update(ref state);
            ruleLookup.Update(ref state);
            signalLookup.Update(ref state);
            disabled.Update(ref state);
            requests.Update(ref state);
            var mapped = new MapBodies
            {
                World = world,
                Frame = frame,
                Bodies = bodyIds,
                Entities = entities,
                Rules = rules,
                Owners = owners,
                IncludeStays = includeStays
            }.Schedule(bodies, state.Dependency);
            state.Dependency = new SendRequests
            {
                World = world,
                Frame = frame,
                Owners = owners,
                IncludeStays = includeStays,
                Rules = ruleLookup,
                Signals = signalLookup,
                Disabled = disabled,
                Requests = requests
            }.Schedule(mapped);
        }

        [BurstCompile(FloatPrecision.High, FloatMode.Strict)]
        struct MapBodies : IJobChunk
        {
            [NativeDisableUnsafePtrRestriction] public World* World;
            [ReadOnly] public ComponentTypeHandle<PyBody> Bodies;
            [ReadOnly] public EntityTypeHandle Entities;
            [ReadOnly] public BufferTypeHandle<PyContactCue> Rules;
            public NativeList<Owner> Owners;
            public NativeReference<bool> IncludeStays;
            public ulong Frame;

            public void Execute(in ArchetypeChunk chunk, int index, bool useEnabledMask, in v128 mask)
            {
                if (World->Events.Length == 0) return;
                if (Owners.Length < World->BodyCount) Owners.Resize(World->BodyCount, NativeArrayOptions.ClearMemory);
                var bodies = chunk.GetComponentDataPtrRO(ref Bodies);
                var entities = chunk.GetNativeArray(Entities);
                bool scan = IncludeStays.Value;
                for (int i = 0; i < chunk.Count; i++)
                {
                    int id = bodies[i].Id;
                    if ((uint)id >= (uint)World->BodyCount || !World->Bodies[id].IsAlive) continue;
                    var previous = Owners[id];
                    bool continued = previous.Entity == entities[i] && previous.Frame + 1 == Frame && previous.Tick + 1 == World->Tick;
                    scan |= !continued;
                    Owners[id] = new Owner { Entity = entities[i], Tick = World->Tick, Frame = Frame, Continued = continued };
                }
                if (!scan && chunk.Has(ref Rules))
                {
                    var cues = chunk.GetBufferAccessor(ref Rules);
                    for (int i = 0; i < chunk.Count && !scan; i++)
                    {
                        var rules = cues[i];
                        for (int r = 0; r < rules.Length; r++) scan |= (rules[r].Policy.When & PyContactMoment.Stay) != 0;
                    }
                }
                IncludeStays.Value = scan;
            }
        }

        [BurstCompile(FloatPrecision.High, FloatMode.Strict)]
        struct SendRequests : IJob
        {
            [NativeDisableUnsafePtrRestriction] public World* World;
            [ReadOnly] public NativeList<Owner> Owners;
            [ReadOnly] public ComponentLookup<Disabled> Disabled;
            public NativeReference<bool> IncludeStays;
            public BufferLookup<PyContactCue> Rules;
            public BufferLookup<PyContactSignal> Signals;
            public BufferLookup<TimelineRequest> Requests;
            public ulong Frame;

            public void Execute()
            {
                bool all = IncludeStays.Value;
                IncludeStays.Value = false;
                int count = all ? World->Events.Length : World->Transitions.Length;
                for (int i = 0; i < count; i++)
                {
                    ref readonly var hit = ref World->Events[all ? i : World->Transitions[i]];
                    if ((uint)hit.BodyA >= (uint)Owners.Length || (uint)hit.BodyB >= (uint)Owners.Length) continue;
                    var a = Owners[hit.BodyA];
                    var b = Owners[hit.BodyB];
                    if (a.Frame != Frame || b.Frame != Frame) continue;
                    bool continued = a.Continued && b.Continued;
                    Send(a.Entity, b.Entity, hit.BodyA, hit.BodyB, hit, continued);
                    Send(b.Entity, a.Entity, hit.BodyB, hit.BodyA, hit, continued);
                }
            }

            void Send(Entity self, Entity other, int sourceId, int otherId, in ContactEvent hit, bool continued)
            {
                if (!Rules.HasBuffer(self)) return;
                uint layers = World->Bodies[otherId].Filter.BelongsTo;
                var cues = Rules[self];
                for (int r = 0; r < cues.Length; r++)
                {
                    var cue = cues[r];
                    int receiver = cue.Policy.Receiver == PyContactReceiver.Other ? otherId + 1 : -1;
                    if (!cue.Policy.Matches(hit, layers, continued, cue.OnlyOther == other, cue.SentTo == receiver)) continue;
                    if (cue.Policy.Action == PyContactAction.Signal)
                    {
                        if (Signals.HasBuffer(self) && cue.Policy.SignalId > 0)
                            Signals[self].Add(new PyContactSignal { Value = cue.Policy.Signal(World->Tick, r, sourceId, otherId, hit, continued) });
                        continue;
                    }
                    if (!cue.Timeline.IsValid) continue;
                    var target = cue.Policy.Receiver == PyContactReceiver.Self ? self :
                        cue.Policy.Receiver == PyContactReceiver.Other ? other : cue.Target;
                    if (!Requests.HasBuffer(target) || Disabled.HasComponent(target)) continue;
                    if (cue.Policy.Action == PyContactAction.Stop) Requests[target].Stop(cue.Timeline);
                    else if (cue.Policy.Action == PyContactAction.Start) Requests[target].Start(cue.Timeline, 0, cue.Policy.InstanceKey);
                    else continue;
                    cue.SentTo = receiver;
                    cues[r] = cue;
                }
            }
        }
    }
}
