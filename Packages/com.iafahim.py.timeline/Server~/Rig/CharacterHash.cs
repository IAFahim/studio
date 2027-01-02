using Py.Character;
using Tl;

namespace Py.Timeline;

internal static class CharacterHash
{
    internal static void Append(ref TlStateHash hash, in CharacterState state)
    {
        hash.Column(state.Pose);
        hash.Column(state.RelativeVelocity);
        hash.Column(state.ParentVelocity);
        hash.Column(state.ParentLocalAnchorPoint);
        hash.Column(state.ExternalAcceleration);
        hash.Column(state.GroundingUp);
        Append(ref hash, state.GroundHit);
        hash.Column(state.RotationFromParent);
        hash.Int(state.Parent);
        hash.Int(state.PreviousParent);
        hash.Float(state.LastDt);
        hash.Word(Pack(One(state.IsGrounded), One(state.WasGroundedBeforeCharacterUpdate)));
    }

    internal static void Append(ref TlStateHash hash, in CharacterProperties properties)
    {
        hash.Word(Pack(One(properties.EvaluateGrounding), One(properties.SnapToGround)));
        hash.Float(properties.GroundSnappingDistance);
        hash.Word(One(properties.EnhancedGroundPrecision));
        hash.Float(properties.MaxGroundedSlopeDotProduct);
        hash.Word(Pack(One(properties.DetectMovementCollisions), One(properties.DecollideFromOverlaps),
            One(properties.ProjectVelocityOnInitialOverlaps), properties.MaxContinuousCollisionsIterations));
        hash.Word(Pack(properties.MaxOverlapDecollisionIterations, One(properties.DiscardMovementWhenExceedMaxIterations),
            One(properties.KillVelocityWhenExceedMaxIterations), One(properties.DetectObstructionsForParentBodyMovement)));
        hash.Word(One(properties.SimulateDynamicBody));
        hash.Float(properties.Mass);
    }

    internal static void Append(ref TlStateHash hash, in CharacterRestState rest)
    {
        hash.Column(rest.Pose);
        hash.Word(0);
        hash.Column(rest.Stamp);
        hash.Int(rest.Frames);
        hash.Word(0);
    }

    internal static void Append(ref TlStateHash hash, in StatefulHit stateful)
    {
        hash.Word((byte)stateful.State);
        Append(ref hash, stateful.Hit.Hit);
        hash.Word(Pack(One(stateful.Hit.WasCharacterGroundedOnHitEnter), One(stateful.Hit.IsGroundedOnHit)));
        hash.Column(stateful.Hit.CharacterVelocityBeforeHit);
        hash.Column(stateful.Hit.CharacterVelocityAfterHit);
    }

    static void Append(ref TlStateHash hash, in BasicHit hit)
    {
        hash.Int(hit.Body);
        hash.Int(hit.SubKey);
        hash.Column(hit.Position);
        hash.Column(hit.Normal);
        hash.Word(hit.Material);
    }

    static byte One(bool value) => value ? (byte)1 : (byte)0;

    static uint Pack(byte first, byte second, byte third = 0, byte fourth = 0) =>
        first | (uint)second << 8 | (uint)third << 16 | (uint)fourth << 24;
}
