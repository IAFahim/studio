using NUnit.Framework;
using Studio.PyDemo;
#if UNITY_EDITOR
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
#endif

namespace Studio.Showcase.Tests
{
    public sealed class StudioParcelFactoryTests
    {
        [Test]
        public void TenParcelsTakeTheRightRouteAndRepeatExactly()
        {
            using var first = new ParcelSimulation(new ParcelRules());
            using var repeat = new ParcelSimulation(new ParcelRules());
            bool lifted = false, diverted = false;
            int red = 0, blue = 0;
            for (int tick = 0; tick < 2000; tick++)
            {
                first.Step();
                repeat.Step();
                if (first.World.Digest() != repeat.World.Digest()) Assert.Fail("Replay changed at tick " + tick);
                lifted |= first.Deck.pos.y > 1;
                diverted |= first.Arm.rot.y < -.25f;
                for (int i = 0; i < first.Boxes.Count; i++)
                {
                    int id = first.Boxes[i];
                    var at = first.At(id).pos;
                    if (first.Red(id) && at.z > 1 && at.y < 0) red++;
                    if (!first.Red(id) && at.x > 2.5f && at.y > 1) blue++;
                }
            }
            Assert.That(first.Seen, Is.EqualTo(10));
            Assert.That(first.BySlide, Is.EqualTo(5));
            Assert.That(first.ByLift, Is.EqualTo(5));
            Assert.That(first.Right, Is.EqualTo(10));
            Assert.That(first.Wrong, Is.Zero);
            Assert.That(first.Boxes.Count, Is.Zero);
            Assert.That(lifted && diverted, Is.True);
            Assert.That(red, Is.Positive);
            Assert.That(blue, Is.Positive);
        }

        [Test]
        public void RetiredParcelCommandsCannotReachReusedBodySlots()
        {
            using var retired = new ParcelSimulation(new ParcelRules());
            using var neighbor = new ParcelSimulation(new ParcelRules());
            var history = retired.Boxes;
            int id = history[0];
            retired.Grab(id);
            Assert.That(retired.Holding, Is.True);
            neighbor.Step();
            retired.Dispose();
            Assert.That(retired.Disposed, Is.True);
            Assert.That(retired.Holding, Is.False);
            Assert.That(retired.World.Bodies.IsCreated, Is.False);

            using var fresh = new ParcelSimulation(new ParcelRules());
            Assert.That(fresh.Boxes[0], Is.EqualTo(id));
            var neighborDigest = neighbor.World.Digest();
            var freshDigest = fresh.World.Digest();
            Assert.Throws<System.ObjectDisposedException>(() => retired.Grab(-1));
            Assert.Throws<System.ObjectDisposedException>(() => retired.Grab(id));
            Assert.Throws<System.ObjectDisposedException>(() => retired.Drop());
            Assert.Throws<System.ObjectDisposedException>(() => retired.At(id));
            Assert.Throws<System.ObjectDisposedException>(() => retired.Red(id));
            Assert.Throws<System.ObjectDisposedException>(() => _ = retired.Arm);
            Assert.Throws<System.ObjectDisposedException>(() => _ = retired.Deck);
            Assert.Throws<System.ObjectDisposedException>(() => retired.Step());
            Assert.DoesNotThrow(() => retired.Drag(new Py.V3(0, 1, 0)));
            Assert.DoesNotThrow(retired.Release);
            Assert.DoesNotThrow(retired.Dispose);
            Assert.That(retired.Held, Is.EqualTo(-1));
            Assert.That(retired.Holding, Is.False);
            Assert.That(retired.Boxes, Is.SameAs(history));
            Assert.That(history.Count, Is.EqualTo(1));
            Assert.That(history[0], Is.EqualTo(id));
            Assert.That(retired.World.Bodies.IsCreated, Is.False);
            Assert.That(neighbor.World.Digest(), Is.EqualTo(neighborDigest));
            Assert.That(fresh.World.Digest(), Is.EqualTo(freshDigest));

            fresh.Grab(id);
            Assert.That(fresh.Holding, Is.True);
            fresh.Drag(new Py.V3(-3, 1.6f, 0));
            fresh.Step();
            fresh.Release();
            Assert.That(fresh.Holding, Is.False);
            neighbor.Step();
            Assert.That(neighbor.Disposed, Is.False);
        }

        [Test]
        public void RushingTheLineAndSwappingTheRouteCostPoints()
        {
            var settings = new ParcelRules();
            using var rush = new ParcelSimulation(settings);
            using var swapped = new ParcelSimulation(new ParcelRules { Batch = 1 });
            rush.Speed = settings.MaxSpeed;
            swapped.Swap = true;
            for (int tick = 0; tick < 600; tick++)
            {
                rush.Step();
                swapped.Step();
            }
            Assert.That(rush.Wrong, Is.Positive);
            Assert.That(swapped.Wrong, Is.EqualTo(1));
            Assert.That(swapped.Right, Is.Zero);
        }

        [Test]
        public void CraneForceControlsWhetherTheBoxLeavesTheBelt()
        {
            using var weak = new ParcelSimulation(new ParcelRules { CraneForce = 1 });
            using var strong = new ParcelSimulation(new ParcelRules());
            for (int tick = 0; tick < 70; tick++)
            {
                weak.Step();
                strong.Step();
            }
            int box = strong.Boxes[0];
            weak.Grab(weak.Boxes[0]);
            strong.Grab(box);
            for (int tick = 0; tick < 70; tick++)
            {
                var target = new Py.V3(-3, 1.6f, 0);
                strong.Drag(target);
                weak.Drag(target);
                weak.Step();
                strong.Step();
            }
            Assert.That(strong.At(box).pos.y, Is.GreaterThan(1));
            Assert.That(weak.At(weak.Boxes[0]).pos.y, Is.LessThan(.6f));
            strong.Release();
            for (int i = 0; i < 60; i++) strong.Step();
            Assert.That(strong.At(box).pos.y, Is.LessThan(.6f));
            int jointCount = strong.World.Joints.Length;
            strong.Grab(box);
            Assert.That(strong.World.Joints.Length, Is.EqualTo(jointCount));
            for (int i = 0; i < 120; i++)
            {
                strong.Drag(new Py.V3(.7f, 1.6f, 2.5f));
                strong.Step();
            }
            Assert.That(strong.At(box).pos.z, Is.GreaterThan(2));
            strong.Release();
            for (int i = 0; i < 100; i++) strong.Step();
            Assert.That(strong.BySlide, Is.EqualTo(1));
        }

#if UNITY_EDITOR
        const string ScenePath = "Assets/Parcel Factory/Parcel Factory.unity";

        [UnityTest]
        public IEnumerator BuiltSceneSortsItsEntireBatch()
        {
            Assert.That(File.Exists(ScenePath), Is.True, "Build Parcel Factory before running Play Mode.");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            var demo = Object.FindAnyObjectByType<StudioParcelFactory>();
            Assert.That(demo, Is.Not.Null);
            var line = demo.Line;
            int batch = demo.Settings.Rules.Batch;
            Assert.That(batch, Is.Positive);
            for (int frame = 0; frame < 500 && line.Right + line.Wrong < batch; frame++)
            {
                for (int step = 0; step < 10; step++) line.Step();
                yield return null;
            }
            Assert.That(line.Seen, Is.EqualTo(batch));
            Assert.That(line.Right, Is.EqualTo(batch));
            Assert.That(line.Wrong, Is.Zero);
            Assert.That(line.Boxes.Count, Is.Zero);
        }

        [UnityTest]
        public IEnumerator RejectedFactoryRulesDoNotAcquireCameraCallbacks()
        {
            Assert.That(File.Exists(ScenePath), Is.True, "Build Parcel Factory before running Play Mode.");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var neighbor = Object.FindAnyObjectByType<StudioParcelFactory>();
            Assert.That(neighbor, Is.Not.Null);
            var live = neighbor.Line;
            Assert.That(live, Is.Not.Null);
            const System.Reflection.BindingFlags flags =
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
            var callbacks = typeof(UnityEngine.Rendering.RenderPipelineManager).GetField("beginCameraRendering", flags);
            Assert.That(callbacks, Is.Not.Null, "The Unity render event exposes its managed subscriber list");
            Assert.That(SubscriberCount(neighbor), Is.EqualTo(1));

            var host = new GameObject("Rejected Parcel Factory");
            host.SetActive(false);
            var camera = host.AddComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = false;
            camera.orthographicSize = 2;
            var position = new Vector3(1, 2, 3);
            camera.transform.position = position;
            var settings = ScriptableObject.CreateInstance<StudioParcelFactorySettings>();
            settings.Paint = neighbor.Settings.Paint;
            settings.Rules = new ParcelRules { Speed = 0 };
            var invalid = host.AddComponent<StudioParcelFactory>();
            invalid.Settings = settings;
            invalid.View = camera;
            long baseline = Py.PyMemory.Live;
            try
            {
                Assert.That(SubscriberCount(invalid), Is.Zero);
                LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex(
                    "ArgumentOutOfRangeException: Set positive Speed and Interval and keep Max Speed at or above Speed"));
                host.SetActive(true);

                Assert.That(invalid.Line, Is.Null);
                Assert.That(Py.PyMemory.Live, Is.EqualTo(baseline));
                Assert.That(neighbor.Line, Is.SameAs(live));
                Assert.That(SubscriberCount(neighbor), Is.EqualTo(1));
                CollectionAssert.AreEqual(new[] { 0, 0, 0 }, new[]
                {
                    SubscriberCount(invalid), camera.orthographic ? 1 : 0,
                    camera.transform.position == position ? 0 : 1
                }, "Rejected owner retained render callback or changed camera");

                host.SetActive(false);
                Assert.That(SubscriberCount(invalid), Is.Zero);
                settings.Rules = new ParcelRules();
                host.SetActive(true);
                Assert.That(invalid.Line, Is.Not.Null);
                Assert.That(SubscriberCount(invalid), Is.EqualTo(1));
                Assert.That(camera.orthographic, Is.True);
                host.SetActive(false);
                Assert.That(invalid.Line, Is.Null);
                Assert.That(SubscriberCount(invalid), Is.Zero);
                Assert.That(SubscriberCount(neighbor), Is.EqualTo(1));
                Assert.That(neighbor.Line, Is.SameAs(live));
                Assert.That(Py.PyMemory.Live, Is.EqualTo(baseline));
            }
            finally
            {
                host.SetActive(false);
                Object.Destroy(host);
                Object.Destroy(settings);
            }
            yield return null;

            int SubscriberCount(StudioParcelFactory owner)
            {
                var list = (callbacks.GetValue(null) as System.Delegate)?.GetInvocationList();
                int count = 0;
                if (list != null)
                    foreach (var callback in list)
                        if (ReferenceEquals(callback.Target, owner) && callback.Method.Name == "BeginCamera") count++;
                return count;
            }
        }

        static IEnumerator Until(System.Func<bool> ready, string message)
        {
            for (int frame = 0; frame < 60 && !ready(); frame++) yield return null;
            Assert.That(ready(), Is.True, message);
        }

        Keyboard keyboard;
        Mouse mouse;
        InputSettings original;
        GameObject companion;
        int rate;

        [TearDown]
        public void RestoreControls()
        {
            if (!original) return;
            if (companion) Object.Destroy(companion);
            Time.captureFramerate = rate;
            if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
            if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
            InputSystem.settings = original;
            original = null;
        }

        [TestCase(640, 480)]
        [TestCase(854, 480)]
        [TestCase(1600, 896)]
        [TestCase(1920, 1080)]
        [TestCase(3840, 2160)]
        public void SpeedBarAndThumbStayBesideTheCaption(int width, int height)
        {
            var hud = new StudioParcelFactory.Hud(width, height);
            Assert.That(hud.Header.yMin, Is.Zero);
            Assert.That(hud.Header.yMax, Is.LessThanOrEqualTo(height*.12f));
            Assert.That(hud.Footer.yMin, Is.GreaterThanOrEqualTo(height*.92f));
            Assert.That(hud.Caption.Contains(new Vector2(width*.595f, height*.06f)), Is.True);
            Assert.That(hud.Bar.xMin, Is.EqualTo(width*.67f).Within(.01f));
            Assert.That(hud.Bar.xMax, Is.EqualTo(width*.94f).Within(.01f));
            Assert.That(hud.Bar.yMin, Is.EqualTo(height*.05f).Within(.01f));
            Assert.That(hud.Bar.yMax, Is.EqualTo(height*.10f).Within(.01f));
            Assert.That(hud.Thumb(0).Contains(hud.Bar.min), Is.True);
            Assert.That(hud.Thumb(1).Contains(hud.Bar.max), Is.True);
            foreach (var area in new[] { hud.Bar, hud.Thumb(0), hud.Thumb(1) })
            {
                Assert.That(area.xMin, Is.GreaterThan(hud.Caption.xMax));
                Assert.That(area.xMax, Is.LessThan(width));
                Assert.That(area.yMin, Is.GreaterThan(hud.Header.yMin));
                Assert.That(area.yMax, Is.LessThan(hud.Header.yMax));
                Assert.That(area.Overlaps(hud.Footer), Is.False);
            }
            Assert.That(hud.HitArea.xMin, Is.EqualTo(hud.Bar.xMin));
            Assert.That(hud.HitArea.xMax, Is.EqualTo(hud.Bar.xMax));
            Assert.That(height - hud.HitArea.yMax, Is.EqualTo(hud.Bar.yMin).Within(.01f));
            Assert.That(height - hud.HitArea.yMin, Is.EqualTo(hud.Bar.yMax).Within(.01f));
        }

        void SetUpControls()
        {
            Assert.That(File.Exists(ScenePath), Is.True, "Run Studio > Build Parcel Factory first.");
            original = InputSystem.settings;
            var active = Object.Instantiate(original);
            active.hideFlags = HideFlags.HideAndDontSave;
            active.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            active.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            if (original.hideFlags == HideFlags.HideAndDontSave)
            {
                original = Object.Instantiate(original);
                original.hideFlags = HideFlags.HideAndDontSave;
            }
            InputSystem.settings = active;
            rate = Time.captureFramerate;
            Time.captureFramerate = 60;
            keyboard = InputSystem.AddDevice<Keyboard>("Factory keyboard");
            mouse = InputSystem.AddDevice<Mouse>("Factory mouse");
        }

        [UnityTest]
        public IEnumerator OnlyDraggingTheVisibleBarChangesSpeed()
        {
            SetUpControls();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var demo = Object.FindAnyObjectByType<StudioParcelFactory>();
            var line = demo.Line;
            var rules = demo.Settings.Rules;
            var hud = new StudioParcelFactory.Hud(Screen.width, Screen.height);
            var pointer = new MouseState { position = new Vector2(Screen.width*.8f, Screen.height*.03f) };
            InputSystem.QueueStateEvent(mouse, pointer.WithButton(MouseButton.Left, true));
            yield return Until(() => mouse.leftButton.isPressed, "Press the footer");
            yield return null;
            Assert.That(line.Speed, Is.EqualTo(rules.Speed));
            InputSystem.QueueStateEvent(mouse, pointer.WithButton(MouseButton.Left, false));
            yield return Until(() => !mouse.leftButton.isPressed, "Release the footer");

            pointer.position = new Vector2(hud.Bar.x + hud.Bar.width*.25f, Screen.height - hud.Bar.center.y);
            InputSystem.QueueStateEvent(mouse, pointer.WithButton(MouseButton.Left, true));
            yield return Until(() => Mathf.Approximately(line.Speed, Mathf.Lerp(rules.Speed, rules.MaxSpeed, .25f)), "Press the visible track");
            pointer.position.x = hud.Bar.x + hud.Bar.width*.75f;
            InputSystem.QueueStateEvent(mouse, pointer.WithButton(MouseButton.Left, true));
            yield return Until(() => Mathf.Approximately(line.Speed, Mathf.Lerp(rules.Speed, rules.MaxSpeed, .75f)), "Drag right along the track");
            InputSystem.QueueStateEvent(mouse, pointer.WithButton(MouseButton.Left, false));
            yield return Until(() => !mouse.leftButton.isPressed, "Release the track");
        }

        [UnityTest]
        public IEnumerator ControlsSurviveDisableAndSceneReloadDuringAGrab()
        {
            SetUpControls();

            ParcelSimulation previous = null;
            Transform oldRoot = null;
            for (int pass = 0; pass < 2; pass++)
            {
                yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
                yield return null;
                if (previous != null)
                {
                    Assert.That(previous.Disposed, Is.True);
                    Assert.That(oldRoot == null, Is.True);
                }
                var demo = Object.FindAnyObjectByType<StudioParcelFactory>();
                Assert.That(demo, Is.Not.Null);
                Assert.That(demo.Settings.Point && demo.Settings.Click && demo.Settings.Exchange, Is.True);
                companion = new GameObject("Second sorting line");
                companion.SetActive(false);
                var neighbour = companion.AddComponent<StudioParcelFactory>();
                neighbour.Settings = demo.Settings;
                neighbour.View = demo.View;
                companion.SetActive(true);
                var line = demo.Line;
                var root = demo.transform.GetChild(0);
                Assert.That(line.Swap, Is.False);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
                yield return Until(() => line.Swap && neighbour.Line.Swap, "E should swap the routes");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return Until(() => line.World.Tick >= 45, "The first box should clear the hopper");
                var pointer = new MouseState { position = demo.Hopper };
                InputSystem.QueueStateEvent(mouse, pointer.WithButton(MouseButton.Left, true));
                yield return Until(() => line.Sent == 2, "Click should feed the hopper");
                InputSystem.QueueStateEvent(mouse, pointer.WithButton(MouseButton.Left, false));
                yield return Until(() => !mouse.leftButton.isPressed, "Release hopper");
                pointer.position = demo.Slider.center;
                InputSystem.QueueStateEvent(mouse, pointer.WithButton(MouseButton.Left, true));
                yield return Until(() => line.Speed > demo.Settings.Rules.Speed, "Speed control");
                InputSystem.QueueStateEvent(mouse, pointer.WithButton(MouseButton.Left, false));
                yield return Until(() => !mouse.leftButton.isPressed, "Release speed control");
                int box = line.Boxes[0];
                pointer.position = demo.ScreenPoint(box);
                InputSystem.QueueStateEvent(mouse, pointer.WithButton(MouseButton.Left, true));
                yield return Until(() => line.Holding, "Pick up a moving parcel");
                pointer.position = demo.View.WorldToScreenPoint(new Vector3(-3, 0, 0));
                InputSystem.QueueStateEvent(mouse, pointer.WithButton(MouseButton.Left, true));
                yield return Until(() => line.At(box).pos.y > 1, "The grab must lift the parcel");
                demo.enabled = false;
                yield return null;
                yield return null;
                Assert.That(line.Disposed && !line.Holding, Is.True);
                Assert.That(root == null, Is.True);
                InputSystem.QueueStateEvent(mouse, pointer.WithButton(MouseButton.Left, false));
                var tick = neighbour.Line.World.Tick;
                yield return Until(() => neighbour.Line.World.Tick > tick && !neighbour.Line.Holding, "The other line must release its crane and keep moving");
                demo.enabled = true;
                yield return Until(() => demo.Line != null && demo.Line.World.Tick >= 35, "Restart the line");
                Assert.That(demo.transform.childCount, Is.EqualTo(1));
                previous = demo.Line;
                oldRoot = demo.transform.GetChild(0);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
                yield return Until(() => previous.Swap && !neighbour.Line.Swap, "E after enabling");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                pointer.position = demo.ScreenPoint(previous.Boxes[0]);
                InputSystem.QueueStateEvent(mouse, pointer.WithButton(MouseButton.Left, true));
                yield return Until(() => previous.Holding, "Grab after enabling");
                InputSystem.QueueStateEvent(mouse, pointer.WithButton(MouseButton.Left, false));
                yield return Until(() => !mouse.leftButton.isPressed && !previous.Holding, "Release after enabling");
                if (pass == 0) continue;
                Object.Destroy(demo);
                yield return null;
                yield return null;
                Assert.That(previous.Disposed, Is.True);
                Assert.That(oldRoot == null, Is.True);
                Assert.That(neighbour.Line.Disposed, Is.False);
                Object.Destroy(companion);
                yield return null;
                yield return null;
                Assert.That(GameObject.Find("Mint Street Dispatch") == null, Is.True);
            }
        }
#endif
    }
}
