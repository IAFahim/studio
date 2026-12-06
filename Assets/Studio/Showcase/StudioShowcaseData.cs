using Unity.Entities;
using Unity.Properties;

namespace Studio.Showcase
{
    [GeneratePropertyBag]
    public struct StudioShowcaseData : IComponentData
    {
        public int LeaderTick;
        public int ChangedTiles;
        public int Sensed;
        public int Followers;
        public int Frame;
        public int Health;
        public int MaxHealth;
        public float HealthFraction;
        public int Power;
        public bool Boosted;
        public int RulesFired;
        public bool PowerRuleFailed;
    }
}
