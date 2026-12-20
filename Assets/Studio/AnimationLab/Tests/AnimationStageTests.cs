#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using SA;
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
using UnityEngine.UIElements;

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
        public IEnumerator TourVisitsAllPagesAndYieldsToManualControls()
        {
            var root = stage.Controls.rootVisualElement;
            stage.PlayGuide(3.5f);
            Assert.That(root.Q<Button>("guide").text, Is.EqualTo("Stop"));
            int visited = 0;
            float deadline = Time.realtimeSinceStartup + 12;
            while (stage.Guiding && Time.realtimeSinceStartup < deadline)
            {
                visited |= 1 << (int)stage.Page;
                yield return null;
            }
            Assert.AreEqual(15, visited);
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
                Assert.Ignore("This comparison reads the skin buffer.");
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
            if (stage.Crowd == null) Assert.Ignore("A live engine comparison needs a GPU.");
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
                Assert.Ignore("Shader readback needs a compute-capable GPU.");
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
