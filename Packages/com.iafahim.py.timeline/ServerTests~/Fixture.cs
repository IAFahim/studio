using Tl;
using Tl.Gen.Tlb;
using Tl.Mathematics;

namespace Py.Timeline.ServerTests;

static class Fixture
{
    public static byte[] Bake(bool loop = false)
    {
        var action = new TypedTimeline { Name = "action", Duration = 12, Loops = loop };
        Add<ImpulseTrack, ImpulseClip>(action, 0, 1, new() { NewtonSeconds = new float3(1, 0, 0) });
        Add<ForceTrack, ForceClip>(action, 0, 4, new() { Newtons = new float3(60, 0, 0) });
        Add<TorqueTrack, TorqueClip>(action, 1, 3, new() { NewtonMetres = new float3(0, 12, 0) });
        Add<AngularImpulseTrack, AngularImpulseClip>(action, 1, 2, new() { NewtonMetreSeconds = new float3(0, 0.1f, 0) });
        Add<VelocityChangeTrack, VelocityChangeClip>(action, 2, 3, new() { MetresPerSecond = new float3(0, 0, 1) });
        Add<GravityTrack, GravityClip>(action, 0, 5, new() { Factor = 0 });
        Add<DampingTrack, DampingClip>(action, 0, 5, new() { Linear = 0, Angular = 0 });
        Add<ShapeTrack, ShapeClip>(action, 0, 1, new() { Preset = 1 });
        Add<ColliderTrack, ColliderClip>(action, 1, 4, new() { Preset = 1 });
        Add<CollisionTrack, CollisionClip>(action, 2, 4, new() { Response = CollisionResponse.RaiseTriggerEvents });
        Add<SurfaceTrack, SurfaceClip>(action, 5, 7, new() { Preset = 2 });
        Add<LayersTrack, LayersClip>(action, 5, 7, new() { Preset = 2 });
        Add<AccelerationTrack, AccelerationClip>(action, 0, 4, new() { Throttle = 0.8f });
        Add<BrakeTrack, BrakeClip>(action, 1, 3, new() { Pressure = 0.6f });
        Add<SteeringTrack, SteeringClip>(action, 1, 3, new() { Turn = -0.5f });
        Add<HandbrakeTrack, HandbrakeClip>(action, 2, 3, new() { Pressure = 1 });
        Add<MovementTrack, MovementClip>(action, 0, 3, new() { Right = 3, Forward = 4 });
        Add<JumpTrack, JumpClip>(action, 5, 6, default);
        Add<DashTrack, DashClip>(action, 5, 6, default);
        Add<RollTrack, RollClip>(action, 1, 3, default);
        Add<InteractTrack, InteractClip>(action, 1, 3, default);
        Add<ToggleFlightTrack, ToggleFlightClip>(action, 2, 4, default);
        Add<HoldJumpTrack, HoldJumpClip>(action, 1, 3, default);
        Add<CrouchTrack, CrouchClip>(action, 2, 4, default);
        Add<LookTrack, LookClip>(action, 2, 5, new() { Up = 3, Forward = 4 });
        Add<JointMotorTrack, JointMotorClip>(action, 0, 1, new() { Speed = 90, MaxEffort = 40, Hold = true });
        Add<JointResetTrack, JointResetClip>(action, 2, 3, default);
        Add<JointServoTrack, JointServoClip>(action, 3, 5, new() { Target = -20, Stiffness = 50, Damping = 6, MaxEffort = 30 });
        Add<JointLimitsTrack, JointLimitsClip>(action, 3, 5, new() { Minimum = -25, Maximum = 30 });
        Add<JointEnabledTrack, JointEnabledClip>(action, 5, 6, new() { Enabled = false });
        var platform = new TypedTimeline { Name = "platform", Duration = 12, Loops = loop };
        Add<PlatformMoveTrack, PlatformMoveClip>(platform, 1, 4, new() { ToOffset = new float3(0, 2, 0) });
        Add<PlatformRotateTrack, PlatformRotateClip>(platform, 2, 5, new() { ToDegrees = new float3(0, 90, 0), Hold = true });
        var response = new TypedTimeline { Name = "response", Duration = 2 };
        Add<VelocityChangeTrack, VelocityChangeClip>(response, 0, 1, new() { MetresPerSecond = new float3(0, 2, 0) });
        var manifest = LibraryBake.Manifest(["action", "platform", "response"], [], 60);
        var kinds = LibraryBake.Kinds([typeof(ForceTrack).Assembly]);
        var parts = new List<LibraryPart>();
        foreach (var definition in new[] { action, platform, response })
        {
            var tlb = LibraryBake.BakeTyped(definition, manifest);
            parts.Add(new LibraryPart
            {
                Name = definition.Name!,
                Tlb = tlb,
                Kinds = LibraryBake.KindPayload(definition.Name!, tlb, kinds)
            });
        }
        var settings = LibrarySettings.Default;
        settings.StackDepth = 2;
        return LibraryAssembler.Assemble(parts, 60, settings);
    }

    internal static unsafe void Add<TTrack, TClip>(TypedTimeline timeline, uint start, uint end, TClip value)
        where TClip : unmanaged where TTrack : struct, ITlTrack<TClip>
    {
        var track = new TypedTrack { Name = typeof(TTrack).Name, Type = typeof(TlNoSettings<TClip>) };
        track.Clips.Add(new TypedClip
        {
            Start = start, End = end, Type = typeof(TClip),
            Data = new ReadOnlySpan<byte>(&value, sizeof(TClip)).ToArray()
        });
        timeline.Tracks.Add(track);
    }
}
