using System;
using System.IO;
using System.Linq;
using Py.Unity;
using Tl.Generated;
using Tl.Unity;
using Tl.Unity.Editor;
using Unity.Scenes;
using Unity.Scenes.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Timeline;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;
using Float3 = Tl.Mathematics.float3;
using Object = UnityEngine.Object;
using Paint = UnityEngine.Material;

namespace Py.Timeline
{
    public static class PyTimelineDemo
    {
        public const string Folder = "Assets/PyTimeline";
        public const string Stage = Folder + "/Momentum Relay.unity";
        public const string Actors = Folder + "/Relay Bodies.unity";
        const string Build = "Studio/Build Py Timeline Demo";
        public static bool IsBuilt => File.Exists(Stage) && File.Exists(Actors);

        [MenuItem(Build, priority = 24)]
        public static void Open()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildMissing();
            var owner = OpenForEditing();
            if (Application.isBatchMode) return;
            Selection.activeGameObject = owner.gameObject;
            var view = SceneView.lastActiveSceneView;
            if (view)
            {
                var camera = Camera.main;
                view.LookAt(new Vector3(0, 0.85f, 0), camera.transform.rotation, Framing(view, 4.45f), true, true);
                view.sceneLighting = true;
                view.drawGizmos = true;
            }
            TimelineEditor.GetOrCreateWindow().SetTimeline(owner);
        }

        internal static float Framing(SceneView view, float size) =>
            size * Mathf.Max(1f, 1.78f * view.position.height / Mathf.Max(1f, view.position.width));

        public static PlayableDirector OpenForEditing()
        {
            if (SceneManager.GetSceneByPath(Stage).isLoaded == false) EditorSceneManager.OpenScene(Stage);
            var root = SceneManager.GetSceneByPath(Stage).GetRootGameObjects().Select(g => g.GetComponent<SubScene>()).Single(c => c);
            if (!root.IsLoaded) SubSceneUtility.EditScene(root);
            return root.EditingScene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<PlayableDirector>()).First(d => d.playOnAwake);
        }

        public static void BuildMissing()
        {
            if (IsBuilt) return;
            if (File.Exists(Stage) || File.Exists(Actors)) throw new InvalidOperationException("The Py Timeline demo has one saved scene. Move the existing demo folder aside before rebuilding it.");
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "PyTimeline");
            var palette = new RelayLook(Folder);
            var objects = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var rig = new GameObject("Momentum Relay");
            rig.AddComponent<PyTimelineScene>();
            var config = ScriptableObject.CreateInstance<PyWorldAsset>();
            config.Capacity = 64;
            config.SolverIterations = 8;
            config.Substeps = 2;
            rig.GetComponent<PyWorldAuthoring>().Settings = Store(config, "Workbench");
            var shell = rig.transform;
            var ball = BodyProfile("Striker", PyShapeKind.Sphere, PyBodyMode.Dynamic, Vector3.one * 0.8f, 0.018f, 0.16f);
            var landing = BodyProfile("Landing grip", PyShapeKind.Sphere, PyBodyMode.Dynamic, Vector3.one * 0.8f, 0.4f, 0.08f);
            var crate = BodyProfile("Target", PyShapeKind.Box, PyBodyMode.Dynamic, Vector3.one * 0.64f, 0.34f, 0.25f, 0.095f);
            var runway = BodyProfile("Runway", PyShapeKind.Box, PyBodyMode.Static, new Vector3(5f, 0.52f, 2.3f), 0.06f, 0.05f);
            var ledge = BodyProfile("Landing", PyShapeKind.Box, PyBodyMode.Static, new Vector3(5.7f, 0.52f, 2.3f), 0.35f, 0.05f);
            var barrier = BodyProfile("Shutter", PyShapeKind.Box, PyBodyMode.Kinematic, new Vector3(0.32f, 3.05f, 2.15f), 0.3f, 0.1f);
            var beam = BodyProfile("Launch sensor", PyShapeKind.Box, PyBodyMode.Static, new Vector3(0.24f, 1.4f, 2.2f), 0f, 0f);
            beam.Response = CollisionResponse.RaiseTriggerEvents;
            EditorUtility.SetDirty(beam);
            var left = Body(shell, "01   Runway", runway, -3.85f, -0.26f);
            var right = Body(shell, "03   Landing", ledge, 3.52f, -0.26f);
            palette.Runway(left, runway.BoxSize, false);
            palette.Runway(right, ledge.BoxSize, true);
            var striker = Body(shell, "Striker   ·   Start here", ball, -5.58f, 0.407f);
            palette.Ball(striker, ball.Radius);
            striker.gameObject.AddComponent<PyTimelinePresets>().Presets = new[] { landing };
            var gate = Body(shell, "02   Shutter", barrier, 0.04f, 1.4f);
            palette.Gate(gate, barrier.BoxSize);
            for (int row = 0; row < 3; row++)
            for (int col = 0; col < 3 - row; col++)
            {
                var target = Body(shell, $"Target   {row + 1} · {col + 1}", crate, 3.52f + col * 0.68f + row * 0.34f, 0.329f + row * 0.65f);
                palette.Crate(target, row, col);
            }
            var launch = Timeline("01   Roll", 300);
            Add(launch, "Impulse", "Push toward the sensor", 18, 10,
                new Py_Timeline_ImpulseClip_TlData { NewtonSeconds = new Float3(4.9f, 0f, 0f) });
            Add(launch, "Angular impulse", "Start rolling", 18, 10,
                new Py_Timeline_AngularImpulseClip_TlData { NewtonMetreSeconds = new Float3(0f, 0f, -0.66f) });
            Add(launch, "Surface", "Use landing grip", 97, 192, new Py_Timeline_SurfaceClip_TlData { Preset = 1 });
            Add(launch, "Damping", "Brake after impact", 152, 145,
                new Py_Timeline_DampingClip_TlData { Linear = 2.4f, Angular = 2f });
            Director(striker, launch, true);
            var bounce = Timeline("02   Boost", 80);
            TlInspectorModel.SetSettings(bounce, TlEnd.Stop, null, 1);
            Add(bounce, "Impulse", "Kick upward", 0, 10, new Py_Timeline_ImpulseClip_TlData { NewtonSeconds = new Float3(0.55f, 6.18f, 0f) });
            Add(bounce, "Torque", "Spin in flight", 3, 47, new Py_Timeline_TorqueClip_TlData { NewtonMetres = new Float3(0.16f, 0.03f, -0.34f) });
            striker.gameObject.AddComponent<TlAlsoPlays>().Timelines.Add(bounce);
            var lower = Timeline("03   Open gate", 158);
            var down = new Float3(0f, -3.47f, 0f);
            var movement = Add(lower, "Move", "Lower the shutter", 0, 26,
                new Py_Timeline_PlatformMoveClip_TlData { ToOffset = down, UseCurve = true, Ease = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f), Hold = true });
            MakeClip(movement, "Raise it again", 104, 49,
                new Py_Timeline_PlatformMoveClip_TlData { FromOffset = down, UseCurve = true, Ease = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f), Hold = true });
            Add(lower, "Collision", "Sense overlaps during travel", 3, 20,
                new Py_Timeline_CollisionClip_TlData { Response = CollisionResponse.RaiseTriggerEvents });
            Director(gate, lower, false);
            var sensor = new GameObject("Launch pad   ·   Contact rules");
            sensor.transform.SetParent(shell, false);
            sensor.transform.localPosition = new Vector3(-2.58f, 0.73f, 0f);
            palette.Sensor(sensor.transform);
            var cue = sensor.AddComponent<PyContactCueAuthoring>();
            cue.Sensor = beam;
            cue.Rules = new[]
            {
                new PyContactCueRule { OnlyOther = striker.gameObject, Receiver = PyContactReceiver.Other, Timeline = bounce },
                new PyContactCueRule { OnlyOther = striker.gameObject, Receiver = PyContactReceiver.Target, Target = gate.gameObject, Timeline = lower }
            };
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(objects, Actors)) throw new IOException(Actors);
            var main = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            palette.Bench();
            var host = new GameObject("Relay Bodies").AddComponent<SubScene>();
            host.SceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(Actors);
            host.AutoLoadScene = true;
            if (!EditorSceneManager.SaveScene(main, Stage)) throw new IOException(Stage);
            File.WriteAllText(Folder + "/README.md", "# Momentum Relay\n\nAn impulse rolls the striker across a sensor. The sensor starts a boost and lowers a gate. The striker jumps the gap and topples the targets.\n\nChoose **Studio > Build Py Timeline Demo** to open the striker's Timeline. In Edit Mode turn on Preview and drag from frame 0 to 155, then back. Change the Impulse start time or the Newton Seconds value and scrub again. Inspect the Launch pad for the two contact rules. Disable Preview to restore the scene. Play runs the same contacts in ECS.\n");
            AssetDatabase.ImportAsset(Folder + "/README.md");
            AssetDatabase.SaveAssets();
        }

        static T Store<T>(T asset, string label, string extension = ".asset") where T : Object
        {
            asset.name = label;
            string path = AssetDatabase.GenerateUniqueAssetPath(Folder + "/" + label + extension);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        static PyBodyAsset BodyProfile(string label, PyShapeKind shape, PyBodyMode mode, Vector3 size,
            float friction, float bounce, float mass = 1f)
        {
            var result = ScriptableObject.CreateInstance<PyBodyAsset>();
            result.Mode = mode;
            result.Shape = shape;
            result.Radius = size.x * 0.5f;
            result.BoxSize = size;
            result.Mass = mass;
            result.Friction = friction;
            result.Restitution = bounce;
            if (mode == PyBodyMode.Dynamic) result.Response = CollisionResponse.CollideRaiseEvents;
            return Store(result, label);
        }

        static Transform Body(Transform root, string label, PyBodyAsset asset, float x, float y)
        {
            var item = new GameObject(label);
            item.transform.SetParent(root, false);
            item.transform.localPosition = new Vector3(x, y, 0f);
            item.AddComponent<PyBodyAuthoring>().Body = asset;
            return item.transform;
        }

        static TimelineAsset Timeline(string label, int ticks)
        {
            var result = TlTimelines.CreateAsset();
            result.durationMode = TimelineAsset.DurationMode.FixedLength;
            result.fixedDuration = ticks / 60d;
            return Store(result, label, ".playable");
        }

        static TlTrack Add(TimelineAsset timeline, string label, string title, int start, int length, TlClipData data)
        {
            var track = timeline.CreateTrack<TlTrack>(null, label);
            track.Template = data.CreateDefault();
            MakeClip(track, title, start, length, data);
            EditorUtility.SetDirty(timeline);
            return track;
        }

        static void MakeClip(TlTrack track, string title, int start, int length, TlClipData data)
        {
            var clip = track.CreateClip<TlClip>();
            clip.displayName = title;
            clip.start = start / 60d;
            clip.duration = (start + length) / 60d - clip.start;
            ((TlClip)clip.asset).Data = data;
            EditorUtility.SetDirty(clip.asset);
            EditorUtility.SetDirty(track);
        }

        static void Director(Transform actor, TimelineAsset asset, bool auto)
        {
            var owner = actor.gameObject.AddComponent<PlayableDirector>();
            owner.playableAsset = asset;
            owner.playOnAwake = auto;
            owner.extrapolationMode = DirectorWrapMode.Hold;
        }
    }
}
