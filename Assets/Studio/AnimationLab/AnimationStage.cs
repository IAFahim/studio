using System;
using System.Collections.Generic;
using SA;
using SA.Inbetween.Clips;
using SA.Reactions;
using Unity.Collections;
using Unity.Entities;
using Unity.Rendering;
using UnityEngine;
using UnityEngine.UIElements;

namespace Studio.AnimationLab
{
    public enum CrowdPlayback { Shared, Individual, Burst, Cached }

    public struct StageLaunch : IComponentData
    {
        public StagePage Page;
        public StageView View;
        public int Count;
        public bool Individual;
        public bool Compare;
        public bool MoveStep;
        public bool Burst;
        public bool Cached;
        public bool Geometry;
        public bool HighDetail;
        public bool NoShadows;
        public bool Dance;
        public bool InspectStep;
        public bool Posed;
    }

    [DefaultExecutionOrder(50)]
    public sealed class AnimationStage : MonoBehaviour
    {
        public AnimationStageSettings Settings;
        public StudioTargetSettings Targets;
        public Camera Camera;
        public UIDocument Controls;
        public Transform Marker;
        public Transform Step;
        public Light Sun;

        World world;
        EntityManager manager;
        EntityQuery heroes;
        EntityQuery models;
        readonly List<Entity> heroMeshes = new List<Entity>();
        readonly List<Entity> modelMeshes = new List<Entity>();
        CrowdCast cast;
        StageControls panel;
        StageGuide guide;
        Rect previousSpace;
        bool dirty;
        float elapsed;
        float waiting;
        int frames;
        int warming;
        int samples;
        int sampledFrames;
        float sampledTime;
        float targetTime;
        float stepPhase;
        bool movingStep;
        bool tracking;
        bool look;
        bool reach;
        bool plant;
        bool feet;
        bool side;
        bool dancing;
        bool shadow = true;
        bool slow;
        int clip;
        SaClipHandle baked;
        bool clipRejected;

        public Entity Hero { get; private set; }
        public Entity Model { get; private set; }
        public HeroMotion Motion { get; private set; }
        public CrowdView Crowd { get; private set; }
        public StagePage Page { get; private set; }
        public StageView View { get; private set; }
        public int Count { get; private set; }
        public CrowdPlayback PlaybackMode { get; private set; }
        public bool CanCompare => Crowd != null && Count > 0 && Count <= Crowd.IndependentLimit;
        public bool Comparing { get; private set; }
        public float CpuFps { get; private set; }
        public float GpuFps { get; private set; }
        public bool Independent => PlaybackMode is CrowdPlayback.Individual or CrowdPlayback.Burst;
        public bool Cached => PlaybackMode == CrowdPlayback.Cached;
        public bool Geometry { get; private set; }
        public bool HighDetail { get; private set; }
        public bool Paused { get; private set; }
        public bool HasLeftLegAdjustment { get; private set; }
        public bool Ready => Motion != null;
        public bool Guiding => guide != null && guide.Running;
        public ulong GuideRun => guide?.RunId ?? 0;
        public bool GuideCompleted => guide != null && guide.Completed;
        public float Rate => Paused ? 0 : slow ? .25f : 1f;

        void Start()
        {
            panel = new StageControls(this);
            guide = new StageGuide(this, panel);
            world = World.DefaultGameObjectInjectionWorld;
            if (world == null || !world.IsCreated)
            {
                panel.Message("Start this scene with an Entities world.");
                return;
            }
            manager = world.EntityManager;
            heroes = manager.CreateEntityQuery(ComponentType.ReadOnly<StageHero>());
            models = manager.CreateEntityQuery(ComponentType.ReadOnly<StageModel>());
            Step.position = Targets.StepCenter;
            Step.localScale = Targets.StepSize;
            Step.gameObject.SetActive(false);
            Marker.gameObject.SetActive(false);
        }

        void Bind()
        {
            if (heroes.CalculateEntityCount() != 1 || models.CalculateEntityCount() != 1)
            {
                waiting += Time.unscaledDeltaTime;
                if (waiting > 15) panel.Message("Waiting for the Cast SubScene. Check the hero and Shape rig in the Inspector.");
                return;
            }
            Hero = heroes.GetSingletonEntity();
            Model = models.GetSingletonEntity();
            Skin source = default;
            using (var query = manager.CreateEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<Skin>(), ComponentType.ReadOnly<MaterialMeshInfo>() },
                Options = EntityQueryOptions.IgnoreComponentEnabledState
            }))
            {
                using var renderers = query.ToEntityArray(Allocator.Temp);
                foreach (var renderer in renderers)
                {
                    var skin = manager.GetComponentData<Skin>(renderer);
                    if (skin.Rig == Hero)
                    {
                        heroMeshes.Add(renderer);
                        source = skin;
                    }
                    if (skin.Rig == Model) modelMeshes.Add(renderer);
                }
            }

            Motion = new HeroMotion(manager, Hero, Settings);
            Debug.Log($"SA stage {SystemInfo.graphicsDeviceType} hero bones={manager.GetComponentData<Rig>(Hero).Value.Value.Bones.Length} clips={manager.GetBuffer<ClipAsset>(Hero, true).Length} GPU lanes={SystemInfo.maxComputeWorkGroupSizeX}");
            if (source.Value.IsCreated && SystemInfo.supportsComputeShaders && SystemInfo.supportsInstancing
                && Settings.Crowd.shader.isSupported && Settings.Impostors.shader.isSupported
                && Supports("Animate") && Supports("Deform"))
            {
                cast = new CrowdCast(world, Hero, source, Settings);
                Crowd = new CrowdView(world, cast, Settings, Camera);
            }
            using var launches = manager.CreateEntityQuery(ComponentType.ReadOnly<StageLaunch>());
            var launch = launches.IsEmptyIgnoreFilter ? new StageLaunch { View = Settings.StartingView } : launches.GetSingleton<StageLaunch>();
            if (!launches.IsEmptyIgnoreFilter) manager.DestroyEntity(launches.GetSingletonEntity());
            panel.Message(null);
            Show(launch.Page);
            if (launch.Count > 0) SetCount(launch.Count);
            View = launch.View;
            PlaybackMode = launch.Burst && CanCompare ? CrowdPlayback.Burst :
                launch.Individual && CanCompare ? CrowdPlayback.Individual :
                launch.Cached ? CrowdPlayback.Cached : CrowdPlayback.Shared;
            Geometry = launch.Geometry;
            HighDetail = launch.HighDetail && Crowd != null && Crowd.HasHigherDetail(Count);
            shadow = !launch.NoShadows;
            dancing = launch.Dance;
            feet = launch.InspectStep;
            movingStep = launch.MoveStep && Page == StagePage.Targets && Targets.StepHeight > .01f;
            if (launch.Compare && Page == StagePage.Crowd && CanCompare) StartComparison();
            if (launch.Posed)
            {
                if (Page == StagePage.Shape) SetProportions(1, -1);
                if (Page == StagePage.Motion)
                {
                    Motion.Gait = 1.6f;
                    Motion.Talking = true;
                    Motion.Mirrored = true;
                }
            }
            Refresh();
        }

        bool Supports(string kernel) => Settings.Deform != null && Settings.Deform.HasKernel(kernel)
            && Settings.Deform.IsSupported(Settings.Deform.FindKernel(kernel));

        public void Show(StagePage page)
        {
            if (page != StagePage.Shape && baked.IsValid) SetClip(1);
            Page = page;
            if (page != StagePage.Targets) StudioTargets.Disable(manager, Hero);
            bool shaped = page == StagePage.Shape;
            foreach (var renderer in heroMeshes) manager.SetComponentEnabled<MaterialMeshInfo>(renderer, !shaped);
            foreach (var renderer in modelMeshes) manager.SetComponentEnabled<MaterialMeshInfo>(renderer, shaped);
            Marker.gameObject.SetActive(page == StagePage.Targets);
            Step.gameObject.SetActive(page == StagePage.Targets);
            if (page != StagePage.Crowd) Crowd?.Layout(0, CrowdPlayback.Shared, false);
            ResetPage();
        }

        void ResetPage()
        {
            ClearComparison();
            Paused = slow = dancing = side = feet = false;
            tracking = reach = look = plant = shadow = true;
            Motion.Reset();
            if (Page == StagePage.Motion) Motion.Gait = 1;
            targetTime = 0;
            if (Page == StagePage.Targets) SetStep(Targets.StepHeight);
            Marker.position = Targets.TargetPosition;
            if (Page == StagePage.Crowd)
            {
                Count = Settings.StartingCount;
                PlaybackMode = CrowdPlayback.Shared;
                Geometry = HighDetail = false;
                View = Settings.StartingView;
            }
            if (Page == StagePage.Shape)
            {
                SetProportions(0, 0);
                SetClip(1);
            }
            dirty = true;
            Refresh();
        }

        public void SetCount(int count)
        {
            if (Array.IndexOf(Settings.Sizes, count) < 0) return;
            ClearComparison();
            Count = count;
            View = StageView.Overview;
            if (Independent && (Count > Settings.IndependentLimit || !CanCompare)) PlaybackMode = CrowdPlayback.Shared;
            if (Crowd == null || !Crowd.HasHigherDetail(Count)) HighDetail = false;
            dirty = true;
            Refresh();
        }

        public void SetStep(float height)
        {
            if (Page != StagePage.Targets || !float.IsFinite(height)) return;
            movingStep = false;
            var level = Mathf.InverseLerp(.01f, Targets.StepHeight, height);
            stepPhase = Mathf.Acos(2 * level - 1);
            PlaceStep(level);
        }

        void PlaceStep(float level)
        {
            float height = Mathf.Lerp(.01f, Targets.StepHeight, level);
            Vector3 center = Targets.StepCenter;
            center.y = height - Targets.StepHeight * .5f;
            if (!StudioTargets.MoveStep(manager, Hero, center))
            {
                movingStep = false;
                panel.Message("Rebuild Animation Studio to update the step collider.");
                return;
            }
            Step.position = center;
            panel.Step(height, movingStep);
        }

        public void SetGait(float gait)
        {
            Motion.Dancing = false;
            Motion.Gait = Mathf.Clamp(gait, 0, 3);
            Refresh();
        }

        public void SetProportions(float legLength, float rightArm, float leftLeg = 0)
        {
            var legs = Mathf.Clamp(legLength, -1, 1);
            var arm = Mathf.Clamp(rightArm, -1, 1);
            var left = Mathf.Clamp(leftLeg, -1, 1);
            if (!StudioShape.SetSliders(manager, Model, legs, arm, left, out bool hasLeftLeg))
            {
                panel.Message("Check the Shape channels on the model.");
                return;
            }
            HasLeftLegAdjustment = hasLeftLeg;
            panel.Proportions(legs, arm, left, hasLeftLeg);
        }

        void PlayBaked()
        {
            if (Page != StagePage.Shape || baked.IsValid || !Settings.BakedClip) return;
            clipRejected = !SaClipRuntime.TryAttach(manager, Model, Settings.BakedClip.Bytes, true, true, out baked, out _);
        }

        void ReleaseBaked()
        {
            if (!baked.IsValid) return;
            SaClipRuntime.Detach(manager, Model, baked);
            baked = default;
        }

        void SetClip(int index)
        {
            if (!StudioShape.SelectClip(manager, Model, index))
            {
                panel.Message("Assign Idle, Walk and Jog to the Shape family.");
                return;
            }
            ReleaseBaked();
            clipRejected = false;
            clip = index;
        }

        public void Aim(Vector2 screen)
        {
            if (!Ready || Page != StagePage.Targets || feet) return;
            var ray = Camera.ScreenPointToRay(screen);
            var origin = Targets.TargetPosition;
            var plane = new Plane(Vector3.forward, origin);
            if (!plane.Raycast(ray, out float distance)) return;
            var hit = ray.GetPoint(distance);
            tracking = false;
            Marker.position = new Vector3(Mathf.Clamp(hit.x, -.42f, .68f), Mathf.Clamp(hit.y, .88f, 1.87f), origin.z);
            panel.On("track", false);
        }

        void ClearComparison()
        {
            if (Comparing || CpuFps > 0) dirty = true;
            Comparing = false;
            CpuFps = GpuFps = 0;
            samples = sampledFrames = 0;
            sampledTime = 0;
        }

        void StartComparison()
        {
            ClearComparison();
            PlaybackMode = CrowdPlayback.Individual;
            Comparing = dirty = true;
        }

        void SampleEngine()
        {
            if (samples++ == 0) return;
            sampledFrames += frames;
            sampledTime += elapsed;
            if (samples < 4) return;
            float fps = sampledFrames / sampledTime;
            if (PlaybackMode == CrowdPlayback.Individual)
            {
                GpuFps = fps;
                PlaybackMode = CrowdPlayback.Burst;
                samples = sampledFrames = 0;
                sampledTime = 0;
            }
            else
            {
                CpuFps = fps;
                Comparing = false;
                PlaybackMode = CpuFps > GpuFps ? CrowdPlayback.Burst : CrowdPlayback.Individual;
                Debug.Log($"SA comparison {SystemInfo.graphicsDeviceType} rigs={Crowd.LivePoses} vertices={Crowd.DrawVertices} GPU={GpuFps:F2} CPU={CpuFps:F2} using={PlaybackMode}");
            }
            dirty = true;
            Refresh();
        }

        void OnApplicationPause(bool paused)
        {
            if (!paused || !Comparing) return;
            StartComparison();
            Refresh();
        }

        public void PlayGuide(float seconds = 16) => guide?.Start(seconds);

        public void StopGuide() => guide?.Stop();

        public void Choose(string control)
        {
            if (!Ready) return;
            if (control == "guide")
            {
                if (Guiding) StopGuide();
                else PlayGuide();
                return;
            }
            StopGuide();
            Perform(control);
        }

        internal void Perform(string control)
        {
            if (Page == StagePage.Crowd && (Comparing || CpuFps > 0)) ClearComparison();
            switch (control)
            {
                case "crowd": Show(StagePage.Crowd); return;
                case "motion": Show(StagePage.Motion); return;
                case "targets": Show(StagePage.Targets); return;
                case "shape": Show(StagePage.Shape); return;
                case "pause": Paused = !Paused; break;
                case "slow": slow = !slow; break;
                case "reset": ResetPage(); return;
                case "overview": View = StageView.Overview; dirty = true; break;
                case "close": View = StageView.FrontRow; dirty = true; break;
                case "street": View = StageView.CloseUp; dirty = true; break;
                case "auto":
                    if (Page == StagePage.Crowd && CanCompare && !Paused) StartComparison();
                    break;
                case "independent":
                case "burst":
                    if (!CanCompare) return;
                    PlaybackMode = control == "burst" ? CrowdPlayback.Burst : CrowdPlayback.Individual;
                    dirty = true;
                    break;
                case "cached": PlaybackMode = CrowdPlayback.Cached; dirty = true; break;
                case "shared": PlaybackMode = CrowdPlayback.Shared; dirty = true; break;
                case "geometry": Geometry = !Geometry; dirty = true; break;
                case "detail": HighDetail = !HighDetail && Crowd != null && Crowd.HasHigherDetail(Count); dirty = true; break;
                case "shadow": shadow = !shadow; break;
                case "all-dance": dancing = !dancing; break;
                case "idle": SetGait(0); return;
                case "walk": SetGait(1); return;
                case "run": SetGait(2); return;
                case "sprint": SetGait(3); return;
                case "dance": Motion.Dancing = !Motion.Dancing; break;
                case "talk": Motion.Talking = !Motion.Talking; break;
                case "mirror": Motion.Mirrored = !Motion.Mirrored; break;
                case "inertia": Motion.Smooth = !Motion.Smooth; break;
                case "punch": Motion.Trigger(1); break;
                case "cast": Motion.Trigger(2); break;
                case "flinch": Motion.Trigger(0); break;
                case "track": tracking = !tracking; break;
                case "look": look = !look; break;
                case "reach": reach = !reach; break;
                case "plant": plant = !plant; break;
                case "move-step": movingStep = !movingStep; break;
                case "feet-view": feet = !feet; dirty = true; break;
                case "shape-idle": SetClip(0); break;
                case "shape-walk": SetClip(1); break;
                case "shape-run": SetClip(2); break;
                case "shape-file": PlayBaked(); break;
                case "neutral": SetProportions(0, 0); break;
                case "turn": side = !side; dirty = true; break;
                default: return;
            }
            Refresh();
        }

        void Refresh()
        {
            panel.Select(Page, Paused, slow);
            if (Page == StagePage.Crowd)
            {
                panel.Ensemble(Count, View, Geometry, shadow, dancing);
                if (cast != null)
                {
                    var next = cast.Sequence;
                    next.Rate = Rate;
                    next.Dance = dancing;
                    cast.Sequence = next;
                    Crowd.Shadows = shadow;
                }
            }
            else if (Page == StagePage.Motion) panel.Playback(Motion);
            else if (Page == StagePage.Targets) panel.Aim(tracking, look, reach, plant, feet, movingStep);
            else panel.Shape(clip, side, baked.IsValid, clipRejected);
            Sun.shadows = shadow ? LightShadows.Hard : LightShadows.None;
            StudioShape.SetSpeed(manager, Model, Page == StagePage.Shape ? Rate : 0);
        }

        void Update()
        {
            if (world == null || !world.IsCreated) return;
            if (!Ready)
            {
                Bind();
                if (!Ready) return;
            }
            float dt = Time.deltaTime;
            Motion.Dancing = Page == StagePage.Crowd ? dancing : Motion.Dancing;
            Motion.Tick(dt, Page == StagePage.Shape ? 0 : Rate);
            if (Page != StagePage.Targets) return;
            if (movingStep && Rate > 0)
            {
                stepPhase = Mathf.Repeat(stepPhase + dt * Rate * 2 * Mathf.PI / Mathf.Max(.5f, Targets.StepPeriod), 2 * Mathf.PI);
                PlaceStep(.5f + .5f * Mathf.Cos(stepPhase));
            }
            if (tracking)
            {
                targetTime += dt * Rate;
                Marker.position = Targets.TargetPosition + new Vector3(.16f * Mathf.Sin(targetTime * 1.7f),
                    .18f * Mathf.Cos(targetTime * 2.1f), -.05f + .05f * Mathf.Cos(targetTime));
            }
            if (!StudioTargets.Apply(manager, Hero, Marker.position, look ? 1 : 0, reach ? 1 : 0, plant))
                panel.Message("Check the IK target and the right elbow pole on the hero.");
        }

        void LateUpdate()
        {
            if (panel == null || !panel.Measure(out var space) || !Ready || !world.IsCreated) return;
            if (panel.Resized && (Comparing || CpuFps > 0))
            {
                if (Comparing) StartComparison();
                else ClearComparison();
                Refresh();
            }
            if (dirty || panel.Resized || previousSpace != space)
            {
                dirty = false;
                frames = warming = 0;
                elapsed = 0;
                previousSpace = space;
                StageCamera.Frame(Camera, Settings, space, Page, View, Count, feet, side);
                if (Page == StagePage.Crowd)
                {
                    Crowd?.Layout(Count, PlaybackMode, Geometry, HighDetail);
                    panel.Statistics(Crowd);
                }
            }
            if (Page == StagePage.Crowd) Crowd?.Draw(Time.deltaTime, Rate);
            if (Page == StagePage.Targets && manager.HasBuffer<LegIKFoot>(Hero))
                panel.Feet(manager.GetBuffer<LegIKFoot>(Hero, true), plant);
            if (warming < 3)
            {
                warming++;
                return;
            }
            elapsed += Time.unscaledDeltaTime;
            frames++;
            if (elapsed < .75f) return;
            panel.Fps(frames / elapsed);
            if (Comparing && Crowd.Ready && Crowd.LivePoses > 0) SampleEngine();
            elapsed = 0;
            frames = 0;
        }

        void OnDisable() => guide?.Stop();

        void OnDestroy()
        {
            panel?.Dispose();
            Crowd?.Dispose();
            cast?.Dispose();
            if (world == null || !world.IsCreated) return;
            ReleaseBaked();
            heroes.Dispose();
            models.Dispose();
        }
    }
}
