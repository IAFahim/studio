using System;
using System.IO;
using Py.Vehicles;

namespace Py.Timeline;

internal sealed class RigVehicle
{
    public V3 HalfExtents;
    public V3 CenterOfMass;
    public Filter Filter;
    public float Mass;
    public float LinearDamping;
    public float AngularDamping;
    public VehicleSpec Spec;
    public WheelSpec[] Wheels = [];
    public float[] Table = [];
    public int Index;
    public int Shape;

    public Body InitialBody(Pose pose) => new()
    {
        Pose = pose,
        Shape = Shape,
        Filter = Filter,
        BaseFilter = Filter,
        Flags = BodyFlags.Alive | BodyFlags.Dynamic
    };

    public Motion InitialMotion(in World world)
    {
        var motion = Motion.FromMass(world.Shapes[Shape].Mass, Mass);
        motion.CenterOfMass = new Pose(Q.Identity, CenterOfMass);
        motion.LinearDamping = LinearDamping;
        motion.AngularDamping = AngularDamping;
        return motion;
    }
}

internal sealed class RigVehicles
{
    readonly RigData data;
    readonly VehicleBody[] chassis;
    readonly VehicleSpec[] specs;
    readonly VehicleState[] states;
    readonly VehicleInput[] inputs;
    readonly VehicleTelemetry[] telemetry;
    readonly WheelSpec[] wheelSpecs;
    readonly WheelState[] wheels;
    readonly WheelContact[] contacts;
    readonly float[] table;

    public RigVehicles(RigData data, ref World world)
    {
        this.data = data;
        int count = data.VehicleOrder.Length;
        chassis = new VehicleBody[count];
        specs = new VehicleSpec[count];
        states = new VehicleState[count];
        telemetry = new VehicleTelemetry[count];
        inputs = new VehicleInput[count];
        int wheelCount = 0, tableCount = 0;
        for (int id = data.Actors.Length - count; id < data.Actors.Length; id++)
        {
            var vehicle = data.Actors[id].Vehicle!;
            vehicle.Shape = world.Shapes.AddBox(V3.Zero, vehicle.HalfExtents, Q.Identity);
            wheelCount = checked(wheelCount + vehicle.Wheels.Length);
            tableCount = checked(tableCount + vehicle.Table.Length);
        }
        wheelSpecs = new WheelSpec[wheelCount];
        wheels = new WheelState[wheelCount];
        contacts = new WheelContact[wheelCount];
        table = new float[tableCount];
        int wheelStart = 0, tableStart = 0;
        for (int i = 0; i < count; i++)
        {
            var vehicle = data.Actors[data.VehicleOrder[i]].Vehicle!;
            vehicle.Index = i;
            var spec = vehicle.Spec;
            spec.FirstWheel = wheelStart;
            spec.TorqueCurveStart += tableStart;
            spec.ForwardGearStart += tableStart;
            spec.ReverseGearStart += tableStart;
            specs[i] = spec;
            vehicle.Wheels.CopyTo(wheelSpecs, wheelStart);
            vehicle.Table.CopyTo(table, tableStart);
            wheelStart += spec.WheelCount;
            tableStart += vehicle.Table.Length;
            vehicle.Wheels = [];
            vehicle.Table = [];
        }
    }

    public VehicleState State(int index) => states[index];
    public VehicleTelemetry Telemetry(int index) => telemetry[index];
    public ReadOnlySpan<WheelState> Wheels(int index) => wheels.AsSpan(specs[index].FirstWheel, specs[index].WheelCount);
    public ReadOnlySpan<WheelContact> Contacts(int index) => contacts.AsSpan(specs[index].FirstWheel, specs[index].WheelCount);

    public sealed class Snapshot
    {
        readonly VehicleState[] states;
        readonly VehicleTelemetry[] telemetry;
        readonly WheelState[] wheels;
        readonly WheelContact[] contacts;

        public Snapshot(RigVehicles v)
        {
            states = new VehicleState[v.states.Length];
            telemetry = new VehicleTelemetry[v.telemetry.Length];
            wheels = new WheelState[v.wheels.Length];
            contacts = new WheelContact[v.contacts.Length];
        }

        public void Save(RigVehicles v)
        {
            v.states.CopyTo(states, 0);
            v.telemetry.CopyTo(telemetry, 0);
            v.wheels.CopyTo(wheels, 0);
            v.contacts.CopyTo(contacts, 0);
        }

        public void Restore(RigVehicles v)
        {
            states.CopyTo(v.states, 0);
            telemetry.CopyTo(v.telemetry, 0);
            wheels.CopyTo(v.wheels, 0);
            contacts.CopyTo(v.contacts, 0);
        }
    }

    public void Hash(ref Tl.TlStateHash hash)
    {
        foreach (ref readonly var state in states.AsSpan()) hash.Column(state);
        foreach (ref readonly var item in telemetry.AsSpan()) hash.Column(item);
        foreach (ref readonly var wheel in wheels.AsSpan()) hash.Lane(VehicleDigest.Mix(VehicleDigest.Start, wheel));
        foreach (ref readonly var contact in contacts.AsSpan())
        {
            hash.Column(contact.Point);
            hash.Column(contact.Normal);
            hash.Column(contact.GroundVelocity);
            hash.Column(contact.SuspensionImpulse);
            hash.Column(contact.FrictionImpulse);
            hash.Float(contact.SpeedLongitudinal);
            hash.Float(contact.SpeedLateral);
            hash.Float(contact.MotorTorque);
            hash.Float(contact.BrakeTorque);
            hash.Int(contact.Body);
            hash.Word(contact.Surface);
            hash.Float(contact.Grip);
            hash.Word(contact.Grounded | (uint)contact.Events << 8);
        }
    }

    public bool Step(ref World world, Span<DrivingState> commands, ReadOnlySpan<RigInput> samples)
    {
        var ids = data.VehicleOrder;
        if (world.Tick == 0)
        {
            for (int id = data.Actors.Length - ids.Length; id < data.Actors.Length; id++)
            {
                var actor = data.Actors[id];
                var vehicle = actor.Vehicle!;
                if (world.AddDynamic(vehicle.Shape, actor.Initial, vehicle.Mass, vehicle.Filter) != id)
                    throw new InvalidDataException($"Cannot bind vehicle {id}.");
                world.MotionRef(id) = vehicle.InitialMotion(world);
            }
        }
        bool active = false;
        for (int i = 0; i < ids.Length; i++)
        {
            ref var command = ref commands[ids[i]];
            active |= command.Active.Channels != 0;
            var sample = RigInput.Find(samples, ids[i]).Driving;
            command.BeforeController(ref sample);
            inputs[i] = new VehicleInput
            {
                Steering = sample.Steering, Throttle = sample.Throttle, Brake = sample.Brake, Handbrake = sample.Handbrake
            };
        }
        world.UpdateBroadphase();
        VehicleWorld.Step(world, ids, chassis, specs, states, inputs, wheels, wheelSpecs, contacts, telemetry, table,
            world.FixedDelta, 0, ids.Length);
        VehicleWorld.StoreMotions(world, ids, chassis, telemetry, 0, ids.Length);
        VehicleWorld.Wake(ref world, ids, telemetry);
        VehicleWorld.ApplyReactions(ref world, specs, telemetry, contacts);
        for (int i = 0; i < ids.Length; i++)
        {
            var sample = default(DrivingInput);
            commands[ids[i]].AfterController(ref sample);
        }
        return active;
    }
}
