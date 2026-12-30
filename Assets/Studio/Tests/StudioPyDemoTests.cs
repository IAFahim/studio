using System.Collections;
using NUnit.Framework;
using Py;
using Studio.PyDemo;
using UnityEngine;
using UnityEngine.TestTools;

namespace Studio.Showcase.Tests
{
    public sealed class StudioPyDemoTests
    {
        GameObject root;

        [TearDown]
        public void TearDown()
        {
            if (root != null) Object.DestroyImmediate(root);
        }

        StudioPyDemo MakeDemo(out StudioPyBody ball, out StudioPyBody[] boxes)
        {
            root = new GameObject("Py Demo Test");
            var demo = root.AddComponent<StudioPyDemo>();
            demo.Paused = true;
            demo.ShowPanel = false;
            Body("Ground", StudioPyShape.Box, new Vector3(0f, -0.5f, 0f), new Vector3(20f, 1f, 20f), 0f);
            ball = Body("Ball", StudioPyShape.Sphere, new Vector3(-3f, 3f, 0f), Vector3.one, 1f);
            boxes = new StudioPyBody[6];
            for (var i = 0; i < boxes.Length; i++)
                boxes[i] = Body("Box " + i, StudioPyShape.Box, new Vector3(2f, 0.5f + i * 1.0f, 0f), Vector3.one, 1f);
            Body("Capsule", StudioPyShape.Capsule, new Vector3(5f, 2f, 0f), new Vector3(0.6f, 0.7f, 0.6f), 1f);
            return demo;
        }

        StudioPyBody Body(string name, StudioPyShape shape, Vector3 position, Vector3 scale, float mass)
        {
            var body = new GameObject(name).AddComponent<StudioPyBody>();
            body.transform.SetParent(root.transform, false);
            body.transform.position = position;
            body.transform.localScale = scale;
            body.Shape = shape;
            body.Mass = mass;
            return body;
        }

        [UnityTest]
        public IEnumerator BodiesFallAndComeToRest()
        {
            var demo = MakeDemo(out var ball, out var boxes);
            yield return null;
            Assert.That(demo.IsRunning, Is.True, "Start built the py world");
            Assert.That(demo.BodyCount, Is.EqualTo(9));
            Assert.That(ball.Id, Is.GreaterThanOrEqualTo(0));

            demo.Step(240);
            Assert.That(demo.Tick, Is.EqualTo(240));
            Assert.That(ball.transform.position.y, Is.InRange(0.4f, 0.6f), "the ball rests on the ground");
            Assert.That(boxes[0].transform.position.y, Is.InRange(0.4f, 0.6f), "the bottom box rests on the ground");
            Assert.That(boxes[boxes.Length - 1].transform.position.y, Is.GreaterThan(4.5f), "the stack still stands");
        }

        [UnityTest]
        public IEnumerator ARayPushesTheBodyItHits()
        {
            var demo = MakeDemo(out var ball, out _);
            yield return null;
            demo.Step(60);
            var before = ball.transform.position;
            Assert.That(demo.PushAlong(new Ray(before + Vector3.left * 5f, Vector3.right)), Is.True, "the ray hits the ball");
            Assert.That(demo.PushAlong(new Ray(new Vector3(0f, 10f, 9f), Vector3.up)), Is.False, "a ray into the sky hits nothing");
            Assert.That(demo.PushAlong(new Ray(new Vector3(0f, 5f, -8f), Vector3.down)), Is.False, "the static ground is not pushed");
            demo.Step(20);
            Assert.That(ball.transform.position.x, Is.GreaterThan(before.x + 1f), "the ball moved along the ray");
            Assert.That(demo.RecordedPushes, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator ReplacingTheDemoWithAPendingPushKeepsItsNeighborReplaying()
        {
            var neighbor = MakeDemo(out var otherBall, out _);
            var neighborRoot = root;
            try
            {
                yield return null;
                neighbor.PushBody(otherBall.Id, Vector3.right * 6f);
                neighbor.Step(30);
                var end = neighbor.Digest;
                neighbor.Rewind();
                neighbor.Step(10);
                var checkpoint = neighbor.Digest;
                var blocks = PyMemory.Live;

                var retiring = MakeDemo(out var ball, out _);
                yield return null;
                var slot = ball.Id;
                Assert.That(slot, Is.GreaterThanOrEqualTo(0));
                Assert.That(slot, Is.EqualTo(otherBall.Id));
                Assert.That(PyMemory.Live, Is.GreaterThan(blocks));
                retiring.Step(5);
                retiring.PushBody(slot, Vector3.up * 8f);
                Object.Destroy(retiring);
                yield return null;
                Assert.That(retiring == null, Is.True);
                Assert.That(ball.Id, Is.EqualTo(-1));
                Assert.That(PyMemory.Live, Is.EqualTo(blocks));

                var replacement = root.AddComponent<StudioPyDemo>();
                replacement.Paused = true;
                replacement.ShowPanel = false;
                yield return null;
                Assert.That(ball.Id, Is.EqualTo(slot));
                var start = replacement.Digest;
                var replacementBlocks = PyMemory.Live;
                replacement.Begin();
                Assert.DoesNotThrow(() => retiring.Begin());
                Assert.That(PyMemory.Live, Is.EqualTo(replacementBlocks));
                Assert.That(ball.Id, Is.EqualTo(slot));
                retiring.PushBody(slot, Vector3.left * 12f);
                retiring.Step();
                retiring.Rewind();
                Assert.That(retiring.IsRunning, Is.False);
                Assert.That(replacement.Digest, Is.EqualTo(start));
                Assert.That(replacement.Tick, Is.Zero);
                replacement.Step();
                Assert.That(replacement.RecordedPushes, Is.Zero);
                replacement.PushBody(slot, Vector3.right * 6f);
                replacement.Step();
                Assert.That(replacement.RecordedPushes, Is.EqualTo(1));
                Assert.That(ball.transform.position.x, Is.GreaterThan(-3f));
                Object.Destroy(root);
                yield return null;
                Assert.That(PyMemory.Live, Is.EqualTo(blocks));

                Assert.That(neighbor.Tick, Is.EqualTo(10));
                Assert.That(neighbor.Digest, Is.EqualTo(checkpoint));
                neighbor.Step(20);
                Assert.That(neighbor.ReplayedTicks, Is.EqualTo(30));
                Assert.That(neighbor.MismatchedTicks, Is.Zero);
                Assert.That(neighbor.Digest, Is.EqualTo(end));
            }
            finally
            {
                if (neighborRoot != null) Object.DestroyImmediate(neighborRoot);
            }
        }

        [UnityTest]
        public IEnumerator RewindReplaysTheSameBits()
        {
            var demo = MakeDemo(out var ball, out var boxes);
            yield return null;
            var start = demo.Digest;
            demo.Step(30);
            demo.PushBody(ball.Id, new Vector3(12f, 1f, 0f));
            demo.Step(150);
            var end = demo.Digest;
            var topBox = boxes[boxes.Length - 1].transform.position;
            Assert.That(demo.RecordedTicks, Is.EqualTo(180));

            demo.Rewind();
            Assert.That(demo.Tick, Is.EqualTo(0));
            Assert.That(demo.Digest, Is.EqualTo(start), "rewind restores the first state");
            Assert.That(ball.transform.position, Is.EqualTo(new Vector3(-3f, 3f, 0f)), "rewind moves the GameObjects back");

            demo.Step(180);
            Assert.That(demo.ReplayedTicks, Is.EqualTo(180));
            Assert.That(demo.MismatchedTicks, Is.EqualTo(0), "every replayed tick gives the recorded digest");
            Assert.That(demo.Digest, Is.EqualTo(end));
            Assert.That(boxes[boxes.Length - 1].transform.position, Is.EqualTo(topBox), "the recorded push is replayed");
        }

        [UnityTest]
        public IEnumerator APushDuringAReplayRecordsANewRun()
        {
            var demo = MakeDemo(out var ball, out _);
            yield return null;
            demo.Step(120);
            demo.Rewind();
            demo.Step(40);
            demo.PushBody(ball.Id, new Vector3(0f, 6f, 0f));
            demo.Step(40);
            Assert.That(demo.RecordedTicks, Is.EqualTo(80), "the old ticks after the push are forgotten");
            Assert.That(demo.MismatchedTicks, Is.EqualTo(0));
            demo.Rewind();
            demo.Step(80);
            Assert.That(demo.ReplayedTicks, Is.EqualTo(80));
            Assert.That(demo.MismatchedTicks, Is.EqualTo(0), "the new run replays with the same bits");
        }
    }
}
