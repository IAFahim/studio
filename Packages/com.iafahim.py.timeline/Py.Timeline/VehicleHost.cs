using System;
using Py.Vehicles;

namespace Py.Timeline
{
    internal sealed class VehicleHost
    {
        readonly int[] ids;
        readonly VehicleBody[] chassis;
        readonly VehicleSpec[] specs;
        readonly VehicleState[] states;
        readonly VehicleInput[] inputs;
        readonly VehicleTelemetry[] telemetry;
        readonly WheelSpec[] wheelSpecs;
        readonly WheelState[] wheels;
        readonly WheelContact[] contacts;
        readonly float[] table;

        internal VehicleHost(ReadOnlySpan<PhysicsActor> actors, int count)
        {
            ids = new int[count];
            chassis = new VehicleBody[count];
            specs = new VehicleSpec[count];
            states = new VehicleState[count];
            inputs = new VehicleInput[count];
            telemetry = new VehicleTelemetry[count];
            int wheelCount = 0, samples = 0, slot = 0;
            for (int i = 0; i < actors.Length; i++)
            {
                var car = actors[i].Vehicle;
                if (car == null) continue;
                car.Validate(actors[i]);
                ids[slot] = i;
                specs[slot++] = car.Build(actors[i], wheelCount, samples);
                wheelCount = checked(wheelCount + car.Wheels.Length);
                samples = checked(samples + car.TorqueCurve.Length + car.ForwardGears.Length + car.ReverseGears.Length);
            }
            wheels = new WheelState[wheelCount];
            wheelSpecs = new WheelSpec[wheelCount];
            contacts = new WheelContact[wheelCount];
            table = new float[samples];
            for (int i = 0; i < ids.Length; i++)
            {
                var car = actors[ids[i]].Vehicle!;
                ref readonly var spec = ref specs[i];
                for (int w = 0; w < spec.WheelCount; w++)
                    wheelSpecs[spec.FirstWheel + w] = car.Wheels[w].Build(w, spec.WheelCount);
                car.TorqueCurve.CopyTo(table, spec.TorqueCurveStart);
                car.ForwardGears.CopyTo(table, spec.ForwardGearStart);
                car.ReverseGears.CopyTo(table, spec.ReverseGearStart);
            }
        }

        internal int Slot(int body)
        {
            int index = Array.BinarySearch(ids, body);
            if (index < 0) throw new ArgumentException("Py: select a Scene Body with an enabled Scene Vehicle.");
            return index;
        }

        internal VehicleState State(int index) => states[index];
        internal VehicleTelemetry Telemetry(int index) => telemetry[index];
        internal ReadOnlySpan<WheelState> Wheels(int index) => wheels.AsSpan(specs[index].FirstWheel, specs[index].WheelCount);
        internal ReadOnlySpan<WheelContact> Contacts(int index) => contacts.AsSpan(specs[index].FirstWheel, specs[index].WheelCount);
        internal ulong Digest() => VehicleDigest.Of(chassis, states, wheels);

        internal void Gather(PhysicsInput[] samples)
        {
            for (int i = 0; i < ids.Length; i++)
            {
                DrivingState state = default;
                DrivingKind.Apply(samples[ids[i]].Driving, ref state);
                DrivingInput drive = default;
                state.BeforeController(ref drive);
                inputs[i] = new VehicleInput
                {
                    Steering = drive.Steering, Throttle = drive.Throttle, Brake = drive.Brake, Handbrake = drive.Handbrake
                };
                state.AfterController(ref drive);
            }
        }

        internal void Step(ref World world)
        {
            world.UpdateBroadphase();
            VehicleWorld.Step(world, ids, chassis, specs, states, inputs, wheels, wheelSpecs, contacts, telemetry, table,
                world.FixedDelta, 0, ids.Length);
            VehicleWorld.StoreMotions(world, ids, chassis, telemetry, 0, ids.Length);
            VehicleWorld.Wake(ref world, ids, telemetry);
            VehicleWorld.ApplyReactions(ref world, specs, telemetry, contacts);
        }

        internal void Reset()
        {
            Array.Clear(chassis, 0, chassis.Length);
            Array.Clear(states, 0, states.Length);
            Array.Clear(inputs, 0, inputs.Length);
            Array.Clear(telemetry, 0, telemetry.Length);
            Array.Clear(wheels, 0, wheels.Length);
            Array.Clear(contacts, 0, contacts.Length);
        }
    }
}
