using SA.IK;
using SA.Reactions;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Studio.AnimationLab
{
    public static class StudioTargets
    {
        public static bool Apply(EntityManager manager, Entity hero, float3 worldTarget, float lookWeight, float armWeight, bool plantFeet)
        {
            if (!IsHero(manager, hero) || !math.all(math.isfinite(worldTarget)) ||
                !manager.HasBuffer<LookAtConstraint>(hero) || !manager.HasBuffer<TwoBoneConstraint>(hero) || !manager.HasComponent<LegIK>(hero))
                return false;

            var looks = manager.GetBuffer<LookAtConstraint>(hero);
            var arms = manager.GetBuffer<TwoBoneConstraint>(hero);
            if (looks.Length != 1 || arms.Length != 1)
                return false;

            var look = looks[0];
            var arm = arms[0];
            var target = look.Target;
            if (target == Entity.Null || target != arm.Target || !manager.Exists(target) ||
                !manager.HasComponent<LocalTransform>(target) || manager.HasComponent<Parent>(target))
                return false;

            var targetTransform = manager.GetComponentData<LocalTransform>(target);
            targetTransform.Position = worldTarget;
            manager.SetComponentData(target, targetTransform);

            look.Position = worldTarget;
            look.Weight = Weight(lookWeight);
            looks[0] = look;
            arm.Position = worldTarget;
            arm.Weight = Weight(armWeight);
            arms[0] = arm;
            manager.SetComponentEnabled<LegIK>(hero, plantFeet);
            if (!manager.HasComponent<IKEnabled>(hero))
                manager.AddComponent<IKEnabled>(hero);
            return true;
        }

        public static bool MoveStep(EntityManager manager, Entity hero, float3 center)
        {
            if (!IsHero(manager, hero) || !math.all(math.isfinite(center))) return false;
            var step = manager.GetComponentData<StudioTargetRig>(hero).Step;
            if (!manager.HasComponent<LocalTransform>(step) || !manager.HasComponent<LocalToWorld>(step)) return false;
            manager.SetComponentData(step, LocalTransform.FromPosition(center));
            manager.SetComponentData(step, new LocalToWorld { Value = float4x4.Translate(center) });
            return true;
        }

        public static void Disable(EntityManager manager, Entity hero)
        {
            if (!IsHero(manager, hero))
                return;

            if (manager.HasComponent<LegIK>(hero))
                manager.SetComponentEnabled<LegIK>(hero, false);
            if (manager.HasComponent<IKEnabled>(hero))
                manager.RemoveComponent<IKEnabled>(hero);
        }

        static bool IsHero(EntityManager manager, Entity hero) =>
            hero != Entity.Null && manager.Exists(hero) && manager.HasComponent<StudioTargetRig>(hero);

        static float Weight(float value) => math.isfinite(value) ? math.saturate(value) : 0f;
    }
}
