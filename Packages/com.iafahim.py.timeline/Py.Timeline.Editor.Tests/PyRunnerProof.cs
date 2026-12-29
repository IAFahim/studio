using System;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Py.Character;
using Py.Unity;
using Tl;
using Tl.Generated;
using Tl.Unity;
using Tl.Unity.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Timeline;
using Object = UnityEngine.Object;

namespace Py.Timeline
{
    public static class PyRunnerProof
    {
        const string Path = "Library/Py Timeline/Switchback";
        const int Ticks = PyRunnerDemo.Ticks;
        const int Boarding = 85;

        public static void Run()
        {
            Directory.CreateDirectory("Library/Py Timeline");
            PyRunnerDemo.BuildMissing();
            var owner = PyRunnerDemo.OpenForEditing();
            var scene = owner.GetComponentInParent<PyTimelineScene>();
            var actors = scene.GetComponentsInChildren<PlayableDirector>();
            var positions = actors.Select(d => d.transform.position).ToArray();
            var rotations = actors.Select(d => d.transform.rotation).ToArray();
            bool dirty = scene.gameObject.scene.isDirty;
            PyTimelineExport.Export(scene, owner, Path + ".tlib");
            var frames = Verify(scene, owner);
            AnimationMode.StartAnimationMode();
            try
            {
                foreach (int tick in new[] { 0, 22, 43, 53, 63, 74, Boarding, 100, 114, 135, 142, 155, 160, 165, 173, 184, 198, 210, 225, 240, 299, 160, Boarding })
                {
                    Scrub(owner, tick);
                    Assert.Less(Vector3.Distance(frames[tick].Position, owner.transform.position), 0.00001f, "Pip position at " + tick);
                    Assert.Less(Quaternion.Angle(frames[tick].Rotation, owner.transform.rotation), 0.1f, "Pip direction at " + tick);
                    Render("-" + tick.ToString("D3"));
                }
                Assert.AreEqual(Ticks, PyTimelinePreview.Current.TotalSteps);
                Retime(owner, frames[Boarding]);
            }
            finally
            {
                AnimationMode.StopAnimationMode();
                TlPreview.Clear();
            }
            for (int i = 0; i < actors.Length; i++)
            {
                Assert.AreEqual(positions[i], actors[i].transform.position);
                Assert.AreEqual(rotations[i], actors[i].transform.rotation);
            }
            Assert.AreEqual(dirty, scene.gameObject.scene.isDirty);
            Debug.Log("PY_TL switchback preview restored all three directors");
        }

        static void Scrub(PlayableDirector owner, int tick, bool refresh = false)
        {
            owner.time = tick / 60d;
            if (refresh) PyTimelinePreview.Refresh(owner);
            else owner.Evaluate();
            for (int i = 0; PyTimelinePreview.IsSeeking && i <= tick + 1; i++) PyTimelinePreview.Continue();
            if (PyTimelinePreview.Error != null) throw new InvalidOperationException(PyTimelinePreview.Error);
            Assert.IsFalse(PyTimelinePreview.IsSeeking);
            Assert.AreEqual(tick, PyTimelinePreview.Current.Displayed);
        }

        static void Retime(PlayableDirector owner, in PyPreviewFrame expected)
        {
            var timeline = (TimelineAsset)owner.playableAsset;
            var jump = timeline.GetOutputTracks().SelectMany(track => track.GetClips())
                .Where(c => c.asset is TlClip action && action.Data is Py_Timeline_JumpClip_TlData).OrderBy(c => c.start).First();
            double start = jump.start;
            double duration = jump.duration;
            Assert.AreEqual(PyRunnerDemo.Takeoff / 60d, start, 1e-7);
            var track = jump.GetParentTrack();
            bool dirty = EditorUtility.IsDirty(track);
            try
            {
                jump.start = PyRunnerDemo.Early / 60d;
                jump.duration = (PyRunnerDemo.Early + 12) / 60d - jump.start;
                Scrub(owner, Boarding, true);
                var missed = owner.transform.position;
                Assert.AreEqual(-2.08f, missed.y, 0.05f);
                Assert.Greater(expected.Position.y - missed.y, 2.4f);
                Render("-Miss");
                Debug.Log($"PY_TL switchback frame={Boarding} early={missed:F3} on_time={expected.Position:F3}");
            }
            finally
            {
                jump.start = start;
                jump.duration = duration;
            }
            Scrub(owner, Boarding, true);
            Assert.AreEqual(expected.Position, owner.transform.position);
            Assert.AreEqual(dirty, EditorUtility.IsDirty(track));
            Render("-Board");
        }

        static PyPreviewFrame[] Verify(PyTimelineScene scene, PlayableDirector owner)
        {
            using var run = new PyTimelineSimulation(scene, owner);
            var id = run.DirectorIndex;
            var entity = run.Actors[id].Entity;
            int ferry = Array.FindIndex(run.Actors, actor => actor.Transform.name == "Ferry");
            int gate = Array.FindIndex(run.Actors, actor => actor.Transform.name == "Shutter");
            Assert.GreaterOrEqual(ferry, 0);
            Assert.GreaterOrEqual(gate, 0);
            var entities = run.Simulation.EntityManager;
            var frames = new PyPreviewFrame[run.Actors.Length];
            var history = new PyPreviewFrame[Ticks];
            var trace = new StringBuilder("tick,digest\n");
            var controllers = new StringBuilder("tick,digest\n");
            int dashes = 0, crouch = 0;
            float offset = 0;
            for (int tick = 0; tick < Ticks; tick++)
            {
                var stats = run.Step(frames, 0, true);
                var state = entities.GetComponentData<PyCharacterState>(entity);
                var profile = entities.GetComponentData<PyPlatformerState>(entity).Value;
                var hash = TlStateHash.Begin();
                hash.Column(state.Velocity);
                hash.Column(state.GroundNormal);
                hash.Int(state.IsGrounded ? 1 : 0);
                hash.Column(profile);
                controllers.Append(tick + 1).Append(',').Append(hash.Value.ToString("X16")).Append('\n');
                trace.Append(tick + 1).Append(',').Append(stats.Digest.ToString("X16")).Append('\n');
                history[tick] = frames[id];
                var p = frames[id].Position;
                if (profile.Mode == PlatformerMode.Dash) dashes++;
                if (profile.Crouched) crouch++;
                if (tick == PyRunnerDemo.Takeoff || tick == 142)
                {
                    Assert.Greater(state.Velocity.y, 6f);
                    Assert.IsFalse(state.IsGrounded);
                }
                if (tick == Boarding) Assert.AreEqual(0.41f, p.y, 0.03f);
                if (tick == 91) offset = p.x - frames[ferry].Position.x;
                if (tick >= 91 && tick <= 135)
                {
                    Assert.IsTrue(state.IsGrounded);
                    Assert.AreEqual(offset, p.x - frames[ferry].Position.x, 0.02f);
                    Assert.AreEqual(frames[ferry].Position.y + 0.26f, p.y, 0.025f);
                }
                if (tick == 135)
                {
                    Assert.AreEqual(0.5f, frames[ferry].Position.x, 0.005f);
                    Assert.AreEqual(0.95f, frames[ferry].Position.y, 0.005f);
                    Assert.AreEqual(2.69f, frames[gate].Position.y, 0.005f);
                }
                if (tick == 155)
                {
                    Assert.AreEqual(PlatformerMode.Dash, profile.Mode);
                    Assert.Greater(state.Velocity.x, 7f);
                }
                if (tick == 210)
                {
                    Assert.IsTrue(profile.Crouched);
                    Assert.AreEqual(frames[gate].Position.x, p.x, 0.15f);
                    float opening = frames[gate].Position.y - 0.35f - p.y;
                    var runner = owner.GetComponent<PyCharacterAuthoring>();
                    Assert.Less(runner.Platformer.CrouchHeight, opening);
                    Assert.Greater(runner.Character.Height, opening);
                }
                if (tick == Ticks - 1)
                {
                    Assert.IsFalse(profile.Crouched);
                    Assert.IsTrue(state.IsGrounded);
                    Assert.That(p.x, Is.InRange(6.1f, 6.65f));
                    Assert.AreEqual(1.21f, p.y, 0.02f);
                    Assert.Less(Mathf.Abs(state.Velocity.x), 0.01f);
                }
            }
            Assert.Greater(dashes, 4);
            Assert.Greater(crouch, 45);
            File.WriteAllText(Path + ".csv", trace.ToString());
            File.WriteAllText(Path + ".controller.csv", controllers.ToString());
            Debug.Log($"PY_TL switchback ticks={Ticks} board={history[Boarding].Position:F3} ride={history[135].Position:F3} dash_ticks={dashes} crouch_ticks={crouch} finish={history[Ticks - 1].Position:F3}");
            return history;
        }

        static void Render(string suffix)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            var camera = Camera.main;
            var target = camera.targetTexture;
            var active = RenderTexture.active;
            var buffer = RenderTexture.GetTemporary(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
            var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = buffer;
                camera.Render();
                RenderTexture.active = buffer;
                image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path + suffix + ".png", image.EncodeToPNG());
            }
            finally
            {
                Object.DestroyImmediate(image);
                camera.targetTexture = target;
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(buffer);
            }
        }
    }
}
