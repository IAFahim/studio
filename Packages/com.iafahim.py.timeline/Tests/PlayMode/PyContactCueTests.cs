using NUnit.Framework;
using Py.Unity;
using Tl;
using Tl.Unity;
using global::Unity.Collections;
using global::Unity.Entities;
using EcsWorld = global::Unity.Entities.World;

namespace Py.Timeline
{
    public sealed unsafe class PyContactCueTests
    {
        static TlTimeline Timeline => new TlTimeline { Asset = new TlAssetId(31, 9, 17, 81) };

        EcsWorld ecs;
        EntityManager entities;
        PyWorld py;
        Entity holder;
        SystemHandle spawn;
        SystemHandle report;
        SystemHandle physics;
        SystemHandle dispatch;

        [SetUp]
        public void Create()
        {
            ecs = new EcsWorld("Py contact timeline");
            entities = ecs.EntityManager;
            py = PyWorld.Create(16, 1);
            py.Value->Gravity = V3.Zero;
            holder = entities.CreateEntity();
            entities.AddComponentData(holder, py);
            spawn = ecs.CreateSystem<PyBodySpawnSystem>();
            report = ecs.CreateSystem<PyContactCueReportSystem>();
            physics = ecs.CreateSystem<PyStepSystem>();
            dispatch = ecs.CreateSystem<PyContactCueSystem>();
        }

        [TearDown]
        public void Release()
        {
            ecs.Dispose();
            py.Dispose();
        }

        Entity Body(float x, uint layers, PyBodyMode mode, bool sensor = false)
        {
            var entity = entities.CreateEntity();
            var material = Material.Default;
            if (sensor) material.Response = CollisionResponse.RaiseTriggerEvents;
            entities.AddComponentData(entity, new PyBodyDefinition
            {
                Mode = mode,
                Shape = mode == PyBodyMode.Static ? PyShapeKind.Box : PyShapeKind.Sphere,
                Size = new V3(mode == PyBodyMode.Static ? 1.5f : 0.2f),
                Pose = new Pose(Q.Identity, new V3(x, 0, 0)),
                Filter = new Filter(layers, uint.MaxValue),
                Mass = 1,
                Material = material
            });
            entities.AddBuffer<TimelineRequest>(entity);
            return entity;
        }

        void Rule(Entity source, ContactPolicy policy, Entity target = default, Entity required = default)
        {
            if (!entities.HasBuffer<PyContactCue>(source)) entities.AddBuffer<PyContactCue>(source);
            entities.GetBuffer<PyContactCue>(source).Add(new PyContactCue
            {
                Timeline = Timeline,
                Target = target,
                OnlyOther = required,
                Policy = policy
            });
        }

        void Tick()
        {
            spawn.Update(ecs.Unmanaged);
            report.Update(ecs.Unmanaged);
            physics.Update(ecs.Unmanaged);
            dispatch.Update(ecs.Unmanaged);
            entities.CompleteAllTrackedJobs();
        }

        int Id(Entity entity) => entities.GetComponentData<PyBody>(entity).Id;
        DynamicBuffer<TimelineRequest> Requests(Entity entity) => entities.GetBuffer<TimelineRequest>(entity);

        [Test]
        public void OneRequestPerRuleAndTargetCarriesTheAssetUntilTheNextResolve()
        {
            var zone = Body(0, 1, PyBodyMode.Static, true);
            var left = Body(-0.7f, 2, PyBodyMode.Dynamic);
            var right = Body(0.7f, 4, PyBodyMode.Dynamic);
            var target = entities.CreateEntity(typeof(TimelineRequest));
            var policy = ContactPolicy.TriggerEnter;
            Rule(zone, policy);
            policy.Receiver = PyContactReceiver.Other;
            policy.InstanceKey = 37;
            Rule(zone, policy);
            policy.Receiver = PyContactReceiver.Target;
            Rule(zone, policy, target);
            Tick();

            Assert.AreEqual(2, py.Value->Events.Length);
            Assert.AreEqual(1, Requests(zone).Length);
            Assert.AreEqual(1, Requests(left).Length);
            Assert.AreEqual(1, Requests(right).Length);
            Assert.AreEqual(1, Requests(target).Length);
            var request = Requests(target)[0];
            Assert.AreEqual(Timeline.Asset.ToHash128(), request.Asset);
            Assert.AreEqual(0, request.Timeline);
            Assert.AreEqual(0, request.At);
            Assert.AreEqual(37, request.InstanceKey);
            Assert.AreEqual(RequestOp.Start, request.Op);

            using var ids = new NativeHashMap<Hash128, ushort>(1, Allocator.Persistent);
            ids.TryAdd(request.Asset, 8);
            var index = entities.CreateEntity();
            entities.AddComponentData(index, new TlLibraryIndex { Ids = ids });
            var resolve = ecs.CreateSystem<TlRequestResolveSystem>();
            resolve.Update(ecs.Unmanaged);
            entities.CompleteAllTrackedJobs();
            Assert.AreEqual(8, Requests(target)[0].Timeline);
            Assert.IsFalse(Requests(target)[0].Asset.IsValid);
            entities.DestroyEntity(index);
            Tick();
            Assert.AreEqual(1, Requests(target).Length);
        }

        [Test]
        public void OtherBodyAndLayerMustBothMatchOnStayAndExit()
        {
            var zone = Body(0, 1, PyBodyMode.Static, true);
            var left = Body(-0.7f, 2, PyBodyMode.Dynamic);
            var right = Body(0.7f, 4, PyBodyMode.Dynamic);
            var policy = ContactPolicy.TriggerEnter;
            policy.Receiver = PyContactReceiver.Other;
            policy.OtherLayers = 2;
            policy.When = PyContactMoment.Stay | PyContactMoment.Exit;
            policy.RequireOther = true;
            Rule(zone, policy, required: left);
            Rule(zone, policy, required: right);
            Tick();
            Assert.AreEqual(0, Requests(left).Length);
            Tick();
            Assert.AreEqual(1, Requests(left).Length);
            Assert.AreEqual(0, Requests(right).Length);
            py.Value->BodyRef(Id(left)).Pose = new Pose(Q.Identity, new V3(-6, 0, 0));
            Tick();
            Assert.AreEqual(2, Requests(left).Length);
            Assert.AreEqual(0, Requests(right).Length);
            Tick();
            Assert.AreEqual(2, Requests(left).Length);
        }

        [Test]
        public void SignalsReportEveryPairInRuleOrderAndReuseTheirBuffer()
        {
            var zone = Body(0, 1, PyBodyMode.Static, true);
            var left = Body(-0.7f, 2, PyBodyMode.Dynamic);
            var right = Body(0.7f, 4, PyBodyMode.Dynamic);
            entities.RemoveComponent<TimelineRequest>(zone);
            entities.AddBuffer<PyContactSignal>(zone);
            var policy = ContactPolicy.TriggerEnter;
            policy.Action = PyContactAction.Signal;
            policy.When |= PyContactMoment.Stay;
            for (int i = 0; i < 3; i++)
            {
                policy.SignalId = 10 + i;
                Rule(zone, policy);
            }
            Tick();
            var rows = entities.GetBuffer<PyContactSignal>(zone);
            Assert.AreEqual(6, rows.Length);
            Assert.AreEqual(2, py.Value->Events.Length);
            CollectionAssert.AreEquivalent(new[] { Id(left), Id(right) }, new[] { rows[0].Value.Other, rows[3].Value.Other });
            int capacity = rows.Capacity;
            for (int i = 0; i < rows.Length; i++)
            {
                var signal = rows[i].Value;
                Assert.AreEqual(1, signal.Tick);
                Assert.AreEqual(10 + i % 3, signal.Id);
                Assert.AreEqual(i % 3, signal.Rule);
                Assert.AreEqual(Id(zone), signal.Source);
                var hit = py.Value->Events[i / 3];
                Assert.AreEqual(hit.BodyA == signal.Source ? hit.BodyB : hit.BodyA, signal.Other);
                Assert.AreEqual(PyContactMoment.Enter, signal.When);
            }
            Tick();
            rows = entities.GetBuffer<PyContactSignal>(zone);
            Assert.AreEqual(6, rows.Length);
            Assert.AreEqual(capacity, rows.Capacity);
            Assert.AreEqual(PyContactMoment.Stay, rows[0].Value.When);
            py.Value->BodyRef(Id(left)).Pose = new Pose(Q.Identity, new V3(-6, 0, 0));
            py.Value->BodyRef(Id(right)).Pose = new Pose(Q.Identity, new V3(6, 0, 0));
            Tick();
            Assert.AreEqual(0, entities.GetBuffer<PyContactSignal>(zone).Length);
            Assert.AreEqual(0, Requests(left).Length + Requests(right).Length);
        }

        [Test]
        public void StartAndStopRespectRuleOrderAndDeduplicateSharedTargets()
        {
            var zone = Body(0, 1, PyBodyMode.Static, true);
            Body(-0.7f, 2, PyBodyMode.Dynamic);
            Body(0.7f, 4, PyBodyMode.Dynamic);
            var target = entities.CreateEntity(typeof(TimelineRequest));
            var policy = ContactPolicy.TriggerEnter;
            policy.Receiver = PyContactReceiver.Target;
            Rule(zone, policy, target);
            policy.Action = PyContactAction.Stop;
            Rule(zone, policy, target);
            Tick();
            var commands = Requests(target);
            Assert.AreEqual(2, commands.Length);
            Assert.AreEqual(RequestOp.Start, commands[0].Op);
            Assert.AreEqual(RequestOp.Stop, commands[1].Op);
            Assert.AreEqual(Timeline.Asset.ToHash128(), commands[1].Asset);
        }

        [Test]
        public void SolidContactsOnlyReachTheCollisionRuleOnTheMovingBody()
        {
            Body(0, 1, PyBodyMode.Static);
            var mover = Body(1.6f, 2, PyBodyMode.Dynamic);
            Rule(mover, ContactPolicy.TriggerEnter);
            var policy = ContactPolicy.TriggerEnter;
            policy.Contacts = PyContactType.Collision;
            policy.InstanceKey = 44;
            Rule(mover, policy);
            Tick();
            Assert.AreEqual(1, Requests(mover).Length);
            Assert.AreEqual(44, Requests(mover)[0].InstanceKey);
        }

        [Test]
        public void KinematicBodiesCanEnterStaticSensors()
        {
            var zone = Body(0, 1, PyBodyMode.Static, true);
            var mover = Body(0.5f, 2, PyBodyMode.Kinematic);
            Rule(zone, ContactPolicy.TriggerEnter);
            Tick();
            Assert.IsTrue((py.Value->BodyRef(Id(mover)).Flags & BodyFlags.ReportTriggers) != 0);
            Assert.AreEqual(1, Requests(zone).Length);
        }

        [TestCase(0.5f, 1)]
        [TestCase(6f, 0)]
        public void RecycledPyBodyCannotDeliverThePreviousOccupantsExitOrStay(float x, int expected)
        {
            var zone = Body(0, 1, PyBodyMode.Static, true);
            var mover = Body(0.5f, 2, PyBodyMode.Dynamic);
            var policy = ContactPolicy.TriggerEnter;
            policy.Receiver = PyContactReceiver.Other;
            policy.InstanceKey = 1;
            Rule(zone, policy);
            policy.When = PyContactMoment.Exit | PyContactMoment.Stay;
            policy.InstanceKey = 2;
            Rule(zone, policy);
            Tick();
            int id = Id(mover);
            entities.DestroyEntity(mover);
            var replacement = Body(x, 2, PyBodyMode.Dynamic);
            Tick();
            Assert.AreEqual(id, Id(replacement));
            Assert.AreEqual(expected, Requests(replacement).Length);
            if (expected != 0) Assert.AreEqual(1, Requests(replacement)[0].InstanceKey);
        }

        [TestCase(PyContactAction.Start)]
        [TestCase(PyContactAction.Stop)]
        public void TriggerBecomingSolidReportsBothTransitionsAndOneActionPerOther(PyContactAction action)
        {
            var zone = Body(0, 1, PyBodyMode.Static, true);
            var mover = Body(1.6f, 2, PyBodyMode.Dynamic);
            var policy = ContactPolicy.TriggerEnter;
            policy.When |= PyContactMoment.Exit;
            policy.Contacts |= PyContactType.Collision;
            policy.Receiver = PyContactReceiver.Other;
            policy.Action = action;
            Rule(zone, policy);
            entities.AddBuffer<PyContactSignal>(zone);
            policy.Receiver = PyContactReceiver.Self;
            policy.Action = PyContactAction.Signal;
            policy.SignalId = 17;
            Rule(zone, policy);
            Tick();
            Assert.AreEqual(1, Requests(mover).Length);
            Requests(mover).Clear();
            var sensor = py.Value->Bodies[Id(zone)];
            var solid = py.Value->Bodies[Id(mover)];
            Assert.IsTrue(py.Value->TrySetCollider(Id(zone), sensor.Shape, solid.Material, sensor.Filter));
            Tick();
            Assert.AreEqual(1, Requests(mover).Length);
            Assert.AreEqual(action == PyContactAction.Start ? RequestOp.Start : RequestOp.Stop, Requests(mover)[0].Op);
            var signals = entities.GetBuffer<PyContactSignal>(zone);
            Assert.AreEqual(2, signals.Length);
            Assert.AreEqual(PyContactMoment.Exit, signals[0].Value.When);
            Assert.AreEqual(PyContactType.Trigger, signals[0].Value.Type);
            Assert.AreEqual(PyContactMoment.Enter, signals[1].Value.When);
            Assert.AreEqual(PyContactType.Collision, signals[1].Value.Type);
        }

        [Test]
        public void DisabledDestroyedAndUnrelatedTargetsDoNotReceiveRequests()
        {
            var zone = Body(0, 1, PyBodyMode.Static, true);
            Body(0.5f, 2, PyBodyMode.Dynamic);
            var target = entities.CreateEntity(typeof(TimelineRequest));
            var policy = ContactPolicy.TriggerEnter;
            policy.When |= PyContactMoment.Stay;
            policy.Receiver = PyContactReceiver.Target;
            Rule(zone, policy, target);
            entities.SetEnabled(target, false);
            Tick();
            Assert.AreEqual(0, Requests(target).Length);
            entities.SetEnabled(target, true);
            Tick();
            Assert.AreEqual(1, Requests(target).Length);
            entities.DestroyEntity(target);
            var unrelated = entities.CreateEntity(typeof(TimelineRequest));
            Tick();
            Assert.AreEqual(0, Requests(unrelated).Length);
        }

        [Test]
        public void ConflictingAndMissingWorldsNeverDispatchAnOldEvent()
        {
            var zone = Body(0, 1, PyBodyMode.Static, true);
            Body(0.5f, 2, PyBodyMode.Dynamic);
            Rule(zone, ContactPolicy.TriggerEnter);
            Tick();
            Requests(zone).Clear();
            var duplicate = entities.CreateEntity();
            entities.AddComponentData(duplicate, py);
            Tick();
            Assert.AreEqual(0, Requests(zone).Length);
            entities.DestroyEntity(duplicate);
            entities.DestroyEntity(holder);
            py.Dispose();
            Tick();
            Assert.AreEqual(0, Requests(zone).Length);
        }
    }
}
