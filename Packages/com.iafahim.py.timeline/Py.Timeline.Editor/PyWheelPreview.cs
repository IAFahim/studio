using System;
using System.Collections.Generic;
using Py.Unity;
using Unity.Entities;
using UnityEditor;
using UnityEngine;

namespace Py.Timeline
{
    public readonly struct PyWheelPreview
    {
        public readonly Transform Target;
        public readonly int Actor;
        public readonly int Wheel;

        PyWheelPreview(Transform target, int actor, int wheel)
        {
            Target = target;
            Actor = actor;
            Wheel = wheel;
        }

        public static PyWheelPreview[] Collect(PyTimelineSimulation.Actor[] actors)
        {
            List<PyWheelPreview> result = null;
            for (int i = 0; i < actors.Length; i++)
            {
                var source = actors[i].Transform;
                if (!source.TryGetComponent<PyWheelVisuals>(out var visuals) || !visuals.isActiveAndEnabled) continue;
                string problem = visuals.Problem(source.GetComponent<PyVehicleAuthoring>().Vehicle);
                if (problem != null) throw new InvalidOperationException(source.name + " wheel visuals. " + problem);
                for (int slot = 0; slot < visuals.Hubs.Length; slot++)
                {
                    var hub = visuals.Hubs[slot];
                    if (!hub || !hub.gameObject.activeSelf) continue;
                    result ??= new List<PyWheelPreview>();
                    result.Add(new PyWheelPreview(hub, i, slot));
                }
            }
            return result?.ToArray() ?? Array.Empty<PyWheelPreview>();
        }

        public PyPreviewFrame Sample(EntityManager entities, PyTimelineSimulation.Actor[] actors)
        {
            var wheels = entities.GetBuffer<PyWheel>(actors[Actor].Entity, true);
            if ((uint)Wheel >= (uint)wheels.Length)
                throw new InvalidOperationException($"Wheel {Wheel} has no matching simulation state on {actors[Actor].Transform.name}.");
            var wheel = wheels[Wheel];
            var pose = PyWheelPose.Local(wheel);
            return new PyPreviewFrame
            {
                Position = new Vector3(pose.pos.x, pose.pos.y, pose.pos.z),
                Rotation = new Quaternion(pose.rot.x, pose.rot.y, pose.rot.z, pose.rot.w),
                Velocity = new Vector3(wheel.State.AngularVelocity, 0, 0)
            };
        }
    }

    [CustomEditor(typeof(PyWheelVisuals))]
    public sealed class PyWheelVisualsInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var visuals = (PyWheelVisuals)target;
            var vehicle = visuals.GetComponent<PyVehicleAuthoring>().Vehicle;
            var problem = visuals.Problem(vehicle);
            if (problem != null) EditorGUILayout.HelpBox(problem, MessageType.Warning);
            if (!vehicle || vehicle.Wheels == null || vehicle.Wheels.Length == 0) return;
            EditorGUILayout.HelpBox("Assign a direct child at each wheel centre. The axle runs along local X. Place rotated or scaled artwork under that pivot. Empty slots skip individual wheels.", MessageType.Info);
            serializedObject.Update();
            var hubs = serializedObject.FindProperty(nameof(PyWheelVisuals.Hubs));
            if (hubs.arraySize != vehicle.Wheels.Length && GUILayout.Button("Match Vehicle wheel count"))
            {
                int count = hubs.arraySize;
                hubs.arraySize = vehicle.Wheels.Length;
                for (int i = count; i < hubs.arraySize; i++) hubs.GetArrayElementAtIndex(i).objectReferenceValue = null;
            }
            for (int i = 0; i < hubs.arraySize; i++)
            {
                string label = i < vehicle.Wheels.Length ? $"Wheel {i}   {vehicle.Wheels[i].Position:F2}" : $"Unused {i}";
                EditorGUILayout.PropertyField(hubs.GetArrayElementAtIndex(i), new GUIContent(label));
            }
            serializedObject.ApplyModifiedProperties();
        }
    }
}
