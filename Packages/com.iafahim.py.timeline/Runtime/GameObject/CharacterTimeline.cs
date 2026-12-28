using System;
using System.Collections.Generic;
using Tl;
using Tl.Generated;
using Tl.Unity;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace Py.Timeline
{
    public sealed class CharacterTimeline : IDisposable
    {
        sealed class Lane
        {
            public TlTrack Track;
            public PySceneBody Body;
            public int Cursor;
            public readonly List<Window> Windows = new List<Window>();
        }

        struct Window
        {
            public int Start, End;
            public MovementClip Movement;
            public JumpClip Jump;
            public bool Pulse;
        }

        readonly PlayableDirector source;
        readonly TimelineAsset asset;
        readonly List<Lane> lanes = new List<Lane>();
        readonly PySceneWorld.ManualSession session;

        public uint Rate { get; }
        public int Duration { get; }
        public int Tick { get; private set; } = -1;
        public bool Active => session.Active;

        public CharacterTimeline(PySceneWorld world, PlayableDirector bindings, uint ticksPerSecond)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));
            if (bindings == null || !(bindings.playableAsset is TimelineAsset timeline))
                throw new ArgumentException("Py: assign a Timeline asset to the binding director.");
            if (ticksPerSecond == 0) throw new ArgumentOutOfRangeException(nameof(ticksPerSecond));
            Rate = ticksPerSecond;
            source = bindings;
            asset = timeline;
            Duration = Math.Max(1, Ticks(asset.duration));
            if (asset.markerTrack != null && asset.markerTrack.GetMarkerCount() != 0)
                throw new ArgumentException("Py: put Movement and Jump on a timeline without markers or transitions.");
            foreach (var output in asset.GetOutputTracks())
            {
                if (output.mutedInHierarchy || output == asset.markerTrack) continue;
                if (!(output is TlTrack track) || track.Pick != null || track.GetMarkerCount() != 0)
                    throw new ArgumentException($"Py: use ordinary Movement and Jump tracks with GameObject targets on {output.name}.");
                if (!track.hasClips) continue;
                var target = source.GetGenericBinding(track) as GameObject;
                if (target == null)
                    throw new ArgumentException($"Py: select an explicit Character target on {track.name}.");
                if (!target.TryGetComponent<PySceneBody>(out var body) ||
                    !body.isActiveAndEnabled || body.Role != PhysicsRole.Character || body.GetComponentInParent<PySceneWorld>() != world)
                    throw new ArgumentException($"Py: bind {track.name} to an enabled Character in {world.name}.");
                foreach (var other in lanes)
                    if (other.Body == body && other.Track.Template?.ClipType == track.Template?.ClipType)
                        throw new ArgumentException($"Py: keep {track.Template?.MenuName} for {body.name} on one track.");
                var lane = new Lane { Track = track, Body = body };
                foreach (var item in track.GetClips())
                {
                    var data = (item.asset as TlClip)?.Data;
                    if (data == null || track.Template?.ClipType != data.ClipType)
                        throw new ArgumentException($"Py: restore the clip type on {track.name}.");
                    var chains = new List<TlClipChain>();
                    data.Chains(chains);
                    if (chains.Count != 0) throw new ArgumentException($"Py: use literal values on {track.name}.");
                    int start = Ticks(item.start);
                    var window = new Window { Start = start, End = Math.Max(start + 1, Ticks(item.end)) };
                    if (data is Py_Timeline_MovementClip_TlData movement)
                        window.Movement = movement.ToClip();
                    else if (data is Py_Timeline_JumpClip_TlData jump)
                    {
                        window.Pulse = true;
                        window.Jump = jump.ToClip();
                        window.End = start + 1;
                    }
                    else throw new ArgumentException($"Py: {data.MenuName} on {track.name} needs a different host. Use Movement or Jump.");
                    if (start >= Duration && asset.durationMode == TimelineAsset.DurationMode.FixedLength) continue;
                    if (window.End > ushort.MaxValue) throw new ArgumentException($"Py: shorten {track.name} to 65535 ticks.");
                    lane.Windows.Add(window);
                    if (asset.durationMode != TimelineAsset.DurationMode.FixedLength)
                        Duration = Math.Max(Duration, window.End);
                }
                if (lane.Windows.Count == 0) continue;
                lane.Windows.Sort((a, b) => a.Start.CompareTo(b.Start));
                for (int i = 1; i < lane.Windows.Count; i++)
                    if (lane.Windows[i].Start < lane.Windows[i - 1].End)
                        throw new ArgumentException($"Py: separate overlapping inputs on {track.name}.");
                lanes.Add(lane);
            }
            if (lanes.Count == 0) throw new ArgumentException("Py: add a Movement or Jump clip.");
            session = world.StartManual(Rate);
        }

        int Ticks(double time)
        {
            double tick = Math.Round(time * Rate);
            if (!(tick >= 0 && tick <= ushort.MaxValue))
                throw new ArgumentOutOfRangeException(nameof(time), "Py: use a timeline up to 65535 logical ticks.");
            return (int)tick;
        }

        public bool Seek(int tick)
        {
            if (!Active) return false;
            if ((uint)tick >= (uint)Duration) throw new ArgumentOutOfRangeException(nameof(tick));
            if (source == null || source.playableAsset != asset || asset == null) return Release();
            foreach (var lane in lanes)
                if (lane.Track == null || lane.Body == null || lane.Track.Pick != null ||
                    source.GetGenericBinding(lane.Track) != lane.Body.gameObject)
                    return Release();
            if (tick < Tick)
            {
                if (!session.Rewind()) return false;
                foreach (var lane in lanes) lane.Cursor = 0;
                Tick = -1;
            }
            while (Tick < tick)
            {
                int next = Tick + 1;
                for (int i = 0; i < lanes.Count; i++)
                {
                    var lane = lanes[i];
                    if (lane.Cursor >= lane.Windows.Count) continue;
                    var clip = lane.Windows[lane.Cursor];
                    if (next < clip.Start) continue;
                    var command = clip.Pulse ? JumpTrack.Fire(Frame(clip.Jump)) : MovementTrack.Evaluate(Frame(clip.Movement));
                    DrivingKind.Combine(ref lane.Body.Scene.Commands(lane.Body.Index).Driving, command);
                    if (next + 1 == clip.End) lane.Cursor++;

                    TlFrame<T> Frame<T>(T value) where T : unmanaged
                    {
                        var flags = next == clip.Start ? FrameFlags.ClipStart : FrameFlags.None;
                        if (next + 1 == clip.End) flags |= FrameFlags.ClipEnd;
                        return new TlFrame<T>(new Frame<TlNoSettings<T>, T>(default, value, (ushort)next,
                            (ushort)(clip.End - clip.Start), (ushort)(next - clip.Start), (ushort)i, flags));
                    }
                }
                if (!session.Step()) return false;
                Tick = next;
            }
            return true;
        }

        bool Release()
        {
            Dispose();
            return false;
        }

        public void Dispose() => session.Dispose();
    }
}
