using System;
using Py.Vehicles;
using UnityEngine;

namespace Py.Timeline
{
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(PySceneBody)), AddComponentMenu("Py/Timeline/Scene Vehicle")]
    public sealed class PySceneVehicle : MonoBehaviour
    {
        [Tooltip("Chassis and ray-wheel tuning. Set mass (kg) and full box size (m) on the Dynamic Scene Body. Wheel mounts are local metres, steering angles are radians, axle partners use zero-based indices. Torque samples run from idle to maximum speed. Reverse ratios are negative.")]
        public PhysicsVehicle Settings = PhysicsVehicle.Car();

        public float ForwardSpeed => TryGetPlayback(out var simulation) ? simulation.TelemetryAt(body.Index).RelativeForwardSpeed : 0;
        public float Steering => TryGetPlayback(out var simulation) ? simulation.VehicleAt(body.Index).SteeringPosition : 0;
        public int Gear => TryGetPlayback(out var simulation) ? simulation.VehicleAt(body.Index).Gear : 0;

        PySceneBody body;

        bool TryGetPlayback(out PhysicsPlayback simulation)
        {
            simulation = body != null && body.Scene != null && isActiveAndEnabled ? body.Scene.Playback : null;
            return simulation != null;
        }

        void OnEnable()
        {
            body = GetComponent<PySceneBody>();
            if (body != null && body.Scene != null) body.Scene.Unload();
        }

        void OnDisable()
        {
            if (body != null && body.Scene != null) body.Scene.Unload();
        }

        [ContextMenu("Apply Py car preset to vehicle and body")]
        public void ApplyCarPreset()
        {
            var target = GetComponent<PySceneBody>();
            if (target.Scene != null)
                throw new InvalidOperationException("Py: stop playback before applying the vehicle preset.");
#if UNITY_EDITOR
            UnityEditor.Undo.RecordObjects(new UnityEngine.Object[] { this, target }, "Apply Py car preset");
#endif
            var size = VehiclePresets.CarSize;
            target.Role = PhysicsRole.Dynamic;
            target.Platformer = false;
            target.Presets = Array.Empty<PhysicsPreset>();
            target.Size = new Vector3(size.x, size.y, size.z);
            target.Mass = VehiclePresets.CarMass;
            Settings = PhysicsVehicle.Car();
        }

        internal PhysicsActor Describe(in PhysicsActor actor)
        {
            if (Settings == null) throw new ArgumentException($"Py: assign Scene Vehicle settings on {name}.");
            return actor.WithVehicle(Settings);
        }
    }
}
