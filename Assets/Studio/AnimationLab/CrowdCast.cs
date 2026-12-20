using System;
using SA;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Studio.AnimationLab
{
    public sealed class CrowdCast : IDisposable
    {
        readonly World world;
        readonly EntityManager entities;
        readonly Entity source;
        readonly Entity group;
        readonly AnimationStageSettings settings;
        NativeArray<Entity> members;
        readonly ClipAsset[] castClips;
        ClipFrames cache;
        bool onCpu;

        public ClipFrames Frames => cache ??= new ClipFrames(entities.GetComponentData<Rig>(source).Value,
            entities.GetComponentData<Skin>(source).Value, castClips, settings.LoopSamplesPerSecond);

        public int Count => members.IsCreated ? members.Length : 0;
        public Entity Group => group;
        public int MatrixCount { get; }
        public int SkinBones { get; }
        public CrowdSequence Sequence
        {
            get => entities.GetComponentData<CrowdSequence>(group);
            set => entities.SetComponentData(group, value);
        }

        public CrowdCast(World world, Entity hero, Skin heroSkin, AnimationStageSettings settings)
        {
            this.world = world;
            this.settings = settings;
            entities = world.EntityManager;
            var selection = entities.GetComponentData<StageClips>(hero);
            var clips = entities.GetBuffer<ClipAsset>(hero, true);
            var ids = new[] { selection.Idle, selection.Walk, selection.Run, selection.Sprint, selection.Gesture, selection.Dance };
            castClips = new ClipAsset[ids.Length];
            for (int i = 0; i < ids.Length; i++)
            {
                var id = Names.Clip(clips.AsNativeArray().AsReadOnlySpan(), ids[i]);
                if (id.IsNone) throw new InvalidOperationException("Assign all six crowd motions to the hero rig and stage settings.");
                castClips[i] = clips[id.Index];
            }
            var masks = entities.GetBuffer<MaskAsset>(hero, true);
            var mask = Names.Mask(masks.AsNativeArray().AsReadOnlySpan(), selection.Mask);
            if (mask.IsNone) throw new InvalidOperationException("The stage needs the Upper Body mask on its hero rig.");
            group = entities.CreateEntity(typeof(CrowdSequence), typeof(CrowdLayout), typeof(CrowdAddress));
            Sequence = new CrowdSequence
            {
                Period = math.max(0.1f, settings.CycleSeconds), Rate = 1, Fade = settings.TransitionSeconds, Mask = mask, Gesture = true
            };
            source = entities.CreateEntity(typeof(Prefab), typeof(Rig), typeof(Skin), typeof(LocalToWorld),
                typeof(SkinBinding), typeof(TimeScale), typeof(CrowdPose), typeof(ClipState), typeof(ClipAsset), typeof(MaskAsset));
            RigControl.EnableGpuSkinning(entities, source);
            var rig = entities.GetComponentData<Rig>(hero);
            SkinBones = heroSkin.Value.Value.Bones.Length;
            MatrixCount = math.max(rig.Value.Value.Bones.Length, SkinBones);
            entities.SetComponentData(source, rig);
            entities.SetComponentData(source, new LocalToWorld { Value = float4x4.identity });
            entities.SetComponentData(source, new Skin { Rig = source, Value = heroSkin.Value });
            entities.GetBuffer<ClipAsset>(source).CopyFrom(castClips);
            entities.GetBuffer<MaskAsset>(source).CopyFrom(entities.GetBuffer<MaskAsset>(hero, true));
        }

        public void Resize(int count, bool burst)
        {
            if (Count == count)
            {
                if (count > 0 && onCpu != burst) SetEngine(burst);
                return;
            }
            Clear();
            entities.GetBuffer<CrowdAddress>(group).Resize(count, NativeArrayOptions.ClearMemory);
            if (count == 0) return;
            members = entities.Instantiate(source, count, Allocator.Persistent);
            onCpu = false;
            if (burst) SetEngine(true);
            for (int i = 0; i < count; i++)
            {
                var phase = math.frac((i + 1) * 0.618034f);
                var actor = members[i];
                var pose = new CrowdPose
                {
                    Group = group, Index = i, Phase = 1f + settings.SpeedSpread * (2f * phase - 1f),
                    Offset = (float)i / count
                };
                entities.SetComponentData(actor, pose);
                var states = entities.GetBuffer<ClipState>(actor);
                var clips = entities.GetBuffer<ClipAsset>(actor, true);
                Playback.Play(ref states, Names.ClipAt(clips.AsNativeArray().AsReadOnlySpan(), 0), PlayOptions.Default);
                var first = states[0];
                first.Phase = phase;
                states[0] = first;
            }
        }

        void SetEngine(bool burst)
        {
            var sampler = ComponentType.ReadWrite<CpuPaletteSampling>();
            if (burst) entities.AddComponent(members, sampler);
            else entities.RemoveComponent(members, sampler);
            onCpu = burst;
        }

        void Clear()
        {
            if (!members.IsCreated) return;
            if (world.IsCreated) entities.DestroyEntity(members);
            members.Dispose();
        }

        public void Dispose()
        {
            Clear();
            cache?.Dispose();
            if (!world.IsCreated) return;
            if (entities.Exists(source)) entities.DestroyEntity(source);
            if (entities.Exists(group)) entities.DestroyEntity(group);
        }
    }
}
