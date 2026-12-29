using System;
using Py.Vehicles;

namespace Py.Timeline
{
    [Serializable]
    public sealed class PhysicsWheel
    {
        public V3 SuspensionPosition;
        public Q SuspensionRotation;
        public float Radius;
        public float Width;
        public float Mass;
        public float SuspensionMaxLength;
        public float SpringStiffness;
        public float SpringDamping;
        public float AntiRollStiffness;
        public float FrictionCircleStrength;
        public int AxlePair;
        public float MaxSteerAngle;
        public float Ackermann;
        public float MotorShare;
        public float BrakeShare;
        public float HandbrakeShare;
        public float SpinResistanceTorque;
        public Filter Filter;
        public float PeakSlip;
        public float PeakGrip;
        public float TailSlip;
        public float TailGrip;

        internal static PhysicsWheel Read(in WheelSpec wheel) => new PhysicsWheel
        {
            SuspensionPosition = wheel.SuspensionPosition,
            SuspensionRotation = wheel.SuspensionRotation,
            Radius = wheel.Radius,
            Width = wheel.Width,
            Mass = wheel.Mass,
            SuspensionMaxLength = wheel.SuspensionMaxLength,
            SpringStiffness = wheel.SpringStiffness,
            SpringDamping = wheel.SpringDamping,
            AntiRollStiffness = wheel.AntiRollStiffness,
            FrictionCircleStrength = wheel.FrictionCircleStrength,
            AxlePair = wheel.AxlePair,
            MaxSteerAngle = wheel.MaxSteerAngle,
            Ackermann = wheel.Ackermann,
            MotorShare = wheel.MotorShare,
            BrakeShare = wheel.BrakeShare,
            HandbrakeShare = wheel.HandbrakeShare,
            SpinResistanceTorque = wheel.SpinResistanceTorque,
            Filter = wheel.Filter,
            PeakSlip = wheel.Friction.PeakSlip,
            PeakGrip = wheel.Friction.PeakGrip,
            TailSlip = wheel.Friction.TailSlip,
            TailGrip = wheel.Friction.TailGrip,
        };

        internal WheelSpec Build(int index, int count)
        {
            var q = SuspensionRotation;
            if (!PhysicsVehicle.Finite(SuspensionPosition) || !(MathF.Abs(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w - 1) < 0.001f) ||
                !float.IsFinite(Radius) || !float.IsFinite(Width) || !float.IsFinite(Mass) ||
                !float.IsFinite(SuspensionMaxLength) || !float.IsFinite(SpringStiffness) || !float.IsFinite(SpringDamping) ||
                !float.IsFinite(AntiRollStiffness) || !float.IsFinite(FrictionCircleStrength) || !float.IsFinite(MaxSteerAngle) ||
                !float.IsFinite(Ackermann) || !float.IsFinite(MotorShare) || !float.IsFinite(BrakeShare) ||
                !float.IsFinite(HandbrakeShare) || !float.IsFinite(SpinResistanceTorque) || !float.IsFinite(PeakSlip) ||
                !float.IsFinite(PeakGrip) || !float.IsFinite(TailSlip) || !float.IsFinite(TailGrip) ||
                Radius <= 0 || Width <= 0 || Mass <= 0 || SuspensionMaxLength <= 0 ||
                SpringStiffness < 0 || SpringDamping < 0 || AntiRollStiffness < 0 ||
                PeakSlip <= 0 || TailSlip < PeakSlip || PeakGrip < 0 || TailGrip < 0 || SpinResistanceTorque < 0 ||
                MotorShare < 0 || BrakeShare < 0 || HandbrakeShare < 0 || AxlePair < -1 || AxlePair >= count || AxlePair == index)
                throw new ArgumentException($"Py: check wheel {index}. Use positive dimensions, finite suspension, grip and drive values, a unit quaternion and a different axle partner or -1.");
            return new WheelSpec
            {
                SuspensionPosition = SuspensionPosition,
                SuspensionRotation = SuspensionRotation,
                Radius = Radius,
                Width = Width,
                Mass = Mass,
                SuspensionMaxLength = SuspensionMaxLength,
                SpringStiffness = SpringStiffness,
                SpringDamping = SpringDamping,
                AntiRollStiffness = AntiRollStiffness,
                FrictionCircleStrength = FrictionCircleStrength,
                AxlePair = AxlePair,
                MaxSteerAngle = MaxSteerAngle,
                Ackermann = Ackermann,
                MotorShare = MotorShare,
                BrakeShare = BrakeShare,
                HandbrakeShare = HandbrakeShare,
                SpinResistanceTorque = SpinResistanceTorque,
                Filter = Filter,
                Friction = new FrictionCurve(PeakSlip, PeakGrip, TailSlip, TailGrip),
                Shape = WheelShapes.Ray
            };
        }
    }

    [Serializable]
    public sealed class PhysicsVehicle
    {
        public V3 CenterOfMass;
        public Filter Filter = Filter.Default;
        public float LinearDamping;
        public float AngularDamping;
        public int Substeps;
        public float EngineMaxAngularVelocity;
        public float EngineIdleAngularVelocity;
        public float EngineMaxTorque;
        public float EngineInertia;
        public EngineSpeedSource EngineSpeedSource;
        public bool EngineStartsOnThrottle;
        public bool AutomaticTransmission;
        public bool SwapThrottleAndBrakeInReverse;
        public float FinalDriveRatio;
        public float ShiftUpAngularVelocity;
        public float ShiftDownAngularVelocity;
        public float SteerSpeed;
        public float SteerSensitivityLowSpeed;
        public float SteerSensitivityHighSpeed;
        public float SteerSensitivityReferenceSpeed;
        public float MaxBrakeTorque;
        public float SpeedLimit;
        public float DragCoefficient;
        public V3 DragOffset;
        public float DownforceCoefficient;
        public V3 DownforceOffset;
        public float[] TorqueCurve = Array.Empty<float>();
        public float[] ForwardGears = Array.Empty<float>();
        public float[] ReverseGears = Array.Empty<float>();
        public PhysicsWheel[] Wheels = Array.Empty<PhysicsWheel>();

        public static PhysicsVehicle Car()
        {
            var source = VehiclePresets.Car(0, 0);
            var table = new float[VehiclePresets.CarTableLength];
            VehiclePresets.WriteCarTable(table, 0);
            var wheels = new WheelSpec[source.WheelCount];
            VehiclePresets.WriteCarWheels(wheels, 0, true, false);
            return new PhysicsVehicle
            {
                CenterOfMass = VehiclePresets.CarCenterOfMass,
                Substeps = source.Substeps,
                EngineMaxAngularVelocity = source.EngineMaxAngularVelocity,
                EngineIdleAngularVelocity = source.EngineIdleAngularVelocity,
                EngineMaxTorque = source.EngineMaxTorque,
                EngineInertia = source.EngineInertia,
                EngineSpeedSource = source.EngineSpeedSource,
                EngineStartsOnThrottle = source.EngineStartsOnThrottle,
                AutomaticTransmission = source.AutomaticTransmission,
                SwapThrottleAndBrakeInReverse = source.SwapThrottleAndBrakeInReverse,
                FinalDriveRatio = source.FinalDriveRatio,
                ShiftUpAngularVelocity = source.ShiftUpAngularVelocity,
                ShiftDownAngularVelocity = source.ShiftDownAngularVelocity,
                SteerSpeed = source.SteerSpeed,
                SteerSensitivityLowSpeed = source.SteerSensitivityLowSpeed,
                SteerSensitivityHighSpeed = source.SteerSensitivityHighSpeed,
                SteerSensitivityReferenceSpeed = source.SteerSensitivityReferenceSpeed,
                MaxBrakeTorque = source.MaxBrakeTorque,
                SpeedLimit = source.SpeedLimit,
                DragCoefficient = source.DragCoefficient,
                DragOffset = source.DragOffset,
                DownforceCoefficient = source.DownforceCoefficient,
                DownforceOffset = source.DownforceOffset,
                TorqueCurve = table.AsSpan(source.TorqueCurveStart, source.TorqueCurveCount).ToArray(),
                ForwardGears = table.AsSpan(source.ForwardGearStart, source.ForwardGearCount).ToArray(),
                ReverseGears = table.AsSpan(source.ReverseGearStart, source.ReverseGearCount).ToArray(),
                Wheels = Array.ConvertAll(wheels, wheel => PhysicsWheel.Read(wheel))
            };
        }

        internal static bool Finite(V3 p) => float.IsFinite(p.x) && float.IsFinite(p.y) && float.IsFinite(p.z);

        static void Check(float[] table, string label, int sign)
        {
            if (table == null || table.Length == 0) throw new ArgumentException($"Py: assign {label} on Scene Vehicle.");
            foreach (var number in table)
                if (!float.IsFinite(number) || (sign == 0 ? number < 0 : number * sign <= 0))
                    throw new ArgumentException($"Py: check the sign and finite entries in {label}.");
        }

        internal void Validate(in PhysicsActor body)
        {
            if (body.Role != PhysicsRole.Dynamic || body.Profile != null || body.Presets is { Length: > 0 })
                throw new ArgumentException("Py: give Scene Vehicle a Dynamic Scene Body and clear its shape presets and Platformer.");
            if (!(body.Mass > 0) || !float.IsFinite(body.Mass) || !(body.Size.x > 0 && body.Size.y > 0 && body.Size.z > 0) ||
                !Finite(body.Size) || !Finite(CenterOfMass) || !Finite(DragOffset) || !Finite(DownforceOffset) ||
                LinearDamping < 0 || AngularDamping < 0 || !float.IsFinite(LinearDamping) || !float.IsFinite(AngularDamping))
                throw new ArgumentException("Py: use a positive chassis mass and size, finite offsets and nonnegative damping.");
            if (!AutomaticTransmission || !EngineStartsOnThrottle)
                throw new ArgumentException("Py: enable Automatic Transmission and Engine Starts On Throttle for the four Timeline controls.");
            if (Substeps < 1 || Substeps > 48 ||
                (uint)EngineSpeedSource > 2 || EngineMaxAngularVelocity <= 0 || EngineIdleAngularVelocity < 0 ||
                EngineIdleAngularVelocity > EngineMaxAngularVelocity || EngineInertia <= 0 || FinalDriveRatio <= 0 ||
                EngineMaxTorque < 0 || MaxBrakeTorque < 0 || SteerSpeed < 0 || SteerSensitivityReferenceSpeed <= 0 ||
                ShiftDownAngularVelocity < 0 || ShiftUpAngularVelocity < ShiftDownAngularVelocity ||
                !float.IsFinite(EngineMaxAngularVelocity) || !float.IsFinite(EngineIdleAngularVelocity) || !float.IsFinite(EngineMaxTorque) ||
                !float.IsFinite(EngineInertia) || !float.IsFinite(FinalDriveRatio) || !float.IsFinite(ShiftUpAngularVelocity) ||
                !float.IsFinite(ShiftDownAngularVelocity) || !float.IsFinite(SteerSpeed) || !float.IsFinite(SteerSensitivityLowSpeed) ||
                !float.IsFinite(SteerSensitivityHighSpeed) || !float.IsFinite(SteerSensitivityReferenceSpeed) || !float.IsFinite(MaxBrakeTorque) ||
                !float.IsFinite(SpeedLimit) || !float.IsFinite(DragCoefficient) || !float.IsFinite(DownforceCoefficient))
                throw new ArgumentException("Py: check engine, steering and braking settings and use 1 to 48 substeps.");
            if (SteerSpeed < 0 || SteerSensitivityLowSpeed < 0 || SteerSensitivityHighSpeed < 0 ||
                SpeedLimit < 0 || DragCoefficient < 0 || DownforceCoefficient < 0)
                throw new ArgumentException("Py: use nonnegative steering, drag, speed limit and downforce values.");
            Check(TorqueCurve, "nonnegative torque samples", 0);
            Check(ForwardGears, "positive forward ratios", 1);
            Check(ReverseGears, "negative reverse ratios", -1);
            if (Wheels == null || Wheels.Length == 0 || Wheels.Length > VehicleSimulation.MaxWheelsPerVehicle)
                throw new ArgumentException($"Py: provide 1 to {VehicleSimulation.MaxWheelsPerVehicle} ray wheels.");
            for (int i = 0; i < Wheels.Length; i++)
            {
                if (Wheels[i] == null) throw new ArgumentException($"Py: assign wheel {i}.");
                Wheels[i].Build(i, Wheels.Length);
                int partner = Wheels[i].AxlePair;
                if (partner >= 0 && (Wheels[partner] == null || Wheels[partner].AxlePair != i))
                    throw new ArgumentException($"Py: pair wheels {i} and {partner} in both directions, or choose -1 for an unpaired wheel.");
            }
        }

        internal Motion InitialMotion(in World world, int shape, in PhysicsActor actor)
        {
            var motion = Motion.FromMass(world.Shapes[shape].Mass, actor.Mass);
            motion.CenterOfMass = new Pose(Q.Identity, CenterOfMass);
            motion.LinearDamping = LinearDamping;
            motion.AngularDamping = AngularDamping;
            return motion;
        }

        internal VehicleSpec Build(in PhysicsActor actor, int first, int offset) => new VehicleSpec
        {
            FirstWheel = first,
            WheelCount = Wheels.Length,
            Dimensions = actor.Size,
            VirtualScale = VehicleSpec.VirtualScaleForLength(actor.Size.z),
            Substeps = Substeps,
            EngineMaxAngularVelocity = EngineMaxAngularVelocity,
            EngineIdleAngularVelocity = EngineIdleAngularVelocity,
            EngineMaxTorque = EngineMaxTorque,
            EngineInertia = EngineInertia,
            EngineSpeedSource = EngineSpeedSource,
            EngineStartsOnThrottle = EngineStartsOnThrottle,
            AutomaticTransmission = AutomaticTransmission,
            SwapThrottleAndBrakeInReverse = SwapThrottleAndBrakeInReverse,
            FinalDriveRatio = FinalDriveRatio,
            ShiftUpAngularVelocity = ShiftUpAngularVelocity,
            ShiftDownAngularVelocity = ShiftDownAngularVelocity,
            SteerSpeed = SteerSpeed,
            SteerSensitivityLowSpeed = SteerSensitivityLowSpeed,
            SteerSensitivityHighSpeed = SteerSensitivityHighSpeed,
            SteerSensitivityReferenceSpeed = SteerSensitivityReferenceSpeed,
            MaxBrakeTorque = MaxBrakeTorque,
            SpeedLimit = SpeedLimit,
            DragCoefficient = DragCoefficient,
            DragOffset = DragOffset,
            DownforceCoefficient = DownforceCoefficient,
            DownforceOffset = DownforceOffset,
            TorqueCurveStart = offset,
            TorqueCurveCount = TorqueCurve.Length,
            ForwardGearStart = offset + TorqueCurve.Length,
            ForwardGearCount = ForwardGears.Length,
            ReverseGearStart = offset + TorqueCurve.Length + ForwardGears.Length,
            ReverseGearCount = ReverseGears.Length
        };
    }
}
