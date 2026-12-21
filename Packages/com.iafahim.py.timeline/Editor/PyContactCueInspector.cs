using System.Collections.Generic;
using System.Linq;
using Py.Unity;
using Tl.Unity;
using Tl.Unity.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace Py.Timeline
{
    [CustomEditor(typeof(PyContactCueAuthoring)), CanEditMultipleObjects]
    public sealed class PyContactCueInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.HelpBox(
                "Use a Sensor for a trigger volume, or attach this component to a Py body, vehicle or character. " +
                "Keep scene references in one SubScene. Assign the cue Timeline on each receiver’s Playable Director or Also Plays so Tl bakes its controls. " +
                "Start and Stop affect the next fixed step. Pair Enter with Start and Exit with Stop to apply a force while a body crosses a sensor. " +
                "Starting on Stay can fill the receiver’s playback slots. " +
                "Signal records every matching pair on this actor during the contact tick. Clear Timeline and use a positive Signal Id.",
                MessageType.Info);
            foreach (PyContactCueAuthoring source in targets)
                foreach (var warning in Warnings(source))
                    EditorGUILayout.HelpBox(targets.Length == 1 ? warning : source.name + " — " + warning, MessageType.Warning);
        }

        public static IEnumerable<string> Warnings(PyContactCueAuthoring source)
        {
            var body = ReadBody(source.gameObject);
            if (body.Error != null) yield return body.Error;
            if (source.Rules == null || source.Rules.Length == 0)
            {
                yield return "Add a contact rule.";
                yield break;
            }
            const int slots = global::Tl.PlaybackTable.MaxSlots;
            if (source.Rules.Length > slots && PeakStarts(source) > slots)
                yield return $"More than {slots} Start rules can target one receiver here. Tl supports {slots} simultaneous playbacks per receiver. Reduce overlapping starts.";
            for (int i = 0; i < source.Rules.Length; i++)
                foreach (var issue in CheckRule(source.gameObject, body, source.Rules[i]))
                    yield return $"Rule {i + 1} — {issue}";
        }

        static int PeakStarts(PyContactCueAuthoring source)
        {
            var counts = new Dictionary<GameObject, int>();
            int anyOther = 0;
            foreach (var rule in source.Rules)
            {
                if (rule == null || rule.Action != PyContactAction.Start || !rule.Timeline) continue;
                var receiver = rule.Receiver == PyContactReceiver.Self ? source.gameObject :
                    rule.Receiver == PyContactReceiver.Other ? rule.OnlyOther : rule.Target;
                if (receiver)
                {
                    counts.TryGetValue(receiver, out int count);
                    counts[receiver] = count + 1;
                }
                else if (rule.Receiver == PyContactReceiver.Other) anyOther++;
            }
            int peak = anyOther;
            foreach (var pair in counts)
                peak = Mathf.Max(peak, pair.Value + (pair.Key == source.gameObject ? 0 : anyOther));
            return peak;
        }

        static IEnumerable<string> CheckRule(GameObject source, Body body, PyContactCueRule rule)
        {
            if (rule == null)
            {
                yield return "Add a rule or remove this empty slot.";
                yield break;
            }
            string problem = rule.ActionProblem();
            if (problem != null) yield return problem;
            else if (rule.Action != PyContactAction.Signal && !HasTl(rule.Timeline))
                yield return "Add a Tl track or Tl marker to the cue Timeline.";
            if ((rule.When & (PyContactMoment.Enter | PyContactMoment.Stay | PyContactMoment.Exit)) == 0)
                yield return "Select Enter, Stay or Exit.";
            if (rule.OtherLayers.value == 0) yield return "Select at least one layer in Other Layers.";

            var other = rule.OnlyOther;
            Body partner = default;
            if (other)
            {
                if (other == source) yield return "Only Other must be a different body.";
                if (other.scene != source.scene) yield return "Keep Only Other in the same SubScene.";
                partner = ReadBody(other);
                if (partner.Error != null) yield return "Check Only Other. " + partner.Error;
                else
                {
                    if (rule.OtherLayers.value != 0 && ((uint)rule.OtherLayers.value & partner.Filter.BelongsTo) == 0)
                        yield return "Other Layers excludes Only Other. Include one of its Belongs To layers.";
                    if (body.Error == null)
                    {
                        if (!Filter.IsEnabled(body.Filter, partner.Filter))
                            yield return "The Py collision filters block this pair. Check both layer masks and Group Index values.";
                        if (body.Mode == PyBodyMode.Static && partner.Mode == PyBodyMode.Static) yield return "Two static bodies cannot generate contacts. Use a moving body.";
                    }
                }
            }

            if ((rule.Contacts & (PyContactType.Trigger | PyContactType.Collision)) == 0)
                yield return "Select Trigger, Collision or both.";
            else if (body.Error == null && partner.Error == null)
            {
                if (body.Response == CollisionResponse.None || partner.Response == CollisionResponse.None)
                    yield return "Response is None on a body. Enable contacts to produce events.";
                else if (body.Response == CollisionResponse.RaiseTriggerEvents || partner.Response == CollisionResponse.RaiseTriggerEvents)
                {
                    if ((rule.Contacts & PyContactType.Trigger) == 0)
                        yield return "Enable Trigger. A sensor or trigger body reports only trigger contacts.";
                }
                else if (other && body.Mode != PyBodyMode.Dynamic && partner.Mode != PyBodyMode.Dynamic)
                    yield return "Solid contacts require a dynamic body. Use a trigger to sense kinematic bodies.";
                else if (other && (rule.Contacts & PyContactType.Collision) == 0)
                    yield return "Enable Collision for these solid bodies or make one a trigger.";
            }

            if (rule.Action == PyContactAction.Signal) yield break;
            var receiver = rule.Receiver == PyContactReceiver.Self ? source :
                rule.Receiver == PyContactReceiver.Other ? other : rule.Target;
            if (!receiver) yield break;
            if (rule.Receiver == PyContactReceiver.Target && receiver.scene != source.scene)
                yield return "Keep the Target in the same SubScene.";
            var director = receiver.GetComponent<PlayableDirector>();
            if (!director) yield return $"Add a Playable Director to {receiver.name} to receive Tl requests.";
            else if (!HasTl(director.playableAsset as TimelineAsset))
            {
                var extra = receiver.GetComponent<TlAlsoPlays>();
                if (!extra || !(extra.Timelines.Any(HasTl) || extra.PlayOnAwake.Any(HasTl)))
                    yield return $"Register a Tl Timeline on {receiver.name} using its Playable Director or Also Plays.";
            }
        }

        static bool HasTl(TimelineAsset timeline) => timeline &&
            (timeline.GetOutputTracks().Any(track => track is TlTrack) || TlDirectorTimelines.Markers(timeline).Any());

        struct Body
        {
            public string Error;
            public PyBodyMode Mode;
            public Filter Filter;
            public CollisionResponse Response;
        }

        static Body ReadBody(GameObject owner)
        {
            var cue = owner.GetComponent<PyContactCueAuthoring>();
            var sensor = cue && cue.Sensor;
            var body = owner.GetComponent<PyBodyAuthoring>();
            var vehicle = owner.GetComponent<PyVehicleAuthoring>();
            var character = owner.GetComponent<PyCharacterAuthoring>();
            if ((sensor ? 1 : 0) + (body ? 1 : 0) + (vehicle ? 1 : 0) + (character ? 1 : 0) != 1)
                return new Body { Error = "Choose exactly one body source. Assign a Sensor or use a Py body, vehicle or character." };
            if (sensor || body && body.Body)
            {
                var asset = sensor ? cue.Sensor : body.Body;
                return new Body
                {
                    Filter = new Filter((uint)asset.BelongsTo.value, (uint)asset.CollidesWith.value, asset.GroupIndex),
                    Response = sensor ? CollisionResponse.RaiseTriggerEvents : asset.Response,
                    Mode = asset.Mode
                };
            }
            if (vehicle && vehicle.Vehicle)
                return new Body { Mode = PyBodyMode.Dynamic, Filter = new Filter((uint)vehicle.Vehicle.BelongsTo.value, (uint)vehicle.Vehicle.CollidesWith.value) };
            if (character && character.Character)
                return new Body { Mode = PyBodyMode.Kinematic, Filter = new Filter((uint)character.Character.BelongsTo.value, (uint)character.Character.CollidesWith.value) };
            return new Body { Error = "Assign the missing Py body, vehicle or character asset." };
        }
    }
}
