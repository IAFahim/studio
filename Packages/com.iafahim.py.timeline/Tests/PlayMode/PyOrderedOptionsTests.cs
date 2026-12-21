using System;
using NUnit.Framework;
using Py.Unity;
using Unity.Entities;
using Unity.Transforms;
using EcsWorld = Unity.Entities.World;

namespace Py.Timeline
{
    public sealed unsafe class PyOrderedOptionsTests
    {
        const int Count = 6;

        static PyBodyDefinition Definition(int actor, int slot)
        {
            int key = 1 + 3 * actor + slot;
            var material = Material.Default;
            material.CustomTags = (byte)key;
            return new PyBodyDefinition
            {
                Mode = PyBodyMode.Dynamic,
                Shape = PyShapeKind.Sphere,
                Pose = new Pose(Q.Identity, new V3(actor * 5f, 1f, 0f)),
                Size = new V3(0.25f + key / 64f, 0f, 0f),
                OverrideMotion = 1,
                Mass = 1f,
                Filter = new Filter(1u << key, uint.MaxValue),
                Material = material
            };
        }

        sealed class Session : IDisposable
        {
            readonly EcsWorld ecs = new EcsWorld("Ordered timeline options");
            PyWorld physics = PyWorld.Create(16, 1);
            readonly Entity[] actors = new Entity[Count];
            SystemHandle spawn, options, step;
            public World* Value => physics.Value;
            public EntityManager Entities => ecs.EntityManager;
            public Entity Actor(int actor) => actors[actor];

            public void Spawn(bool reverse, bool presets)
            {
                var entities = Entities;
                entities.AddComponentData(entities.CreateEntity(), physics);
                spawn = ecs.CreateSystem<PyBodySpawnSystem>();
                options = ecs.CreateSystem<PyTimelineSystem>();
                step = ecs.CreateSystem<PyStepSystem>();
                for (int n = 0; n < Count; n++)
                {
                    int i = reverse ? Count - n - 1 : n;
                    var e = actors[i] = entities.CreateEntity();
                    entities.AddComponentData(e, Definition(i, 0));
                    entities.AddComponentData(e, new PySpawnOrder { Value = 11 + 3 * i });
                    if (reverse && i % 2 == 0) entities.AddComponent<LocalToWorld>(e);
                    entities.AddComponent<PyTimelineBinding>(e);
                    var slots = entities.AddBuffer<PyTimelinePreset>(e);
                    if (!presets || i == 0) continue;
                    for (int slot = 1; slot <= 2; slot++)
                        slots.Add(new PyTimelinePreset { Definition = Definition(i, slot) });
                }
                spawn.Update(ecs.Unmanaged);
                for (int n = 0; n < Count; n++)
                {
                    int i = reverse ? Count - n - 1 : n;
                    Assert.AreEqual(i, entities.GetComponentData<PyBody>(actors[i]).Id);
                    entities.AddComponent<BodyOptions>(actors[i]);
                }
            }

            public void Tick(int tick, int selection)
            {
                var entities = Entities;
                for (int i = 0; i < Count; i++)
                {
                    var e = actors[i];
                    if ((tick == 4 || tick == 5) && i % 2 == 0) entities.SetEnabled(e, tick == 5);
                    if (!entities.IsEnabled(e)) continue;
                    Options command = default;
                    if (selection != 0)
                    {
                        command = entities.GetBuffer<PyTimelinePreset>(e, true).Length == 0
                            ? new Options { Channels = BodyChannel.Response, Response = (CollisionResponse)selection }
                            : new Options { Channels = BodyChannel.Collider, Shape = selection, Surface = selection, Layers = selection };
                    }
                    entities.SetComponentData(e, new BodyOptions { Value = command });
                }
                ecs.SetTime(new global::Unity.Core.TimeData(tick / 60d, 1f / 60f));
                spawn.Update(ecs.Unmanaged);
                options.Update(ecs.Unmanaged);
                step.Update(ecs.Unmanaged);
                entities.CompleteAllTrackedJobs();
            }

            public void Dispose()
            {
                ecs.Dispose();
                physics.Dispose();
            }
        }

        static void Verify(Session session, int actor, int slot, in PyBodyDefinition expected, bool invalid = false)
        {
            var e = session.Actor(actor);
            var binding = session.Entities.GetComponentData<PyTimelineBinding>(e);
            Assert.IsTrue(binding.Initialized);
            Assert.AreEqual(slot, binding.ActiveShape);
            Assert.AreEqual(invalid, binding.InvalidPreset);
            var body = session.Value->Bodies[session.Entities.GetComponentData<PyBody>(e).Id];
            var shape = session.Value->Shapes[body.Shape];
            Assert.AreEqual(expected.Center, shape.A);
            if (expected.Shape == PyShapeKind.Cylinder)
            {
                Assert.AreEqual(ShapeType.Cylinder, shape.Type);
                Assert.AreEqual(expected.Size.x, shape.C.x);
                Assert.AreEqual(expected.Size.y, shape.C.y);
            }
            else
            {
                Assert.AreEqual(ShapeType.Sphere, shape.Type);
                Assert.AreEqual(expected.Size.x, shape.Radius);
            }
            Assert.AreEqual(expected.Material, session.Value->Materials[body.Material]);
            Assert.AreEqual(expected.Filter, body.BaseFilter);
        }

        [Test]
        public void EditingTheActiveDefinitionRefreshesOnlyTheChangedChannelsAndRestoresTheOriginal()
        {
            using var session = new Session();
            session.Spawn(false, true);
            session.Tick(1, 1);
            int shapes = session.Value->Shapes.Shapes.Length;
            var edited = Definition(1, 1);
            edited.Material.Restitution = 0.64f;
            edited.Material.Response = CollisionResponse.RaiseTriggerEvents;
            edited.Filter = new Filter(0x80000000u, 0x40u, -17);
            var e = session.Actor(1);
            session.Entities.GetBuffer<PyTimelinePreset>(e).ElementAt(0).Definition = edited;
            session.Tick(6, 1);
            Verify(session, 1, 1, edited);
            Assert.AreEqual(shapes, session.Value->Shapes.Shapes.Length);

            edited.Size.x = 0.765625f;
            session.Entities.GetBuffer<PyTimelinePreset>(e).ElementAt(0).Definition.Size.x = edited.Size.x;
            session.Tick(7, 1);
            Verify(session, 1, 1, edited);
            Assert.AreEqual(shapes + 1, session.Value->Shapes.Shapes.Length);
            session.Tick(8, 0);
            Verify(session, 1, 0, Definition(1, 0));
            session.Tick(9, 1);
            Verify(session, 1, 1, edited);
        }

        static PyBodyDefinition Drum(int actor)
        {
            var result = Definition(actor, 1);
            result.Shape = PyShapeKind.Cylinder;
            result.Center = new V3(0.125f, 0.25f, 0);
            result.Size = new V3(0.5f + actor / 64f, 0.75f, 0);
            result.Material.Friction = 0.42f;
            result.Material.Response = CollisionResponse.CollideRaiseEvents;
            return result;
        }

        [Test]
        public void ReplacingLiveSlotsKeepsNativeOrderAndRepeatedDefinitionsDoNotGrowTheWorld()
        {
            using var first = new Session();
            using var second = new Session();
            first.Spawn(false, true);
            second.Spawn(true, true);
            first.Tick(1, 2);
            second.Tick(1, 2);
            int shapes = first.Value->Shapes.Shapes.Length;
            int materials = -1;
            for (int tick = 6; tick <= 9; tick++)
            {
                for (int i = 1; i < Count; i++)
                {
                    var a = first.Entities.GetBuffer<PyTimelinePreset>(first.Actor(i));
                    var b = second.Entities.GetBuffer<PyTimelinePreset>(second.Actor(Count - i));
                    a[0] = new PyTimelinePreset { Definition = Drum(i) };
                    b[0] = new PyTimelinePreset { Definition = Drum(Count - i) };
                }
                first.Tick(tick, 1);
                second.Tick(tick, 1);
                for (int i = 1; i < Count; i++)
                {
                    Verify(first, i, 1, Drum(i));
                    Verify(second, i, 1, Drum(i));
                    Assert.AreEqual(shapes + i - 1, first.Value->Bodies[i].Shape);
                    Assert.AreEqual(first.Value->Bodies[i].Shape, second.Value->Bodies[i].Shape);
                }
                if (tick == 6) materials = first.Value->Materials.Length;
                Assert.AreEqual(materials, first.Value->Materials.Length);
                Assert.AreEqual(shapes + Count - 1, first.Value->Shapes.Shapes.Length);
                Assert.AreEqual(first.Value->Digest(), second.Value->Digest());
            }
            first.Tick(10, 0);
            Verify(first, 1, 0, Definition(1, 0));
        }

        [Test]
        public void AddedRemovedAndInvalidSlotsFallBackWithoutLosingTheOriginal()
        {
            using var session = new Session();
            session.Spawn(false, true);
            session.Tick(1, 1);
            var e = session.Actor(1);
            session.Entities.GetBuffer<PyTimelinePreset>(e).Add(new PyTimelinePreset { Definition = Drum(1) });
            session.Tick(6, 3);
            Verify(session, 1, 3, Drum(1));
            session.Entities.GetBuffer<PyTimelinePreset>(e).RemoveAt(2);
            session.Tick(7, 3);
            Verify(session, 1, 0, Definition(1, 0), true);
            session.Entities.GetBuffer<PyTimelinePreset>(e).ElementAt(0).Definition.Material.Response = (CollisionResponse)99;
            session.Tick(8, 1);
            Verify(session, 1, 0, Definition(1, 0), true);
            session.Entities.GetBuffer<PyTimelinePreset>(e).ElementAt(0).Definition = Drum(1);
            session.Tick(9, 1);
            Verify(session, 1, 1, Drum(1));
            session.Tick(10, 0);
            Verify(session, 1, 0, Definition(1, 0));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SpawnOrderStabilizesCaptureAndPresetIdsAcrossArchetypesAndReactivation(bool presets)
        {
            using var first = new Session();
            using var second = new Session();
            first.Spawn(false, presets);
            second.Spawn(true, presets);
            Assert.AreEqual(first.Value->Digest(), second.Value->Digest(), "Before options");
            int tick = 0;
            foreach (int selection in new[] { 1, 2, 0, 1, 2, 0 })
            {
                tick++;
                first.Tick(tick, selection);
                second.Tick(tick, selection);
                for (int i = 0; i < Count; i++)
                {
                    string at = $"Tick {tick}, actor {i}";
                    bool enabled = tick != 4 || i % 2 != 0;
                    Assert.AreEqual(enabled, first.Entities.HasComponent<PyBody>(first.Actor(i)), at);
                    Assert.AreEqual(enabled, second.Entities.HasComponent<PyBody>(second.Actor(i)), at);
                    if (!enabled) continue;
                    int id = first.Entities.GetComponentData<PyBody>(first.Actor(i)).Id;
                    Assert.AreEqual(id, second.Entities.GetComponentData<PyBody>(second.Actor(i)).Id, at);
                    var a = first.Value->Bodies[id];
                    var b = second.Value->Bodies[id];
                    Assert.AreEqual(a.Shape, b.Shape, at);
                    Assert.AreEqual(a.Material, b.Material, at);
                    int slot = presets && i != 0 ? selection : 0;
                    var expected = Definition(i, slot);
                    if (slot == 0) expected.Material.Response = (CollisionResponse)selection;
                    Assert.AreEqual(expected.Size.x, first.Value->Shapes[a.Shape].Radius, at);
                    Assert.AreEqual(expected.Filter, a.BaseFilter, at);
                    Assert.AreEqual(expected.Material, first.Value->Materials[a.Material], at);
                    Assert.AreEqual(slot, first.Entities.GetComponentData<PyTimelineBinding>(first.Actor(i)).ActiveShape, at);
                    Assert.AreEqual(slot, second.Entities.GetComponentData<PyTimelineBinding>(second.Actor(i)).ActiveShape, at);
                }
                Assert.AreEqual(first.Value->Digest(), second.Value->Digest(), $"Tick {tick}");
            }
        }
    }
}
