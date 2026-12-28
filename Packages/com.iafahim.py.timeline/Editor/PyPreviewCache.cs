using System;
using System.Collections.Generic;
using System.Diagnostics;
using Py.Unity;
using Tl.Unity;
using Tl.Unity.Editor;
using Unity.Collections.LowLevel.Unsafe;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using Object = UnityEngine.Object;

namespace Py.Timeline
{
    public sealed class PyPreviewCache : IDisposable
    {
        struct Binding
        {
            public Transform Target;
            public Vector3 Position;
            public Quaternion Rotation;
            public Vector3 Scale;
            public bool Animated;
        }

        readonly struct Input
        {
            readonly Object target;
            public Object Target => target;
            readonly int revision;

            public Input(Object target)
            {
                this.target = target;
                revision = EditorUtility.GetDirtyCount(target);
            }

            public bool Stale => target == null || EditorUtility.GetDirtyCount(target) != revision;
        }

        readonly struct Node
        {
            readonly GameObject owner;
            readonly Transform target;
            readonly Transform parent;
            readonly int children;
            readonly int components;
            readonly int sibling;
            readonly bool active;
            readonly Vector3 position;
            readonly Quaternion rotation;
            readonly Vector3 scale;
            readonly int actor;

            public Node(Transform transform, int index)
            {
                owner = transform.gameObject;
                target = transform;
                parent = transform.parent;
                children = transform.childCount;
                components = owner.GetComponentCount();
                sibling = transform.GetSiblingIndex();
                active = owner.activeSelf;
                transform.GetLocalPositionAndRotation(out position, out rotation);
                scale = transform.localScale;
                actor = index;
            }

            public bool Changed(Binding[] bindings)
            {
                if (target == null || target.childCount != children || owner.activeSelf != active ||
                    owner.GetComponentCount() != components || target.GetSiblingIndex() != sibling || target.parent != parent ||
                    !target.localScale.Equals(scale)) return true;
                if (actor >= 0 && bindings[actor].Animated) return false;
                target.GetLocalPositionAndRotation(out var p, out var q);
                return !p.Equals(position) || !q.Equals(rotation);
            }
        }

        readonly struct Clip
        {
            readonly TimelineClip clip;
            readonly double start;
            readonly double duration;
            readonly TrackAsset track;
            readonly bool muted;
            readonly TimelineAsset owner;
            readonly TlClip source;
            readonly Type kind;

            public Clip(TrackAsset track, TimelineClip clip)
            {
                this.track = track;
                this.clip = clip;
                start = clip.start;
                duration = clip.duration;
                muted = track.mutedInHierarchy;
                owner = track.timelineAsset;
                source = clip.asset as TlClip;
                kind = source && track is TlTrack tl && tl.Template?.ClipType == source.Data?.ClipType
                    ? source.Data?.ClipType : null;
            }

            public bool Physics => kind != null && kind.Assembly == typeof(BodyOptions).Assembly;

            public Clip Recorded() => new Clip(track, clip);

            public bool Check(TimelineAsset timeline, HashSet<TimelineClip> pending, HashSet<Object> allowed, ref bool changed)
            {
                if (owner != timeline) return !Stale;
                if (!source || !track || muted || track.mutedInHierarchy || clip.GetParentTrack() != track ||
                    clip.asset != source || kind == null || kind.Assembly != typeof(BodyOptions).Assembly ||
                    source.Data?.ClipType != kind || ((TlTrack)track).Template?.ClipType != kind || !pending.Remove(clip))
                    return false;
                allowed.Add(track);
                allowed.Add(source);
                changed |= clip.start != start || clip.duration != duration;
                return true;
            }

            public bool Stale => track == null || track.mutedInHierarchy != muted || clip.start != start ||
                clip.duration != duration || clip.GetParentTrack() != track;
        }

        readonly Input[] inputs;
        readonly Node[] hierarchy;
        readonly Clip[] clips;
        readonly Binding[] bindings;
        readonly int[] writeOrder;
        readonly (Transform Target, int Slot)[] directorParents;
        readonly PyWheelPreview[] wheels;
        readonly int perPage;
        PyPreviewFrame[][] poses;
        PyPreviewStats[][] stats;
        bool disposed;
        readonly PyTimelineSimulation run;
        readonly int stride;
        readonly int[] visualActors;
        readonly PlayableAsset asset;
        readonly List<(PlayableDirector Owner, TlTrack Track, GameObject Target)> routes = new();
        readonly bool simpleTimeline;
        public readonly PyTimelineScene Scene;
        public readonly PlayableDirector Director;
        public int Capacity { get; }
        public int AllocatedBytes { get; private set; }
        public int TotalSteps => run.TotalSteps;
        public int TimelineRepacks => run.TimelineRepacks;
        public int WorldReuses => run.WorldReuses;
        public int LastSimulated => disposed ? -1 : run.Ticks - 1;
        public int FirstAvailable => Math.Max(0, run.Ticks - Capacity);
        public int Displayed { get; private set; } = -1;
        public int Requested { get; private set; } = -1;
        public bool Pending => Requested >= 0 && Requested != Displayed;
        public bool Visible { get; private set; }
        public int DirectorIndex => run.DirectorIndex;
        public PyTimelineSimulation.Actor[] Actors => run.Actors;
        public bool TryShape(in PyPreviewFrame frame, out PyPreviewShape shape) => run.TryShape(frame, out shape);
        public int Restarts { get; private set; }

        public PyPreviewCache(PyTimelineScene scene, PlayableDirector director) : this(scene, director, null, null) { }

        internal PyPreviewCache(PyTimelineScene scene, PlayableDirector director, PyTimelineSimulation resumed, PyPreviewCache previous)
        {
            Scene = scene;
            Director = director;
            asset = director.playableAsset;
            run = resumed ?? new PyTimelineSimulation(scene, director);
            try
            {
                if (resumed != null && previous.CanTransferTo(run))
                {
                    routes = previous.routes;
                    simpleTimeline = previous.simpleTimeline;
                    wheels = previous.wheels;
                    visualActors = previous.visualActors;
                    stride = previous.stride;
                    bindings = previous.bindings;
                    writeOrder = previous.writeOrder;
                    directorParents = previous.directorParents;
                    hierarchy = previous.hierarchy;
                    inputs = previous.inputs;
                    clips = previous.clips;
                    for (int i = 0; i < inputs.Length; i++)
                        if (inputs[i].Stale) inputs[i] = new Input(inputs[i].Target);
                    for (int i = 0; i < clips.Length; i++)
                        if (clips[i].Stale) clips[i] = clips[i].Recorded();
                    perPage = previous.perPage;
                    Capacity = previous.Capacity;
                    AllocatedBytes = previous.AllocatedBytes;
                    poses = previous.poses;
                    stats = previous.stats;
                    previous.poses = null;
                    previous.stats = null;
                    previous.AllocatedBytes = 0;
                    return;
                }
                simpleTimeline = asset is TimelineAsset timelineAsset && Standalone(timelineAsset);
                wheels = PyWheelPreview.Collect(run.Actors);
                List<int> visuals = null;
                for (int i = 0; i < run.Actors.Length; i++)
                {
                    var palette = run.Actors[i].Presets;
                    if (!palette || !palette.isActiveAndEnabled || palette.Visuals == null || palette.Visuals.Length == 0) continue;
                    (visuals ??= new List<int>()).Add(i);
                }
                visualActors = visuals?.ToArray() ?? Array.Empty<int>();
                stride = run.Actors.Length + wheels.Length;
                bindings = new Binding[stride];
                var actors = new Dictionary<Transform, int>(stride);
                for (int i = 0; i < stride; i++)
                {
                    var t = i < run.Actors.Length ? run.Actors[i].Transform : wheels[i - run.Actors.Length].Target;
                    actors.Add(t, i);
                    bindings[i] = new Binding
                    {
                        Target = t, Position = t.localPosition, Rotation = t.localRotation, Scale = t.localScale
                    };
                }
                directorParents = Parents(director.transform, actors);
                writeOrder = new int[stride];
                int nextTarget = 0;
                int bytes = stride * UnsafeUtility.SizeOf<PyPreviewFrame>() + UnsafeUtility.SizeOf<PyPreviewStats>();
                int limit = Mathf.Clamp(scene.HistoryMiB, 1, 64) * 1024 * 1024;
                int slots = Mathf.Clamp(limit / bytes, 1, 65536);
                perPage = Math.Min(64, slots);
                int pages = slots / perPage;
                Capacity = perPage * pages;
                poses = new PyPreviewFrame[pages][];
                stats = new PyPreviewStats[pages][];
                var observed = new HashSet<Object>();
                var entries = new List<Clip>();
                var nodes = new List<Node>();
                for (var ancestor = scene.transform.parent; ancestor != null; ancestor = ancestor.parent)
                    nodes.Add(new Node(ancestor, -1));
                foreach (var component in scene.GetComponentsInChildren<Component>(true))
                {
                    if (component == null) continue;
                    if (component is Transform transform)
                    {
                        bool bound = actors.TryGetValue(transform, out int index);
                        if (bound) writeOrder[nextTarget++] = index;
                        nodes.Add(new Node(transform, bound ? index : -1));
                    }
                    else if (component is PlayableDirector owner)
                    {
                        observed.Add(owner);
                        if (owner.playableAsset is TimelineAsset root)
                            foreach (var track in root.GetOutputTracks())
                                if (track is TlTrack tl) routes.Add((owner, tl, PyPhysicsBlocks.TargetOf(owner, tl)));
                        Collect(owner.playableAsset as TimelineAsset, observed, entries);
                    }
                    else if (component is TlAlsoPlays also)
                    {
                        observed.Add(also);
                        foreach (var timeline in also.Timelines) Collect(timeline, observed, entries);
                        foreach (var timeline in also.PlayOnAwake) Collect(timeline, observed, entries);
                    }
                    else if (component is MonoBehaviour && component.GetType().Namespace is "Py.Unity" or "Py.Timeline")
                    {
                        observed.Add(component);
                        using var serialized = new SerializedObject(component);
                        var property = serialized.GetIterator();
                        while (property.Next(true))
                        {
                            if (property.propertyType != SerializedPropertyType.ObjectReference) continue;
                            if (property.objectReferenceValue is TimelineAsset timeline) Collect(timeline, observed, entries);
                            else if (property.objectReferenceValue is ScriptableObject profile) observed.Add(profile);
                        }
                    }
                }
                if (nextTarget != stride) throw new InvalidOperationException("Each preview target must belong to the Timeline Scene.");
                hierarchy = nodes.ToArray();
                inputs = new Input[observed.Count];
                int cursor = 0;
                foreach (var item in observed) inputs[cursor++] = new Input(item);
                clips = entries.ToArray();
            }
            catch
            {
                run.Dispose();
                throw;
            }
        }

        static void Collect(TimelineAsset root, HashSet<Object> inputs, List<Clip> entries)
        {
            if (root == null || !inputs.Add(root)) return;
            var pending = new Queue<TimelineAsset>();
            pending.Enqueue(root);
            void Include(TimelineAsset target)
            {
                if (target != null && inputs.Add(target)) pending.Enqueue(target);
            }
            while (pending.Count != 0)
            {
                var timeline = pending.Dequeue();
                if (timeline.markerTrack != null) inputs.Add(timeline.markerTrack);
                var settings = TlDirectorTimelines.Settings(timeline);
                if (settings != null)
                {
                    inputs.Add(settings);
                    if (settings.End == TlEnd.Next) Include(settings.Next);
                }
                foreach (var marker in TlDirectorTimelines.AllMarkers(timeline))
                {
                    inputs.Add(marker);
                    if (marker.parent != null) inputs.Add(marker.parent);
                    foreach (var target in TlDirectorTimelines.Targets(marker.Data)) Include(target);
                }
                foreach (var track in timeline.GetOutputTracks())
                {
                    if (!(track is TlTrack)) continue;
                    for (var parent = track; parent != null; parent = parent.parent as TrackAsset) inputs.Add(parent);
                    foreach (var clip in track.GetClips())
                    {
                        if (clip.asset != null) inputs.Add(clip.asset);
                        entries.Add(new Clip(track, clip));
                        if (clip.asset is TlClip value)
                            foreach (var target in TlDirectorTimelines.Targets(value.Data)) Include(target);
                    }
                }
            }
        }

        bool CanTransferTo(PyTimelineSimulation next)
        {
            if (!disposed || poses == null || next.Ticks != 0 || next.Actors.Length != Actors.Length ||
                DirectorIndex != next.DirectorIndex) return false;
            for (int i = 0; i < Actors.Length; i++)
                if (bindings[i].Target != next.Actors[i].Transform) return false;
            return true;
        }

        static bool Standalone(TimelineAsset timeline)
        {
            if (TlDirectorTimelines.Settings(timeline) != null) return false;
            foreach (var _ in TlDirectorTimelines.AllMarkers(timeline)) return false;
            return true;
        }

        internal PyTimelineSimulation Repack()
        {
            if (!simpleTimeline || asset != Director.playableAsset || !(asset is TimelineAsset timeline) || !Standalone(timeline)) return null;
            foreach (var node in hierarchy) if (node.Changed(bindings)) return null;
            var pending = new HashSet<TimelineClip>();
            var allowed = new HashSet<Object> { timeline };
            foreach (var track in timeline.GetOutputTracks())
            {
                if (track == timeline.markerTrack) continue;
                if (!(track is TlTrack) || track.mutedInHierarchy) return null;
                foreach (var clip in track.GetClips()) pending.Add(clip);
            }
            bool changed = false;
            bool reuseSystems = true;
            foreach (var clip in clips)
            {
                if (!clip.Check(timeline, pending, allowed, ref changed)) return null;
                if (!clip.Physics) reuseSystems = false;
            }
            if (pending.Count != 0) return null;
            var id = TlTimelinePacker.AssetOf(timeline);
            foreach (var input in inputs)
            {
                if (!input.Target) return null;
                if (input.Target is TimelineAsset other && other != timeline)
                {
                    if (id.Equals(TlTimelinePacker.AssetOf(other))) return null;
                    if (!Standalone(other)) reuseSystems = false;
                }
                if (input.Target is PyJointAuthoring or PyContactCueAuthoring) reuseSystems = false;
                if (!input.Stale) continue;
                if (!allowed.Contains(input.Target)) return null;
                changed |= input.Target is TlClip;
            }
            return changed ? run.Repack(Scene, timeline, reuseSystems) : null;
        }

        public bool Stale
        {
            get
            {
                if (disposed || Director == null || Scene == null || asset != Director.playableAsset) return true;
                foreach (var input in inputs) if (input.Stale) return true;
                foreach (var route in routes)
                    if (!route.Owner || !route.Track || PyPhysicsBlocks.TargetOf(route.Owner, route.Track) != route.Target ||
                        (!ReferenceEquals(route.Target, null) && !route.Target)) return true;
                foreach (var clip in clips) if (clip.Stale) return true;
                foreach (var node in hierarchy) if (node.Changed(bindings)) return true;
                return false;
            }
        }

        int Page(int tick) => tick % Capacity / perPage;
        int Offset(int tick) => tick % perPage;

        public PyPreviewFrame Frame(int tick, int actor)
        {
            if (tick < FirstAvailable || tick > LastSimulated || (uint)actor >= (uint)stride)
                throw new ArgumentOutOfRangeException();
            return poses[Page(tick)][Offset(tick) * stride + actor];
        }

        public PyPreviewStats Stats(int tick)
        {
            if (tick < FirstAvailable || tick > LastSimulated) throw new ArgumentOutOfRangeException(nameof(tick));
            return stats[Page(tick)][Offset(tick)];
        }

        public TlPreview.Result Seek(int tick, bool show, bool limited)
        {
            if (disposed) throw new ObjectDisposedException(nameof(PyPreviewCache));
            if (tick < 0) throw new ArgumentOutOfRangeException(nameof(tick));
            Visible = show;
            Requested = tick;
            if (tick < FirstAvailable)
            {
                run.Restart(Scene);
                for (int i = 0; i < run.Actors.Length; i++)
                    if (bindings[i].Target != run.Actors[i].Transform)
                        throw new InvalidOperationException("The actor order changed. Refresh the Timeline preview.");
                Restarts++;
                Displayed = -1;
            }
            int before = run.Ticks;
            var stop = limited ? Stopwatch.GetTimestamp() + Stopwatch.Frequency * Mathf.Clamp(Scene.SeekMilliseconds, 1, 16) / 1000 : long.MaxValue;
            while (run.Ticks <= tick)
            {
                int index = run.Ticks;
                int page = Page(index);
                if (poses[page] == null)
                {
                    poses[page] = new PyPreviewFrame[stride * perPage];
                    stats[page] = new PyPreviewStats[perPage];
                    AllocatedBytes += poses[page].Length * UnsafeUtility.SizeOf<PyPreviewFrame>() + perPage * UnsafeUtility.SizeOf<PyPreviewStats>();
                }
                int offset = Offset(index);
                stats[page][offset] = run.Step(poses[page], offset * stride);
                if (wheels.Length != 0)
                {
                    int firstHub = offset * stride + run.Actors.Length;
                    var entities = run.Simulation.EntityManager;
                    for (int i = 0; i < wheels.Length; i++)
                        poses[page][firstHub + i] = wheels[i].Sample(entities, run.Actors);
                }
                if (limited && Stopwatch.GetTimestamp() >= stop) break;
            }
            Displayed = Math.Min(tick, LastSimulated);
            if (show) Write();
            var result = run.Actors[DirectorIndex].Transform != Director.transform ? Stationary(Director.transform) :
                show ? Local(DirectorIndex, Frame(Displayed, DirectorIndex)) : DirectorPose(Displayed);
            result.Ran = true;
            result.Tick = (uint)Displayed;
            result.Steps = run.Ticks - before;
            return result;
        }

        static (Transform Target, int Slot)[] Parents(Transform director, Dictionary<Transform, int> slots)
        {
            int depth = 0, count = 0;
            for (var parent = director.parent; parent != null; parent = parent.parent)
            {
                depth++;
                if (slots.ContainsKey(parent)) count = depth;
            }
            if (count == 0) return Array.Empty<(Transform, int)>();
            var chain = new (Transform, int)[count];
            var target = director.parent;
            for (int i = count - 1; i >= 0; i--, target = target.parent)
                chain[i] = (target, slots.TryGetValue(target, out int slot) ? slot : -1);
            return chain;
        }

        TlPreview.Result DirectorPose(int tick) => SampleLocal(Director.transform, DirectorIndex, directorParents,
            run.Actors.Length, poses[Page(tick)], Offset(tick) * stride);

        static TlPreview.Result Stationary(Transform target)
        {
            return new TlPreview.Result
            {
                Position = target.localPosition, Rotation = target.localRotation,
                LocalScale = target.localScale, Scale = target.localScale.x
            };
        }

        static TlPreview.Result SampleLocal(Transform target, int index, (Transform Target, int Slot)[] parents,
            int actorCount, PyPreviewFrame[] frames, int first)
        {
            ref readonly var pose = ref frames[first + index];
            var scale = target.localScale;
            if (parents.Length == 0) return Local(target.parent, scale, pose);
            var root = parents[0].Target.parent;
            var matrix = root == null ? Matrix4x4.identity : root.localToWorldMatrix;
            var rotation = root == null ? Quaternion.identity : root.rotation;
            foreach (var parent in parents)
            {
                var transform = parent.Target;
                if (parent.Slot < 0)
                {
                    transform.GetLocalPositionAndRotation(out var p, out var q);
                    matrix *= Matrix4x4.TRS(p, q, transform.localScale);
                    rotation *= q;
                    continue;
                }
                ref readonly var frame = ref frames[first + parent.Slot];
                bool world = parent.Slot < actorCount;
                var position = world ? matrix.inverse.MultiplyPoint3x4(frame.Position) : frame.Position;
                var local = world ? Quaternion.Inverse(rotation) * frame.Rotation : frame.Rotation;
                matrix *= Matrix4x4.TRS(position, local, transform.localScale);
                rotation = world ? frame.Rotation : rotation * local;
            }
            return new TlPreview.Result
            {
                Position = matrix.inverse.MultiplyPoint3x4(pose.Position),
                Rotation = Quaternion.Inverse(rotation) * pose.Rotation,
                LocalScale = scale, Scale = scale.x
            };
        }

        TlPreview.Result Local(int index, in PyPreviewFrame pose)
        {
            ref var original = ref bindings[index];
            var parent = index < run.Actors.Length ? original.Target.parent : null;
            return Local(parent, original.Scale, pose);
        }

        static TlPreview.Result Local(Transform parent, Vector3 scale, in PyPreviewFrame pose)
        {
            return new TlPreview.Result
            {
                Position = parent == null ? pose.Position : parent.InverseTransformPoint(pose.Position),
                Rotation = (parent == null ? pose.Rotation : Quaternion.Inverse(parent.rotation) * pose.Rotation),
                LocalScale = scale, Scale = scale.x
            };
        }

        internal TlPreview.Result Read(PyTimelineScene scene, PlayableDirector director, int tick, bool invalidated)
        {
            if (!invalidated && director == Director && Scene == scene && tick >= FirstAvailable && tick <= LastSimulated && !Stale)
            {
                var cached = run.Actors[DirectorIndex].Transform == Director.transform
                    ? DirectorPose(tick) : Stationary(Director.transform);
                cached.Ran = true;
                cached.Tick = (uint)tick;
                return cached;
            }
            bool shared = Scene == scene;
            if (shared) Restore();
            try
            {
                using var sample = new PyTimelineSimulation(scene, director);
                int count = sample.Actors.Length;
                var hubs = PyWheelPreview.Collect(sample.Actors);
                var buffer = new PyPreviewFrame[count + hubs.Length];
                while (sample.Ticks <= tick) sample.Step(buffer, 0);
                var slots = new Dictionary<Transform, int>(buffer.Length);
                for (int i = 0; i < count; i++) slots.Add(sample.Actors[i].Transform, i);
                for (int i = 0; i < hubs.Length; i++) slots.Add(hubs[i].Target, count + i);
                var parents = Parents(director.transform, slots);
                foreach (var parent in parents)
                    if (parent.Slot >= count)
                        buffer[parent.Slot] = hubs[parent.Slot - count].Sample(sample.Simulation.EntityManager, sample.Actors);
                var result = sample.Actors[sample.DirectorIndex].Transform == director.transform
                    ? SampleLocal(director.transform, sample.DirectorIndex, parents, count, buffer, 0)
                    : Stationary(director.transform);
                result.Ran = true;
                result.Tick = (uint)tick;
                result.Steps = sample.Ticks;
                return result;
            }
            finally
            {
                if (shared) Write();
            }
        }

        void Write()
        {
            foreach (int index in visualActors)
            {
                var palette = run.Actors[index].Presets;
                if (!palette) continue;
                if (!visualsReady) palette.RefreshVisuals();
                palette.ShowShape(Frame(Displayed, index).Preset);
            }
            visualsReady = true;
            foreach (int i in writeOrder)
            {
                ref var binding = ref bindings[i];
                var target = binding.Target;
                if (target == null) continue;
                var frame = Frame(Displayed, i);
                bool local = i >= run.Actors.Length;
                Vector3 position;
                Quaternion rotation;
                if (local) target.GetLocalPositionAndRotation(out position, out rotation);
                else target.GetPositionAndRotation(out position, out rotation);
                if (position.Equals(frame.Position) && rotation.Equals(frame.Rotation)) continue;
                if (!binding.Animated || !AnimationMode.IsPropertyAnimated(target, "m_LocalPosition.x"))
                {
                    TlPreview.Write(target, Local(i, frame));
                    binding.Animated = true;
                }
                else if (local) target.SetLocalPositionAndRotation(frame.Position, frame.Rotation);
                else target.SetPositionAndRotation(frame.Position, frame.Rotation);
            }
        }

        bool visualsReady;

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (visualsReady)
                foreach (int index in visualActors)
                {
                    var palette = run.Actors[index].Presets;
                    if (palette) palette.ShowShape(0);
                }
            run.Dispose();
            if (AnimationMode.InAnimationMode()) Restore();
        }

        void Restore()
        {
            foreach (var item in bindings)
            {
                if (!item.Animated || item.Target == null) continue;
                item.Target.SetLocalPositionAndRotation(item.Position, item.Rotation);
                item.Target.localScale = item.Scale;
            }
        }
    }
}
