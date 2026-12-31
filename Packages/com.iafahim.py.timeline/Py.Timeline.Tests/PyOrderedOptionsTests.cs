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

            public void SpawnOnly(int tick)
            {
                ecs.SetTime(new global::Unity.Core.TimeData(tick / 60d, 1f / 60f));
                spawn.Update(ecs.Unmanaged);
                Entities.CompleteAllTrackedJobs();
            }

            public void ApplyOptionsAndStep()
            {
                options.Update(ecs.Unmanaged);
                step.Update(ecs.Unmanaged);
                Entities.CompleteAllTrackedJobs();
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

        static readonly Options NonShapeOptions = new Options
        {
            Channels = BodyChannel.Gravity | BodyChannel.Damping | BodyChannel.Response | BodyChannel.Layers,
            Gravity = .25f, Linear = .5f, Angular = .75f,
            Response = CollisionResponse.None, Layers = 1
        };

        static PyBodyDefinition WithNonShapeOptions(int actor, PyBodyDefinition original)
        {
            original.GravityFactor = NonShapeOptions.Gravity;
            original.LinearDamping = NonShapeOptions.Linear;
            original.AngularDamping = NonShapeOptions.Angular;
            original.Material.Response = NonShapeOptions.Response;
            original.Filter = Definition(actor, 1).Filter;
            return original;
        }

        static BodyFlags AuthoredReports(in PyBodyDefinition definition)
        {
            var flags = (BodyFlags)0;
            if (definition.Material.Response == CollisionResponse.CollideRaiseEvents) flags |= BodyFlags.ReportContacts;
            if (definition.ReportTriggers != 0 || definition.Material.Response == CollisionResponse.RaiseTriggerEvents)
                flags |= BodyFlags.ReportTriggers;
            return flags;
        }

        static void AssertNativeBody(Session session, int id, int shapeId, in PyBodyDefinition expected, BodyFlags? reporting = null)
        {
            var body = session.Value->Bodies[id];
            Assert.IsTrue(body.IsAlive);
            Assert.AreEqual(shapeId, body.Shape, "Native shape identity");
            var shape = session.Value->Shapes[shapeId];
            Assert.AreEqual(ShapeType.Sphere, shape.Type);
            Assert.AreEqual(expected.Size.x, shape.Radius);
            Assert.AreEqual(expected.Center, shape.A);
            var motion = session.Value->MotionRef(id);
            Assert.AreEqual(expected.GravityFactor, motion.GravityFactor, "Authored gravity");
            Assert.AreEqual(expected.LinearDamping, motion.LinearDamping, "Authored linear damping");
            Assert.AreEqual(expected.AngularDamping, motion.AngularDamping, "Authored angular damping");
            Assert.AreEqual(expected.Material, session.Value->Materials[body.Material], "Authored material");
            Assert.AreEqual(expected.Filter, body.BaseFilter, "Authored filter");
            Assert.AreEqual(reporting ?? AuthoredReports(expected),
                body.Flags & (BodyFlags.ReportContacts | BodyFlags.ReportTriggers), "Authored reporting");
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void RecycledBodyCapturesItsNewAuthoredOptionsWithoutReloadingPresets(bool allDormant, bool edit)
        {
            using var session = new Session();
            session.Spawn(false, true);
            var entities = session.Entities;
            var target = session.Actor(1);
            var neighbor = session.Actor(2);
            var baseline = Definition(1, 0);
            var neighborBaseline = Definition(2, 0);
            var command = new BodyOptions { Value = NonShapeOptions };
            int tick = 1;
            int targetId = entities.GetComponentData<PyBody>(target).Id;
            int targetShape = session.Value->Bodies[targetId].Shape;
            int neighborId = entities.GetComponentData<PyBody>(neighbor).Id;
            int neighborShape = session.Value->Bodies[neighborId].Shape;
            Assert.AreNotEqual(targetId, neighborId);

            // First real options update prepares every preset and the original body snapshot.
            session.SpawnOnly(tick++);
            session.ApplyOptionsAndStep();
            int shapes = session.Value->Shapes.Shapes.Length;
            var targetPresets = new PyTimelinePreset[2];
            var neighborPresets = new PyTimelinePreset[2];
            for (int i = 0; i < 2; i++)
            {
                targetPresets[i] = entities.GetBuffer<PyTimelinePreset>(target, true)[i];
                neighborPresets[i] = entities.GetBuffer<PyTimelinePreset>(neighbor, true)[i];
            }

            for (int cycle = 0; cycle < 4; cycle++)
            {
                entities.SetComponentData(target, command);
                entities.SetComponentData(neighbor, command);
                session.SpawnOnly(tick++);
                session.ApplyOptionsAndStep();
                AssertNativeBody(session, targetId, targetShape, WithNonShapeOptions(1, baseline), AuthoredReports(baseline));
                AssertNativeBody(session, neighborId, neighborShape, WithNonShapeOptions(2, neighborBaseline), AuthoredReports(neighborBaseline));
                Assert.AreEqual(NonShapeOptions.Channels, entities.GetComponentData<PyTimelineBinding>(target).Commands.Active);

                for (int actor = 0; actor < Count; actor++)
                    if (allDormant || actor == 1) entities.SetEnabled(session.Actor(actor), false);
                session.SpawnOnly(tick++);
                for (int actor = 0; actor < Count; actor++)
                {
                    var e = session.Actor(actor);
                    Assert.AreEqual(!allDormant && actor != 1, entities.HasComponent<PyBody>(e));
                    Assert.IsTrue(entities.HasComponent<PyBodyDefinition>(e));
                    Assert.IsTrue(entities.HasComponent<PyTimelineBinding>(e));
                }
                Assert.IsFalse(session.Value->Bodies[targetId].IsAlive);
                if (!allDormant) entities.SetComponentData(neighbor, command);
                session.ApplyOptionsAndStep(); // A complete real options update with target lacking PyBody.
                if (!allDormant) AssertNativeBody(session, neighborId, neighborShape, WithNonShapeOptions(2, neighborBaseline), AuthoredReports(neighborBaseline));
                TestContext.WriteLine($"Dormant options: cycle={cycle}, allDormant={allDormant}, edited={edit}, absent id={targetId}, shape={targetShape}");

                if (edit)
                {
                    baseline.GravityFactor = 1f + cycle * .25f;
                    baseline.LinearDamping = .125f + cycle * .0625f;
                    baseline.AngularDamping = .375f + cycle * .0625f;
                    baseline.Material.Friction = .125f + cycle * .03125f;
                    baseline.Material.CustomTags = (byte)(91 + cycle);
                    baseline.Material.Response = CollisionResponse.CollideRaiseEvents;
                    baseline.Filter = new Filter(0x80000000u >> cycle, 0x40u, -3 - cycle);
                    baseline.ReportTriggers = 1;
                }
                entities.SetComponentData(target, baseline);
                for (int actor = 0; actor < Count; actor++)
                    if (allDormant || actor == 1) entities.SetEnabled(session.Actor(actor), true);
                session.SpawnOnly(tick++);
                int actualId = entities.GetComponentData<PyBody>(target).Id;
                int actualShape = session.Value->Bodies[actualId].Shape;
                TestContext.WriteLine($"Resumed options: cycle={cycle}, id {targetId} -> {actualId}, shape {targetShape} -> {actualShape}");
                Assert.AreEqual(targetId, actualId, "Actual numerical body slot reused");
                Assert.AreEqual(targetShape, actualShape, "Actual suspended shape slot reused");
                Assert.AreEqual(neighborId, entities.GetComponentData<PyBody>(neighbor).Id);
                AssertNativeBody(session, actualId, actualShape, baseline); // Real spawn verified before timeline evaluation.

                entities.SetComponentData(target, default(BodyOptions));
                entities.SetComponentData(neighbor, command);
                session.ApplyOptionsAndStep();
                AssertNativeBody(session, actualId, actualShape, baseline); // Old owner is not restored onto this body.
                AssertNativeBody(session, neighborId, neighborShape, WithNonShapeOptions(2, neighborBaseline), AuthoredReports(neighborBaseline));
                var binding = entities.GetComponentData<PyTimelineBinding>(target);
                Assert.IsTrue(binding.Initialized);
                Assert.AreEqual(actualId, binding.Body);
                Assert.AreEqual(actualShape, binding.Commands.Original.Shape);
                Assert.AreEqual((BodyChannel)0, binding.Commands.Active);
                Assert.AreEqual(0, binding.ActiveShape);
                Assert.IsFalse(binding.InvalidPreset);
                for (int i = 0; i < 2; i++)
                {
                    Assert.AreEqual(targetPresets[i], entities.GetBuffer<PyTimelinePreset>(target, true)[i], "Preserve own preset");
                    Assert.AreEqual(neighborPresets[i], entities.GetBuffer<PyTimelinePreset>(neighbor, true)[i], "Preserve neighbor preset");
                }
                Assert.AreEqual(shapes, session.Value->Shapes.Shapes.Length, "No duplicate shapes after reactivation");
                Assert.AreEqual(baseline, entities.GetComponentData<PyBodyDefinition>(target), "Authored definition unchanged by timeline");
            }

            // Prove the live neighbor's own baseline can still be restored.
            entities.SetComponentData(neighbor, default(BodyOptions));
            session.SpawnOnly(tick);
            session.ApplyOptionsAndStep();
            AssertNativeBody(session, neighborId, neighborShape, neighborBaseline);
            AssertNativeBody(session, targetId, targetShape, baseline);
            Assert.AreEqual(shapes, session.Value->Shapes.Shapes.Length);
        }

        [TestCase(1)]
        [TestCase(2)]
        public void BodyReusedBeforeTheNextOptionsUpdateKeepsItsOwnSettings(int reuses)
        {
            using var session = new Session();
            session.Spawn(false, true);
            var entities = session.Entities;
            var target = session.Actor(1);
            var neighbor = session.Actor(2);
            var baseline = Definition(1, 0);
            var neighborBaseline = Definition(2, 0);
            var command = new BodyOptions { Value = NonShapeOptions };
            int body = entities.GetComponentData<PyBody>(target).Id;
            int shape = session.Value->Bodies[body].Shape;
            int neighborBody = entities.GetComponentData<PyBody>(neighbor).Id;
            int neighborShape = session.Value->Bodies[neighborBody].Shape;
            int tick = 1;
            for (int cycle = 0; cycle < 3; cycle++)
            {
                entities.SetComponentData(target, command);
                entities.SetComponentData(neighbor, command);
                session.SpawnOnly(tick++);
                session.ApplyOptionsAndStep();
                AssertNativeBody(session, body, shape, WithNonShapeOptions(1, baseline), AuthoredReports(baseline));
                var before = entities.GetComponentData<PyTimelineBinding>(neighbor);

                for (int reuse = 0; reuse < reuses; reuse++)
                {
                    entities.SetEnabled(target, false);
                    session.SpawnOnly(tick);
                    baseline.GravityFactor = 1f + cycle * .25f + reuse * .125f;
                    baseline.LinearDamping = .125f + cycle * .0625f + reuse * .03125f;
                    baseline.AngularDamping = .375f + cycle * .0625f;
                    baseline.Material.Friction = .125f + cycle * .03125f + reuse * .015625f;
                    baseline.Material.Response = CollisionResponse.CollideRaiseEvents;
                    baseline.Filter = new Filter(0x80000000u >> cycle, 0x40u, -3 - cycle);
                    entities.SetComponentData(target, baseline);
                    entities.SetEnabled(target, true);
                    session.SpawnOnly(tick);
                }
                tick++;
                Assert.AreEqual(body, entities.GetComponentData<PyBody>(target).Id, "Same body id");
                Assert.AreEqual(shape, session.Value->Bodies[body].Shape, "Same shape id");

                entities.SetComponentData(target, default(BodyOptions));
                entities.SetComponentData(neighbor, command);
                session.ApplyOptionsAndStep();
                AssertNativeBody(session, body, shape, baseline);
                AssertNativeBody(session, neighborBody, neighborShape, WithNonShapeOptions(2, neighborBaseline), AuthoredReports(neighborBaseline));
                Assert.AreEqual(before.Commands.Original, entities.GetComponentData<PyTimelineBinding>(neighbor).Commands.Original);

                entities.SetComponentData(target, command);
                entities.SetComponentData(neighbor, command);
                session.SpawnOnly(tick++);
                session.ApplyOptionsAndStep();
                AssertNativeBody(session, body, shape, WithNonShapeOptions(1, baseline), AuthoredReports(baseline));
                entities.SetComponentData(target, default(BodyOptions));
                entities.SetComponentData(neighbor, command);
                session.SpawnOnly(tick++);
                session.ApplyOptionsAndStep();
                AssertNativeBody(session, body, shape, baseline);
            }
            entities.SetComponentData(neighbor, default(BodyOptions));
            session.SpawnOnly(tick);
            session.ApplyOptionsAndStep();
            AssertNativeBody(session, neighborBody, neighborShape, neighborBaseline);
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
