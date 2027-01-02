using System.Collections;
using NUnit.Framework;
using Py;
using Studio.PyDemo;
using UnityEngine;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
#endif

namespace Studio.Showcase.Tests
{
    public sealed class StudioRaftRapidsTests
    {
        static void Advance(RapidsSimulation river, int ticks, float steer = 0, bool drive = false)
        {
            for (int i = 0; i < ticks; i++) river.Step(steer, drive);
        }

        [Test]
        public void ClothPullsFiveLogsAheadOfTheCurrent()
        {
            using var drift = new RapidsSimulation(new RapidsPhysics());
            using var sailing = new RapidsSimulation(new RapidsPhysics());
            sailing.SetSail(true);
            Advance(drift, 120);
            Advance(sailing, 120);
            Assert.That(drift.Position(drift.Deck).z, Is.GreaterThan(0.8f));
            Assert.That(sailing.Position(sailing.Deck).z, Is.GreaterThan(drift.Position(drift.Deck).z * 1.5f));
            Assert.That(sailing.Broken, Is.Zero);
            Assert.That(sailing.Sheet.Count, Is.EqualTo(144));
            Assert.That(sailing.Sail.Position(sailing.Sheet.At(6, 6)).z, Is.GreaterThan(sailing.Position(sailing.Deck).z));
            Assert.That(drift.Position(drift.Anvil).y, Is.LessThan(-2));
            Assert.That(drift.Position(drift.Crates[0]).y, Is.GreaterThan(-0.3f));
            sailing.SetSail(false);
            Assert.That(sailing.Raised, Is.False);
        }

        [Test]
        public void LoweringTheSailClearsItsRangeWithoutTouchingTheOtherRaft()
        {
            using var river = new RapidsSimulation(new RapidsPhysics());
            using var other = new RapidsSimulation(new RapidsPhysics { Current = 0 });
            other.SetSail(true);
            var neighbor = other.Digest;
            Assert.That(river.Sheet.Count, Is.Zero);
            Assert.That(river.Sail.Length, Is.Zero);

            for (int cycle = 0; cycle < 6; cycle++)
            {
                river.SetSail(true);
                Assert.That(river.Raised, Is.True);
                Assert.That(river.Sheet.Count, Is.EqualTo(RapidsSimulation.Grid * RapidsSimulation.Grid));
                Assert.That(river.Sheet.Count, Is.EqualTo(river.Sail.Length));
                Assert.That(river.Sheet.Columns, Is.EqualTo(RapidsSimulation.Grid));
                Assert.That(river.Sheet.First, Is.GreaterThanOrEqualTo(0));
                Assert.That(river.Sheet.Last, Is.LessThan(river.Sail.Length));
                Assert.That(river.Sheet.FirstLink + river.Sheet.LinkCount, Is.EqualTo(river.Sail.Links.Length));
                Assert.That(river.Sail.Pins.Length, Is.EqualTo(4));
                river.Step(cycle % 2 == 0 ? 0 : .2f);
                var before = river.World.Digest();

                for (int repeat = 0; repeat < 2; repeat++)
                {
                    river.SetSail(false);
                    Assert.That(river.Raised, Is.False);
                    Assert.That(river.Sail.Length, Is.Zero);
                    Assert.That(river.Sail.Links.Length, Is.Zero);
                    Assert.That(river.Sail.Pins.Length, Is.Zero);
                    Assert.That(river.Sheet.Count, Is.Zero, "no particle range remains after lowering");
                    Assert.That(river.Sheet.First, Is.Zero);
                    Assert.That(river.Sheet.FirstLink, Is.Zero);
                    Assert.That(river.Sheet.LinkCount, Is.Zero);
                    Assert.That(river.Sheet.Columns, Is.Zero);
                    Assert.That(river.Sheet.Last, Is.EqualTo(-1));
                    Assert.That(river.World.Digest(), Is.EqualTo(before));
                    Assert.That(other.Digest, Is.EqualTo(neighbor));
                    Assert.That(other.Sheet.Count, Is.EqualTo(RapidsSimulation.Grid * RapidsSimulation.Grid));
                }
                river.Step();
            }

            river.SetSail(true);
            Assert.That(river.Raised, Is.True);
            Assert.That(river.Sheet.Count, Is.EqualTo(river.Sail.Length));
            Assert.That(river.Sail.Pins.Length, Is.EqualTo(4));
            Assert.That(other.Digest, Is.EqualTo(neighbor));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RetiredRaftRejectsSailCommandsWithoutReallocating(bool raiseFirst)
        {
            long baseline = PyMemory.Live;
            using (var neighbor = new RapidsSimulation(new RapidsPhysics { Current = 0 }))
            using (var control = new RapidsSimulation(new RapidsPhysics { Current = 0 }))
            {
                neighbor.SetSail(true);
                control.SetSail(true);
                ulong digest = neighbor.Digest;
                long live = PyMemory.Live;
                var river = new RapidsSimulation(new RapidsPhysics());
                try
                {
                    if (raiseFirst) river.SetSail(true);
                    river.Dispose();
                    Assert.That(PyMemory.Live, Is.EqualTo(live));
                    System.Exception error = null;
                    try { river.SetSail(false); }
                    catch (System.Exception caught) { error = caught; }
                    Assert.That(error, Is.TypeOf<System.ObjectDisposedException>(),
                        $"Retired sail allocated {PyMemory.Live - live} native blocks");
                    Assert.That(PyMemory.Live, Is.EqualTo(live));
                    Assert.Throws<System.ObjectDisposedException>(() => river.SetSail(true));
                    Assert.Throws<System.ObjectDisposedException>(() => river.Mend());
                    Assert.Throws<System.ObjectDisposedException>(() => river.Pick(V3.Zero, V3.Up));
                    Assert.Throws<System.ObjectDisposedException>(() => river.Tie(river.Crates[0]));
                    Assert.Throws<System.ObjectDisposedException>(() => river.Position(river.Deck));
                    Assert.Throws<System.ObjectDisposedException>(() => river.Step());
                    Assert.Throws<System.ObjectDisposedException>(() => { _ = river.Digest; });
                    Assert.That(PyMemory.Live, Is.EqualTo(live));
                }
                finally
                {
                    river.Dispose();
                }
                Assert.That(PyMemory.Live, Is.EqualTo(live));
                Assert.That(neighbor.Digest, Is.EqualTo(digest));
                neighbor.Step();
                control.Step();
                Assert.That(neighbor.Digest, Is.EqualTo(control.Digest));
            }
            Assert.That(PyMemory.Live, Is.EqualTo(baseline));
        }

        [Test]
        public void AHitBreaksTheGlueAndMendingRestoresItsSpacing()
        {
            using var river = new RapidsSimulation(new RapidsPhysics());
            river.SetSail(true);
            Advance(river, 300);
            Assert.That(river.Broken, Is.Positive);
            river.Mend();
            Advance(river, 30);
            Assert.That(river.Broken, Is.Zero);
            for (int i = 1; i < river.Logs.Length; i++)
                Assert.That(M.Distance(river.Position(river.Logs[i]), river.Position(river.Logs[i - 1])),
                    Is.EqualTo(0.5f).Within(0.03f));
        }

        [Test]
        public void AClickTowsTheCrateAndTheCartWaitsForTheBeach()
        {
            using var river = new RapidsSimulation(new RapidsPhysics());
            int crate = river.Crates[0];
            river.Pick(river.Position(crate) + V3.Up * 5, -V3.Up);
            Assert.That(river.Tow, Is.EqualTo(crate));
            river.SetSail(true);
            float start = river.Position(river.Cart).z;
            Advance(river, 400, drive: true);
            Assert.That(river.Position(river.Cart).z, Is.EqualTo(start).Within(0.1f));
            Assert.That(M.Distance(river.Position(crate), river.Position(river.Deck)), Is.LessThan(2.55f));
            Advance(river, 640, drive: true);
            Assert.That(river.Landed, Is.True);
            Assert.That(river.Position(river.Cart).z, Is.GreaterThan(start + 3));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void TheRopePullsAnyCrateCloserWithoutBreakingTheRaft(int which)
        {
            using var river = new RapidsSimulation(new RapidsPhysics());
            int crate = river.Crates[which];
            Advance(river, 30);
            float clicked = M.Distance(river.Position(crate), river.Position(river.Deck));
            river.Tie(crate);
            for (int i = 0; i < 150; i++)
            {
                river.Step();
                Assert.That(river.Broken, Is.Zero, "Tick " + i);
            }
            Assert.That(M.Distance(river.Position(crate), river.Position(river.Deck)),
                Is.LessThan(M.Max(2.5f, clicked * 0.8f) + 0.05f));
        }

        [Test]
        public void SteeringAndReplayAreIndependentAcrossWorlds()
        {
            using var other = new RapidsSimulation(new RapidsPhysics { Current = 0 });
            var history = new ulong[320];
            for (int run = 0; run < 2; run++)
            {
                using var river = new RapidsSimulation(new RapidsPhysics());
                for (int tick = 0; tick < history.Length; tick++)
                {
                    if (tick == 10) river.SetSail(true);
                    if (tick == 90) river.Tie(river.Crates[0]);
                    if (tick == 290) river.Mend();
                    river.Step(tick < 60 ? 1 : 0);
                    if (run == 0) history[tick] = river.Digest;
                    else Assert.That(river.Digest, Is.EqualTo(history[tick]), "Tick " + tick);
                    if (tick == 119) Assert.That(river.Position(river.Deck).x, Is.LessThan(-0.2f));
                }
            }
            Advance(other, 120);
            Assert.That(other.Position(other.Deck).z, Is.EqualTo(0).Within(0.01f));
        }

#if UNITY_EDITOR
        static Mesh CanvasOf(StudioRaftRapids demo)
        {
            Assert.That(demo.transform.childCount, Is.EqualTo(1));
            var filters = demo.GetComponentsInChildren<MeshFilter>(true);
            var cloth = System.Array.FindAll(filters, item => item.name == "Cloth" && item.transform.parent.name == "Sunfish");
            Assert.That(cloth.Length, Is.EqualTo(1));
            var canvas = cloth[0].sharedMesh;
            Assert.That(canvas != null, Is.True);
            Assert.That(canvas.name, Is.EqualTo("Sunfish canvas"));
            Assert.That(canvas.vertexCount, Is.EqualTo(2 * RapidsSimulation.Grid * RapidsSimulation.Grid));
            return canvas;
        }

        static void ToggleSail(Gamepad pad)
        {
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.South));
            InputSystem.QueueStateEvent(pad, new GamepadState());
        }

        [UnityTest]
        public IEnumerator ClosingAndReloadingReleasesTheActiveSailAndTow()
        {
            const string path = "Assets/Raft Rapids/Raft Rapids.unity";
            var pad = InputSystem.AddDevice<Gamepad>();
            try
            {
                yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
                yield return null;
                for (int run = 0; run < 2; run++)
                {
                    var demo = Object.FindAnyObjectByType<StudioRaftRapids>();
                    Assert.That(demo != null, Is.True);
                    Assert.That(demo.View.orthographic, Is.True);
                    Assert.That(demo.Settings.Sail && demo.Settings.Move && demo.Settings.Point && demo.Settings.Press, Is.True);
                    var owner = demo.gameObject;
                    var view = demo.View;
                    var root = demo.transform.GetChild(0);
                    var canvas = CanvasOf(demo);
                    demo.Restart();
                    demo.River.SetSail(true);
                    demo.River.Tie(demo.River.Crates[0]);
                    demo.Step(20);
                    var first = demo.River.Digest;
                    demo.Restart();
                    demo.River.SetSail(true);
                    demo.River.Tie(demo.River.Crates[0]);
                    demo.Step(20);
                    Assert.That(demo.River.Digest, Is.EqualTo(first));
                    Assert.That(CanvasOf(demo), Is.SameAs(canvas));

                    var neighbor = new GameObject("Second raft").AddComponent<StudioRaftRapids>();
                    neighbor.Settings = demo.Settings;
                    neighbor.View = neighbor.gameObject.AddComponent<Camera>();
                    yield return null;
                    var other = neighbor.River;
                    var otherCanvas = CanvasOf(neighbor);
                    Assert.That(otherCanvas, Is.Not.SameAs(canvas));
                    other.Tie(other.Crates[0]);
                    for (int cycle = 0; cycle < 2; cycle++)
                    {
                        demo.enabled = false;
                        var paused = demo.River.Digest;
                        ToggleSail(pad);
                        yield return null;
                        Assert.That(other.Raised, Is.True);
                        Assert.That(demo.River.Raised, Is.EqualTo(cycle == 0));
                        Assert.That(demo.River.Digest, Is.EqualTo(paused));
                        demo.enabled = true;
                        ToggleSail(pad);
                        yield return null;
                        Assert.That(other.Raised, Is.False);
                        Assert.That(demo.River.Raised, Is.EqualTo(cycle == 1));
                    }
                    Assert.That(demo.River.Tow, Is.EqualTo(demo.River.Crates[0]));
                    Assert.That(CanvasOf(demo), Is.SameAs(canvas));
                    Object.Destroy(demo);
                    yield return null;
                    yield return null;
                    Assert.That(demo == null, Is.True);
                    Assert.That(demo.River, Is.Null);
                    Assert.That(root == null, Is.True);
                    Assert.That(canvas == null, Is.True);
                    Assert.That(owner.transform.childCount, Is.Zero);
                    Assert.That(neighbor.River, Is.SameAs(other));
                    Assert.That(other.Tow, Is.EqualTo(other.Crates[0]));
                    Assert.That(CanvasOf(neighbor), Is.SameAs(otherCanvas));

                    var replacement = owner.AddComponent<StudioRaftRapids>();
                    replacement.Settings = neighbor.Settings;
                    replacement.View = view;
                    yield return null;
                    var fresh = CanvasOf(replacement);
                    Assert.That(replacement.River.Tow, Is.EqualTo(-1));
                    Assert.That(replacement.River.Raised, Is.False);
                    ToggleSail(pad);
                    yield return null;
                    Assert.That(replacement.River.Raised, Is.True);
                    Assert.That(other.Raised, Is.True);
                    replacement.River.Tie(replacement.River.Crates[0]);
                    yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
                    yield return null;
                    Assert.That(neighbor == null, Is.True);
                    Assert.That(replacement == null, Is.True);
                    Assert.That(otherCanvas == null, Is.True);
                    Assert.That(fresh == null, Is.True);
                }
                var last = Object.FindAnyObjectByType<StudioRaftRapids>();
                var lastCanvas = CanvasOf(last);
                Object.Destroy(last.gameObject);
                yield return null;
                yield return null;
                Assert.That(lastCanvas == null, Is.True);
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                InputSystem.RemoveDevice(pad);
            }
        }
#endif
    }
}
