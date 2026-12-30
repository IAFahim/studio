using System;
using System.Collections.Generic;
using SA.Reactions;
using Unity.Entities;
using UnityEngine;
using UnityEngine.UIElements;

namespace Studio.AnimationLab
{
    public sealed class StageControls : IDisposable
    {
        readonly AnimationStage stage;
        readonly VisualElement root;
        readonly VisualElement deck;
        readonly Label status;
        readonly Label fps;
        readonly Label support;
        readonly Label shapeNote;
        readonly Slider gait;
        readonly Slider step;
        readonly Label height;
        readonly string[] measurements = new string[101];
        readonly string[] differences = new string[201];
        int millimetres = -1;
        readonly Slider legs;
        readonly Slider leftLeg;
        readonly Slider arm;
        readonly Dictionary<string, Button> buttons = new Dictionary<string, Button>();
        readonly Dictionary<int, Button> sizes = new Dictionary<int, Button>();
        readonly List<(Button Button, Action Handler)> clicks = new List<(Button, Action)>();
        readonly string[] tabs = { "crowd", "motion", "targets", "shape" };
        readonly string[] gaits = { "idle", "walk", "run", "sprint" };
        readonly string[] names = { "Idle", "Walk", "Jog", "Sprint" };
        readonly PanelSettings panel;
        readonly float original;
        Vector2 display;
        Rect safe;
        float scale;
        int drag = -1;
        bool disposed;

        public bool Resized { get; private set; }

        public StageControls(AnimationStage stage)
        {
            var counts = stage.Settings.Sizes;
            if (counts == null)
                throw new ArgumentException("Assign stage crowd sizes.", nameof(stage));
            var uniqueSizes = new HashSet<int>();
            foreach (int count in counts)
                if (!uniqueSizes.Add(count))
                    throw new ArgumentException("Stage crowd sizes must be unique.", nameof(stage));
            this.stage = stage;
            panel = stage.Controls.panelSettings;
            original = panel.scale;
            root = stage.Controls.rootVisualElement.Q("stage");
            deck = root.Q("deck");
            status = root.Q<Label>("status");
            fps = root.Q<Label>("fps");
            support = root.Q<Label>("support");
            shapeNote = root.Q<Label>("shape-note");
            gait = root.Q<Slider>("gait");
            step = root.Q<Slider>("step");
            step.highValue = stage.Targets.StepHeight;
            height = root.Q<Label>("height");
            bool adjustable = step.highValue > step.lowValue;
            step.SetEnabled(adjustable);
            root.Q<Button>("move-step").SetEnabled(adjustable);
            legs = root.Q<Slider>("legs");
            leftLeg = root.Q<Slider>("left-leg");
            arm = root.Q<Slider>("arm");
            deck.SetEnabled(false);
            deck.Query<Button>().ForEach(button =>
            {
                buttons.Add(button.name, button);
                BindClick(button, () => stage.Choose(button.name));
            });
            var choices = deck.Q("sizes");
            foreach (int count in counts)
            {
                var button = new Button
                {
                    name = "size-" + count, text = count % 1000 == 0 ? $"{count / 1000}k" : $"{count}"
                };
                BindClick(button, () => stage.SetCount(count));
                choices.Add(button);
                sizes.Add(count, button);
            }
            step.RegisterValueChangedCallback(StepChanged);
            gait.RegisterValueChangedCallback(GaitChanged);
            legs.RegisterValueChangedCallback(LegsChanged);
            leftLeg.RegisterValueChangedCallback(LeftLegChanged);
            arm.RegisterValueChangedCallback(ArmChanged);
            root.RegisterCallback<PointerDownEvent>(InterruptGuide, TrickleDown.TrickleDown);
            root.RegisterCallback<PointerDownEvent>(StartDrag);
            root.RegisterCallback<PointerMoveEvent>(Drag);
            root.RegisterCallback<PointerUpEvent>(EndDrag);
            root.RegisterCallback<PointerCaptureOutEvent>(Release);
        }

        void BindClick(Button button, Action handler)
        {
            button.clicked += handler;
            clicks.Add((button, handler));
        }

        void StepChanged(ChangeEvent<float> change) => stage.SetStep(change.newValue);
        void GaitChanged(ChangeEvent<float> change) => stage.SetGait(change.newValue);
        void LegsChanged(ChangeEvent<float> change) => stage.SetProportions(change.newValue, arm.value, leftLeg.value);
        void LeftLegChanged(ChangeEvent<float> change) => stage.SetProportions(legs.value, arm.value, change.newValue);
        void ArmChanged(ChangeEvent<float> change) => stage.SetProportions(legs.value, change.newValue, leftLeg.value);

        public void Guide(bool active)
        {
            buttons["guide"].text = active ? "Stop" : "Tour";
            On("guide", active);
        }

        void InterruptGuide(PointerDownEvent e)
        {
            if (stage.Guiding && !buttons["guide"].worldBound.Contains(e.position)) stage.StopGuide();
        }

        void StartDrag(PointerDownEvent e)
        {
            if (stage.Page != StagePage.Targets || drag != -1 || deck.worldBound.Contains(e.position)) return;
            drag = e.pointerId;
            root.CapturePointer(drag);
            Aim(e.position);
        }

        void Drag(PointerMoveEvent e)
        {
            if (e.pointerId == drag) Aim(e.position);
        }

        void Aim(Vector3 position) => stage.Aim(new Vector2(position.x * scale, display.y - position.y * scale));

        void EndDrag(PointerUpEvent e)
        {
            if (e.pointerId == drag) root.ReleasePointer(drag);
        }

        void Release(PointerCaptureOutEvent e)
        {
            if (e.pointerId == drag) drag = -1;
        }

        public bool Measure(out Rect space)
        {
            space = default;
            var texture = panel.targetTexture;
            var size = texture ? new Vector2(texture.width, texture.height) : new Vector2(Screen.width, Screen.height);
            var safeArea = texture ? new Rect(Vector2.zero, size) : Screen.safeArea;
            if (size.x == 0 || size.y == 0) return false;
            Resized = display != size || safeArea != safe;
            if (Resized)
            {
                display = size;
                safe = safeArea;
                if (safe.width <= 0 || safe.height <= 0) safe = new Rect(Vector2.zero, display);
                bool portrait = size.x < size.y;
                root.EnableInClassList("portrait", portrait);
                scale = portrait ? Mathf.Min(safe.width / 760, safe.height / 1300) : Mathf.Min(safe.width / 1200, safe.height / 790);
                panel.scale = scale;
                root.style.paddingLeft = safe.xMin / scale;
                root.style.paddingRight = (display.x - safe.xMax) / scale;
                root.style.paddingTop = (display.y - safe.yMax) / scale;
                root.style.paddingBottom = safe.yMin / scale;
            }
            var rect = deck.worldBound;
            if (!(rect.width > 0) || !(rect.height > 0)) return false;
            space = StageCamera.Space(display, new Rect(rect.position * scale, rect.size * scale), safe);
            return space.width > 0 && space.height > 0;
        }

        public void Message(string message)
        {
            status.text = message;
            status.EnableInClassList("hidden", string.IsNullOrEmpty(message));
        }

        public void Fps(float value) => fps.text = $"{value:0} fps";
        public void On(string control, bool value) => buttons[control].EnableInClassList("on", value);

        public void Select(StagePage page, bool paused, bool slow)
        {
            deck.SetEnabled(true);
            for (int i = 0; i < tabs.Length; i++)
            {
                On(tabs[i], (int)page == i);
                deck.Q(tabs[i] + "-page").EnableInClassList("hidden", (int)page != i);
            }
            On("slow", slow);
            buttons["pause"].text = paused ? "Resume" : "Pause";
        }

        public void Ensemble(int count, StageView view, bool geometry, bool shadow, bool dancing)
        {
            bool independent = stage.Independent;
            bool cached = stage.Cached;
            foreach (var pair in sizes) pair.Value.EnableInClassList("on", pair.Key == count);
            On("overview", view == StageView.Overview);
            On("close", view == StageView.FrontRow);
            On("street", view == StageView.CloseUp);
            On("independent", stage.PlaybackMode == CrowdPlayback.Individual);
            On("burst", stage.PlaybackMode == CrowdPlayback.Burst);
            On("auto", stage.Comparing);
            buttons["auto"].SetEnabled(stage.CanCompare && !stage.Paused);
            buttons["burst"].SetEnabled(stage.CanCompare);
            buttons["independent"].SetEnabled(stage.CanCompare);
            On("shared", !independent && !cached);
            On("cached", cached);
            On("detail", stage.HighDetail);
            buttons["detail"].SetEnabled(stage.Crowd != null && stage.Crowd.HasHigherDetail(count));
            On("geometry", geometry || independent || stage.HighDetail);
            buttons["geometry"].SetEnabled(!independent && !stage.HighDetail);
            On("shadow", shadow);
            On("all-dance", dancing);
        }

        public void Statistics(CrowdView crowd)
        {
            var count = deck.Q<Label>("counts");
            var rendering = deck.Q<Label>("rendering");
            var note = deck.Q<Label>("crowd-note");
            if (crowd == null)
            {
                count.text = "GPU crowd unavailable";
                rendering.text = "Use a compute-capable graphics device.";
                note.text = "Try Motion, IK and Shape for the hero.";
                return;
            }
            count.text = $"{crowd.Visible:N0} of {stage.Count:N0} in view";
            deck.Q<Label>("vertices").text = $"{SystemInfo.graphicsDeviceType}   ·   {crowd.DrawVertices:N0} vertices";
            string animation = stage.Cached ? $"{crowd.CachedFrames:N0} frames" : $"{crowd.LivePoses:N0} poses";
            rendering.text = $"{animation}  ·  {crowd.Visible - crowd.Distant:N0} in 3D  ·  {crowd.Distant:N0} cards";
            note.text = stage.Comparing
                ? stage.PlaybackMode == CrowdPlayback.Individual ? "Testing GPU playback… CPU runs next." : "Testing CPU playback… Keeping the faster engine."
                : stage.CpuFps > 0 ? $"GPU {stage.GpuFps:0.0} fps   ·   CPU {stage.CpuFps:0.0} fps. Using {(stage.PlaybackMode == CrowdPlayback.Burst ? "CPU" : "GPU")}."
                : stage.Cached
                ? "Each actor runs a cached loop at its own speed. The GPU blends adjacent frames."
                : crowd.Distant > 0
                ? $"Below {stage.Settings.AtlasHeight} px, live cards replace meshes. Only 3D actors cast shadows."
                : stage.PlaybackMode == CrowdPlayback.Burst ? "Burst samples every visible skeleton on the CPU. The GPU skins the meshes."
                : stage.Independent ? "The GPU samples and skins each visible skeleton independently."
                : stage.CanCompare ? "Nearby actors share poses. Auto tests CPU and GPU with individual rigs."
                : $"Sharing live poses. Choose up to {crowd.IndependentLimit:N0} actors to compare CPU and GPU.";
            Debug.Log($"SA CROWD {stage.View} actors={stage.Count} visible={crowd.Visible} poses={crowd.LivePoses} cards={crowd.Distant} skinned={crowd.SkinnedVertices} vertices={crowd.DrawVertices} shadows={crowd.Shadows} cached={crowd.CachedFrames} engine={stage.PlaybackMode}");
        }

        public void Playback(HeroMotion motion)
        {
            gait.SetValueWithoutNotify(motion.Gait);
            int lower = Mathf.Min(2, (int)motion.Gait);
            int upper = Mathf.RoundToInt((motion.Gait - lower) * 100);
            deck.Q<Label>("motion-readout").text = motion.Dancing ? "Dance loop" : $"{names[lower]} {100 - upper}%   ·   {names[lower + 1]} {upper}%";
            for (int i = 0; i < gaits.Length; i++) On(gaits[i], !motion.Dancing && Mathf.Abs(motion.Gait - i) < .01f);
            On("dance", motion.Dancing);
            On("talk", motion.Talking);
            On("mirror", motion.Mirrored);
            On("inertia", motion.Smooth);
        }

        public void Step(float metres, bool moving)
        {
            step.SetValueWithoutNotify(metres);
            On("move-step", moving);
            int value = Mathf.Clamp(Mathf.RoundToInt(1000 * metres), 0, measurements.Length - 1);
            if (value == millimetres) return;
            millimetres = value;
            height.text = measurements[value] ??= $"STEP HEIGHT    {value * .1f:0.0} cm";
        }

        public void Aim(bool tracking, bool look, bool reach, bool plant, bool feet, bool moving)
        {
            On("track", tracking);
            On("look", look);
            On("reach", reach);
            On("plant", plant);
            On("move-step", moving);
            On("feet-view", feet);
        }

        public void Feet(DynamicBuffer<LegIKFoot> feet, bool plant)
        {
            if (feet.Length != 2) return;
            var left = feet[0].State;
            var right = feet[1].State;
            if (!plant) support.text = "Foot correction off. Compare the sole with the top of the step.";
            else if (right.Planted == 0) support.text = "Right foot free. Waiting for contact.";
            else if (left.Planted == 0) support.text = "Right foot planted. Left foot free.";
            else
            {
                int difference = Mathf.RoundToInt(1000 * (right.Anchor.Y - left.Anchor.Y));
                int slot = difference + 100;
                if ((uint)slot < differences.Length)
                    support.text = differences[slot] ??= Distance(difference);
                else support.text = Distance(difference);
            }

            static string Distance(int mm) => $"Right foot planted   ·   {mm * .1f:+0.0;-0.0;0} cm above left";
        }

        public void Proportions(float legLength, float rightArm, float leftAdjustment, bool hasLeftLeg)
        {
            legs.SetValueWithoutNotify(legLength);
            leftLeg.SetValueWithoutNotify(leftAdjustment);
            arm.SetValueWithoutNotify(rightArm);
            deck.Q("left-column").EnableInClassList("hidden", !hasLeftLeg);
            float ratio = Mathf.Pow(StudioShape.LegFactor, legLength);
            deck.Q<Label>("legs-name").text = $"BOTH LEGS  {ratio:P0}";
            deck.Q<Label>("left-name").text = $"LEFT LEG  {ratio * Mathf.Pow(StudioShape.LeftLegFactor, leftAdjustment):P0}";
            deck.Q<Label>("arm-name").text = $"RIGHT ARM  {Mathf.Pow(StudioShape.ArmFactor, rightArm):P0}";
        }

        public void Shape(int clip, bool side, bool baked, bool rejected)
        {
            On("shape-idle", !baked && clip == 0);
            On("shape-walk", !baked && clip == 1);
            On("shape-run", !baked && clip == 2);
            On("shape-file", baked);
            On("turn", side);
            buttons["shape-file"].SetEnabled(stage.Settings.BakedClip);
            shapeNote.text = !stage.Settings.BakedClip ? "Assign a .saclip to Baked Clip in Stage settings."
                : rejected ? "Clip rejected. Check the rig and the .saclip file."
                : baked ? "SA Inbetween · Baked motion on the live rig."
                : "Pause to adjust a limb or try the baked .saclip.";
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            int pointer = drag;
            drag = -1;
            if (pointer != -1) root.ReleasePointer(pointer);
            if (panel != null) panel.scale = original;
            foreach (var click in clicks) click.Button.clicked -= click.Handler;
            clicks.Clear();
            foreach (var pair in sizes) pair.Value.RemoveFromHierarchy();
            sizes.Clear();
            step.UnregisterValueChangedCallback(StepChanged);
            gait.UnregisterValueChangedCallback(GaitChanged);
            legs.UnregisterValueChangedCallback(LegsChanged);
            leftLeg.UnregisterValueChangedCallback(LeftLegChanged);
            arm.UnregisterValueChangedCallback(ArmChanged);
            root.UnregisterCallback<PointerDownEvent>(InterruptGuide, TrickleDown.TrickleDown);
            root.UnregisterCallback<PointerDownEvent>(StartDrag);
            root.UnregisterCallback<PointerMoveEvent>(Drag);
            root.UnregisterCallback<PointerUpEvent>(EndDrag);
            root.UnregisterCallback<PointerCaptureOutEvent>(Release);
        }
    }
}
