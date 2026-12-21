using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Py.Unity;
using Tl.Unity;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace Py.Timeline
{
    public sealed class PyContactCueInspectorTests
    {
        readonly List<Object> created = new List<Object>();
        PyContactCueAuthoring cue;
        PyContactCueRule rule;
        PyBodyAsset mover;
        TimelineAsset timeline;
        PlayableDirector director;
        string Issues => string.Join("\n", PyContactCueInspector.Warnings(cue));

        T Keep<T>(T value) where T : Object
        {
            created.Add(value);
            return value;
        }

        [SetUp]
        public void SetUp()
        {
            var zone = Keep(new GameObject("Gate"));
            cue = zone.AddComponent<PyContactCueAuthoring>();
            cue.Sensor = Keep(ScriptableObject.CreateInstance<PyBodyAsset>());
            cue.Sensor.Mode = PyBodyMode.Static;
            rule = cue.Rules[0];
            rule.OnlyOther = Keep(new GameObject("Mover"));
            mover = Keep(ScriptableObject.CreateInstance<PyBodyAsset>());
            rule.OnlyOther.AddComponent<PyBodyAuthoring>().Body = mover;
            timeline = Keep(ScriptableObject.CreateInstance<TimelineAsset>());
            Keep(timeline.CreateTrack<TlTrack>(null, "Reaction"));
            rule.Timeline = timeline;
            director = zone.AddComponent<PlayableDirector>();
            director.playOnAwake = false;
            director.playableAsset = timeline;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in created.OfType<GameObject>()) Object.DestroyImmediate(go);
            for (int i = created.Count - 1; i >= 0; i--)
                if (created[i]) Object.DestroyImmediate(created[i]);
            created.Clear();
        }

        [Test]
        public void SensorForcesTriggerResponseAndSupportsKinematicMovers()
        {
            cue.Sensor.Response = CollisionResponse.None;
            mover.Mode = PyBodyMode.Kinematic;
            Assert.IsEmpty(Issues);
            rule.Contacts = PyContactType.Collision;
            StringAssert.Contains("Enable Trigger", Issues);
            Assert.AreEqual(CollisionResponse.None, cue.Sensor.Response);
        }

        [Test]
        public void ReportsMissingAndConflictingBodySources()
        {
            var body = cue.gameObject.AddComponent<PyBodyAuthoring>();
            StringAssert.Contains("exactly one", Issues);
            cue.Sensor = null;
            StringAssert.Contains("missing Py", Issues);
            Object.DestroyImmediate(body);
            StringAssert.Contains("exactly one", Issues);
        }

        [Test]
        public void RuleNumbersLocateMissingFieldsAndEmptyMasks()
        {
            cue.Rules = new[] { rule, new PyContactCueRule { When = 0, Contacts = 0, OtherLayers = 0 } };
            StringAssert.Contains("Rule 2 — Assign a Timeline", Issues);
            StringAssert.Contains("Rule 2 — Select Enter", Issues);
            StringAssert.Contains("Rule 2 — Select Trigger", Issues);
            StringAssert.Contains("Rule 2 — Select at least one layer", Issues);
            cue.Rules = new PyContactCueRule[0];
            StringAssert.Contains("Add a contact rule", Issues);
        }

        [Test]
        public void TargetNeedsARegisteredDirectorAndATlCue()
        {
            rule.Receiver = PyContactReceiver.Target;
            StringAssert.Contains("Assign the Target", Issues);
            rule.Target = Keep(new GameObject("Door"));
            StringAssert.Contains("Playable Director to Door", Issues);
            rule.Target.AddComponent<PlayableDirector>().playOnAwake = false;
            StringAssert.Contains("Register a Tl Timeline on Door", Issues);
            var also = rule.Target.AddComponent<TlAlsoPlays>();
            also.Timelines.Add(timeline);
            Assert.IsEmpty(Issues);
            also.Timelines.Clear();
            also.PlayOnAwake.Add(timeline);
            Assert.IsEmpty(Issues);
            rule.Timeline = Keep(ScriptableObject.CreateInstance<TimelineAsset>());
            StringAssert.Contains("Tl track or Tl marker", Issues);
        }

        [Test]
        public void OtherChecksOnlyKnownReceivers()
        {
            rule.Receiver = PyContactReceiver.Other;
            StringAssert.Contains("Playable Director to Mover", Issues);
            rule.OnlyOther = null;
            Assert.IsEmpty(Issues);
            rule.OnlyOther = cue.gameObject;
            StringAssert.Contains("different body", Issues);
        }

        [Test]
        public void SignalsNeedNoDirectorAndStopsNeedAReceiver()
        {
            rule.Action = PyContactAction.Signal;
            StringAssert.Contains("Signal Id", Issues);
            rule.SignalId = 7;
            StringAssert.Contains("Clear Timeline", Issues);
            rule.Timeline = null;
            Object.DestroyImmediate(director);
            Assert.IsEmpty(Issues);
            rule.Action = PyContactAction.Stop;
            rule.SignalId = 0;
            rule.Timeline = timeline;
            StringAssert.Contains("Playable Director", Issues);
            rule.InstanceKey = 3;
            StringAssert.Contains("Instance Key", Issues);
        }

        [Test]
        public void PlaybackAdvisoryCountsOnlyStartsAddressingTheSameReceiver()
        {
            const int slots = global::Tl.PlaybackTable.MaxSlots;
            cue.Rules = Enumerable.Repeat(rule, slots).ToArray();
            Assert.IsEmpty(Issues);
            var extra = new PyContactCueRule { Action = PyContactAction.Signal, SignalId = 1 };
            cue.Rules = cue.Rules.Concat(new[] { extra }).ToArray();
            Assert.IsEmpty(Issues);
            extra.SignalId = 0;
            extra.Timeline = timeline;
            extra.Action = PyContactAction.Stop;
            Assert.IsEmpty(Issues);
            extra.Action = PyContactAction.Start;
            extra.Receiver = PyContactReceiver.Other;
            Assert.IsEmpty(Issues);
            extra.Receiver = PyContactReceiver.Self;
            StringAssert.Contains($"{slots} simultaneous playbacks", Issues);
            rule.Receiver = extra.Receiver = PyContactReceiver.Other;
            StringAssert.Contains($"{slots} simultaneous playbacks", Issues);
        }

        [Test]
        public void PositiveGroupsBypassPairFiltersAndStillRespectCueLayers()
        {
            cue.Sensor.CollidesWith = 1;
            mover.BelongsTo = 2;
            StringAssert.Contains("filters block", Issues);
            cue.Sensor.GroupIndex = mover.GroupIndex = 42;
            Assert.IsEmpty(Issues);
            rule.OtherLayers = 1;
            StringAssert.Contains("Other Layers excludes", Issues);
            rule.OtherLayers = 2;
            cue.Sensor.CollidesWith = -1;
            cue.Sensor.GroupIndex = mover.GroupIndex = -42;
            StringAssert.Contains("filters block", Issues);
        }

        [Test]
        public void ChecksInitialContactResponsesAndMotion()
        {
            mover.Mode = PyBodyMode.Static;
            StringAssert.Contains("Two static bodies", Issues);
            var asset = cue.Sensor;
            cue.Sensor = null;
            cue.gameObject.AddComponent<PyBodyAuthoring>().Body = asset;
            mover.Mode = PyBodyMode.Kinematic;
            StringAssert.Contains("require a dynamic body", Issues);
            mover.Mode = PyBodyMode.Dynamic;
            StringAssert.Contains("Enable Collision", Issues);
            rule.Contacts = PyContactType.Collision;
            Assert.IsEmpty(Issues);
            mover.Response = CollisionResponse.None;
            StringAssert.Contains("Response is None", Issues);
        }
    }
}
