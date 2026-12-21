using System.Collections.Generic;
using NUnit.Framework;
using Py.Character;
using Py.Unity;
using Tl;
using Tl.Generated;
using Tl.Unity;
using Tl.Unity.Editor;
using Unity.Burst;
using Unity.Entities;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace Py.Timeline
{
    [BurstCompile(FloatPrecision.High, FloatMode.Strict)]
    [DisableAutoCreation]
    [UpdateInGroup(typeof(FixedStepSimulationSystemGroup))]
    [UpdateAfter(typeof(TlSimulationGroup))]
    [UpdateBefore(typeof(PyDrivingSystem))]
    [UpdateBefore(typeof(PyAbilitySystem))]
    public partial struct PyPulseProbe : ISystem
    {
        public Entity Actor;
        public int Samples;
        public DrivingCommand Driving;
        public AbilityCommand Ability;

        [BurstCompile(FloatPrecision.High, FloatMode.Strict)]
        public void OnUpdate(ref SystemState state)
        {
            var entities = state.EntityManager;
            Driving = entities.HasComponent<DrivingState>(Actor) ? entities.GetComponentData<DrivingState>(Actor).Active : default;
            Ability = entities.HasComponent<AbilityState>(Actor) ? entities.GetComponentData<AbilityState>(Actor).Active : default;
            Samples++;
        }
    }

    public sealed class PyIsolatedPulseTests
    {
        readonly List<Object> made = new List<Object>();
        PyTimelineScene scene;
        TimelineAsset timeline;
        PlayableDirector director;

        T Asset<T>(string label) where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            asset.name = label;
            made.Add(asset);
            return asset;
        }

        void Clip(TlClipData data, int start, int length)
        {
            var track = timeline.CreateTrack<TlTrack>(null, data.MenuName);
            made.Add(track);
            track.Template = data.CreateDefault();
            var clip = track.CreateClip<TlClip>();
            made.Add(clip.asset);
            ((TlClip)clip.asset).Data = data;
            clip.start = start / 60d;
            clip.duration = length / 60d;
        }

        [SetUp]
        public void SetUp()
        {
            var root = new GameObject("Pulse rig");
            made.Add(root);
            scene = root.AddComponent<PyTimelineScene>();
            var settings = Asset<PyWorldAsset>("World");
            settings.Capacity = 32;
            root.GetComponent<PyWorldAuthoring>().Settings = settings;
            var floor = new GameObject("Ground");
            floor.transform.SetParent(root.transform, false);
            floor.transform.localPosition = Vector3.down * 0.5f;
            var platform = Asset<PyBodyAsset>("Floor");
            platform.Mode = PyBodyMode.Static;
            platform.BoxSize = new Vector3(40, 1, 40);
            floor.AddComponent<PyBodyAuthoring>().Body = platform;
            var actor = new GameObject("Rider");
            actor.transform.SetParent(root.transform, false);
            actor.transform.localPosition = Vector3.up * 0.01f;
            var character = actor.AddComponent<PyCharacterAuthoring>();
            character.Character = Asset<PyCharacterAsset>("Character");
            character.Platformer = Asset<PyPlatformerAsset>("Abilities");
            timeline = Asset<TimelineAsset>("Pulse");
            timeline.editorSettings.frameRate = 60;
            timeline.durationMode = TimelineAsset.DurationMode.FixedLength;
            timeline.fixedDuration = 16 / 60d;
            director = actor.AddComponent<PlayableDirector>();
            director.playableAsset = timeline;
            director.playOnAwake = true;
        }

        [TearDown]
        public void TearDown()
        {
            TlPreview.Clear();
            for (int i = made.Count - 1; i >= 0; i--)
                if (made[i]) Object.DestroyImmediate(made[i]);
            made.Clear();
        }

        static SystemHandle Observe(PyTimelineSimulation simulation, Entity actor)
        {
            var world = simulation.Simulation;
            var group = world.GetExistingSystemManaged<FixedStepSimulationSystemGroup>();
            var probe = world.CreateSystem<PyPulseProbe>();
            world.Unmanaged.GetUnsafeSystemRef<PyPulseProbe>(probe).Actor = actor;
            group.AddSystemToUpdateList(probe);
            group.SortSystems();
            return probe;
        }

        [TestCase(0, false)]
        [TestCase(0, true)]
        [TestCase(5, false)]
        [TestCase(5, true)]
        public void JumpReachesDrivingExactlyOnceWithOrWithoutMovement(int start, bool moving)
        {
            if (moving) Clip(new Py_Timeline_MovementClip_TlData { Forward = 0.5f }, 0, 16);
            Clip(new Py_Timeline_JumpClip_TlData(), start, 3);
            using var simulation = new PyTimelineSimulation(scene, director);
            var actor = simulation.Actors[simulation.DirectorIndex].Entity;
            var handle = Observe(simulation, actor);
            var frames = new PyPreviewFrame[simulation.Actors.Length];
            var entities = simulation.Simulation.EntityManager;
            Assert.IsTrue(entities.HasComponent<DrivingState>(actor));
            for (int tick = 0; tick <= start + 4; tick++)
            {
                simulation.Step(frames, 0);
                var probe = simulation.Simulation.Unmanaged.GetUnsafeSystemRef<PyPulseProbe>(handle);
                Assert.AreEqual(tick + 1, probe.Samples);
                var channels = probe.Driving.Channels;
                Assert.AreEqual(moving, (channels & DrivingChannels.Movement) != 0, $"Movement at tick {tick}");
                Assert.AreEqual(tick == start, (channels & DrivingChannels.Jump) != 0, $"Jump before PyDrivingSystem at tick {tick}");
                Assert.AreEqual((DrivingChannels)0, entities.GetComponentData<DrivingState>(actor).Active.Channels);
                Assert.IsFalse(entities.GetComponentData<PyCharacterInput>(actor).Jump);
                if (tick == start && start > 0)
                    Assert.Greater(entities.GetComponentData<PyCharacterState>(actor).Velocity.y, 0f);
            }
        }

        [TestCase(0, false)]
        [TestCase(0, true)]
        [TestCase(5, false)]
        [TestCase(5, true)]
        public void DashReachesAbilitiesExactlyOnceWithOrWithoutLook(int start, bool aiming)
        {
            if (aiming) Clip(new Py_Timeline_LookClip_TlData { Forward = 1f }, 0, 16);
            Clip(new Py_Timeline_DashClip_TlData(), start, 3);
            using var simulation = new PyTimelineSimulation(scene, director);
            var actor = simulation.Actors[simulation.DirectorIndex].Entity;
            var handle = Observe(simulation, actor);
            var frames = new PyPreviewFrame[simulation.Actors.Length];
            var entities = simulation.Simulation.EntityManager;
            Assert.IsTrue(entities.HasComponent<AbilityState>(actor));
            for (int tick = 0; tick <= start + 4; tick++)
            {
                simulation.Step(frames, 0);
                var probe = simulation.Simulation.Unmanaged.GetUnsafeSystemRef<PyPulseProbe>(handle);
                Assert.AreEqual(tick + 1, probe.Samples);
                Assert.AreEqual(aiming, probe.Ability.Aim, $"Look at tick {tick}");
                Assert.AreEqual(tick == start ? PlatformerButtons.Dash : PlatformerButtons.None,
                    probe.Ability.Pressed, $"Dash before PyAbilitySystem at tick {tick}");
                Assert.IsFalse(entities.GetComponentData<AbilityState>(actor).Active.Any);
                Assert.AreEqual(PlatformerButtons.None, entities.GetComponentData<PyPlatformerInput>(actor).Pressed);
                if (tick == start && start > 0)
                    Assert.AreEqual(PlatformerMode.Dash, entities.GetComponentData<PyPlatformerState>(actor).Value.Mode);
            }
        }
    }
}
