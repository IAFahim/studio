#if UNITY_ANDROID && STUDIO_PHONE_TIMELINE
using Phone;
using Unity.Burst;
using Unity.Entities;

[BurstCompile]
[UpdateInGroup(typeof(InitializationSystemGroup))]
public partial struct PhoneDancerSystem : ISystem
{
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<Crowd>();
        state.RequireForUpdate<PhoneCrowdLimits>();
    }

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        ref var crowd = ref SystemAPI.GetSingletonRW<Crowd>().ValueRW;
        if (crowd.Spawned == 0)
            crowd.Count = System.Math.Min(crowd.Count, SystemAPI.GetSingleton<PhoneCrowdLimits>().Dancers);
        state.Enabled = false;
    }
}
#endif
