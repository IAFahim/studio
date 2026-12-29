using System;
using Py.Unity;
using Tl;
using UnityEngine;
using UnityEngine.Timeline;
using global::Unity.Entities;

namespace Py.Timeline
{
    [InternalBufferCapacity(1)]
    public struct PyContactCue : IBufferElementData
    {
        public TlTimeline Timeline;
        public Entity OnlyOther;
        public Entity Target;
        public ContactPolicy Policy;
        internal int SentTo;
    }

    [InternalBufferCapacity(4)]
    public struct PyContactSignal : IBufferElementData
    {
        public ContactSignal Value;
    }

    [Serializable]
    public sealed class PyContactCueRule
    {
        [Tooltip("Start or stop a Timeline next tick. Signal reports every matching pair on this actor at the completed physics tick.")]
        public PyContactAction Action;
        [Tooltip("Use a positive gameplay ID for Signal, or zero for Timeline actions.")]
        [Min(0)] public int SignalId;
        [Tooltip("For Start and Stop, assign the receiver's Timeline. Stop ends all its instances. Leave empty for Signal.")]
        public TimelineAsset Timeline;
        [Tooltip("Stay repeats the action on every matching fixed step.")]
        public PyContactMoment When = PyContactMoment.Enter;
        [Tooltip("Filter for trigger volumes, solid contacts or both.")]
        public PyContactType Contacts = PyContactType.Trigger;
        [Tooltip("The other Py body must belong to at least one of these layers.")]
        public LayerMask OtherLayers = -1;
        [Tooltip("Optional specific other body in the same SubScene. Leave empty to accept any matching body.")]
        public GameObject OnlyOther;
        [Tooltip("Timeline actions run once per receiver per fixed step. For Signal keep Self and read the signal on this actor.")]
        public PyContactReceiver Receiver;
        [Tooltip("For Target, assign the object with the receiving Tl Playable Director in the same SubScene.")]
        public GameObject Target;
        [Tooltip("Optional key for Start. Use zero for Stop and Signal.")]
        [Min(0)] public int InstanceKey;

        public string ActionProblem()
        {
            if (Action == PyContactAction.Signal)
            {
                if (SignalId <= 0) return "Assign a positive Signal Id.";
                if (Timeline || Receiver != PyContactReceiver.Self || Target || InstanceKey != 0)
                    return "Signal uses Self. Clear Timeline, Target and Instance Key.";
                return null;
            }
            if (Action != PyContactAction.Start && Action != PyContactAction.Stop) return "Choose Start, Stop or Signal.";
            if (!Timeline) return "Assign a Timeline to start or stop.";
            if (SignalId != 0) return "Clear Signal Id for Timeline actions.";
            if (InstanceKey < 0 || (Action == PyContactAction.Stop && InstanceKey != 0))
                return "Use a nonnegative Instance Key for Start and zero for Stop.";
            if (Receiver == PyContactReceiver.Target && !Target) return "Assign the Target that receives this Timeline.";
            if ((byte)Receiver > (byte)PyContactReceiver.Target) return "Choose a valid Timeline receiver.";
            return null;
        }
    }

    [DisallowMultipleComponent]
    [AddComponentMenu("py/Contact Timeline")]
    public sealed class PyContactCueAuthoring : MonoBehaviour
    {
        [Tooltip("Optional Py body asset to create a trigger volume. Leave empty on a GameObject with its own Py body, character or car.")]
        public PyBodyAsset Sensor;
        [Tooltip("One Timeline action per rule and receiver each fixed step. Signal records each matching pair. Reporting stays enabled for the lifetime of the Py body.")]
        public PyContactCueRule[] Rules = { new PyContactCueRule() };

        public string Problem()
        {
            if (Rules == null || Rules.Length == 0) return "Add a rule to Contact Timeline.";
            for (int i = 0; i < Rules.Length; i++)
            {
                var rule = Rules[i];
                string problem = rule == null ? "Add a rule or remove the empty slot." : rule.ActionProblem();
                if (problem == null && ((uint)rule.When - 1u >= 7u || (uint)rule.Contacts - 1u >= 3u || rule.OtherLayers.value == 0))
                    problem = "Select a contact moment, contact type and at least one other layer.";
                if (problem == null && rule.OnlyOther == gameObject) problem = "Only Other must be a different body.";
                if (problem != null) return $"Rule {i + 1} — {problem}";
            }
            return null;
        }

        void OnDrawGizmosSelected()
        {
            if (!Sensor) return;
            var t = transform;
            PyGizmos.Body(Sensor.ToDefinition(t.position, t.rotation, t.lossyScale), t.position, t.rotation);
        }

        public sealed class CueBaker : Baker<PyContactCueAuthoring>
        {
            public override void Bake(PyContactCueAuthoring source)
            {
                var sensor = DependsOn(source.Sensor);
                bool hasBody = GetComponent<PyBodyAuthoring>() || GetComponent<PyVehicleAuthoring>() || GetComponent<PyCharacterAuthoring>();
                if ((sensor != null) == hasBody)
                {
                    Debug.LogError("Contact Timeline needs either a Sensor asset or an existing Py body, vehicle or character. Choose one.", source);
                    return;
                }

                string problem = source.Problem();
                if (problem != null)
                {
                    Debug.LogError(source.name + ". " + problem, source);
                    return;
                }

                var entity = GetEntity(sensor != null && sensor.Mode != PyBodyMode.Static
                    ? TransformUsageFlags.Dynamic | TransformUsageFlags.WorldSpace : TransformUsageFlags.None);
                if (sensor)
                {
                    var t = GetComponent<Transform>();
                    var definition = sensor.ToDefinition(t.position, t.rotation, t.lossyScale);
                    definition.Material.Response = CollisionResponse.RaiseTriggerEvents;
                    AddComponent(entity, definition);
                }

                var cues = new PyContactCue[source.Rules.Length];
                bool signals = false;
                for (int i = 0; i < source.Rules.Length; i++)
                {
                    var rule = source.Rules[i];
                    bool signal = rule.Action == PyContactAction.Signal;
                    signals |= signal;
                    cues[i] = new PyContactCue
                    {
                        Timeline = signal ? default : TlBaking.GetTimeline(this, rule.Timeline),
                        OnlyOther = rule.OnlyOther ? GetEntity(rule.OnlyOther, TransformUsageFlags.None) : Entity.Null,
                        Target = rule.Receiver == PyContactReceiver.Target ? GetEntity(rule.Target, TransformUsageFlags.None) : Entity.Null,
                        Policy = new ContactPolicy
                        {
                            Action = rule.Action,
                            SignalId = rule.SignalId,
                            RequireOther = rule.OnlyOther != null,
                            OtherLayers = (uint)rule.OtherLayers.value,
                            Receiver = rule.Receiver,
                            When = rule.When,
                            Contacts = rule.Contacts,
                            InstanceKey = (uint)Math.Max(0, rule.InstanceKey)
                        }
                    };
                }
                if (signals) AddBuffer<PyContactSignal>(entity);
                var buffer = AddBuffer<PyContactCue>(entity);
                foreach (var cue in cues) buffer.Add(cue);
            }
        }
    }
}
