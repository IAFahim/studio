using System;
using Bond.Influence.Playground;
using Bond.Lego;
using Bond.Unity.SvLego;
using Gi.Entities;
using LegoPackSv;
using Sv.Unity.Timelines;
using Tl.Pack.Influence;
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
        [Tooltip("The rule of the Lego pack that the showcase arms at Start, by its name in the pack. The default boosts Power when health runs low and shield is zero.")]
        public string PackRuleName = "low_hp_shield";
        [Tooltip("Seconds between the commands sent to sv. It hits the first unit until its health is low, then heals it back to full.")]
        [Min(0.1f)] public float SecondsBetweenCommands = 0.6f;
        [Tooltip("Hits stop and heals start when health falls to this share of the maximum.")]
        [Range(0.05f, 0.9f)] public float HealBelow = 0.25f;
        [Tooltip("Controls the health and power demo update rate.")]
        [Range(10, 120)] public int StepsPerSecond = 60;

        [Tooltip("The first cast member's Health drives the Leader’s Pull gain. Clear the source to use the clip’s authored gain.")]
        public SvWeave LeaderPull;
        [HideInInspector] public global::Tl.TlTimeline LeaderTimeline;

        public BondSvLegoSession Session { get; private set; }
        public int PackRule { get; private set; } = -1;
        public StudioShowcaseData Shown => shown;

        StudioShowcaseData shown;
        World world;
        Entity data;
        EntityQuery playbacks;
        EntityQuery followers;
        EntityQuery fieldStats;
        bool hasLeaderQueries;
        EntityQuery leaders;
        EntityQuery libraries;
        EntityQuery publishers;
        Entity leader;
        SvTimelineRows rows;
        global::Sv.World.SlotTracker cast;
        ulong lifetime;
        SvWeave source;
        uint publication;
        int leaderOrder;
        global::Tl.TlAssetId boundTimeline;
        uint sampledFrame;
        int boundSlot;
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

            if (SvWorld.Cast == null || SvWorld.Cast.Count == 0)
            {
                RejectSession();
                return;
            }

            Session = new BondSvLegoSession(SvWorld);
            Session.Driver.Paused = false;
            if (Session.Units.Count == 0 || !Session.TryVerb("hit", out hit) || !Session.TryVerb("heal", out heal))
            {
                RejectSession();
                return;
            }

            ArmPowerRule();
            basePower = Session.Power(0);

            world = World.DefaultGameObjectInjectionWorld;
            var entities = world.EntityManager;
            data = entities.CreateEntity(typeof(StudioShowcaseData));
            playbacks = entities.CreateEntityQuery(ComponentType.ReadOnly<Playback>());
            followers = entities.CreateEntityQuery(ComponentType.ReadOnly<BondFollower>());
            fieldStats = entities.CreateEntityQuery(ComponentType.ReadOnly<GiStats>());
        }

        void RejectSession()
        {
            Session?.Dispose();
            Session = null;
            Debug.LogError("Studio Showcase: the sv Lego world has no unit, or no hit and heal verbs.", this);
            enabled = false;
        }

        void ArmPowerRule()
        {
            PackRule = Array.IndexOf(BondGeneratedRules.Names, PackRuleName);
            if (PackRule < 0)
            {
                shown.PowerRuleFailed = true;
                Debug.LogError("Studio Showcase could not find the pack rule ‘" + PackRuleName + "’ in the Lego pack. Pick one of its rules in Pack Rule.", this);
                return;
            }

            var result = Session.ArmPackRule(PackRule, out var hashMatches);
            shown.PowerRuleFailed = result.Verdict != Bond.Verdict.Accepted || !hashMatches;
            if (shown.PowerRuleFailed)
                Debug.LogError("Studio Showcase could not arm the pack rule ‘" + PackRuleName + "’. " +
                    (hashMatches ? result.Reason.ToString() : "The rule does not match the Lego pack."), this);
        }

        void Update()
        {
            if (Session == null) return;
            StepSv(Time.deltaTime);
            SendCommands(Time.deltaTime);
            if (world != null && world.IsCreated)
            {
                if (LeaderPull != null || rows != null) UpdateLeader(world.EntityManager);
                Show(world.EntityManager);
            }
            else Disconnect();
        }

        void UpdateLeader(EntityManager manager)
        {
            if (LeaderPull == null || Session.Units.Count == 0)
            {
                Disconnect();
                return;
            }
            int slot = Session.Units[0].Slot;
            if (cast == null || slot != boundSlot)
            {
                ReleaseLeader();
                cast ??= Session.World.Loop.World.TrackSlots();
                boundSlot = slot;
                lifetime = cast.LifetimeOf(slot);
            }
            if (lifetime == 0 || cast.LifetimeOf(slot) != lifetime)
            {
                ReleaseLeader();
                return;
            }

            if (!hasLeaderQueries)
            {
                leaders = manager.CreateEntityQuery(new EntityQueryDesc
                {
                    All = new[] { ComponentType.ReadOnly<GiEmitter>(), ComponentType.ReadOnly<Emission>(),
                        ComponentType.ReadOnly<Playback>(), ComponentType.ReadOnly<TlTimelineSet>() },
                    Options = EntityQueryOptions.IgnoreComponentEnabledState
                });
                libraries = manager.CreateEntityQuery(ComponentType.ReadOnly<TimelineLibrary>());
                publishers = manager.CreateEntityQuery(ComponentType.ReadOnly<TimelineParams>());
                hasLeaderQueries = true;
            }
            if (!libraries.TryGetSingleton<TimelineLibrary>(out var library) || !library.Kinds.IsCreated ||
                library.Kinds.ParamCount == 0 || !LeaderTimeline.IsValid)
            {
                ReleaseLeader();
                return;
            }

            if (rows != null && (source != LeaderPull || library.Generation != publication || boundTimeline != LeaderTimeline.Asset))
                ReleaseLeader();
            if (rows != null && leaderOrder != manager.GetComponentOrderVersion<TlTimelineSet>())
            {
                if (leader != FindLeader(manager)) ReleaseLeader();
                leaderOrder = manager.GetComponentOrderVersion<TlTimelineSet>();
            }

            if (rows == null)
            {
                if (!publishers.IsEmptyIgnoreFilter) return;
                var actor = FindLeader(manager);
                if (actor == Entity.Null || manager.HasComponent<TimelineParamRow>(actor) ||
                    manager.HasComponent<global::Sv.Unity.SvSlot>(actor) &&
                    manager.GetComponentData<global::Sv.Unity.SvSlot>(actor).Value != slot) return;
                rows = LeaderPull.Open(manager, PackData.Create(), Session.World.Loop.World, library.Kinds);
                try
                {
                    rows.Bind(actor, slot);
                    source = LeaderPull;
                    leader = actor;
                    publication = library.Generation;
                    leaderOrder = manager.GetComponentOrderVersion<TlTimelineSet>();
                    boundTimeline = LeaderTimeline.Asset;
                }
                catch
                {
                    ReleaseLeader();
                    throw;
                }
            }
            else if (sampledFrame == Session.Frame) return;

            rows.Sample();
            sampledFrame = Session.Frame;
            if (rows.Count == 0) ReleaseLeader();
        }

        Entity FindLeader(EntityManager manager)
        {
            if (leaders.IsEmptyIgnoreFilter) return Entity.Null;
            var match = Entity.Null;
            using var candidates = leaders.ToEntityArray(Allocator.Temp);
            foreach (var actor in candidates)
            {
                var tracks = manager.GetBuffer<TlTimelineSet>(actor, true);
                if (tracks.Length == 0 || !tracks[0].Blob.IsCreated ||
                    global::Tl.TlAssetIds.ToAssetId(tracks[0].Blob.Value.Asset) != LeaderTimeline.Asset)
                    continue;
                if (match != Entity.Null) return Entity.Null;
                match = actor;
            }
            return match;
        }

        void OnDisable() => Disconnect();

        void Disconnect()
        {
            ReleaseLeader();
            cast?.Dispose();
            cast = null;
        }

        void ReleaseLeader()
        {
            rows?.Dispose();
            rows = null;
            source = null;
            leader = Entity.Null;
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

        unsafe int LeaderTick(EntityManager entities)
        {
            if (LeaderPull != null)
            {
                if (leader == Entity.Null || !entities.Exists(leader)) return 0;
                global::Tl.Playback selected;
                return TimelineTicks.Read(entities, leader, &selected, 1) > 0 ? selected.Tick : 0;
            }
            using var playing = playbacks.ToEntityArray(Allocator.Temp);
            foreach (var entity in playing)
            {
                global::Tl.Playback leader;
                if (TimelineTicks.Read(entities, entity, &leader, 1) > 0) return leader.Tick;
            }

            return 0;
        }

        void OnDestroy()
        {
            Disconnect();
            if (world != null && world.IsCreated)
            {
                var entities = world.EntityManager;
                DisposeQuery(entities, ref publishers);
                DisposeQuery(entities, ref libraries);
                DisposeQuery(entities, ref leaders);
                DisposeQuery(entities, ref fieldStats);
                DisposeQuery(entities, ref followers);
                DisposeQuery(entities, ref playbacks);
                if (entities.Exists(data)) entities.DestroyEntity(data);
            }
            Session?.Dispose();
            Session = null;
        }

        static void DisposeQuery(EntityManager manager, ref EntityQuery query)
        {
            if (manager.IsQueryValid(query)) query.Dispose();
            query = default;
        }
    }
}
