#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SA;
using SA.Inbetween.Clips;
using SA.IK;
using SA.Reactions;
using SA.Shape.Unity;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.TextCore;
using UnityEngine.UIElements;
using FontAsset = UnityEngine.TextCore.Text.FontAsset;
using TextSettings = UnityEngine.TextCore.Text.TextSettings;

namespace Studio.AnimationLab.Tests
{
    public sealed class AnimationStageTests
    {
        const string Scene = "Assets/Samples/Studio Animation/Showcase.unity";
        AnimationStage stage;
        EntityManager manager;

        [UnitySetUp]
        public IEnumerator Load()
        {
            if (!File.Exists(Scene)) Assert.Ignore("Run Studio > Build Animation Studio first.");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Scene, new LoadSceneParameters(LoadSceneMode.Single));
            stage = SceneManager.GetActiveScene().GetRootGameObjects()
                .Select(root => root.GetComponent<AnimationStage>()).Single(component => component != null);
            manager = World.DefaultGameObjectInjectionWorld.EntityManager;
            float deadline = Time.realtimeSinceStartup + 50;
            while (!stage.Ready && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(stage.Ready, "The two actors streamed in");
            yield return null;
        }

        [TearDown]
        public void RecordFont() => Record($"{TestContext.CurrentContext.Test.Name}: {FontState(ShapeTitle())}");

        [UnityTest]
        public IEnumerator LayersAndLiveProportionsRemainInteractiveWhenPaused()
        {
            stage.Choose("motion");
            stage.Choose("talk");
            stage.Choose("mirror");
            var root = stage.Controls.rootVisualElement;
            root.Q<Slider>("gait").value = 1.5f;
            yield return new WaitForSeconds(.6f);
            var layers = manager.GetBuffer<ClipState>(stage.Hero, true).AsNativeArray().ToArray();
            Assert.AreEqual(2, layers.Count(layer => layer.Layer == 0 && layer.Mirror && layer.Weight > .1f));
            Assert.IsTrue(layers.Any(layer => layer.Layer == 1 && layer.Mode == ClipMode.Additive && layer.Mask.Index != 0));
            stage.Choose("flinch");
            Assert.IsTrue(manager.GetComponentData<HitReactionState>(stage.Hero).Active);
            stage.Choose("punch");
            yield return null;
            yield return null;
            Assert.IsTrue(manager.GetBuffer<ClipState>(stage.Hero, true).AsNativeArray().ToArray()
                .Any(layer => layer.Layer == 1 && layer.Wrap == SA.Wrap.Clamp && layer.Mirror));
            stage.Choose("shape");
            stage.Choose("shape-run");
            stage.Choose("pause");
            yield return new WaitForSeconds(.4f);
            var sample = manager.GetBuffer<SharedContribution>(stage.Model, true)[2];
            Assert.Greater(sample.Weight, .9f);
            var before = Lengths();
            root.Q<Slider>("legs").value = 1;
            root.Q<Slider>("arm").value = -1;
            yield return new WaitForSeconds(1);
            var channels = manager.GetBuffer<ShapeChannelState>(stage.Model, true);
            Assert.That(channels[0].Value, Is.GreaterThan(.9f));
            Assert.That(channels[1].Value, Is.LessThan(-.9f));
            Assert.That(manager.GetBuffer<SharedContribution>(stage.Model, true)[2].Sample, Is.EqualTo(sample.Sample).Within(.001));
            var after = Lengths();
            Assert.That(after.Zip(before, (a, b) => a - b).Count(change => change > .03f), Is.GreaterThanOrEqualTo(4));
            Assert.That(after.Zip(before, (a, b) => b - a).Count(change => change > .02f), Is.GreaterThanOrEqualTo(2));
            stage.Choose("neutral");
            yield return new WaitForSeconds(1);
            Assert.That(Lengths().Zip(before, (a, b) => Mathf.Abs(a - b)).Max(), Is.LessThan(.005f));
        }

        float[] Lengths()
        {
            var bones = manager.GetBuffer<BoneEntity>(stage.Model, true);
            var lengths = new float[bones.Length];
            for (int i = 0; i < lengths.Length; i++)
                lengths[i] = math.length(manager.GetComponentData<LocalTransform>(bones[i].Value).Position);
            return lengths;
        }

        [UnityTest]
        public IEnumerator PhoneNavigationCancelsOwnedGuideAndRetiresOldTour()
        {
            var owner = new GameObject("Phone tour owner");
            owner.SetActive(false);
            var phone = owner.AddComponent<Phone.PhoneLauncher>();
            phone.Animation = 1;
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var type = typeof(Phone.PhoneLauncher);
            type.GetField("scene", flags).SetValue(phone, phone.Animation);
            var tour = type.GetMethod("Tour", flags);
            var navigate = type.GetMethod("Navigate", flags);
            IEnumerator StartTourAtLoadedStage()
            {
                var run = (IEnumerator)tour.Invoke(phone, new object[] { false });
                Assert.IsTrue(run.MoveNext());
                Assert.IsInstanceOf<IEnumerator>(run.Current);
                Assert.IsTrue(run.MoveNext());
                Assert.IsTrue(stage.Guiding);
                return run;
            }

            void SelectCurrentScene() => navigate.Invoke(phone, new object[] { phone.Animation });

            bool firstCancelled = false, oldRetired = false, newCancelled = false;
            bool replacementPreserved = false, replacedTourRetired = false, replacementStillGuiding = false;
            try
            {
                var old = StartTourAtLoadedStage();
                SelectCurrentScene();
                firstCancelled = !stage.Guiding;
                stage.StopGuide();

                var fresh = StartTourAtLoadedStage();
                oldRetired = !old.MoveNext() && stage.Guiding;
                SelectCurrentScene();
                newCancelled = !stage.Guiding;
                stage.StopGuide();
                Assert.IsFalse(fresh.MoveNext());

                var replaced = StartTourAtLoadedStage();
                stage.StopGuide();
                stage.PlayGuide(3.5f);
                SelectCurrentScene();
                replacementPreserved = stage.Guiding;
                stage.StopGuide();
                Assert.IsFalse(replaced.MoveNext());

                var observing = StartTourAtLoadedStage();
                stage.StopGuide();
                stage.PlayGuide(3.5f);
                replacedTourRetired = !observing.MoveNext() && stage.Guiding;
                SelectCurrentScene();
                replacementStillGuiding = stage.Guiding;
                stage.StopGuide();

                stage.PlayGuide(3.5f);
                SelectCurrentScene();
                Assert.IsTrue(stage.Guiding, "A local stage guide is not owned by the phone tour");
                stage.StopGuide();

                Assert.IsTrue(firstCancelled && oldRetired && newCancelled &&
                    replacementPreserved && replacedTourRetired && replacementStillGuiding,
                    $"First cancelled: {firstCancelled}; old retired: {oldRetired}; restarted cancelled: {newCancelled}; " +
                    $"replacement preserved: {replacementPreserved}; replaced tour retired: {replacedTourRetired}; " +
                    $"replacement still guiding: {replacementStillGuiding}.");
            }
            finally
            {
                stage.StopGuide();
                Object.DestroyImmediate(owner);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator BakedClipAnimatesTheShapeRigAndReleasesItsSlot()
        {
            stage.Choose("shape");
            var root = stage.Controls.rootVisualElement;
            var button = root.Q<Button>("shape-file");
            Assert.IsNotNull(button, "The Shape page must offer .saclip playback");
            Assert.IsTrue(button.enabledInHierarchy, "Rebuild Animation Studio to import the sample clip");
            int clips = manager.GetBuffer<SharedClipAsset>(stage.Model, true).Length;
            int layers = manager.GetBuffer<SharedContribution>(stage.Model, true).Length;
            stage.Choose("shape-file");
            stage.Choose("shape-file");
            Assert.IsTrue(button.ClassListContains("on"), root.Q<Label>("shape-note").text);
            Assert.AreEqual(clips + 1, manager.GetBuffer<SharedClipAsset>(stage.Model, true).Length);
            Assert.AreEqual(layers + 1, manager.GetBuffer<SharedContribution>(stage.Model, true).Length);
            yield return new WaitForSeconds(.15f);
            var first = Current();
            Assert.AreEqual(clips, first.Clip);
            Assert.AreEqual(1f, first.Weight);
            var bones = manager.GetBuffer<BoneEntity>(stage.Model, true).AsNativeArray().ToArray();
            var pose = bones.Select(b => manager.GetComponentData<LocalTransform>(b.Value).Rotation).ToArray();
            yield return new WaitForSeconds(.35f);
            Assert.AreNotEqual(first.Sample, Current().Sample);
            Assert.IsTrue(bones.Where((bone, i) => math.angle(pose[i],
                manager.GetComponentData<LocalTransform>(bone.Value).Rotation) > .05f).Any(), "The rig must move");
            stage.Choose("pause");
            yield return null;
            var held = Current();
            var before = Lengths();
            root.Q<Slider>("legs").value = 1;
            yield return new WaitForSeconds(.6f);
            Assert.That(Current().Sample, Is.EqualTo(held.Sample).Within(.001));
            Assert.That(Lengths().Zip(before, (a, b) => a - b).Max(), Is.GreaterThan(.03f));
            foreach (var exit in new[] { "shape-run", "reset", "motion" })
            {
                stage.Choose("shape-file");
                Assert.AreEqual(1f, Current().Weight);
                stage.Choose(exit);
                Assert.AreEqual(clips, manager.GetBuffer<SharedClipAsset>(stage.Model, true).Length, exit);
                Assert.AreEqual(layers, manager.GetBuffer<SharedContribution>(stage.Model, true).Length, exit);
                Assert.AreEqual(1f, manager.GetBuffer<SharedContribution>(stage.Model, true)[exit == "shape-run" ? 2 : 1].Weight, exit);
            }

            SharedContribution Current() => manager.GetBuffer<SharedContribution>(stage.Model, true)[layers];
        }

        [UnityTest]
        public IEnumerator LeftLegLengthFollowsTheShapeDefinition()
        {
            stage.Choose("shape");
            stage.Choose("pause");
            yield return new WaitForSeconds(.35f);
            var root = stage.Controls.rootVisualElement;
            var left = root.Q<Slider>("left-leg");
            Assert.IsNotNull(left, "The stock Shape rig needs a separate left leg control");
            var channels = manager.GetBuffer<ShapeChannelState>(stage.Model, true);
            if (ShapeControl.FindChannel(channels, StudioShape.LeftLegLengthChannel) < 0)
            {
                Assert.AreEqual(DisplayStyle.None, root.Q("left-column").resolvedStyle.display);
                Assert.IsFalse(StudioShape.SetSliders(manager, stage.Model, 1, 1, 1, out _));
                Assert.IsTrue(StudioShape.RestoreNeutral(manager, stage.Model));
                yield break;
            }
            Assert.Greater(left.worldBound.width, 90);
            var before = Lengths();
            left.value = 1;
            yield return new WaitForSeconds(1);
            var onlyLeft = Lengths();
            AssertLegLengths(before, onlyLeft, StudioShape.LeftLegFactor, 1);
            root.Q<Slider>("legs").value = 1;
            yield return new WaitForSeconds(1);
            AssertLegLengths(before, Lengths(), StudioShape.LegFactor * StudioShape.LeftLegFactor, StudioShape.LegFactor);
            Assert.AreEqual(1, left.value);
            stage.Choose("neutral");
            yield return new WaitForSeconds(1);
            Assert.AreEqual(0, left.value);
            Assert.That(Lengths().Zip(before, (a, b) => Mathf.Abs(a - b)).Max(), Is.LessThan(.005f));
        }

        [UnityTest]
        public IEnumerator MissingOrRejectedBakedClipKeepsTheSelectedMotion()
        {
            var settings = stage.Settings;
            var copy = Object.Instantiate(settings);
            var invalid = ScriptableObject.CreateInstance<SaClipAsset>();
            invalid.Bytes = new byte[] { 1, 2, 3 };
            try
            {
                stage.Settings = copy;
                copy.BakedClip = null;
                stage.Choose("shape");
                var root = stage.Controls.rootVisualElement;
                var button = root.Q<Button>("shape-file");
                Assert.IsFalse(button.enabledSelf);
                stage.Choose("shape-run");
                stage.Choose("shape-file");
                Assert.IsTrue(root.Q<Button>("shape-run").ClassListContains("on"));
                copy.BakedClip = invalid;
                stage.Choose("shape-file");
                Assert.IsTrue(button.enabledSelf);
                Assert.IsFalse(button.ClassListContains("on"));
                StringAssert.Contains("rejected", root.Q<Label>("shape-note").text);
                yield return null;
                Assert.AreEqual(3, manager.GetBuffer<SharedClipAsset>(stage.Model, true).Length);
                Assert.AreEqual(1f, manager.GetBuffer<SharedContribution>(stage.Model, true)[2].Weight);
                stage.Choose("shape-walk");
                StringAssert.DoesNotContain("rejected", root.Q<Label>("shape-note").text);
            }
            finally
            {
                stage.Settings = settings;
                Object.Destroy(copy);
                Object.Destroy(invalid);
            }
        }

        void AssertLegLengths(float[] before, float[] current, float left, float right)
        {
            var rig = manager.GetComponentData<Rig>(stage.Model).Value;
            int Index(string name)
            {
                int index = Names.Bone(ref rig.Value, new FixedString64Bytes(name));
                Assert.GreaterOrEqual(index, 0, name);
                return index;
            }
            int hips = Index("pelvis");
            int leftCalf = Index("calf_l"), leftFoot = Index("foot_l");
            int rightCalf = Index("calf_r"), rightFoot = Index("foot_r");
            Assert.Greater(current[hips], before[hips], "KeepBase lifts the hips to compensate for longer legs");
            for (int i = 0; i < current.Length; i++)
            {
                if (i == hips) continue;
                float scale = i == leftCalf || i == leftFoot ? left : i == rightCalf || i == rightFoot ? right : 1;
                Assert.That(current[i], Is.EqualTo(before[i] * scale).Within(.005f), $"Bone {i}");
            }
        }

        [UnityTest]
        public IEnumerator ShapeTextAndControlsFitBothOrientations()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("Reading the rendered UI needs a graphics device.");
            stage.Choose("shape");
            stage.Choose("shape-file");
            var root = stage.Controls.rootVisualElement;
            var panel = stage.Controls.panelSettings;
            var previous = panel.targetTexture;
            var color = panel.colorClearValue;
            var clear = panel.clearColor;
            var scale = panel.scale;
            try
            {
                panel.clearColor = true;
                panel.colorClearValue = Color.clear;
                int pass = 0;
                foreach (int width in new[] { 720, 1570, 720 })
                {
                    pass++;
                    int height = width == 720 ? 1570 : 720;
                    var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
                    try
                    {
                        var prior = RenderTexture.active;
                        try
                        {
                            RenderTexture.active = target;
                            GL.Clear(true, true, Color.clear);
                        }
                        finally
                        {
                            RenderTexture.active = prior;
                        }
                        panel.targetTexture = target;
                        root.MarkDirtyRepaint();
                        var title = root.Q("shape-page").Q<Label>(className: "headline");
                        float started = Time.realtimeSinceStartup;
                        float deadline = started + 3;
                        int lit = 0;
                        int peakLit = 0;
                        int polls = 0;
                        int readbacks = 0;
                        float firstReadback = -1f;
                        float lastScale = panel.scale;
                        Vector2 lastArea = root.Q("stage").worldBound.size * lastScale;
                        Rect lastBounds = title.worldBound;
                        float readbackScale = 0f;
                        Vector2 readbackArea = Vector2.zero;
                        Rect readbackBounds = Rect.zero;
                        do
                        {
                            yield return new WaitForSecondsRealtime(.05f);
                            polls++;
                            lastScale = panel.scale;
                            lastArea = root.Q("stage").worldBound.size * lastScale;
                            lastBounds = title.worldBound;
                            if (Mathf.Abs(lastArea.x - width) <= 2 && Mathf.Abs(lastArea.y - height) <= 2)
                            {
                                readbacks++;
                                if (firstReadback < 0f) firstReadback = Time.realtimeSinceStartup - started;
                                readbackScale = lastScale;
                                readbackArea = lastArea;
                                readbackBounds = lastBounds;
                                lit = TitlePixels(target, lastBounds, lastScale);
                                if (lit > peakLit) peakLit = lit;
                            }
                        }
                        while (lit <= 150 && Time.realtimeSinceStartup < deadline);
                        float elapsed = Time.realtimeSinceStartup - started;
                        string context = $"pass {pass}/3 ({width}x{height}), elapsed={elapsed:F3}s, polls={polls}, readbacks={readbacks}, " +
                            $"peakLit={peakLit}, lastLit={lit}, lastStage={lastArea.x:F3}x{lastArea.y:F3}px, lastPanelScale={lastScale:F5}, lastTitle={Describe(lastBounds)}";
                        context += readbacks == 0
                            ? "; no readback: stage bounds did not match within 2px"
                            : $"; firstReadback={firstReadback:F3}s, readbackStage={readbackArea.x:F3}x{readbackArea.y:F3}px, readbackPanelScale={readbackScale:F5}, readbackTitle={Describe(readbackBounds)}";
                        if (lit <= 150)
                        {
                            context += Drawn(target, lastBounds, lastScale, $"Logs/shape-title-pass-{pass}.png");
                            var heading = root.Q<Label>(className: "title");
                            context += $"; heading \"{heading.text}\": {BrightPixels(target, heading.worldBound, lastScale)} bright pixels";
                            title.MarkDirtyRepaint();
                            yield return new WaitForSecondsRealtime(.1f);
                            context += $"; title after its own repaint: {BrightPixels(target, title.worldBound, panel.scale)} bright pixels";
                            var found = new List<string>();
                            yield return BringTextBack(title, target, panel, found);
                            context += "; " + string.Join("; ", found);
                        }
                        Assert.Greater(lit, 150, $"Shape title missing at {width} × {height}. {context}");
                        yield return null;
                        float nextScale = panel.scale;
                        Vector2 nextArea = root.Q("stage").worldBound.size * nextScale;
                        Rect nextBounds = title.worldBound;
                        int nextLit = TitlePixels(target, nextBounds, nextScale);
                        string nextFrame = $"nextFrame stage={nextArea.x:F3}x{nextArea.y:F3}px, panelScale={nextScale:F5}, title={Describe(nextBounds)}, lit={nextLit}, totalReadbacks={readbacks + 1}";
                        Assert.Greater(nextLit, 150, $"Shape title disappeared at {width} × {height}. {context}; {nextFrame}");
                        var deck = root.Q("deck").worldBound;
                        var display = root.Q("stage").worldBound;
                        Assert.That(display.width * panel.scale, Is.EqualTo(width).Within(2));
                        Assert.That(display.height * panel.scale, Is.EqualTo(height).Within(2));
                        Assert.That(deck.xMin, Is.AtLeast(0));
                        Assert.That(deck.yMin, Is.AtLeast(0));
                        Assert.LessOrEqual(deck.xMax, display.xMax);
                        Assert.LessOrEqual(deck.yMax, display.yMax);
                        var file = root.Q<Button>("shape-file").worldBound;
                        Assert.Greater(file.width, 60);
                        Assert.LessOrEqual(file.xMax, deck.xMax);
                        Assert.LessOrEqual(root.Q("reset").worldBound.yMax, deck.yMax);
                        TestContext.WriteLine($"{context}; {nextFrame}");
                    }
                    finally
                    {
                        panel.targetTexture = previous;
                        RenderTexture.ReleaseTemporary(target);
                    }
                }
            }
            finally
            {
                panel.colorClearValue = color;
                panel.clearColor = clear;
                panel.scale = scale;
            }
        }

        [UnityTest, Explicit("Reloads the stage many times to find when its text stops being drawn."), Timeout(3600000)]
        public IEnumerator StageKeepsItsTextAcrossReloads()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("Reading the rendered UI needs a graphics device.");
            for (int round = 1; round <= Rounds(150); round++)
            {
                yield return Load();
                stage.Choose("shape");
                var root = stage.Controls.rootVisualElement;
                var panel = stage.Controls.panelSettings;
                var previous = panel.targetTexture;
                var target = RenderTexture.GetTemporary(720, 1570, 24, RenderTextureFormat.ARGB32);
                try
                {
                    panel.targetTexture = target;
                    root.MarkDirtyRepaint();
                    var title = ShapeTitle();
                    float deadline = Time.realtimeSinceStartup + 3;
                    int lit;
                    do
                    {
                        yield return new WaitForSecondsRealtime(.05f);
                        lit = BrightPixels(target, title.worldBound, panel.scale);
                    }
                    while (lit <= 150 && Time.realtimeSinceStartup < deadline);
                    string state = $"reload {round}: title {lit} bright pixels; {FontState(title)}";
                    Record(state);
                    if (lit > 150) continue;
                    state += Drawn(target, title.worldBound, panel.scale, $"Logs/stage-reload-{round}.png");
                    var found = new List<string>();
                    yield return BringTextBack(title, target, panel, found);
                    Assert.Fail($"{state}; {string.Join("; ", found)}");
                }
                finally
                {
                    panel.targetTexture = previous;
                    RenderTexture.ReleaseTemporary(target);
                }
            }
        }

        [UnityTest, Explicit("Unloads unused assets many times to find whether the stage loses its font."), Timeout(3600000)]
        public IEnumerator StageFontOutlivesUnusedAssetSweeps()
        {
            for (int round = 1; round <= Rounds(60); round++)
            {
                System.GC.Collect();
                System.GC.WaitForPendingFinalizers();
                System.GC.Collect();
                yield return Resources.UnloadUnusedAssets();
                yield return null;
                var title = ShapeTitle();
                string state = $"sweep {round}: {FontState(title)}";
                Record(state);
                Assert.IsTrue(LabelFont(title) != null, state);
            }
        }

        static int Rounds(int usual) =>
            int.TryParse(System.Environment.GetEnvironmentVariable("STUDIO_TEXT_ROUNDS"), out int asked) && asked > 0 ? asked : usual;

        Label ShapeTitle()
        {
            if (stage == null || stage.Controls == null) return null;
            return stage.Controls.rootVisualElement?.Q("shape-page")?.Q<Label>(className: "headline");
        }

        IEnumerator BringTextBack(Label title, RenderTexture target, PanelSettings panel, List<string> found)
        {
            void Note(string line)
            {
                Record($"bringing text back: {line}");
                found.Add(line);
            }

            Note(FontState(title));
            var font = LabelFont(title);
            var labels = stage.Controls.rootVisualElement.Query<TextElement>().ToList();

            foreach (var label in labels) label.style.unityTextGenerator = TextGeneratorType.Standard;
            yield return new WaitForSecondsRealtime(.3f);
            Note($"with the standard text generator: {BrightPixels(target, title.worldBound, panel.scale)} bright pixels");
            Record(Drawn(target, title.worldBound, panel.scale, "Logs/stage-standard.png"));

            foreach (var label in labels) label.style.unityTextGenerator = TextGeneratorType.Advanced;
            yield return new WaitForSecondsRealtime(.3f);
            Note($"back on the advanced text generator: {BrightPixels(target, title.worldBound, panel.scale)} bright pixels");

            if (font == null) yield break;
            typeof(FontAsset).GetMethod("DestroyNativeFontAsset", Hidden, null, System.Type.EmptyTypes, null)?.Invoke(font, null);
            var settings = Member(typeof(PanelTextSettings), null, "s_DefaultPanelTextSettings") as PanelTextSettings;
            if (settings != null) typeof(TextSettings).GetMethod("SetNativeTextSettingsDirty", Hidden)?.Invoke(settings, null);
            foreach (var label in labels) label.MarkDirtyText();
            yield return new WaitForSecondsRealtime(.3f);
            Note($"after reading the font file again: {BrightPixels(target, title.worldBound, panel.scale)} bright pixels, {FontState(title)}");
        }

        const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        static void Record(string line)
        {
            Directory.CreateDirectory("Logs");
            File.AppendAllText("Logs/stage-font.log", $"{System.DateTime.UtcNow:HH:mm:ss.fff} {line}\n");
        }

        static object Member(System.Type type, object owner, string name)
        {
            for (; type != null; type = type.BaseType)
            {
                var field = type.GetField(name, Hidden | BindingFlags.DeclaredOnly);
                if (field != null) return field.GetValue(owner);
                var property = type.GetProperty(name, Hidden | BindingFlags.DeclaredOnly);
                if (property != null) return property.GetValue(owner);
            }
            return null;
        }

        static object Member(object owner, string name) => owner == null ? null : Member(owner.GetType(), owner, name);

        static FontAsset LabelFont(Label label) => Member(label, "cachedFontAsset") as FontAsset ?? Member(typeof(TextSettings), null, "s_RuntimeDefault") as FontAsset;

        static string Known(Object value) => value is null ? "none" : value == null ? "destroyed" : $"\"{value.name}\" {value.GetEntityId()}";

        static string FontState(Label label)
        {
            if (label == null) return "no label";
            var settings = Member(typeof(PanelTextSettings), null, "s_DefaultPanelTextSettings") as PanelTextSettings;
            var kept = Member(settings, "m_FontLookup") as Dictionary<int, FontAsset>;
            var vertices = Member(Member(Member(Member(label, "renderData"), "headMesh"), "allocVerts"), "size");
            var font = LabelFont(label);
            string state = $"label {Describe(label.worldBound)} with {vertices ?? "no"} vertices, text settings {Known(settings)}, " +
                $"{kept?.Count ?? 0} fonts kept and {kept?.Values.Count(value => value == null) ?? 0} of them destroyed, label font {Known(font)}";
            if (font == null) return state;
            state += $", {(Member(font, "m_GlyphTable") as ICollection)?.Count ?? -1} glyphs, native {Member(font, "m_NativeFontAsset")}, file {Member(font, "m_SourceFontFilePath")}, {Letters(font)}";
            foreach (var atlas in font.atlasTextures) state += $", picture {Known(atlas)}{(atlas == null ? "" : Filled(atlas))}";
            return state;
        }

        static string Letters(FontAsset font)
        {
            if (Member(font, "m_NativeFontAsset") is not System.IntPtr native || native == System.IntPtr.Zero) return "font file not read yet";
            var drawn = (Member(font, "m_GlyphTable") as List<Glyph>)?.ToDictionary(glyph => glyph.index, glyph => glyph.metrics);
            int found = 0, compared = 0, same = 0;
            string differing = "";
            foreach (char letter in "Live proportionsMJFE")
            {
                if (letter == ' ' || !font.TryGetGlyphIndex(letter, out uint index)) continue;
                found++;
                bool read = font.TryGetGlyphMetrics(index, out var metrics);
                if (drawn == null || !drawn.TryGetValue(index, out var expected)) continue;
                compared++;
                if (read && Mathf.Abs(metrics.width - expected.width) <= 2 && Mathf.Abs(metrics.height - expected.height) <= 2 &&
                    Mathf.Abs(metrics.horizontalBearingX - expected.horizontalBearingX) <= 2 && Mathf.Abs(metrics.horizontalBearingY - expected.horizontalBearingY) <= 2) same++;
                else differing += $" {letter}#{index} {Box(metrics)} for {Box(expected)}";
            }
            return $"letters in the file: {found} found, {same} of {compared} with the size that was drawn{differing}";
        }

        static string Box(GlyphMetrics metrics) =>
            $"({metrics.horizontalBearingX:F1},{metrics.horizontalBearingY:F1} {metrics.width:F1}x{metrics.height:F1} +{metrics.horizontalAdvance:F1})";

        static string Filled(Texture2D atlas)
        {
            int kept = 0;
            if (atlas.isReadable)
            {
                var raw = atlas.GetRawTextureData<byte>();
                for (int i = 0; i < raw.Length; i++)
                    if (raw[i] != 0) kept++;
            }
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                return $" {atlas.width}x{atlas.height} {atlas.format}, {kept} bytes filled in memory";
            var active = RenderTexture.active;
            var copy = RenderTexture.GetTemporary(atlas.width, atlas.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var image = new Texture2D(atlas.width, atlas.height, TextureFormat.RGBA32, false, true);
            try
            {
                Graphics.Blit(atlas, copy);
                RenderTexture.active = copy;
                image.ReadPixels(new Rect(0, 0, atlas.width, atlas.height), 0, 0);
                var pixels = image.GetPixels32();
                return $" {atlas.width}x{atlas.height} {atlas.format}, {kept} bytes filled in memory, " +
                    $"{pixels.Count(pixel => pixel.a > 0)} by alpha and {pixels.Count(pixel => pixel.r > 0)} by red on the GPU";
            }
            finally
            {
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(copy);
                Object.Destroy(image);
            }
        }

        static string Describe(Rect rect) => $"({rect.x:F1},{rect.y:F1} {rect.width:F1}x{rect.height:F1})";

        static string Drawn(RenderTexture target, Rect title, float scale, string path)
        {
            var active = RenderTexture.active;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            try
            {
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                Directory.CreateDirectory("Logs");
                File.WriteAllBytes(path, image.EncodeToPNG());
                var pixels = image.GetPixels32();
                int left = Mathf.Clamp(Mathf.RoundToInt(title.xMin * scale), 0, target.width);
                int right = Mathf.Clamp(Mathf.RoundToInt(title.xMax * scale), left, target.width);
                int bottom = Mathf.Clamp(target.height - Mathf.RoundToInt(title.yMax * scale), 0, target.height);
                int top = Mathf.Clamp(target.height - Mathf.RoundToInt(title.yMin * scale), bottom, target.height);
                int behind = 0;
                for (int y = bottom; y < top; y++)
                    for (int x = left; x < right; x++)
                        if (pixels[y * target.width + x].a > 200) behind++;
                int covered = pixels.Count(pixel => pixel.a > 200);
                int bright = pixels.Count(pixel => pixel.r > 180 && pixel.g > 180 && pixel.b > 180);
                return $"; whole target: {covered} of {pixels.Length} pixels drawn, {bright} bright; deck behind the title: {behind} of {(right - left) * (top - bottom)} pixels; picture: {path}";
            }
            finally
            {
                RenderTexture.active = active;
                Object.Destroy(image);
            }
        }

        static int TitlePixels(RenderTexture target, Rect title, float scale)
        {
            int width = Mathf.FloorToInt(title.width * scale);
            int height = Mathf.FloorToInt(title.height * scale);
            Assert.Greater(width, 50);
            Assert.Greater(height, 15);
            return BrightPixels(target, title, scale);
        }

        static int BrightPixels(RenderTexture target, Rect area, float scale)
        {
            int width = Mathf.FloorToInt(area.width * scale);
            int height = Mathf.FloorToInt(area.height * scale);
            if (width <= 0 || height <= 0) return 0;
            var active = RenderTexture.active;
            var image = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                RenderTexture.active = target;
                var origin = new Vector2(Mathf.Round(area.xMin * scale), target.height - Mathf.Round(area.yMax * scale));
                image.ReadPixels(new Rect(origin, new Vector2(width, height)), 0, 0);
                return image.GetPixels32().Count(pixel => pixel.r > 180 && pixel.g > 180 && pixel.b > 180);
            }
            finally
            {
                RenderTexture.active = active;
                Object.Destroy(image);
            }
        }

        [UnityTest]
        public IEnumerator DisposingStageControlsLeavesOnlyTheLivePanelsOwnCallbacks()
        {
            var field = typeof(AnimationStage).GetField("panel",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var original = (StageControls)field.GetValue(stage);
            var root = stage.Controls.rootVisualElement;
            var gait = root.Q<Slider>("gait");
            var pause = root.Q<Button>("pause");
            var sizes = root.Q("sizes");
            var generated = sizes.Q<Button>("size-" + stage.Settings.Sizes[0]);
            int outsideClicks = 0, outsideChanges = 0;
            System.Action clickObserver = () => outsideClicks++;
            EventCallback<ChangeEvent<float>> valueObserver = _ => outsideChanges++;
            pause.clicked += clickObserver;
            gait.RegisterValueChangedCallback(valueObserver);
            try
            {
                stage.Choose("motion");
                Assert.AreEqual(stage.Settings.Sizes.Length, sizes.childCount);
                Assert.IsNotNull(generated);
                bool paused = stage.Paused;
                Submit(pause);
                Assert.AreEqual(!paused, stage.Paused);
                float activeGait = gait.value < 1f ? 2f : .25f;
                gait.value = activeGait;
                Assert.AreEqual(activeGait, stage.Motion.Gait);

                int clicks = outsideClicks, changes = outsideChanges;
                original.Dispose();
                paused = stage.Paused;
                Submit(pause);
                gait.value = 1.5f;
                Assert.AreEqual(paused, stage.Paused, "Disposed button still controls the stage");
                Assert.AreEqual(activeGait, stage.Motion.Gait, "Disposed slider still controls the stage");
                Assert.AreEqual(clicks + 1, outsideClicks);
                Assert.AreEqual(changes + 1, outsideChanges);
                Assert.AreEqual(0, sizes.childCount);
                Assert.IsNull(generated.parent);

                var replacement = new StageControls(stage);
                field.SetValue(stage, replacement);
                stage.Choose("motion");
                Assert.AreEqual(stage.Settings.Sizes.Length, sizes.childCount);
                Assert.AreNotSame(generated, sizes.Q<Button>("size-" + stage.Settings.Sizes[0]));
                replacement.Measure(out _);
                float inheritedScale = stage.Controls.panelSettings.scale;
                original.Dispose();
                Assert.AreEqual(inheritedScale, stage.Controls.panelSettings.scale);
                clicks = outsideClicks;
                changes = outsideChanges;
                paused = stage.Paused;
                Submit(pause);
                gait.value = .75f;
                Assert.AreEqual(!paused, stage.Paused, "Replacement must own exactly one button callback");
                Assert.AreEqual(.75f, stage.Motion.Gait);
                Assert.AreEqual(clicks + 1, outsideClicks);
                Assert.AreEqual(changes + 1, outsideChanges);
                Assert.AreEqual(stage.Settings.Sizes.Length, sizes.childCount);
            }
            finally
            {
                pause.clicked -= clickObserver;
                gait.UnregisterValueChangedCallback(valueObserver);
            }
            yield return null;

            static void Submit(Button button)
            {
                using var submit = NavigationSubmitEvent.GetPooled();
                submit.target = button;
                button.SendEvent(submit);
            }
        }

        [UnityTest]
        public IEnumerator RejectingDuplicateStageSizesLeavesLiveDocumentUnmodified()
        {
            yield return RejectInvalidStageSizes(new[] { 100, 100 });
        }

        [UnityTest]
        public IEnumerator RejectingNullStageSizesLeavesLiveDocumentUnmodified()
        {
            yield return RejectInvalidStageSizes(null);
        }

        IEnumerator RejectInvalidStageSizes(int[] invalid)
        {
            var field = typeof(AnimationStage).GetField("panel",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var original = (StageControls)field.GetValue(stage);
            var root = stage.Controls.rootVisualElement;
            var deck = root.Q("deck");
            var sizes = root.Q("sizes");
            var pause = root.Q<Button>("pause");
            var configured = stage.Settings.Sizes;
            int outside = 0;
            System.Action observer = () => outside++;
            stage.Choose("motion");
            original.Dispose();
            pause.clicked += observer;
            bool wasEnabled = deck.enabledSelf;
            try
            {
                stage.Settings.Sizes = invalid;
                var error = Assert.Catch(() => new StageControls(stage));
                int leaked = sizes.childCount;
                bool preservedEnabled = deck.enabledSelf == wasEnabled;
                deck.SetEnabled(true);
                bool paused = stage.Paused;
                Submit(pause);
                bool untouched = paused == stage.Paused;
                var actual = new[]
                {
                    error.GetType().Name,
                    leaked.ToString(),
                    preservedEnabled.ToString(),
                    untouched.ToString(),
                    outside.ToString()
                };
                CollectionAssert.AreEqual(new[] { "ArgumentException", "0", "True", "True", "1" },
                    actual, "Exception type, leaked size buttons, enabled state, unchanged pause state, unrelated observer");

                stage.Settings.Sizes = configured;
                var live = new StageControls(stage);
                field.SetValue(stage, live);
                stage.Choose("motion");
                deck.SetEnabled(true);
                Assert.AreEqual(configured.Length, sizes.childCount);
                paused = stage.Paused;
                Submit(pause);
                Assert.AreEqual(!paused, stage.Paused);
                Assert.AreEqual(2, outside);
                live.Dispose();
                Assert.AreEqual(0, sizes.childCount);
                original.Dispose();
            }
            finally
            {
                stage.Settings.Sizes = configured;
                pause.clicked -= observer;
            }
            yield return null;

            static void Submit(Button button)
            {
                using var submit = NavigationSubmitEvent.GetPooled();
                submit.target = button;
                button.SendEvent(submit);
            }
        }

        [UnityTest]
        public IEnumerator DisposingStageControlsReleasesOnlyItsActivePointerCapture()
        {
            stage.Choose("targets");
            yield return null;
            var field = typeof(AnimationStage).GetField("panel",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var original = (StageControls)field.GetValue(stage);
            var root = stage.Controls.rootVisualElement.Q("stage");
            var deck = root.Q("deck");
            var bounds = root.worldBound;
            Assert.Greater(bounds.width, 1);
            Assert.Greater(bounds.height, 1);
            var points = new[]
            {
                new Vector2(bounds.xMin + 1, bounds.yMin + 1),
                new Vector2(bounds.xMax - 1, bounds.yMin + 1),
                new Vector2(bounds.xMin + 1, bounds.yMax - 1),
                new Vector2(bounds.xMax - 1, bounds.yMax - 1)
            };
            Assert.IsTrue(points.Any(point => !deck.worldBound.Contains(point)));
            var position = points.First(point => !deck.worldBound.Contains(point));
            int mouse = PointerId.mousePointerId, other = PointerId.touchPointerIdBase;
            var neighbor = new VisualElement();
            root.parent.Add(neighbor);
            var pointerPanel = root.panel;
            int moves = 0;
            neighbor.RegisterCallback<PointerMoveEvent>(e => { if (e.pointerId == mouse) moves++; });
            try
            {
                Assert.IsNull(pointerPanel.GetCapturingElement(mouse));
                Assert.IsNull(pointerPanel.GetCapturingElement(other));
                SendDown();
                Assert.IsTrue(root.HasPointerCapture(mouse), "Target drag must establish live capture");
                neighbor.CapturePointer(other);
                Assert.IsTrue(neighbor.HasPointerCapture(other));
                original.Dispose();
                Assert.IsNull(pointerPanel.GetCapturingElement(mouse), "Disposed target drag retains capture");
                Assert.IsTrue(neighbor.HasPointerCapture(other), "Another pointer's owner must survive");
                neighbor.CapturePointer(mouse);
                using (var move = PointerMoveEvent.GetPooled(new Event
                {
                    type = EventType.MouseMove, mousePosition = position
                }))
                {
                    neighbor.SendEvent(move);
                }
                Assert.AreEqual(1, moves, "The live capture routes subsequent motion to its owner");
                Assert.IsTrue(neighbor.HasPointerCapture(mouse));
                original.Dispose();
                Assert.IsTrue(neighbor.HasPointerCapture(mouse), "Repeated disposal must leave live capture alone");
                neighbor.ReleasePointer(mouse);
                SendUp();

                var replacement = new StageControls(stage);
                field.SetValue(stage, replacement);
                stage.Choose("targets");
                replacement.Measure(out _);
                SendDown();
                Assert.IsTrue(root.HasPointerCapture(mouse), "Replacement can start another target drag");
                original.Dispose();
                Assert.IsTrue(root.HasPointerCapture(mouse), "Old disposal must never release replacement capture");
                SendUp();
                Assert.IsFalse(root.HasPointerCapture(mouse), "Live drag still releases on pointer-up");

                SendDown();
                Assert.IsTrue(root.HasPointerCapture(mouse));
                neighbor.CapturePointer(mouse);
                replacement.Dispose();
                Assert.IsTrue(neighbor.HasPointerCapture(mouse), "Transferred capture must not be released by disposal");
                Assert.IsTrue(neighbor.HasPointerCapture(other));
                neighbor.ReleasePointer(mouse);
                SendUp();
                var live = new StageControls(stage);
                field.SetValue(stage, live);
                stage.Choose("targets");
            }
            finally
            {
                root.ReleasePointer(mouse);
                neighbor.ReleasePointer(mouse);
                neighbor.ReleasePointer(other);
                SendUp();
                neighbor.RemoveFromHierarchy();
            }
            yield return null;

            void SendDown()
            {
                using var e = PointerDownEvent.GetPooled(new Event
                {
                    type = EventType.MouseDown, button = 0, mousePosition = position
                });
                e.target = root;
                root.SendEvent(e);
            }

            void SendUp()
            {
                using var e = PointerUpEvent.GetPooled(new Event
                {
                    type = EventType.MouseUp, button = 0, mousePosition = position
                });
                e.target = root;
                root.SendEvent(e);
            }
        }

        [UnityTest]
        public IEnumerator TourVisitsAllPagesAndYieldsToManualControls()
        {
            var root = stage.Controls.rootVisualElement;
            stage.PlayGuide(3.5f);
            Assert.That(root.Q<Button>("guide").text, Is.EqualTo("Stop"));
            int visited = 0;
            bool playedFile = false;
            float deadline = Time.realtimeSinceStartup + 12;
            while (stage.Guiding && Time.realtimeSinceStartup < deadline)
            {
                visited |= 1 << (int)stage.Page;
                if (stage.Page == StagePage.Shape && root.Q<Button>("shape-file").ClassListContains("on"))
                {
                    playedFile = true;
                    if (stage.HasLeftLegAdjustment) Assert.AreEqual(1f, root.Q<Slider>("left-leg").value);
                }
                yield return null;
            }
            Assert.AreEqual(15, visited);
            Assert.IsTrue(playedFile, "The tour should play the assigned .saclip");
            Assert.AreEqual(3, manager.GetBuffer<SharedClipAsset>(stage.Model, true).Length);
            Assert.AreEqual(StagePage.Crowd, stage.Page);
            Assert.IsFalse(stage.Guiding);
            stage.Choose("guide");
            yield return null;
            stage.Choose("targets");
            Assert.IsFalse(stage.Guiding);
            Assert.AreEqual(StagePage.Targets, stage.Page);
            Assert.AreEqual("Tour", root.Q<Button>("guide").text);
        }

        [UnityTest]
        public IEnumerator DisablingStageGameObjectStopsGuideAndAllowsRestart() => DisableGuideOwner(true);

        [UnityTest]
        public IEnumerator DisablingStageComponentStopsGuideAndAllowsRestart() => DisableGuideOwner(false);

        IEnumerator DisableGuideOwner(bool wholeObject)
        {
            var root = stage.Controls.rootVisualElement;
            var button = root.Q<Button>("guide");
            Assert.IsNotNull(button);
            var hero = stage.Hero;
            var model = stage.Model;
            bool guidingWhileDisabled = false;
            string captionWhileDisabled = null;
            bool restarted = false;
            string captionAfterRestart = null;
            bool deactivated = false;
            try
            {
                stage.PlayGuide(30);
                Assert.IsTrue(stage.Guiding);
                Assert.AreEqual("Stop", button.text);
                if (wholeObject)
                {
                    stage.gameObject.SetActive(false);
                    deactivated = true;
                }
                else stage.enabled = false;
                guidingWhileDisabled = stage.Guiding;
                captionWhileDisabled = button.text;
                if (wholeObject) stage.gameObject.SetActive(true);
                else stage.enabled = true;
                if (!guidingWhileDisabled)
                {
                    stage.Choose("guide");
                    restarted = stage.Guiding;
                    captionAfterRestart = button.text;
                }
            }
            finally
            {
                if (stage)
                {
                    if (!stage.gameObject.activeSelf) stage.gameObject.SetActive(true);
                    stage.enabled = true;
                    if (!deactivated || !guidingWhileDisabled) stage.StopGuide();
                }
            }
            Assert.IsFalse(guidingWhileDisabled);
            Assert.AreEqual("Tour", captionWhileDisabled);
            Assert.IsTrue(restarted);
            Assert.AreEqual("Stop", captionAfterRestart);
            Assert.IsFalse(stage.Guiding);
            Assert.AreEqual("Tour", button.text);
            Assert.AreSame(root, stage.Controls.rootVisualElement);
            Assert.AreEqual(hero, stage.Hero);
            Assert.AreEqual(model, stage.Model);
            Assert.IsTrue(manager.Exists(hero));
            Assert.IsTrue(manager.Exists(model));
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheArmFollowsTheTargetAndTheRightFootFindsTheStep()
        {
            stage.Choose("targets");
            stage.Choose("track");
            yield return new WaitForSeconds(1);
            var arm = manager.GetBuffer<TwoBoneConstraint>(stage.Hero, true)[0];
            var eye = manager.GetBuffer<LookAtConstraint>(stage.Hero, true)[0];
            Assert.AreEqual(arm.Target, eye.Target);
            Assert.That(math.distance(manager.GetComponentData<LocalToWorld>(arm.End).Position, arm.Position), Is.LessThan(.1f));
            var feet = manager.GetBuffer<LegIKFoot>(stage.Hero, true);
            Assert.AreEqual(2, feet.Length);
            Debug.Log($"SA step left={feet[0].State.Planted} y={feet[0].State.Anchor.Y} right={feet[1].State.Planted} x={feet[1].State.Anchor.X} y={feet[1].State.Anchor.Y} z={feet[1].State.Anchor.Z}");
            Assert.AreNotEqual(Entity.Null, feet[0].Support);
            Assert.AreNotEqual(Entity.Null, feet[1].Support);
            Assert.AreNotEqual(feet[0].Support, feet[1].Support);
            Assert.That(feet[1].State.Anchor.Y - feet[0].State.Anchor.Y, Is.EqualTo(stage.Targets.StepHeight).Within(.02f));
            stage.Choose("plant");
            stage.Choose("reach");
            yield return null;
            yield return null;
            Assert.IsFalse(manager.IsComponentEnabled<LegIK>(stage.Hero));
            Assert.AreEqual(0, manager.GetBuffer<TwoBoneConstraint>(stage.Hero, true)[0].Weight);
            stage.Choose("motion");
            Assert.IsFalse(manager.HasComponent<IKEnabled>(stage.Hero));
        }

        [UnityTest]
        public IEnumerator MovingSupportCarriesOnlyThePlantedFootAndStopsAfterPause()
        {
            stage.Choose("targets");
            stage.Choose("feet-view");
            yield return new WaitForSeconds(.45f);
            var initial = manager.GetBuffer<LegIKFoot>(stage.Hero, true);
            var support = initial[1].Support;
            var floor = initial[0].State.Anchor.Y;
            var slider = stage.Controls.rootVisualElement.Q<Slider>("step");
            slider.value = .02f;
            yield return new WaitForSeconds(.35f);
            Check(.02f);
            var status = stage.Controls.rootVisualElement.Q<Label>("support");
            stage.Choose("plant");
            yield return null;
            yield return null;
            StringAssert.StartsWith("Foot correction off", status.text);
            stage.Choose("plant");
            yield return new WaitForSeconds(.3f);
            Check(.02f);
            stage.Choose("move-step");
            float deadline = Time.time + stage.Targets.StepPeriod;
            while (slider.value < .045f && Time.time < deadline) yield return null;
            Assert.GreaterOrEqual(slider.value, .045f);
            stage.Choose("pause");
            float paused = slider.value;
            yield return new WaitForSeconds(.35f);
            Assert.AreEqual(paused, slider.value);
            Check(paused);
            stage.Choose("reset");
            yield return new WaitForSeconds(.35f);
            Check(stage.Targets.StepHeight);

            void Check(float height)
            {
                var feet = manager.GetBuffer<LegIKFoot>(stage.Hero, true);
                Assert.AreEqual(support, feet[1].Support);
                Assert.AreNotEqual(Entity.Null, support);
                Assert.AreNotEqual(0, feet[1].State.Planted);
                Assert.That(feet[0].State.Anchor.Y, Is.EqualTo(floor).Within(.006f));
                Assert.That(feet[1].State.Anchor.Y - floor, Is.EqualTo(height).Within(.009f));
                int delta = Mathf.RoundToInt(1000 * (feet[1].State.Anchor.Y - feet[0].State.Anchor.Y));
                StringAssert.Contains($"{delta * .1f:+0.0;-0.0;0} cm", stage.Controls.rootVisualElement.Q<Label>("support").text);
                Assert.That(stage.Step.position.y + stage.Step.localScale.y * .5f, Is.EqualTo(height).Within(.001f));
                Assert.That(manager.GetComponentData<LocalToWorld>(support).Position.y, Is.EqualTo(stage.Step.position.y).Within(.001f));
            }
        }

        [UnityTest]
        public IEnumerator RetiredCrowdViewCannotClearLiveCast()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || !SystemInfo.supportsComputeShaders)
                Assert.Ignore("GPU animation needs a compute-capable graphics device.");
            Assert.NotNull(stage.Crowd);
            Skin skin = default;
            using (var query = manager.CreateEntityQuery(ComponentType.ReadOnly<Skin>()))
            using (var skins = query.ToEntityArray(Allocator.Temp))
            {
                foreach (var entity in skins)
                {
                    var candidate = manager.GetComponentData<Skin>(entity);
                    if (candidate.Rig == stage.Hero && candidate.Value.IsCreated)
                        skin = candidate;
                }
            }
            Assert.IsTrue(skin.Value.IsCreated);
            var world = World.DefaultGameObjectInjectionWorld;
            int neighborCount = stage.Crowd.LivePoses;
            using var cast = new CrowdCast(world, stage.Hero, skin, stage.Settings);
            using var live = new CrowdView(world, cast, stage.Settings, stage.Camera);
            var retired = new CrowdView(world, cast, stage.Settings, stage.Camera);
            bool disposed = false;
            try
            {
                cast.Resize(1, false);
                Assert.AreEqual(1, cast.Count);
                live.Layout(0, CrowdPlayback.Shared, true);
                Assert.AreEqual(0, cast.Count);
                cast.Resize(1, false);
                Assert.AreEqual(1, cast.Count);

                disposed = true;
                retired.Dispose();
                System.Exception observed = null;
                try { retired.Layout(0, CrowdPlayback.Shared, true); }
                catch (System.ObjectDisposedException e) { observed = e; }
                Assert.AreEqual(1, cast.Count, "A retired view must not clear the live cast");
                Assert.IsInstanceOf<System.ObjectDisposedException>(observed);
                Assert.IsTrue(manager.Exists(cast.Group));
                retired.Dispose();

                Assert.AreEqual(neighborCount, stage.Crowd.LivePoses);
                live.Layout(0, CrowdPlayback.Shared, true);
                Assert.AreEqual(0, cast.Count);
            }
            finally
            {
                if (!disposed) retired.Dispose();
            }
            yield break;
        }

        [UnityTest]
        public IEnumerator GpuPosesAnimateAndScaleToTheWholeFormation()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || !SystemInfo.supportsComputeShaders)
                Assert.Ignore("GPU animation needs a compute-capable graphics device.");
            Assert.NotNull(stage.Crowd);
            stage.SetCount(1000);
            stage.Choose("independent");
            yield return new WaitForSeconds(.4f);
            var crowd = stage.Crowd;
            Assert.AreEqual(1000, crowd.Visible);
            Assert.AreEqual(1000, crowd.LivePoses);
            using var rigs = manager.CreateEntityQuery(ComponentType.ReadOnly<CrowdPose>());
            Assert.AreEqual(crowd.LivePoses, rigs.CalculateEntityCount());
            using (var members = rigs.ToEntityArray(Allocator.Temp))
            {
                var skin = manager.GetComponentData<Skin>(members[0]);
                Assert.AreEqual(members[0], skin.Rig);
                Assert.Greater(manager.GetComponentData<SkinBinding>(members[0]).MatrixBase, 0);
                Assert.AreNotEqual(manager.GetComponentData<SkinBinding>(members[0]).MatrixBase,
                    manager.GetComponentData<SkinBinding>(members[1]).MatrixBase);
            }
            var before = Palette();
            yield return new WaitForSeconds(.35f);
            var after = Palette();
            Assert.Greater(after.Zip(before, (a, b) => (a.GetColumn(3) - b.GetColumn(3)).magnitude).Max(), .01f);
            stage.SetCount(60000);
            yield return new WaitForSeconds(.3f);
            Assert.AreEqual(60000, crowd.Visible);
            Assert.IsFalse(stage.Independent);
            Assert.AreEqual(stage.Settings.SharedPoses, rigs.CalculateEntityCount());
            Assert.Greater(crowd.Distant, 0);
            Assert.Less(crowd.SkinnedVertices, crowd.DrawVertices);
            stage.Choose("street");
            yield return null;
            yield return null;
            Assert.Less(crowd.Visible, 60000);
            stage.Choose("motion");
            Assert.IsTrue(rigs.IsEmpty);
        }

        [UnityTest]
        public IEnumerator SwitchingBetweenBurstAndGpuRetainsThePausedActorsAndTheirMotion()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || !SystemInfo.supportsComputeShaders)
                Assert.Ignore("Reading the skin buffer needs a compute-capable graphics device.");
            stage.SetCount(100);
            stage.Choose("independent");
            yield return new WaitForSeconds(.4f);
            stage.Choose("pause");
            yield return new WaitForSeconds(.25f);
            using var actors = manager.CreateEntityQuery(ComponentType.ReadOnly<CrowdPose>());
            using var cpu = manager.CreateEntityQuery(ComponentType.ReadOnly<CrowdPose>(), ComponentType.ReadOnly<CpuPaletteSampling>());
            Entity actor;
            using (var list = actors.ToEntityArray(Allocator.Temp)) actor = list[0];
            var state = manager.GetBuffer<ClipState>(actor, true)[0];
            var before = Palette(actor);
            stage.Choose("burst");
            yield return new WaitForSeconds(.3f);
            Assert.AreEqual(100, cpu.CalculateEntityCount());
            Assert.AreEqual(CrowdPlayback.Burst, stage.PlaybackMode);
            Assert.AreEqual(state.Phase, manager.GetBuffer<ClipState>(actor, true)[0].Phase);
            var after = Palette(actor);
            Assert.Less(after.Zip(before, (a, b) => (a.GetColumn(3) - b.GetColumn(3)).magnitude).Max(), .002f);
            stage.Choose("pause");
            yield return new WaitForSeconds(.3f);
            Assert.Greater(Palette(actor).Zip(after, (a, b) => (a.GetColumn(3) - b.GetColumn(3)).magnitude).Max(), .01f);
            stage.Choose("independent");
            yield return new WaitForSeconds(.25f);
            Assert.IsTrue(cpu.IsEmpty);
            Assert.IsTrue(manager.Exists(actor));
            Assert.AreEqual(100, stage.Crowd.LivePoses);
        }

        sealed class RenderTarget : System.IDisposable
        {
            readonly Camera camera;
            readonly RenderTexture previous;
            readonly RenderTexture target;

            public RenderTarget(Camera camera)
            {
                this.camera = camera;
                previous = camera.targetTexture;
                target = RenderTexture.GetTemporary(1280, 720, 24, RenderTextureFormat.ARGB32);
                camera.targetTexture = target;
            }

            public void Save(string path)
            {
                var active = RenderTexture.active;
                var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                try
                {
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                    Directory.CreateDirectory("Logs");
                    File.WriteAllBytes(path, image.EncodeToPNG());
                    int lit = image.GetPixels32().Count(pixel => pixel.g > 100 || pixel.b > 120);
                    Assert.Greater(lit, target.width * target.height / 200, "The crowd fills a visible part of the frame.");
                }
                finally
                {
                    RenderTexture.active = active;
                    Object.Destroy(image);
                }
            }

            public void Dispose()
            {
                camera.targetTexture = previous;
                RenderTexture.ReleaseTemporary(target);
            }
        }

        [UnityTest]
        public IEnumerator ReframingKeepsTheCrowdInTheFirstRenderedFrame()
        {
            if (stage.Crowd == null) Assert.Ignore("The formation needs a compute-capable graphics device.");
            using var target = new RenderTarget(stage.Camera);
            foreach (var mode in new[] { "shared", "cached" })
            {
                stage.SetCount(100);
                stage.Choose(mode);
                for (int i = 0; i < 6; i++) yield return null;
                var crowd = stage.Crowd;
                Assert.IsTrue(crowd.Ready);
                int poses = crowd.LivePoses;
                int frame = crowd.Frame;
                stage.SetCount(1000);
                yield return null;
                Assert.AreEqual(1000, crowd.Visible);
                Assert.AreEqual(poses, crowd.LivePoses);
                Assert.Greater(crowd.Frame, frame);
                target.Save($"Logs/sa-reframe-{mode}.png");
            }
        }

        [UnityTest]
        public IEnumerator AutoComparesBothLiveEnginesAndSelectingAnotherWorkloadCancelsTheTest()
        {
            if (stage.Crowd == null) Assert.Ignore("A live engine comparison needs a compute-capable graphics device.");
            using var target = new RenderTarget(stage.Camera);
            stage.SetCount(100);
            stage.Choose("auto");
            yield return null;
            Assert.IsTrue(stage.Comparing);
            Assert.AreEqual(CrowdPlayback.Individual, stage.PlaybackMode);
            float deadline = Time.realtimeSinceStartup + 20;
            while (stage.Comparing && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.IsFalse(stage.Comparing);
            Assert.Greater(stage.CpuFps, 0);
            Assert.Greater(stage.GpuFps, 0);
            Assert.AreEqual(stage.CpuFps > stage.GpuFps ? CrowdPlayback.Burst : CrowdPlayback.Individual, stage.PlaybackMode);
            yield return null;
            Assert.AreEqual(100, stage.Crowd.LivePoses);
            stage.Choose("auto");
            stage.Choose("cached");
            Assert.IsFalse(stage.Comparing);
            Assert.AreEqual(0, stage.CpuFps);
            Assert.AreEqual(0, stage.GpuFps);
            Assert.IsTrue(stage.Cached);
        }

        [UnityTest, Explicit("Allocates large GPU buffers for 60,000 independent rigs.")]
        public IEnumerator DesktopFormationUsesIndependentRigsAndDrawsEveryModel()
        {
            if (stage.Crowd == null || stage.Crowd.IndependentLimit < 60000) Assert.Ignore("Requires graphics memory for the full formation.");
            using var target = new RenderTarget(stage.Camera);
            stage.SetCount(60000);
            stage.Choose("independent");
            for (int i = 0; i < 6; i++)
                yield return null;
            var crowd = stage.Crowd;
            Assert.AreEqual(60000, crowd.Visible);
            Assert.AreEqual(60000, crowd.LivePoses);
            Assert.AreEqual(0, crowd.Distant);
            Assert.AreEqual(crowd.DrawVertices, crowd.SkinnedVertices);
            Assert.IsTrue(crowd.Ready);
            float started = Time.realtimeSinceStartup;
            var before = Palette();
            int first = crowd.Frame;
            for (int i = 0; i < 30; i++)
                yield return null;
            var after = Palette();
            float fps = 30 / (Time.realtimeSinceStartup - started);
            Debug.Log($"SA live formation {SystemInfo.graphicsDeviceName} 1280x720 rigs={crowd.LivePoses} vertices={crowd.DrawVertices} frames={crowd.Frame - first} fps={fps:F2}");
            target.Save("Logs/sa-independent-60k.png");
            Assert.AreEqual(30, crowd.Frame - first);
            Assert.Greater(after.Zip(before, (a, b) => (a.GetColumn(3) - b.GetColumn(3)).magnitude).Max(), .01f);
            stage.Choose("shared");
            yield return null;
            yield return null;
            Assert.AreEqual(stage.Settings.SharedPoses, crowd.LivePoses);
        }

        [UnityTest]
        public IEnumerator LoopFramesPlayAndPauseWithoutRuntimeSkeletons()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || !SystemInfo.supportsComputeShaders)
                Assert.Ignore("Loop frames need a compute-capable graphics device.");
            stage.SetCount(1000);
            stage.Choose("cached");
            stage.Choose("geometry");
            yield return new WaitForSeconds(.35f);
            var crowd = stage.Crowd;
            Assert.IsTrue(stage.Cached);
            Assert.AreEqual(1000, crowd.Visible);
            Assert.AreEqual(0, crowd.Distant);
            Assert.Greater(crowd.CachedFrames, 32);
            Assert.AreEqual(0, crowd.SkinnedVertices);
            Assert.AreEqual(0, crowd.LivePoses);
            using var rigs = manager.CreateEntityQuery(ComponentType.ReadOnly<CrowdPose>());
            Assert.IsTrue(rigs.IsEmpty);
            stage.Choose("pause");
            yield return null;
            float held = crowd.PlaybackTime;
            Assert.Greater(held, 0);
            yield return new WaitForSeconds(.25f);
            Assert.AreEqual(held, crowd.PlaybackTime);
            stage.Choose("pause");
            stage.Choose("all-dance");
            stage.Choose("geometry");
            stage.SetCount(60000);
            yield return new WaitForSeconds(.35f);
            Assert.AreEqual(60000, crowd.Visible);
            Assert.Greater(crowd.Distant, 0);
            Assert.Greater(crowd.PlaybackTime, held);
            stage.Choose("shared");
            yield return new WaitForSeconds(.25f);
            Assert.AreEqual(0, crowd.CachedFrames);
            Assert.AreEqual(stage.Settings.SharedPoses, crowd.LivePoses);
            stage.Choose("cached");
            stage.Choose("close");
            yield return new WaitForSeconds(.25f);
            Assert.IsTrue(rigs.IsEmpty);
            Assert.Greater(crowd.CachedFrames, 32);
            Assert.Greater(crowd.Visible - crowd.Distant, 0);
        }

        [UnityTest]
        public IEnumerator HighDetailUsesTheSourceAtOneHundredAndFitsTheBudgetAtOneThousand()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || !SystemInfo.supportsComputeShaders)
                Assert.Ignore("The mesh comparison needs a compute-capable graphics device.");
            var settings = stage.Settings;
            Assert.IsNotNull(settings.FullGeometry);
            Assert.Greater(settings.FullGeometry.vertexCount, settings.Geometry[0].vertexCount);
            stage.SetCount(100);
            stage.Choose("cached");
            stage.Choose("detail");
            yield return new WaitForSeconds(.35f);
            Assert.AreEqual(settings.FullGeometry.vertexCount * 100, stage.Crowd.DrawVertices);
            Assert.AreEqual(0, stage.Crowd.Distant);
            stage.SetCount(1000);
            yield return new WaitForSeconds(.35f);
            Assert.AreEqual(settings.Geometry[0].vertexCount * 1000, stage.Crowd.DrawVertices);
            Assert.LessOrEqual(stage.Crowd.DrawVertices, settings.HighDetailVertices);
            stage.SetCount(60000);
            yield return new WaitForSeconds(.35f);
            Assert.IsFalse(stage.HighDetail);
            Assert.Greater(stage.Crowd.Distant, 0);
        }

        [UnityTest]
        public IEnumerator CachedShaderAdvancesDifferentActorsAndStaysWithinEachTrack()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || !SystemInfo.supportsComputeShaders)
                Assert.Ignore("Shader readback needs a compute-capable graphics device.");
            stage.Choose("motion");
            yield return null;
            const int count = 65;
            var shader = stage.Settings.Deform;
            int kernel = shader.FindKernel("Animate");
            using var source = new GraphicsBuffer(GraphicsBuffer.Target.Structured, count, 16);
            using var result = new GraphicsBuffer(GraphicsBuffer.Target.Structured, count, 16);
            source.SetData(Enumerable.Range(0, count).Select(i => new Vector4(i, 2, 3, i)).ToArray());
            var tracks = Enumerable.Range(0, 5).Select(i => new Vector4(i * 21, 20, 1, 0)).ToArray();
            using var commands = new CommandBuffer();
            Vector4[] Read(float time, bool dance)
            {
                commands.Clear();
                commands.SetComputeIntParam(shader, "_Visible", count);
                commands.SetComputeVectorArrayParam(shader, "_Tracks", tracks);
                commands.SetComputeVectorParam(shader, "_TimeParams", new Vector4(time, .15f, dance ? 1 : 0, 0));
                commands.SetComputeBufferParam(shader, kernel, "_Actors", source);
                commands.SetComputeBufferParam(shader, kernel, "_Animated", result);
                commands.DispatchCompute(shader, kernel, 2, 1, 1);
                Graphics.ExecuteCommandBuffer(commands);
                var values = new Vector4[count];
                result.GetData(values);
                return values;
            }
            var a = Read(0, false);
            var b = Read(.2f, false);
            var dance = Read(.2f, true);
            Assert.AreEqual(4, a.Select(v => (int)v.w / 21).Distinct().Count());
            Assert.Greater(a.Select(v => v.w).Distinct().Count(), 60);
            for (int i = 0; i < count; i++)
            {
                Assert.AreEqual(new Vector3(i, 2, 3), (Vector3)b[i]);
                Assert.Less(a[i].w % 21, 20);
                Assert.AreEqual((int)a[i].w / 21, (int)b[i].w / 21);
                Assert.That(Mathf.Repeat(b[i].w - a[i].w, 20), Is.InRange(3.39f, 4.61f));
                Assert.That(dance[i].w, Is.GreaterThanOrEqualTo(84f).And.LessThan(104f));
            }
        }

        struct PackedVertex
        {
            public uint4 Point;
            public uint4 Normal;
        }

        [UnityTest]
        public IEnumerator DeformationUsesTheRightFourWeightsAndTwoPaletteOffsetsThroughTheLastVertex()
        {
            if (stage.Crowd == null) Assert.Ignore("A graphics device is required.");
            var shader = stage.Settings.Deform;
            int kernel = shader.FindKernel("Deform");
            stage.Choose("motion");
            yield return null;
            const int count = 1031;
            const int bones = 65;
            var vertices = new PackedVertex[count];
            for (int i = 0; i < count; i++)
            {
                vertices[i].Point = new uint4(math.asuint(new float3(i * .001f, 1, -1)), 0x40020100u);
                vertices[i].Normal = new uint4(math.asuint(new float3(0, 1, 0)), i % 2 == 0 ? 0x4020108fu : 0xffu);
            }
            var palette = new Matrix4x4[2 * bones + 1];
            for (int i = 0; i < palette.Length; i++)
                palette[i] = Matrix4x4.Translate(Vector3.right * (i * .02f));
            using var points = new GraphicsBuffer(GraphicsBuffer.Target.Structured, count, 32);
            using var offsets = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 2, 4);
            using var matrices = new GraphicsBuffer(GraphicsBuffer.Target.Structured, palette.Length, 64);
            points.SetData(vertices);
            offsets.SetData(new uint[] { 1, bones + 1 });
            matrices.SetData(palette);
            using var output = new GraphicsBuffer(GraphicsBuffer.Target.Structured, count * 2, 8);
            using var commands = new CommandBuffer();
            commands.SetComputeBufferParam(shader, kernel, "_Palette", matrices);
            commands.SetComputeBufferParam(shader, kernel, "_Address", offsets);
            commands.SetComputeBufferParam(shader, kernel, "_Source", points);
            commands.SetComputeBufferParam(shader, kernel, "_Surface", output);
            commands.SetComputeIntParam(shader, "_Stride", count);
            commands.SetComputeVectorParam(shader, "_Key", Vector3.up);
            commands.DispatchCompute(shader, kernel, (count + 63) / 64, 2, 1);
            Graphics.ExecuteCommandBuffer(commands);
            var result = new uint2[output.count];
            output.GetData(result);
            for (int row = 0; row < 2; row++)
            for (int i = 0; i < count; i++)
            {
                var packed = result[row * count + i];
                float blend = i % 2 == 0 ? (16 + 2 * 32 + 64 * 64) / 255f : 0;
                float expected = i * .001f + (1 + row * bones + blend) * .02f;
                Assert.AreEqual(expected, math.f16tof32(packed.x & 65535u), .003f);
                Assert.AreEqual(1, math.f16tof32(packed.x >> 16), .001f);
                Assert.AreEqual(-1, math.f16tof32(packed.y & 65535u), .001f);
            }
        }

        Matrix4x4[] Palette()
        {
            using var rigs = manager.CreateEntityQuery(ComponentType.ReadOnly<CrowdPose>());
            using var members = rigs.ToEntityArray(Allocator.Temp);
            return Palette(members[0]);
        }

        Matrix4x4[] Palette(Entity actor)
        {
            var skinning = World.DefaultGameObjectInjectionWorld.GetExistingSystemManaged<SkinningSystem>();
            var matrices = new Matrix4x4[manager.GetComponentData<Skin>(actor).Value.Value.Bones.Length];
            var offset = manager.GetComponentData<SkinBinding>(actor).MatrixBase;
            skinning.SkinMatrixBuffer.GetData(matrices, 0, (int)offset, matrices.Length);
            return matrices;
        }
    }
}
#endif
