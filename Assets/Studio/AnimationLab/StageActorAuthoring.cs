using SA;
using SA.Reactions;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;

namespace Studio.AnimationLab
{
    public struct StageHero : IComponentData { }
    public struct StageModel : IComponentData { }

    public struct StageClips : IComponentData
    {
        public uint Idle;
        public uint Walk;
        public uint Run;
        public uint Sprint;
        public uint Gesture;
        public uint Punch;
        public uint Dance;
        public uint Flinch;
        public uint Spell;
        public uint Mask;
    }

    public sealed class StageActorAuthoring : MonoBehaviour
    {
        public AnimationStageSettings Settings;
        public bool Proportions;
    }

    public sealed class StageActorBaker : Baker<StageActorAuthoring>
    {
        public override void Bake(StageActorAuthoring authoring)
        {
            var settings = authoring.Settings;
            if (!settings)
            {
                Debug.LogError("Assign an Animation Stage Settings asset to the stage actor.", authoring);
                return;
            }
            DependsOn(settings);
            var actor = GetEntity(TransformUsageFlags.Dynamic);
            if (authoring.Proportions)
            {
                AddComponent<StageModel>(actor);
                return;
            }
            AddComponent<StageHero>(actor);
            AddComponent(actor, new HitReactionState { ClipName = Hash(settings.Flinch), Layer = 2, Weight = 1f, FadeSeconds = settings.ActionFade });
            AddComponent(actor, new StageClips
            {
                Idle = Hash(settings.Idle), Walk = Hash(settings.Walk), Run = Hash(settings.Run), Sprint = Hash(settings.Sprint),
                Gesture = Hash(settings.Gesture), Punch = Hash(settings.Punch), Dance = Hash(settings.Dance),
                Flinch = Hash(settings.Flinch), Spell = Hash(settings.Spell), Mask = Names.Hash("UpperBody")
            });
        }

        uint Hash(AnimationClip clip)
        {
            if (!clip) return 0;
            DependsOn(clip);
            return Names.Hash(new FixedString64Bytes(clip.name));
        }
    }
}
