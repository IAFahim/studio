using System;
using SA;
using SA.Reactions;
using Unity.Entities;
using Unity.Mathematics;

namespace Studio.AnimationLab
{
    public sealed class HeroMotion
    {
        readonly EntityManager manager;
        readonly Entity actor;
        readonly AnimationStageSettings settings;
        readonly ClipId[] gaits;
        readonly ClipId[] gestures;
        readonly ClipId dance;
        readonly MaskId upper;
        uint request;
        int previous = -1;
        bool previousMirror;
        bool previousInertia;
        int action;
        float releaseTime;

        public bool Mirrored { get; set; }
        public bool Smooth { get; set; } = true;
        public bool Talking { get; set; }
        public float Gait { get; set; }
        public bool Dancing { get; set; }

        public HeroMotion(EntityManager manager, Entity actor, AnimationStageSettings settings)
        {
            this.manager = manager;
            this.actor = actor;
            this.settings = settings;
            var selection = manager.GetComponentData<StageClips>(actor);
            var clips = manager.GetBuffer<ClipAsset>(actor, true);
            ClipId Resolve(uint hash)
            {
                var id = Names.Clip(clips.AsNativeArray().AsReadOnlySpan(), hash);
                if (id.IsNone) throw new InvalidOperationException("Assign the stage motions to the hero rig and settings.");
                return id;
            }
            gaits = new[] { Resolve(selection.Idle), Resolve(selection.Walk), Resolve(selection.Run), Resolve(selection.Sprint) };
            gestures = new[] { Resolve(selection.Gesture), Resolve(selection.Punch), Resolve(selection.Spell) };
            dance = Resolve(selection.Dance);
            upper = Names.Mask(manager.GetBuffer<MaskAsset>(actor, true).AsNativeArray().AsReadOnlySpan(), selection.Mask);
            if (upper.IsNone) throw new InvalidOperationException("The stage needs the Upper Body mask.");
        }

        public void Trigger(int index)
        {
            if (index == 0)
            {
                HitReactions.Play(manager, actor);
                return;
            }
            action = index;
            releaseTime = manager.GetBuffer<ClipAsset>(actor, true)[gestures[index].Index].Value.Value.Duration;
        }

        public void Reset()
        {
            action = 0;
            Talking = false;
            Dancing = false;
            Mirrored = false;
            Gait = 0;
            Smooth = true;
        }

        public void Tick(float delta, float rate)
        {
            manager.SetComponentData(actor, new TimeScale { Value = rate });
            var states = manager.GetBuffer<ClipState>(actor);
            var intents = manager.GetBuffer<TransitionIntent>(actor);
            var options = PlayOptions.Default.WithMirror(Mirrored);
            int lower = math.min((int)math.clamp(Gait, 0f, 3f), 2);
            int active = Dancing ? 3 : lower;
            if (active != previous || previousMirror != Mirrored || previousInertia != Smooth)
            {
                request++;
                previous = active;
                previousMirror = Mirrored;
                previousInertia = Smooth;
            }
            if (Dancing)
            {
                if (Smooth) TransitionPlayback.PlaySynced(ref states, ref intents, request, dance, settings.TransitionSeconds, options);
                else Playback.CrossFade(ref states, dance, settings.TransitionSeconds, options);
            }
            else
            {
                Span<float> weights = stackalloc float[2];
                BlendSpace.Linear(stackalloc float[] { lower, lower + 1 }, Gait, weights);
                var pair = gaits.AsSpan(lower, 2);
                if (Smooth) TransitionPlayback.Blend(ref states, ref intents, request, pair, weights, settings.TransitionSeconds, options);
                else Playback.Blend(ref states, pair, weights, settings.TransitionSeconds, options);
            }
            if (action > 0)
            {
                var id = gestures[action];
                float length = manager.GetBuffer<ClipAsset>(actor, true)[id.Index].Value.Value.Duration;
                Playback.CrossFade(ref states, id, settings.ActionFade, options.WithMask(upper).WithLayer(1)
                    .WithWrap(Wrap.Clamp).WithRestart(releaseTime == length));
                releaseTime -= delta * rate;
                if (releaseTime <= 0) action = 0;
            }
            else if (Talking)
                Playback.CrossFade(ref states, gestures[0], settings.ActionFade,
                    options.WithMask(upper).WithLayer(1).WithMode(ClipMode.Additive));
            else
                Playback.Stop(ref states, 1, settings.ActionFade);
        }
    }
}
