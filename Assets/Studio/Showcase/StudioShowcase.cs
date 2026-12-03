using Bond.Influence.Playground;
using Bond.Lego;
using Bond.Unity.SvLego;
using Gi.Entities;
using Tl.Unity;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;

namespace Studio.Showcase
{
    [AddComponentMenu("Studio/Showcase")]
    public sealed class StudioShowcase : MonoBehaviour
    {
        [Tooltip("The Lego world that bond runs on sv: its units, verbs and pack rules. Bond > Build Sv Lego Playground makes it.")]
        public BondSvLegoWorldSettings SvWorld;
        [Tooltip("The pack rule armed at start. Rule 1 (low_hp_shield) boosts Power when the unit's health runs low.")]
        [Min(0)] public int PackRule = 1;
        [Tooltip("Seconds between the commands sent to sv. It hits the first unit until its health is low, then heals it back to full.")]
        [Min(0.1f)] public float SecondsBetweenCommands = 0.6f;
        [Tooltip("Hits stop and heals start when health falls to this share of the maximum.")]
        [Range(0.05f, 0.9f)] public float HealBelow = 0.25f;
        [Tooltip("How many times a second bond steps sv, its Tl world and its Gi field together.")]
        [Range(10, 120)] public int StepsPerSecond = 60;

        public BondSvLegoSession Session { get; private set; }
        public StudioShowcaseData Shown => shown;

        StudioShowcaseData shown;
        World world;
        Entity data;
        EntityQuery playbacks;
        EntityQuery followers;
        EntityQuery fieldStats;
        float commandClock;
        bool healing;
        int basePower;
        ushort hit;
        ushort heal;

        void Start()
        {
            if (SvWorld == null)
            {
                Debug.LogError("Studio Showcase has no Sv World. Assign BondSvLegoWorld (Bond > Build Sv Lego Playground makes it).", this);
                enabled = false;
                return;
            }

            Session = new BondSvLegoSession(SvWorld);
            if (Session.Units.Count == 0 || !Session.TryVerb("hit", out hit) || !Session.TryVerb("heal", out heal))
            {
                Debug.LogError("Studio Showcase: the sv Lego world has no unit, or no hit and heal verbs.", this);
                enabled = false;
                return;
            }

            if (PackRule < BondGeneratedRules.Count) Session.ArmPackRule(PackRule, out _);
            basePower = Session.Power(0);

            world = World.DefaultGameObjectInjectionWorld;
            var entities = world.EntityManager;
            data = entities.CreateEntity(typeof(StudioShowcaseData));
            playbacks = entities.CreateEntityQuery(ComponentType.ReadOnly<Playback>());
            followers = entities.CreateEntityQuery(ComponentType.ReadOnly<BondFollower>());
            fieldStats = entities.CreateEntityQuery(ComponentType.ReadOnly<GiStats>());
        }

        void Update()
        {
            if (Session == null) return;
            StepSv(Time.deltaTime);
            SendCommands(Time.deltaTime);
            if (world != null && world.IsCreated) Show(world.EntityManager);
        }

        void StepSv(float seconds)
        {
            Session.Driver.StepsPerSecond = StepsPerSecond;
            if (!Session.Driver.BeforeStep(seconds)) return;
            Session.World.Step();
            Session.Driver.AfterStep();
        }

        void SendCommands(float seconds)
        {
            commandClock += seconds;
            if (commandClock < SecondsBetweenCommands) return;
            commandClock = 0f;

            var health = Session.Health(0);
            var max = Mathf.Max(1, Session.MaxHealth(0));
            if (!healing && health <= max * HealBelow) healing = true;
            else if (healing && health >= max) healing = false;

            var verb = healing ? heal : hit;
            Session.Say(healing ? "heal" : "hit", 0, Session.DefaultAmountOf(verb), 0, BondSvLegoSession.Designer, 10000);
        }

        void Show(EntityManager entities)
        {
            shown.Frame = (int)Session.Frame;
            shown.Health = Session.Health(0);
            shown.MaxHealth = Session.MaxHealth(0);
            shown.HealthFraction = shown.MaxHealth > 0 ? Mathf.Clamp01((float)shown.Health / shown.MaxHealth) : 0f;
            shown.Power = Session.Power(0);
            shown.Boosted = shown.Power > basePower;
            shown.RulesFired = (int)Session.Driver.FiresTotal;
            shown.Followers = followers.CalculateEntityCount();
            shown.LeaderTick = LeaderTick(entities);
            if (fieldStats.CalculateEntityCount() == 1)
            {
                var stats = fieldStats.GetSingleton<GiStats>();
                shown.ChangedTiles = stats.ChangedTiles;
                shown.Sensed = stats.Sensed;
            }

            if (entities.Exists(data)) entities.SetComponentData(data, shown);
        }

        int LeaderTick(EntityManager entities)
        {
            using var playing = playbacks.ToEntityArray(Allocator.Temp);
            foreach (var entity in playing)
            {
                var buffer = entities.GetBuffer<Playback>(entity, true);
                if (buffer.Length > 0) return buffer[0].Tick;
            }

            return 0;
        }

        void OnDestroy()
        {
            if (world != null && world.IsCreated && world.EntityManager.Exists(data)) world.EntityManager.DestroyEntity(data);
            Session?.Dispose();
            Session = null;
        }
    }
}
