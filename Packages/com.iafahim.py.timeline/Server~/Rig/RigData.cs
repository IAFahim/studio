using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using Py.Character;
using Py.Vehicles;

namespace Py.Timeline;

internal enum RigMode : byte
{
    Static,
    Dynamic,
    Kinematic,
    Character,
    Vehicle
}

internal readonly record struct RigShape(byte Type, V3 Center, V3 Size, Filter Filter, Material Material)
{
    public int Add(ref ShapeStore store)
    {
        var end = new V3(0, Size.y, 0);
        return Type switch
        {
            0 => store.AddBox(Center, Size, Q.Identity),
            1 => store.AddSphere(Center, Size.x),
            2 => store.AddCapsule(Center - end, Center + end, Size.x),
            3 => store.AddCylinder(Center, Q.Identity, Size.x, Size.y),
            _ => throw new InvalidDataException("Unknown Py shape.")
        };
    }
}

internal struct RigCue
{
    public ushort Timeline;
    public int Other;
    public int Target;
    public ContactPolicy Policy;
    public int LastOther;
    public long SentAt;
}

internal sealed class RigActor
{
    public required string Name;
    public RigMode Mode;
    public RigCharacter? Character;
    public RigVehicle? Vehicle;
    public Pose Authored;
    public Pose Initial;
    public RigShape Shape;
    public float Mass;
    public V3 Linear;
    public V3 Angular;
    public float LinearDamping;
    public float AngularDamping;
    public float GravityFactor;
    public bool ReportTriggers;
    public bool OverrideMotion;
    public bool Director;
    public (ushort Timeline, ushort At)[] Starts = [];
    public ushort[] Slots = [];
    public RigCue[] Cues = [];
    public List<ContactSignal>? Signals;
    public RigShape[] Shapes = [];
    public ColliderPreset[] Presets = [];
    public BodyCommands Commands;

    public ColliderPreset Pick(int index)
    {
        if (index == 0) return Commands.Original;
        if ((uint)(index - 1) >= (uint)Presets.Length) throw new InvalidDataException($"Unknown preset {index} on {Name}.");
        return Presets[index - 1];
    }
}

internal sealed class RigData
{
    public readonly int Capacity;
    public readonly int Iterations;
    public readonly int Substeps;
    public readonly uint Rate;
    public readonly V3 Gravity;
    public readonly RigActor[] Actors;
    public readonly int[] OptionOrder;
    public readonly bool HasCues;
    public readonly RigJoint[] Joints;
    public readonly int PlayerCount;
    public readonly int CharacterCount;
    public readonly int CapsuleReceiverCount;
    public readonly int[] ProfileOrder;
    public readonly int[] VehicleOrder;
    public int BodyRows => Actors.Length - CharacterCount - VehicleOrder.Length;

    public RigData(byte[] library, byte[] rig, int timelineCount)
    {
        if (rig.Length < 96 || !SHA256.HashData(rig.AsSpan(0, rig.Length - 32)).AsSpan().SequenceEqual(rig.AsSpan(rig.Length - 32)))
            throw new InvalidDataException("Incomplete or corrupt .pyrig.");
        using var stream = new MemoryStream(rig, 0, rig.Length - 32, false);
        using var r = new BinaryReader(stream);
        uint version = r.ReadUInt32();
        if (version is not (0x31475950u or 0x32475950u or 0x33475950u or 0x34475950u or 0x35475950u or 0x36475950u or 0x37475950u)) throw new InvalidDataException("Unsupported .pyrig version.");
        if (!r.ReadBytes(32).AsSpan().SequenceEqual(library.AsSpan(library.Length - 32)))
            throw new InvalidDataException("The .pyrig belongs to a different .tlib.");
        Rate = r.ReadUInt32();
        if (Rate == 0 || Rate != BinaryPrimitives.ReadUInt32LittleEndian(library.AsSpan(24)))
            throw new InvalidDataException("Mismatched Tl and Py tick rates.");
        Capacity = ReadInt(1, 1 << 20);
        Iterations = ReadInt(1, 16);
        Substeps = ReadInt(1, 8);
        Gravity = Vector();
        int count = Count(130);
        if (count == 0) throw new InvalidDataException("A physics rig needs at least one actor.");
        Actors = new RigActor[count];
        int starts = 0, profiles = 0, vehicles = 0;
        for (int id = 0; id < count; id++)
        {
            var actor = new RigActor { Name = r.ReadString(), Mode = (RigMode)Small(version >= 0x34475950u ? 4 : version == 0x33475950u ? 3 : 2) };
            if (actor.Mode == RigMode.Vehicle)
            {
                vehicles++;
                actor.Initial = Pose();
                actor.Vehicle = Vehicle();
            }
            else if (actor.Mode == RigMode.Character)
            {
                if (vehicles != 0) throw new InvalidDataException("Character rows must precede vehicle rows.");
                CharacterCount++;
                actor.Initial = Pose();
                actor.Character = Character();
                if (version >= 0x37475950u)
                {
                    int length = Count(8);
                    if (length > 0)
                    {
                        CapsuleReceiverCount++;
                        var slots = actor.Character.Capsules = new (float Radius, float Height)[length];
                        for (int i = 0; i < length; i++)
                        {
                            float radius = Number(), height = Number();
                            if (radius <= 0 || height < 2 * radius)
                                throw new InvalidDataException($"Invalid capsule {i + 1} on {actor.Name}.");
                            slots[i] = (radius, height);
                        }
                    }
                }
                if (actor.Character.HasProfile) profiles++;
            }
            else
            {
                if (CharacterCount + vehicles != 0) throw new InvalidDataException("Controller rows must follow body rows.");
                actor.Authored = Pose();
                actor.Initial = Pose();
                actor.Shape = Shape();
                actor.Mass = Number();
                actor.Linear = Vector();
                actor.Angular = Vector();
                actor.LinearDamping = Number();
                actor.AngularDamping = Number();
                actor.GravityFactor = Number();
                actor.ReportTriggers = Small(1) != 0;
                actor.OverrideMotion = Small(1) != 0;
                if (actor.Mode == RigMode.Dynamic && (actor.Mass <= 0 || actor.LinearDamping < 0 || actor.AngularDamping < 0))
                    throw new InvalidDataException($"Invalid motion settings on {actor.Name}.");
            }
            actor.Director = Small(1) != 0;
            actor.Starts = Starts();
            if (!actor.Director && actor.Starts.Length != 0) throw new InvalidDataException($"Missing director on {actor.Name}.");
            starts += actor.Starts.Length;
            actor.Shapes = new RigShape[Count(49)];
            for (int i = 0; i < actor.Shapes.Length; i++) actor.Shapes[i] = Shape();
            bool extended = version >= 0x36475950u;
            actor.Cues = new RigCue[Count(extended ? 26 : 21)];
            HasCues |= actor.Cues.Length != 0;
            for (int i = 0; i < actor.Cues.Length; i++)
            {
                ref var cue = ref actor.Cues[i];
                cue.Timeline = r.ReadUInt16();
                cue.Other = ReadInt(-1, count - 1);
                cue.Target = ReadInt(-1, count - 1);
                cue.Policy = new ContactPolicy
                {
                    OtherLayers = r.ReadUInt32(), InstanceKey = r.ReadUInt32(),
                    When = (PyContactMoment)Small(7), Contacts = (PyContactType)Small(3),
                    Receiver = (PyContactReceiver)Small(2), RequireOther = cue.Other != -1
                };
                if (extended)
                {
                    cue.Policy.Action = (PyContactAction)Small(2);
                    cue.Policy.SignalId = ReadInt(0, int.MaxValue);
                }
                if (cue.Policy.Action == PyContactAction.Signal)
                {
                    if (cue.Timeline != 0 || cue.Policy.SignalId == 0 || cue.Policy.Receiver != PyContactReceiver.Self ||
                        cue.Policy.InstanceKey != 0) throw new InvalidDataException($"Invalid contact signal on {actor.Name}.");
                    actor.Signals ??= new List<ContactSignal>(4);
                }
                else if (cue.Timeline == 0 || cue.Timeline > timelineCount || cue.Policy.SignalId != 0 ||
                    (cue.Policy.Action == PyContactAction.Stop && cue.Policy.InstanceKey != 0))
                    throw new InvalidDataException($"Invalid contact Timeline on {actor.Name}.");
                if (cue.Policy.When == 0 || cue.Policy.Contacts == 0 ||
                    (cue.Policy.Receiver == PyContactReceiver.Target) != (cue.Target != -1))
                    throw new InvalidDataException($"Invalid contact rule on {actor.Name}.");
            }
            Actors[id] = actor;
        }
        OptionOrder = new int[ReadInt(0, count)];
        var seen = new bool[count];
        for (int i = 0; i < OptionOrder.Length; i++)
        {
            int id = ReadInt(0, count - 1);
            if (seen[id] || Actors[id].Character != null || Actors[id].Vehicle != null) throw new InvalidDataException($"Invalid collider binding for actor {id}.");
            OptionOrder[i] = id;
            seen[id] = true;
        }
        Joints = version == 0x31475950u ? [] : new RigJoint[Count(117)];
        int players = count;
        if (Joints.Length > 0) Array.Clear(seen);
        for (int i = 0; i < Joints.Length; i++)
        {
            ref var link = ref Joints[i];
            int owner = ReadInt(-1, count - 1);
            if (owner >= 0 && seen[owner]) throw new InvalidDataException("A rig actor can own only one joint.");
            if (owner >= 0) seen[owner] = true;
            link.Starts = owner < 0 ? Starts() : [];
            starts += link.Starts.Length;
            link.Player = owner < 0 && link.Starts.Length > 0 ? players++ : owner;
            link.BodyA = ReadInt(0, count - 1);
            link.BodyB = ReadInt(0, count - 1);
            if (link.BodyA == link.BodyB) throw new InvalidDataException("The joint endpoints must be different.");
            link.Value = new Joint
            {
                BodyA = Joint.World, BodyB = Joint.World,
                Type = (JointType)Small((int)JointType.Prismatic),
                Enabled = Small(1), EnableLimit = Small(1), EnableMotor = Small(1), EnableDrive = Small(1),
                FrameA = Pose(), FrameB = Pose(),
                MinDistance = Number(), MaxDistance = Number(), LowerAngle = Number(), UpperAngle = Number(),
                MotorSpeed = Number(), MaxMotorTorque = Number(), BreakImpulse = Number(),
                Drive = new JointDrive { TargetPosition = Number(), Stiffness = Number(), Damping = Number(), MaxForce = Number() }
            };
        }
        if (starts == 0) throw new InvalidDataException("The physics rig has no Play On Awake timeline.");
        ProfileOrder = version >= 0x33475950u ? new int[ReadInt(profiles, profiles)] : [];
        if (ProfileOrder.Length > 0) Array.Clear(seen);
        for (int i = 0; i < ProfileOrder.Length; i++)
        {
            int id = ReadInt(0, count - 1);
            if (seen[id] || Actors[id].Character?.HasProfile != true) throw new InvalidDataException("Invalid Platformer profile binding.");
            ProfileOrder[i] = id;
            seen[id] = true;
        }
        VehicleOrder = version >= 0x34475950u ? new int[ReadInt(vehicles, vehicles)] : [];
        if (VehicleOrder.Length > 0) Array.Clear(seen);
        for (int i = 0; i < VehicleOrder.Length; i++)
        {
            int id = ReadInt(0, count - 1);
            if (seen[id] || Actors[id].Vehicle == null) throw new InvalidDataException("Invalid vehicle binding.");
            VehicleOrder[i] = id;
            seen[id] = true;
        }
        foreach (var actor in Actors)
        {
            if (version >= 0x35475950u)
            {
                actor.Slots = new ushort[Count(2)];
                for (int i = 0; i < actor.Slots.Length; i++) actor.Slots[i] = Timeline();
                if (!actor.Director && actor.Slots.Length != 0) throw new InvalidDataException($"Timeline slots without a director on {actor.Name}.");
                foreach (var start in actor.Starts)
                    if (Array.IndexOf(actor.Slots, start.Timeline) < 0) throw new InvalidDataException($"Missing startup slot on {actor.Name}.");
            }
            else
            {
                actor.Slots = new ushort[actor.Starts.Length];
                for (int i = 0; i < actor.Slots.Length; i++) actor.Slots[i] = actor.Starts[i].Timeline;
            }
        }
        PlayerCount = players;
        if (stream.Position != stream.Length) throw new InvalidDataException("Unexpected bytes at end of .pyrig.");

        (ushort Timeline, ushort At)[] Starts()
        {
            var items = new (ushort, ushort)[Count(4)];
            for (int i = 0; i < items.Length; i++) items[i] = (Timeline(), r.ReadUInt16());
            return items;
        }

        int Count(int bytes) => ReadInt(0, (int)(stream.Length - stream.Position - sizeof(int)) / bytes);

        int ReadInt(int min, int max)
        {
            int value = r.ReadInt32();
            return value >= min && value <= max ? value : throw new InvalidDataException("Rig count or index is out of range.");
        }

        byte Small(int max)
        {
            byte item = r.ReadByte();
            return item <= max ? item : throw new InvalidDataException("Unknown rig option.");
        }

        ushort Timeline()
        {
            ushort value = r.ReadUInt16();
            return value > 0 && value <= timelineCount ? value : throw new InvalidDataException("Missing timeline in .tlib.");
        }

        float Number()
        {
            float value = r.ReadSingle();
            return float.IsFinite(value) ? value : throw new InvalidDataException("Invalid numeric field in .pyrig.");
        }

        V3 Vector() => new(Number(), Number(), Number());

        Pose Pose()
        {
            var p = Vector();
            var q = new Q(Number(), Number(), Number(), Number());
            if (MathF.Abs(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w - 1f) > 0.0001f)
                throw new InvalidDataException("Expected a unit quaternion in .pyrig.");
            return new Pose(q, p);
        }

        RigVehicle Vehicle()
        {
            var v = new RigVehicle
            {
                HalfExtents = Vector(), CenterOfMass = Vector(),
                Filter = new Filter(r.ReadUInt32(), r.ReadUInt32(), r.ReadInt32()),
                Mass = Number(), LinearDamping = Number(), AngularDamping = Number()
            };
            if (v.Mass <= 0 || v.HalfExtents.x <= 0 || v.HalfExtents.y <= 0 || v.HalfExtents.z <= 0 ||
                v.LinearDamping < 0 || v.AngularDamping < 0)
                throw new InvalidDataException("Invalid vehicle chassis.");
            int limit = (int)((stream.Length - stream.Position) / 4);
            v.Spec = new VehicleSpec
            {
                Substeps = ReadInt(1, 48), Dimensions = Vector(),
                VirtualScale = Number(), EngineMaxAngularVelocity = Number(), EngineIdleAngularVelocity = Number(),
                EngineMaxTorque = Number(), EngineInertia = Number(), EngineSpeedSource = (EngineSpeedSource)Small(2),
                EngineStartsOnThrottle = Small(1) != 0, AutomaticTransmission = Small(1) != 0, SwapThrottleAndBrakeInReverse = Small(1) != 0,
                FinalDriveRatio = Number(), ShiftUpAngularVelocity = Number(), ShiftDownAngularVelocity = Number(),
                SteerSpeed = Number(), SteerSensitivityLowSpeed = Number(), SteerSensitivityHighSpeed = Number(),
                SteerSensitivityReferenceSpeed = Number(), MaxBrakeTorque = Number(), SpeedLimit = Number(),
                DragCoefficient = Number(), DragOffset = Vector(), DownforceCoefficient = Number(), DownforceOffset = Vector(),
                TorqueCurveCount = ReadInt(1, limit), ForwardGearCount = ReadInt(1, limit), ReverseGearCount = ReadInt(1, limit)
            };
            ref var s = ref v.Spec;
            s.ForwardGearStart = s.TorqueCurveCount;
            s.ReverseGearStart = s.ForwardGearStart + s.ForwardGearCount;
            int length = s.ReverseGearStart + s.ReverseGearCount;
            if (length > (stream.Length - stream.Position) / 4 || s.EngineInertia <= 0 || s.EngineMaxAngularVelocity <= 0 ||
                s.FinalDriveRatio <= 0 || s.VirtualScale <= 0)
                throw new InvalidDataException("Invalid engine or gearbox table.");
            v.Table = new float[length];
            for (int i = 0; i < length; i++) v.Table[i] = Number();
            s.WheelCount = ReadInt(1, VehicleSimulation.MaxWheelsPerVehicle);
            v.Wheels = new WheelSpec[s.WheelCount];
            for (int i = 0; i < s.WheelCount; i++)
            {
                var mount = Pose();
                var wheel = new WheelSpec
                {
                    SuspensionPosition = mount.pos, SuspensionRotation = mount.rot,
                    Radius = Number(), Width = Number(), Mass = Number(), SuspensionMaxLength = Number(),
                    SpringStiffness = Number(), SpringDamping = Number(), AntiRollStiffness = Number(),
                    Friction = new FrictionCurve(Number(), Number(), Number(), Number()), FrictionCircleStrength = Number(),
                    AxlePair = ReadInt(-1, s.WheelCount - 1), MaxSteerAngle = Number(), Ackermann = Number(),
                    MotorShare = Number(), BrakeShare = Number(), HandbrakeShare = Number(), SpinResistanceTorque = Number(),
                    Filter = new Filter(r.ReadUInt32(), r.ReadUInt32(), r.ReadInt32()), Shape = WheelShapes.Ray
                };
                if (wheel.Radius <= 0 || wheel.Width <= 0 || wheel.Mass <= 0 || wheel.SuspensionMaxLength <= 0)
                    throw new InvalidDataException("Invalid raycast wheel.");
                v.Wheels[i] = wheel;
            }
            return v;
        }

        RigCharacter Character()
        {
            var c = new RigCharacter
            {
                Radius = Number(), Height = Number(),
                Filter = new Filter(r.ReadUInt32(), r.ReadUInt32(), r.ReadInt32()),
                Gravity = Vector()
            };
            if (c.Radius <= 0 || c.Height < 2 * c.Radius) throw new InvalidDataException("Invalid character capsule.");
            c.Properties = new CharacterProperties
            {
                EvaluateGrounding = Small(1) != 0,
                SnapToGround = Small(1) != 0,
                GroundSnappingDistance = Number(),
                EnhancedGroundPrecision = Small(1) != 0,
                MaxGroundedSlopeDotProduct = Number(),
                DetectMovementCollisions = Small(1) != 0,
                DecollideFromOverlaps = Small(1) != 0,
                ProjectVelocityOnInitialOverlaps = Small(1) != 0,
                MaxContinuousCollisionsIterations = r.ReadByte(),
                MaxOverlapDecollisionIterations = r.ReadByte(),
                DiscardMovementWhenExceedMaxIterations = Small(1) != 0,
                KillVelocityWhenExceedMaxIterations = Small(1) != 0,
                DetectObstructionsForParentBodyMovement = Small(1) != 0,
                SimulateDynamicBody = Small(1) != 0,
                Mass = Number(),
            };
            c.Control = new BasicControlParams
            {
                RotationSharpness = Number(),
                GroundMaxSpeed = Number(),
                GroundedMovementSharpness = Number(),
                AirAcceleration = Number(),
                AirMaxSpeed = Number(),
                AirDrag = Number(),
                JumpSpeed = Number(),
                PreventAirAccelerationAgainstUngroundedHits = Small(1) != 0,
                RotateWithParent = Small(1) != 0,
            };
            c.Steps = new StepParams
            {
                StepHandling = Small(1) != 0,
                MaxStepHeight = Number(),
                ExtraStepChecksDistance = Number(),
                CharacterWidthForStepGroundingCheck = Number(),
                PreventGroundingWhenMovingTowardsNoGrounding = Small(1) != 0,
                HasMaxDownwardSlopeChangeAngle = Small(1) != 0,
                MaxDownwardSlopeChangeAngle = Number(),
                ConstrainVelocityToGroundPlane = Small(1) != 0,
            };
            c.HasProfile = Small(1) != 0;
            if (!c.HasProfile) return c;
            c.CrouchHeight = Number();
            c.Settings = new PlatformerParams
            {
                Abilities = (PlatformerAbilities)r.ReadUInt16(),
                GroundMaxSpeed = Number(),
                GroundSharpness = Number(),
                CrouchMaxSpeed = Number(),
                AirAcceleration = Number(),
                AirMaxSpeed = Number(),
                AirDrag = Number(),
                RotationSharpness = Number(),
                UpSharpness = Number(),
                Radius = Number(),
                CenterHeight = Number(),
                JumpSpeed = Number(),
                AirJumpSpeed = Number(),
                HeldJumpAcceleration = Number(),
                MaxHeldJumpTime = Number(),
                CoyoteTime = Number(),
                JumpBufferTime = Number(),
                AirJumps = r.ReadByte(),
                AirDashes = r.ReadByte(),
                ClimbTag = r.ReadByte(),
                JumpPadTag = r.ReadByte(),
                DashSpeed = Number(),
                DashDuration = Number(),
                DashCooldown = Number(),
                DashEndSpeed = Number(),
                WallRunMinSpeed = Number(),
                WallRunMaxTime = Number(),
                WallRunGravityFactor = Number(),
                WallRunVerticalDrag = Number(),
                WallReach = Number(),
                WallMaxUpDot = Number(),
                WallJumpOut = Number(),
                WallJumpUp = Number(),
                WallCooldown = Number(),
                LedgeHandHeight = Number(),
                LedgeAbove = Number(),
                LedgeBelow = Number(),
                LedgeReach = Number(),
                LedgeInset = Number(),
                LedgeMaxRiseSpeed = Number(),
                LedgeClimbSpeed = Number(),
                LedgeMinHang = Number(),
                ClimbSpeed = Number(),
                ClimbReach = Number(),
                ClimbJumpOut = Number(),
                ClimbJumpUp = Number(),
                SwimMaxSpeed = Number(),
                SwimSharpness = Number(),
                SwimUpSpeed = Number(),
                SwimDrag = Number(),
                Buoyancy = Number(),
                SubmergeDepth = Number(),
                SwimSurfaceDepth = Number(),
                SwimJumpSpeed = Number(),
                SwimJumpDepth = Number(),
                FlyMaxSpeed = Number(),
                FlySharpness = Number(),
                JumpPadSpeed = Number(),
                RopeRange = Number(),
                RopeAirAcceleration = Number(),
                RopeJumpSpeed = Number(),
                GlideFallSpeed = Number(),
                GlideSpeed = Number(),
                GlideSharpness = Number(),
                GlideTurnRate = Number(),
                GlideGravityFactor = Number(),
                GlideBrake = Number(),
                RollSpeed = Number(),
                RollDuration = Number(),
                RollCooldown = Number(),
                RollFriction = Number(),
                RollMaxSpeed = Number(),
                RollTurnRate = Number(),
                ShimmySpeed = Number(),
                ShimmyLead = Number(),
                ShimmyMinNormalDot = Number(),
            };
            if (c.CrouchHeight <= 0 || c.Settings.Radius != c.Radius || (c.Settings.Abilities & ~PlatformerAbilities.All) != 0)
                throw new InvalidDataException("Invalid Platformer profile.");
            return c;
        }

        RigShape Shape()
        {
            byte type = Small(3);
            var center = Vector();
            var size = Vector();
            var filter = new Filter(r.ReadUInt32(), r.ReadUInt32(), r.ReadInt32());
            var material = new Material
            {
                Friction = Number(), Restitution = Number(), FrictionCombine = (CombinePolicy)Small(3),
                RestitutionCombine = (CombinePolicy)Small(3), Response = (CollisionResponse)Small(3), CustomTags = r.ReadByte()
            };
            if (size.x <= 0 || (type == 0 && (size.y <= 0 || size.z <= 0)) || (type == 2 && size.y < 0) ||
                (type == 3 && size.y <= 0) || material.Friction < 0 || material.Restitution is < 0 or > 1)
                throw new InvalidDataException("Invalid collider dimensions or material in .pyrig.");
            return new RigShape(type, center, size, filter, material);
        }
    }
}
