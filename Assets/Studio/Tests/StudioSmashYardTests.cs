using System.Collections;
using System.Collections.Generic;
using System.IO;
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
    public sealed class StudioSmashYardTests
    {
        static void Advance(SmashSimulation yard, int ticks)
        {
            for (int i = 0; i < ticks; i++) yard.Step();
        }

        [TestCase(YardTool.Boulder)]
        [TestCase(YardTool.Grenade)]
        [TestCase(YardTool.Arrow)]
        [TestCase(YardTool.Blast)]
        public void ReplayMatchesEveryTickEvenAfterRepair(YardTool tool)
        {
            using var yard = new SmashSimulation(new YardPhysics());
            var start = yard.Digest;
            Advance(yard, 90);
            bool glass = tool == YardTool.Arrow;
            yard.Throw(tool, glass ? new V3(4, 1.5f, -0.08f) : new V3(0, 1.5f, -0.25f));
            var history = new ulong[120];
            for (int i = 0; i < history.Length; i++)
            {
                yard.Step();
                history[i] = yard.Digest;
            }
            Assert.That(yard.Walls[0].IsIntact, Is.True);
            Assert.That(yard.Walls[1].IsIntact, Is.EqualTo(glass));
            Assert.That(yard.Walls[2].IsIntact, Is.EqualTo(!glass));
            if (glass)
            {
                Assert.That(yard.ArrowHits, Is.EqualTo(1));
                Assert.That(yard.Walls[2].PieceCount, Is.EqualTo(24));
                Assert.That(yard.Rock, Is.EqualTo(-1));
            }
            else
            {
                Assert.That(yard.Walls[1].PieceCount, Is.EqualTo(48));
                Assert.That(yard.AnchoredBricks(1), Is.EqualTo(8));
            }
            if (tool == YardTool.Boulder) Assert.That(yard.World.BodyRef(yard.Rock).Pose.pos.z, Is.GreaterThan(0));
            if (tool == YardTool.Grenade)
            {
                Assert.That(yard.Bounces, Is.EqualTo(2));
                Assert.That(yard.Shots.Count, Is.Zero);
            }
            Assert.That(yard.Bursts, Is.EqualTo(tool == YardTool.Grenade || tool == YardTool.Blast ? 1 : 0));
            yard.Reset();
            Assert.That(yard.Digest, Is.EqualTo(start));
            yard.Replay();
            for (int i = 0; i < history.Length; i++)
            {
                yard.Step();
                Assert.That(yard.Digest, Is.EqualTo(history[i]), "Replay tick " + i);
            }
        }

        static int FlyingBricks(SmashSimulation yard)
        {
            var wall = yard.Walls[1];
            int flying = 0;
            for (int i = wall.FirstPiece; i < wall.FirstPiece + wall.PieceCount; i++)
            {
                var body = yard.World.BodyRef(yard.Walls.PieceBodies[i]);
                var offset = body.Pose.pos - (new V3(0, 1.5f, 0) + yard.Walls.Pieces[i].Local.pos);
                if (body.IsDynamic && M.LengthSq(offset) > 1f) flying++;
                if (!body.IsDynamic) Assert.That(M.LengthSq(offset), Is.Zero);
            }
            return flying;
        }

        [TestCase(YardTool.Grenade, 82)]
        [TestCase(YardTool.Blast, 0)]
        public void TheExplosionSendsBricksFlyingOnBothRuns(YardTool tool, int detonation)
        {
            using var yard = new SmashSimulation(new YardPhysics());
            var initial = yard.Digest;
            yard.Throw(tool, new V3(0, 1.5f, -0.25f));
            var history = new ulong[detonation + 31];
            for (int run = 0; run < 2; run++)
            {
                for (int tick = 0; tick < history.Length; tick++)
                {
                    if (tick > 0) yard.Step();
                    Assert.That(yard.Bursts, Is.EqualTo(tick < detonation ? 0 : 1));
                    Assert.That(yard.Walls[1].IsIntact, Is.EqualTo(tick < detonation));
                    if (tick == detonation)
                    {
                        Assert.That(yard.Bounces, Is.EqualTo(tool == YardTool.Grenade ? 2 : 0));
                        Assert.That(FlyingBricks(yard), Is.Zero);
                    }
                    if (run == 0) history[tick] = yard.Digest;
                    else Assert.That(yard.Digest, Is.EqualTo(history[tick]));
                }
                Assert.That(FlyingBricks(yard), Is.GreaterThanOrEqualTo(20));
                Assert.That(yard.AnchoredBricks(1), Is.EqualTo(8));
                Assert.That(yard.Walls[0].IsIntact && yard.Walls[2].IsIntact, Is.True);
                yard.Reset();
                Assert.That(yard.Digest, Is.EqualTo(initial));
                if (run == 0) yard.Replay();
            }
        }

        [Test]
        public void ReplayOwnsThePendingHitsAtTheSecondThrow()
        {
            using var yard = new SmashSimulation(new YardPhysics());
            yard.Throw(YardTool.Arrow, new V3(4, 1.5f, -0.08f));
            var hit = new DestructionHit { Body = yard.Walls[0].Body, Point = new V3(-5, 1.5f, 0), Impulse = 150f };
            for (int i = 0; i < yard.Walls.Items.Length; i++) yard.Walls.Hit(hit);
            yard.Throw(YardTool.Grenade, new V3(0, 1.5f, -0.25f));
            yard.Step();
            Assert.That(yard.Walls[0].IsIntact, Is.False);
            var digest = yard.Digest;
            yard.Reset();
            yard.Replay();
            Assert.That(yard.Walls.Hits.Length, Is.EqualTo(3));
            yard.Step();
            Assert.That(yard.Digest, Is.EqualTo(digest));
        }

        [Test]
        public void ASecondThrowBeforeSteppingKeepsBothBlasts()
        {
            using var yard = new SmashSimulation(new YardPhysics());
            yard.Throw(YardTool.Blast, new V3(-5, 1.5f, -0.25f));
            yard.Replay();
            Assert.That(yard.Walls.Hits.Length, Is.Zero);
            yard.Throw(YardTool.Blast, new V3(0, 1.5f, -0.25f));
            Advance(yard, 30);
            Assert.That(yard.Walls[0].IsIntact || yard.Walls[1].IsIntact, Is.False);
            Assert.That(FlyingBricks(yard), Is.Positive);
            var digest = yard.Digest;
            yard.Reset();
            yard.Replay();
            Advance(yard, 30);
            Assert.That(yard.Digest, Is.EqualTo(digest));
        }

        [Test]
        public void RepeatingTheSecondThrowPreservesTheFirstBreach()
        {
            using var yard = new SmashSimulation(new YardPhysics());
            yard.Throw(YardTool.Boulder, new V3(-5, 1.5f, -0.25f));
            Advance(yard, 55);
            yard.Throw(YardTool.Grenade, new V3(0, 1.5f, -0.25f));
            Advance(yard, 120);
            Assert.That(yard.Walls[0].IsIntact || yard.Walls[1].IsIntact, Is.False);
            var digest = yard.Digest;
            yard.Replay();
            Assert.That(yard.Walls[0].IsIntact, Is.False);
            Assert.That(yard.Walls[1].IsIntact, Is.True);
            Advance(yard, 120);
            Assert.That(yard.Digest, Is.EqualTo(digest));
        }

        [Test]
        public void ABlastAtTheCratesDrivesThemIntoTheWindow()
        {
            using var yard = new SmashSimulation(new YardPhysics());
            int outside = yard.Crates[2];
            var start = yard.World.BodyRef(outside).Pose.pos;
            var point = yard.Aim(new V3(start.x, start.y + 6f, -20f), new V3(0f, -0.287348f, 0.957826f));
            Assert.That(point.z, Is.EqualTo(-0.48f).Within(0.01f));
            yard.Throw(YardTool.Blast, point);
            Advance(yard, 30);
            Assert.That(yard.World.BodyRef(outside).Pose.pos.z, Is.GreaterThan(start.z + 0.2f));
            Assert.That(yard.Walls[0].IsIntact, Is.True);
            Assert.That(yard.Walls[1].IsIntact, Is.True);
            Assert.That(yard.Walls[2].IsIntact, Is.False);
        }

        [Test]
        public void AStrongerWallStopsTheSameBoulder()
        {
            using var yard = new SmashSimulation(new YardPhysics { Threshold = 30000f });
            yard.Throw(YardTool.Boulder, new V3(0, 1.5f, -0.25f));
            Advance(yard, 120);
            Assert.That(yard.Walls[1].IsIntact, Is.True);
        }

#if UNITY_EDITOR
        static HashSet<Mesh> GlassOf(StudioSmashYard demo)
        {
            var shards = new HashSet<Mesh>();
            foreach (var filter in demo.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                if (mesh && mesh.name == "Yard glass")
                {
                    Assert.That(mesh.vertexCount, Is.Positive);
                    shards.Add(mesh);
                }
            }
            Assert.That(shards.Count, Is.EqualTo(demo.Yard.Walls[SmashSimulation.Glass].PieceCount));
            return shards;
        }

        static void Blast(Gamepad pad)
        {
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.South));
            InputSystem.QueueStateEvent(pad, new GamepadState());
        }

        [UnityTest]
        public IEnumerator RebuildingOneYardKeepsItsNeighborPlayable()
        {
            const string path = "Assets/Smash Yard/Smash Yard.unity";
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var demo = Object.FindAnyObjectByType<StudioSmashYard>();
            var owner = demo.gameObject;
            var view = demo.View;
            var glass = GlassOf(demo);
            var neighbor = new GameObject("Second yard").AddComponent<StudioSmashYard>();
            neighbor.Settings = demo.Settings;
            neighbor.View = neighbor.gameObject.AddComponent<Camera>();
            neighbor.View.enabled = false;
            var pad = InputSystem.AddDevice<Gamepad>();
            try
            {
                yield return null;
                var other = neighbor.Yard;
                var otherGlass = GlassOf(neighbor);
                Assert.That(glass.Overlaps(otherGlass), Is.False);
                for (int cycle = 0; cycle < 2; cycle++)
                {
                    demo.enabled = false;
                    var paused = demo.Yard.Digest;
                    Blast(pad);
                    yield return null;
                    Assert.That(other.LastTool, Is.EqualTo(YardTool.Blast));
                    Assert.That(other.Bursts, Is.Positive);
                    Assert.That(demo.Yard.Digest, Is.EqualTo(paused));
                    demo.enabled = true;
                    Blast(pad);
                    yield return null;
                    Assert.That(demo.Yard.Bursts, Is.Positive);
                    demo.Repair();
                    neighbor.Repair();
                }
                demo.Fire(YardTool.Arrow, new Vector3(4, 1.5f, -0.08f));
                Assert.That(demo.Yard.Shots.Count, Is.EqualTo(1));
                neighbor.Fire(YardTool.Blast, new Vector3(0, 1.5f, -0.25f));
                neighbor.Step(1);
                Object.Destroy(demo);
                yield return null;
                yield return null;
                Assert.That(demo == null, Is.True);
                Assert.That(demo.Yard, Is.Null);
                Assert.That(owner.transform.childCount, Is.Zero);
                foreach (var mesh in glass) Assert.That(mesh == null, Is.True);
                Assert.That(neighbor.Yard, Is.SameAs(other));
                Assert.That(other.Walls[1].IsIntact, Is.False);
                foreach (var mesh in otherGlass) Assert.That(mesh != null, Is.True);

                var replacement = owner.AddComponent<StudioSmashYard>();
                replacement.Settings = neighbor.Settings;
                replacement.View = view;
                yield return null;
                Assert.That(replacement.Yard.CanReplay, Is.False);
                Assert.That(replacement.Yard.Walls[1].IsIntact, Is.True);
                var fresh = GlassOf(replacement);
                neighbor.Repair();
                Blast(pad);
                yield return null;
                Assert.That(replacement.Yard.Bursts, Is.Positive);
                Assert.That(other.Bursts, Is.Positive);
                replacement.Fire(YardTool.Grenade, new Vector3(0, 1.5f, -0.25f));
                yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
                yield return null;
                Assert.That(replacement == null, Is.True);
                Assert.That(neighbor == null, Is.True);
                foreach (var mesh in fresh) Assert.That(mesh == null, Is.True);
                foreach (var mesh in otherGlass) Assert.That(mesh == null, Is.True);
                var last = Object.FindAnyObjectByType<StudioSmashYard>();
                Assert.That(last.Yard.CanReplay, Is.False);
                Object.Destroy(last.gameObject);
                yield return null;
                yield return null;
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                InputSystem.RemoveDevice(pad);
            }
        }

        [UnityTest]
        public IEnumerator TheSceneCanCloseMidFlightAndLoadAgain()
        {
            const string path = "Assets/Smash Yard/Smash Yard.unity";
            if (!File.Exists(path)) Assert.Ignore("Studio > Build Smash Yard creates the scene.");
            for (int i = 0; i < 2; i++)
            {
                yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
                yield return null;
                var demo = Object.FindAnyObjectByType<StudioSmashYard>();
                Assert.That(demo, Is.Not.Null);
                Assert.That(demo.Settings.Paint && demo.Settings.Point && demo.Settings.Press && demo.Settings.Blast, Is.True);
                Assert.That(demo.View.orthographic, Is.True);
                Assert.That(demo.Yard, Is.Not.Null);
                var visuals = demo.transform.GetChild(0);
                demo.enabled = false;
                demo.Fire(YardTool.Grenade, new Vector3(0, 1.5f, -0.25f));
                demo.Step(120);
                var first = demo.Yard.Digest;
                demo.Repair();
                demo.Replay();
                demo.Step(120);
                Assert.That(demo.Yard.Digest, Is.EqualTo(first));
                demo.Fire(YardTool.Arrow, new Vector3(4, 1.5f, -0.08f));
                demo.Step(1);
                Assert.That(demo.Yard.Shots.Count, Is.EqualTo(1));
                Object.Destroy(demo);
                yield return null;
                yield return null;
                Assert.That(visuals == null, Is.True);
                Assert.That(Object.FindAnyObjectByType<StudioSmashYard>() == null, Is.True);
            }
        }
#endif
    }
}
