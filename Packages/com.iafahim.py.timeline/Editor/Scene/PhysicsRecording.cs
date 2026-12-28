using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Tl;

namespace Py.Timeline
{
    public sealed class PhysicsRecording
    {
        internal sealed class FileData
        {
            public int Version;
            public uint Rate;
            public int Duration;
            public Actor[] Actors = Array.Empty<Actor>();
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public Link[] Joints = Array.Empty<Link>();
            public Binding[] Tracks = Array.Empty<Binding>();
        }

        internal sealed class Link
        {
            public string Key = string.Empty;
            public string BodyA = string.Empty;
            public string BodyB = string.Empty;
            public Pose Pivot;
            public bool Slider;
        }

        internal sealed class Actor
        {
            public string Key = string.Empty;
            public PhysicsActor Body;
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
#nullable enable annotations
            public PhysicsProfile? Profile;
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public PhysicsVehicle? Vehicle;
#nullable restore annotations
        }

        internal sealed class Binding
        {
            public string Target = string.Empty;
            public string Kind = string.Empty;
            public Clip[] Clips = Array.Empty<Clip>();
        }

        internal sealed class Clip
        {
            public int Start;
            public int End;
            public JsonElement Value;
        }

        sealed class CurveConverter : JsonConverter<TlCurve>
        {
            public override TlCurve Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            {
                if (reader.TokenType != JsonTokenType.StartArray) throw new JsonException("Expected a sampled Py curve.");
                TlCurve result = default;
                for (int i = 0; i < TlCurve.Samples; i++)
                {
                    if (!reader.Read() || reader.TokenType != JsonTokenType.Number) throw new JsonException("Missing curve sample.");
                    result[i] = reader.GetSingle();
                }
                if (!reader.Read() || reader.TokenType != JsonTokenType.EndArray) throw new JsonException("Too many curve samples.");
                return result;
            }

            public override void Write(Utf8JsonWriter writer, TlCurve curve, JsonSerializerOptions options)
            {
                writer.WriteStartArray();
                for (int i = 0; i < TlCurve.Samples; i++) writer.WriteNumberValue(curve[i]);
                writer.WriteEndArray();
            }
        }

        internal static JsonSerializerOptions Settings() => new JsonSerializerOptions
        {
            IncludeFields = true,
            IgnoreReadOnlyProperties = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true,
            Converters = { new CurveConverter(), new JsonStringEnumConverter(allowIntegerValues: false) }
        };

        static Type TypeOf(string kind) => kind switch
        {
            nameof(AccelerationClip) => typeof(AccelerationClip),
            nameof(BrakeClip) => typeof(BrakeClip),
            nameof(SteeringClip) => typeof(SteeringClip),
            nameof(HandbrakeClip) => typeof(HandbrakeClip),
            nameof(MovementClip) => typeof(MovementClip),
            nameof(JumpClip) => typeof(JumpClip),
            nameof(DashClip) => typeof(DashClip),
            nameof(RollClip) => typeof(RollClip),
            nameof(InteractClip) => typeof(InteractClip),
            nameof(ToggleFlightClip) => typeof(ToggleFlightClip),
            nameof(HoldJumpClip) => typeof(HoldJumpClip),
            nameof(CrouchClip) => typeof(CrouchClip),
            nameof(LookClip) => typeof(LookClip),
            nameof(PlatformMoveClip) => typeof(PlatformMoveClip),
            nameof(PlatformRotateClip) => typeof(PlatformRotateClip),
            nameof(ForceClip) => typeof(ForceClip),
            nameof(TorqueClip) => typeof(TorqueClip),
            nameof(ImpulseClip) => typeof(ImpulseClip),
            nameof(AngularImpulseClip) => typeof(AngularImpulseClip),
            nameof(VelocityChangeClip) => typeof(VelocityChangeClip),
            nameof(ColliderClip) => typeof(ColliderClip),
            nameof(ShapeClip) => typeof(ShapeClip),
            nameof(SurfaceClip) => typeof(SurfaceClip),
            nameof(LayersClip) => typeof(LayersClip),
            nameof(CollisionClip) => typeof(CollisionClip),
            nameof(GravityClip) => typeof(GravityClip),
            nameof(DampingClip) => typeof(DampingClip),
            nameof(JointEnabledClip) => typeof(JointEnabledClip),
            nameof(JointMotorClip) => typeof(JointMotorClip),
            nameof(JointServoClip) => typeof(JointServoClip),
            nameof(JointLimitsClip) => typeof(JointLimitsClip),
            nameof(JointResetClip) => typeof(JointResetClip),
            _ => throw new InvalidDataException("Unknown Py scene track: " + kind)
        };

        readonly PhysicsActor[] actors;
        readonly PhysicsJoint[] joints;
        readonly int[] targets;
        readonly PhysicsWindow[][] windows;

        public int Duration { get; }
        public uint Rate { get; }
        public IReadOnlyList<string> Keys { get; }

        PhysicsRecording(FileData file, JsonSerializerOptions settings)
        {
            if (file.Joints == null || file.Version is < 1 or > 4 || file.Rate == 0 || file.Duration < 1 || file.Duration > ushort.MaxValue ||
                file.Actors == null || file.Actors.Length == 0 || file.Tracks == null || file.Tracks.Length == 0 ||
                file.Tracks.Length > ushort.MaxValue)
                throw new InvalidDataException("Expected a supported Py scene, with actors, tracks, a tick rate and up to 65535 ticks.");
            Duration = file.Duration;
            Rate = file.Rate;
            var names = new string[file.Actors.Length];
            Keys = Array.AsReadOnly(names);
            var lookup = new Dictionary<string, int>(StringComparer.Ordinal);
            actors = new PhysicsActor[names.Length];
            bool hasProfile = false, hasVehicle = false;
            for (int i = 0; i < actors.Length; i++)
            {
                var row = file.Actors[i];
                if (row == null || string.IsNullOrWhiteSpace(row.Key) || !lookup.TryAdd(row.Key, i))
                    throw new InvalidDataException("Use a unique nonempty path for every Scene Body.");
                var pose = row.Body.Start;
                float norm = pose.rot.x * pose.rot.x + pose.rot.y * pose.rot.y + pose.rot.z * pose.rot.z + pose.rot.w * pose.rot.w;
                if (!float.IsFinite(pose.pos.x) || !float.IsFinite(pose.pos.y) || !float.IsFinite(pose.pos.z) ||
                    !(MathF.Abs(norm - 1) < 0.001f))
                    throw new InvalidDataException($"Use a finite position and a unit quaternion for {row.Key}.");
                names[i] = row.Key;
                actors[i] = row.Body;
                if (row.Vehicle != null)
                {
                    if (row.Profile != null) throw new InvalidDataException($"Choose one controller on {row.Key}.");
                    actors[i] = row.Body.WithVehicle(row.Vehicle);
                    hasVehicle = true;
                }
                if (row.Profile != null)
                {
                    actors[i] = row.Body.WithPlatformer(row.Profile);
                    hasProfile = true;
                }
            }
            if (file.Version != (hasVehicle ? 4 : hasProfile ? 3 : file.Joints.Length == 0 ? 1 : 2))
                throw new InvalidDataException("Use version 1 for bodies, 2 for joints 3 for Platformer profiles and 4 for vehicles.");
            var links = new Dictionary<string, int>(StringComparer.Ordinal);
            joints = new PhysicsJoint[file.Joints.Length];
            for (int i = 0; i < joints.Length; i++)
            {
                var row = file.Joints[i];
                if (row == null || string.IsNullOrWhiteSpace(row.Key) || !links.TryAdd(row.Key, i) ||
                    row.BodyA == null || row.BodyB == null || !lookup.TryGetValue(row.BodyA, out int a) ||
                    !lookup.TryGetValue(row.BodyB, out int b))
                    throw new InvalidDataException("Give each joint a unique path and two Scene Body paths.");
                joints[i] = new PhysicsJoint { BodyA = a, BodyB = b, Pivot = row.Pivot, Slider = row.Slider };
                joints[i].Build(actors);
            }
            targets = new int[file.Tracks.Length];
            windows = new PhysicsWindow[targets.Length][];
            var seen = new HashSet<(int, Type)>();
            for (int i = 0; i < targets.Length; i++)
            {
                var track = file.Tracks[i];
                if (track == null || track.Target == null) throw new InvalidDataException("Missing Scene World target.");
                var type = TypeOf(track.Kind);
                bool joint = PhysicsWindow.IsJoint(type);
                if (!(joint ? links : lookup).TryGetValue(track.Target, out int target))
                    throw new InvalidDataException($"Check the target of {track.Kind} on {track.Target}.");
                if (!seen.Add((target, type)) || track.Clips == null || track.Clips.Length == 0)
                    throw new InvalidDataException($"Use one nonempty {track.Kind} track on {track.Target}.");
                targets[i] = joint ? ~target : target;
                var lane = windows[i] = new PhysicsWindow[track.Clips.Length];
                int prior = 0;
                for (int j = 0; j < lane.Length; j++)
                {
                    var clip = track.Clips[j];
                    if (clip == null || clip.Start < prior || clip.Start >= Duration || clip.End <= clip.Start ||
                        clip.Value.ValueKind != JsonValueKind.Object)
                        throw new InvalidDataException($"Check clip order and bounds for {track.Kind} on {track.Target}.");
                    var value = clip.Value.Deserialize(type, settings) ?? throw new InvalidDataException("Missing Py clip data.");
                    var window = new PhysicsWindow(clip.Start, clip.End, value, joint ? default : actors[target], track.Kind);
                    if (window.End != clip.End) throw new InvalidDataException("Use exactly one tick for a pulse.");
                    lane[j] = window;
                    prior = window.End;
                }
            }
        }

        public static PhysicsRecording Read(string json)
        {
            var settings = Settings();
            var file = JsonSerializer.Deserialize<FileData>(json, settings) ?? throw new InvalidDataException("Missing Py scene.");
            return new PhysicsRecording(file, settings);
        }

        internal PhysicsPlayback Open() => new PhysicsPlayback(actors, Rate, joints);

        public void Replay(Action<int, PhysicsPlayback> afterStep)
        {
            if (afterStep == null) throw new ArgumentNullException(nameof(afterStep));
            using var playback = Open();
            var cursors = new int[windows.Length];
            for (int tick = 0; tick < Duration; tick++)
            {
                for (int i = 0; i < windows.Length; i++)
                {
                    int cursor = cursors[i];
                    if (cursor == windows[i].Length) continue;
                    var window = windows[i][cursor];
                    if (tick < window.Start) continue;
                    int target = targets[i];
                    if (target < 0) window.Apply(tick, i, ref playback.JointInput(~target));
                    else if (window.Ability) window.Apply(tick, i, ref playback.Abilities(target));
                    else window.Apply(tick, i, ref playback.Input(target));
                    if (tick + 1 == window.End) cursors[i]++;
                }
                playback.Step();
                afterStep(tick, playback);
            }
        }
    }
}
