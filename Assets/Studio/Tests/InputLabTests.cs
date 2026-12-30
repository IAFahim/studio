#if UNITY_EDITOR
using System.Collections;
using System.IO;
using Inp;
using Inp.UnityHost;
using NUnit.Framework;
using Studio.InputLab;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using static Inp.UnityHost.StarterMoves;

namespace Studio.Showcase.Tests
{
    public sealed class InputLabTests
    {
        const string Scene = "Assets/Input Lab/Input Lab.unity";
        InputLabView lab;

        [UnitySetUp]
        public IEnumerator Open()
        {
            if (!File.Exists(Scene)) Assert.Ignore("Studio > Build Input Lab creates the editable demo.");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Scene, new LoadSceneParameters(LoadSceneMode.Single));
            lab = Object.FindAnyObjectByType<InputLabView>();
            Assert.IsNotNull(lab);
            yield return null;
            yield return WaitFor(() => lab.Current.LastTick >= 0);
        }

        [UnityTearDown]
        public IEnumerator Close()
        {
            if (lab) Object.Destroy(lab.gameObject);
            yield return null;
        }

        static IEnumerator WaitFor(System.Func<bool> condition)
        {
            float end = Time.realtimeSinceStartup + 10f;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(condition(), "Input Lab did not reach the expected state within ten seconds.");
        }

        [UnityTest]
        public IEnumerator AGamepadDrivesTheGeneratedActionsAndCombo()
        {
            var gamepad = InputSystem.AddDevice<Gamepad>();
            try
            {
                InputSystem.QueueStateEvent(gamepad, new GamepadState().WithButton(GamepadButton.West));
                InputSystem.QueueStateEvent(gamepad, new GamepadState());
                InputSystem.QueueStateEvent(gamepad, new GamepadState().WithButton(GamepadButton.North));
                InputSystem.QueueStateEvent(gamepad, new GamepadState());
                yield return WaitFor(() => lab.Current.LastMove == Chain);
                Assert.AreEqual(1, lab.Current.SpecialMoves);
                Assert.AreEqual(1, lab.Current.LastRecipients);
            }
            finally { InputSystem.RemoveDevice(gamepad); }
        }

        [UnityTest]
        public IEnumerator BlockClearHoldAndMashReachTheLiveSession()
        {
            Assert.IsTrue(lab.Tap(StarterMoves.Light));
            yield return WaitFor(() => lab.Current.LastMove == LightHit);
            long before = lab.Current.LastTick;
            Assert.IsTrue(lab.Tap(Clear));
            yield return WaitFor(() => lab.Current.LastTick >= before + 2);
            Assert.IsTrue(lab.Tap(Heavy));
            yield return WaitFor(() => lab.Current.LastMove == HeavyHit);
            Assert.AreEqual(0, lab.Current.SpecialMoves);
            Assert.IsTrue(lab.Send(Guard, true));
            Assert.IsTrue(lab.Tap(Heavy));
            Assert.IsTrue(lab.Send(Guard, false));
            yield return WaitFor(() => lab.Current.LastMove == Counter);
            for (int i = 0; i < 3; i++) Assert.IsTrue(lab.Tap(StarterMoves.Light));
            yield return WaitFor(() => lab.Current.LastMove == Flurry);
            Assert.IsTrue(lab.Tap(StarterMoves.Block));
            yield return WaitFor(() => lab.Current.BlockUntil > lab.Current.LastTick + 1);
            int hits = lab.Current.Delivered;
            Assert.IsTrue(lab.Tap(Heavy));
            yield return WaitFor(() => lab.Current.LastTick >= lab.Current.BlockUntil);
            Assert.AreEqual(hits, lab.Current.Delivered);
            Assert.IsTrue(lab.Tap(Heavy));
            yield return WaitFor(() => lab.Current.Delivered == hits + 1);
        }

        [UnityTest]
        public IEnumerator SyntheticInputRejectsStaleGenerationAndKeepsValidRetry()
        {
            var session = lab.Session;
            var controls = lab.Controls;
            var manager = session.Simulation.EntityManager;
            var entity = session.Entity;
            uint generation = controls.Generation;
            uint stale = generation == uint.MaxValue ? generation - 1 : generation + 1;
            var runtime = manager.GetComponentData<InputRuntime>(entity);
            Assert.IsTrue(runtime.State.Connected(controls.Seat, generation));
            Assert.IsFalse(runtime.State.Connected(controls.Seat, stale));
            var clock = manager.GetComponentData<InputClock>(entity);
            Assert.AreEqual(0, clock.Ready);
            Assert.AreEqual(0, clock.Overflow);
            int before = manager.GetBuffer<QueuedInput>(entity).Length;
            Assert.Less(before, clock.QueueCapacity);
            bool staleAccepted;
            int afterStale;
            try
            {
                controls.Generation = stale;
                staleAccepted = lab.Send(Switch, true);
                afterStale = manager.GetBuffer<QueuedInput>(entity).Length;
            }
            finally
            {
                controls.Generation = generation;
                var queue = manager.GetBuffer<QueuedInput>(entity);
                if (queue.Length > before) queue.ResizeUninitialized(before);
            }
            bool validAccepted;
            int afterValid;
            Inp.InputEvent valid;
            try
            {
                validAccepted = lab.Send(Switch, true);
                var queue = manager.GetBuffer<QueuedInput>(entity);
                afterValid = queue.Length;
                valid = afterValid > before ? queue[before].Value : default;
            }
            finally
            {
                var queue = manager.GetBuffer<QueuedInput>(entity);
                if (queue.Length > before) queue.ResizeUninitialized(before);
            }
            Assert.IsTrue(validAccepted);
            Assert.AreEqual(before + 1, afterValid);
            Assert.AreEqual(controls.Seat, valid.Seat);
            Assert.AreEqual(generation, valid.Generation);
            Assert.IsFalse(staleAccepted);
            Assert.AreEqual(before, afterStale);
            yield return null;
        }

        [UnityTest]
        public IEnumerator SyntheticInputRejectsMissingAndForeignSeatWithoutChangingEitherQueue()
        {
            var controls = lab.Controls;
            var primary = lab.Session;
            var manager = primary.Simulation.EntityManager;
            var entity = primary.Entity;
            int before = manager.GetBuffer<QueuedInput>(entity).Length;
            var clock = manager.GetComponentData<InputClock>(entity);
            Assert.AreEqual(0, clock.Ready);
            Assert.AreEqual(0, clock.Overflow);
            Assert.Less(before, clock.QueueCapacity);
            var neighbor = new GameObject("Input Lab independent session");
            neighbor.SetActive(false);
            bool missingAccepted = false;
            bool missingThrew = false;
            bool foreignAccepted;
            int afterPrimary;
            int beforeNeighbor;
            int afterNeighbor;
            try
            {
                var session = neighbor.AddComponent<InputSession>();
                session.Program = primary.Program;
                var seat = neighbor.AddComponent<InputSeat>();
                seat.Session = session;
                seat.Profile = controls.Profile;
                seat.Seat = controls.Seat;
                seat.Generation = controls.Generation;
                neighbor.SetActive(true);
                Assert.IsTrue(session.IsLive);
                Assert.AreNotEqual(entity, session.Entity);
                var separate = session.Simulation.EntityManager;
                Assert.IsTrue(separate.GetComponentData<InputRuntime>(session.Entity).State.Connected(seat.Seat, seat.Generation));
                beforeNeighbor = separate.GetBuffer<QueuedInput>(session.Entity).Length;
                lab.Controls = null;
                try { missingAccepted = lab.Send(Switch, true); }
                catch (System.NullReferenceException) { missingThrew = true; }
                lab.Controls = seat;
                foreignAccepted = lab.Send(Switch, true);
                afterPrimary = manager.GetBuffer<QueuedInput>(entity).Length;
                afterNeighbor = separate.GetBuffer<QueuedInput>(session.Entity).Length;
            }
            finally
            {
                lab.Controls = controls;
                var queue = manager.GetBuffer<QueuedInput>(entity);
                if (queue.Length > before) queue.ResizeUninitialized(before);
                neighbor.SetActive(false);
                Object.Destroy(neighbor);
            }
            Assert.IsFalse(missingThrew);
            Assert.IsFalse(missingAccepted);
            Assert.IsFalse(foreignAccepted);
            Assert.AreEqual(before, afterPrimary);
            Assert.AreEqual(beforeNeighbor, afterNeighbor);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ShowComboDeliversToEverySquadMember()
        {
            Assert.IsTrue(lab.Tap(Switch));
            yield return WaitFor(() => lab.Current.Target == 2);
            Assert.IsTrue(lab.Tap(Switch));
            yield return WaitFor(() => lab.Current.Target == 3);
            Assert.IsTrue(lab.Tap(Assist));
            yield return WaitFor(() => lab.Current.LastMove == Chain);
            var manager = lab.Session.Simulation.EntityManager;
            var units = manager.GetBuffer<LabUnit>(lab.Session.Entity, true);
            Assert.AreEqual(lab.Settings.SquadSize, lab.Current.LastRecipients);
            Assert.AreEqual(Status.Ok, lab.Current.DeliveryStatus);
            Assert.AreEqual(0, units[0].Hits + units[1].Hits);
            for (int i = 2; i < units.Length; i++)
            {
                Assert.AreEqual(2, units[i].Hits);
                Assert.AreEqual(Chain, units[i].Move);
            }
        }
    }
}
#endif
