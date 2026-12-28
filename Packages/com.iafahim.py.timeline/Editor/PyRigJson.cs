#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Tl;

namespace Py.Timeline
{
    internal sealed class PyRigJson
    {
        readonly BinaryReader? source;
        readonly BinaryWriter? target;
        readonly TimelineWorld library;
        readonly string[] keys;

        PyRigJson(TimelineWorld library, string[] keys, BinaryReader? source, BinaryWriter? target)
        {
            this.library = library;
            this.keys = keys;
            this.source = source;
            this.target = target;
            CheckKeys(keys);
        }

        static void CheckKeys(string[] paths)
        {
            if (paths.Any(string.IsNullOrWhiteSpace) || paths.Distinct(StringComparer.Ordinal).Count() != paths.Length)
                throw new InvalidDataException("Use unique, nonempty hierarchy paths for actors and joint owners.");
        }

        internal static string Export(byte[] bytes, byte[] rig, string[] actors, string[] joints)
        {
            using var world = new TimelineWorld(bytes);
            using var reader = new BinaryReader(new MemoryStream(rig));
            var root = new JsonObject();
            new PyRigJson(world, actors, reader, null).Transfer(root, bytes, joints);
            if (reader.BaseStream.Position != rig.Length - 32)
                throw new InvalidDataException("Unexpected physics rig layout.");
            var json = root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
            if (!Build(bytes, json).SequenceEqual(rig))
                throw new InvalidDataException("JSON did not preserve the baked physics rig.");
            return json;
        }

        internal static byte[] Build(byte[] bytes, string json)
        {
            var root = JsonNode.Parse(json)!.AsObject();
            var actors = root["actors"]!.AsArray().Select(row => row!["key"]!.GetValue<string>()).ToArray();
            using var world = new TimelineWorld(bytes);
            using var data = new MemoryStream();
            using var writer = new BinaryWriter(data);
            new PyRigJson(world, actors, null, writer).Transfer(root, bytes, null);
            using var hash = SHA256.Create();
            writer.Write(hash.ComputeHash(data.ToArray()));
            return data.ToArray();
        }

        JsonNode? Field(JsonObject row, string name, JsonNode? value)
        {
            if (source != null) row.Add(name, value);
            if (!row.TryGetPropertyValue(name, out var item)) throw new InvalidDataException("Missing field " + name);
            return item;
        }

        JsonObject Child(JsonObject row, string name) => Field(row, name, new JsonObject())!.AsObject();

        JsonArray ArrayField(JsonObject row, string name, int? fixedSize = null)
        {
            var items = Field(row, name, new JsonArray())!.AsArray();
            if (source != null)
            {
                int count = fixedSize ?? source.ReadInt32();
                for (int i = 0; i < count; i++) items.Add(fixedSize.HasValue ? null : new JsonObject());
            }
            else if (!fixedSize.HasValue) target!.Write(items.Count);
            else if (items.Count != fixedSize) throw new InvalidDataException("Wrong length for " + name);
            return items;
        }

        void Rows(JsonObject row, string name, Action<JsonObject> visit)
        {
            foreach (var item in ArrayField(row, name)) visit(item!.AsObject());
        }

        int Integer(JsonObject row, string name)
        {
            int value = Field(row, name, source?.ReadInt32())!.GetValue<int>();
            target?.Write(value);
            return value;
        }

        void Mask(JsonObject row, string name)
        {
            uint value = Field(row, name, source?.ReadUInt32())!.GetValue<uint>();
            target?.Write(value);
        }

        int Small(JsonObject row, string name, bool wide = false)
        {
            int value = Field(row, name, wide ? (int?)source?.ReadUInt16() : source?.ReadByte())!.GetValue<int>();
            if (wide) target?.Write(checked((ushort)value));
            else target?.Write(checked((byte)value));
            return value;
        }

        bool Flag(JsonObject row, string name)
        {
            bool value = Field(row, name, source?.ReadBoolean())!.GetValue<bool>();
            target?.Write(value);
            return value;
        }

        void Numbers(JsonObject row, string names)
        {
            foreach (var name in names.Split(' '))
            {
                float value = Field(row, name, source?.ReadSingle())!.GetValue<float>();
                target?.Write(value);
            }
        }

        void Vector(JsonObject row, string name, int length = 3)
        {
            var items = ArrayField(row, name, length);
            for (int i = 0; i < length; i++)
            {
                if (source != null) items[i] = source.ReadSingle();
                else target!.Write(items[i]!.GetValue<float>());
            }
        }

        void Pose(JsonObject row, string name)
        {
            var pose = Child(row, name);
            Vector(pose, "position");
            Vector(pose, "rotation", 4);
        }

        void Filter(JsonObject row)
        {
            Mask(row, "belongsTo");
            Mask(row, "collidesWith");
            Integer(row, "groupIndex");
        }

        void Shape(JsonObject row)
        {
            Small(row, "shape");
            Vector(row, "center");
            Vector(row, "size");
            Filter(row);
            Numbers(row, "friction restitution");
            Small(row, "frictionCombine");
            Small(row, "restitutionCombine");
            Small(row, "response");
            Small(row, "customTags");
        }

        void Timeline(JsonObject row)
        {
            if (source != null)
            {
                ushort id = source.ReadUInt16();
                row.Add("timeline", id == 0 ? null : library.NameOf(id));
                return;
            }
            string? name = Field(row, "timeline", null)?.GetValue<string>();
            ushort value = name == null ? (ushort)0 : library.Find(name);
            if (name != null && value == 0) throw new InvalidDataException("Unknown timeline " + name);
            target!.Write(value);
        }

        int Reference(JsonObject row, string name)
        {
            int index = source?.ReadInt32() ?? -1;
            string? key = Field(row, name, index < 0 ? null : keys[index])?.GetValue<string>();
            if (key != null && (index = Array.IndexOf(keys, key)) < 0)
                throw new InvalidDataException("Unknown actor " + key);
            target?.Write(index);
            return index;
        }

        void Order(JsonObject root, string name)
        {
            var order = ArrayField(root, name);
            for (int i = 0; i < order.Count; i++)
            {
                if (source != null) order[i] = keys[source.ReadInt32()];
                else
                {
                    string key = order[i]!.GetValue<string>();
                    int index = Array.IndexOf(keys, key);
                    if (index < 0) throw new InvalidDataException("Unknown actor in " + name + ": " + key);
                    target!.Write(index);
                }
            }
        }

        void Starts(JsonObject row)
        {
            Rows(row, "starts", start =>
            {
                Timeline(start);
                Small(start, "at", true);
            });
        }

        void Transfer(JsonObject root, byte[] bytes, string[]? jointKeys)
        {
            uint? header = source?.ReadUInt32();
            if (header.HasValue && header != 0x35475950u && header != 0x36475950u && header != 0x37475950u)
                throw new InvalidDataException("Expected PYG5, PYG6 or PYG7.");
            int version = Field(root, "version", header == 0x37475950u ? 7 : header == 0x36475950u ? 6 : 5)!.GetValue<int>();
            source?.ReadBytes(32);
            if (version < 5 || version > 7) throw new InvalidDataException("Expected PYG5, PYG6 or PYG7.");
            target?.Write(version == 7 ? 0x37475950u : version == 6 ? 0x36475950u : 0x35475950u);
            target?.Write(bytes, bytes.Length - 32, 32);
            if (Integer(root, "tickRate") != BitConverter.ToUInt32(bytes, 24))
                throw new InvalidDataException("Physics and timeline tick rates must match.");
            Integer(root, "capacity");
            Integer(root, "solverIterations");
            Integer(root, "substeps");
            Vector(root, "gravity");
            var actors = ArrayField(root, "actors");
            if (actors.Count != keys.Length) throw new InvalidDataException("Actor count differs from the bake.");
            foreach (var item in actors) Actor(item!.AsObject(), version);
            Order(root, "optionOrder");
            var joints = ArrayField(root, "joints");
            var owners = new string[joints.Count];
            for (int i = 0; i < joints.Count; i++)
            {
                var joint = joints[i]!.AsObject();
                owners[i] = Field(joint, "key", jointKeys?[i])!.GetValue<string>();
                if (Reference(joint, "owner") < 0) Starts(joint);
                Reference(joint, "bodyA");
                Reference(joint, "bodyB");
                Small(joint, "type");
                Flag(joint, "enabled");
                Flag(joint, "enableLimit");
                Flag(joint, "enableMotor");
                Flag(joint, "enableDrive");
                Pose(joint, "frameA");
                Pose(joint, "frameB");
                Numbers(joint, "minDistance maxDistance lowerAngle upperAngle motorSpeed maxMotorTorque breakImpulse targetPosition stiffness damping maxForce");
            }
            CheckKeys(owners);
            Order(root, "profileOrder");
            Order(root, "vehicleOrder");
            foreach (var item in actors) Rows(item!.AsObject(), "slots", Timeline);
        }

        void Actor(JsonObject row, int version)
        {
            string key = Field(row, "key", source?.ReadString())!.GetValue<string>();
            target?.Write(key);
            int mode = Small(row, "mode");
            if (mode < 3) Pose(row, "authored");
            Pose(row, "initial");
            if (mode == 4) Vehicle(Child(row, "vehicle"));
            else if (mode == 3)
            {
                var character = Child(row, "character");
                Character(character);
                if (version >= 7)
                {
                    if (source == null && !character.ContainsKey("capsules")) character.Add("capsules", new JsonArray());
                    if (source == null && character["capsules"] is not JsonArray)
                        throw new InvalidDataException($"Provide a list of capsules on {key}.");
                    foreach (var item in ArrayField(character, "capsules"))
                    {
                        if (item is not JsonObject slot || (source == null && (slot["radius"] == null || slot["height"] == null)))
                            throw new InvalidDataException($"Give each capsule on {key} a radius and height.");
                        Numbers(slot, "radius height");
                    }
                }
                else if (character.ContainsKey("capsules")) throw new InvalidDataException("Character capsules require version 7.");
            }
            else
            {
                Shape(Child(row, "collider"));
                Numbers(row, "mass");
                Vector(row, "initialLinearVelocity");
                Vector(row, "initialAngularVelocity");
                Numbers(row, "linearDamping angularDamping gravityFactor");
                Flag(row, "reportTriggers");
                Flag(row, "overrideMotion");
            }
            Flag(row, "director");
            Starts(row);
            Rows(row, "presets", Shape);
            Rows(row, "contacts", cue =>
            {
                if (version == 5 && (cue.ContainsKey("action") || cue.ContainsKey("signalId")))
                    throw new InvalidDataException($"Contact on {key} uses action or signalId. Use version 6 and set both fields on every contact.");
                Timeline(cue);
                Reference(cue, "onlyOther");
                Reference(cue, "target");
                Mask(cue, "otherLayers");
                Mask(cue, "instanceKey");
                Small(cue, "when");
                Small(cue, "contacts");
                Small(cue, "receiver");
                if (version >= 6)
                {
                    Small(cue, "action");
                    Integer(cue, "signalId");
                }
            });
        }

        void Character(JsonObject row)
        {
            Numbers(row, "radius height");
            Filter(row);
            Vector(row, "gravity");
            Flag(row, "evaluateGrounding");
            Flag(row, "snapToGround");
            Numbers(row, "groundSnappingDistance");
            Flag(row, "enhancedGroundPrecision");
            Numbers(row, "maxGroundedSlopeDotProduct");
            Flag(row, "detectMovementCollisions");
            Flag(row, "decollideFromOverlaps");
            Flag(row, "projectVelocityOnInitialOverlaps");
            Small(row, "maxContinuousCollisionsIterations");
            Small(row, "maxOverlapDecollisionIterations");
            Flag(row, "discardMovementWhenExceedMaxIterations");
            Flag(row, "killVelocityWhenExceedMaxIterations");
            Flag(row, "detectObstructionsForParentBodyMovement");
            Flag(row, "simulateDynamicBody");
            Numbers(row, "mass rotationSharpness groundMaxSpeed groundedMovementSharpness airAcceleration airMaxSpeed airDrag jumpSpeed");
            Flag(row, "preventAirAccelerationAgainstUngroundedHits");
            Flag(row, "rotateWithParent");
            Flag(row, "stepHandling");
            Numbers(row, "maxStepHeight extraStepChecksDistance characterWidthForStepGroundingCheck");
            Flag(row, "preventGroundingWhenMovingTowardsNoGrounding");
            Flag(row, "hasMaxDownwardSlopeChangeAngle");
            Numbers(row, "maxDownwardSlopeChangeAngle");
            Flag(row, "constrainVelocityToGroundPlane");
            if (!Flag(row, "hasProfile")) return;
            var profile = Child(row, "profile");
            Numbers(profile, "crouchHeight");
            Small(profile, "abilities", true);
            Numbers(profile, "groundMaxSpeed groundSharpness crouchMaxSpeed airAcceleration airMaxSpeed airDrag rotationSharpness upSharpness");
            Numbers(profile, "radius centerHeight jumpSpeed airJumpSpeed heldJumpAcceleration maxHeldJumpTime coyoteTime jumpBufferTime");
            Small(profile, "airJumps");
            Small(profile, "airDashes");
            Small(profile, "climbTag");
            Small(profile, "jumpPadTag");
            Numbers(profile, "dashSpeed dashDuration dashCooldown dashEndSpeed wallRunMinSpeed wallRunMaxTime wallRunGravityFactor");
            Numbers(profile, "wallRunVerticalDrag wallReach wallMaxUpDot wallJumpOut wallJumpUp wallCooldown ledgeHandHeight");
            Numbers(profile, "ledgeAbove ledgeBelow ledgeReach ledgeInset ledgeMaxRiseSpeed ledgeClimbSpeed ledgeMinHang");
            Numbers(profile, "climbSpeed climbReach climbJumpOut climbJumpUp swimMaxSpeed swimSharpness swimUpSpeed");
            Numbers(profile, "swimDrag buoyancy submergeDepth swimSurfaceDepth swimJumpSpeed swimJumpDepth flyMaxSpeed");
            Numbers(profile, "flySharpness jumpPadSpeed ropeRange ropeAirAcceleration ropeJumpSpeed glideFallSpeed glideSpeed");
            Numbers(profile, "glideSharpness glideTurnRate glideGravityFactor glideBrake rollSpeed rollDuration rollCooldown");
            Numbers(profile, "rollFriction rollMaxSpeed rollTurnRate shimmySpeed shimmyLead shimmyMinNormalDot");
        }

        void Vehicle(JsonObject row)
        {
            Vector(row, "halfExtents");
            Vector(row, "centerOfMass");
            Filter(row);
            Numbers(row, "mass linearDamping angularDamping");
            Integer(row, "substeps");
            Vector(row, "dimensions");
            Numbers(row, "virtualScale engineMaxAngularVelocity engineIdleAngularVelocity engineMaxTorque engineInertia");
            Small(row, "engineSpeedSource");
            Flag(row, "engineStartsOnThrottle");
            Flag(row, "automaticTransmission");
            Flag(row, "swapThrottleAndBrakeInReverse");
            Numbers(row, "finalDriveRatio shiftUpAngularVelocity shiftDownAngularVelocity steerSpeed steerSensitivityLowSpeed");
            Numbers(row, "steerSensitivityHighSpeed steerSensitivityReferenceSpeed maxBrakeTorque speedLimit dragCoefficient");
            Vector(row, "dragOffset");
            Numbers(row, "downforceCoefficient");
            Vector(row, "downforceOffset");
            int torque = Integer(row, "torqueCurveCount");
            int forward = Integer(row, "forwardGearCount");
            int reverse = Integer(row, "reverseGearCount");
            Vector(row, "table", checked(torque + forward + reverse));
            Rows(row, "wheels", wheel =>
            {
                Pose(wheel, "suspension");
                Numbers(wheel, "radius width mass suspensionMaxLength springStiffness springDamping antiRollStiffness");
                Numbers(wheel, "peakSlip peakGrip tailSlip tailGrip frictionCircleStrength");
                Integer(wheel, "axlePair");
                Numbers(wheel, "maxSteerAngle ackermann motorShare brakeShare handbrakeShare spinResistanceTorque");
                Filter(wheel);
            });
        }
    }
}
