using System.Collections;
using System.IO;
using NUnit.Framework;
using Py;
using Studio.PyDemo;
#if UNITY_5_3_OR_NEWER
using UnityEngine;
using UnityEngine.TestTools;
#else
using Mathf = System.MathF;
#endif
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
#endif

namespace Studio.Showcase.Tests
{
    public sealed class StudioStampedeTests
    {
        [Test]
        public void RunnerIndicesStayWithinTheActiveCrowd()
        {
            using var run = new StampedeRun(new ParkRules(),100);
            Assert.Throws<System.ArgumentOutOfRangeException>(() => run.Fan(-1));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => run.Fan(run.Count));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => run.Interval(-1));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => run.Interval(run.Count));
        }

        static void CheckDisposed(StampedeRun run)
        {
            Assert.That(run.Disposed,Is.True);
            run.Dispose();
            Assert.Throws<System.ObjectDisposedException>(() => run.Fan(0));
            Assert.Throws<System.ObjectDisposedException>(() => run.Interval(0));
            Assert.Throws<System.ObjectDisposedException>(() => _ = run.Bench);
            Assert.Throws<System.ObjectDisposedException>(() => run.Step(V3.Zero,false,false));
        }

        [Test]
        public void CompletedOwnersReturnEveryBlockAndKeepTheirNeighbourLive()
        {
            long initial = PyMemory.Live;
            using (var neighbour = new StampedeRun(new ParkRules { Workers = 1 }, 3))
            {
                foreach (int count in new[] { 1, 17 })
                foreach (int workers in new[] { 1, 2, 8 })
                {
                    long baseline = PyMemory.Live;
                    var run = new StampedeRun(new ParkRules { Workers = workers }, count);
                    try
                    {
                        run.Step(V3.Zero, false, false);
                        Assert.That(run.Tick, Is.EqualTo(1));
                    }
                    finally { run.Dispose(); }
                    CheckDisposed(run);
                    Assert.That(PyMemory.Live, Is.EqualTo(baseline));
                    int tick = neighbour.Tick;
                    neighbour.Step(V3.Zero, false, false);
                    Assert.That(neighbour.Tick, Is.EqualTo(tick + 1));
                }
            }
            Assert.That(PyMemory.Live, Is.EqualTo(initial));
        }

        [Test]
        public void FrontRowSlidesAlongTheWallWithoutStackingInOneSpot()
        {
            using var run = new StampedeRun(new ParkRules(),100);
            var goal = new V3(25,0,15);
            for (int i = 0; i < 80; i++) run.Step(goal,false,false);
            float start = run.Fan(12).Pose.pos.z;
            for (int i = 0; i < 80; i++) run.Step(goal,false,false);
            Assert.That(run.Fan(12).Pose.pos.x,Is.EqualTo(13.3f).Within(0.1f));
            Assert.That(run.Fan(12).Pose.pos.z,Is.GreaterThan(start + 1));
            Assert.That(M.Distance(run.Fan(11).Pose.pos,run.Fan(12).Pose.pos),Is.GreaterThan(0.79f));
        }

        [Test]
        public void OneAndEightRangesReplayTheSameChase()
        {
            using var solo = new StampedeRun(new ParkRules { Workers = 1 },100);
            using var team = new StampedeRun(new ParkRules { Workers = 8 },100);
            for (int tick = 0; tick < 240; tick++)
            {
                var goal = new V3(tick > 170 ? -23 : 0,0,36);
                solo.Step(goal,tick == 160,tick > 145);
                team.Step(goal,tick == 160,tick > 145);
                Assert.That(team.Bench,Is.EqualTo(solo.Bench));
                for (int i = 0; i < solo.Count; i++)
                {
                    var a = solo.Fan(i);
                    var b = team.Fan(i);
                    if (!a.Pose.Equals(b.Pose) || !a.Velocity.Equals(b.Velocity) || a.IsGrounded != b.IsGrounded)
                        Assert.Fail($"Pip {i} diverged at step {tick}.");
                }
                if (tick == 59)
                {
                    Assert.That(team.Fan(0).Pose.pos.y,Is.GreaterThan(1));
                    Assert.That(team.Bench.pos.z,Is.GreaterThan(16));
                }
                if (tick == 149) Assert.That(team.Fan(5).Pose.pos.y,Is.EqualTo(team.Park.Rise * StampedeRun.Steps).Within(0.04f));
                if (tick == 179) Assert.That(team.Fan(5).Pose.pos.y,Is.GreaterThan(2));
            }
            Assert.That(team.Fan(5).Pose.pos.x,Is.LessThan(-5));
        }

        [Test]
        public void FarRunnersTakeTurnsAndJumpTogether()
        {
            using var run = new StampedeRun(new ParkRules { Near = 8, Far = 15 },10000);
            var goal = new V3(0,0,15);
            for (int i = 0; i < 8; i++) run.Step(goal,false,true);
            Assert.That(run.Resting,Is.GreaterThan(9000));
            Assert.That(run.Interval(63),Is.EqualTo(1));
            Assert.That(run.Interval(9999),Is.EqualTo(4));
            run.Step(goal,true,true);
            Assert.That(run.Resting,Is.Zero);
            for (int i = 0; i < run.Count; i++)
                if (run.Fan(i).Velocity.y <= 0) Assert.Fail($"Pip {i} missed the jump.");
            run.Step(goal,false,false);
            Assert.That(run.Interval(9999),Is.EqualTo(1));
        }

        [Test]
        public void PipsLeapTheLogOnTheWayOutAndBack()
        {
            using var run = new StampedeRun(new ParkRules(),100);
            int outward = 0, home = 0;
            for (int tick = 0; tick < 1500; tick++)
            {
                run.Step(tick < 600 ? new V3(-7,0,30) : new V3(-7,0,-40),false,false);
                for (int i = 0; i < run.Count; i++)
                {
                    var at = run.Fan(i).Pose.pos;
                    if (Mathf.Abs(at.z - StampedeRun.LogLine) > 0.4f || at.x < -10 || at.x > -4) continue;
                    if (at.y < 1) Assert.Fail($"Pip {i} ran through the log at step {tick}.");
                    if (tick < 600) outward++; else home++;
                }
            }
            Assert.That(outward,Is.Positive);
            Assert.That(home,Is.Positive);
            for (int i = 0; i < run.Count; i++)
                if (run.Fan(i).Pose.pos.z > 0) Assert.Fail($"Pip {i} was left behind at {run.Fan(i).Pose.pos.z}.");
        }

#if UNITY_EDITOR
        const string ScenePath = "Assets/Stampede/Stampede.unity";
        Keyboard keyboard;
        Mouse mouse;
        Gamepad pad;
        InputSettings input;
        InputSettings.BackgroundBehavior background;
        InputSettings.EditorInputBehaviorInPlayMode routing;
        InputAction jump, rest;
        bool jumpEnabled, restEnabled;
        float pace;
        int rate;
        StudioStampede demo;

        IEnumerator OpenPaused()
        {
            Assert.That(File.Exists(ScenePath),Is.True,"Build Stampede with Studio > Build Stampede or ./s d first.");
            input = InputSystem.settings;
            background = input.backgroundBehavior;
            routing = input.editorInputBehaviorInPlayMode;
            pace = Time.timeScale;
            rate = Time.captureFramerate;
            input.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            input.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            Time.captureFramerate = 60;
            keyboard = InputSystem.AddDevice<Keyboard>("Stampede keyboard");
            mouse = InputSystem.AddDevice<Mouse>("Stampede mouse");
            pad = InputSystem.AddDevice<Gamepad>("Stampede gamepad");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath,new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            demo = Object.FindAnyObjectByType<StudioStampede>();
            Assert.That(demo.Run.Count,Is.EqualTo(demo.Settings.Park.Fans));
            jump = demo.Settings.Jump.action;
            rest = demo.Settings.Rest.action;
            jumpEnabled = jump.enabled;
            restEnabled = rest.enabled;
            jump.Enable();
            rest.Enable();
            Time.timeScale = 0;
            yield return null;
            demo.SetCount(100);
        }

        [TearDown]
        public void RestoreControls()
        {
            if (!input) return;
            Time.timeScale = pace;
            Time.captureFramerate = rate;
            if (jump != null)
            {
                jump.RemoveBindingOverride(0);
                rest.RemoveBindingOverride(0);
                if (!jumpEnabled) jump.Disable();
                if (!restEnabled) rest.Disable();
            }
            foreach (var device in new InputDevice[] { keyboard, mouse, pad })
                if (device != null && device.added) InputSystem.RemoveDevice(device);
            input.editorInputBehaviorInPlayMode = routing;
            input.backgroundBehavior = background;
            input = null;
            jump = rest = null;
        }

        static IEnumerator Until(System.Func<bool> ready, string message)
        {
            for (int frame = 0; frame < 60 && !ready(); frame++) yield return null;
            Assert.That(ready(),Is.True,message);
            yield return null;
        }

        void Keys(params Key[] held) => InputSystem.QueueStateEvent(keyboard,new KeyboardState(held));

        void Pointer(Vector2 place, bool held) =>
            InputSystem.QueueStateEvent(mouse,new MouseState { position = place }.WithButton(MouseButton.Left,held));

        [Test]
        public void ButtonNamesReflectBindingsRebindsAndUnboundActions()
        {
            var action = new InputAction("Jump", InputActionType.Button);
            try
            {
                Assert.That(StudioStampede.Names(action), Is.EqualTo("Unbound"));
                action.AddBinding("<Keyboard>/j");
                action.AddBinding("<Gamepad>/buttonSouth");
                string expected = $"{action.bindings[0].ToDisplayString()} or {action.bindings[1].ToDisplayString()}";
                Assert.That(StudioStampede.Names(action), Is.EqualTo(expected));
                action.ApplyBindingOverride(0, "<Keyboard>/o");
                string rebound = $"{action.bindings[0].ToDisplayString()} or {action.bindings[1].ToDisplayString()}";
                Assert.That(rebound, Is.Not.EqualTo(expected));
                Assert.That(StudioStampede.Names(action), Is.EqualTo(rebound));
                action.ApplyBindingOverride(0, "");
                Assert.That(StudioStampede.Names(action), Is.EqualTo(action.bindings[1].ToDisplayString()));
                action.ApplyBindingOverride(1, "");
                Assert.That(StudioStampede.Names(action), Is.EqualTo("Unbound"));
            }
            finally
            {
                action.Dispose();
            }
            var composite = new InputAction("Move", InputActionType.Value);
            try
            {
                composite.AddCompositeBinding("1DAxis")
                    .With("Negative", "<Keyboard>/a")
                    .With("Positive", "<Keyboard>/d");
                string expected = $"{composite.bindings[1].ToDisplayString()} or {composite.bindings[2].ToDisplayString()}";
                Assert.That(StudioStampede.Names(composite), Is.EqualTo(expected));
            }
            finally
            {
                composite.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator EachButtonPressCountsOnceAndTheSharedActionsStayEnabled()
        {
            yield return OpenPaused();
            string jumpExpected = $"{jump.bindings[0].ToDisplayString()} or {jump.bindings[1].ToDisplayString()}";
            string restExpected = $"{rest.bindings[0].ToDisplayString()} or {rest.bindings[1].ToDisplayString()}";
            Assert.That(StudioStampede.Names(jump), Is.EqualTo(jumpExpected));
            Assert.That(StudioStampede.Names(rest), Is.EqualTo(restExpected));
            Assert.That(restExpected, Is.Not.EqualTo(jumpExpected));
            Assert.That(demo.ControlsLabel, Does.Contain(jumpExpected));
            Assert.That(demo.RestLabel, Is.EqualTo(restExpected));
            for (int i = 0; i < 8; i++) demo.Step();
            Keys(Key.L,Key.J);
            Keys();
            yield return Until(() => demo.Rest,"A tap inside one frame should rest the far runners.");
            yield return null;
            Assert.That(demo.Rest,Is.True);
            demo.Step();
            Assert.That(demo.Run.Fan(6).Velocity.y,Is.GreaterThan(0));
            int settled = 0;
            for (int i = 0; i < 240 && settled < 5; i++)
            {
                demo.Step();
                settled = demo.Run.Fan(6).IsGrounded ? settled + 1 : 0;
            }
            Assert.That(settled,Is.EqualTo(5),"One press should give one jump.");

            Keys(Key.L);
            yield return Until(() => !demo.Rest,"L should turn the rest off again.");
            var first = demo.Run;
            demo.enabled = false;
            Assert.That(first.Disposed,Is.True);
            CheckDisposed(first);
            demo.Step();
            demo.Begin();
            Assert.That(demo.Run,Is.Null);
            yield return null;
            yield return null;
            Assert.That(demo.transform.childCount,Is.Zero);
            Assert.That(jump.enabled && rest.enabled,Is.True);
            demo.enabled = true;
            yield return null;
            yield return null;
            Assert.That(demo.Rest,Is.False,"A key held through a restart is not a new press.");
            Keys();
            yield return Until(() => !keyboard.lKey.isPressed,"Release L.");
            InputSystem.QueueStateEvent(pad,new GamepadState().WithButton(GamepadButton.North));
            yield return Until(() => demo.Rest,"The gamepad should rest the far runners.");
            InputSystem.QueueStateEvent(pad,new GamepadState());

            demo.enabled = false;
            rest.ApplyBindingOverride(0,"<Keyboard>/o");
            demo.enabled = true;
            string restRebound = $"{rest.bindings[0].ToDisplayString()} or {rest.bindings[1].ToDisplayString()}";
            Assert.That(restRebound, Is.Not.EqualTo(restExpected));
            Assert.That(StudioStampede.Names(rest), Is.EqualTo(restRebound));
            Assert.That(demo.RestLabel, Is.EqualTo(restRebound));
            Keys(Key.L);
            yield return Until(() => keyboard.lKey.isPressed,"Press the old key.");
            Assert.That(demo.Rest,Is.False);
            Keys(Key.O);
            yield return Until(() => demo.Rest,"The new key should work.");
            Object.Destroy(demo);
            yield return null;
            yield return null;
            Assert.That(jump.enabled && rest.enabled,Is.True);
        }

        [UnityTest]
        public IEnumerator ThePointerGrabsTheTruckAndTheSliderStartsANewCrowd()
        {
            yield return OpenPaused();
            for (int i = 0; i < 205; i++) demo.Step();
            yield return null;
            var ground = new Vector3(25,0,0);
            var place = (Vector2)demo.View.WorldToScreenPoint(ground);
            Pointer(place,true);
            Pointer(place,false);
            yield return Until(() => Vector3.Distance(demo.Target,ground) < 0.5f,"A quick click should send the truck there.");

            place = demo.View.WorldToScreenPoint(demo.Target + Vector3.up * 3);
            var before = demo.Target;
            Pointer(place,true);
            yield return Until(() => mouse.leftButton.isPressed,"Hold the truck.");
            Assert.That(Vector3.Distance(demo.Target,before),Is.LessThan(0.1f),"Grabbing the truck should not move it.");
            place.x += Screen.width * 0.1f;
            Pointer(place,true);
            yield return Until(() => Vector3.Distance(demo.Target,before) > 1,"The truck should follow the pointer.");
            demo.enabled = false;
            demo.enabled = true;
            before = demo.Target;
            place.x -= Screen.width * 0.2f;
            Pointer(place,true);
            yield return null;
            yield return null;
            Assert.That(demo.Target,Is.EqualTo(before),"A button held through a restart is not a new press.");
            Pointer(place,false);
            yield return Until(() => !mouse.leftButton.isPressed,"Let go.");

            demo.SetCount(100);
            var hud = new StudioStampede.Hud(Screen.width);
            var bar = new Vector2(Mathf.Lerp(hud.Bar.xMin,hud.Bar.xMax,0.1f),Screen.height - hud.Bar.center.y);
            Pointer(bar,true);
            yield return Until(() => mouse.leftButton.isPressed,"Hold the slider.");
            Assert.That(demo.Run.Count,Is.EqualTo(100),"The crowd should wait for the release.");
            bar.x = Mathf.Lerp(hud.Bar.xMin,hud.Bar.xMax,0.2f);
            Pointer(bar,true);
            Pointer(bar,false);
            yield return Until(() => demo.Run.Count == hud.Count(bar.x),"Releasing the slider should start a new crowd.");
            Assert.That(demo.Target,Is.EqualTo(before));
        }

        [UnityTest]
        public IEnumerator ReloadsReturnEveryPyBlockAndWarmStepsAllocateNothing()
        {
            yield return OpenPaused();
            demo.enabled = false;
            long live = PyMemory.Live;
            demo.enabled = true;
            var original = demo.Run;
            demo.SetCount(500);
            CheckDisposed(original);
            for (int i = 0; i < 60; i++) demo.Step();
            long bytes = System.GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 30; i++) demo.Step();
            Assert.That(System.GC.GetAllocatedBytesForCurrentThread() - bytes,Is.Zero);
            var second = demo.Run;
            var park = demo.transform.GetChild(0);
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath,new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            Assert.That(second.Disposed,Is.True);
            CheckDisposed(second);
            Assert.That(park == null,Is.True);
            demo = Object.FindAnyObjectByType<StudioStampede>();
            Assert.That(demo.transform.childCount,Is.EqualTo(1));
            Object.Destroy(demo.gameObject);
            yield return null;
            yield return null;
            Assert.That(PyMemory.Live,Is.EqualTo(live));
        }
#endif
    }
}

#if !UNITY_5_3_OR_NEWER
namespace Studio.Showcase.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Runtime.InteropServices;
    using Py.Character;

    [NonParallelizable]
    public sealed unsafe class StampedeConstructionTests
    {
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate void* Allocate(nuint bytes, nuint alignment);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate void Release(void* pointer);

        sealed class Allocator : IDisposable
        {
            readonly Dictionary<nint, (nint Base, nint User)> blocks = new Dictionary<nint, (nint Base, nint User)>();
            readonly Allocate alloc;
            readonly Release free;
            public int Calls;
            public int FailAt;
            public int InvalidReleases;
            public int Retained => blocks.Count;

            public Allocator()
            {
                Assert.That(PyMemory.Custom, Is.False);
                alloc = OnAlloc;
                free = OnFree;
                Assert.That(PyMemory.SetAllocator(
                    (delegate* unmanaged[Cdecl]<nuint, nuint, void*>)Marshal.GetFunctionPointerForDelegate(alloc).ToPointer(),
                    (delegate* unmanaged[Cdecl]<void*, void>)Marshal.GetFunctionPointerForDelegate(free).ToPointer()), Is.True);
            }

            void* OnAlloc(nuint bytes, nuint alignment)
            {
                if (++Calls == FailAt) return null;
                nint mem = 0;
                try
                {
                    mem = Marshal.AllocHGlobal(checked((nint)(bytes + alignment)));
                    nuint raw = ((nuint)mem + alignment - 1) & ~(alignment - 1);
                    blocks.Add((nint)raw, (mem, (nint)(raw + alignment)));
                    return (void*)raw;
                }
                catch
                {
                    if (mem != 0) Marshal.FreeHGlobal(mem);
                    return null;
                }
            }

            void OnFree(void* pointer)
            {
                if (blocks.Remove((nint)pointer, out var block)) Marshal.FreeHGlobal(block.Base);
                else InvalidReleases++;
            }

            public void Dispose()
            {
                FailAt = 0;
                foreach (var pointer in blocks.Values.Select(block => block.User).ToArray())
                    PyMemory.Free((void*)pointer);
                PyMemory.ResetAllocator();
                GC.KeepAlive(alloc);
                GC.KeepAlive(free);
            }
        }

        static int[] Boundaries(int count, int workers)
        {
            var found = new List<int>();
            long baseline = PyMemory.Live;
            using (var allocator = new Allocator())
            {
                var world = World.Create(count + 32);
                try
                {
                    found.Add(allocator.Calls + 1);
                    var crowd = CharacterSystem.Create(count);
                    try
                    {
                        found.Add(allocator.Calls + 1);
                        var contexts = new Buf<CharacterContext>(workers);
                        try
                        {
                            for (int i = 0; i < workers; i++)
                            {
                                found.Add(allocator.Calls + 1);
                                contexts.Add(CharacterContext.Create(32, i));
                            }
                            found.Add(allocator.Calls + 1);
                            var inputs = new Buf<BasicInput>(count);
                            try { inputs.Resize(count); }
                            finally { inputs.Dispose(); }
                        }
                        finally
                        {
                            for (int i = 0; i < contexts.Length; i++) contexts[i].Dispose();
                            contexts.Dispose();
                        }
                    }
                    finally { crowd.Dispose(); }
                }
                finally { world.Dispose(); }
                Assert.That(allocator.Retained, Is.Zero);
                Assert.That(allocator.InvalidReleases, Is.Zero);
                Assert.That(PyMemory.Live, Is.EqualTo(baseline));
            }
            Assert.That(PyMemory.Custom, Is.False);
            return found.ToArray();
        }

        [TestCase(1, 1)]
        [TestCase(1, 2)]
        [TestCase(1, 8)]
        [TestCase(17, 1)]
        [TestCase(17, 2)]
        [TestCase(17, 8)]
        public void FailedConstructionReleasesEveryCompletedOwner(int count, int workers)
        {
            var failures = new List<string>();
            int[] boundaries = Boundaries(count, workers);
            Assert.That(boundaries.Length, Is.EqualTo(workers + 3));
            long initial = PyMemory.Live;
            using (var neighbour = new StampedeRun(new ParkRules { Workers = 1 }, 3))
            {
                foreach (int at in boundaries)
                {
                    long baseline = PyMemory.Live;
                    int retained;
                    using (var allocator = new Allocator { FailAt = at })
                    {
                        Assert.Throws<OutOfMemoryException>(() =>
                        {
                            using var rejected = new StampedeRun(new ParkRules { Workers = workers }, count);
                        });
                        Assert.That(allocator.Calls, Is.EqualTo(at));
                        retained = allocator.Retained;
                        Assert.That(PyMemory.Live - baseline, Is.EqualTo(retained));
                        Assert.That(allocator.InvalidReleases, Is.Zero);
                        TestContext.WriteLine($"count={count} workers={workers} allocation={at} retained={retained}");
                    }
                    Assert.That(PyMemory.Custom, Is.False);
                    Assert.That(PyMemory.Live, Is.EqualTo(baseline));
                    if (retained != 0) failures.Add($"allocation {at} retained {retained}");
                    int tick = neighbour.Tick;
                    neighbour.Step(V3.Zero, false, false);
                    Assert.That(neighbour.Tick, Is.EqualTo(tick + 1));
                }
                long goodBaseline = PyMemory.Live;
                using (var good = new StampedeRun(new ParkRules { Workers = workers }, count))
                {
                    good.Step(V3.Zero, false, false);
                    Assert.That(good.Tick, Is.EqualTo(1));
                    good.Dispose();
                    good.Dispose();
                    Assert.That(good.Disposed, Is.True);
                }
                Assert.That(PyMemory.Live, Is.EqualTo(goodBaseline));
            }
            Assert.That(PyMemory.Live, Is.EqualTo(initial));
            Assert.That(failures, Is.Empty);
        }
    }
}
#endif
