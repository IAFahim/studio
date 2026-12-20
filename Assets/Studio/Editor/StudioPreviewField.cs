using System;
using System.Collections.Generic;
using System.Reflection;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace Studio.Editor
{
    sealed class StudioPreviewField
    {
        readonly EntityManager manager;
        readonly ComponentType transform;
        readonly ComponentType sample;
        readonly FieldInfo position;
        readonly FieldInfo value;
        readonly ComponentType emitter;
        readonly Entity[] sources;
        readonly float radius;
        readonly List<(Vector3 point, Color32 color)> markers = new List<(Vector3, Color32)>();
        int previous = -1;

        public StudioPreviewField(string name)
        {
            manager = World.DefaultGameObjectInjectionWorld.EntityManager;
            var local = Type.GetType("Unity.Transforms.LocalTransform, Unity.Transforms", true);
            transform = ComponentType.ReadOnly(local);
            position = local.GetField("Position");
            var component = name switch
            {
                "Read" => "ReadMote",
                "Stealth" => "StealthPlayer",
                "Territory" => "TerritoryBanner",
                _ => throw new ArgumentException("Unknown field " + name)
            };
            var assembly = "Gi.Entities.Samples." + name;
            var type = Type.GetType(assembly + "." + component + ", " + assembly, true);
            sample = ComponentType.ReadOnly(type);
            radius = name == "Stealth" ? 5f : name == "Territory" ? 2.2f : 1.4f;
            if (name == "Read") value = type.GetField("Field");
            if (name != "Territory") return;
            value = type.GetField("Strength");
            emitter = ComponentType.ReadWrite(Type.GetType("Gi.Entities.GiEmitter, Gi.Entities", true));
            using var query = manager.CreateEntityQuery(emitter);
            using var entities = query.ToEntityArray(Allocator.Temp);
            sources = entities.ToArray();
        }

        public void Capture(Camera camera, float progress)
        {
            if (sources != null && sources.Length > 0)
            {
                int next = Mathf.Min((int)(progress * sources.Length), sources.Length - 1);
                if (previous != next)
                {
                    if (previous >= 0) manager.SetComponentEnabled(sources[previous], emitter, true);
                    manager.SetComponentEnabled(sources[next], emitter, false);
                    previous = next;
                }
            }

            markers.Clear();
            using var query = manager.CreateEntityQuery(transform, sample);
            using var entities = query.ToEntityArray(Allocator.Temp);
            foreach (var entity in entities)
            {
                var xyz = (float3)position.GetValue(manager.Debug.GetComponentBoxed(entity, transform));
                var point = camera.WorldToViewportPoint(new Vector3(xyz.x, xyz.y, xyz.z));
                if (point.z <= 0f) continue;
                var strength = value == null ? 0 : (short)value.GetValue(manager.Debug.GetComponentBoxed(entity, sample));
                var color = sources == null
                    ? (strength > 0 ? new Color32(255, 235, 115, 255) : new Color32(149, 255, 241, 255))
                    : (strength < -3 ? new Color32(68, 187, 255, 255) : strength > 3 ? new Color32(255, 96, 74, 255) : new Color32(249, 246, 229, 255));
                markers.Add((point, color));
            }
        }

        public void Draw(Color32[] pixels, int width, int height, StudioPreviewShot shot)
        {
            float size = radius * width / StudioPreview.FrameWidth;
            foreach (var (point, color) in markers)
            {
                var centre = new Vector2((point.x - shot.CropX) / shot.CropWidth * width,
                    (point.y - (1f - shot.CropY - shot.CropWidth)) / shot.CropWidth * height);
                for (var y = Mathf.Max(0, (int)(centre.y - size * 1.6f)); y < Mathf.Min(height, centre.y + size * 1.6f); y++)
                    for (var x = Mathf.Max(0, (int)(centre.x - size * 1.6f)); x < Mathf.Min(width, centre.x + size * 1.6f); x++)
                    {
                        float distance = Vector2.Distance(new Vector2(x, y), centre);
                        if (distance <= size * 1.5f)
                            pixels[y * width + x] = distance <= size ? color : new Color32(14, 28, 45, 255);
                    }
            }
        }
    }
}
