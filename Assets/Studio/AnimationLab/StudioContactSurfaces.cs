using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;
using UnityEngine;

namespace Studio.AnimationLab
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SA.RigAuthoring))]
    public sealed class StudioContactSurfaces : MonoBehaviour
    {
        public const int GroundMask = 1 << 30;

        [Tooltip("Animation Lab settings for the static floor and right-foot step.")]
        public StudioTargetSettings Settings;

        sealed class ContactBaker : Baker<StudioContactSurfaces>
        {
            public override void Bake(StudioContactSurfaces authoring)
            {
                var settings = authoring.Settings;
                DependsOn(settings);
                if (settings == null)
                {
                    Debug.LogError("Assign Studio Target Settings on Studio Contact Surfaces.", authoring);
                    return;
                }

                if (!ValidBox(settings.GroundCenter, settings.GroundSize) || !ValidBox(settings.StepCenter, settings.StepSize))
                {
                    Debug.LogError("Studio Target Settings needs finite surface positions and positive box dimensions.", authoring);
                    return;
                }

                AddSurface("Studio IK Ground", settings.GroundCenter, settings.GroundSize);
                var step = AddSurface("Studio IK Step", settings.StepCenter, settings.StepSize);
                AddComponent(GetEntity(TransformUsageFlags.Dynamic), new StudioTargetRig { Step = step });
            }

            static bool ValidBox(float3 center, float3 size) =>
                math.all(math.isfinite(center)) && math.all(math.isfinite(size)) && math.all(size > 0f);

            Entity AddSurface(string name, float3 center, float3 size)
            {
                var collider = Unity.Physics.BoxCollider.Create(new BoxGeometry
                {
                    Center = float3.zero,
                    Orientation = quaternion.identity,
                    Size = size,
                    BevelRadius = 0f
                }, new CollisionFilter { BelongsTo = GroundMask, CollidesWith = GroundMask }, Unity.Physics.Material.Default);
                AddBlobAsset(ref collider, out _);

                var entity = CreateAdditionalEntity(TransformUsageFlags.ManualOverride, false, name);
                AddComponent(entity, LocalTransform.FromPosition(center));
                AddComponent(entity, new LocalToWorld { Value = float4x4.Translate(center) });
                AddComponent(entity, new PhysicsCollider { Value = collider });
                AddSharedComponent(entity, new PhysicsWorldIndex());
                return entity;
            }
        }
    }

    internal struct StudioTargetRig : IComponentData
    {
        public Entity Step;
    }
}
