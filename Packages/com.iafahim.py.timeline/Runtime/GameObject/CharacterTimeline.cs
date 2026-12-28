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

        sealed class Window
        {
            public readonly int Start, End;
            readonly object value;

            public Window(int start, int end, TlClipData data, PySceneBody target)
            {
                Start = start;
                var role = target.Role;
                value = data switch
                {
                    Py_Timeline_MovementClip_TlData clip when role == PhysicsRole.Character => clip.ToClip(),
                    Py_Timeline_JumpClip_TlData clip when role == PhysicsRole.Character => clip.ToClip(),
                    Py_Timeline_PlatformMoveClip_TlData clip when role == PhysicsRole.Kinematic => clip.ToClip(),
                    Py_Timeline_PlatformRotateClip_TlData clip when role == PhysicsRole.Kinematic => clip.ToClip(),
                    Py_Timeline_ForceClip_TlData clip when role == PhysicsRole.Dynamic => clip.ToClip(),
                    Py_Timeline_TorqueClip_TlData clip when role == PhysicsRole.Dynamic => clip.ToClip(),
                    Py_Timeline_ImpulseClip_TlData clip when role == PhysicsRole.Dynamic => clip.ToClip(),
                    Py_Timeline_AngularImpulseClip_TlData clip when role == PhysicsRole.Dynamic => clip.ToClip(),
                    Py_Timeline_VelocityChangeClip_TlData clip when role == PhysicsRole.Dynamic => clip.ToClip(),
                    Py_Timeline_ShapeClip_TlData clip => clip.ToClip(),
                    Py_Timeline_ColliderClip_TlData clip when role != PhysicsRole.Character => clip.ToClip(),
                    Py_Timeline_SurfaceClip_TlData clip when role != PhysicsRole.Character => clip.ToClip(),
                    Py_Timeline_LayersClip_TlData clip when role != PhysicsRole.Character => clip.ToClip(),
                    Py_Timeline_CollisionClip_TlData clip when role == PhysicsRole.Dynamic => clip.ToClip(),
                    Py_Timeline_GravityClip_TlData clip when role == PhysicsRole.Dynamic => clip.ToClip(),
                    Py_Timeline_DampingClip_TlData clip when role == PhysicsRole.Dynamic => clip.ToClip(),
                    _ => throw new ArgumentException($"Py: {role} cannot play {data.MenuName} on this host. Check the Scene Body role and supported clips.")
                };
                int slot = value switch
                {
                    ShapeClip shape => shape.Preset,
                    ColliderClip collider => collider.Preset,
                    SurfaceClip surface => surface.Preset,
                    LayersClip layers => layers.Preset,
                    _ => 0
                };
                if ((uint)slot > (uint)(target.Presets?.Length ?? 0))
                    throw new ArgumentException($"Py: assign preset {slot} on the Scene Body {target.name} for {data.MenuName}, or use 0 for the original.");
                End = value is JumpClip or ImpulseClip or AngularImpulseClip or VelocityChangeClip
                    ? start + 1 : Math.Max(start + 1, end);
            }

            public void Apply(int tick, int lane, ref PhysicsInput input)
            {
                switch (value)
                {
                    case MovementClip move: DrivingKind.Combine(ref input.Driving, MovementTrack.Evaluate(Frame(move))); break;
                    case JumpClip jump: DrivingKind.Combine(ref input.Driving, JumpTrack.Fire(Frame(jump))); break;
                    case PlatformMoveClip shift: PlatformMotionKind.Combine(ref input.Platform, PlatformMoveTrack.Evaluate(Frame(shift))); break;
                    case PlatformRotateClip turn: PlatformMotionKind.Combine(ref input.Platform, PlatformRotateTrack.Evaluate(Frame(turn))); break;
                    case ForceClip force: LoadKind.Combine(ref input.Load, ForceTrack.Evaluate(Frame(force))); break;
                    case TorqueClip torque: LoadKind.Combine(ref input.Load, TorqueTrack.Evaluate(Frame(torque))); break;
                    case ImpulseClip push: KickKind.Apply(ImpulseTrack.Fire(Frame(push)), ref input.Forces); break;
                    case AngularImpulseClip spin: KickKind.Apply(AngularImpulseTrack.Fire(Frame(spin)), ref input.Forces); break;
                    case VelocityChangeClip delta: KickKind.Apply(VelocityChangeTrack.Fire(Frame(delta)), ref input.Forces); break;
                    case ColliderClip collider: OptionsKind.Combine(ref input.Options, ColliderTrack.Evaluate(Frame(collider))); break;
                    case ShapeClip shape: OptionsKind.Combine(ref input.Options, ShapeTrack.Evaluate(Frame(shape))); break;
                    case SurfaceClip surface: OptionsKind.Combine(ref input.Options, SurfaceTrack.Evaluate(Frame(surface))); break;
                    case LayersClip layers: OptionsKind.Combine(ref input.Options, LayersTrack.Evaluate(Frame(layers))); break;
                    case CollisionClip collision: OptionsKind.Combine(ref input.Options, CollisionTrack.Evaluate(Frame(collision))); break;
                    case GravityClip gravity: OptionsKind.Combine(ref input.Options, GravityTrack.Evaluate(Frame(gravity))); break;
                    case DampingClip damping: OptionsKind.Combine(ref input.Options, DampingTrack.Evaluate(Frame(damping))); break;
                }

                TlFrame<T> Frame<T>(T clip) where T : unmanaged
                {
                    var flags = tick == Start ? FrameFlags.ClipStart : FrameFlags.None;
                    if (tick + 1 == End) flags |= FrameFlags.ClipEnd;
                    return new TlFrame<T>(new Frame<TlNoSettings<T>, T>(default, clip, (ushort)tick,
                        (ushort)(End - Start), (ushort)(tick - Start), (ushort)lane, flags));
                }
            }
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
                throw new ArgumentException("Py: put physics inputs on a timeline without markers or transitions.");
            foreach (var output in asset.GetOutputTracks())
            {
                if (output.mutedInHierarchy || output == asset.markerTrack) continue;
                if (!(output is TlTrack track) || track.GetMarkerCount() != 0)
                    throw new ArgumentException($"Py: use ordinary physics tracks with GameObject targets on {output.name}.");
                if (!track.hasClips) continue;
                var target = TlTrack.TargetOf(source, track);
                if (target == null)
                    throw new ArgumentException($"Py: select an explicit Scene Body target on {track.name}.");
                if (!target.TryGetComponent<PySceneBody>(out var body) ||
                    !body.isActiveAndEnabled || body.GetComponentInParent<PySceneWorld>() != world)
                    throw new ArgumentException($"Py: bind {track.name} to an enabled Scene Body in {world.name}.");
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
                    var window = new Window(start, Ticks(item.end), data, body);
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
            if (lanes.Count == 0) throw new ArgumentException("Py: add a supported physics clip.");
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
                if (lane.Track == null || lane.Body == null || lane.Body.Role != lane.Body.BoundRole || lane.Track.mutedInHierarchy ||
                    TlTrack.TargetOf(source, lane.Track) != lane.Body.gameObject)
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
                    clip.Apply(next, i, ref lane.Body.Scene.Commands(lane.Body.Index));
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
