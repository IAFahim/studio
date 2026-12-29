using System;
using System.Collections.Generic;
using Tl.Generated;
using Tl.Unity;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace Py.Timeline
{
    public sealed class CharacterTimeline : IDisposable
    {
        internal sealed class Lane
        {
            public TlTrack Track;
            public PySceneBody Body;
            public PySceneJoint Joint;
            public Behaviour Target => Joint != null ? (Behaviour)Joint : Body;
            public int Cursor;
            public readonly List<PhysicsWindow> Windows = new List<PhysicsWindow>();
        }

        readonly PlayableDirector source;
        readonly TimelineAsset asset;
        readonly List<Lane> lanes;
        readonly PySceneWorld.ManualSession session;

        public uint Rate { get; }
        public int Duration { get; }
        public int Tick { get; private set; } = -1;
        public bool Active => session.Active;

        public CharacterTimeline(PySceneWorld world, PlayableDirector bindings, uint ticksPerSecond)
        {
            lanes = Read(world, bindings, ticksPerSecond, out int length);
            Rate = ticksPerSecond;
            source = bindings;
            asset = (TimelineAsset)source.playableAsset;
            Duration = length;
            session = world.StartManual(Rate);
        }

        internal static List<Lane> Read(PySceneWorld world, PlayableDirector bindings, uint ticksPerSecond, out int duration)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));
            if (bindings == null || !(bindings.playableAsset is TimelineAsset timeline))
                throw new ArgumentException("Py: assign a Timeline asset to the binding director.");
            if (ticksPerSecond == 0) throw new ArgumentOutOfRangeException(nameof(ticksPerSecond));
            var lanes = new List<Lane>();
            duration = Math.Max(1, Ticks(timeline.duration));
            if (timeline.markerTrack != null && timeline.markerTrack.GetMarkerCount() != 0)
                throw new ArgumentException("Py: put physics inputs on a timeline without markers or transitions.");
            foreach (var output in timeline.GetOutputTracks())
            {
                if (output.mutedInHierarchy || output == timeline.markerTrack) continue;
                if (!(output is TlTrack track) || track.GetMarkerCount() != 0)
                    throw new ArgumentException($"Py: use ordinary physics tracks with GameObject targets on {output.name}.");
                if (!track.hasClips) continue;
                var target = TlTrack.TargetOf(bindings, track);
                if (target == null)
                    throw new ArgumentException($"Py: select an explicit Scene Body or Scene Joint target on {track.name}.");
                var lane = new Lane { Track = track };
                bool jointInput = PhysicsWindow.IsJoint(track.Template?.ClipType);
                if (jointInput) lane.Joint = target.GetComponent<PySceneJoint>();
                else lane.Body = target.GetComponent<PySceneBody>();
                if (lane.Target == null || !lane.Target.isActiveAndEnabled ||
                    target.GetComponentInParent<PySceneWorld>() != world)
                {
                    string receiver = jointInput ? "Scene Joint" : "Scene Body";
                    throw new ArgumentException($"Py: bind {track.name} to an enabled {receiver} in {world.name}.");
                }
                foreach (var other in lanes)
                    if (other.Target == lane.Target && other.Track.Template?.ClipType == track.Template?.ClipType)
                        throw new ArgumentException($"Py: keep {track.Template?.MenuName} for {target.name} on one track.");
                var actor = jointInput ? default : lane.Body.Describe();
                foreach (var item in track.GetClips())
                {
                    var data = (item.asset as TlClip)?.Data;
                    if (data == null || track.Template?.ClipType != data.ClipType)
                        throw new ArgumentException($"Py: restore the clip type on {track.name}.");
                    var chains = new List<TlClipChain>();
                    data.Chains(chains);
                    if (chains.Count != 0) throw new ArgumentException($"Py: use literal values on {track.name}.");
                    int start = Ticks(item.start);
                    object literal = data switch
                    {
                        Py_Timeline_AccelerationClip_TlData clip => clip.ToClip(),
                        Py_Timeline_BrakeClip_TlData clip => clip.ToClip(),
                        Py_Timeline_SteeringClip_TlData clip => clip.ToClip(),
                        Py_Timeline_HandbrakeClip_TlData clip => clip.ToClip(),
                        Py_Timeline_MovementClip_TlData clip => clip.ToClip(),
                        Py_Timeline_JumpClip_TlData clip => clip.ToClip(),
                        Py_Timeline_DashClip_TlData clip => clip.ToClip(),
                        Py_Timeline_RollClip_TlData clip => clip.ToClip(),
                        Py_Timeline_InteractClip_TlData clip => clip.ToClip(),
                        Py_Timeline_ToggleFlightClip_TlData clip => clip.ToClip(),
                        Py_Timeline_HoldJumpClip_TlData clip => clip.ToClip(),
                        Py_Timeline_CrouchClip_TlData clip => clip.ToClip(),
                        Py_Timeline_LookClip_TlData clip => clip.ToClip(),
                        Py_Timeline_PlatformMoveClip_TlData clip => clip.ToClip(),
                        Py_Timeline_PlatformRotateClip_TlData clip => clip.ToClip(),
                        Py_Timeline_ForceClip_TlData clip => clip.ToClip(),
                        Py_Timeline_TorqueClip_TlData clip => clip.ToClip(),
                        Py_Timeline_ImpulseClip_TlData clip => clip.ToClip(),
                        Py_Timeline_AngularImpulseClip_TlData clip => clip.ToClip(),
                        Py_Timeline_VelocityChangeClip_TlData clip => clip.ToClip(),
                        Py_Timeline_ShapeClip_TlData clip => clip.ToClip(),
                        Py_Timeline_ColliderClip_TlData clip => clip.ToClip(),
                        Py_Timeline_SurfaceClip_TlData clip => clip.ToClip(),
                        Py_Timeline_LayersClip_TlData clip => clip.ToClip(),
                        Py_Timeline_CollisionClip_TlData clip => clip.ToClip(),
                        Py_Timeline_GravityClip_TlData clip => clip.ToClip(),
                        Py_Timeline_DampingClip_TlData clip => clip.ToClip(),
                        Py_Timeline_JointEnabledClip_TlData clip => clip.ToClip(),
                        Py_Timeline_JointMotorClip_TlData clip => clip.ToClip(),
                        Py_Timeline_JointServoClip_TlData clip => clip.ToClip(),
                        Py_Timeline_JointLimitsClip_TlData clip => clip.ToClip(),
                        Py_Timeline_JointResetClip_TlData clip => clip.ToClip(),
                        _ => throw new ArgumentException($"Py: {data.MenuName} needs another physics host.")
                    };
                    var window = new PhysicsWindow(start, Ticks(item.end), literal, actor, $"{data.MenuName} on {target.name}");
                    if (start >= duration && timeline.durationMode == TimelineAsset.DurationMode.FixedLength) continue;
                    if (window.End > ushort.MaxValue) throw new ArgumentException($"Py: shorten {track.name} to 65535 ticks.");
                    lane.Windows.Add(window);
                    if (timeline.durationMode != TimelineAsset.DurationMode.FixedLength)
                        duration = Math.Max(duration, window.End);
                }
                if (lane.Windows.Count == 0) continue;
                lane.Windows.Sort((a, b) => a.Start.CompareTo(b.Start));
                for (int i = 1; i < lane.Windows.Count; i++)
                    if (lane.Windows[i].Start < lane.Windows[i - 1].End)
                        throw new ArgumentException($"Py: separate overlapping inputs on {track.name}.");
                lanes.Add(lane);
            }
            if (lanes.Count == 0) throw new ArgumentException("Py: add a supported physics clip.");
            return lanes;

            int Ticks(double time)
            {
                double tick = Math.Round(time * ticksPerSecond);
                if (!(tick >= 0 && tick <= ushort.MaxValue))
                    throw new ArgumentOutOfRangeException(nameof(time), "Py: use a timeline up to 65535 logical ticks.");
                return (int)tick;
            }
        }

        public bool Seek(int tick)
        {
            if (!Active) return false;
            if ((uint)tick >= (uint)Duration) throw new ArgumentOutOfRangeException(nameof(tick));
            if (source == null || source.playableAsset != asset || asset == null) return Release();
            foreach (var lane in lanes)
                if (lane.Track == null || lane.Target == null || lane.Track.mutedInHierarchy ||
                    (lane.Body != null && (lane.Body.Role != lane.Body.BoundRole || !lane.Body.ProfileValid)) ||
                    (lane.Joint != null && !lane.Joint.Valid) ||
                    TlTrack.TargetOf(source, lane.Track) != lane.Target.gameObject)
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
                    if (lane.Joint != null) clip.Apply(next, i, ref lane.Joint.Scene.JointInput(lane.Joint.Index));
                    else if (clip.Ability) clip.Apply(next, i, ref lane.Body.Scene.Abilities(lane.Body.Index));
                    else clip.Apply(next, i, ref lane.Body.Scene.Commands(lane.Body.Index));
                    if (next + 1 == clip.End) lane.Cursor++;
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
